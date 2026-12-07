from __future__ import annotations

from typing import Any, Dict, List, Tuple

import matplotlib.pyplot as plt
from matplotlib.patches import Polygon as MplPolygon

from src.schemas import GlobalConfig, mm_to_pt


def _cfg_dict(cfg: GlobalConfig | Dict[str, Any]) -> Dict[str, Any]:
    return cfg.model_dump() if isinstance(cfg, GlobalConfig) else cfg


def corner_to_target(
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


def make_micro_polygon(cx: float, cy: float, size: float, shape_code: int) -> List[Tuple[float, float]]:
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
    rd = r * 1.05
    return [(cx, cy - rd), (cx + rd, cy), (cx, cy + rd), (cx - rd, cy)]


def draw_a15_corners(
    ax: plt.Axes,
    code16: int,
    cfg: GlobalConfig | Dict[str, Any],
    offset_x: float = 0.0,
    offset_y: float = 0.0,
) -> None:
    """Draw the 4 asymmetric A1.5 corners (double hairline stepped L + 3 micro polygons)."""
    c = _cfg_dict(cfg)
    w_mm = c["target_width_mm"]
    h_mm = c["target_height_mm"]
    margin_mm = c["safety_margin_mm"]
    arm_mm = c["corner_arm_mm"]
    main_stroke_mm = c["main_stroke_mm"]
    main_lw = mm_to_pt(main_stroke_mm)
    inner_lw = mm_to_pt(c["inner_stroke_mm"])
    gap_mm = c["stroke_center_gap_mm"]
    step_d = c["step_depth_mm"]
    poly_sz = c["polygon_size_mm"]
    extra_notch = bool(c.get("extra_long_arm_notch", False))
    c_line = c["colors"]["corner_line"]
    c_poly = c["colors"]["corner_poly"]

    # Ensure even the full half-stroke width + AA of an outward step remains strictly inside the 15 mm safety margin.
    base = max(2.0, step_d + main_stroke_mm / 2.0 + 0.35)
    inner = base + gap_mm

    for c_idx in range(4):
        nibble = (code16 >> (4 * c_idx)) & 0xF
        b0 = (nibble >> 0) & 1  # Horizontal step position
        b1 = (nibble >> 1) & 1  # Vertical step position
        b2 = (nibble >> 2) & 1  # Step direction inversion
        b3 = (nibble >> 3) & 1  # Micro-polygon layout variant

        arm_u = arm_mm + (2.0 if (c_idx % 2 == 0) else 0.0)
        arm_v = arm_mm + (2.0 if (c_idx % 2 == 1) else 0.0)

        u1, u2 = (7.2, 13.0) if b0 == 0 else (10.8, 16.8)
        v1, v2 = (7.2, 13.0) if b1 == 0 else (10.8, 16.8)

        du = -step_d if b2 == 0 else +step_d
        dv = +step_d if b2 == 0 else -step_d

        # Optional Stage-4 tuning: 1 crisp extra notch near the longer arm tip.
        extra_v_pts: List[Tuple[float, float]] = []
        extra_u_pts: List[Tuple[float, float]] = []
        extra_v_in: List[Tuple[float, float]] = []
        extra_u_in: List[Tuple[float, float]] = []
        if extra_notch:
            if arm_v > arm_u:
                ev1, ev2 = arm_v - 4.2, arm_v - 1.8
                extra_v_pts = [(base, ev2), (base + dv * 0.85, ev2), (base + dv * 0.85, ev1), (base, ev1)]
                extra_v_in = [(inner, ev2 - 1.2), (inner + dv * 0.85, ev2 - 1.2), (inner + dv * 0.85, ev1 - 1.2), (inner, ev1 - 1.2)]
            else:
                eu1, eu2 = arm_u - 4.2, arm_u - 1.8
                extra_u_pts = [(eu1, base), (eu1, base + du * 0.85), (eu2, base + du * 0.85), (eu2, base)]
                extra_u_in = [(eu1 - 1.2, inner), (eu1 - 1.2, inner + du * 0.85), (eu2 - 1.2, inner + du * 0.85), (eu2 - 1.2, inner)]

        outer_pts_local = [
            (base, arm_v),
            *extra_v_pts,
            (base, v2),
            (base + dv, v2),
            (base + dv, v1),
            (base, v1),
            (base, base),
            (u1, base),
            (u1, base + du),
            (u2, base + du),
            (u2, base),
            *extra_u_pts,
            (arm_u, base),
        ]

        inner_pts_local = [
            (inner, arm_v - 2.0),
            *extra_v_in,
            (inner, v2),
            (inner + dv, v2),
            (inner + dv, v1),
            (inner, v1),
            (inner, inner),
            (u1, inner),
            (u1, inner + du),
            (u2, inner + du),
            (u2, inner),
            *extra_u_in,
            (arm_u - 2.0, inner),
        ]

        ox, oy = zip(*[
            corner_to_target(u, v, c_idx, w_mm, h_mm, margin_mm, offset_x, offset_y)
            for u, v in outer_pts_local
        ])
        ix, iy = zip(*[
            corner_to_target(u, v, c_idx, w_mm, h_mm, margin_mm, offset_x, offset_y)
            for u, v in inner_pts_local
        ])

        ax.plot(ox, oy, color=c_line, linewidth=main_lw, solid_joinstyle="miter", solid_capstyle="butt", zorder=5)
        ax.plot(ix, iy, color=c_line, linewidth=inner_lw, solid_joinstyle="miter", solid_capstyle="butt", zorder=5)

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
            local_verts = make_micro_polygon(pu, pv, psz, scode)
            target_verts = [
                corner_to_target(u, v, c_idx, w_mm, h_mm, margin_mm, offset_x, offset_y)
                for u, v in local_verts
            ]
            patch = MplPolygon(target_verts, closed=True, facecolor=c_poly, edgecolor="none", zorder=6)
            ax.add_patch(patch)
