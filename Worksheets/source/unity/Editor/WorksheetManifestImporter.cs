using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ARMath.Worksheets;
using UnityEditor;
using UnityEngine;

namespace ARMath.Worksheets.Editor
{
    /// <summary>
    /// Unity Editor utility that reads <c>out/unity/manifest.json</c>, generates/updates
    /// <see cref="WorksheetData"/> ScriptableObject assets (<c>WorksheetData.asset</c>) for WS-01..WS-N,
    /// and attaches/calibrates <c>GraphRoot</c> under Vuforia <c>ImageTarget</c> objects.
    /// </summary>
    /// <remarks>
    /// IMPORTANT VUFORIA SETUP:
    /// In <c>VuforiaConfiguration</c> (Assets/Resources/VuforiaConfiguration.asset), enable
    /// <b>Device Pose Observer (Extended Tracking / Track Device Pose)</b> so 3D revolution solids
    /// remain stable when students hold the mobile device close to the paper (~20 cm) and parts
    /// of the 4 A1.5 corners temporarily leave the camera frustum.
    /// </remarks>
    public class WorksheetManifestImporter : EditorWindow
    {
        private string _manifestPath = "out/unity/manifest.json";
        private string _assetOutputFolder = "Assets/ARMath/WorksheetData";
        private Transform _selectedImageTarget;
        private Transform _selectedGraphRoot;
        private WorksheetData _selectedWorksheetData;

        [MenuItem("Tools/AR Math/Import Worksheet Manifest...")]
        public static void ShowWindow()
        {
            var window = GetWindow<WorksheetManifestImporter>("AR Math Manifest Importer");
            window.minSize = new Vector2(460f, 300f);
        }

        [MenuItem("Tools/AR Math/Quick Import Default Manifest")]
        public static void QuickImportDefault()
        {
            string defaultManifest = Path.GetFullPath("out/unity/manifest.json");
            if (!File.Exists(defaultManifest))
            {
                EditorUtility.DisplayDialog(
                    "Manifest Not Found",
                    $"Could not find default manifest at:\n{defaultManifest}\n\nRun `python -m src.cli build` first or choose a file in the Importer window.",
                    "OK"
                );
                ShowWindow();
                return;
            }

            int count = ImportManifest(defaultManifest, "Assets/ARMath/WorksheetData");
            EditorUtility.DisplayDialog(
                "AR Math Import Complete",
                $"Imported/updated {count} WorksheetData assets.\n\nReminder: Enable Vuforia Device Pose Observer (Extended Tracking) for stable 20 cm close-up tracking.",
                "OK"
            );
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("1. Import Unity Calibration Manifest", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            _manifestPath = EditorGUILayout.TextField("Manifest JSON Path", _manifestPath);
            if (GUILayout.Button("Browse", GUILayout.Width(72f)))
            {
                string picked = EditorUtility.OpenFilePanel("Select unity/manifest.json", Application.dataPath, "json");
                if (!string.IsNullOrEmpty(picked))
                {
                    _manifestPath = picked;
                }
            }
            EditorGUILayout.EndHorizontal();

            _assetOutputFolder = EditorGUILayout.TextField("Output Asset Folder", _assetOutputFolder);

            if (GUILayout.Button("Import / Update WorksheetData Assets", GUILayout.Height(28f)))
            {
                int count = ImportManifest(_manifestPath, _assetOutputFolder);
                Debug.Log($"[ARMath] Imported/updated {count} WorksheetData assets into {_assetOutputFolder}.");
            }

            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("2. Attach & Calibrate GraphRoot on ImageTarget", EditorStyles.boldLabel);
            _selectedImageTarget = (Transform)EditorGUILayout.ObjectField("Vuforia ImageTarget", _selectedImageTarget, typeof(Transform), true);
            _selectedGraphRoot = (Transform)EditorGUILayout.ObjectField("GraphRoot Transform", _selectedGraphRoot, typeof(Transform), true);
            _selectedWorksheetData = (WorksheetData)EditorGUILayout.ObjectField("WorksheetData Asset", _selectedWorksheetData, typeof(WorksheetData), false);

            using (new EditorGUI.DisabledScope(_selectedImageTarget == null || _selectedGraphRoot == null || _selectedWorksheetData == null))
            {
                if (GUILayout.Button("Attach GraphRoot & Apply 1:1 Offset", GUILayout.Height(26f)))
                {
                    AttachAndCalibrateInEditor(_selectedImageTarget, _selectedGraphRoot, _selectedWorksheetData);
                }
            }

            EditorGUILayout.Space(10f);
            EditorGUILayout.HelpBox(
                "Vuforia Tracking Tip: Enable Device Pose Observer (Extended Tracking) in VuforiaConfiguration " +
                "so 3D solids stay anchored when students move the camera within ~20 cm of the worksheet.",
                MessageType.Info
            );
        }

        /// <summary>
        /// Parses <paramref name="manifestJsonPath"/> and creates or updates one
        /// <see cref="WorksheetData"/> ScriptableObject asset per worksheet in <paramref name="outputAssetFolder"/>.
        /// </summary>
        public static int ImportManifest(string manifestJsonPath, string outputAssetFolder)
        {
            if (string.IsNullOrWhiteSpace(manifestJsonPath) || !File.Exists(manifestJsonPath))
            {
                throw new FileNotFoundException("Unity manifest JSON file not found.", manifestJsonPath);
            }

            EnsureAssetFolderExists(outputAssetFolder);
            string jsonText = File.ReadAllText(manifestJsonPath, Encoding.UTF8);
            var root = MiniJson.Deserialize(jsonText) as Dictionary<string, object>;
            if (root == null || !root.TryGetValue("worksheets", out object wsObj) || !(wsObj is List<object> worksheets))
            {
                throw new InvalidDataException("manifest.json must contain a top-level 'worksheets' array.");
            }

            string cornerStyle = GetString(root, "cornerStyle", "A1.5");
            int importedCount = 0;

            foreach (object entryObj in worksheets)
            {
                var entry = entryObj as Dictionary<string, object>;
                if (entry == null) continue;

                string wsId = GetString(entry, "ws_id", string.Empty);
                if (string.IsNullOrEmpty(wsId)) continue;

                string assetPath = $"{outputAssetFolder.TrimEnd('/')}/{wsId}_WorksheetData.asset";
                var asset = AssetDatabase.LoadAssetAtPath<WorksheetData>(assetPath);
                if (asset == null)
                {
                    asset = CreateInstance<WorksheetData>();
                    AssetDatabase.CreateAsset(asset, assetPath);
                }

                asset.wsId = wsId;
                asset.code16Hex = GetString(entry, "code16_hex", string.Empty);
                asset.cornerStyle = cornerStyle;
                asset.targetWidthMeters = GetFloat(entry, "targetWidthMeters", 0.18f);
                asset.targetHeightMeters = GetFloat(entry, "targetHeightMeters", 0.135f);
                asset.unitScaleMeters = GetFloat(entry, "unitScaleMeters", 0.01f);
                asset.exerciseType = GetString(entry, "exerciseType", "volume");
                asset.expression = GetString(entry, "expression", string.Empty);
                asset.expression2 = GetString(entry, "expression2", string.Empty);
                asset.exactArea = GetDouble(entry, "exactArea", 0.0);
                asset.exactVolume = GetDouble(entry, "exactVolume", 0.0);

                if (entry.TryGetValue("originTargetMm", out object originMmObj) && originMmObj is List<object> originMm && originMm.Count >= 2)
                {
                    asset.originTargetMm = new Vector2(ToFloat(originMm[0]), ToFloat(originMm[1]));
                }

                if (entry.TryGetValue("originOffsetMeters", out object offsetObj) && offsetObj is Dictionary<string, object> offsetDict)
                {
                    asset.originOffsetMeters = new Vector3(
                        GetFloat(offsetDict, "x", 0f),
                        GetFloat(offsetDict, "y", 0f),
                        GetFloat(offsetDict, "z", 0f)
                    );
                }

                if (entry.TryGetValue("domain", out object domainObj) && domainObj is List<object> dom && dom.Count >= 2)
                {
                    asset.domain = new Vector2(ToFloat(dom[0]), ToFloat(dom[1]));
                }

                asset.curveSamples.Clear();
                if (entry.TryGetValue("curveSamples", out object samplesObj) && samplesObj is List<object> samples)
                {
                    foreach (object ptObj in samples)
                    {
                        if (ptObj is List<object> pt && pt.Count >= 2)
                        {
                            asset.curveSamples.Add(new Vector2(ToFloat(pt[0]), ToFloat(pt[1])));
                        }
                    }
                }

                asset.curve2Samples.Clear();
                if (entry.TryGetValue("curve2Samples", out object samples2Obj) && samples2Obj is List<object> samples2)
                {
                    foreach (object ptObj in samples2)
                    {
                        if (ptObj is List<object> pt && pt.Count >= 2)
                        {
                            asset.curve2Samples.Add(new Vector2(ToFloat(pt[0]), ToFloat(pt[1])));
                        }
                    }
                }

                EditorUtility.SetDirty(asset);
                importedCount++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ARMath] Remember to enable Vuforia Device Pose Observer (Extended Tracking) in VuforiaConfiguration for 20 cm close-up tracking.");
            return importedCount;
        }

        /// <summary>
        /// Undo-safe Editor helper to parent <paramref name="graphRoot"/> under <paramref name="imageTarget"/>
        /// and apply <c>localPosition = (originOffset.x, 0f, originOffset.z)</c> and <c>localScale = unitScaleMeters</c>.
        /// </summary>
        public static void AttachAndCalibrateInEditor(Transform imageTarget, Transform graphRoot, WorksheetData data)
        {
            if (imageTarget == null || graphRoot == null || data == null)
            {
                throw new ArgumentNullException("ImageTarget, GraphRoot, and WorksheetData must all be non-null.");
            }

            Undo.SetTransformParent(graphRoot, imageTarget, "Attach GraphRoot to ImageTarget");
            Undo.RecordObject(graphRoot, "Calibrate GraphRoot Transform");
            graphRoot.localPosition = new Vector3(data.originOffsetMeters.x, 0f, data.originOffsetMeters.z);
            graphRoot.localRotation = Quaternion.identity;
            graphRoot.localScale = Vector3.one * data.unitScaleMeters;
            EditorUtility.SetDirty(graphRoot);
        }

        private static void EnsureAssetFolderExists(string folderPath)
        {
            string normalized = folderPath.Replace("\\", "/").TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized)) return;

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static string GetString(Dictionary<string, object> dict, string key, string fallback)
            => dict.TryGetValue(key, out object v) && v != null ? v.ToString() : fallback;

        private static float GetFloat(Dictionary<string, object> dict, string key, float fallback)
            => dict.TryGetValue(key, out object v) && v != null ? ToFloat(v) : fallback;

        private static double GetDouble(Dictionary<string, object> dict, string key, double fallback)
            => dict.TryGetValue(key, out object v) && v != null ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : fallback;

        private static float ToFloat(object v) => Convert.ToSingle(v, CultureInfo.InvariantCulture);

        /// <summary>
        /// Zero-dependency JSON parser supporting nested arrays like <c>curveSamples: [[x, y], ...]</c>
        /// without requiring external Newtonsoft.Json packages in Unity.
        /// </summary>
        private sealed class MiniJson : IDisposable
        {
            private readonly StringReader _reader;

            private MiniJson(string json) => _reader = new StringReader(json);

            public static object Deserialize(string json)
            {
                using var parser = new MiniJson(json);
                return parser.ParseValue();
            }

            public void Dispose() => _reader.Dispose();

            private object ParseValue()
            {
                SkipWhitespace();
                int peek = _reader.Peek();
                if (peek == -1) return null;

                char c = (char)peek;
                return c switch
                {
                    '{' => ParseObject(),
                    '[' => ParseArray(),
                    '"' => ParseString(),
                    't' or 'f' => ParseBool(),
                    'n' => ParseNull(),
                    _ => ParseNumber(),
                };
            }

            private Dictionary<string, object> ParseObject()
            {
                var table = new Dictionary<string, object>();
                _reader.Read(); // '{'
                while (true)
                {
                    SkipWhitespace();
                    if (_reader.Peek() == '}')
                    {
                        _reader.Read();
                        return table;
                    }
                    string key = ParseString();
                    SkipWhitespace();
                    if (_reader.Read() != ':') throw new FormatException("Expected ':' in JSON object.");
                    table[key] = ParseValue();
                    SkipWhitespace();
                    int next = _reader.Read();
                    if (next == '}') return table;
                    if (next != ',') throw new FormatException("Expected ',' or '}' in JSON object.");
                }
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                _reader.Read(); // '['
                while (true)
                {
                    SkipWhitespace();
                    if (_reader.Peek() == ']')
                    {
                        _reader.Read();
                        return list;
                    }
                    list.Add(ParseValue());
                    SkipWhitespace();
                    int next = _reader.Read();
                    if (next == ']') return list;
                    if (next != ',') throw new FormatException("Expected ',' or ']' in JSON array.");
                }
            }

            private string ParseString()
            {
                var sb = new StringBuilder();
                _reader.Read(); // '"'
                while (true)
                {
                    int c = _reader.Read();
                    if (c == -1) throw new FormatException("Unterminated JSON string.");
                    if (c == '"') return sb.ToString();
                    if (c == '\\')
                    {
                        int esc = _reader.Read();
                        if (esc == -1) throw new FormatException("Unterminated escape in JSON string.");
                        switch ((char)esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                var hex = new char[4];
                                for (int i = 0; i < 4; i++) hex[i] = (char)_reader.Read();
                                sb.Append((char)Convert.ToInt32(new string(hex), 16));
                                break;
                            default: sb.Append((char)esc); break;
                        }
                    }
                    else
                    {
                        sb.Append((char)c);
                    }
                }
            }

            private object ParseNumber()
            {
                var sb = new StringBuilder();
                while (_reader.Peek() != -1)
                {
                    char c = (char)_reader.Peek();
                    if ("0123456789+-.eE".IndexOf(c) == -1) break;
                    sb.Append((char)_reader.Read());
                }
                string numStr = sb.ToString();
                if (numStr.IndexOfAny(new[] { '.', 'e', 'E' }) >= 0)
                {
                    return double.Parse(numStr, CultureInfo.InvariantCulture);
                }
                return long.Parse(numStr, CultureInfo.InvariantCulture);
            }

            private bool ParseBool()
            {
                if (_reader.Peek() == 't')
                {
                    ExpectChars("true");
                    return true;
                }
                ExpectChars("false");
                return false;
            }

            private object ParseNull()
            {
                ExpectChars("null");
                return null;
            }

            private void ExpectChars(string literal)
            {
                foreach (char expected in literal)
                {
                    if (_reader.Read() != expected) throw new FormatException($"Unexpected JSON token, expected {literal}.");
                }
            }

            private void SkipWhitespace()
            {
                while (_reader.Peek() != -1 && char.IsWhiteSpace((char)_reader.Peek()))
                {
                    _reader.Read();
                }
            }
        }
    }
}
