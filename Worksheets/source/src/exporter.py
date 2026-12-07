from __future__ import annotations

import json
from pathlib import Path
import textwrap
from typing import Any, Dict, List, Tuple

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.backends.backend_pdf import PdfPages
from PIL import Image

from src.graph_plotter import draw_target_content, draw_verification_ruler
from src.schemas import (
    A4_HEIGHT_MM,
    A4_WIDTH_MM,
    ExerciseConfig,
    GlobalConfig,
    MM_PER_INCH,
    PipelineConfig,
    mm_to_pt,
)
from src.spec_sheet import export_ws00_spec


def configure_matplotlib_fonts() -> None:
    """Configure bundled DejaVu Sans fonts with full Vietnamese + mathtext coverage."""
    plt.rcParams["font.family"] = "DejaVu Sans"
    plt.rcParams["mathtext.fontset"] = "dejavusans"


def _as_dict(model_or_dict: Any) -> Dict[str, Any]:
    return model_or_dict.model_dump() if hasattr(model_or_dict, "model_dump") else model_or_dict


def export_target_files(
    ex: ExerciseConfig | Dict[str, Any],
    code16: int,
    cfg: GlobalConfig | Dict[str, Any],
    targets_dir: Path,
) -> Tuple[Path, Dict[str, Any]]:
    """Export 300 DPI RGB 24-bit PNG and pure vector SVG target files."""
    configure_matplotlib_fonts()
    c = _as_dict(cfg)
    e = _as_dict(ex)
    w_mm = c["target_width_mm"]
    h_mm = c["target_height_mm"]
    dpi = c["dpi"]
    expected_px = (int(round(w_mm / MM_PER_INCH * dpi)), int(round(h_mm / MM_PER_INCH * dpi)))

    fig = plt.figure(figsize=(w_mm / MM_PER_INCH, h_mm / MM_PER_INCH), dpi=dpi, facecolor=c["colors"]["background"])
    ax = fig.add_axes([0.0, 0.0, 1.0, 1.0])
    ax.set_xlim(0.0, w_mm)
    ax.set_ylim(0.0, h_mm)
    ax.set_aspect("equal")
    ax.axis("off")

    calib = draw_target_content(ax, e, code16, c, offset_x=0.0, offset_y=0.0)

    svg_path = targets_dir / f"{e['ws_id']}.svg"
    png_path = targets_dir / f"{e['ws_id']}.png"

    fig.savefig(svg_path, format="svg", facecolor=c["colors"]["background"])
    fig.savefig(png_path, format="png", dpi=dpi, facecolor=c["colors"]["background"])
    plt.close(fig)

    with Image.open(png_path) as img:
        rgb = img.convert("RGB")
        if rgb.size != expected_px:
            rgb = rgb.resize(expected_px, Image.Resampling.LANCZOS)
        rgb.save(png_path, format="PNG", dpi=(dpi, dpi), optimize=True)

    return png_path, calib


def _wrap_line(text: str, width: int = 112) -> str:
    if len(text) <= width:
        return text
    return textwrap.fill(text, width=width)


def draw_a4_worksheet_page(
    ex: ExerciseConfig | Dict[str, Any],
    code16: int,
    cfg: GlobalConfig | Dict[str, Any],
) -> plt.Figure:
    """Render a full 210x297 mm A4 portrait worksheet with 1:1 Target + POE + 5cm ruler."""
    configure_matplotlib_fonts()
    c = _as_dict(cfg)
    e = _as_dict(ex)
    colors = c["colors"]
    w_mm = c["target_width_mm"]

    fig = plt.figure(figsize=(A4_WIDTH_MM / MM_PER_INCH, A4_HEIGHT_MM / MM_PER_INCH), facecolor=colors["background"])
    ax = fig.add_axes([0.0, 0.0, 1.0, 1.0])
    ax.set_xlim(0.0, A4_WIDTH_MM)
    ax.set_ylim(0.0, A4_HEIGHT_MM)
    ax.set_aspect("equal")
    ax.axis("off")

    # Header
    ax.text(105.0, 286.0, "PHIẾU HỌC TẬP TOÁN 12 • ỨNG DỤNG CÔNG NGHỆ AR", fontsize=14.5, fontweight="bold", color=colors["text"], ha="center", va="top")
    title_fs = 9.0 if len(e["title"]) > 36 else 9.6
    ax.text(15.0, 276.5, f"BÀI TẬP: {e['title']}", fontsize=title_fs, fontweight="bold", color=colors["text"], ha="left", va="top")
    ax.text(195.0, 276.5, f"Mã số: {e['ws_id']}  |  {e['sheet_label']}", fontsize=9.0, color=colors["muted"], ha="right", va="top")
    ax.plot([15.0, 195.0], [271.0, 271.0], color="#CCCCCC", lw=0.8)
    ax.text(195.0, 268.2, "[AR] QUÉT 4 GÓC ĐỂ XEM MÔ HÌNH 3D", fontsize=8.5, fontweight="bold", color=colors["muted"], ha="right", va="top")

    # Target Zone embedded at exact 1:1 physical scale (180x135 mm)
    target_x0 = (A4_WIDTH_MM - w_mm) / 2.0
    target_y0 = 128.0
    draw_target_content(ax, e, code16, c, offset_x=target_x0, offset_y=target_y0)

    # Divider between Target and POE
    ax.plot([15.0, 68.0], [123.0, 123.0], color="#AAAAAA", lw=0.7, ls="--")
    ax.text(105.0, 123.0, "PHẦN HOẠT ĐỘNG HỌC TẬP (POE)", fontsize=10.5, fontweight="bold", color=colors["text"], ha="center", va="center")
    ax.plot([142.0, 195.0], [123.0, 123.0], color="#AAAAAA", lw=0.7, ls="--")

    # POE Section
    poe = e["poe_content"]
    m = e.get("math")
    y_cursor = 114.5

    # 1. Predict
    ax.text(15.0, y_cursor, "1. DỰ ĐOÁN (Predict)", fontsize=10, fontweight="bold", color=colors["text"], ha="left", va="top")
    ax.text(15.0, y_cursor - 5.2, _wrap_line(poe["predict_prompt"]), fontsize=8.8, color=colors["text"], ha="left", va="top")
    for line_i in range(2):
        yl = y_cursor - 12.5 - line_i * 6.5
        ax.plot([15.0, 195.0], [yl, yl], color="#999999", lw=0.6, ls=":")

    # 2. Observe
    y_cursor = 88.0
    ex_type = m.get("exercise_type", "volume") if m else "volume"
    observe_intro = {
        "area": "Đưa camera ứng dụng AR quét 4 góc ở trên và quan sát miền hình phẳng 2D:",
        "area_and_volume": "Đưa camera ứng dụng AR quét 4 góc ở trên và quan sát mô hình 2D/3D:",
    }.get(ex_type, "Đưa camera ứng dụng AR quét 4 góc ở trên và quan sát khối tròn xoay 3D:")
    ax.text(15.0, y_cursor, "2. QUAN SÁT (Observe - Quét AR)", fontsize=10, fontweight="bold", color=colors["text"], ha="left", va="top")
    ax.text(15.0, y_cursor - 5.2, observe_intro, fontsize=8.8, color=colors["text"], ha="left", va="top")
    for idx, chk in enumerate(poe["observe_checks"]):
        yc = y_cursor - 11.2 - idx * 6.5
        ax.text(15.0, yc, _wrap_line(f"☐  {chk}"), fontsize=8.8, color=colors["text"], ha="left", va="top")
    ax.plot([15.0, 195.0], [y_cursor - 24.5, y_cursor - 24.5], color="#999999", lw=0.6, ls=":")

    # 3. Explain
    y_cursor = 58.0
    ax.text(15.0, y_cursor, "3. GIẢI THÍCH & TÍNH TOÁN (Explain)", fontsize=10, fontweight="bold", color=colors["text"], ha="left", va="top")
    ex_type = m.get("exercise_type", "volume") if m else "volume"
    if not m:
        ax.text(15.0, y_cursor - 5.2, "Thiết lập công thức tích phân tính thể tích V của khối tròn xoay:", fontsize=8.8, color=colors["text"], ha="left", va="top")
        ax.text(15.0, y_cursor - 13.5, "Công thức:  V = .............................................................................", fontsize=9.2, color=colors["text"], ha="left", va="center")
        ax.text(15.0, y_cursor - 23.0, "Biến đổi:  ..................................................................................", fontsize=9.2, color=colors["text"], ha="left", va="center")
        ax.text(15.0, y_cursor - 31.5, "Thể tích cuối cùng:  V = ................................................. (đơn vị thể tích)", fontsize=9.2, color=colors["text"], ha="left", va="center")
    elif ex_type == "area":
        ax.text(15.0, y_cursor - 5.2, "Thiết lập công thức tích phân tính diện tích hình phẳng S:", fontsize=8.8, color=colors["text"], ha="left", va="top")
        formula_tex = m.get("area_formula_latex") or m.get("volume_formula_latex") or ""
        ax.text(105.0, y_cursor - 13.5, formula_tex, fontsize=11.0, color=colors["text"], ha="center", va="center")
        ax.text(15.0, y_cursor - 23.0, f"Biến đổi:  {m['step_hint_latex']}  = .........................................................................", fontsize=9.0, color=colors["text"], ha="left", va="center")
        ax.text(15.0, y_cursor - 31.5, "Diện tích cuối cùng:  S = ................................................. (đơn vị diện tích)", fontsize=9.2, color=colors["text"], ha="left", va="center")
    elif ex_type == "area_and_volume":
        ax.text(15.0, y_cursor - 5.2, "Thiết lập công thức tính diện tích S của (H) và thể tích V khối tròn xoay quanh Ox:", fontsize=8.8, color=colors["text"], ha="left", va="top")
        area_tex = m.get("area_formula_latex") or ""
        vol_tex = m.get("volume_formula_latex") or ""
        ax.text(15.0, y_cursor - 13.0, f"Diện tích:  {area_tex}    |    Thể tích:  {vol_tex}", fontsize=9.8, color=colors["text"], ha="left", va="center")
        ax.text(15.0, y_cursor - 22.5, f"Biến đổi:  {m['step_hint_latex']}  = .............................................................", fontsize=8.8, color=colors["text"], ha="left", va="center")
        ax.text(15.0, y_cursor - 31.5, "Kết quả:  S = .................................... (đvdt)   |   V = .................................... (đvtt)", fontsize=9.2, color=colors["text"], ha="left", va="center")
    else:
        ax.text(15.0, y_cursor - 5.2, "Thiết lập công thức tích phân tính thể tích V của khối tròn xoay:", fontsize=8.8, color=colors["text"], ha="left", va="top")
        ax.text(105.0, y_cursor - 13.5, m["volume_formula_latex"], fontsize=11.5, color=colors["text"], ha="center", va="center")
        ax.text(15.0, y_cursor - 23.0, f"Biến đổi:  {m['step_hint_latex']}  = .........................................................................", fontsize=9.2, color=colors["text"], ha="left", va="center")
        ax.text(15.0, y_cursor - 31.5, "Thể tích cuối cùng:  V = ................................................. (đơn vị thể tích)", fontsize=9.2, color=colors["text"], ha="left", va="center")

    # Student Footer & 5.0 cm Verification Ruler
    ax.text(15.0, 19.0, "Học sinh: .................................................................   Lớp: ................   Ngày: ......./......./2026", fontsize=8.5, color=colors["text"], ha="left", va="center")
    ax.plot([15.0, 195.0], [14.5, 14.5], color="#DDDDDD", lw=0.6)
    draw_verification_ruler(ax, f"Hệ thống học liệu Toán 12 AR • Vuforia Target {e['ws_id']}", colors)

    return fig


def export_all(
    config: PipelineConfig,
    codebook: List[int],
    out_dir: Path,
) -> Dict[str, Any]:
    """Export all target PNG/SVG files, A4 PDFs, and Unity calibration manifest."""
    configure_matplotlib_fonts()
    targets_dir = out_dir / "targets"
    worksheets_dir = out_dir / "worksheets"
    unity_dir = out_dir / "unity"
    for d in (targets_dir, worksheets_dir, unity_dir):
        d.mkdir(parents=True, exist_ok=True)

    cfg = config.global_config
    bg = cfg.colors.background
    png_paths: List[Path] = []
    svg_paths: List[Path] = []
    pdf_paths: List[Path] = []
    manifest_entries: List[Dict[str, Any]] = []

    combined_pdf_path = worksheets_dir / "All_Worksheets_A4.pdf"
    with PdfPages(combined_pdf_path) as combined_pdf:
        for ex, code16 in zip(config.exercises, codebook):
            png_path, calib = export_target_files(ex, code16, cfg, targets_dir)
            png_paths.append(png_path)
            svg_paths.append(targets_dir / f"{ex.ws_id}.svg")
            manifest_entries.append(calib)

            fig_a4 = draw_a4_worksheet_page(ex, code16, cfg)
            single_pdf_path = worksheets_dir / f"{ex.ws_id}_A4.pdf"
            fig_a4.savefig(single_pdf_path, format="pdf", facecolor=bg)
            combined_pdf.savefig(fig_a4, facecolor=bg)
            plt.close(fig_a4)
            pdf_paths.append(single_pdf_path)

    manifest_path = unity_dir / "manifest.json"
    manifest_payload = {
        "schemaVersion": "1.0",
        "cornerStyle": cfg.corner_style,
        "vuforiaTargetWidthMeters": round(cfg.target_width_mm / 1000.0, 4),
        "worksheets": manifest_entries,
    }
    manifest_path.write_text(json.dumps(manifest_payload, indent=2, ensure_ascii=False), encoding="utf-8")

    spec_paths = export_ws00_spec(config, codebook, manifest_entries, out_dir / "spec")

    return {
        "png_paths": png_paths,
        "svg_paths": svg_paths,
        "pdf_paths": pdf_paths,
        "combined_pdf_path": combined_pdf_path,
        "manifest_path": manifest_path,
        "spec_paths": spec_paths,
    }
