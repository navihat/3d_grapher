using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Grapher.Tracking.Calibration
{
    /// <summary>
    /// Quản lý phiên đo đạc Gate 1 (Bảng 1 tracking S2-03 và Bảng 2 độ lệch hệ trục S3-04),
    /// đánh giá ngưỡng đạt và xuất báo cáo ra JSON, CSV, Markdown.
    /// Thuần C# để kiểm thử được trong EditMode mà không phụ thuộc scene.
    /// </summary>
    public class CalibrationMeasurementSession
    {
        public const float MaxStraightViewDeviationMm = 3.0f;
        public const float GoodStraightViewDeviationMm = 2.0f;
        public const string ConditionHandCover = "Che tay ~30%";

        public static readonly int[] StandardDistancesCm = { 20, 40, 60 };
        public static readonly string[] StandardConditions = { "0°", "30°", "60°", ConditionHandCover };
        public static readonly string[] StandardViewAngles = { "0°", "30°", "60°" };
        public static readonly CheckPointSpec[] StandardCheckPoints =
        {
            new CheckPointSpec("O", 0f, 0f),
            new CheckPointSpec("Ox1", 1f, 0f),
            new CheckPointSpec("Ox2", 2f, 0f),
            new CheckPointSpec("Oy1", 0f, 1f),
            new CheckPointSpec("Oy2", 0f, 2f)
        };

        private readonly List<CalibrationReport.TrackingSample> _trackingSamples =
            new List<CalibrationReport.TrackingSample>();
        private readonly List<CalibrationReport.AlignmentSample> _alignmentSamples =
            new List<CalibrationReport.AlignmentSample>();

        public readonly struct CheckPointSpec
        {
            public readonly string Name;
            public readonly float XUnits;
            public readonly float YUnits;

            public CheckPointSpec(string name, float xUnits, float yUnits)
            {
                Name = name;
                XUnits = xUnits;
                YUnits = yUnits;
            }
        }

        public readonly struct ExportResult
        {
            public readonly string JsonPath;
            public readonly string CsvPath;
            public readonly string MarkdownPath;
            public readonly string MarkdownContent;

            public ExportResult(string jsonPath, string csvPath, string markdownPath, string markdownContent)
            {
                JsonPath = jsonPath;
                CsvPath = csvPath;
                MarkdownPath = markdownPath;
                MarkdownContent = markdownContent;
            }
        }

        public int TrackingSampleCount => _trackingSamples.Count;
        public int AlignmentSampleCount => _alignmentSamples.Count;

        public IReadOnlyList<CalibrationReport.TrackingSample> TrackingSamples => _trackingSamples;
        public IReadOnlyList<CalibrationReport.AlignmentSample> AlignmentSamples => _alignmentSamples;

        /// <summary>
        /// Ghi hoặc cập nhật một ô đo tracking của Bảng 1 theo (cự ly, tình huống).
        /// </summary>
        public void RecordTrackingSample(CalibrationReport.TrackingSample sample)
        {
            if (sample == null)
            {
                throw new ArgumentNullException(nameof(sample));
            }

            for (var i = 0; i < _trackingSamples.Count; i++)
            {
                var existing = _trackingSamples[i];
                if (existing.distanceCm == sample.distanceCm
                    && string.Equals(existing.condition, sample.condition, StringComparison.Ordinal))
                {
                    _trackingSamples[i] = sample;
                    return;
                }
            }

            _trackingSamples.Add(sample);
        }

        /// <summary>
        /// Tìm ô đo Bảng 1 đã ghi theo (cự ly, tình huống).
        /// </summary>
        public CalibrationReport.TrackingSample FindTrackingSample(int distanceCm, string condition)
        {
            for (var i = 0; i < _trackingSamples.Count; i++)
            {
                var sample = _trackingSamples[i];
                if (sample.distanceCm == distanceCm
                    && string.Equals(sample.condition, condition, StringComparison.Ordinal))
                {
                    return sample;
                }
            }

            return null;
        }

        /// <summary>
        /// Ghi hoặc cập nhật một điểm đo độ lệch của Bảng 2 theo (góc nhìn, điểm kiểm tra).
        /// Tự động gán đánh giá đạt/chưa đạt dựa trên độ lệch mm.
        /// </summary>
        public void RecordAlignmentSample(CalibrationReport.AlignmentSample sample)
        {
            if (sample == null)
            {
                throw new ArgumentNullException(nameof(sample));
            }

            sample.verdict = EvaluateDeviation(sample.deviationMm);

            for (var i = 0; i < _alignmentSamples.Count; i++)
            {
                var existing = _alignmentSamples[i];
                if (string.Equals(existing.viewAngle, sample.viewAngle, StringComparison.Ordinal)
                    && string.Equals(existing.point, sample.point, StringComparison.Ordinal))
                {
                    _alignmentSamples[i] = sample;
                    return;
                }
            }

            _alignmentSamples.Add(sample);
        }

        /// <summary>
        /// Tìm điểm đo Bảng 2 đã ghi theo (góc nhìn, điểm kiểm tra).
        /// </summary>
        public CalibrationReport.AlignmentSample FindAlignmentSample(string viewAngle, string point)
        {
            for (var i = 0; i < _alignmentSamples.Count; i++)
            {
                var sample = _alignmentSamples[i];
                if (string.Equals(sample.viewAngle, viewAngle, StringComparison.Ordinal)
                    && string.Equals(sample.point, point, StringComparison.Ordinal))
                {
                    return sample;
                }
            }

            return null;
        }

        /// <summary>
        /// Xóa toàn bộ mẫu đã ghi trong phiên đo hiện tại.
        /// </summary>
        public void Clear()
        {
            _trackingSamples.Clear();
            _alignmentSamples.Clear();
        }

        /// <summary>
        /// Đánh giá mức độ lệch (mm) theo tiêu chuẩn Gate 1 (<= 2-3 mm khi nhìn thẳng).
        /// </summary>
        public static string EvaluateDeviation(float deviationMm)
        {
            if (deviationMm <= GoodStraightViewDeviationMm + 0.001f)
            {
                return "Đạt (<= 2 mm)";
            }
            if (deviationMm <= MaxStraightViewDeviationMm + 0.001f)
            {
                return "Đạt (<= 3 mm)";
            }
            return "Không đạt (> 3 mm)";
        }

        /// <summary>
        /// Tổng hợp thành CalibrationReport hoàn chỉnh kèm Gate1Summary.
        /// </summary>
        public CalibrationReport BuildReport(CalibrationReport.SessionInfo sessionInfo)
        {
            var report = new CalibrationReport
            {
                session = sessionInfo ?? new CalibrationReport.SessionInfo()
            };

            report.trackingSamples.AddRange(_trackingSamples);
            report.alignmentSamples.AddRange(_alignmentSamples);
            report.summary = BuildSummary();
            return report;
        }

        /// <summary>
        /// Chuyển báo cáo sang JSON định dạng đẹp (JsonUtility).
        /// </summary>
        public static string ToJson(CalibrationReport report)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            return JsonUtility.ToJson(report, true);
        }

        /// <summary>
        /// Chuyển báo cáo sang CSV gồm cả thông tin phiên, Bảng 1 và Bảng 2.
        /// </summary>
        public static string ToCsv(CalibrationReport report)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            var sb = new StringBuilder();
            var session = report.session ?? new CalibrationReport.SessionInfo();
            var summary = report.summary ?? new CalibrationReport.Gate1Summary();

            sb.AppendLine("# Calibration Session");
            sb.AppendLine("exportedAt,targetId,vuforiaTargetName,targetWidthMeters,deviceModel,operatingSystem,appVersion,defaultOffsetXMm,defaultOffsetZMm,activeOffsetXMm,activeOffsetZMm,defaultMetersPerUnit,activeMetersPerUnit,verdict");
            sb.Append(CsvField(session.exportedAt)).Append(',')
              .Append(CsvField(session.targetId)).Append(',')
              .Append(CsvField(session.vuforiaTargetName)).Append(',')
              .Append(F4(session.targetWidthMeters)).Append(',')
              .Append(CsvField(session.deviceModel)).Append(',')
              .Append(CsvField(session.operatingSystem)).Append(',')
              .Append(CsvField(session.appVersion)).Append(',')
              .Append(F2(session.defaultOffsetXMm)).Append(',')
              .Append(F2(session.defaultOffsetZMm)).Append(',')
              .Append(F2(session.activeOffsetXMm)).Append(',')
              .Append(F2(session.activeOffsetZMm)).Append(',')
              .Append(F4(session.defaultMetersPerUnit)).Append(',')
              .Append(F4(session.activeMetersPerUnit)).Append(',')
              .AppendLine(CsvField(summary.verdict));

            sb.AppendLine();
            sb.AppendLine("# Table 1 - Tracking (S2-03)");
            sb.AppendLine("distanceCm,condition,trackingState,stabilityPercent,measuredDistanceCm,measuredTiltDeg,selectedMarker,trackedMarkers,markerMatch,note,recordedAt");
            for (var i = 0; i < report.trackingSamples.Count; i++)
            {
                var s = report.trackingSamples[i];
                sb.Append(s.distanceCm.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(CsvField(s.condition)).Append(',')
                  .Append(CsvField(s.trackingState)).Append(',')
                  .Append(F1(s.stabilityPercent)).Append(',')
                  .Append(F1(s.measuredDistanceCm)).Append(',')
                  .Append(F1(s.measuredTiltDeg)).Append(',')
                  .Append(CsvField(s.selectedMarker)).Append(',')
                  .Append(CsvField(s.trackedMarkers)).Append(',')
                  .Append(s.markerMatch ? "true" : "false").Append(',')
                  .Append(CsvField(s.note)).Append(',')
                  .AppendLine(CsvField(s.recordedAt));
            }

            sb.AppendLine();
            sb.AppendLine("# Table 2 - Axis Alignment (S3-04)");
            sb.AppendLine("viewAngle,point,xUnits,yUnits,paperXCm,paperYCm,deviationMm,verdict,trackingState,measuredDistanceCm,measuredTiltDeg,offsetXMm,offsetZMm,metersPerUnit,selectedMarker,trackedMarkers,markerMatch,recordedAt");
            for (var i = 0; i < report.alignmentSamples.Count; i++)
            {
                var a = report.alignmentSamples[i];
                sb.Append(CsvField(a.viewAngle)).Append(',')
                  .Append(CsvField(a.point)).Append(',')
                  .Append(F2(a.xUnits)).Append(',')
                  .Append(F2(a.yUnits)).Append(',')
                  .Append(F2(a.paperXCm)).Append(',')
                  .Append(F2(a.paperYCm)).Append(',')
                  .Append(F1(a.deviationMm)).Append(',')
                  .Append(CsvField(a.verdict)).Append(',')
                  .Append(CsvField(a.trackingState)).Append(',')
                  .Append(F1(a.measuredDistanceCm)).Append(',')
                  .Append(F1(a.measuredTiltDeg)).Append(',')
                  .Append(F2(a.offsetXMm)).Append(',')
                  .Append(F2(a.offsetZMm)).Append(',')
                  .Append(F4(a.metersPerUnit)).Append(',')
                  .Append(CsvField(a.selectedMarker)).Append(',')
                  .Append(CsvField(a.trackedMarkers)).Append(',')
                  .Append(a.markerMatch ? "true" : "false").Append(',')
                  .AppendLine(CsvField(a.recordedAt));
            }

            return sb.ToString();
        }

        /// <summary>
        /// Tạo nội dung Markdown gồm 2 bảng đo Gate 1 sẵn sàng dán vào báo cáo hoặc research-notes.md.
        /// </summary>
        public static string ToMarkdown(CalibrationReport report)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            var sb = new StringBuilder();
            var session = report.session ?? new CalibrationReport.SessionInfo();
            var summary = report.summary ?? new CalibrationReport.Gate1Summary();

            sb.AppendLine("## Kết quả đo kiểm Gate 1 — " + SafeText(session.targetId, "(chưa đặt TargetId)"));
            sb.AppendLine();
            sb.AppendLine($"- **Thời gian xuất:** {SafeText(session.exportedAt, "-")}");
            sb.AppendLine($"- **Marker chọn / Vuforia Target:** `{SafeText(session.targetId, "-")}` / `{SafeText(session.vuforiaTargetName, "-")}` (Width = `{F3(session.targetWidthMeters)} m`)");
            sb.AppendLine($"- **Thiết bị:** {SafeText(session.deviceModel, "-")} ({SafeText(session.operatingSystem, "-")}) · App v{SafeText(session.appVersion, "-")}");
            sb.AppendLine($"- **Hiệu chuẩn đang dùng:** Offset `X = {F2(session.activeOffsetXMm)} mm`, `Z = {F2(session.activeOffsetZMm)} mm` | Scale `{F4(session.activeMetersPerUnit)} m/đv` ({(session.hasSavedOverride ? "Đã lưu override" : "Mặc định")})");
            sb.AppendLine($"- **Kết luận tự động:** **{SafeText(summary.verdict, "-")}** (Tracking gần: {summary.trackingNearOk}/{summary.trackingNearTotal}; Lệch thẳng tối đa: {F1(summary.straightViewMaxDeviationMm)} mm; Lệch marker: {summary.markerMismatchCount})");
            sb.AppendLine();

            sb.AppendLine("### Bảng 1: Khả năng nhận diện theo khoảng cách, góc nghiêng và che tay (S2-03)");
            sb.AppendLine();
            sb.AppendLine("| Cự ly | 0° | 30° | 60° | Che tay ~30% |");
            sb.AppendLine("| :---: | --- | --- | --- | --- |");

            for (var d = 0; d < StandardDistancesCm.Length; d++)
            {
                var dist = StandardDistancesCm[d];
                sb.Append($"| **{dist} cm** |");
                for (var c = 0; c < StandardConditions.Length; c++)
                {
                    var sample = FindInList(report.trackingSamples, dist, StandardConditions[c]);
                    sb.Append(' ').Append(FormatTrackingCell(sample)).Append(" |");
                }
                sb.AppendLine();
            }

            sb.AppendLine();
            sb.AppendLine("### Bảng 2: Độ lệch hệ trục AR so với hệ trục in trên giấy (S3-04)");
            sb.AppendLine();
            sb.AppendLine("| Điểm kiểm tra | Tọa độ trên giấy (cm) | Nhìn thẳng (0°) | Nghiêng 30° | Nghiêng 60° | Đánh giá (0°) |");
            sb.AppendLine("| :--- | :---: | :---: | :---: | :---: | --- |");

            for (var p = 0; p < StandardCheckPoints.Length; p++)
            {
                var cp = StandardCheckPoints[p];
                var paperScaleCm = (session.activeMetersPerUnit > 0f ? session.activeMetersPerUnit : 0.01f) * 100f;
                var straight = FindInList(report.alignmentSamples, "0°", cp.Name);
                var tilt30 = FindInList(report.alignmentSamples, "30°", cp.Name);
                var tilt60 = FindInList(report.alignmentSamples, "60°", cp.Name);
                var refSample = straight ?? tilt30 ?? tilt60;
                var paperX = refSample != null ? refSample.paperXCm : cp.XUnits * paperScaleCm;
                var paperY = refSample != null ? refSample.paperYCm : cp.YUnits * paperScaleCm;
                var verdict = straight != null ? straight.verdict : "Chưa đo";

                sb.Append($"| **{cp.Name}** ({F1(cp.XUnits)}; {F1(cp.YUnits)}) | ({F2(paperX)}; {F2(paperY)}) cm | ")
                  .Append(FormatAlignmentCell(straight)).Append(" | ")
                  .Append(FormatAlignmentCell(tilt30)).Append(" | ")
                  .Append(FormatAlignmentCell(tilt60)).Append(" | ")
                  .Append(verdict).AppendLine(" |");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Xuất báo cáo ra 3 tệp (.json, .csv, .md) trong thư mục chỉ định.
        /// </summary>
        public static ExportResult ExportToDirectory(CalibrationReport report, string directoryPath, DateTime? timestampLocal = null)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                throw new ArgumentException("Thư mục xuất báo cáo không được để trống.", nameof(directoryPath));
            }

            Directory.CreateDirectory(directoryPath);

            var stamp = (timestampLocal ?? DateTime.Now).ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            var safeId = SanitizeFileName(report.session != null ? report.session.targetId : null);
            var baseName = $"calib_{safeId}_{stamp}";

            var jsonPath = Path.Combine(directoryPath, baseName + ".json");
            var csvPath = Path.Combine(directoryPath, baseName + ".csv");
            var mdPath = Path.Combine(directoryPath, baseName + ".md");

            var json = ToJson(report);
            var csv = ToCsv(report);
            var markdown = ToMarkdown(report);

            var utf8WithBom = new UTF8Encoding(true);
            File.WriteAllText(jsonPath, json, utf8WithBom);
            File.WriteAllText(csvPath, csv, utf8WithBom);
            File.WriteAllText(mdPath, markdown, utf8WithBom);

            return new ExportResult(jsonPath, csvPath, mdPath, markdown);
        }

        /// <summary>
        /// Tạo bản chụp nhanh thông số hiện tại dạng văn bản gọn để dán ghi chú nhanh.
        /// </summary>
        public static string FormatQuickSnapshot(
            CalibrationReport.SessionInfo session,
            string trackingState,
            float distanceCm,
            float tiltDeg,
            string trackedMarkers)
        {
            session = session ?? new CalibrationReport.SessionInfo();
            return string.Format(
                CultureInfo.InvariantCulture,
                "[{0}] Target={1} (Vuforia={2}) | ActiveTracked={3} | State={4} | Dist={5:F1}cm | Tilt={6:F1}deg | Offset=({7:F2}, {8:F2})mm | Scale={9:F4}m/đv",
                SafeText(session.exportedAt, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                SafeText(session.targetId, "-"),
                SafeText(session.vuforiaTargetName, "-"),
                SafeText(trackedMarkers, "Không có"),
                SafeText(trackingState, "Unknown"),
                distanceCm,
                tiltDeg,
                session.activeOffsetXMm,
                session.activeOffsetZMm,
                session.activeMetersPerUnit);
        }

        private CalibrationReport.Gate1Summary BuildSummary()
        {
            var summary = new CalibrationReport.Gate1Summary
            {
                trackingRecorded = _trackingSamples.Count,
                trackingTotal = StandardDistancesCm.Length * StandardConditions.Length,
                trackingNearTotal = 2 * StandardConditions.Length, // 20 cm và 40 cm
                alignmentRecorded = _alignmentSamples.Count,
                alignmentTotal = StandardViewAngles.Length * StandardCheckPoints.Length,
                straightViewTotal = StandardCheckPoints.Length
            };

            var mismatchCount = 0;

            for (var i = 0; i < _trackingSamples.Count; i++)
            {
                var s = _trackingSamples[i];
                if (!s.markerMatch)
                {
                    mismatchCount++;
                }

                if (s.distanceCm == 20 || s.distanceCm == 40)
                {
                    summary.trackingNearRecorded++;
                    if (IsTrackedState(s.trackingState))
                    {
                        summary.trackingNearOk++;
                    }
                }
            }

            var maxStraightDev = 0f;
            for (var i = 0; i < _alignmentSamples.Count; i++)
            {
                var a = _alignmentSamples[i];
                if (!a.markerMatch)
                {
                    mismatchCount++;
                }

                if (string.Equals(a.viewAngle, "0°", StringComparison.Ordinal))
                {
                    summary.straightViewRecorded++;
                    if (a.deviationMm > maxStraightDev)
                    {
                        maxStraightDev = a.deviationMm;
                    }
                }
            }

            summary.straightViewMaxDeviationMm = maxStraightDev;
            summary.markerMismatchCount = mismatchCount;
            summary.trackingPass = summary.trackingNearRecorded >= summary.trackingNearTotal
                                   && summary.trackingNearOk >= summary.trackingNearTotal;
            summary.alignmentPass = summary.straightViewRecorded >= summary.straightViewTotal
                                    && summary.straightViewMaxDeviationMm <= MaxStraightViewDeviationMm + 0.001f;

            if (summary.trackingRecorded == 0 && summary.alignmentRecorded == 0)
            {
                summary.verdict = "Chưa có dữ liệu đo";
            }
            else if (summary.markerMismatchCount > 0)
            {
                summary.verdict = "Cần kiểm tra lại: có mẫu bị lệch marker đang chọn và marker đang track";
            }
            else if (summary.trackingPass && summary.alignmentPass)
            {
                summary.verdict = "Đạt Gate 1 (Tracking 20-40 cm ổn định, lệch nhìn thẳng <= 3 mm)";
            }
            else if (summary.trackingNearRecorded < summary.trackingNearTotal
                     || summary.straightViewRecorded < summary.straightViewTotal)
            {
                summary.verdict = "Chưa đủ mẫu bắt buộc (cần đủ 8 ô 20/40 cm và 5 điểm nhìn thẳng 0°)";
            }
            else
            {
                summary.verdict = "Chưa đạt Gate 1 (xem các ô mất tracking hoặc lệch > 3 mm)";
            }

            return summary;
        }

        private static bool IsTrackedState(string state)
        {
            return string.Equals(state, nameof(TrackingState.Tracked), StringComparison.Ordinal)
                   || string.Equals(state, nameof(TrackingState.ExtendedTracked), StringComparison.Ordinal);
        }

        private static CalibrationReport.TrackingSample FindInList(
            List<CalibrationReport.TrackingSample> list,
            int distanceCm,
            string condition)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].distanceCm == distanceCm
                    && string.Equals(list[i].condition, condition, StringComparison.Ordinal))
                {
                    return list[i];
                }
            }
            return null;
        }

        private static CalibrationReport.AlignmentSample FindInList(
            List<CalibrationReport.AlignmentSample> list,
            string viewAngle,
            string point)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].viewAngle, viewAngle, StringComparison.Ordinal)
                    && string.Equals(list[i].point, point, StringComparison.Ordinal))
                {
                    return list[i];
                }
            }
            return null;
        }

        private static string FormatTrackingCell(CalibrationReport.TrackingSample sample)
        {
            if (sample == null)
            {
                return "_Chưa đo_";
            }

            var markerTag = string.IsNullOrEmpty(sample.trackedMarkers)
                ? string.Empty
                : $" [{sample.trackedMarkers}]";
            var mismatchTag = sample.markerMatch ? string.Empty : " (LỆCH MARKER!)";
            var noteTag = string.IsNullOrWhiteSpace(sample.note) ? string.Empty : $" · {sample.note}";
            return $"{sample.trackingState} ({F0(sample.stabilityPercent)}%, {F1(sample.measuredDistanceCm)} cm / {F0(sample.measuredTiltDeg)}°){markerTag}{mismatchTag}{noteTag}";
        }

        private static string FormatAlignmentCell(CalibrationReport.AlignmentSample sample)
        {
            if (sample == null)
            {
                return "_Chưa đo_";
            }

            var mismatchTag = sample.markerMatch ? string.Empty : " (LỆCH MARKER!)";
            return $"{F1(sample.deviationMm)} mm ({sample.trackingState}){mismatchTag}";
        }

        private static string CsvField(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var needsQuotes = value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0;
            if (!needsQuotes)
            {
                return value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "unknown";
            }

            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(raw.Length);
            for (var i = 0; i < raw.Length; i++)
            {
                var c = raw[i];
                sb.Append(Array.IndexOf(invalid, c) >= 0 || char.IsWhiteSpace(c) ? '_' : c);
            }
            return sb.ToString();
        }

        private static string SafeText(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }

        private static string F0(float value) => value.ToString("F0", CultureInfo.InvariantCulture);
        private static string F1(float value) => value.ToString("F1", CultureInfo.InvariantCulture);
        private static string F2(float value) => value.ToString("F2", CultureInfo.InvariantCulture);
        private static string F3(float value) => value.ToString("F3", CultureInfo.InvariantCulture);
        private static string F4(float value) => value.ToString("F4", CultureInfo.InvariantCulture);
    }
}
