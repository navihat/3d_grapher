from __future__ import annotations

import re
from typing import Any, Dict, List, Optional, Tuple

import matplotlib.pyplot as plt
from matplotlib.patches import Polygon as MplPolygon
import numpy as np
import sympy as sp

from src.corner_a15 import draw_a15_corners
from src.schemas import (
    ExerciseConfig,
    GlobalConfig,
    compute_plot_layout,
    evaluate_expression,
    mm_to_pt,
    parse_sympy_expression,
)


def _as_dict(model_or_dict: Any) -> Dict[str, Any]:
    return model_or_dict.model_dump() if hasattr(model_or_dict, "model_dump") else model_or_dict


def _evaluate_masked(expr_str: str, x_vals: np.ndarray) -> Tuple[np.ndarray, np.ndarray]:
    """Evaluate `expr_str` on `x_vals` and return (y_real, is_real_finite_mask)."""
    x_sym, parsed = parse_sympy_expression(expr_str)
    func = sp.lambdify(x_sym, parsed, modules=["numpy"])
    with np.errstate(invalid="ignore", divide="ignore"):
        raw = func(x_vals)

    arr = np.asarray(raw)
    if arr.ndim == 0:
        arr = np.full(x_vals.shape, arr.item(), dtype=arr.dtype)

    if np.iscomplexobj(arr):
        valid = (np.abs(np.imag(arr)) <= 1e-7) & np.isfinite(np.real(arr))
        y_real = np.where(valid, np.real(arr), 0.0).astype(float)
    else:
        arr_f = np.asarray(arr, dtype=float)
        valid = np.isfinite(arr_f)
        y_real = np.where(valid, arr_f, 0.0)
    return y_real, valid


def sample_display_curve(
    expr_str: str,
    domain: Tuple[float, float],
    x_axis_range: Tuple[float, float],
    y_axis_range: Tuple[float, float],
    n_domain: int = 420,
) -> Tuple[np.ndarray, np.ndarray]:
    """
    Sample `y = f(x)` across `domain` and extend slightly past `domain[1]` only while
    the expression stays real, finite, and strictly inside `[x_axis_range, y_axis_range]`.
    """
    a, b = float(domain[0]), float(domain[1])
    x_min, x_max = float(x_axis_range[0]), float(x_axis_range[1])
    y_min, y_max = float(y_axis_range[0]), float(y_axis_range[1])

    eps = min(1e-7, (b - a) * 1e-5)
    x_dom = np.linspace(a + eps, b - eps, n_domain)
    y_dom = evaluate_expression(expr_str, x_dom)

    ext_limit = min(b + 0.55, x_max - 0.25)
    if ext_limit <= b + 1e-4:
        return x_dom, y_dom

    x_ext = np.linspace(b + 1e-4, ext_limit, 64)
    y_ext, valid = _evaluate_masked(expr_str, x_ext)
    in_box = valid & (y_ext >= y_min + 0.05) & (y_ext <= y_max - 0.05)

    # Keep only the contiguous valid prefix immediately after `b`.
    keep_count = 0
    for ok in in_box:
        if not ok:
            break
        keep_count += 1

    if keep_count == 0:
        return x_dom, y_dom
    return np.concatenate([x_dom, x_ext[:keep_count]]), np.concatenate([y_dom, y_ext[:keep_count]])


def _estimate_label_box_units(label_latex: str, unit_scale_mm: float = 10.0) -> Tuple[float, float]:
    """Approximate (width, height) in math data units for collision checks."""
    cleaned = label_latex.replace("$", "")
    cleaned = re.sub(r"\\(sqrt|sin|cos|tan|ln|log|pi|cdot|frac)\b", "W", cleaned)
    cleaned = re.sub(r"[{}\\^_\s]", "", cleaned)
    char_count = max(4, len(cleaned))
    scale = 10.0 / float(unit_scale_mm)
    box_w = min(3.4, max(1.3, 0.20 * char_count + 0.25)) * scale
    box_h = 0.52 * scale
    return box_w, box_h


def _point_to_box_distance(
    px: np.ndarray | float,
    py: np.ndarray | float,
    box: Tuple[float, float, float, float],
) -> np.ndarray | float:
    bx0, by0, bx1, by1 = box
    dx = np.maximum(0.0, np.maximum(bx0 - px, px - bx1))
    dy = np.maximum(0.0, np.maximum(by0 - py, py - by1))
    return np.hypot(dx, dy)


def _segment_overlaps_box(
    sx0: float,
    sy0: float,
    sx1: float,
    sy1: float,
    box: Tuple[float, float, float, float],
    pad: float = 0.0,
) -> bool:
    """Check axis-aligned segment overlap with a padded box."""
    bx0, by0, bx1, by1 = box[0] - pad, box[1] - pad, box[2] + pad, box[3] + pad
    seg_x0, seg_x1 = min(sx0, sx1), max(sx0, sx1)
    seg_y0, seg_y1 = min(sy0, sy1), max(sy0, sy1)
    return not (seg_x1 < bx0 or seg_x0 > bx1 or seg_y1 < by0 or seg_y0 > by1)


def _boxes_overlap_padded(
    a: Tuple[float, float, float, float],
    b: Tuple[float, float, float, float],
    pad: float = 0.0,
) -> bool:
    return not (
        a[2] + pad < b[0]
        or b[2] + pad < a[0]
        or a[3] + pad < b[1]
        or b[3] + pad < a[1]
    )


def choose_h_label_position(
    expr_str: str,
    domain: Tuple[float, float],
    x_axis_range: Tuple[float, float],
    expr2_str: Optional[str] = None,
) -> Optional[Tuple[float, float]]:
    """
    Pick an interior position for the shaded region label `(H)` that stays inside
    the shaded area and avoids the y-axis line (x = 0) when the domain spans 0.
    """
    a, b = float(domain[0]), float(domain[1])
    x_min, x_max = float(x_axis_range[0]), float(x_axis_range[1])

    best_pt: Optional[Tuple[float, float]] = None
    best_score = -1e9
    for frac in (0.50, 0.35, 0.65, 0.25, 0.75):
        cx = a + frac * (b - a)
        y1 = float(evaluate_expression(expr_str, np.array([cx]))[0])
        y2 = float(evaluate_expression(expr2_str, np.array([cx]))[0]) if expr2_str else 0.0
        span = abs(y1 - y2)
        if span < 0.25:
            continue
        cy = 0.5 * (y1 + y2) if expr2_str else 0.45 * y1
        if not (x_min + 0.35 * (x_max - x_min) / 5.0 <= cx <= x_max - 0.35 * (x_max - x_min) / 5.0):
            continue
        y_axis_dist = abs(cx)
        y_axis_penalty = 3.0 if y_axis_dist < 0.55 else 0.0
        center_bonus = 0.4 * (1.0 - abs(frac - 0.5))
        score = min(span, 2.5) + min(y_axis_dist, 1.2) + center_bonus - y_axis_penalty
        if score > best_score:
            best_score = score
            best_pt = (cx, cy)
    return best_pt


def choose_label_position(
    x_curve: np.ndarray,
    y_curve: np.ndarray,
    x_min: float,
    x_max: float,
    y_min: float,
    y_max: float,
    label_latex: str = "$y = f(x)$",
    domain: Optional[Tuple[float, float]] = None,
    h_pos: Optional[Tuple[float, float]] = None,
    boundary_segments: Optional[List[Tuple[float, float]]] = None,
    avoid_region_h: bool = False,
    unit_scale_mm: float = 10.0,
    extra_curves: Optional[List[Tuple[np.ndarray, np.ndarray]]] = None,
    exclusion_boxes: Optional[List[Tuple[float, float, float, float]]] = None,
    prefer_side: Optional[str] = None,
) -> Tuple[float, float]:
    """
    Select a collision-free position near `y = f(x)` using outward curve normals.
    Handles increasing, decreasing, symmetric two-branch, and dual-curve plots.
    """
    scale = 10.0 / float(unit_scale_mm)
    box_w, box_h = _estimate_label_box_units(label_latex, unit_scale_mm=unit_scale_mm)
    half_w, half_h = box_w / 2.0, box_h / 2.0
    n = len(x_curve)

    a, b = domain if domain is not None else (float(x_curve[0]), float(x_curve[-1]))
    boundaries = boundary_segments or []
    is_symmetric_around_zero = a < -0.25 * scale and b > 0.25 * scale

    h_box: Optional[Tuple[float, float, float, float]] = None
    if h_pos is not None:
        h_box = (h_pos[0] - 0.45 * scale, h_pos[1] - 0.28 * scale, h_pos[0] + 0.45 * scale, h_pos[1] + 0.28 * scale)

    # Axis tip & label exclusion boxes ($y$ sits above the y-axis arrowhead)
    y_label_box = (-0.30 * scale, y_max - 0.25 * scale, 0.30 * scale, y_max + 0.65 * scale)
    x_label_box = (x_max - 0.35 * scale, -0.55 * scale, x_max + 0.35 * scale, 0.25 * scale)
    origin_box = (-0.45 * scale, -0.45 * scale, 0.15 * scale, 0.15 * scale)

    best_pt = (
        float(np.clip(x_curve[n // 2] + 0.4 * scale, x_min + half_w + 0.1 * scale, x_max - half_w - 0.1 * scale)),
        float(np.clip(y_curve[n // 2] + 0.55 * scale, y_min + half_h + 0.1 * scale, y_max - half_h - 0.05 * scale)),
    )
    best_score = -1e9

    other_curves = extra_curves or []
    extra_boxes = exclusion_boxes or []

    for frac in (0.68, 0.76, 0.58, 0.42, 0.30, 0.84, 0.20):
        idx = int(frac * (n - 1))
        cx, cy = float(x_curve[idx]), float(y_curve[idx])

        i0 = max(0, idx - 8)
        i1 = min(n - 1, idx + 8)
        tx = float(x_curve[i1] - x_curve[i0])
        ty = float(y_curve[i1] - y_curve[i0])
        t_norm = float(np.hypot(tx, ty)) or 1.0
        tx /= t_norm
        ty /= t_norm

        # Upward-pointing unit normal: leans left on rising curves, right on falling curves.
        nx_up, ny_up = -ty, tx
        if ny_up < 0.0:
            nx_up, ny_up = -nx_up, -ny_up

        dirs = [
            (nx_up, ny_up, True),
            (0.0, 1.0, True),
            (-nx_up, -ny_up, False),
            (0.0, -1.0, False),
        ]

        for dx_dir, dy_dir, is_outward in dirs:
            for dist in (0.58 * scale, 0.78 * scale, 0.98 * scale):
                for x_nudge in (0.0, 0.25 * scale, -0.25 * scale):
                    cand_x = cx + dx_dir * dist + x_nudge
                    cand_y = cy + dy_dir * dist

                    bx0, by0 = cand_x - half_w, cand_y - half_h
                    bx1, by1 = cand_x + half_w, cand_y + half_h
                    cand_box = (bx0, by0, bx1, by1)

                    if (
                        bx0 < x_min + 0.08 * scale
                        or bx1 > x_max - 0.08 * scale
                        or by0 < y_min + 0.08 * scale
                        or by1 > y_max - 0.05 * scale
                    ):
                        continue

                    min_curve_dist = float(np.min(_point_to_box_distance(x_curve, y_curve, cand_box)))
                    if min_curve_dist < 0.12 * scale:
                        continue

                    too_close_other = False
                    for ox_c, oy_c in other_curves:
                        d_other = float(np.min(_point_to_box_distance(ox_c, oy_c, cand_box)))
                        if d_other < 0.12 * scale:
                            too_close_other = True
                            break
                    if too_close_other:
                        continue

                    penalty = 0.0

                    # Avoid x-axis (y=0) and tick labels just below it
                    if x_min <= bx1 and bx0 <= x_max and _segment_overlaps_box(x_min, 0.0, x_max, 0.0, cand_box, pad=0.14 * scale):
                        penalty += 4.5
                    if by0 < 0.05 * scale and by1 > -0.45 * scale:
                        penalty += 1.5

                    # Avoid y-axis (x=0) and tick labels just left of it
                    if y_min <= by1 and by0 <= y_max and _segment_overlaps_box(0.0, y_min, 0.0, y_max, cand_box, pad=0.16 * scale):
                        penalty += 4.5
                    if bx0 < 0.08 * scale and bx1 > -0.50 * scale:
                        penalty += 1.4

                    if _boxes_overlap_padded(cand_box, y_label_box, pad=0.05 * scale):
                        penalty += 5.0
                    if _boxes_overlap_padded(cand_box, x_label_box, pad=0.05 * scale):
                        penalty += 4.0
                    if _boxes_overlap_padded(cand_box, origin_box, pad=0.05 * scale):
                        penalty += 4.0

                    # Avoid dashed boundary lines x = a, x = b
                    for b_x, b_y in boundaries:
                        if _segment_overlaps_box(b_x, 0.0, b_x, b_y, cand_box, pad=0.12 * scale):
                            penalty += 3.5

                    # Avoid (H) region label
                    if h_box is not None and _boxes_overlap_padded(cand_box, h_box, pad=0.12 * scale):
                        penalty += 5.0

                    # Avoid other curve labels
                    for ex_box in extra_boxes:
                        if _boxes_overlap_padded(cand_box, ex_box, pad=0.12 * scale):
                            penalty += 8.0

                    # Avoid sitting inside shaded region (H) when enabled
                    if avoid_region_h and a <= cand_x <= b:
                        y_at_cand = float(np.interp(cand_x, x_curve, y_curve))
                        if 0.0 <= cand_y <= y_at_cand:
                            penalty += 2.5

                    # Proximity sweet-spot: close enough to associate with curve, far enough to breathe.
                    dist_norm = min_curve_dist / scale
                    dist_score = min(dist_norm, 0.65) - max(0.0, dist_norm - 0.85) * 0.6
                    if prefer_side == "above":
                        outward_bonus = 0.75 if is_outward else 0.0
                    elif prefer_side == "below":
                        outward_bonus = 0.75 if not is_outward else 0.0
                    else:
                        outward_bonus = 0.55 if is_outward else 0.0
                    sym_bonus = 0.45 if (is_symmetric_around_zero and bx0 > 0.15 * scale) else 0.0
                    score = dist_score + outward_bonus + sym_bonus - penalty

                    if score > best_score:
                        best_score = score
                        best_pt = (cand_x, cand_y)

    return best_pt


def draw_target_content(
    ax: plt.Axes,
    ex: ExerciseConfig | Dict[str, Any],
    code16: int,
    cfg: GlobalConfig | Dict[str, Any],
    offset_x: float = 0.0,
    offset_y: float = 0.0,
) -> Dict[str, Any]:
    """
    Draw the complete 180x135 mm target content onto `ax` at (offset_x, offset_y) in mm.
    Returns calibration metadata (origin O in target mm, Unity offset in meters, curve samples).
    """
    c = _as_dict(cfg)
    e = _as_dict(ex)
    w_mm = c["target_width_mm"]
    h_mm = c["target_height_mm"]
    default_unit = c["unit_scale_mm"]
    colors = c["colors"]
    m = e.get("math")

    # 1. Draw A1.5 4 corners
    draw_a15_corners(ax, code16, c, offset_x=offset_x, offset_y=offset_y)

    if not m:
        return {
            "ws_id": e["ws_id"],
            "code16_hex": f"0x{code16:04X}",
            "targetWidthMeters": round(w_mm / 1000.0, 4),
            "targetHeightMeters": round(h_mm / 1000.0, 4),
            "unitScaleMeters": round(default_unit / 1000.0, 4),
            "originTargetMm": [round(w_mm / 2.0, 3), round(h_mm / 2.0, 3)],
            "originOffsetMeters": {
                "x": 0.0,
                "y": 0.0,
                "z": 0.0,
            },
            "exerciseType": "none",
            "expression": "",
            "domain": [0.0, 0.0],
            "exactVolume": 0.0,
            "curveSamples": [],
        }

    unit = float(m.get("unit_scale_mm") or default_unit)
    expr2 = m.get("expr2")
    label2_latex = m.get("label2_latex")

    # 2. Auxiliary WS-ID & formula badge (top-left inside target, outside plot box)
    ax.text(
        offset_x + 36.5,
        offset_y + h_mm - 26.5,
        e["ws_id"],
        fontsize=17,
        fontweight="bold",
        color=colors["text"],
        ha="left",
        va="top",
        zorder=7,
    )
    badge_text = (
        f"{m['label_latex']},  {label2_latex},  {m['domain_text']}"
        if label2_latex
        else f"{m['label_latex']},  {m['domain_text']}"
    )
    ax.text(
        offset_x + 36.5,
        offset_y + h_mm - 34.5,
        badge_text,
        fontsize=9.0 if label2_latex else 9.5,
        color=colors["muted"],
        ha="left",
        va="top",
        zorder=7,
    )

    # 3. Auto-center coordinate bounding box inside clean core
    x_min, x_max = m["x_axis_range"]
    y_min, y_max = m["y_axis_range"]
    layout = compute_plot_layout((x_min, x_max), (y_min, y_max), c, unit_scale_mm=unit)
    x_origin_mm = layout["x_origin_mm"]
    y_origin_mm = layout["y_origin_mm"]

    def to_mm(ux: float | np.ndarray, uy: float | np.ndarray):
        return offset_x + x_origin_mm + ux * unit, offset_y + y_origin_mm + uy * unit

    # 4. Optionally draw shaded region (H) and vertical boundary dashed lines
    show_region_h = bool(c.get("show_region_h", False))
    a, b = float(m["domain"][0]), float(m["domain"][1])
    eps = min(1e-7, (b - a) * 1e-5)
    boundary_segments: List[Tuple[float, float]] = []
    if show_region_h:
        x_fill = np.linspace(a + eps, b - eps, 360)
        y1_fill = evaluate_expression(m["expr"], x_fill)
        if expr2:
            y2_fill = evaluate_expression(expr2, x_fill)
            poly_x = np.concatenate([x_fill, x_fill[::-1]])
            poly_y = np.concatenate([y1_fill, y2_fill[::-1]])
        else:
            poly_x = np.concatenate([[a], x_fill, [b]])
            poly_y = np.concatenate([[0.0], y1_fill, [0.0]])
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

        for bound in (a, b):
            probe = bound + (eps if bound == a else -eps)
            yb1 = float(evaluate_expression(m["expr"], np.array([probe]))[0])
            yb2 = float(evaluate_expression(expr2, np.array([probe]))[0]) if expr2 else 0.0
            if abs(yb1 - yb2) > 0.05:
                boundary_segments.append((bound, yb1))
                bx, by = to_mm(np.array([bound, bound]), np.array([yb2, yb1]))
                ax.plot(bx, by, color=colors["axis"], linewidth=mm_to_pt(0.35), linestyle="--", zorder=3)

    # 5. Draw curve y = f(x) (and optional y = g(x)) smoothly across domain
    x_curve, y_curve = sample_display_curve(m["expr"], (a, b), (x_min, x_max), (y_min, y_max))
    cx_mm, cy_mm = to_mm(x_curve, y_curve)
    ax.plot(cx_mm, cy_mm, color=colors["curve"], linewidth=mm_to_pt(0.6), zorder=4)

    x_curve2: Optional[np.ndarray] = None
    y_curve2: Optional[np.ndarray] = None
    if expr2:
        x_curve2, y_curve2 = sample_display_curve(expr2, (a, b), (x_min, x_max), (y_min, y_max))
        cx2_mm, cy2_mm = to_mm(x_curve2, y_curve2)
        ax.plot(cx2_mm, cy2_mm, color=colors["curve"], linewidth=mm_to_pt(0.55), zorder=4)

    # 6. Draw Oxy axes with arrowheads (clean origin O, NO thick bullseye)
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

    ax.text(x1_mm + 1.2, y0_mm - 2.6, "$x$", fontsize=11, color=colors["text"], ha="center", va="top", zorder=6)
    ax.text(offset_x + x_origin_mm, y_top_mm + 1.8, "$y$", fontsize=11, color=colors["text"], ha="center", va="bottom", zorder=6)
    ax.text(offset_x + x_origin_mm - 1.8, y0_mm - 1.8, "$O$", fontsize=10.5, color=colors["text"], ha="right", va="top", zorder=6)

    # Tick marks (1 unit = `unit` mm)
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

    # 7. Optionally place (H) label inside shaded region & collision-free curve label(s)
    h_pos: Optional[Tuple[float, float]] = None
    if show_region_h:
        h_pos = choose_h_label_position(m["expr"], (a, b), (x_min, x_max), expr2_str=expr2)
        if h_pos is not None:
            hx, hy = to_mm(h_pos[0], h_pos[1])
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

    extra_c1 = [(x_curve2, y_curve2)] if (x_curve2 is not None and y_curve2 is not None) else None
    lx_u, ly_u = choose_label_position(
        x_curve,
        y_curve,
        x_min,
        x_max,
        y_min,
        y_max,
        label_latex=m["label_latex"],
        domain=(a, b),
        h_pos=h_pos,
        boundary_segments=boundary_segments,
        avoid_region_h=show_region_h,
        unit_scale_mm=unit,
        extra_curves=extra_c1,
        prefer_side="above" if expr2 else None,
    )
    lx_mm, ly_mm = to_mm(lx_u, ly_u)
    ax.text(
        lx_mm,
        ly_mm,
        m["label_latex"],
        fontsize=11,
        color=colors["text"],
        ha="center",
        va="center",
        bbox=dict(facecolor=colors["background"], edgecolor="none", pad=0.8, alpha=0.85),
        zorder=7,
    )

    if x_curve2 is not None and y_curve2 is not None and label2_latex:
        bw1, bh1 = _estimate_label_box_units(m["label_latex"], unit_scale_mm=unit)
        box1 = (lx_u - bw1 / 2.0, ly_u - bh1 / 2.0, lx_u + bw1 / 2.0, ly_u + bh1 / 2.0)
        lx2_u, ly2_u = choose_label_position(
            x_curve2,
            y_curve2,
            x_min,
            x_max,
            y_min,
            y_max,
            label_latex=label2_latex,
            domain=(a, b),
            h_pos=h_pos,
            boundary_segments=boundary_segments,
            avoid_region_h=show_region_h,
            unit_scale_mm=unit,
            extra_curves=[(x_curve, y_curve)],
            exclusion_boxes=[box1],
            prefer_side="below",
        )
        lx2_mm, ly2_mm = to_mm(lx2_u, ly2_u)
        ax.text(
            lx2_mm,
            ly2_mm,
            label2_latex,
            fontsize=11,
            color=colors["text"],
            ha="center",
            va="center",
            bbox=dict(facecolor=colors["background"], edgecolor="none", pad=0.8, alpha=0.85),
            zorder=7,
        )

    # Unity calibration offsets (meters relative to target center)
    origin_offset_x_m = round((x_origin_mm - w_mm / 2.0) / 1000.0, 6)
    origin_offset_z_m = round((y_origin_mm - h_mm / 2.0) / 1000.0, 6)

    xs_unity = np.linspace(a + eps, b - eps, 41)
    ys_unity = evaluate_expression(m["expr"], xs_unity)
    curve_samples = [[round(float(xv), 5), round(float(yv), 5)] for xv, yv in zip(xs_unity, ys_unity)]

    calib: Dict[str, Any] = {
        "ws_id": e["ws_id"],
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
        "exerciseType": m.get("exercise_type", "volume"),
        "expression": m["expr"],
        "domain": list(m["domain"]),
        "exactVolume": float(m.get("exact_volume") or 0.0),
        "curveSamples": curve_samples,
    }
    if m.get("exact_area") is not None:
        calib["exactArea"] = float(m["exact_area"])
    if expr2:
        ys2_unity = evaluate_expression(expr2, xs_unity)
        calib["expression2"] = expr2
        calib["curve2Samples"] = [[round(float(xv), 5), round(float(yv), 5)] for xv, yv in zip(xs_unity, ys2_unity)]
    return calib


def draw_verification_ruler(
    ax: plt.Axes,
    right_label: str,
    colors: Dict[str, str],
) -> None:
    """Draw the exact 5.0 cm print-scale verification ruler along the bottom of an A4 page."""
    rx0, ry0 = 15.0, 8.5
    ax.plot([rx0, rx0 + 50.0], [ry0, ry0], color=colors["text"], lw=mm_to_pt(0.45))
    for cm in range(6):
        tx = rx0 + cm * 10.0
        th = 2.0 if cm in (0, 5) else 1.2
        ax.plot([tx, tx], [ry0, ry0 + th], color=colors["text"], lw=mm_to_pt(0.35))
    ax.text(
        rx0 + 52.5,
        ry0 + 0.5,
        "Đo kiểm chuẩn in (100% Actual Size) = 5.0 cm",
        fontsize=7.2,
        color=colors["muted"],
        ha="left",
        va="center",
    )
    ax.text(195.0, ry0 + 0.5, right_label, fontsize=7.2, color=colors["muted"], ha="right", va="center")
