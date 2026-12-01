using UnityEditor;
using UnityEngine;
using Vuforia;

namespace Grapher.Tracking.Editor
{
    /// <summary>
    /// Custom Inspector và Scene View Tool cho TargetOrigin:
    /// cho phép click trực tiếp tâm O trên ảnh Marker và vẽ Gizmos lưới 1 cm + khối lập phương Gate 1.
    /// </summary>
    [CustomEditor(typeof(TargetOrigin))]
    public class TargetOriginEditor : UnityEditor.Editor
    {
        private const string PrefShowGizmos = "Grapher_Tracking_ShowGizmos";
        private const string PrefShowGrid = "Grapher_Tracking_ShowGrid";
        private const string PrefShowCube = "Grapher_Tracking_ShowGate1Cube";

        private SerializedProperty _targetIdProp;
        private SerializedProperty _graphRootProp;
        private SerializedProperty _defaultOffsetProp;
        private SerializedProperty _defaultScaleProp;
        private SerializedProperty _surfaceLiftProp;
        private SerializedProperty _applyOnAwakeProp;
        private SerializedProperty _loadSavedProp;

        private bool _isPickingOrigin;
        private bool _showGizmos = true;
        private bool _showGrid = true;
        private bool _showGate1Cube = true;
        private Vector2Int _gridXRange = new Vector2Int(-1, 5);
        private Vector2Int _gridYRange = new Vector2Int(-1, 4);

        private void OnEnable()
        {
            _targetIdProp = serializedObject.FindProperty("_targetId");
            _graphRootProp = serializedObject.FindProperty("_graphRoot");
            _defaultOffsetProp = serializedObject.FindProperty("_defaultOriginOffsetMeters");
            _defaultScaleProp = serializedObject.FindProperty("_defaultMetersPerUnit");
            _surfaceLiftProp = serializedObject.FindProperty("_surfaceLiftMeters");
            _applyOnAwakeProp = serializedObject.FindProperty("_applyCalibrationOnAwake");
            _loadSavedProp = serializedObject.FindProperty("_loadSavedCalibrationOnAwake");

            _showGizmos = EditorPrefs.GetBool(PrefShowGizmos, true);
            _showGrid = EditorPrefs.GetBool(PrefShowGrid, true);
            _showGate1Cube = EditorPrefs.GetBool(PrefShowCube, true);
        }

        private void OnDisable()
        {
            _isPickingOrigin = false;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(_targetIdProp);
            EditorGUILayout.PropertyField(_graphRootProp);
            EditorGUILayout.Space(4f);

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_defaultOffsetProp, new GUIContent("Default Origin Offset (m, XZ)"));
            EditorGUILayout.DelayedFloatField(_defaultScaleProp, new GUIContent("Default Meters Per Unit"));
            EditorGUILayout.DelayedFloatField(_surfaceLiftProp, new GUIContent("Surface Lift (m)"));
            EditorGUILayout.PropertyField(_applyOnAwakeProp, new GUIContent("Apply Calibration On Awake"));
            EditorGUILayout.PropertyField(_loadSavedProp, new GUIContent("Load Saved Override On Awake"));
            var calibrationChanged = EditorGUI.EndChangeCheck();

            serializedObject.ApplyModifiedProperties();

            var origin = (TargetOrigin)target;
            if (calibrationChanged)
            {
                Undo.RecordObject(origin, "Update TargetOrigin Calibration");
                if (origin.GraphRoot != null)
                {
                    Undo.RecordObject(origin.GraphRoot, "Update GraphRoot Transform");
                }
                origin.SetDefaultCalibrationInEditor(origin.DefaultOriginOffsetMeters, origin.DefaultMetersPerUnit);
                EditorUtility.SetDirty(origin);
            }

            EditorGUILayout.Space(8f);
            DrawCalibrationSummary(origin);
            EditorGUILayout.Space(6f);
            DrawToolButtons(origin);
            EditorGUILayout.Space(8f);
            DrawGizmoSettings();
        }

        private void DrawCalibrationSummary(TargetOrigin origin)
        {
            var offset = origin.DefaultOriginOffsetMeters;
            var imageTarget = origin.GetComponent<ImageTargetBehaviour>();
            var widthInfo = imageTarget != null
                ? $"ImageTarget: {imageTarget.TargetName} (Width = {imageTarget.GetSize().x:F3} m)"
                : "Không thấy ImageTargetBehaviour";

            EditorGUILayout.HelpBox(
                $"Offset: X = {offset.x * 1000f:F2} mm, Z = {offset.y * 1000f:F2} mm | " +
                $"Scale: {origin.DefaultMetersPerUnit:F4} m/đv\n{widthInfo}",
                MessageType.Info);
        }

        private void DrawToolButtons(TargetOrigin origin)
        {
            var prevBg = GUI.backgroundColor;
            if (_isPickingOrigin)
            {
                GUI.backgroundColor = new Color(0.45f, 0.95f, 0.55f);
            }

            if (GUILayout.Button(
                _isPickingOrigin
                    ? "Picking Origin O... (Click Scene View / ESC to Cancel)"
                    : "Pick Origin O on Marker (Scene View)",
                GUILayout.Height(28f)))
            {
                _isPickingOrigin = !_isPickingOrigin;
                SceneView.RepaintAll();
            }
            GUI.backgroundColor = prevBg;

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Ensure GraphRoot"))
            {
                Undo.RecordObject(origin, "Ensure GraphRoot");
                var root = origin.EnsureGraphRootExists();
                if (root != null)
                {
                    Undo.RegisterCreatedObjectUndo(root.gameObject, "Create GraphRoot");
                    EditorUtility.SetDirty(origin);
                }
            }

            if (GUILayout.Button("Capture From GraphRoot"))
            {
                Undo.RecordObject(origin, "Capture Calibration From GraphRoot");
                if (origin.CaptureDefaultCalibrationFromGraphRoot())
                {
                    EditorUtility.SetDirty(origin);
                }
            }

            if (GUILayout.Button("Reset Offset to (0,0)"))
            {
                Undo.RecordObject(origin, "Reset Origin Offset");
                if (origin.GraphRoot != null)
                {
                    Undo.RecordObject(origin.GraphRoot, "Reset GraphRoot Position");
                }
                origin.SetDefaultCalibrationInEditor(Vector2.zero, origin.DefaultMetersPerUnit);
                EditorUtility.SetDirty(origin);
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawGizmoSettings()
        {
            EditorGUILayout.LabelField("Calibration Gizmos (Scene View)", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            _showGizmos = EditorGUILayout.Toggle("Show Calibration Gizmos", _showGizmos);
            _showGrid = EditorGUILayout.Toggle("Show 1cm Grid", _showGrid);
            _showGate1Cube = EditorGUILayout.Toggle("Show Gate 1 Cube (1,1)", _showGate1Cube);
            _gridXRange = EditorGUILayout.Vector2IntField("Grid X Range", _gridXRange);
            _gridYRange = EditorGUILayout.Vector2IntField("Grid Y Range", _gridYRange);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetBool(PrefShowGizmos, _showGizmos);
                EditorPrefs.SetBool(PrefShowGrid, _showGrid);
                EditorPrefs.SetBool(PrefShowCube, _showGate1Cube);
                SceneView.RepaintAll();
            }
        }

        private void OnSceneGUI()
        {
            var origin = (TargetOrigin)target;

            if (_isPickingOrigin)
            {
                HandleSceneOriginPicking(origin);
            }

            if (_showGizmos && origin.GraphRoot != null)
            {
                DrawCalibrationGizmos(origin.GraphRoot);
            }
        }

        private void HandleSceneOriginPicking(TargetOrigin origin)
        {
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            var evt = Event.current;

            if (evt.type == EventType.KeyDown && evt.keyCode == KeyCode.Escape)
            {
                _isPickingOrigin = false;
                evt.Use();
                Repaint();
                return;
            }

            if (evt.type == EventType.MouseDown && evt.button == 0 && !evt.alt)
            {
                var ray = HandleUtility.GUIPointToWorldRay(evt.mousePosition);
                var markerPlane = new Plane(origin.transform.up, origin.transform.position);
                if (markerPlane.Raycast(ray, out var enter))
                {
                    var worldHit = ray.GetPoint(enter);
                    var localHit = origin.transform.InverseTransformPoint(worldHit);

                    Undo.RecordObject(origin, "Pick Origin O on Marker");
                    var hadRoot = origin.GraphRoot != null;
                    var root = origin.EnsureGraphRootExists();
                    if (root != null)
                    {
                        if (!hadRoot)
                        {
                            Undo.RegisterCreatedObjectUndo(root.gameObject, "Create GraphRoot");
                        }
                        else
                        {
                            Undo.RecordObject(root, "Update GraphRoot Offset");
                        }
                    }

                    origin.SetDefaultCalibrationInEditor(new Vector2(localHit.x, localHit.z), origin.DefaultMetersPerUnit);
                    EditorUtility.SetDirty(origin);
                    if (root != null)
                    {
                        EditorUtility.SetDirty(root);
                    }

                    _isPickingOrigin = false;
                    evt.Use();
                    Repaint();
                    SceneView.RepaintAll();
                }
            }

            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(14f, 14f, 390f, 56f), EditorStyles.helpBox);
            GUILayout.Label("Click vào tâm O trên ảnh Marker — nhấn ESC để hủy", EditorStyles.boldLabel);
            if (GUILayout.Button("Hủy Pick", GUILayout.Width(80f)))
            {
                _isPickingOrigin = false;
                Repaint();
            }
            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private void DrawCalibrationGizmos(Transform graphRoot)
        {
            var prevMatrix = Handles.matrix;
            var prevColor = Handles.color;
            Handles.matrix = graphRoot.localToWorldMatrix;

            var minX = Mathf.Min(_gridXRange.x, _gridXRange.y);
            var maxX = Mathf.Max(_gridXRange.x, _gridXRange.y);
            var minZ = Mathf.Min(_gridYRange.x, _gridYRange.y);
            var maxZ = Mathf.Max(_gridYRange.x, _gridYRange.y);

            if (_showGrid)
            {
                Handles.color = new Color(0.75f, 0.75f, 0.75f, 0.35f);
                for (var x = minX; x <= maxX; x++)
                {
                    Handles.DrawLine(new Vector3(x, 0f, minZ), new Vector3(x, 0f, maxZ));
                }
                for (var z = minZ; z <= maxZ; z++)
                {
                    Handles.DrawLine(new Vector3(minX, 0f, z), new Vector3(maxX, 0f, z));
                }
            }

            // Chữ thập vàng tại tâm O(0, 0)
            Handles.color = new Color(1f, 0.85f, 0f, 1f);
            Handles.DrawLine(new Vector3(-0.4f, 0f, 0f), new Vector3(0.4f, 0f, 0f));
            Handles.DrawLine(new Vector3(0f, 0f, -0.4f), new Vector3(0f, 0f, 0.4f));

            // Trục Ox (đỏ)
            Handles.color = new Color(0.95f, 0.25f, 0.25f, 1f);
            Handles.DrawLine(Vector3.zero, new Vector3(Mathf.Max(1, maxX), 0f, 0f));
            for (var x = 1; x <= maxX; x++)
            {
                Handles.DrawLine(new Vector3(x, 0f, -0.12f), new Vector3(x, 0f, 0.12f));
            }

            // Trục Oy (+Z, xanh dương)
            Handles.color = new Color(0.25f, 0.55f, 1f, 1f);
            Handles.DrawLine(Vector3.zero, new Vector3(0f, 0f, Mathf.Max(1, maxZ)));
            for (var z = 1; z <= maxZ; z++)
            {
                Handles.DrawLine(new Vector3(-0.12f, 0f, z), new Vector3(0.12f, 0f, z));
            }

            if (_showGate1Cube)
            {
                Handles.color = new Color(0.15f, 0.9f, 0.35f, 1f);
                Handles.DrawWireCube(new Vector3(1f, 0.5f, 1f), Vector3.one);
            }

            Handles.color = prevColor;
            Handles.matrix = prevMatrix;
        }
    }
}
