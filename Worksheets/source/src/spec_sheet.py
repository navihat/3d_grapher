from __future__ import annotations

import copy
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Rectangle
from PIL import Image

from src.graph_plotter import draw_target_content, draw_verification_ruler
from src.schemas import (
    A4_HEIGHT_MM,
    A4_WIDTH_MM,
    MM_PER_INCH,
    PipelineConfig,
    compute_plot_layout,
)

CAD_BLUE = "#1D4ED8"
CAD_MARGIN_FILL = "#DBEAFE"
CAD_MARGIN_EDGE = "#3B82F6"
CAD_RED = "#DC2626"
CAD_TEAL = "#0F766E"
CAD_SLATE = "#64748B"

_LABEL_BBOX = dict(facecolor="white", edgecolor="none", pad=0.6, alpha=0.9)


def _as_dict(model_or_dict: Any) -> Dict[str, Any]:
    return model_or_dict.model_dump() if hasattr(model_or_dict, "model_dump") else model_or_dict


def _configure_fonts() -> None:
    plt.rcParams["font.family"] = "DejaVu Sans"
    plt.rcParams["mathtext.fontset"] = "dejavusans"


def _draw_dim_arrow(
    ax: plt.Axes,
    p1: Tuple[float, float],
    p2: Tuple[float, float],
    label: str,
    color: str,
    *,
    label_pos: Optional[Tuple[float, float]] = None,
    rotation: float = 0.0,
    fontsize: float = 7.0,
    fontweight: str = "normal",
    ha: str = "center",
    va: str = "center",
    lw: float = 0.75,
    zorder: int = 9,
) -> None:
    """Draw a double-headed CAD dimension arrow and an opaque-backed label."""
    ax.annotate(
        "",
        xy=p2,
        xytext=p1,
        arrowprops=dict(arrowstyle="<->", color=color, lw=lw, mutation_scale=8, shrinkA=0, shrinkB=0),
        zorder=zorder,
    )
    lx, ly = label_pos if label_pos is not None else ((p1[0] + p2[0]) / 2.0, (p1[1] + p2[1]) / 2.0)
    ax.text(
        lx,
        ly,
        label,
        fontsize=fontsize,
        fontweight=fontweight,
        color=color,
        rotation=rotation,
        ha=ha,
        va=va,
        bbox=_LABEL_BBOX,
        zorder=zorder + 1,
    )


def _pick_reference_exercise(config: PipelineConfig, codebook: List[int]) -> Tuple[Dict[str, Any], int]:
    """Return a copy of the first math-enabled exercise labeled WS-00 and its code16."""
    for ex, code16 in zip(config.exercises, codebook):
        if ex.math is not None:
            ex_dict = _as_dict(ex)
            ex_dict["ws_id"] = "WS-00"
            return ex_dict, code16
    raise ValueError("Cannot render WS-00 spec blueprint: no exercise with `math` configured.")


def draw_ws00_blueprint(
    ax: plt.Axes,
    config: PipelineConfig,
    codebook: List[int],
    *,
    offset_x: float = 0.0,
    offset_y: float = 0.0,
) -> Dict[str, Any]:
    """
    Draw the WS-00 physical specification blueprint (180x135 mm target + CAD annotations)
    at (offset_x, offset_y) in mm.
    """
    c = _as_dict(config.global_config)
    w_mm = float(c["target_width_mm"])
    h_mm = float(c["target_height_mm"])
    margin = float(c["safety_margin_mm"])
    unit = float(c["unit_scale_mm"])
    arm_mm = float(c["corner_arm_mm"])

    def tx(x: float) -> float:
        return offset_x + x

    def ty(y: float) -> float:
        return offset_y + y

    # 1. Translucent safety-margin ring (4 strips around the safe drawable core)
    margin_strips = [
        (0.0, h_mm - margin, w_mm, margin),
        (0.0, 0.0, w_mm, margin),
        (0.0, margin, margin, h_mm - 2.0 * margin),
        (w_mm - margin, margin, margin, h_mm - 2.0 * margin),
    ]
    for sx, sy, sw, sh in margin_strips:
        ax.add_patch(
            Rectangle(
                (tx(sx), ty(sy)),
                sw,
                sh,
                facecolor=CAD_MARGIN_FILL,
                edgecolor="none",
                alpha=0.45,
                zorder=1,
            )
        )

    # Safe drawable core dashed box & outer target border
    ax.add_patch(
        Rectangle(
            (tx(margin), ty(margin)),
            w_mm - 2.0 * margin,
            h_mm - 2.0 * margin,
            facecolor="none",
            edgecolor=CAD_MARGIN_EDGE,
            linewidth=0.8,
            linestyle="--",
            zorder=2,
        )
    )
    ax.add_patch(
        Rectangle(
            (tx(0.0), ty(0.0)),
            w_mm,
            h_mm,
            facecolor="none",
            edgecolor=CAD_BLUE,
            linewidth=1.1,
            zorder=3,
        )
    )

    # 2. Sample target content (first exercise with math, labeled WS-00, without (H))
    sample_ex, sample_code = _pick_reference_exercise(config, codebook)
    blueprint_cfg = copy.deepcopy(c)
    blueprint_cfg["show_region_h"] = False
    draw_target_content(ax, sample_ex, sample_code, blueprint_cfg, offset_x=offset_x, offset_y=offset_y)

    m = sample_ex["math"]
    unit = float(m.get("unit_scale_mm") or unit)
    layout = compute_plot_layout(m["x_axis_range"], m["y_axis_range"], c, unit_scale_mm=unit)
    ox = layout["x_origin_mm"]
    oy = layout["y_origin_mm"]
    px0, px1 = layout["plot_x0_mm"], layout["plot_x1_mm"]
    py0, py1 = layout["plot_y0_mm"], layout["plot_y1_mm"]
    pw, ph = px1 - px0, py1 - py0

    cx, cy = w_mm / 2.0, h_mm / 2.0
    dx_mm = ox - cx
    dz_mm = oy - cy
    dx_m = dx_mm / 1000.0
    dz_m = dz_mm / 1000.0
    margin_pct = (margin / w_mm) * 100.0

    # 3. Total Target Width & Height (compact outside offset fits within 15 mm A4 margins)
    for wx in (0.0, w_mm):
        ax.plot([tx(wx), tx(wx)], [ty(h_mm), ty(h_mm + 7.0)], color=CAD_BLUE, lw=0.6, zorder=8)
    _draw_dim_arrow(
        ax,
        (tx(0.0), ty(h_mm + 5.5)),
        (tx(w_mm), ty(h_mm + 5.5)),
        f"Target Width = {w_mm:.1f} mm ({w_mm / 1000.0:.3f} m)",
        CAD_BLUE,
        label_pos=(tx(cx), ty(h_mm + 8.0)),
        fontsize=7.8,
        fontweight="bold",
        va="bottom",
    )

    for wy in (0.0, h_mm):
        ax.plot([tx(0.0), tx(-7.0)], [ty(wy), ty(wy)], color=CAD_BLUE, lw=0.6, zorder=8)
    _draw_dim_arrow(
        ax,
        (tx(-5.5), ty(0.0)),
        (tx(-5.5), ty(h_mm)),
        f"Target Height = {h_mm:.1f} mm ({h_mm / 1000.0:.3f} m)",
        CAD_BLUE,
        label_pos=(tx(-8.0), ty(cy)),
        rotation=90.0,
        fontsize=7.8,
        fontweight="bold",
        ha="right",
    )

    # 4. Vuforia >8% safety margin dimensions (top & left)
    _draw_dim_arrow(
        ax,
        (tx(cx), ty(h_mm - margin)),
        (tx(cx), ty(h_mm)),
        f"Margin = {margin:.1f} mm ({margin_pct:.2f}% > 8%)",
        CAD_MARGIN_EDGE,
        label_pos=(tx(cx + 2.2), ty(h_mm - margin / 2.0)),
        fontsize=7.0,
        fontweight="bold",
        ha="left",
    )
    _draw_dim_arrow(
        ax,
        (tx(0.0), ty(cy)),
        (tx(margin), ty(cy)),
        f"Margin {margin:.1f} mm",
        CAD_MARGIN_EDGE,
        label_pos=(tx(margin + 2.0), ty(cy)),
        fontsize=6.8,
        ha="left",
    )

    # 5. Plot Box outline
    ax.add_patch(
        Rectangle(
            (tx(px0), ty(py0)),
            pw,
            ph,
            facecolor="none",
            edgecolor=CAD_SLATE,
            linewidth=0.85,
            linestyle=":",
            zorder=4,
        )
    )
    ax.text(
        tx(px1),
        ty(py1 + 1.5),
        f"Plot Box: {pw:.1f} × {ph:.1f} mm",
        fontsize=6.8,
        color=CAD_SLATE,
        ha="right",
        va="bottom",
        bbox=_LABEL_BBOX,
        zorder=9,
    )

    # 6. Center C, Origin O, 4 edge distances, and Unity Offset
    ax.plot([tx(cx - 2.4), tx(cx + 2.4)], [ty(cy), ty(cy)], color=CAD_RED, lw=0.9, zorder=8)
    ax.plot([tx(cx), tx(cx)], [ty(cy - 2.4), ty(cy + 2.4)], color=CAD_RED, lw=0.9, zorder=8)
    ax.plot([tx(cx), tx(ox)], [ty(cy), ty(oy)], color=CAD_RED, lw=0.75, ls="--", zorder=8)
    ax.text(
        tx(cx + 2.2),
        ty(cy + 1.8),
        f"Center C ({cx:.1f}, {cy:.1f})",
        fontsize=6.8,
        fontweight="bold",
        color=CAD_RED,
        ha="left",
        va="bottom",
        bbox=_LABEL_BBOX,
        zorder=10,
    )

    ax.add_patch(Circle((tx(ox), ty(oy)), radius=1.6, facecolor="none", edgecolor=CAD_RED, lw=1.1, zorder=9))
    ax.annotate(
        f"O ({ox:.1f}, {oy:.1f}) mm",
        xy=(tx(ox), ty(oy)),
        xytext=(tx(ox - 12.0), ty(oy + 10.0)),
        fontsize=7.0,
        fontweight="bold",
        color=CAD_RED,
        ha="right",
        va="center",
        bbox=_LABEL_BBOX,
        arrowprops=dict(arrowstyle="->", color=CAD_RED, lw=0.7),
        zorder=10,
    )

    # Witness lines from O to horizontal & vertical dimension tiers
    ax.plot([tx(ox), tx(ox)], [ty(0.0), ty(oy)], color=CAD_RED, lw=0.55, ls=":", zorder=7)
    ax.plot([tx(0.0), tx(w_mm)], [ty(oy), ty(oy)], color=CAD_RED, lw=0.55, ls=":", zorder=7)

    left_y = max(margin + 14.0, py0 - 13.0)
    right_y = max(margin + 6.5, py0 - 21.0)
    bot_x = max(margin + 30.0, px0 - 22.0)
    top_x = min(w_mm - margin - 33.5, px1 + 6.0)

    _draw_dim_arrow(
        ax,
        (tx(0.0), ty(left_y)),
        (tx(ox), ty(left_y)),
        f"O → Lề trái: {ox:.1f} mm",
        CAD_RED,
        label_pos=(tx(max(margin + 28.0, ox * 0.72)), ty(left_y + 1.3)),
        fontsize=6.8,
        va="bottom",
    )
    _draw_dim_arrow(
        ax,
        (tx(ox), ty(right_y)),
        (tx(w_mm), ty(right_y)),
        f"O → Lề phải: {w_mm - ox:.1f} mm",
        CAD_RED,
        label_pos=(tx(min(w_mm - margin - 32.0, ox + (w_mm - ox) * 0.35)), ty(right_y + 1.3)),
        fontsize=6.8,
        va="bottom",
    )
    _draw_dim_arrow(
        ax,
        (tx(bot_x), ty(0.0)),
        (tx(bot_x), ty(oy)),
        f"O → Lề dưới: {oy:.1f} mm",
        CAD_RED,
        label_pos=(tx(bot_x - 1.6), ty(max(11.0, oy * 0.25))),
        rotation=90.0,
        fontsize=6.8,
        ha="right",
    )
    _draw_dim_arrow(
        ax,
        (tx(top_x), ty(oy)),
        (tx(top_x), ty(h_mm)),
        f"O → Lề trên: {h_mm - oy:.1f} mm",
        CAD_RED,
        label_pos=(tx(top_x + 1.8), ty(min(h_mm - margin - 20.0, max(py1 + 14.0, (oy + h_mm) * 0.55)))),
        rotation=90.0,
        fontsize=6.8,
        ha="left",
    )

    ax.text(
        tx(cx + 7.0),
        ty(h_mm - margin - 4.5),
        f"Unity Offset (C → O):\nΔX = {dx_mm:+.1f} mm ({dx_m:+.4f} m)\nΔZ = {dz_mm:+.1f} mm ({dz_m:+.4f} m)",
        fontsize=6.7,
        fontweight="bold",
        color=CAD_RED,
        ha="center",
        va="top",
        bbox=dict(facecolor="white", edgecolor=CAD_RED, lw=0.6, pad=1.6, alpha=0.92),
        zorder=10,
    )

    # 7. Axis scale: dimension arrow spans exactly 1 unit (x = 0 -> x = 1) so the
    #    "1 unit = ... mm" label matches the drawn length whatever the tick spacing.
    t0, t1 = 0.0, 1.0
    sx0, sx1 = ox + t0 * unit, ox + t1 * unit
    scale_y = py0 - 2.0
    for sx in (sx0, sx1):
        ax.plot([tx(sx), tx(sx)], [ty(oy - 1.2), ty(scale_y - 1.5)], color=CAD_TEAL, lw=0.6, ls=":", zorder=8)
    _draw_dim_arrow(
        ax,
        (tx(sx0), ty(scale_y)),
        (tx(sx1), ty(scale_y)),
        f"1 unit = {unit:.1f} mm ({unit / 1000.0:.3f} m)",
        CAD_TEAL,
        label_pos=(tx((sx0 + sx1) / 2.0), ty(scale_y - 1.8)),
        fontsize=6.8,
        fontweight="bold",
        va="top",
    )

    # 8. A1.5 TR Corner arm lengths + params callout + WS-00 Badge position callout
    arm_u = arm_mm
    arm_v = arm_mm + 2.0
    ax.plot([tx(w_mm - margin - arm_u), tx(w_mm - margin - arm_u)], [ty(h_mm - margin), ty(h_mm - margin + 3.8)], color=CAD_TEAL, lw=0.55, zorder=8)
    ax.plot([tx(w_mm - margin), tx(w_mm - margin)], [ty(h_mm - margin), ty(h_mm - margin + 3.8)], color=CAD_TEAL, lw=0.55, zorder=8)
    _draw_dim_arrow(
        ax,
        (tx(w_mm - margin - arm_u), ty(h_mm - margin + 2.4)),
        (tx(w_mm - margin), ty(h_mm - margin + 2.4)),
        f"arm_u = {arm_u:.1f} mm",
        CAD_TEAL,
        label_pos=(tx(w_mm - margin - arm_u / 2.0), ty(h_mm - margin + 3.9)),
        fontsize=6.7,
        va="bottom",
    )

    ax.plot([tx(w_mm - margin), tx(w_mm - margin + 3.8)], [ty(h_mm - margin - arm_v), ty(h_mm - margin - arm_v)], color=CAD_TEAL, lw=0.55, zorder=8)
    ax.plot([tx(w_mm - margin), tx(w_mm - margin + 3.8)], [ty(h_mm - margin), ty(h_mm - margin)], color=CAD_TEAL, lw=0.55, zorder=8)
    _draw_dim_arrow(
        ax,
        (tx(w_mm - margin + 2.4), ty(h_mm - margin - arm_v)),
        (tx(w_mm - margin + 2.4), ty(h_mm - margin)),
        f"arm_v = {arm_v:.1f} mm",
        CAD_TEAL,
        label_pos=(tx(w_mm - margin + 3.9), ty(h_mm - margin - arm_v / 2.0)),
        rotation=90.0,
        fontsize=6.7,
        ha="left",
    )

    ax.annotate(
        f"A1.5 Corner:\nmain={c['main_stroke_mm']}mm, inner={c['inner_stroke_mm']}mm\n"
        f"gap={c['stroke_center_gap_mm']}mm, step={c['step_depth_mm']}mm\n"
        f"poly={c['polygon_size_mm']}mm",
        xy=(tx(w_mm - margin - 6.0), ty(margin + 18.0)),
        xytext=(tx(w_mm - margin - 1.5), ty(cy - 5.0)),
        fontsize=6.5,
        color=CAD_TEAL,
        ha="right",
        va="center",
        bbox=dict(facecolor="white", edgecolor=CAD_TEAL, lw=0.6, pad=1.5, alpha=0.92),
        arrowprops=dict(arrowstyle="->", color=CAD_TEAL, lw=0.7),
        zorder=10,
    )

    ax.annotate(
        "Badge x=36.5 mm, y_top=26.5 mm",
        xy=(tx(38.0), ty(h_mm - 38.0)),
        xytext=(tx(28.0), ty(h_mm - 47.0)),
        fontsize=6.7,
        color=CAD_TEAL,
        ha="left",
        va="top",
        bbox=_LABEL_BBOX,
        arrowprops=dict(arrowstyle="->", color=CAD_TEAL, lw=0.7),
        zorder=10,
    )

    return {
        "targetWidthMm": w_mm,
        "targetHeightMm": h_mm,
        "safetyMarginMm": margin,
        "originTargetMm": [round(ox, 3), round(oy, 3)],
        "unityOffsetMeters": {"x": round(dx_m, 6), "z": round(dz_m, 6)},
    }


def _draw_table(
    ax: plt.Axes,
    x0: float,
    y_top: float,
    col_widths: List[float],
    headers: List[str],
    rows: List[List[str]],
    *,
    row_h: float = 5.4,
    header_h: float = 6.0,
    fontsize: float = 6.9,
    col_aligns: Optional[List[str]] = None,
) -> float:
    """Draw a clean vector table on `ax` and return the bottom y coordinate."""
    total_w = sum(col_widths)
    aligns = col_aligns or ["center"] * len(col_widths)

    def draw_row(y_hi: float, h: float, cells: List[str], *, fill: str, bold: bool) -> None:
        ax.add_patch(Rectangle((x0, y_hi - h), total_w, h, facecolor=fill, edgecolor="#CBD5E1", lw=0.55, zorder=2))
        cx = x0
        for idx, (cw, text, align) in enumerate(zip(col_widths, cells, aligns)):
            if idx > 0:
                ax.plot([cx, cx], [y_hi - h, y_hi], color="#CBD5E1", lw=0.5, zorder=3)
            pad = 1.4
            tx_pos = cx + pad if align == "left" else (cx + cw - pad if align == "right" else cx + cw / 2.0)
            ax.text(
                tx_pos,
                y_hi - h / 2.0,
                text,
                fontsize=fontsize,
                fontweight="bold" if bold else "normal",
                color="#1E293B",
                ha=align,
                va="center",
                zorder=4,
            )
            cx += cw

    draw_row(y_top, header_h, headers, fill="#DBEAFE", bold=True)
    y_curr = y_top - header_h
    for r_idx, row in enumerate(rows):
        fill = "#FFFFFF" if r_idx % 2 == 0 else "#F8FAFC"
        draw_row(y_curr, row_h, row, fill=fill, bold=False)
        y_curr -= row_h
    return y_curr


def draw_ws00_a4_page(
    config: PipelineConfig,
    codebook: List[int],
    manifest_entries: Optional[List[Dict[str, Any]]] = None,
) -> plt.Figure:
    """Render 210x297 mm A4 spec sheet with 1:1 WS-00 blueprint + param & offset tables + 5cm ruler."""
    _configure_fonts()
    c = _as_dict(config.global_config)
    colors = c["colors"]
    w_mm = float(c["target_width_mm"])
    h_mm = float(c["target_height_mm"])
    margin = float(c["safety_margin_mm"])
    unit = float(c["unit_scale_mm"])
    dpi = int(c["dpi"])

    fig = plt.figure(figsize=(A4_WIDTH_MM / MM_PER_INCH, A4_HEIGHT_MM / MM_PER_INCH), facecolor=colors["background"])
    ax = fig.add_axes([0.0, 0.0, 1.0, 1.0])
    ax.set_xlim(0.0, A4_WIDTH_MM)
    ax.set_ylim(0.0, A4_HEIGHT_MM)
    ax.set_aspect("equal")
    ax.axis("off")

    # Header
    ax.text(
        105.0,
        290.5,
        "BẢN VẼ KỸ THUẬT & THÔNG SỐ VẬT LÝ MARKER AR (WS-00 — STYLE A1.5)",
        fontsize=11.8,
        fontweight="bold",
        color=colors["text"],
        ha="center",
        va="top",
    )
    ax.plot([15.0, 195.0], [283.5, 283.5], color="#CBD5E1", lw=0.7)

    # Top half: 1:1 Target blueprint (180x135 mm at target_x0=15.0, target_y0=132.0)
    target_x0 = (A4_WIDTH_MM - w_mm) / 2.0
    target_y0 = 132.0
    draw_ws00_blueprint(ax, config, codebook, offset_x=target_x0, offset_y=target_y0)

    # Section divider
    ax.plot([15.0, 195.0], [125.0, 125.0], color="#94A3B8", lw=0.7, ls="--")

    # Bottom half: Table 1 (Global Config)
    px_w = int(round((w_mm / MM_PER_INCH) * dpi))
    px_h = int(round((h_mm / MM_PER_INCH) * dpi))
    margin_pct = (margin / w_mm) * 100.0
    core_w, core_h = w_mm - 2.0 * margin, h_mm - 2.0 * margin

    ax.text(15.0, 122.2, "1. THÔNG SỐ CẤU HÌNH TOÀN CỤC (global_config)", fontsize=8.8, fontweight="bold", color=colors["text"], ha="left", va="top")
    t1_rows = [
        [
            "Kích thước Target",
            f"{w_mm:.1f} × {h_mm:.1f} mm ({w_mm / 1000.0:.3f} × {h_mm / 1000.0:.3f} m)",
            "Độ phân giải PNG",
            f"{dpi} DPI ({px_w} × {px_h} px, RGB 24-bit)",
        ],
        [
            "Lề an toàn Vuforia",
            f"{margin:.1f} mm ({margin_pct:.2f}% > 8%) | Lõi {core_w:.0f} × {core_h:.0f} mm",
            "Tỉ lệ hệ trục",
            f"1 unit = {unit:.1f} mm ({unit / 1000.0:.3f} m)",
        ],
        [
            "Cụm góc A1.5",
            f"arm={c['corner_arm_mm']}mm, main={c['main_stroke_mm']}mm, inner={c['inner_stroke_mm']}mm",
            "Chi tiết góc & (H)",
            f"gap={c['stroke_center_gap_mm']}, step={c['step_depth_mm']}, poly={c['polygon_size_mm']} mm | H={c['show_region_h']}",
        ],
    ]
    y_after_t1 = _draw_table(
        ax,
        15.0,
        117.0,
        [31.0, 59.0, 31.0, 59.0],
        ["Tham số", "Giá trị", "Tham số", "Giá trị"],
        t1_rows,
        row_h=5.2,
        header_h=5.4,
        fontsize=6.4,
        col_aligns=["left", "left", "left", "left"],
    )

    # Table 2: Origin O & Unity Offsets for all exercises
    t2_title_y = y_after_t1 - 4.0
    ax.text(15.0, t2_title_y, "2. TỌA ĐỘ GỐC O & UNITY OFFSET THEO TỪNG PHIẾU (WS-01..WS-XX)", fontsize=8.8, fontweight="bold", color=colors["text"], ha="left", va="top")

    manifest_by_id = {m["ws_id"]: m for m in (manifest_entries or [])}
    t2_rows: List[List[str]] = []
    for ex, code16 in zip(config.exercises, codebook):
        entry = manifest_by_id.get(ex.ws_id)
        if entry is not None:
            ox_mm, oy_mm = entry["originTargetMm"]
            dx_m = entry["originOffsetMeters"]["x"]
            dz_m = entry["originOffsetMeters"]["z"]
        elif ex.math is not None:
            layout = compute_plot_layout(
                ex.math.x_axis_range,
                ex.math.y_axis_range,
                c,
                unit_scale_mm=ex.math.unit_scale_mm,
            )
            ox_mm, oy_mm = layout["x_origin_mm"], layout["y_origin_mm"]
            dx_m = (ox_mm - w_mm / 2.0) / 1000.0
            dz_m = (oy_mm - h_mm / 2.0) / 1000.0
        else:
            ox_mm, oy_mm = w_mm / 2.0, h_mm / 2.0
            dx_m, dz_m = 0.0, 0.0

        dist_l = ox_mm
        dist_r = w_mm - ox_mm
        dist_t = h_mm - oy_mm
        dist_b = oy_mm
        if ex.math is not None:
            fn_label = (
                f"{ex.math.label_latex}, {ex.math.label2_latex}"
                if ex.math.label2_latex
                else ex.math.label_latex
            )
        else:
            fn_label = "—"

        t2_rows.append([
            ex.ws_id,
            f"0x{code16:04X}",
            fn_label,
            f"({ox_mm:.1f}, {oy_mm:.1f})",
            f"{dist_l:.1f} / {dist_r:.1f} / {dist_t:.1f} / {dist_b:.1f}",
            f"({dx_m:+.4f}, {dz_m:+.4f})",
        ])

    t2_top_y = t2_title_y - 5.0
    avail_h = max(25.0, t2_top_y - 20.0)
    row_h = min(6.2, (avail_h - 6.0) / max(1, len(t2_rows)))
    _draw_table(
        ax,
        15.0,
        t2_top_y,
        [16.0, 20.0, 32.0, 26.0, 48.0, 38.0],
        ["Mã bài", "Code 16-bit", "Hàm số", "O (x, y) mm", "Cách 4 lề (T / P / Tr / D) mm", "Unity Offset (ΔX, ΔZ) m"],
        t2_rows,
        row_h=row_h,
        header_h=5.8,
        fontsize=6.8,
        col_aligns=["center", "center", "center", "center", "center", "center"],
    )

    # Footer + 5.0 cm print verification ruler
    ax.plot([15.0, 195.0], [14.5, 14.5], color="#DDDDDD", lw=0.6)
    draw_verification_ruler(ax, "Toán 12 AR • Bản vẽ kỹ thuật WS-00", colors)
    return fig


def export_ws00_spec(
    config: PipelineConfig,
    codebook: List[int],
    manifest_entries: List[Dict[str, Any]],
    spec_dir: Path,
) -> Dict[str, Path]:
    """Export out/spec/WS-00.svg, WS-00.png (300 DPI RGB), and WS-00_A4.pdf."""
    _configure_fonts()
    spec_dir.mkdir(parents=True, exist_ok=True)

    c = _as_dict(config.global_config)
    w_mm = float(c["target_width_mm"])
    h_mm = float(c["target_height_mm"])
    dpi = int(c["dpi"])
    bg = c["colors"]["background"]

    pad_mm = 22.0
    canvas_w = w_mm + 2.0 * pad_mm
    canvas_h = h_mm + 2.0 * pad_mm
    expected_px = (int(round((canvas_w / MM_PER_INCH) * dpi)), int(round((canvas_h / MM_PER_INCH) * dpi)))

    fig = plt.figure(figsize=(canvas_w / MM_PER_INCH, canvas_h / MM_PER_INCH), dpi=dpi, facecolor=bg)
    ax = fig.add_axes([0.0, 0.0, 1.0, 1.0])
    ax.set_xlim(0.0, canvas_w)
    ax.set_ylim(0.0, canvas_h)
    ax.set_aspect("equal")
    ax.axis("off")

    draw_ws00_blueprint(ax, config, codebook, offset_x=pad_mm, offset_y=pad_mm)

    svg_path = spec_dir / "WS-00.svg"
    png_path = spec_dir / "WS-00.png"
    fig.savefig(svg_path, format="svg", facecolor=bg)
    fig.savefig(png_path, format="png", dpi=dpi, facecolor=bg)
    plt.close(fig)

    with Image.open(png_path) as img:
        rgb = img.convert("RGB")
        if rgb.size != expected_px:
            rgb = rgb.resize(expected_px, Image.Resampling.LANCZOS)
        rgb.save(png_path, format="PNG", dpi=(dpi, dpi), optimize=True)

    fig_a4 = draw_ws00_a4_page(config, codebook, manifest_entries)
    pdf_path = spec_dir / "WS-00_A4.pdf"
    fig_a4.savefig(pdf_path, format="pdf", facecolor=bg)
    plt.close(fig_a4)

    return {"svg": svg_path, "png": png_path, "pdf": pdf_path}
