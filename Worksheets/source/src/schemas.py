from __future__ import annotations

import json
from pathlib import Path
import re
from typing import Any, Dict, List, Literal, Optional, Tuple

import numpy as np
from pydantic import BaseModel, ConfigDict, Field, field_validator, model_validator
import sympy as sp

MM_PER_INCH = 25.4
PT_PER_MM = 72.0 / MM_PER_INCH
A4_WIDTH_MM = 210.0
A4_HEIGHT_MM = 297.0

_HEX_COLOR_RE = re.compile(r"^#[0-9A-Fa-f]{6}$")


def mm_to_pt(mm: float) -> float:
    """Convert millimeters to typographic points (1 pt = 1/72 in)."""
    return mm * PT_PER_MM


def parse_sympy_expression(expr_str: str) -> Tuple[sp.Symbol, sp.Expr]:
    """Parse a SymPy expression in a single real variable `x`."""
    x_sym = sp.Symbol("x", real=True)
    try:
        parsed = sp.sympify(expr_str, locals={"x": x_sym})
    except (sp.SympifyError, TypeError, ValueError, SyntaxError) as exc:
        raise ValueError(f"Invalid SymPy expression {expr_str!r}: {exc}") from exc

    if not isinstance(parsed, sp.Expr):
        raise ValueError(f"Expression {expr_str!r} must evaluate to a scalar SymPy expression.")

    unknown = [s.name for s in parsed.free_symbols if s.name != "x"]
    if unknown:
        raise ValueError(f"Expression {expr_str!r} contains unsupported symbol(s): {sorted(unknown)}")
    return x_sym, parsed


def evaluate_expression(expr_str: str, x_vals: np.ndarray, *, strict: bool = False) -> np.ndarray:
    """Evaluate `expr_str` over `x_vals` as real floats."""
    x_sym, parsed = parse_sympy_expression(expr_str)
    func = sp.lambdify(x_sym, parsed, modules=["numpy"])
    with np.errstate(invalid="ignore", divide="ignore"):
        raw = func(x_vals)

    arr = np.asarray(raw)
    if arr.ndim == 0:
        arr = np.full(x_vals.shape, arr.item(), dtype=arr.dtype)

    if np.iscomplexobj(arr):
        if strict and np.any(np.abs(np.imag(arr)) > 1e-7):
            raise ValueError(f"Expression {expr_str!r} yields complex values inside the domain.")
        if strict and np.any(~np.isfinite(np.real(arr))):
            raise ValueError(f"Expression {expr_str!r} yields non-finite values inside the domain.")
        real_arr = np.where(np.abs(np.imag(arr)) <= 1e-7, np.real(arr), np.nan).astype(float)
    else:
        real_arr = np.asarray(arr, dtype=float)
        if strict and not np.all(np.isfinite(real_arr)):
            raise ValueError(f"Expression {expr_str!r} yields NaN or Inf inside the domain.")

    return real_arr if strict else np.nan_to_num(real_arr, nan=0.0)


def compute_plot_layout(
    x_axis_range: Tuple[float, float],
    y_axis_range: Tuple[float, float],
    cfg: "GlobalConfig | Dict[str, Any]",
    unit_scale_mm: Optional[float] = None,
) -> Dict[str, float]:
    """Compute target-space mm origin (O) and plot bounding box in target mm."""
    if isinstance(cfg, dict):
        w_mm = float(cfg["target_width_mm"])
        h_mm = float(cfg["target_height_mm"])
        default_unit = float(cfg["unit_scale_mm"])
    else:
        w_mm = cfg.target_width_mm
        h_mm = cfg.target_height_mm
        default_unit = cfg.unit_scale_mm

    unit = float(unit_scale_mm) if unit_scale_mm is not None else default_unit

    x_min, x_max = x_axis_range
    y_min, y_max = y_axis_range

    # Shift slightly right/down from geometric center to balance top-left WS-ID badge.
    core_cx = (w_mm / 2.0) + 7.0
    core_cy = (h_mm / 2.0) - 4.5
    x_origin_mm = core_cx - ((x_min + x_max) / 2.0) * unit
    y_origin_mm = core_cy - ((y_min + y_max) / 2.0) * unit

    return {
        "core_cx_mm": core_cx,
        "core_cy_mm": core_cy,
        "x_origin_mm": x_origin_mm,
        "y_origin_mm": y_origin_mm,
        "plot_x0_mm": x_origin_mm + x_min * unit,
        "plot_x1_mm": x_origin_mm + x_max * unit,
        "plot_y0_mm": y_origin_mm + y_min * unit,
        "plot_y1_mm": y_origin_mm + y_max * unit,
    }


def _boxes_overlap(a: Tuple[float, float, float, float], b: Tuple[float, float, float, float]) -> bool:
    ax0, ay0, ax1, ay1 = a
    bx0, by0, bx1, by1 = b
    return not (ax1 <= bx0 or bx1 <= ax0 or ay1 <= by0 or by1 <= ay0)


class ColorPalette(BaseModel):
    model_config = ConfigDict(extra="forbid")

    background: str
    corner_line: str
    corner_poly: str
    axis: str
    curve: str
    hatch: str
    text: str
    muted: str

    @field_validator("*")
    @classmethod
    def _validate_hex(cls, value: str) -> str:
        if not _HEX_COLOR_RE.match(value):
            raise ValueError(f"Color {value!r} must be a 6-digit hex color like #FFFFFF.")
        return value


class GlobalConfig(BaseModel):
    model_config = ConfigDict(extra="forbid")

    target_width_mm: float = Field(gt=0)
    target_height_mm: float = Field(gt=0)
    dpi: int = Field(gt=0)
    safety_margin_mm: float = Field(gt=0)
    unit_scale_mm: float = Field(gt=0)
    corner_style: str = Field(min_length=1)
    corner_arm_mm: float = Field(gt=0)
    main_stroke_mm: float = Field(gt=0)
    inner_stroke_mm: float = Field(gt=0)
    stroke_center_gap_mm: float = Field(gt=0)
    step_depth_mm: float = Field(ge=0)
    polygon_size_mm: float = Field(gt=0)
    extra_long_arm_notch: bool = False
    show_region_h: bool = False
    colors: ColorPalette

    @model_validator(mode="after")
    def _validate_geometry(self) -> "GlobalConfig":
        if self.safety_margin_mm * 2.0 >= min(self.target_width_mm, self.target_height_mm):
            raise ValueError("safety_margin_mm leaves no drawable area inside target dimensions.")
        if self.safety_margin_mm / self.target_width_mm < 0.08:
            raise ValueError(
                f"safety_margin_mm ({self.safety_margin_mm} mm) must be >= 8% of target_width_mm ({self.target_width_mm} mm)."
            )
        if self.inner_stroke_mm >= self.main_stroke_mm:
            raise ValueError("inner_stroke_mm must be thinner than main_stroke_mm.")
        return self


class MathSpec(BaseModel):
    model_config = ConfigDict(extra="forbid")

    exercise_type: Literal["area", "volume", "area_and_volume"] = "volume"
    expr: str = Field(min_length=1)
    label_latex: str = Field(min_length=1)
    expr2: Optional[str] = None
    label2_latex: Optional[str] = None
    domain_text: str = Field(min_length=1)
    domain: Tuple[float, float]
    x_axis_range: Tuple[float, float]
    y_axis_range: Tuple[float, float]
    unit_scale_mm: Optional[float] = Field(default=None, gt=0)
    x_ticks: List[float]
    y_ticks: List[float]
    special_x_labels: Dict[str, str] = Field(default_factory=dict)
    area_formula_latex: Optional[str] = None
    volume_formula_latex: Optional[str] = None
    step_hint_latex: str = Field(min_length=1)
    exact_area: Optional[float] = Field(default=None, gt=0)
    exact_volume: Optional[float] = Field(default=None, gt=0)

    @model_validator(mode="after")
    def _validate_math(self) -> "MathSpec":
        a, b = self.domain
        if a >= b:
            raise ValueError(f"domain[0] ({a}) must be strictly less than domain[1] ({b}).")

        x_min, x_max = self.x_axis_range
        y_min, y_max = self.y_axis_range
        if x_min >= x_max:
            raise ValueError(f"x_axis_range[0] ({x_min}) must be < x_axis_range[1] ({x_max}).")
        if y_min >= y_max:
            raise ValueError(f"y_axis_range[0] ({y_min}) must be < y_axis_range[1] ({y_max}).")

        if a < x_min - 1e-9 or b > x_max + 1e-9:
            raise ValueError(
                f"domain [{a}, {b}] must lie within x_axis_range [{x_min}, {x_max}]."
            )

        span = b - a
        eps = min(1e-7, span * 1e-4)
        sample_x = np.linspace(a + eps, b - eps, 257)
        if a < 0.0 < b:
            sample_x = np.unique(np.concatenate([sample_x, np.array([0.0])]))

        for curve_idx, expr_item in enumerate((self.expr, self.expr2), start=1):
            if expr_item is None:
                continue
            y_vals = evaluate_expression(expr_item, sample_x, strict=True)
            y_lo = float(np.min(y_vals))
            y_hi = float(np.max(y_vals))
            if y_lo < y_min - 1e-6 or y_hi > y_max + 1e-6:
                raise ValueError(
                    f"Curve #{curve_idx} values [{y_lo:.4f}, {y_hi:.4f}] exceed y_axis_range [{y_min}, {y_max}]."
                )

        if self.expr2 is not None and not self.label2_latex:
            raise ValueError("label2_latex must be provided when expr2 is set.")

        if self.exercise_type in ("area", "area_and_volume") and self.exact_area is None:
            raise ValueError(f"exact_area is required for exercise_type={self.exercise_type!r}.")
        if self.exercise_type in ("volume", "area_and_volume"):
            if self.exact_volume is None:
                raise ValueError(f"exact_volume is required for exercise_type={self.exercise_type!r}.")
            if not self.volume_formula_latex:
                raise ValueError(f"volume_formula_latex is required for exercise_type={self.exercise_type!r}.")
        return self


class PoeContent(BaseModel):
    model_config = ConfigDict(extra="forbid")

    predict_prompt: str = Field(min_length=1)
    observe_checks: List[str] = Field(min_length=1)


class ExerciseConfig(BaseModel):
    model_config = ConfigDict(extra="forbid")

    ws_id: str = Field(min_length=1)
    index: int = Field(ge=1)
    sheet_label: str = Field(min_length=1)
    title: str = Field(min_length=1)
    math: Optional[MathSpec] = None
    poe_content: PoeContent

    @field_validator("math", mode="before")
    @classmethod
    def _empty_math_dict_to_none(cls, value: Any) -> Any:
        # Allow `"math": {}` in config for marker-only sheets without a graph.
        return None if value == {} else value


class PipelineConfig(BaseModel):
    model_config = ConfigDict(extra="forbid")

    global_config: GlobalConfig
    exercises: List[ExerciseConfig] = Field(min_length=1)

    @model_validator(mode="after")
    def _validate_cross_constraints(self) -> "PipelineConfig":
        seen_ids: set[str] = set()
        seen_indices: set[int] = set()
        cfg = self.global_config
        margin = cfg.safety_margin_mm
        arm_reach = cfg.corner_arm_mm + 2.0
        corner_pad = 2.0

        corner_zones = [
            (
                margin,
                cfg.target_height_mm - margin - arm_reach - corner_pad,
                margin + arm_reach + corner_pad,
                cfg.target_height_mm - margin,
            ),
            (
                cfg.target_width_mm - margin - arm_reach - corner_pad,
                cfg.target_height_mm - margin - arm_reach - corner_pad,
                cfg.target_width_mm - margin,
                cfg.target_height_mm - margin,
            ),
            (
                cfg.target_width_mm - margin - arm_reach - corner_pad,
                margin,
                cfg.target_width_mm - margin,
                margin + arm_reach + corner_pad,
            ),
            (
                margin,
                margin,
                margin + arm_reach + corner_pad,
                margin + arm_reach + corner_pad,
            ),
        ]

        safe_inner_x0 = margin + 2.0
        safe_inner_x1 = cfg.target_width_mm - margin - 2.0
        safe_inner_y0 = margin + 2.0
        safe_inner_y1 = cfg.target_height_mm - margin - 2.0

        for ex in self.exercises:
            if ex.ws_id in seen_ids:
                raise ValueError(f"Duplicate ws_id detected: {ex.ws_id!r}.")
            seen_ids.add(ex.ws_id)

            if ex.index in seen_indices:
                raise ValueError(f"Duplicate exercise index detected: {ex.index}.")
            seen_indices.add(ex.index)

            if ex.math is None:
                continue

            layout = compute_plot_layout(
                ex.math.x_axis_range,
                ex.math.y_axis_range,
                cfg,
                unit_scale_mm=ex.math.unit_scale_mm,
            )
            plot_box = (
                layout["plot_x0_mm"],
                layout["plot_y0_mm"],
                layout["plot_x1_mm"],
                layout["plot_y1_mm"],
            )
            if (
                plot_box[0] < safe_inner_x0
                or plot_box[2] > safe_inner_x1
                or plot_box[1] < safe_inner_y0
                or plot_box[3] > safe_inner_y1
            ):
                raise ValueError(
                    f"{ex.ws_id}: plot box {plot_box} exceeds safe core "
                    f"[{safe_inner_x0}, {safe_inner_y0}, {safe_inner_x1}, {safe_inner_y1}]."
                )

            for idx, cz in enumerate(corner_zones):
                if _boxes_overlap(plot_box, cz):
                    raise ValueError(
                        f"{ex.ws_id}: plot box {plot_box} collides with A1.5 corner zone #{idx} {cz}."
                    )

        return self


def load_config(config_path: Path) -> PipelineConfig:
    """Load and validate an exercises configuration JSON file."""
    raw = json.loads(Path(config_path).read_text(encoding="utf-8"))
    return PipelineConfig.model_validate(raw)
