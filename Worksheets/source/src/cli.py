from __future__ import annotations

import argparse
import json
from pathlib import Path
import sys
from typing import Any, Dict, List, Optional

from pydantic import ValidationError

from src.codebook import generate_codebook
from src.exporter import export_all
from src.qa_validator import HAS_OPENCV, run_qa_gate
from src.schemas import load_config


def build_pipeline(config_path: Path, out_dir: Path) -> Dict[str, Any]:
    """Run full config validation, deterministic codebook allocation, export, and QA checks."""
    config = load_config(config_path)
    codebook = generate_codebook(len(config.exercises), min_hamming=5)
    artifacts = export_all(config, codebook, out_dir)

    for ex, code16 in zip(config.exercises, codebook):
        print(f"[OK] {ex.ws_id} (code=0x{code16:04X}) -> {ex.ws_id}.png, {ex.ws_id}_A4.pdf")
    print("[OK] WS-00 (Spec Blueprint) -> spec/WS-00.png, spec/WS-00.svg, spec/WS-00_A4.pdf")

    qa = run_qa_gate(artifacts["png_paths"], config.global_config)
    qa_path = out_dir / "qa_report.json"
    qa_path.write_text(json.dumps(qa, indent=2, ensure_ascii=False), encoding="utf-8")

    print("\n=== PRE-FLIGHT QA SUMMARY ===")
    for t in qa["targets"]:
        quad_str = f" | FAST={t.get('fast_total')} {t.get('fast_quadrants')}" if HAS_OPENCV else ""
        margin_str = f" | Margin15mm={'OK' if t.get('margin_15mm_clean') else 'FAIL'}"
        status = "PASS" if t["passed"] else "FAIL"
        print(
            f"  [{status}] {t['file']} | {t['size_px'][0]}x{t['size_px'][1]} {t['mode']} "
            f"| {t['file_size_mb']} MB{margin_str}{quad_str}"
        )
    if HAS_OPENCV:
        print(f"  Max cross-similarity (ORB): {qa['cross_similarity_max']}% (limit < 15%)")
    else:
        print("  [Note] Install opencv-python (`pip install opencv-python`) to enable FAST/ORB QA checks.")
    print(f"\nOutputs written to: {out_dir.resolve()}")

    return {"artifacts": artifacts, "qa": qa, "qa_path": qa_path}


def _build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="python -m src.cli",
        description="Vuforia AR Marker (Style A1.5) & Grade 12 POE Worksheet Pipeline.",
    )
    subparsers = parser.add_subparsers(dest="command", required=True)

    build_p = subparsers.add_parser("build", help="Generate PNG/SVG targets, A4 PDFs, Unity manifest, and QA report.")
    build_p.add_argument(
        "--config",
        type=Path,
        default=Path("config/exercises.json"),
        help="Path to exercises.json (default: config/exercises.json)",
    )
    build_p.add_argument(
        "--out",
        type=Path,
        default=Path("out"),
        help="Output directory (default: out)",
    )
    return parser


def main(argv: Optional[List[str]] = None) -> int:
    parser = _build_parser()
    args = parser.parse_args(argv)

    if args.command == "build":
        try:
            result = build_pipeline(args.config, args.out)
        except (FileNotFoundError, json.JSONDecodeError, ValidationError, ValueError) as exc:
            print(f"[ERROR] Configuration validation failed:\n{exc}", file=sys.stderr)
            return 1
        return 0 if result["qa"]["all_passed"] else 2
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
