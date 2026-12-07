using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Grapher.Tracking.Calibration
{
    /// <summary>
    /// Bảng điều khiển OnGUI ẩn trên thiết bị thật (chạm 3 lần góc trên phải trong 1.2 giây hoặc nhấn F9)
    /// để xem marker đang track, tinh chỉnh tọa độ gốc O, bù tỉ lệ in ấn, ghi dữ liệu đo Gate 1 (B1, B2)
    /// và xuất báo cáo JSON / CSV / Markdown kèm sao chép vào clipboard.
    /// </summary>
    [DisallowMultipleComponent]
    public class RuntimeCalibrationOverlay : MonoBehaviour
    {
        private enum OverlayTab
        {
            Calibration = 0,
            TrackingMeasure = 1,
            AlignmentMeasure = 2
        }

        private const float TapWindowSeconds = 1.2f;
        private const int RequiredTapCount = 3;
        private const float HotspotBaseSizePx = 120f;
        private const float StabilitySampleIntervalSeconds = 0.05f;
        private const int StabilityBufferCapacity = 30; // ~1.5 giây
        private const float RelativeScaleRange = 0.10f;
        private const float RelativeScaleStep = 0.01f;

        private static readonly string[] QuickNotes = { "", "Ổn định", "Trễ nhẹ", "Rung", "Mất tracking" };
        private static readonly float[] DeviationPresetsMm = { 0f, 0.5f, 1f, 1.5f, 2f, 2.5f, 3f, 4f };

        [Header("Cấu hình hiển thị")]
        [SerializeField] private bool _startVisible;
        [SerializeField] private bool _autoEnableRigWhenOpened = true;
        [SerializeField] private bool _autoFollowTrackedMarker = true;

        private readonly Dictionary<string, CalibrationMeasurementSession> _sessionsByTarget =
            new Dictionary<string, CalibrationMeasurementSession>(StringComparer.OrdinalIgnoreCase);
        private readonly CalibrationMeasurementSession _fallbackSession = new CalibrationMeasurementSession();
        private readonly TrackingState[] _stabilityBuffer = new TrackingState[StabilityBufferCapacity];
        private readonly StringBuilder _markerSummaryBuilder = new StringBuilder(128);

        private bool _isVisible;
        private OverlayTab _activeTab = OverlayTab.Calibration;
        private int _selectedTargetIndex;
        private TargetOrigin _cachedTarget;
        private CalibrationTestRig _cachedRig;
        private Camera _cachedCamera;

        private float _stepMeters = 0.0005f;
        private int _tapCount;
        private float _firstTapTime = -10f;
        private string _statusMessage;
        private Vector2 _scrollPosition;

        private int _stabilityWriteIndex;
        private int _stabilityCount;
        private float _nextStabilitySampleTime;

        private int _selectedDistanceIndex = 1; // mặc định 40 cm
        private int _selectedConditionIndex;
        private int _selectedNoteIndex = 1; // "Ổn định"
        private int _selectedViewAngleIndex;
        private int _selectedPointIndex;
        private float _selectedDeviationMm = 1.0f;

        private GUIStyle _boxStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;
        private bool _stylesInitialized;

        /// <summary>Trạng thái đang mở hay ẩn bảng hiệu chuẩn.</summary>
        public bool IsOverlayVisible => _isVisible;

        /// <summary>Phiên đo đạc Gate 1 của marker đang chọn (tách riêng theo từng TargetId).</summary>
        public CalibrationMeasurementSession Session => GetSessionForTarget(_cachedTarget);

        /// <summary>Lấy hoặc tạo phiên đo đạc riêng cho một TargetId cụ thể.</summary>
        public CalibrationMeasurementSession GetSessionForTargetId(string targetId)
        {
            if (string.IsNullOrWhiteSpace(targetId))
            {
                return _fallbackSession;
            }

            var key = targetId.Trim();
            if (!_sessionsByTarget.TryGetValue(key, out var session))
            {
                session = new CalibrationMeasurementSession();
                _sessionsByTarget[key] = session;
            }

            return session;
        }

        private CalibrationMeasurementSession GetSessionForTarget(TargetOrigin target)
        {
            if (target == null)
            {
                return _fallbackSession;
            }

            var key = !string.IsNullOrWhiteSpace(target.TargetId) ? target.TargetId : target.name;
            return GetSessionForTargetId(key);
        }

        private void Start()
        {
            _isVisible = _startVisible;
            _cachedCamera = Camera.main;
            RefreshSelectedTarget();
        }

        private void Update()
        {
            if (IsToggleKeyPressed())
            {
                ToggleVisibility();
            }

            if (TryGetCornerTapThisFrame())
            {
                RegisterCornerTap();
            }

            SampleStabilityIfDue();
        }

        private void OnGUI()
        {
            if (!_isVisible)
            {
                return;
            }

            EnsureStyles();
            RefreshSelectedTarget();

            var scale = Screen.dpi > 0 ? Mathf.Max(1f, Screen.dpi / 160f) : 1f;
            var prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            var viewWidth = Screen.width / scale;
            var viewHeight = Screen.height / scale;
            var panelWidth = Mathf.Min(390f, viewWidth - 20f);
            var panelHeight = Mathf.Min(580f, viewHeight - 20f);
            var panelRect = new Rect(viewWidth - panelWidth - 10f, 10f, panelWidth, panelHeight);

            GUILayout.BeginArea(panelRect, _boxStyle);
            DrawHeader();

            if (_cachedTarget == null)
            {
                GUILayout.Label("Không tìm thấy TargetOrigin nào trong Scene.", _labelStyle);
                if (GUILayout.Button("Đóng", _buttonStyle))
                {
                    SetOverlayVisible(false);
                }
                GUILayout.EndArea();
                GUI.matrix = prevMatrix;
                return;
            }

            DrawTargetSelector();
            DrawGate1Hud();
            GUILayout.Space(4f);
            DrawTabSelector();
            GUILayout.Space(4f);

            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition);
            switch (_activeTab)
            {
                case OverlayTab.Calibration:
                    DrawOffsetControls();
                    GUILayout.Space(6f);
                    DrawScaleControls();
                    GUILayout.Space(6f);
                    DrawActionButtons();
                    break;
                case OverlayTab.TrackingMeasure:
                    DrawTrackingMeasureTab();
                    break;
                case OverlayTab.AlignmentMeasure:
                    DrawAlignmentMeasureTab();
                    break;
            }

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                GUILayout.Space(4f);
                var prevColor = GUI.color;
                GUI.color = new Color(0.55f, 1f, 0.65f);
                GUILayout.Label(_statusMessage, _labelStyle);
                GUI.color = prevColor;
            }
            GUILayout.EndScrollView();

            GUILayout.EndArea();
            GUI.matrix = prevMatrix;
        }

        /// <summary>Đặt trạng thái hiển thị bảng hiệu chuẩn.</summary>
        public void SetOverlayVisible(bool visible)
        {
            _isVisible = visible;
            _statusMessage = null;
            _tapCount = 0;
            _firstTapTime = -10f;
            if (visible && _autoEnableRigWhenOpened)
            {
                RefreshSelectedTarget();
                if (_cachedRig != null && !_cachedRig.IsRigVisible)
                {
                    _cachedRig.SetRigVisible(true);
                }
            }
        }

        private void ToggleVisibility()
        {
            SetOverlayVisible(!_isVisible);
        }

        private void DrawHeader()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Hiệu chuẩn & Đo Gate 1", _headerStyle);
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(34f)))
            {
                SetOverlayVisible(false);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawTargetSelector()
        {
            var targets = TargetOrigin.ActiveTargets;
            var vuforiaName = _cachedTarget.GetVuforiaTargetName();
            var labelText = string.IsNullOrEmpty(vuforiaName)
                ? $"Target: {_cachedTarget.TargetId}"
                : $"Target: {_cachedTarget.TargetId} ({vuforiaName})";

            GUILayout.BeginHorizontal();
            GUILayout.Label(labelText, _labelStyle);
            if (targets.Count > 1)
            {
                if (GUILayout.Button("<", _buttonStyle, GUILayout.Width(28f)))
                {
                    _autoFollowTrackedMarker = false;
                    _selectedTargetIndex = (_selectedTargetIndex - 1 + targets.Count) % targets.Count;
                    BindTarget(targets[_selectedTargetIndex]);
                }
                if (GUILayout.Button(">", _buttonStyle, GUILayout.Width(28f)))
                {
                    _autoFollowTrackedMarker = false;
                    _selectedTargetIndex = (_selectedTargetIndex + 1) % targets.Count;
                    BindTarget(targets[_selectedTargetIndex]);
                }
            }

            if (GUILayout.Button(_autoFollowTrackedMarker ? "Auto: BẬT" : "Auto: TẮT", _buttonStyle, GUILayout.Width(76f)))
            {
                _autoFollowTrackedMarker = !_autoFollowTrackedMarker;
            }
            GUILayout.EndHorizontal();
        }

        private void DrawGate1Hud()
        {
            var prevColor = GUI.color;
            var trackedSummary = BuildTrackedMarkersSummary(out var anyTracked, out var selectedIsActivelyTracked);

            GUI.color = anyTracked
                ? (selectedIsActivelyTracked ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.78f, 0.3f))
                : new Color(1f, 0.45f, 0.45f);
            GUILayout.Label("Đang track: " + (anyTracked ? trackedSummary : "Chưa nhận marker nào"), _labelStyle);

            if (anyTracked && !selectedIsActivelyTracked)
            {
                GUI.color = new Color(1f, 0.6f, 0.25f);
                GUILayout.Label($"Cảnh báo: Đang chọn {_cachedTarget.TargetId} nhưng camera đang track {trackedSummary}!", _labelStyle);
            }

            var state = _cachedTarget.CurrentState;
            switch (state)
            {
                case TrackingState.Tracked:
                    GUI.color = new Color(0.45f, 1f, 0.55f);
                    GUILayout.Label($"Trạng thái: Tracked · Ổn định 1,5s: {ComputeStabilityPercent():F0}%", _labelStyle);
                    break;
                case TrackingState.ExtendedTracked:
                    GUI.color = new Color(1f, 0.85f, 0.35f);
                    GUILayout.Label($"Trạng thái: Extended Tracking · Ổn định: {ComputeStabilityPercent():F0}%", _labelStyle);
                    break;
                default:
                    GUI.color = new Color(1f, 0.45f, 0.45f);
                    GUILayout.Label($"Trạng thái: Mất marker ({state}) · Ổn định: {ComputeStabilityPercent():F0}%", _labelStyle);
                    break;
            }
            GUI.color = prevColor;

            TryGetCameraMetrics(out var distanceCm, out var tiltDeg, out var hasCam);
            if (hasCam)
            {
                GUI.color = (distanceCm >= 20f && distanceCm <= 40f)
                    ? new Color(0.45f, 1f, 0.55f)
                    : Color.white;
                GUILayout.Label($"Khoảng cách tới O: {distanceCm:F1} cm (chuẩn 20–40)", _labelStyle);

                GUI.color = tiltDeg <= 60f ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.65f, 0.4f);
                GUILayout.Label($"Góc nghiêng: {tiltDeg:F1}° (chuẩn <= 60°)", _labelStyle);
                GUI.color = prevColor;
            }
        }

        private void DrawTabSelector()
        {
            var session = Session;
            GUILayout.BeginHorizontal();
            DrawTabButton(OverlayTab.Calibration, "Hiệu chuẩn");
            DrawTabButton(OverlayTab.TrackingMeasure, $"Đo B1 ({session.TrackingSampleCount}/12)");
            DrawTabButton(OverlayTab.AlignmentMeasure, $"Đo B2 ({session.AlignmentSampleCount}/15)");
            GUILayout.EndHorizontal();
        }

        private void DrawTabButton(OverlayTab tab, string title)
        {
            var label = _activeTab == tab ? "[" + title + "]" : title;
            if (GUILayout.Button(label, _buttonStyle, GUILayout.Height(28f)))
            {
                _activeTab = tab;
                _statusMessage = null;
            }
        }

        private void DrawOffsetControls()
        {
            var offset = _cachedTarget.ActiveOriginOffsetMeters;
            var sourceTag = _cachedTarget.HasSavedOverride ? "[Đã lưu]" : "[Mặc định]";
            GUILayout.Label($"Độ lệch O {sourceTag}: X = {offset.x * 1000f:F1} mm, Z = {offset.y * 1000f:F1} mm", _labelStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Bước dịch:", _labelStyle, GUILayout.Width(82f));
            var isHalfMm = Mathf.Abs(_stepMeters - 0.0005f) < 1e-5f;
            if (GUILayout.Button(isHalfMm ? "[0,5 mm]" : "0,5 mm", _buttonStyle))
            {
                _stepMeters = 0.0005f;
            }
            if (GUILayout.Button(!isHalfMm ? "[1,0 mm]" : "1,0 mm", _buttonStyle))
            {
                _stepMeters = 0.001f;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("↑ (+Z)", _buttonStyle, GUILayout.Width(90f), GUILayout.Height(32f)))
            {
                NudgeOffset(new Vector2(0f, _stepMeters));
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("← (-X)", _buttonStyle, GUILayout.Height(32f)))
            {
                NudgeOffset(new Vector2(-_stepMeters, 0f));
            }
            if (GUILayout.Button("→ (+X)", _buttonStyle, GUILayout.Height(32f)))
            {
                NudgeOffset(new Vector2(_stepMeters, 0f));
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("↓ (-Z)", _buttonStyle, GUILayout.Width(90f), GUILayout.Height(32f)))
            {
                NudgeOffset(new Vector2(0f, -_stepMeters));
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawScaleControls()
        {
            var defaultScale = _cachedTarget.DefaultMetersPerUnit > 0f ? _cachedTarget.DefaultMetersPerUnit : 0.01f;
            var activeScale = _cachedTarget.ActiveMetersPerUnit;
            var percent = (activeScale / defaultScale) * 100f;
            var step = Mathf.Max(0.00005f, defaultScale * RelativeScaleStep);

            GUILayout.Label(
                $"Bù tỉ lệ in: {percent:F1}% ({activeScale:F4} m/đv = {activeScale * 100f:F2} cm/đv)",
                _labelStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("- 1%", _buttonStyle, GUILayout.Height(30f)))
            {
                NudgeScale(-step, defaultScale);
            }
            if (GUILayout.Button("+ 1%", _buttonStyle, GUILayout.Height(30f)))
            {
                NudgeScale(step, defaultScale);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawActionButtons()
        {
            var rigVisible = _cachedRig != null && _cachedRig.IsRigVisible;
            if (GUILayout.Button(rigVisible ? "Tắt Rig kiểm chuẩn" : "Bật Rig kiểm chuẩn", _buttonStyle, GUILayout.Height(30f)))
            {
                EnsureRigComponent();
                if (_cachedRig != null)
                {
                    _cachedRig.SetRigVisible(!rigVisible);
                }
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Lưu", _buttonStyle, GUILayout.Height(32f)))
            {
                _cachedTarget.SaveRuntimeCalibration();
                _statusMessage = "Đã lưu cấu hình cho " + _cachedTarget.TargetId + ".";
            }
            if (GUILayout.Button("Mặc định", _buttonStyle, GUILayout.Height(32f)))
            {
                _cachedTarget.ResetRuntimeCalibration(true);
                _statusMessage = "Đã khôi phục mặc định và xóa bản lưu.";
            }
            if (GUILayout.Button("Copy Snapshot", _buttonStyle, GUILayout.Height(32f)))
            {
                CopyQuickSnapshot();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawTrackingMeasureTab()
        {
            var session = Session;
            var distances = CalibrationMeasurementSession.StandardDistancesCm;
            var conditions = CalibrationMeasurementSession.StandardConditions;

            GUILayout.Label("1. Chọn cự ly (cm):", _labelStyle);
            GUILayout.BeginHorizontal();
            for (var i = 0; i < distances.Length; i++)
            {
                var dist = distances[i];
                var doneAtDist = CountRecordedAtDistance(session, dist);
                var text = $"{dist}cm ({doneAtDist}/{conditions.Length})";
                if (_selectedDistanceIndex == i)
                {
                    text = "[" + text + "]";
                }
                if (GUILayout.Button(text, _buttonStyle, GUILayout.Height(28f)))
                {
                    _selectedDistanceIndex = i;
                }
            }
            GUILayout.EndHorizontal();

            var activeDistance = distances[_selectedDistanceIndex];
            GUILayout.Label("2. Chọn góc nghiêng / che tay:", _labelStyle);
            GUILayout.BeginHorizontal();
            for (var i = 0; i < conditions.Length; i++)
            {
                var cond = conditions[i];
                var recorded = session.FindTrackingSample(activeDistance, cond) != null;
                var shortLabel = cond == CalibrationMeasurementSession.ConditionHandCover ? "Che tay" : cond;
                var label = (recorded ? "✓ " : string.Empty) + shortLabel;
                if (_selectedConditionIndex == i)
                {
                    label = "[" + label + "]";
                }
                if (GUILayout.Button(label, _buttonStyle, GUILayout.Height(28f)))
                {
                    _selectedConditionIndex = i;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("3. Ghi chú nhanh:", _labelStyle);
            GUILayout.BeginHorizontal();
            for (var i = 0; i < QuickNotes.Length; i++)
            {
                var label = string.IsNullOrEmpty(QuickNotes[i]) ? "Trống" : QuickNotes[i];
                if (_selectedNoteIndex == i)
                {
                    label = "[" + label + "]";
                }
                if (GUILayout.Button(label, _buttonStyle, GUILayout.Height(26f)))
                {
                    _selectedNoteIndex = i;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            var existing = session.FindTrackingSample(activeDistance, conditions[_selectedConditionIndex]);
            if (existing != null)
            {
                GUILayout.Label(
                    $"Đã lưu ô này: {existing.trackingState} ({existing.stabilityPercent:F0}%, {existing.measuredDistanceCm:F1}cm / {existing.measuredTiltDeg:F0}°) [{existing.trackedMarkers}]",
                    _labelStyle);
            }

            if (GUILayout.Button($"Ghi mốc B1 ({activeDistance} cm · {conditions[_selectedConditionIndex]})", _buttonStyle, GUILayout.Height(34f)))
            {
                RecordCurrentTrackingSample(activeDistance, conditions[_selectedConditionIndex], QuickNotes[_selectedNoteIndex]);
            }

            GUILayout.Space(4f);
            DrawExportBar();
        }

        private void DrawAlignmentMeasureTab()
        {
            var session = Session;
            var angles = CalibrationMeasurementSession.StandardViewAngles;
            var points = CalibrationMeasurementSession.StandardCheckPoints;

            GUILayout.Label("1. Góc nhìn:", _labelStyle);
            GUILayout.BeginHorizontal();
            for (var i = 0; i < angles.Length; i++)
            {
                var angle = angles[i];
                var count = CountRecordedAtAngle(session, angle);
                var label = $"{angle} ({count}/{points.Length})";
                if (_selectedViewAngleIndex == i)
                {
                    label = "[" + label + "]";
                }
                if (GUILayout.Button(label, _buttonStyle, GUILayout.Height(28f)))
                {
                    _selectedViewAngleIndex = i;
                }
            }
            GUILayout.EndHorizontal();

            var activeAngle = angles[_selectedViewAngleIndex];
            GUILayout.Label("2. Điểm kiểm tra trên phiếu:", _labelStyle);
            GUILayout.BeginHorizontal();
            for (var i = 0; i < points.Length; i++)
            {
                var pt = points[i];
                var recorded = session.FindAlignmentSample(activeAngle, pt.Name) != null;
                var label = (recorded ? "✓ " : string.Empty) + pt.Name;
                if (_selectedPointIndex == i)
                {
                    label = "[" + label + "]";
                }
                if (GUILayout.Button(label, _buttonStyle, GUILayout.Height(28f)))
                {
                    _selectedPointIndex = i;
                }
            }
            GUILayout.EndHorizontal();

            var activePoint = points[_selectedPointIndex];
            var scaleCm = (_cachedTarget.ActiveMetersPerUnit > 0f ? _cachedTarget.ActiveMetersPerUnit : 0.01f) * 100f;
            GUILayout.Label(
                $"Điểm {activePoint.Name}: đơn vị ({activePoint.XUnits:F0}; {activePoint.YUnits:F0}) = ({activePoint.XUnits * scaleCm:F2}; {activePoint.YUnits * scaleCm:F2}) cm trên giấy",
                _labelStyle);

            var verdictPreview = CalibrationMeasurementSession.EvaluateDeviation(_selectedDeviationMm);
            GUILayout.Label($"3. Độ lệch nhìn trên thước: {_selectedDeviationMm:F1} mm → {verdictPreview}", _labelStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("- 0,5 mm", _buttonStyle, GUILayout.Height(28f)))
            {
                _selectedDeviationMm = Mathf.Max(0f, _selectedDeviationMm - 0.5f);
            }
            if (GUILayout.Button("+ 0,5 mm", _buttonStyle, GUILayout.Height(28f)))
            {
                _selectedDeviationMm = Mathf.Min(20f, _selectedDeviationMm + 0.5f);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            for (var i = 0; i < DeviationPresetsMm.Length; i++)
            {
                var preset = DeviationPresetsMm[i];
                var label = Mathf.Abs(_selectedDeviationMm - preset) < 0.01f
                    ? $"[{preset:F1}]"
                    : preset.ToString("F1", CultureInfo.InvariantCulture);
                if (GUILayout.Button(label, _buttonStyle, GUILayout.Height(26f)))
                {
                    _selectedDeviationMm = preset;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            var existing = session.FindAlignmentSample(activeAngle, activePoint.Name);
            if (existing != null)
            {
                GUILayout.Label(
                    $"Đã lưu điểm này: {existing.deviationMm:F1} mm ({existing.verdict}) [{existing.trackedMarkers}]",
                    _labelStyle);
            }

            if (GUILayout.Button($"Ghi điểm B2 ({activeAngle} · {activePoint.Name} = {_selectedDeviationMm:F1} mm)", _buttonStyle, GUILayout.Height(34f)))
            {
                RecordCurrentAlignmentSample(activeAngle, activePoint, _selectedDeviationMm);
            }

            GUILayout.Space(4f);
            DrawExportBar();
        }

        private void DrawExportBar()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Xuất JSON/CSV/MD", _buttonStyle, GUILayout.Height(32f)))
            {
                ExportSessionFiles();
            }
            if (GUILayout.Button("Copy MD", _buttonStyle, GUILayout.Height(32f), GUILayout.Width(80f)))
            {
                CopyMarkdownReport();
            }
            if (GUILayout.Button("Xoá phiên", _buttonStyle, GUILayout.Height(32f), GUILayout.Width(82f)))
            {
                Session.Clear();
                _statusMessage = $"Đã xoá dữ liệu đo phiên của {_cachedTarget.TargetId}.";
            }
            GUILayout.EndHorizontal();
        }

        private void RecordCurrentTrackingSample(int distanceCm, string condition, string note)
        {
            TryGetCameraMetrics(out var measuredDistCm, out var measuredTiltDeg, out _);
            var trackedMarkers = BuildTrackedMarkersSummary(out var anyTracked, out var selectedMatched);
            var selectedName = FormatTargetMarkerName(_cachedTarget);

            Session.RecordTrackingSample(new CalibrationReport.TrackingSample
            {
                distanceCm = distanceCm,
                condition = condition,
                trackingState = _cachedTarget.CurrentState.ToString(),
                stabilityPercent = ComputeStabilityPercent(),
                measuredDistanceCm = measuredDistCm,
                measuredTiltDeg = measuredTiltDeg,
                selectedMarker = selectedName,
                trackedMarkers = anyTracked ? trackedMarkers : "None",
                markerMatch = selectedMatched,
                note = note ?? string.Empty,
                recordedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            });

            _statusMessage = selectedMatched
                ? $"Đã ghi B1: {distanceCm} cm · {condition} → {_cachedTarget.CurrentState} ({selectedName})."
                : $"Đã ghi B1 (CẢNH BÁO LỆCH MARKER: chọn {selectedName}, đang track {trackedMarkers}).";
        }

        private void RecordCurrentAlignmentSample(
            string viewAngle,
            CalibrationMeasurementSession.CheckPointSpec point,
            float deviationMm)
        {
            TryGetCameraMetrics(out var measuredDistCm, out var measuredTiltDeg, out _);
            var trackedMarkers = BuildTrackedMarkersSummary(out var anyTracked, out var selectedMatched);
            var selectedName = FormatTargetMarkerName(_cachedTarget);
            var offset = _cachedTarget.ActiveOriginOffsetMeters;
            var scale = _cachedTarget.ActiveMetersPerUnit;
            var scaleCm = (scale > 0f ? scale : 0.01f) * 100f;

            Session.RecordAlignmentSample(new CalibrationReport.AlignmentSample
            {
                viewAngle = viewAngle,
                point = point.Name,
                xUnits = point.XUnits,
                yUnits = point.YUnits,
                paperXCm = point.XUnits * scaleCm,
                paperYCm = point.YUnits * scaleCm,
                deviationMm = deviationMm,
                trackingState = _cachedTarget.CurrentState.ToString(),
                measuredDistanceCm = measuredDistCm,
                measuredTiltDeg = measuredTiltDeg,
                offsetXMm = offset.x * 1000f,
                offsetZMm = offset.y * 1000f,
                metersPerUnit = scale,
                selectedMarker = selectedName,
                trackedMarkers = anyTracked ? trackedMarkers : "None",
                markerMatch = selectedMatched,
                recordedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            });

            _statusMessage = selectedMatched
                ? $"Đã ghi B2: {viewAngle} · {point.Name} = {deviationMm:F1} mm ({selectedName})."
                : $"Đã ghi B2 (CẢNH BÁO LỆCH MARKER: chọn {selectedName}, đang track {trackedMarkers}).";
        }

        private void ExportSessionFiles()
        {
            try
            {
                var report = Session.BuildReport(BuildSessionInfo());
                var exportDir = Path.Combine(Application.persistentDataPath, "CalibrationReports");
                var result = CalibrationMeasurementSession.ExportToDirectory(report, exportDir);
                GUIUtility.systemCopyBuffer = result.MarkdownContent;
                _statusMessage = $"Đã xuất 3 file & copy MD:\n{result.MarkdownPath}";
                Debug.Log($"[CalibrationOverlay] Exported Gate 1 reports:\nJSON: {result.JsonPath}\nCSV: {result.CsvPath}\nMD: {result.MarkdownPath}", this);
            }
            catch (Exception ex)
            {
                _statusMessage = "Lỗi xuất báo cáo: " + ex.Message;
                Debug.LogError("[CalibrationOverlay] " + ex, this);
            }
        }

        private void CopyMarkdownReport()
        {
            var report = Session.BuildReport(BuildSessionInfo());
            var md = CalibrationMeasurementSession.ToMarkdown(report);
            GUIUtility.systemCopyBuffer = md;
            _statusMessage = "Đã copy bảng Markdown Gate 1 vào clipboard.";
        }

        private void CopyQuickSnapshot()
        {
            TryGetCameraMetrics(out var distCm, out var tiltDeg, out _);
            var trackedMarkers = BuildTrackedMarkersSummary(out var anyTracked, out _);
            var snapshot = CalibrationMeasurementSession.FormatQuickSnapshot(
                BuildSessionInfo(),
                _cachedTarget.CurrentState.ToString(),
                distCm,
                tiltDeg,
                anyTracked ? trackedMarkers : "None");
            GUIUtility.systemCopyBuffer = snapshot;
            _statusMessage = "Đã copy snapshot thông số hiệu chuẩn vào clipboard.";
        }

        private CalibrationReport.SessionInfo BuildSessionInfo()
        {
            var defaultOffset = _cachedTarget.DefaultOriginOffsetMeters;
            var activeOffset = _cachedTarget.ActiveOriginOffsetMeters;

            return new CalibrationReport.SessionInfo
            {
                exportedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                targetId = _cachedTarget.TargetId,
                vuforiaTargetName = _cachedTarget.GetVuforiaTargetName(),
                targetWidthMeters = _cachedTarget.GetVuforiaTargetWidthMeters(),
                deviceModel = SystemInfo.deviceModel,
                operatingSystem = SystemInfo.operatingSystem,
                appVersion = Application.version,
                unityVersion = Application.unityVersion,
                defaultOffsetXMm = defaultOffset.x * 1000f,
                defaultOffsetZMm = defaultOffset.y * 1000f,
                activeOffsetXMm = activeOffset.x * 1000f,
                activeOffsetZMm = activeOffset.y * 1000f,
                defaultMetersPerUnit = _cachedTarget.DefaultMetersPerUnit,
                activeMetersPerUnit = _cachedTarget.ActiveMetersPerUnit,
                hasSavedOverride = _cachedTarget.HasSavedOverride
            };
        }

        private string BuildTrackedMarkersSummary(out bool anyTracked, out bool selectedIsActivelyTracked)
        {
            _markerSummaryBuilder.Length = 0;
            anyTracked = false;
            selectedIsActivelyTracked = false;

            var targets = TargetOrigin.ActiveTargets;
            for (var i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (target == null || !target.IsTracked)
                {
                    continue;
                }

                if (anyTracked)
                {
                    _markerSummaryBuilder.Append(", ");
                }

                anyTracked = true;
                var stateTag = target.CurrentState == TrackingState.ExtendedTracked ? "Extended" : "Tracked";
                _markerSummaryBuilder.Append(FormatTargetMarkerName(target))
                    .Append(" [").Append(stateTag).Append(']');

                if (target == _cachedTarget)
                {
                    selectedIsActivelyTracked = true;
                }
            }

            return _markerSummaryBuilder.ToString();
        }

        private static string FormatTargetMarkerName(TargetOrigin target)
        {
            if (target == null)
            {
                return "-";
            }

            var vuforiaName = target.GetVuforiaTargetName();
            if (string.IsNullOrEmpty(vuforiaName) || string.Equals(vuforiaName, target.TargetId, StringComparison.OrdinalIgnoreCase))
            {
                return target.TargetId;
            }

            return $"{target.TargetId}/{vuforiaName}";
        }

        private static int CountRecordedAtDistance(CalibrationMeasurementSession session, int distanceCm)
        {
            var count = 0;
            var conditions = CalibrationMeasurementSession.StandardConditions;
            for (var i = 0; i < conditions.Length; i++)
            {
                if (session.FindTrackingSample(distanceCm, conditions[i]) != null)
                {
                    count++;
                }
            }
            return count;
        }

        private static int CountRecordedAtAngle(CalibrationMeasurementSession session, string viewAngle)
        {
            var count = 0;
            var points = CalibrationMeasurementSession.StandardCheckPoints;
            for (var i = 0; i < points.Length; i++)
            {
                if (session.FindAlignmentSample(viewAngle, points[i].Name) != null)
                {
                    count++;
                }
            }
            return count;
        }

        private void TryGetCameraMetrics(out float distanceCm, out float tiltDeg, out bool hasCamera)
        {
            var cam = GetActiveCamera();
            var root = _cachedTarget != null ? _cachedTarget.OriginTransform : null;
            if (cam == null || root == null)
            {
                distanceCm = 0f;
                tiltDeg = 0f;
                hasCamera = false;
                return;
            }

            var toCam = cam.transform.position - root.position;
            distanceCm = toCam.magnitude * 100f;
            tiltDeg = toCam.sqrMagnitude > 1e-6f ? Vector3.Angle(toCam, root.up) : 0f;
            hasCamera = true;
        }

        private void SampleStabilityIfDue()
        {
            if (_cachedTarget == null || Time.unscaledTime < _nextStabilitySampleTime)
            {
                return;
            }

            _nextStabilitySampleTime = Time.unscaledTime + StabilitySampleIntervalSeconds;
            _stabilityBuffer[_stabilityWriteIndex] = _cachedTarget.CurrentState;
            _stabilityWriteIndex = (_stabilityWriteIndex + 1) % StabilityBufferCapacity;
            if (_stabilityCount < StabilityBufferCapacity)
            {
                _stabilityCount++;
            }
        }

        private float ComputeStabilityPercent()
        {
            if (_stabilityCount == 0)
            {
                return _cachedTarget != null && _cachedTarget.IsTracked ? 100f : 0f;
            }

            var ok = 0;
            for (var i = 0; i < _stabilityCount; i++)
            {
                if (_stabilityBuffer[i] == TrackingState.Tracked
                    || _stabilityBuffer[i] == TrackingState.ExtendedTracked)
                {
                    ok++;
                }
            }

            return (ok * 100f) / _stabilityCount;
        }

        private void ResetStabilityBuffer()
        {
            _stabilityWriteIndex = 0;
            _stabilityCount = 0;
            _nextStabilitySampleTime = Time.unscaledTime;
        }

        private void NudgeOffset(Vector2 deltaMeters)
        {
            var next = _cachedTarget.ActiveOriginOffsetMeters + deltaMeters;
            _cachedTarget.ApplyRuntimeCalibration(next, _cachedTarget.ActiveMetersPerUnit);
            _statusMessage = null;
        }

        private void NudgeScale(float deltaScale, float defaultScale)
        {
            var minAllowed = Mathf.Max(TargetOrigin.MinMetersPerUnit, defaultScale * (1f - RelativeScaleRange));
            var maxAllowed = Mathf.Min(TargetOrigin.MaxMetersPerUnit, defaultScale * (1f + RelativeScaleRange));
            var clamped = Mathf.Clamp(_cachedTarget.ActiveMetersPerUnit + deltaScale, minAllowed, maxAllowed);
            _cachedTarget.ApplyRuntimeCalibration(_cachedTarget.ActiveOriginOffsetMeters, clamped);
            _statusMessage = null;
        }

        private void RefreshSelectedTarget()
        {
            var targets = TargetOrigin.ActiveTargets;
            if (targets.Count == 0)
            {
                _cachedTarget = null;
                _cachedRig = null;
                return;
            }

            var needsInitialBind = _cachedTarget == null || !_cachedTarget.isActiveAndEnabled;
            if (!needsInitialBind && !_autoFollowTrackedMarker)
            {
                return;
            }

            if (!needsInitialBind && _cachedTarget.CurrentState == TrackingState.Tracked)
            {
                return;
            }

            var bestIndex = FindPreferredTargetIndex(targets, needsInitialBind ? 0 : _selectedTargetIndex);
            if (needsInitialBind || targets[bestIndex] != _cachedTarget)
            {
                _selectedTargetIndex = bestIndex;
                BindTarget(targets[bestIndex]);
            }
        }

        private int FindPreferredTargetIndex(IReadOnlyList<TargetOrigin> targets, int fallbackIndex)
        {
            for (var i = 0; i < targets.Count; i++)
            {
                if (targets[i].CurrentState == TrackingState.Tracked)
                {
                    return i;
                }
            }

            if (_cachedTarget != null && _cachedTarget.isActiveAndEnabled && _cachedTarget.CurrentState == TrackingState.ExtendedTracked)
            {
                return Mathf.Clamp(fallbackIndex, 0, targets.Count - 1);
            }

            for (var i = 0; i < targets.Count; i++)
            {
                if (targets[i].CurrentState == TrackingState.ExtendedTracked)
                {
                    return i;
                }
            }

            return Mathf.Clamp(fallbackIndex, 0, targets.Count - 1);
        }

        /// <summary>Chọn trực tiếp một TargetOrigin làm marker đang hiệu chuẩn/đo kiểm.</summary>
        public void SelectTarget(TargetOrigin target, bool disableAutoFollow = false)
        {
            if (disableAutoFollow)
            {
                _autoFollowTrackedMarker = false;
            }

            if (target != null)
            {
                var targets = TargetOrigin.ActiveTargets;
                for (var i = 0; i < targets.Count; i++)
                {
                    if (targets[i] == target)
                    {
                        _selectedTargetIndex = i;
                        break;
                    }
                }
            }

            BindTarget(target);
        }

        private void BindTarget(TargetOrigin target)
        {
            if (_cachedTarget != target)
            {
                ResetStabilityBuffer();
            }

            _cachedTarget = target;
            _cachedRig = null;
            if (target != null)
            {
                _cachedRig = target.GetComponent<CalibrationTestRig>();
                if (_cachedRig == null)
                {
                    _cachedRig = target.GetComponentInChildren<CalibrationTestRig>(true);
                }

                if (_isVisible && _autoEnableRigWhenOpened && _cachedRig != null && !_cachedRig.IsRigVisible)
                {
                    _cachedRig.SetRigVisible(true);
                }
            }
        }

        private void EnsureRigComponent()
        {
            if (_cachedRig != null || _cachedTarget == null)
            {
                return;
            }

            _cachedRig = _cachedTarget.GetComponent<CalibrationTestRig>();
            if (_cachedRig == null)
            {
                _cachedRig = _cachedTarget.gameObject.AddComponent<CalibrationTestRig>();
            }
        }

        private Camera GetActiveCamera()
        {
            if (_cachedCamera == null || !_cachedCamera.isActiveAndEnabled)
            {
                _cachedCamera = Camera.main;
            }
            return _cachedCamera;
        }

        private void RegisterCornerTap()
        {
            var now = Time.unscaledTime;
            if (now - _firstTapTime > TapWindowSeconds)
            {
                _tapCount = 1;
                _firstTapTime = now;
            }
            else
            {
                _tapCount++;
                if (_tapCount >= RequiredTapCount)
                {
                    _tapCount = 0;
                    _firstTapTime = -10f;
                    ToggleVisibility();
                }
            }
        }

        private static bool IsToggleKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f9Key.wasPressedThisFrame)
            {
                return true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F9))
            {
                return true;
            }
#endif
            return false;
        }

        private static bool TryGetCornerTapThisFrame()
        {
            var scale = Screen.dpi > 0 ? Mathf.Max(1f, Screen.dpi / 160f) : 1f;
            var cornerPx = HotspotBaseSizePx * scale;

#if ENABLE_INPUT_SYSTEM
            var touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                var touches = touchscreen.touches;
                for (var i = 0; i < touches.Count; i++)
                {
                    var touch = touches[i];
                    if (touch.press.wasPressedThisFrame && IsInTopRightCorner(touch.position.ReadValue(), cornerPx))
                    {
                        return true;
                    }
                }
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame
                && IsInTopRightCorner(mouse.position.ReadValue(), cornerPx))
            {
                return true;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.touchCount > 0)
            {
                for (var i = 0; i < Input.touchCount; i++)
                {
                    var touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began && IsInTopRightCorner(touch.position, cornerPx))
                    {
                        return true;
                    }
                }
                return false;
            }

            if (Input.GetMouseButtonDown(0) && IsInTopRightCorner(Input.mousePosition, cornerPx))
            {
                return true;
            }
#endif
            return false;
        }

        private static bool IsInTopRightCorner(Vector2 screenPos, float cornerPx)
        {
            return screenPos.x >= Screen.width - cornerPx && screenPos.y >= Screen.height - cornerPx;
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _stylesInitialized = true;
            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 10, 10)
            };
            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 14
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true
            };
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12
            };
        }
    }
}
