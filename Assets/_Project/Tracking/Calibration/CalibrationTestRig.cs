using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Grapher.Tracking.Calibration
{
    /// <summary>
    /// Sinh vật thể kiểm chuẩn Gate 1 dưới GraphRoot: chữ thập tâm O, trục Ox/Oy có vạch chia 1 cm
    /// và khối lập phương bán trong suốt 1x1x1 cm đặt tại (1, 1) trên mặt giấy.
    /// </summary>
    [DisallowMultipleComponent]
    public class CalibrationTestRig : MonoBehaviour
    {
        private const string RigObjectName = "_CalibrationRig";

        [SerializeField] private TargetOrigin _targetOrigin;
        [SerializeField] private bool _visibleOnStart;
        [SerializeField] private float _lineWidth = 0.08f;
        [SerializeField] private float _rigLift = 0.02f;
        [SerializeField] private int _axisLengthX = 4;
        [SerializeField] private int _axisLengthY = 3;

        [Header("Material Overrides (tùy chọn)")]
        [SerializeField] private Material _opaqueMaterialOverride;
        [SerializeField] private Material _transparentMaterialOverride;

        private readonly List<Material> _createdMaterials = new List<Material>();
        private GameObject _rigRoot;
        private bool _isVisible;

        /// <summary>Trạng thái hiển thị hiện tại của rig kiểm chuẩn.</summary>
        public bool IsRigVisible => _isVisible && _rigRoot != null && _rigRoot.activeSelf;

        private void Awake()
        {
            ResolveRigParent();
            SetRigVisible(_visibleOnStart);
        }

        private void OnDestroy()
        {
            DestroyCreatedMaterials();
        }

        /// <summary>
        /// Bật hoặc tắt toàn bộ rig kiểm chuẩn bằng SetActive trên node gốc
        /// để tránh DefaultObserverEventHandler tự bật lại Renderer khi tìm thấy target.
        /// </summary>
        public void SetRigVisible(bool visible)
        {
            _isVisible = visible;
            if (visible)
            {
                EnsureRigBuilt();
            }

            if (_rigRoot != null)
            {
                _rigRoot.SetActive(visible);
            }
        }

        /// <summary>
        /// Dựng lại toàn bộ rig dưới GraphRoot.
        /// </summary>
        public void RebuildRig()
        {
            if (_rigRoot != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_rigRoot);
                }
                else
                {
                    DestroyImmediate(_rigRoot);
                }
                _rigRoot = null;
            }

            DestroyCreatedMaterials();
            BuildRigHierarchy();
            _rigRoot.SetActive(_isVisible);
        }

        private void EnsureRigBuilt()
        {
            var expectedParent = ResolveRigParent();
            if (_rigRoot != null)
            {
                if (_rigRoot.transform.parent != expectedParent)
                {
                    _rigRoot.transform.SetParent(expectedParent, false);
                    _rigRoot.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    _rigRoot.transform.localScale = Vector3.one;
                }
                return;
            }

            var existing = expectedParent.Find(RigObjectName);
            if (existing != null)
            {
                _rigRoot = existing.gameObject;
                return;
            }

            BuildRigHierarchy();
        }

        private Transform ResolveRigParent()
        {
            if (_targetOrigin == null)
            {
                _targetOrigin = GetComponent<TargetOrigin>();
                if (_targetOrigin == null)
                {
                    _targetOrigin = GetComponentInParent<TargetOrigin>();
                }
            }

            return _targetOrigin != null ? _targetOrigin.OriginTransform : transform;
        }

        private void BuildRigHierarchy()
        {
            var parent = ResolveRigParent();
            _rigRoot = new GameObject(RigObjectName);
            _rigRoot.transform.SetParent(parent, false);
            _rigRoot.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            _rigRoot.transform.localScale = Vector3.one;

            var yellow = new Color(1f, 0.85f, 0f, 1f);
            var red = new Color(0.95f, 0.2f, 0.2f, 1f);
            var blue = new Color(0.2f, 0.55f, 1f, 1f);
            var greenCube = new Color(0.1f, 0.85f, 0.35f, 0.55f);

            var y = _rigLift;
            CreateLine("OriginCrossX", new Vector3(-0.4f, y, 0f), new Vector3(0.4f, y, 0f), yellow, _lineWidth);
            CreateLine("OriginCrossZ", new Vector3(0f, y, -0.4f), new Vector3(0f, y, 0.4f), yellow, _lineWidth);

            var maxX = Mathf.Max(1, _axisLengthX);
            var maxY = Mathf.Max(1, _axisLengthY);
            CreateLine("AxisX", new Vector3(0f, y, 0f), new Vector3(maxX, y, 0f), red, _lineWidth * 0.9f);
            CreateLine("AxisY", new Vector3(0f, y, 0f), new Vector3(0f, y, maxY), blue, _lineWidth * 0.9f);

            for (var x = 1; x <= maxX; x++)
            {
                CreateLine("TickX_" + x, new Vector3(x, y, -0.15f), new Vector3(x, y, 0.15f), red, _lineWidth * 0.7f);
            }

            for (var z = 1; z <= maxY; z++)
            {
                CreateLine("TickY_" + z, new Vector3(-0.15f, y, z), new Vector3(0.15f, y, z), blue, _lineWidth * 0.7f);
            }

            CreateGate1Cube(greenCube);
        }

        private void CreateLine(string objectName, Vector3 start, Vector3 end, Color color, float width)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(_rigRoot.transform, false);

            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = false;
            line.positionCount = 2;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            line.widthMultiplier = width;
            line.startColor = color;
            line.endColor = color;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = CreateOpaqueMaterial(color);
        }

        private void CreateGate1Cube(Color color)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Gate1Cube_1x1x1";
            cube.transform.SetParent(_rigRoot.transform, false);
            cube.transform.SetLocalPositionAndRotation(new Vector3(1f, 0.5f, 1f), Quaternion.identity);
            cube.transform.localScale = Vector3.one;

            var boxCollider = cube.GetComponent<Collider>();
            if (boxCollider != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(boxCollider);
                }
                else
                {
                    DestroyImmediate(boxCollider);
                }
            }

            var renderer = cube.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterial = CreateTransparentMaterial(color);
            }
        }

        private Material CreateOpaqueMaterial(Color color)
        {
            var mat = _opaqueMaterialOverride != null
                ? new Material(_opaqueMaterialOverride)
                : CreateFallbackMaterial(false);

            ApplyMaterialColor(mat, color);
            _createdMaterials.Add(mat);
            return mat;
        }

        private Material CreateTransparentMaterial(Color color)
        {
            var mat = _transparentMaterialOverride != null
                ? new Material(_transparentMaterialOverride)
                : CreateFallbackMaterial(true);

            ConfigureTransparentUrp(mat);
            ApplyMaterialColor(mat, color);
            _createdMaterials.Add(mat);
            return mat;
        }

        private static Material CreateFallbackMaterial(bool transparent)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            var mat = new Material(shader);
            if (transparent)
            {
                ConfigureTransparentUrp(mat);
            }
            return mat;
        }

        private static void ConfigureTransparentUrp(Material mat)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
            }
            if (mat.HasProperty("_Blend"))
            {
                mat.SetFloat("_Blend", 0f);
            }
            if (mat.HasProperty("_SrcBlend"))
            {
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            }
            if (mat.HasProperty("_DstBlend"))
            {
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }
            if (mat.HasProperty("_ZWrite"))
            {
                mat.SetFloat("_ZWrite", 0f);
            }

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static void ApplyMaterialColor(Material mat, Color color)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
        }

        private void DestroyCreatedMaterials()
        {
            for (var i = 0; i < _createdMaterials.Count; i++)
            {
                var mat = _createdMaterials[i];
                if (mat == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(mat);
                }
                else
                {
                    DestroyImmediate(mat);
                }
            }
            _createdMaterials.Clear();
        }
    }
}
