from __future__ import annotations

import math
from pathlib import Path
from typing import TYPE_CHECKING, Any, Dict, List

import numpy as np
from PIL import Image

if TYPE_CHECKING:
    from src.schemas import GlobalConfig

MM_PER_INCH = 25.4

try:
    import cv2
    HAS_OPENCV = True
except ImportError:
    HAS_OPENCV = False


def _cfg_dict(cfg: GlobalConfig | Dict[str, Any]) -> Dict[str, Any]:
    return cfg.model_dump() if hasattr(cfg, "model_dump") else cfg


def run_qa_gate(png_paths: List[Path], cfg: GlobalConfig | Dict[str, Any]) -> Dict[str, Any]:
    """
    Validate generated target PNG files:
      - Exact pixel dimensions (e.g. 2126x1594 px at 300 DPI), RGB 24-bit, < 2.25 MB
      - Strict 15 mm white safety margin around all 4 edges (all pixels >= 250)
      - OpenCV FAST corner density per quadrant (>= 30) and ORB cross-similarity (< 15%)
    """
    c = _cfg_dict(cfg)
    w_mm = c["target_width_mm"]
    h_mm = c["target_height_mm"]
    dpi = c["dpi"]
    margin_px = int(math.floor((c["safety_margin_mm"] / MM_PER_INCH) * dpi))
    expected_w = int(round((w_mm / MM_PER_INCH) * dpi))
    expected_h = int(round((h_mm / MM_PER_INCH) * dpi))

    report: Dict[str, Any] = {
        "opencv_enabled": HAS_OPENCV,
        "targets": [],
        "cross_similarity_max": 0.0,
        "cross_similarity_ok": True,
        "all_passed": True,
    }

    descriptors: Dict[str, Any] = {}
    orb = cv2.ORB_create(nfeatures=600) if HAS_OPENCV else None
    fast = cv2.FastFeatureDetector_create(threshold=25, nonmaxSuppression=True) if HAS_OPENCV else None

    for path in png_paths:
        size_mb = path.stat().st_size / (1024 * 1024)
        with Image.open(path) as im:
            im_w, im_h = im.size
            im_mode = im.mode
            gray_np = np.asarray(im.convert("L"), dtype=np.uint8)

        size_ok = (im_w == expected_w and im_h == expected_h and im_mode == "RGB" and size_mb < 2.25)

        top_min = int(gray_np[:margin_px, :].min())
        bot_min = int(gray_np[-margin_px:, :].min())
        left_min = int(gray_np[:, :margin_px].min())
        right_min = int(gray_np[:, -margin_px:].min())
        margin_ok = min(top_min, bot_min, left_min, right_min) >= 250

        item: Dict[str, Any] = {
            "file": path.name,
            "size_px": [im_w, im_h],
            "mode": im_mode,
            "file_size_mb": round(size_mb, 3),
            "size_ok": size_ok,
            "margin_15mm_clean": margin_ok,
            "margin_min_intensity": min(top_min, bot_min, left_min, right_min),
        }

        if HAS_OPENCV:
            kps = fast.detect(gray_np, None)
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

            _, desc = orb.detectAndCompute(gray_np, None)
            descriptors[path.name] = desc

            min_quad = min(quad_counts.values())
            features_ok = min_quad >= 30
            item.update({
                "fast_total": len(kps),
                "fast_quadrants": quad_counts,
                "features_ok": features_ok,
            })
            passed = size_ok and margin_ok and features_ok
        else:
            passed = size_ok and margin_ok

        item["passed"] = passed
        if not passed:
            report["all_passed"] = False
        report["targets"].append(item)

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
        max_sim_pct = round(max_sim * 100.0, 2)
        report["cross_similarity_max"] = max_sim_pct
        report["cross_similarity_ok"] = max_sim_pct < 15.0
        report["cross_pairs"] = pairs
        if not report["cross_similarity_ok"]:
            report["all_passed"] = False

    return report
