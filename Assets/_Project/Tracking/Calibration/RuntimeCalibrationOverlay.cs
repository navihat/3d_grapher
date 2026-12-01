using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Grapher.Tracking.Calibration
{
    /// <summary>
    /// Bảng điều khiển OnGUI ẩn trên thiết bị thật (chạm 3 lần góc trên phải trong 1.2 giây hoặc nhấn F9)
    /// để tinh chỉnh tọa độ gốc O, bù tỉ lệ in ấn, bật/tắt Rig và quan sát thông số Gate 1.
    /// </summary>
    [DisallowMultipleComponent]
    public class RuntimeCalibrationOverlay : MonoBehaviour
    {
        private const float TapWindowSeconds = 1.2f;
        private const int RequiredTapCount = 3;
        private const float HotspotBaseSizePx = 120f;
        private const float ScaleStep = 0.0001f;
        private const float ScaleMin = 0.0090f;
        private const float ScaleMax = 0.0110f;

        [Header("Cấu hình hiển thị")]
        [SerializeField] private bool _startVisible;
        [SerializeField] private bool _autoEnableRigWhenOpened = true;

        private bool _isVisible;
        private int _selectedTargetIndex;
        private TargetOrigin _cachedTarget;
        private CalibrationTestRig _cachedRig;
        private Camera _cachedCamera;

        private float _stepMeters = 0.0005f;
        private int _tapCount;
        private float _firstTapTime = -10f;
        private string _statusMessage;

        private GUIStyle _boxStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;
        private bool _stylesInitialized;

        /// <summary>Trạng thái đang mở hay ẩn bảng hiệu chuẩn.</summary>
        public bool IsOverlayVisible => _isVisible;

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
            var panelWidth = Mathf.Min(360f, viewWidth - 20f);
            var panelHeight = Mathf.Min(540f, viewHeight - 20f);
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
            GUILayout.Space(6f);
            DrawOffsetControls();
            GUILayout.Space(6f);
            DrawScaleControls();
            GUILayout.Space(6f);
            DrawActionButtons();

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                GUILayout.Space(4f);
                var prevColor = GUI.color;
                GUI.color = new Color(0.55f, 1f, 0.65f);
                GUILayout.Label(_statusMessage, _labelStyle);
                GUI.color = prevColor;
            }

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
            GUILayout.Label("Hiệu chuẩn tâm Marker (Gate 1)", _headerStyle);
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(36f)))
            {
                SetOverlayVisible(false);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawTargetSelector()
        {
            IReadOnlyList<TargetOrigin> targets = TargetOrigin.ActiveTargets;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Target: " + _cachedTarget.TargetId, _labelStyle);
            if (targets.Count > 1)
            {
                if (GUILayout.Button("<", _buttonStyle, GUILayout.Width(32f)))
                {
                    _selectedTargetIndex = (_selectedTargetIndex - 1 + targets.Count) % targets.Count;
                    BindTarget(targets[_selectedTargetIndex]);
                }
                if (GUILayout.Button(">", _buttonStyle, GUILayout.Width(32f)))
                {
                    _selectedTargetIndex = (_selectedTargetIndex + 1) % targets.Count;
                    BindTarget(targets[_selectedTargetIndex]);
                }
            }
            GUILayout.EndHorizontal();
        }

        private void DrawGate1Hud()
        {
            var state = _cachedTarget.CurrentState;
            var prevColor = GUI.color;
            switch (state)
            {
                case TrackingState.Tracked:
                    GUI.color = new Color(0.45f, 1f, 0.55f);
                    GUILayout.Label("Trạng thái: Đang nhận diện (Tracked)", _labelStyle);
                    break;
                case TrackingState.ExtendedTracked:
                    GUI.color = new Color(1f, 0.85f, 0.35f);
                    GUILayout.Label("Trạng thái: Extended Tracking", _labelStyle);
                    GUILayout.Label("Cảnh báo: Đưa camera nhìn đủ 4 góc trước khi chỉnh!", _labelStyle);
                    break;
                default:
                    GUI.color = new Color(1f, 0.45f, 0.45f);
                    GUILayout.Label("Trạng thái: Mất marker (" + state + ")", _labelStyle);
                    break;
            }
            GUI.color = prevColor;

            var cam = GetActiveCamera();
            var root = _cachedTarget.OriginTransform;
            if (cam != null && root != null)
            {
                var toCam = cam.transform.position - root.position;
                var distanceCm = toCam.magnitude * 100f;
                var tiltDeg = toCam.sqrMagnitude > 1e-6f ? Vector3.Angle(toCam, root.up) : 0f;

                GUI.color = (distanceCm >= 20f && distanceCm <= 40f)
                    ? new Color(0.45f, 1f, 0.55f)
                    : Color.white;
                GUILayout.Label($"Khoảng cách tới O: {distanceCm:F1} cm (chuẩn 20–40)", _labelStyle);

                GUI.color = tiltDeg <= 60f ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.65f, 0.4f);
                GUILayout.Label($"Góc nghiêng: {tiltDeg:F1}° (chuẩn <= 60°)", _labelStyle);
                GUI.color = prevColor;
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
            if (GUILayout.Button("↑ (+Z)", _buttonStyle, GUILayout.Width(90f), GUILayout.Height(34f)))
            {
                NudgeOffset(new Vector2(0f, _stepMeters));
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("← (-X)", _buttonStyle, GUILayout.Height(34f)))
            {
                NudgeOffset(new Vector2(-_stepMeters, 0f));
            }
            if (GUILayout.Button("→ (+X)", _buttonStyle, GUILayout.Height(34f)))
            {
                NudgeOffset(new Vector2(_stepMeters, 0f));
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("↓ (-Z)", _buttonStyle, GUILayout.Width(90f), GUILayout.Height(34f)))
            {
                NudgeOffset(new Vector2(0f, -_stepMeters));
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawScaleControls()
        {
            var scaleMeters = _cachedTarget.ActiveMetersPerUnit;
            var percent = (scaleMeters / 0.01f) * 100f;
            GUILayout.Label($"Bù tỉ lệ in: {percent:F1}% ({scaleMeters:F4} m/đv)", _labelStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("- 1%", _buttonStyle, GUILayout.Height(32f)))
            {
                NudgeScale(-ScaleStep);
            }
            if (GUILayout.Button("+ 1%", _buttonStyle, GUILayout.Height(32f)))
            {
                NudgeScale(ScaleStep);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawActionButtons()
        {
            var rigVisible = _cachedRig != null && _cachedRig.IsRigVisible;
            if (GUILayout.Button(rigVisible ? "Tắt Rig kiểm chuẩn" : "Bật Rig kiểm chuẩn", _buttonStyle, GUILayout.Height(32f)))
            {
                EnsureRigComponent();
                if (_cachedRig != null)
                {
                    _cachedRig.SetRigVisible(!rigVisible);
                }
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Lưu", _buttonStyle, GUILayout.Height(34f)))
            {
                _cachedTarget.SaveRuntimeCalibration();
                _statusMessage = "Đã lưu cấu hình cho " + _cachedTarget.TargetId + ".";
            }
            if (GUILayout.Button("Mặc định", _buttonStyle, GUILayout.Height(34f)))
            {
                _cachedTarget.ResetRuntimeCalibration(true);
                _statusMessage = "Đã khôi phục mặc định và xóa bản lưu.";
            }
            if (GUILayout.Button("Đóng", _buttonStyle, GUILayout.Height(34f)))
            {
                SetOverlayVisible(false);
            }
            GUILayout.EndHorizontal();
        }

        private void NudgeOffset(Vector2 deltaMeters)
        {
            var next = _cachedTarget.ActiveOriginOffsetMeters + deltaMeters;
            _cachedTarget.ApplyRuntimeCalibration(next, _cachedTarget.ActiveMetersPerUnit);
            _statusMessage = null;
        }

        private void NudgeScale(float deltaScale)
        {
            var clamped = Mathf.Clamp(_cachedTarget.ActiveMetersPerUnit + deltaScale, ScaleMin, ScaleMax);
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

            if (_cachedTarget != null && _cachedTarget.isActiveAndEnabled)
            {
                return;
            }

            var preferredIndex = 0;
            for (var i = 0; i < targets.Count; i++)
            {
                if (targets[i].CurrentState == TrackingState.Tracked)
                {
                    preferredIndex = i;
                    break;
                }
            }

            _selectedTargetIndex = preferredIndex;
            BindTarget(targets[_selectedTargetIndex]);
        }

        private void BindTarget(TargetOrigin target)
        {
            _cachedTarget = target;
            _cachedRig = null;
            if (target != null)
            {
                _cachedRig = target.GetComponent<CalibrationTestRig>();
                if (_cachedRig == null)
                {
                    _cachedRig = target.GetComponentInChildren<CalibrationTestRig>(true);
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
