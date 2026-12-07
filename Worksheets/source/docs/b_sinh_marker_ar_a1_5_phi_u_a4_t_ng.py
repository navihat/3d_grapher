#!/usr/bin/env python3
"""
Vuforia AR Marker (Style A1.5) & Grade 12 Math POE Worksheet Generator.

Style A1.5:
- 4 corners only, inside 15 mm safety margin (8.3% of 180 mm width).
- Double hairline stepped L-brackets (outer 0.9 mm, inner 0.45 mm, center gap 2.1 mm).
- 3 crisp micro-polygons (3.8 mm, #1E1E1E) tucked inside each corner elbow.
- NO ruler ticks, NO heavy black QR blocks, NO thin gray connecting frame.
- Synchronized outputs:
    1. out/targets/<ws_id>.png  (300 DPI, 2126x1594 px, RGB 24-bit, < 2.25 MB)
    2. out/targets/<ws_id>.svg  (Pure vector target)
    3. out/worksheets/<ws_id>_A4.pdf & All_Worksheets_A4.pdf (1:1 physical scale + POE + 5cm ruler)
    4. out/unity/manifest.json  (Auto-calibration offsets for Unity GraphRoot)
    5. OpenCV Pre-flight QA report (FAST corner count, 15mm white border, ORB cross-similarity)

Dependencies:
    pip install numpy sympy matplotlib pillow opencv-python
"""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path
from typing import Any, Dict, List, Tuple

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.backends.backend_pdf import PdfPages
from matplotlib.patches import Polygon as MplPolygon
import numpy as np
from PIL import Image
import sympy as sp

try:
    import cv2
    HAS_OPENCV = True
except ImportError:
    HAS_OPENCV = False


MM_PER_INCH = 25.4
PT_PER_MM = 72.0 / MM_PER_INCH
A4_WIDTH_MM = 210.0
A4_HEIGHT_MM = 297.0


def mm_to_pt(mm: float) -> float:
    return mm * PT_PER_MM


# ---------------------------------------------------------------------------
# 1. Deterministic 16-bit Codebook (Hamming >= 5 & Rotational Asymmetry)
# ---------------------------------------------------------------------------

def _rotate_nibbles(code: int, shift: int) -> int:
    nibbles = [(code >> (4 * i)) & 0xF for i in range(4)]
    rotated = nibbles[shift:] + nibbles[:shift]
    out = 0
    for i, nib in enumerate(rotated):
        out |= (nib << (4 * i))
    return out


def _hamming(a: int, b: int) -> int:
    return bin(a ^ b).count("1")


def _is_rotationally_asymmetric(code: int) -> bool:
    rotations = {_rotate_nibbles(code, s) for s in range(4)}
    if len(rotations) < 4:
        return False
    # Also ensure nibbles are not all identical or trivially symmetric
    nibbles = [(code >> (4 * i)) & 0xF for i in range(4)]
    return len(set(nibbles)) >= 3


def generate_codebook(count: int, min_hamming: int = 5) -> List[int]:
    """Deterministically select `count` 16-bit codes with rotational asymmetry and min Hamming distance."""
    selected: List[int] = []
    # Deterministic step walk across 16-bit space for rich visual spread
    candidate = 0x1A5E
    step = 0x2B73
    attempts = 0
    while len(selected) < count and attempts < 65536:
        attempts += 1
        candidate = (candidate + step) & 0xFFFF
        if not _is_rotationally_asymmetric(candidate):
            continue
        ok = True
        for prev in selected:
            for s in range(4):
                if _hamming(candidate, _rotate_nibbles(prev, s)) < min_hamming:
                    ok = False
                    break
            if not ok:
                break
        if ok:
            selected.append(candidate)

    if len(selected) < count:
        raise RuntimeError(f"Could not allocate {count} codes with Hamming >= {min_hamming}.")
    return selected


# ---------------------------------------------------------------------------
# 2. Corner Geometry Engine (Style A1.5)
# ---------------------------------------------------------------------------

def _corner_to_target(
    u: float,
    v: float,
    corner_idx: int,
    w_mm: float,
    h_mm: float,
    margin_mm: float,
    offset_x: float = 0.0,
    offset_y: float = 0.0,
) -> Tuple[float, float]:
    """
    Transform local corner coords (u >= 0 horizontal inward, v >= 0 vertical inward)
    to target coordinates (bottom-left origin, in mm).
    corner_idx: 0=TL, 1=TR, 2=BR, 3=BL.
    """
    if corner_idx == 0:  # Top-Left
        x = margin_mm + u
        y = (h_mm - margin_mm) - v
    elif corner_idx == 1:  # Top-Right
        x = (w_mm - margin_mm) - u
        y = (h_mm - margin_mm) - v
    elif corner_idx == 2:  # Bottom-Right
        x = (w_mm - margin_mm) - u
        y = margin_mm + v
    else:  # Bottom-Left
        x = margin_mm + u
        y = margin_mm + v
    return x + offset_x, y + offset_y


def _make_micro_polygon(cx: float, cy: float, size: float, shape_code: int) -> List[Tuple[float, float]]:
    """Return local (u, v) vertices for a crisp micro-polygon centered at (cx, cy)."""
    r = size / 2.0
    mode = shape_code % 5
    if mode == 0:  # Right triangle pointing toward elbow (-u, -v)
        return [(cx - r, cy - r), (cx + r, cy - r), (cx - r, cy + r)]
    if mode == 1:  # Right triangle pointing outward (+u, +v)
        return [(cx + r, cy + r), (cx - r, cy + r), (cx + r, cy - r)]
    if mode == 2:  # Right triangle pointing (+u, -v)
        return [(cx + r, cy - r), (cx - r, cy - r), (cx + r, cy + r)]
    if mode == 3:  # Right triangle pointing (-u, +v)
        return [(cx - r, cy + r), (cx + r, cy + r), (cx - r, cy - r)]
    # mode == 4: Crisp rotated diamond
    rd = r * 1.05
    return [(cx, cy - rd), (cx + rd, cy), (cx, cy + rd), (cx - rd, cy)]


def draw_a15_corners(
    ax: plt.Axes,
    code16: int,
    cfg: Dict[str, Any],
    offset_x: float = 0.0,
    offset_y: float = 0.0,
) -> None:
    """Draw the 4 asymmetric A1.5 corners (double hairline stepped L + 3 micro polygons)."""
    w_mm = cfg["target_width_mm"]
    h_mm = cfg["target_height_mm"]
    margin_mm = cfg["safety_margin_mm"]
    arm_mm = cfg["corner_arm_mm"]
    main_lw = mm_to_pt(cfg["main_stroke_mm"])
    inner_lw = mm_to_pt(cfg["inner_stroke_mm"])
    gap_mm = cfg["stroke_center_gap_mm"]
    step_d = cfg["step_depth_mm"]
    poly_sz = cfg["polygon_size_mm"]
    c_line = cfg["colors"]["corner_line"]
    c_poly = cfg["colors"]["corner_poly"]

    base = 2.0  # Keeps outward step (base - step_d = 0.2 mm) strictly inside the 15 mm safety margin
    inner = base + gap_mm  # 4.1 mm

    for c_idx in range(4):
        nibble = (code16 >> (4 * c_idx)) & 0xF
        b0 = (nibble >> 0) & 1  # Horizontal step position
        b1 = (nibble >> 1) & 1  # Vertical step position
        b2 = (nibble >> 2) & 1  # Step direction inversion
        b3 = (nibble >> 3) & 1  # Micro-polygon layout variant

        # Asymmetric arm lengths slightly varied per corner for extra scale diversity
        arm_u = arm_mm + (2.0 if (c_idx % 2 == 0) else 0.0)
        arm_v = arm_mm + (2.0 if (c_idx % 2 == 1) else 0.0)

        # Horizontal step interval along u
        u1, u2 = (7.2, 13.0) if b0 == 0 else (10.8, 16.8)
        # Vertical step interval along v
        v1, v2 = (7.2, 13.0) if b1 == 0 else (10.8, 16.8)

        # Step offsets (always perpendicular, opposite directions across the two arms)
        du = -step_d if b2 == 0 else +step_d
        dv = +step_d if b2 == 0 else -step_d

        # Outer main stepped polyline
        outer_pts_local = [
            (base, arm_v),
            (base, v2),
            (base + dv, v2),
            (base + dv, v1),
            (base, v1),
            (base, base),
            (u1, base),
            (u1, base + du),
            (u2, base + du),
            (u2, base),
            (arm_u, base),
        ]

        # Inner parallel hairline stepped polyline (ends 2 mm shorter for clean drafting finish)
        inner_pts_local = [
            (inner, arm_v - 2.0),
            (inner, v2),
            (inner + dv, v2),
            (inner + dv, v1),
            (inner, v1),
            (inner, inner),
            (u1, inner),
            (u1, inner + du),
            (u2, inner + du),
            (u2, inner),
            (arm_u - 2.0, inner),
        ]

        ox, oy = zip(*[
            _corner_to_target(u, v, c_idx, w_mm, h_mm, margin_mm, offset_x, offset_y)
            for u, v in outer_pts_local
        ])
        ix, iy = zip(*[
            _corner_to_target(u, v, c_idx, w_mm, h_mm, margin_mm, offset_x, offset_y)
            for u, v in inner_pts_local
        ])

        ax.plot(ox, oy, color=c_line, linewidth=main_lw, solid_joinstyle="miter", solid_capstyle="butt", zorder=5)
        ax.plot(ix, iy, color=c_line, linewidth=inner_lw, solid_joinstyle="miter", solid_capstyle="butt", zorder=5)

        # 3 crisp micro-polygons inside the elbow (safe from inner stepped line max reach = 5.9 mm)
        if b3 == 0:
            poly_centers = [(9.4, 9.4), (14.8, 9.3), (9.3, 14.8)]
        else:
            poly_centers = [(9.6, 9.6), (15.4, 9.5), (9.5, 15.4)]

        shape_codes = [
            (c_idx + b0 * 2 + b3) % 5,
            (c_idx * 2 + b1 + 1) % 5,
            (c_idx + b2 * 3 + 2) % 5,
        ]
        poly_sizes = [poly_sz * 1.05, poly_sz * 0.92, poly_sz * 0.92]

        for (pu, pv), scode, psz in zip(poly_centers, shape_codes, poly_sizes):
            local_verts = _make_micro_polygon(pu, pv, psz, scode)
            target_verts = [
                _corner_to_target(u, v, c_idx, w_mm, h_mm, margin_mm, offset_x, offset_y)
                for u, v in local_verts
            ]
            patch = MplPolygon(target_verts, closed=True, facecolor=c_poly, edgecolor="none", zorder=6)
            ax.add_patch(patch)


# ---------------------------------------------------------------------------
# 3. Math Plotter & Label Collision Avoidance
# ---------------------------------------------------------------------------

def evaluate_expression(expr_str: str, x_vals: np.ndarray) -> np.ndarray:
    x_sym = sp.Symbol("x", real=True)
    expr = sp.sympify(expr_str)
    func = sp.lambdify(x_sym, expr, modules=["numpy"])
    with np.errstate(invalid="ignore", divide="ignore"):
        y_vals = np.asarray(func(x_vals), dtype=float)
    if y_vals.ndim == 0:
        y_vals = np.full_like(x_vals, float(y_vals))
    return np.nan_to_num(y_vals, nan=0.0)


def _choose_label_position(
    x_curve: np.ndarray,
    y_curve: np.ndarray,
    x_min: float,
    x_max: float,
    y_min: float,
    y_max: float,
) -> Tuple[float, float]:
    """Select an unobstructed position near the curve for the y = f(x) label."""
    best_pt = (float(x_curve[len(x_curve) // 2]), float(y_curve[len(y_curve) // 2]) + 0.5)
    best_score = -1e9
    for frac in (0.68, 0.52, 0.78, 0.36):
        idx = int(frac * (len(x_curve) - 1))
        cx, cy = float(x_curve[idx]), float(y_curve[idx])
        for dy in (0.58, -0.65):
            cand_x = cx + 0.15
            cand_y = cy + dy
            if not (x_min + 0.4 <= cand_x <= x_max - 0.8 and y_min + 0.35 <= cand_y <= y_max - 0.2):
                continue
            # Prefer placement above curve and away from x-axis (y=0) and y-axis (x=0)
            dist_curve = float(np.min(np.hypot(x_curve - cand_x, y_curve - cand_y)))
            dist_x_axis = abs(cand_y)
            dist_y_axis = abs(cand_x)
            above_bonus = 0.25 if dy > 0 else 0.0
            score = dist_curve + 0.35 * min(dist_x_axis, 1.5) + 0.2 * min(dist_y_axis, 1.5) + above_bonus
            if score > best_score:
                best_score = score
                best_pt = (cand_x, cand_y)
    return best_pt


def draw_target_content(
    ax: plt.Axes,
    ex: Dict[str, Any],
    code16: int,
    cfg: Dict[str, Any],
    offset_x: float = 0.0,
    offset_y: float = 0.0,
) -> Dict[str, Any]:
    """
    Draw the complete 180x135 mm target content onto `ax` at (offset_x, offset_y) in mm.
    Returns calibration metadata (origin O in target mm, Unity offset in meters, curve samples).
    """
    w_mm = cfg["target_width_mm"]
    h_mm = cfg["target_height_mm"]
    unit = cfg["unit_scale_mm"]  # 10 mm = 1 unit
    colors = cfg["colors"]
    m = ex["math"]

    # 1. Draw A1.5 4 corners
    draw_a15_corners(ax, code16, cfg, offset_x=offset_x, offset_y=offset_y)

    # 2. Fifth auxiliary feature cluster: WS-ID & formula badge (top-left inside target, outside plot box)
    ax.text(
        offset_x + 36.5,
        offset_y + h_mm - 26.5,
        ex["ws_id"],
        fontsize=17,
        fontweight="bold",
        color=colors["text"],
        ha="left",
        va="top",
        zorder=7,
    )
    ax.text(
        offset_x + 36.5,
        offset_y + h_mm - 34.5,
        f"{m['label_latex']},  {m['domain_text']}",
        fontsize=9.5,
        color=colors["muted"],
        ha="left",
        va="top",
        zorder=7,
    )

    # 3. Auto-center the coordinate bounding box inside the clean core
    x_min, x_max = m["x_axis_range"]
    y_min, y_max = m["y_axis_range"]
    plot_w_mm = (x_max - x_min) * unit
    plot_h_mm = (y_max - y_min) * unit

    # Core center slightly shifted right/down to balance top-left WS-0x badge
    core_cx = 97.0
    core_cy = 63.0
    x_origin_mm = core_cx - ((x_min + x_max) / 2.0) * unit
    y_origin_mm = core_cy - ((y_min + y_max) / 2.0) * unit

    def to_mm(ux: float | np.ndarray, uy: float | np.ndarray):
        return offset_x + x_origin_mm + ux * unit, offset_y + y_origin_mm + uy * unit

    # 4. Draw shaded region (H) with crisp hatch
    a, b = float(m["domain"][0]), float(m["domain"][1])
    x_fill = np.linspace(a + 1e-7, b - 1e-7, 360)
    y_fill = evaluate_expression(m["expr"], x_fill)
    poly_x = np.concatenate([[a], x_fill, [b]])
    poly_y = np.concatenate([[0.0], y_fill, [0.0]])
    px_mm, py_mm = to_mm(poly_x, poly_y)

    hatch_poly = MplPolygon(
        np.column_stack([px_mm, py_mm]),
        closed=True,
        facecolor="none",
        edgecolor=colors["hatch"],
        hatch="////",
        linewidth=0.0,
        zorder=2,
    )
    ax.add_patch(hatch_poly)

    # Vertical dashed boundary lines at x=a and x=b where f(x) != 0
    for bound in (a, b):
        yb = float(evaluate_expression(m["expr"], np.array([bound + (1e-7 if bound == a else -1e-7)]))[0])
        if abs(yb) > 0.05:
            bx, by = to_mm(np.array([bound, bound]), np.array([0.0, yb]))
            ax.plot(bx, by, color=colors["axis"], linewidth=mm_to_pt(0.35), linestyle="--", zorder=3)

    # 5. Draw curve y = f(x) smoothly across domain (slightly extended if valid)
    curve_x_start = a
    curve_x_end = min(b + 0.55, x_max - 0.3) if "sqrt(4" not in m["expr"] else b
    x_curve = np.linspace(curve_x_start + 1e-7, curve_x_end - 1e-7, 420)
    y_curve = evaluate_expression(m["expr"], x_curve)
    cx_mm, cy_mm = to_mm(x_curve, y_curve)
    ax.plot(cx_mm, cy_mm, color=colors["curve"], linewidth=mm_to_pt(0.6), zorder=4)

    # 6. Draw Oxy axes with arrowheads (clean origin O, NO thick bullseye covering tangent)
    axis_lw = mm_to_pt(0.42)
    x0_mm, y0_mm = to_mm(x_min, 0.0)
    x1_mm, _ = to_mm(x_max, 0.0)
    _, y_bot_mm = to_mm(0.0, y_min)
    _, y_top_mm = to_mm(0.0, y_max)

    ax.annotate(
        "",
        xy=(x1_mm, y0_mm),
        xytext=(x0_mm, y0_mm),
        arrowprops=dict(arrowstyle="-|>", color=colors["axis"], lw=axis_lw, mutation_scale=10),
        zorder=5,
    )
    ax.annotate(
        "",
        xy=(offset_x + x_origin_mm, y_top_mm),
        xytext=(offset_x + x_origin_mm, y_bot_mm),
        arrowprops=dict(arrowstyle="-|>", color=colors["axis"], lw=axis_lw, mutation_scale=10),
        zorder=5,
    )

    # Axis names x, y, O
    ax.text(x1_mm + 1.2, y0_mm - 2.6, "$x$", fontsize=11, color=colors["text"], ha="center", va="top", zorder=6)
    ax.text(offset_x + x_origin_mm - 2.6, y_top_mm - 0.5, "$y$", fontsize=11, color=colors["text"], ha="right", va="center", zorder=6)
    ax.text(offset_x + x_origin_mm - 1.8, y0_mm - 1.8, "$O$", fontsize=10.5, color=colors["text"], ha="right", va="top", zorder=6)

    # Tick marks (1 unit = 10 mm)
    tick_half = 1.2
    special_x = {float(k): v for k, v in m.get("special_x_labels", {}).items()}
    for xt in m["x_ticks"]:
        tx, ty = to_mm(xt, 0.0)
        ax.plot([tx, tx], [ty - tick_half, ty + tick_half], color=colors["axis"], lw=mm_to_pt(0.32), zorder=5)
        lbl = special_x.get(float(xt), f"{int(xt)}" if float(xt).is_integer() else f"{xt:g}")
        ax.text(tx, ty - 2.4, lbl, fontsize=9, color=colors["text"], ha="center", va="top", zorder=6)

    for yt in m["y_ticks"]:
        tx, ty = to_mm(0.0, yt)
        ax.plot([tx - tick_half, tx + tick_half], [ty, ty], color=colors["axis"], lw=mm_to_pt(0.32), zorder=5)
        lbl = f"{int(yt)}" if float(yt).is_integer() else f"{yt:g}"
        ax.text(tx - 2.4, ty, lbl, fontsize=9, color=colors["text"], ha="right", va="center", zorder=6)

    # 7. Place (H) label inside shaded region & collision-free curve label
    x_mid = 0.5 * (a + b)
    y_mid_curve = float(evaluate_expression(m["expr"], np.array([x_mid]))[0])
    if abs(y_mid_curve) >= 0.7:
        hx, hy = to_mm(x_mid, 0.45 * y_mid_curve)
        ax.text(
            hx,
            hy,
            "$(H)$",
            fontsize=11,
            color=colors["text"],
            ha="center",
            va="center",
            bbox=dict(facecolor=colors["background"], edgecolor="none", pad=1.2, alpha=0.85),
            zorder=6,
        )

    lx_u, ly_u = _choose_label_position(x_curve, y_curve, x_min, x_max, y_min, y_max)
    lx_mm, ly_mm = to_mm(lx_u, ly_u)
    ax.text(lx_mm, ly_mm, m["label_latex"], fontsize=11, color=colors["text"], ha="center", va="center", zorder=7)

    # Unity calibration offsets (meters relative to target center)
    origin_offset_x_m = round((x_origin_mm - w_mm / 2.0) / 1000.0, 6)
    origin_offset_z_m = round((y_origin_mm - h_mm / 2.0) / 1000.0, 6)

    # Sample 41 points for Unity mesh generator
    xs_unity = np.linspace(a + 1e-7, b - 1e-7, 41)
    ys_unity = evaluate_expression(m["expr"], xs_unity)
    curve_samples = [[round(float(xv), 5), round(float(yv), 5)] for xv, yv in zip(xs_unity, ys_unity)]

    return {
        "ws_id": ex["ws_id"],
        "code16_hex": f"0x{code16:04X}",
        "targetWidthMeters": round(w_mm / 1000.0, 4),
        "targetHeightMeters": round(h_mm / 1000.0, 4),
        "unitScaleMeters": round(unit / 1000.0, 4),
        "originTargetMm": [round(x_origin_mm, 3), round(y_origin_mm, 3)],
        "originOffsetMeters": {
            "x": origin_offset_x_m,
            "y": 0.0,
            "z": origin_offset_z_m,
        },
        "expression": m["expr"],
        "domain": m["domain"],
        "exactVolume": m["exact_volume"],
        "curveSamples": curve_samples,
    }


# ---------------------------------------------------------------------------
# 4. Exporters (PNG 300 DPI + SVG Target + A4 PDF Worksheet)
# ---------------------------------------------------------------------------

def export_target_files(
    ex: Dict[str, Any],
    code16: int,
    cfg: Dict[str, Any],
    targets_dir: Path,
) -> Tuple[Path, Dict[str, Any]]:
    w_mm = cfg["target_width_mm"]
    h_mm = cfg["target_height_mm"]
    dpi = cfg["dpi"]
    expected_px = (int(round(w_mm / MM_PER_INCH * dpi)), int(round(h_mm / MM_PER_INCH * dpi)))

    fig = plt.figure(figsize=(w_mm / MM_PER_INCH, h_mm / MM_PER_INCH), dpi=dpi, facecolor=cfg["colors"]["background"])
    ax = fig.add_axes([0.0, 0.0, 1.0, 1.0])
    ax.set_xlim(0.0, w_mm)
    ax.set_ylim(0.0, h_mm)
    ax.set_aspect("equal")
    ax.axis("off")

    calib = draw_target_content(ax, ex, code16, cfg, offset_x=0.0, offset_y=0.0)

    svg_path = targets_dir / f"{ex['ws_id']}.svg"
    raw_png_path = targets_dir / f"{ex['ws_id']}.png"

    fig.savefig(svg_path, format="svg", facecolor=cfg["colors"]["background"])
    fig.savefig(raw_png_path, format="png", dpi=dpi, facecolor=cfg["colors"]["background"])
    plt.close(fig)

    # Flatten to strict 24-bit RGB, enforce exact 2126x1594 px, embed 300 DPI metadata
    with Image.open(raw_png_path) as img:
        rgb = img.convert("RGB")
        if rgb.size != expected_px:
            rgb = rgb.resize(expected_px, Image.Resampling.LANCZOS)
        rgb.save(raw_png_path, format="PNG", dpi=(dpi, dpi), optimize=True)

    return raw_png_path, calib


def draw_a4_worksheet_page(
    ex: Dict[str, Any],
    code16: int,
    cfg: Dict[str, Any],
) -> plt.Figure:
    """Render a full 210x297 mm A4 portrait worksheet with exact 1:1 Target + POE + 5cm ruler."""
    colors = cfg["colors"]
    w_mm = cfg["target_width_mm"]
    h_mm = cfg["target_height_mm"]

    fig = plt.figure(figsize=(A4_WIDTH_MM / MM_PER_INCH, A4_HEIGHT_MM / MM_PER_INCH), facecolor=colors["background"])
    ax = fig.add_axes([0.0, 0.0, 1.0, 1.0])
    ax.set_xlim(0.0, A4_WIDTH_MM)
    ax.set_ylim(0.0, A4_HEIGHT_MM)
    ax.set_aspect("equal")
    ax.axis("off")

    # --- Header (top of A4) ---
    ax.text(105.0, 286.0, "PHIẾU HỌC TẬP TOÁN 12 • ỨNG DỤNG CÔNG NGHỆ AR", fontsize=14.5, fontweight="bold", color=colors["text"], ha="center", va="top")
    ax.text(15.0, 276.5, f"BÀI TẬP: {ex['title']}", fontsize=9.8, fontweight="bold", color=colors["text"], ha="left", va="top")
    ax.text(195.0, 276.5, f"Mã số: {ex['ws_id']}  |  {ex['sheet_label']}", fontsize=9.2, color=colors["muted"], ha="right", va="top")
    ax.plot([15.0, 195.0], [271.0, 271.0], color="#CCCCCC", lw=0.8)
    ax.text(195.0, 268.2, "[AR] QUÉT 4 GÓC ĐỂ XEM MÔ HÌNH 3D", fontsize=8.5, fontweight="bold", color=colors["muted"], ha="right", va="top")

    # --- Target Zone embedded at exact 1:1 physical scale (180x135 mm) ---
    target_x0 = (A4_WIDTH_MM - w_mm) / 2.0  # 15.0 mm
    target_y0 = 128.0                        # occupies [128, 263] mm
    draw_target_content(ax, ex, code16, cfg, offset_x=target_x0, offset_y=target_y0)

    # --- Divider between Target and POE ---
    ax.plot([15.0, 68.0], [123.0, 123.0], color="#AAAAAA", lw=0.7, ls="--")
    ax.text(105.0, 123.0, "PHẦN HOẠT ĐỘNG HỌC TẬP (POE)", fontsize=10.5, fontweight="bold", color=colors["text"], ha="center", va="center")
    ax.plot([142.0, 195.0], [123.0, 123.0], color="#AAAAAA", lw=0.7, ls="--")

    # --- POE Section ---
    poe = ex["poe_content"]
    m = ex["math"]
    y_cursor = 114.5

    # 1. Predict
    ax.text(15.0, y_cursor, "1. DỰ ĐOÁN (Predict)", fontsize=10, fontweight="bold", color=colors["text"], ha="left", va="top")
    ax.text(15.0, y_cursor - 5.2, poe["predict_prompt"], fontsize=8.8, color=colors["text"], ha="left", va="top")
    for line_i in range(2):
        yl = y_cursor - 12.5 - line_i * 6.5
        ax.plot([15.0, 195.0], [yl, yl], color="#999999", lw=0.6, ls=":")

    # 2. Observe
    y_cursor = 88.0
    ax.text(15.0, y_cursor, "2. QUAN SÁT (Observe - Quét AR)", fontsize=10, fontweight="bold", color=colors["text"], ha="left", va="top")
    ax.text(15.0, y_cursor - 5.2, "Đưa camera ứng dụng AR quét 4 góc ở trên và quan sát khối tròn xoay 3D:", fontsize=8.8, color=colors["text"], ha="left", va="top")
    for idx, chk in enumerate(poe["observe_checks"]):
        yc = y_cursor - 11.2 - idx * 6.5
        ax.text(15.0, yc, f"☐  {chk}", fontsize=8.8, color=colors["text"], ha="left", va="top")
    ax.plot([15.0, 195.0], [y_cursor - 24.5, y_cursor - 24.5], color="#999999", lw=0.6, ls=":")

    # 3. Explain
    y_cursor = 58.0
    ax.text(15.0, y_cursor, "3. GIẢI THÍCH & TÍNH TOÁN (Explain)", fontsize=10, fontweight="bold", color=colors["text"], ha="left", va="top")
    ax.text(15.0, y_cursor - 5.2, "Thiết lập công thức tích phân tính thể tích V của khối tròn xoay:", fontsize=8.8, color=colors["text"], ha="left", va="top")
    ax.text(105.0, y_cursor - 13.5, m["volume_formula_latex"], fontsize=11.5, color=colors["text"], ha="center", va="center")
    ax.text(15.0, y_cursor - 23.0, f"Biến đổi:  {m['step_hint_latex']}  = .........................................................................", fontsize=9.2, color=colors["text"], ha="left", va="center")
    ax.text(15.0, y_cursor - 31.5, "Thể tích cuối cùng:  V = ................................................. (đơn vị thể tích)", fontsize=9.2, color=colors["text"], ha="left", va="center")

    # --- Student Footer & 5 cm Print Scale Verification Ruler ---
    ax.text(15.0, 19.0, "Học sinh: .................................................................   Lớp: ................   Ngày: ......./......./2026", fontsize=8.5, color=colors["text"], ha="left", va="center")
    ax.plot([15.0, 195.0], [14.5, 14.5], color="#DDDDDD", lw=0.6)

    # Exact 50.0 mm verification bar at bottom-left
    rx0, ry0 = 15.0, 8.5
    ax.plot([rx0, rx0 + 50.0], [ry0, ry0], color=colors["text"], lw=mm_to_pt(0.45))
    for cm in range(6):
        tx = rx0 + cm * 10.0
        th = 2.0 if cm in (0, 5) else 1.2
        ax.plot([tx, tx], [ry0, ry0 + th], color=colors["text"], lw=mm_to_pt(0.35))
    ax.text(rx0 + 52.5, ry0 + 0.5, "Đo kiểm chuẩn in (100% Actual Size) = 5.0 cm", fontsize=7.2, color=colors["muted"], ha="left", va="center")
    ax.text(195.0, ry0 + 0.5, f"Hệ thống học liệu Toán 12 AR • Vuforia Target {ex['ws_id']}", fontsize=7.2, color=colors["muted"], ha="right", va="center")

    return fig


# ---------------------------------------------------------------------------
# 5. OpenCV Pre-Flight QA Validator
# ---------------------------------------------------------------------------

def run_qa_gate(png_paths: List[Path], cfg: Dict[str, Any]) -> Dict[str, Any]:
    report: Dict[str, Any] = {"opencv_enabled": HAS_OPENCV, "targets": [], "cross_similarity_max": 0.0, "all_passed": True}
    w_mm = cfg["target_width_mm"]
    h_mm = cfg["target_height_mm"]
    dpi = cfg["dpi"]
    margin_px = int(round((cfg["safety_margin_mm"] / MM_PER_INCH) * dpi)) - 2
    expected_w = int(round((w_mm / MM_PER_INCH) * dpi))
    expected_h = int(round((h_mm / MM_PER_INCH) * dpi))

    descriptors: Dict[str, Any] = {}
    orb = cv2.ORB_create(nfeatures=600) if HAS_OPENCV else None
    fast = cv2.FastFeatureDetector_create(threshold=25, nonmaxSuppression=True) if HAS_OPENCV else None

    for path in png_paths:
        size_mb = path.stat().st_size / (1024 * 1024)
        with Image.open(path) as im:
            im_w, im_h = im.size
            im_mode = im.mode

        item: Dict[str, Any] = {
            "file": path.name,
            "size_px": [im_w, im_h],
            "mode": im_mode,
            "file_size_mb": round(size_mb, 3),
            "size_ok": (im_w == expected_w and im_h == expected_h and im_mode == "RGB" and size_mb < 2.25),
        }

        if HAS_OPENCV:
            gray = cv2.imread(str(path), cv2.IMREAD_GRAYSCALE)
            # 1. Safety margin white check (15 mm border)
            top_min = int(gray[:margin_px, :].min())
            bot_min = int(gray[-margin_px:, :].min())
            left_min = int(gray[:, :margin_px].min())
            right_min = int(gray[:, -margin_px:].min())
            margin_ok = min(top_min, bot_min, left_min, right_min) >= 250

            # 2. FAST keypoint density in 4 corner quadrants
            kps = fast.detect(gray, None)
            mid_x, mid_y = im_w // 2, im_h // 2
            quad_counts = {"TL": 0, "TR": 0, "BR": 0, "BL": 0}
            for kp in kps:
                kx, ky = kp.pt
                if kx < mid_x and ky < mid_y:
                    quad_counts["TL"] += 1
                elif kx >= mid_x and ky < mid_y:
                    quad_counts["TR"] += 1
                elif kx >= mid_x and ky >= mid_y:
                    quad_counts["BR"] += 1
                else:
                    quad_counts["BL"] += 1

            # 3. ORB descriptor for cross-similarity check
            _, desc = orb.detectAndCompute(gray, None)
            descriptors[path.name] = desc

            min_quad = min(quad_counts.values())
            item.update({
                "margin_15mm_clean": margin_ok,
                "fast_total": len(kps),
                "fast_quadrants": quad_counts,
                "features_ok": min_quad >= 30,
            })
            passed = item["size_ok"] and margin_ok and item["features_ok"]
        else:
            passed = item["size_ok"]

        item["passed"] = passed
        if not passed:
            report["all_passed"] = False
        report["targets"].append(item)

    # Cross-similarity matrix (ORB Hamming distance <= 32 considered strong match)
    if HAS_OPENCV and len(png_paths) >= 2:
        bf = cv2.BFMatcher(cv2.NORM_HAMMING, crossCheck=True)
        names = [p.name for p in png_paths]
        pairs = []
        max_sim = 0.0
        for i in range(len(names)):
            for j in range(i + 1, len(names)):
                d1, d2 = descriptors[names[i]], descriptors[names[j]]
                if d1 is None or d2 is None or len(d1) == 0 or len(d2) == 0:
                    continue
                matches = bf.match(d1, d2)
                strong = [m for m in matches if m.distance <= 32]
                ratio = len(strong) / float(min(len(d1), len(d2)))
                max_sim = max(max_sim, ratio)
                pairs.append({"pair": f"{names[i]} vs {names[j]}", "similarity": round(ratio * 100.0, 2)})
        report["cross_similarity_max"] = round(max_sim * 100.0, 2)
        report["cross_pairs"] = pairs

    return report


# ---------------------------------------------------------------------------
# 6. CLI Entrypoint
# ---------------------------------------------------------------------------

def main() -> None:
    parser = argparse.ArgumentParser(description="Generate A1.5 Vuforia AR Markers & A4 Worksheets.")
    parser.add_argument("--config", type=Path, default=Path("exercises.json"), help="Path to exercises.json")
    parser.add_argument("--out", type=Path, default=Path("out"), help="Output directory")
    args = parser.parse_args()

    plt.rcParams["font.family"] = "DejaVu Sans"
    plt.rcParams["mathtext.fontset"] = "dejavusans"

    data = json.loads(args.config.read_text(encoding="utf-8"))
    cfg = data["global_config"]
    exercises = data["exercises"]

    targets_dir = args.out / "targets"
    worksheets_dir = args.out / "worksheets"
    unity_dir = args.out / "unity"
    for d in (targets_dir, worksheets_dir, unity_dir):
        d.mkdir(parents=True, exist_ok=True)

    codebook = generate_codebook(len(exercises), min_hamming=5)
    png_paths: List[Path] = []
    manifest_entries: List[Dict[str, Any]] = []

    combined_pdf_path = worksheets_dir / "All_Worksheets_A4.pdf"
    with PdfPages(combined_pdf_path) as combined_pdf:
        for ex, code16 in zip(exercises, codebook):
            png_path, calib = export_target_files(ex, code16, cfg, targets_dir)
            png_paths.append(png_path)
            manifest_entries.append(calib)

            fig_a4 = draw_a4_worksheet_page(ex, code16, cfg)
            single_pdf_path = worksheets_dir / f"{ex['ws_id']}_A4.pdf"
            fig_a4.savefig(single_pdf_path, format="pdf", facecolor=cfg["colors"]["background"])
            combined_pdf.savefig(fig_a4, facecolor=cfg["colors"]["background"])
            plt.close(fig_a4)
            print(f"[OK] {ex['ws_id']} (code=0x{code16:04X}) -> {png_path.name}, {single_pdf_path.name}")

    # Export Unity manifest
    manifest_path = unity_dir / "manifest.json"
    manifest_payload = {
        "schemaVersion": "1.0",
        "cornerStyle": cfg["corner_style"],
        "vuforiaTargetWidthMeters": round(cfg["target_width_mm"] / 1000.0, 4),
        "worksheets": manifest_entries,
    }
    manifest_path.write_text(json.dumps(manifest_payload, indent=2, ensure_ascii=False), encoding="utf-8")

    # Run QA gate
    qa = run_qa_gate(png_paths, cfg)
    qa_path = args.out / "qa_report.json"
    qa_path.write_text(json.dumps(qa, indent=2, ensure_ascii=False), encoding="utf-8")

    print("\n=== PRE-FLIGHT QA SUMMARY ===")
    for t in qa["targets"]:
        quad_str = f" | FAST={t.get('fast_total')} {t.get('fast_quadrants')}" if HAS_OPENCV else ""
        margin_str = f" | Margin15mm={'OK' if t.get('margin_15mm_clean') else 'FAIL'}" if HAS_OPENCV else ""
        status = "PASS" if t["passed"] else "FAIL"
        print(f"  [{status}] {t['file']} | {t['size_px'][0]}x{t['size_px'][1]} {t['mode']} | {t['file_size_mb']} MB{margin_str}{quad_str}")
    if HAS_OPENCV:
        print(f"  Max cross-similarity (ORB): {qa['cross_similarity_max']}%")
    else:
        print("  [Note] Install opencv-python (`pip install opencv-python`) to enable FAST/ORB QA checks.")
    print(f"\nOutputs written to: {args.out.resolve()}")


if __name__ == "__main__":
    main()