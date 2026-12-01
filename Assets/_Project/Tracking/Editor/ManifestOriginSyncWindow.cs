using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Vuforia;
using Grapher.Tracking.Calibration;
using Object = UnityEngine.Object;

namespace Grapher.Tracking.Editor
{
    /// <summary>
    /// Cửa sổ Editor đồng bộ 1-click tọa độ origin_offset_meters, unit_scale_meters
    /// và chiều rộng marker từ manifest.json vào toàn bộ TargetOrigin trong Scene đang mở.
    /// </summary>
    public class ManifestOriginSyncWindow : EditorWindow
    {
        private const string PrefLastManifestPath = "Grapher_Tracking_LastManifestPath";

        [SerializeField] private TextAsset _manifestAsset;
        [SerializeField] private string _externalFilePath;
        [SerializeField] private bool _createMissingGraphRoot = true;
        [SerializeField] private bool _caseInsensitiveMatch = true;
        [SerializeField] private bool _fallbackToObserverTargetName = true;
        [SerializeField] private bool _syncImageTargetWidth = true;

        private SyncPlan _lastPlan;
        private string _statusMessage;
        private MessageType _statusType = MessageType.Info;
        private Vector2 _scrollPos;

        public sealed class SyncMatch
        {
            public TargetOrigin SceneOrigin;
            public CalibrationManifest.TargetEntry Entry;
            public string MatchedBy;
            public Vector2 PreviousOffset;
            public Vector2 NewOffset;
            public float PreviousScale;
            public float NewScale;
            public float CurrentImageWidth;
            public float ManifestWidth;
            public float ManifestHeight;
        }

        public sealed class SyncPlan
        {
            public CalibrationManifest Manifest;
            public readonly List<SyncMatch> Matched = new List<SyncMatch>();
            public readonly List<CalibrationManifest.TargetEntry> MissingInScene = new List<CalibrationManifest.TargetEntry>();
            public readonly List<TargetOrigin> MissingInManifest = new List<TargetOrigin>();
        }

        [MenuItem("Tools/Grapher/Calibration/Sync Origins From Manifest")]
        public static void OpenWindow()
        {
            var window = GetWindow<ManifestOriginSyncWindow>("Sync Marker Origins");
            window.minSize = new Vector2(520f, 440f);
            window.Show();
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(_externalFilePath))
            {
                _externalFilePath = EditorPrefs.GetString(PrefLastManifestPath, string.Empty);
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Nguồn dữ liệu manifest.json", EditorStyles.boldLabel);
            _manifestAsset = (TextAsset)EditorGUILayout.ObjectField(
                "Manifest TextAsset (tùy chọn)",
                _manifestAsset,
                typeof(TextAsset),
                false);

            EditorGUILayout.BeginHorizontal();
            var newPath = EditorGUILayout.TextField("File ngoài repo", _externalFilePath);
            if (!string.Equals(newPath, _externalFilePath, StringComparison.Ordinal))
            {
                _externalFilePath = newPath;
                EditorPrefs.SetString(PrefLastManifestPath, _externalFilePath ?? string.Empty);
            }

            if (GUILayout.Button("Browse JSON File...", GUILayout.Width(150f)))
            {
                var startDir = !string.IsNullOrEmpty(_externalFilePath) && File.Exists(_externalFilePath)
                    ? Path.GetDirectoryName(_externalFilePath)
                    : Directory.GetCurrentDirectory();
                var chosen = EditorUtility.OpenFilePanel("Chọn manifest.json", startDir, "json");
                if (!string.IsNullOrEmpty(chosen))
                {
                    _externalFilePath = chosen;
                    EditorPrefs.SetString(PrefLastManifestPath, _externalFilePath);
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Tùy chọn khớp & đồng bộ", EditorStyles.boldLabel);
            _createMissingGraphRoot = EditorGUILayout.Toggle("Create Missing GraphRoot", _createMissingGraphRoot);
            _caseInsensitiveMatch = EditorGUILayout.Toggle("Case-Insensitive Match", _caseInsensitiveMatch);
            _fallbackToObserverTargetName = EditorGUILayout.Toggle("Fallback To ObserverBehaviour.TargetName", _fallbackToObserverTargetName);
            _syncImageTargetWidth = EditorGUILayout.Toggle("Sync ImageTarget Width", _syncImageTargetWidth);

            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Preview Sync", GUILayout.Height(28f)))
            {
                RunPreview();
            }
            if (GUILayout.Button("Apply Sync To Scene", GUILayout.Height(28f)))
            {
                RunApply();
            }
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(_statusMessage, _statusType);
            }

            DrawPlanResults();
        }

        private void RunPreview()
        {
            if (!TryLoadManifest(out var manifest, out var error))
            {
                SetStatus(error, MessageType.Error);
                _lastPlan = null;
                return;
            }

            var origins = FindSceneTargetOrigins();
            _lastPlan = BuildSyncPlan(manifest, origins, _caseInsensitiveMatch, _fallbackToObserverTargetName);
            SetStatus(
                $"Preview xong: {_lastPlan.Matched.Count} khớp, " +
                $"{_lastPlan.MissingInScene.Count} thiếu trong Scene, " +
                $"{_lastPlan.MissingInManifest.Count} không có trong Manifest.",
                MessageType.Info);
        }

        private void RunApply()
        {
            if (!TryLoadManifest(out var manifest, out var error))
            {
                SetStatus(error, MessageType.Error);
                return;
            }

            var origins = FindSceneTargetOrigins();
            _lastPlan = BuildSyncPlan(manifest, origins, _caseInsensitiveMatch, _fallbackToObserverTargetName);
            if (_lastPlan.Matched.Count == 0)
            {
                SetStatus("Không có TargetOrigin nào trong Scene khớp với manifest.json.", MessageType.Warning);
                return;
            }

            ApplySyncPlan(_lastPlan, _createMissingGraphRoot, _syncImageTargetWidth);
            SetStatus(
                $"Đã đồng bộ {_lastPlan.Matched.Count} target vào Scene. Nhớ bấm Ctrl+S để lưu Scene.",
                MessageType.Info);
        }

        private bool TryLoadManifest(out CalibrationManifest manifest, out string error)
        {
            manifest = null;
            string json = null;

            if (_manifestAsset != null)
            {
                json = _manifestAsset.text;
            }
            else if (!string.IsNullOrWhiteSpace(_externalFilePath))
            {
                if (!File.Exists(_externalFilePath))
                {
                    error = "Không tìm thấy tệp manifest tại: " + _externalFilePath;
                    return false;
                }
                json = File.ReadAllText(_externalFilePath);
            }
            else
            {
                error = "Chưa chọn TextAsset hoặc đường dẫn tệp manifest.json.";
                return false;
            }

            try
            {
                manifest = CalibrationManifest.Parse(json);
                error = null;
                return true;
            }
            catch (FormatException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private void SetStatus(string message, MessageType type)
        {
            _statusMessage = message;
            _statusType = type;
        }

        private void DrawPlanResults()
        {
            if (_lastPlan == null)
            {
                return;
            }

            EditorGUILayout.Space(6f);
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.LabelField($"Matched & Synced ({_lastPlan.Matched.Count})", EditorStyles.boldLabel);
            if (_lastPlan.Matched.Count == 0)
            {
                EditorGUILayout.LabelField("  (không có)");
            }
            else
            {
                for (var i = 0; i < _lastPlan.Matched.Count; i++)
                {
                    var m = _lastPlan.Matched[i];
                    var widthWarning = m.ManifestWidth > 0f && m.CurrentImageWidth > 0f
                                       && Mathf.Abs(m.CurrentImageWidth - m.ManifestWidth) > 1e-4f
                        ? $" | Width: {m.CurrentImageWidth:F3} -> {m.ManifestWidth:F3} m"
                        : string.Empty;
                    EditorGUILayout.LabelField(
                        $"• {m.SceneOrigin.name} [{m.MatchedBy} -> {m.Entry.ResolveTargetId()}]: " +
                        $"({m.PreviousOffset.x:F4}, {m.PreviousOffset.y:F4}) -> ({m.NewOffset.x:F4}, {m.NewOffset.y:F4}), " +
                        $"scale {m.NewScale:F4}{widthWarning}");
                }
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField($"In Manifest / Missing in Scene ({_lastPlan.MissingInScene.Count})", EditorStyles.boldLabel);
            for (var i = 0; i < _lastPlan.MissingInScene.Count; i++)
            {
                var entry = _lastPlan.MissingInScene[i];
                EditorGUILayout.LabelField($"• {entry.ResolveTargetId()} ({entry.ResolveImageInfo()})");
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField($"In Scene / Missing in Manifest ({_lastPlan.MissingInManifest.Count})", EditorStyles.boldLabel);
            for (var i = 0; i < _lastPlan.MissingInManifest.Count; i++)
            {
                var origin = _lastPlan.MissingInManifest[i];
                EditorGUILayout.LabelField($"• {origin.name} (TargetId='{origin.TargetId}', Vuforia='{origin.GetVuforiaTargetName()}')");
            }

            EditorGUILayout.EndScrollView();
        }

        private static TargetOrigin[] FindSceneTargetOrigins()
        {
            return Object.FindObjectsByType<TargetOrigin>(FindObjectsInactive.Include);
        }

        /// <summary>
        /// Tạo kế hoạch đối chiếu giữa manifest.json và danh sách TargetOrigin trong Scene.
        /// </summary>
        public static SyncPlan BuildSyncPlan(
            CalibrationManifest manifest,
            TargetOrigin[] sceneOrigins,
            bool caseInsensitive,
            bool fallbackToObserverTargetName)
        {
            var plan = new SyncPlan { Manifest = manifest };
            var entries = manifest != null ? manifest.GetEntries() : null;
            if (manifest == null || entries == null)
            {
                return plan;
            }

            var usedEntries = new HashSet<CalibrationManifest.TargetEntry>();
            var defaultScale = manifest.EffectiveUnitScaleMeters;
            var defaultWidth = manifest.EffectiveTargetWidthMeters;
            var defaultHeight = manifest.target_height_meters;

            if (sceneOrigins != null)
            {
                for (var i = 0; i < sceneOrigins.Length; i++)
                {
                    var origin = sceneOrigins[i];
                    if (origin == null)
                    {
                        continue;
                    }

                    var matchedBy = "TargetId";
                    var entry = manifest.FindTarget(origin.TargetId, caseInsensitive);

                    if (entry == null && fallbackToObserverTargetName)
                    {
                        var vuforiaName = origin.GetVuforiaTargetName();
                        entry = manifest.FindTarget(vuforiaName, caseInsensitive);
                        if (entry != null)
                        {
                            matchedBy = "ObserverBehaviour.TargetName";
                        }
                    }

                    if (entry != null)
                    {
                        usedEntries.Add(entry);
                        var imageTarget = origin.GetComponent<ImageTargetBehaviour>();
                        var currentWidth = imageTarget != null ? imageTarget.GetSize().x : 0f;
                        plan.Matched.Add(new SyncMatch
                        {
                            SceneOrigin = origin,
                            Entry = entry,
                            MatchedBy = matchedBy,
                            PreviousOffset = origin.DefaultOriginOffsetMeters,
                            NewOffset = entry.ResolveOffsetMeters(),
                            PreviousScale = origin.DefaultMetersPerUnit,
                            NewScale = entry.ResolveUnitScale(defaultScale),
                            CurrentImageWidth = currentWidth,
                            ManifestWidth = entry.ResolveTargetWidth(defaultWidth),
                            ManifestHeight = entry.ResolveTargetHeight(defaultHeight)
                        });
                    }
                    else
                    {
                        plan.MissingInManifest.Add(origin);
                    }
                }
            }

            for (var i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                if (entry != null && !usedEntries.Contains(entry))
                {
                    plan.MissingInScene.Add(entry);
                }
            }

            return plan;
        }

        /// <summary>
        /// Áp dụng SyncPlan vào các đối tượng trong Scene kèm ghi nhận Undo.
        /// </summary>
        public static void ApplySyncPlan(SyncPlan plan, bool createMissingGraphRoot, bool syncImageTargetWidth)
        {
            if (plan == null)
            {
                return;
            }

            for (var i = 0; i < plan.Matched.Count; i++)
            {
                var match = plan.Matched[i];
                var origin = match.SceneOrigin;
                if (origin == null)
                {
                    continue;
                }

                Undo.RecordObject(origin, "Sync Origins From Manifest");

                if (origin.GraphRoot == null && createMissingGraphRoot)
                {
                    var created = origin.EnsureGraphRootExists();
                    if (created != null)
                    {
                        Undo.RegisterCreatedObjectUndo(created.gameObject, "Create GraphRoot");
                    }
                }

                if (origin.GraphRoot != null)
                {
                    Undo.RecordObject(origin.GraphRoot, "Sync GraphRoot Transform");
                }

                origin.SetDefaultCalibrationInEditor(match.NewOffset, match.NewScale);
                EditorUtility.SetDirty(origin);
                if (origin.GraphRoot != null)
                {
                    EditorUtility.SetDirty(origin.GraphRoot);
                }

                if (syncImageTargetWidth && match.ManifestWidth > 0f)
                {
                    SyncImageTargetWidth(origin, match.ManifestWidth, match.ManifestHeight);
                }
            }
        }

        private static void SyncImageTargetWidth(TargetOrigin origin, float widthMeters, float heightMeters)
        {
            var imageTarget = origin.GetComponent<ImageTargetBehaviour>();
            if (imageTarget == null)
            {
                return;
            }

            var serialized = new SerializedObject(imageTarget);
            var widthProp = serialized.FindProperty("mWidth");
            var heightProp = serialized.FindProperty("mHeight");
            var aspectProp = serialized.FindProperty("mAspectRatio");

            if (widthProp == null)
            {
                return;
            }

            widthProp.floatValue = widthMeters;
            if (heightProp != null)
            {
                if (aspectProp != null && aspectProp.floatValue > 0f)
                {
                    heightProp.floatValue = widthMeters * aspectProp.floatValue;
                }
                else if (heightMeters > 0f)
                {
                    heightProp.floatValue = heightMeters;
                }
            }

            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(imageTarget);
        }
    }
}
