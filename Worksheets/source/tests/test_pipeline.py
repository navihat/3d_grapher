from __future__ import annotations

import copy
import json
import math
from pathlib import Path

import numpy as np
from PIL import Image
import pytest
from pydantic import ValidationError

from src.cli import build_pipeline
from src.codebook import generate_codebook, hamming_distance, is_rotationally_asymmetric, rotate_nibbles
from src.graph_plotter import (
    _estimate_label_box_units,
    _point_to_box_distance,
    choose_h_label_position,
    choose_label_position,
    sample_display_curve,
)
from src.qa_validator import HAS_OPENCV
from src.schemas import MM_PER_INCH, PipelineConfig, evaluate_expression, load_config

REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_CONFIG_PATH = REPO_ROOT / "config" / "exercises.json"


def _raw_default_config() -> dict:
    return json.loads(DEFAULT_CONFIG_PATH.read_text(encoding="utf-8"))


def _first_math_exercise(raw: dict) -> dict:
    return next(ex for ex in raw["exercises"] if ex.get("math"))


# ---------------------------------------------------------------------------
# 1. Codebook Tests
# ---------------------------------------------------------------------------

@pytest.mark.parametrize("count", [5, 20])
def test_codebook_asymmetric_and_min_hamming(count: int) -> None:
    codes = generate_codebook(count, min_hamming=5)
    assert len(codes) == count
    assert len(set(codes)) == count

    for code in codes:
        assert 0 <= code <= 0xFFFF
        assert is_rotationally_asymmetric(code)

    for i in range(count):
        for j in range(i + 1, count):
            for shift in range(4):
                assert hamming_distance(codes[i], rotate_nibbles(codes[j], shift)) >= 5


def test_codebook_is_deterministic() -> None:
    assert generate_codebook(5, min_hamming=5) == generate_codebook(5, min_hamming=5)


# ---------------------------------------------------------------------------
# 2. Pydantic v2 Schema Validation Tests
# ---------------------------------------------------------------------------

def test_default_config_valid_and_volumes_match_integral() -> None:
    cfg = load_config(DEFAULT_CONFIG_PATH)
    assert len(cfg.exercises) == 3
    assert cfg.global_config.show_region_h is False

    for ex in cfg.exercises:
        if ex.math is None:
            continue
        a, b = ex.math.domain
        xs = np.linspace(a + 1e-7, b - 1e-7, 4000)
        ys1 = evaluate_expression(ex.math.expr, xs, strict=True)
        ys2 = evaluate_expression(ex.math.expr2, xs, strict=True) if ex.math.expr2 else np.zeros_like(ys1)

        if ex.math.exact_area is not None:
            diff_abs = np.abs(ys1 - ys2)
            numeric_area = float(0.5 * np.sum((diff_abs[:-1] + diff_abs[1:]) * np.diff(xs)))
            assert abs(numeric_area - ex.math.exact_area) < 1e-3, (
                f"{ex.ws_id}: exact_area={ex.math.exact_area} vs numeric={numeric_area}"
            )

        if ex.math.exact_volume is not None:
            y_sq_diff = np.abs(ys1 ** 2 - ys2 ** 2)
            numeric_vol = float(math.pi * 0.5 * np.sum((y_sq_diff[:-1] + y_sq_diff[1:]) * np.diff(xs)))
            assert abs(numeric_vol - ex.math.exact_volume) < 1e-3, (
                f"{ex.ws_id}: exact_volume={ex.math.exact_volume} vs numeric={numeric_vol}"
            )


def test_schema_allows_empty_math_and_rejects_partial_math() -> None:
    raw = _raw_default_config()
    raw["exercises"][1]["math"] = {}
    cfg = PipelineConfig.model_validate(raw)
    assert cfg.exercises[1].math is None

    raw["exercises"][1]["math"] = {"expr": "x"}
    with pytest.raises(ValidationError):
        PipelineConfig.model_validate(raw)


def test_schema_rejects_inverted_or_empty_domain() -> None:
    raw = _raw_default_config()
    _first_math_exercise(raw)["math"]["domain"] = [4.0, 4.0]
    with pytest.raises(ValidationError, match="domain"):
        PipelineConfig.model_validate(raw)

    _first_math_exercise(raw)["math"]["domain"] = [4.0, 1.0]
    with pytest.raises(ValidationError, match="domain"):
        PipelineConfig.model_validate(raw)


def test_schema_rejects_duplicate_ws_id() -> None:
    raw = _raw_default_config()
    raw["exercises"][1]["ws_id"] = raw["exercises"][0]["ws_id"]
    with pytest.raises(ValidationError, match="Duplicate ws_id"):
        PipelineConfig.model_validate(raw)


@pytest.mark.parametrize(
    "bad_expr",
    [
        "2*sin(",
        "x + y",
        "sqrt(-10 - x**2)",
    ],
)
def test_schema_rejects_invalid_sympy_expression(bad_expr: str) -> None:
    raw = _raw_default_config()
    _first_math_exercise(raw)["math"]["expr"] = bad_expr
    with pytest.raises(ValidationError):
        PipelineConfig.model_validate(raw)


def test_schema_rejects_curve_exceeding_y_axis_range() -> None:
    raw = _raw_default_config()
    _first_math_exercise(raw)["math"]["y_axis_range"] = [-0.5, 1.2]
    with pytest.raises(ValidationError, match="y_axis_range"):
        PipelineConfig.model_validate(raw)


def test_schema_rejects_plot_colliding_with_a15_corners_or_margin() -> None:
    raw = _raw_default_config()
    # Huge axis range extends into the 15 mm safety margin & A1.5 corners
    _first_math_exercise(raw)["math"]["x_axis_range"] = [-9.0, 9.0]
    with pytest.raises(ValidationError):
        PipelineConfig.model_validate(raw)

    raw_corner = copy.deepcopy(_raw_default_config())
    # Wide + tall box overlapping bottom/top A1.5 corner exclusion zones
    _first_math_exercise(raw_corner)["math"]["x_axis_range"] = [-6.5, 6.5]
    _first_math_exercise(raw_corner)["math"]["y_axis_range"] = [-3.0, 4.0]
    with pytest.raises(ValidationError, match="corner|safe core"):
        PipelineConfig.model_validate(raw_corner)


# ---------------------------------------------------------------------------
# 3. Graph Plotter & Label Collision Avoidance Tests
# ---------------------------------------------------------------------------

def test_sample_display_curve_handles_bounded_radical_and_y_limits() -> None:
    # Radical domain ends at x=2: must not produce flat zero line past x=2
    x_ws05, y_ws05 = sample_display_curve("sqrt(4 - x**2)", (-2.0, 2.0), (-3.0, 3.0), (-0.5, 3.0))
    assert float(x_ws05[-1]) <= 2.0
    assert np.all(np.isfinite(y_ws05))

    # WS-02 goes negative after pi: extension must stop before leaving y_axis_range
    _, y_ws02 = sample_display_curve("2*sin(x)", (0.0, math.pi), (-0.5, 4.2), (-0.5, 3.0))
    assert float(np.min(y_ws02)) >= -0.5

    # WS-04 grows rapidly: extension must stop before exceeding y_axis_range
    _, y_ws04 = sample_display_curve("0.25*x**2", (0.0, 4.0), (-0.5, 5.2), (-0.5, 4.6))
    assert float(np.max(y_ws04)) <= 4.6


def test_h_label_avoids_y_axis_on_symmetric_domain() -> None:
    h_pos = choose_h_label_position("sqrt(4 - x**2)", (-2.0, 2.0), (-3.0, 3.0))
    assert h_pos is not None
    assert abs(h_pos[0]) >= 0.55


def test_label_collision_avoidance_for_all_exercises_and_decreasing_curve() -> None:
    cfg = load_config(DEFAULT_CONFIG_PATH)
    cases = [
        (
            ex.ws_id,
            ex.math.expr,
            ex.math.domain,
            ex.math.x_axis_range,
            ex.math.y_axis_range,
            ex.math.label_latex,
            float(ex.math.unit_scale_mm or cfg.global_config.unit_scale_mm),
            ex.math.expr2,
        )
        for ex in cfg.exercises
        if ex.math is not None
    ]
    cases.append(
        ("DEC-TEST", "3.2 - 0.55*x", (0.0, 4.0), (-0.5, 5.0), (-0.5, 4.0), "$y = 3.2 - 0.55x$", 10.0, None)
    )

    for name, expr, domain, x_rng, y_rng, label, unit_mm, expr2 in cases:
        x_curve, y_curve = sample_display_curve(expr, domain, x_rng, y_rng)
        extra_curves = [sample_display_curve(expr2, domain, x_rng, y_rng)] if expr2 else None
        h_pos = choose_h_label_position(expr, domain, x_rng, expr2_str=expr2)
        lx, ly = choose_label_position(
            x_curve,
            y_curve,
            x_rng[0],
            x_rng[1],
            y_rng[0],
            y_rng[1],
            label_latex=label,
            domain=domain,
            h_pos=h_pos,
            unit_scale_mm=unit_mm,
            extra_curves=extra_curves,
        )
        bw, bh = _estimate_label_box_units(label, unit_scale_mm=unit_mm)
        box = (lx - bw / 2.0, ly - bh / 2.0, lx + bw / 2.0, ly + bh / 2.0)
        scale = 10.0 / unit_mm

        assert box[0] >= x_rng[0], f"{name}: label left edge clipped"
        assert box[2] <= x_rng[1], f"{name}: label right edge clipped"
        assert box[1] >= y_rng[0], f"{name}: label bottom edge clipped"
        assert box[3] <= y_rng[1], f"{name}: label top edge clipped"

        dist_curve = float(np.min(_point_to_box_distance(x_curve, y_curve, box)))
        assert dist_curve >= 0.12 * scale - 1e-6, f"{name}: label collides with curve (dist={dist_curve:.3f})"

        if h_pos is not None:
            assert math.hypot(lx - h_pos[0], ly - h_pos[1]) >= 0.45 * scale - 1e-6, f"{name}: label too close to (H)"


# ---------------------------------------------------------------------------
# 4. End-to-End Build, PNG Margin, QA Gate & Unity Offset Tests
# ---------------------------------------------------------------------------

def test_end_to_end_build_outputs_and_unity_calibration(tmp_path: Path) -> None:
    cfg = load_config(DEFAULT_CONFIG_PATH)
    result = build_pipeline(DEFAULT_CONFIG_PATH, tmp_path)
    artifacts = result["artifacts"]
    qa = result["qa"]

    n_ex = len(cfg.exercises)
    assert len(artifacts["png_paths"]) == n_ex
    assert len(artifacts["svg_paths"]) == n_ex
    assert len(artifacts["pdf_paths"]) == n_ex
    assert artifacts["combined_pdf_path"].exists()
    assert artifacts["manifest_path"].exists()
    assert result["qa_path"].exists()

    # Check every PNG: exact 2126x1594 px, RGB, < 2.25 MB, clean 15 mm white border
    g = cfg.global_config
    margin_px = int(math.floor((g.safety_margin_mm / MM_PER_INCH) * g.dpi))
    for png_path in artifacts["png_paths"]:
        assert png_path.exists()
        assert png_path.stat().st_size < 2.25 * 1024 * 1024
        with Image.open(png_path) as im:
            assert im.size == (2126, 1594)
            assert im.mode == "RGB"
            dpi_x, dpi_y = im.info.get("dpi", (0, 0))
            assert round(dpi_x) == 300 and round(dpi_y) == 300
            gray = np.asarray(im.convert("L"), dtype=np.uint8)
            assert int(gray[:margin_px, :].min()) >= 250
            assert int(gray[-margin_px:, :].min()) >= 250
            assert int(gray[:, :margin_px].min()) >= 250
            assert int(gray[:, -margin_px:].min()) >= 250

    for svg_path in artifacts["svg_paths"]:
        assert svg_path.exists() and svg_path.stat().st_size > 0
    for pdf_path in artifacts["pdf_paths"]:
        assert pdf_path.exists() and pdf_path.stat().st_size > 0

    for target_qa in qa["targets"]:
        assert target_qa["size_ok"] is True
        assert target_qa["margin_15mm_clean"] is True
        if HAS_OPENCV:
            assert target_qa["features_ok"] is True

    # Verify Unity manifest coordinate math (< 0.0005 m tolerance)
    manifest = json.loads(artifacts["manifest_path"].read_text(encoding="utf-8"))
    assert manifest["schemaVersion"] == "1.0"
    assert manifest["cornerStyle"] == "A1.5"
    assert len(manifest["worksheets"]) == n_ex

    half_w_mm = g.target_width_mm / 2.0
    half_h_mm = g.target_height_mm / 2.0
    ex_by_id = {ex.ws_id: ex for ex in cfg.exercises}
    for ws in manifest["worksheets"]:
        ex_cfg = ex_by_id[ws["ws_id"]]
        expected_unit_m = (ex_cfg.math.unit_scale_mm if (ex_cfg.math and ex_cfg.math.unit_scale_mm) else g.unit_scale_mm) / 1000.0
        assert ws["unitScaleMeters"] == pytest.approx(expected_unit_m, abs=1e-6)
        expected_samples = 0 if ex_cfg.math is None else 41
        assert len(ws["curveSamples"]) == expected_samples
        if ex_cfg.math and ex_cfg.math.expr2:
            assert len(ws["curve2Samples"]) == 41

        ox_mm, oy_mm = ws["originTargetMm"]
        expected_x_m = (ox_mm - half_w_mm) / 1000.0
        expected_z_m = (oy_mm - half_h_mm) / 1000.0
        actual = ws["originOffsetMeters"]

        assert abs(actual["x"] - expected_x_m) < 0.0005
        assert actual["y"] == 0.0
        assert abs(actual["z"] - expected_z_m) < 0.0005


def test_default_hides_region_h_and_allows_opt_in(tmp_path: Path) -> None:
    # Default config: show_region_h == False -> no hatch, no dashed bounds, no (H)
    out_default = tmp_path / "default"
    build_pipeline(DEFAULT_CONFIG_PATH, out_default)
    ws01_svg = (out_default / "targets" / "WS-01.svg").read_text(encoding="utf-8")
    assert "(H)" not in ws01_svg
    assert "<pattern " not in ws01_svg
    assert "stroke-dasharray" not in ws01_svg

    # Opt-in backwards compatibility: show_region_h == True -> draws hatch, dashed bounds, (H)
    raw = _raw_default_config()
    raw["global_config"]["show_region_h"] = True
    opt_cfg_path = tmp_path / "with_h.json"
    opt_cfg_path.write_text(json.dumps(raw, ensure_ascii=False), encoding="utf-8")

    out_with_h = tmp_path / "with_h"
    build_pipeline(opt_cfg_path, out_with_h)
    ws01_h_svg = (out_with_h / "targets" / "WS-01.svg").read_text(encoding="utf-8")
    assert "(H)" in ws01_h_svg
    assert "<pattern " in ws01_h_svg

    # Exercise with non-zero boundary height also draws dashed boundary lines
    raw_dash = _raw_default_config()
    raw_dash["global_config"]["show_region_h"] = True
    raw_dash["exercises"][1]["math"]["expr"] = "0.5*x + 0.5"
    raw_dash["exercises"][1]["math"]["exact_volume"] = 8.37758
    dash_cfg_path = tmp_path / "with_h_dash.json"
    dash_cfg_path.write_text(json.dumps(raw_dash, ensure_ascii=False), encoding="utf-8")
    out_dash = tmp_path / "with_h_dash"
    build_pipeline(dash_cfg_path, out_dash)
    ws02_h_svg = (out_dash / "targets" / "WS-02.svg").read_text(encoding="utf-8")
    assert "(H)" in ws02_h_svg
    assert "stroke-dasharray" in ws02_h_svg
    assert "<pattern " in ws02_h_svg


def test_ws00_spec_blueprint_outputs_and_isolation(tmp_path: Path) -> None:
    cfg = load_config(DEFAULT_CONFIG_PATH)
    result = build_pipeline(DEFAULT_CONFIG_PATH, tmp_path)
    spec_paths = result["artifacts"]["spec_paths"]

    svg_path = spec_paths["svg"]
    png_path = spec_paths["png"]
    pdf_path = spec_paths["pdf"]
    assert svg_path == tmp_path / "spec" / "WS-00.svg"
    assert png_path == tmp_path / "spec" / "WS-00.png"
    assert pdf_path == tmp_path / "spec" / "WS-00_A4.pdf"
    assert svg_path.exists() and svg_path.stat().st_size > 0
    assert pdf_path.exists() and pdf_path.stat().st_size > 0

    g = cfg.global_config
    expected_w = int(round(((g.target_width_mm + 44.0) / MM_PER_INCH) * g.dpi))
    expected_h = int(round(((g.target_height_mm + 44.0) / MM_PER_INCH) * g.dpi))
    with Image.open(png_path) as im:
        assert im.mode == "RGB"
        assert im.size == (expected_w, expected_h)
        dpi_x, dpi_y = im.info.get("dpi", (0, 0))
        assert round(dpi_x) == g.dpi and round(dpi_y) == g.dpi

    svg_text = svg_path.read_text(encoding="utf-8")
    for expected_token in ("180.0", "135.0", "15.0", "61.8", "62.5", "-0.0282", "-0.0050"):
        assert expected_token in svg_text

    # WS-00 must stay isolated from targets, worksheets, and Unity manifest
    assert not (tmp_path / "targets" / "WS-00.png").exists()
    assert not (tmp_path / "targets" / "WS-00.svg").exists()
    assert not (tmp_path / "worksheets" / "WS-00_A4.pdf").exists()
    manifest = json.loads((tmp_path / "unity" / "manifest.json").read_text(encoding="utf-8"))
    assert all(ws["ws_id"] != "WS-00" for ws in manifest["worksheets"])
