using System;
using UnityEngine;

namespace Grapher.Tracking.Calibration
{
    /// <summary>
    /// Mô hình dữ liệu phân tích tệp manifest.json sinh ra từ pipeline tạo marker.
    /// Hỗ trợ cả định dạng chuẩn của AR_test_GenMaker (worksheets / ws_id / originOffsetMeters)
    /// và định dạng snake_case (targets / target_id / origin_offset_meters).
    /// </summary>
    [Serializable]
    public class CalibrationManifest
    {
        // Định dạng AR_test_GenMaker (camelCase)
        public string schemaVersion;
        public string cornerStyle;
        public float vuforiaTargetWidthMeters;
        public TargetEntry[] worksheets;

        // Định dạng snake_case cũ
        public string schema_version;
        public float target_width_meters;
        public float target_height_meters;
        public float unit_scale_meters = 0.01f;
        public TargetEntry[] targets;

        [Serializable]
        public class TargetEntry
        {
            // Định dạng AR_test_GenMaker
            public string ws_id;
            public string code16_hex;
            public float targetWidthMeters;
            public float targetHeightMeters;
            public float unitScaleMeters;
            public float[] originTargetMm;
            public OriginOffsetMeters originOffsetMeters;
            public string expression;
            public float[] domain;
            public float exactVolume;

            // Định dạng snake_case cũ
            public string target_id;
            public int seed_code_final;
            public string corner_code_16bit;
            public string image_file;
            public OriginMm origin_mm;
            public OriginOffsetMeters origin_offset_meters;
            public MathSpec math;

            public string ResolveTargetId()
            {
                if (!string.IsNullOrWhiteSpace(target_id))
                {
                    return target_id.Trim();
                }
                return string.IsNullOrWhiteSpace(ws_id) ? string.Empty : ws_id.Trim();
            }

            public Vector2 ResolveOffsetMeters()
            {
                if (originOffsetMeters != null && originOffsetMeters.HasValue)
                {
                    return originOffsetMeters.ToVector2();
                }
                if (origin_offset_meters != null && origin_offset_meters.HasValue)
                {
                    return origin_offset_meters.ToVector2();
                }
                return Vector2.zero;
            }

            public float ResolveUnitScale(float manifestFallback)
            {
                if (unitScaleMeters > 0f)
                {
                    return unitScaleMeters;
                }
                return manifestFallback > 0f ? manifestFallback : 0.01f;
            }

            public float ResolveTargetWidth(float manifestFallback)
            {
                return targetWidthMeters > 0f ? targetWidthMeters : manifestFallback;
            }

            public float ResolveTargetHeight(float manifestFallback)
            {
                return targetHeightMeters > 0f ? targetHeightMeters : manifestFallback;
            }

            public string ResolveImageInfo()
            {
                if (!string.IsNullOrEmpty(image_file))
                {
                    return image_file;
                }
                return !string.IsNullOrEmpty(code16_hex) ? code16_hex : expression;
            }
        }

        [Serializable]
        public struct OriginMm
        {
            public float x;
            public float y;
        }

        [Serializable]
        public class OriginOffsetMeters
        {
            public float x = float.NaN;
            public float y = float.NaN;
            public float z = float.NaN;

            public bool HasValue => !float.IsNaN(x) && !float.IsNaN(z);

            public Vector2 ToVector2()
            {
                return new Vector2(float.IsNaN(x) ? 0f : x, float.IsNaN(z) ? 0f : z);
            }
        }

        [Serializable]
        public class MathSpec
        {
            public string expr;
            public float[] domain;
            public float[] x_axis_range;
            public float[] y_axis_range;
        }

        public string EffectiveSchemaVersion => !string.IsNullOrEmpty(schemaVersion) ? schemaVersion : schema_version;

        public float EffectiveTargetWidthMeters =>
            vuforiaTargetWidthMeters > 0f ? vuforiaTargetWidthMeters : target_width_meters;

        public float EffectiveUnitScaleMeters => unit_scale_meters > 0f ? unit_scale_meters : 0.01f;

        /// <summary>
        /// Danh sách target hợp nhất từ worksheets hoặc targets.
        /// </summary>
        public TargetEntry[] GetEntries()
        {
            if (worksheets != null && worksheets.Length > 0)
            {
                return worksheets;
            }
            if (targets != null && targets.Length > 0)
            {
                return targets;
            }
            return worksheets ?? targets;
        }

        /// <summary>
        /// Phân tích chuỗi JSON thành đối tượng CalibrationManifest.
        /// Ném FormatException với thông báo tiếng Việt nếu dữ liệu không hợp lệ.
        /// </summary>
        public static CalibrationManifest Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new FormatException("Nội dung manifest.json trống.");
            }

            CalibrationManifest manifest;
            try
            {
                manifest = JsonUtility.FromJson<CalibrationManifest>(json);
            }
            catch (ArgumentException ex)
            {
                throw new FormatException("Không thể đọc manifest.json: " + ex.Message);
            }

            var hasTargets = manifest != null && manifest.targets != null && manifest.targets.Length > 0;
            var hasWorksheets = manifest != null && manifest.worksheets != null && manifest.worksheets.Length > 0;
            if (!hasTargets && !hasWorksheets)
            {
                throw new FormatException("manifest.json không có danh sách worksheets hoặc targets hợp lệ.");
            }

            if (hasWorksheets && !hasTargets)
            {
                manifest.targets = manifest.worksheets;
            }

            return manifest;
        }

        /// <summary>
        /// Tìm mục target khớp với id cho trước (theo ws_id hoặc target_id).
        /// </summary>
        public TargetEntry FindTarget(string id, bool ignoreCase = true)
        {
            var entries = GetEntries();
            if (entries == null || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var trimmed = id.Trim();
            for (var i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                if (entry == null)
                {
                    continue;
                }

                var entryId = entry.ResolveTargetId();
                if (!string.IsNullOrEmpty(entryId) && string.Equals(entryId, trimmed, comparison))
                {
                    return entry;
                }
            }

            return null;
        }
    }
}
