using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARMath.Worksheets
{
    /// <summary>
    /// Auto-generated calibration asset for one A1.5 AR worksheet target (WS-01..WS-N).
    /// Generated/updated from <c>out/unity/manifest.json</c> by <c>WorksheetManifestImporter</c>.
    /// </summary>
    [CreateAssetMenu(fileName = "WorksheetData", menuName = "AR Math/Worksheet Data")]
    public class WorksheetData : ScriptableObject
    {
        [Header("Target Identity & Physical Dimensions")]
        public string wsId;
        public string code16Hex;
        public string cornerStyle = "A1.5";
        public float targetWidthMeters = 0.18f;
        public float targetHeightMeters = 0.135f;

        [Header("GraphRoot Calibration (1 unit = 1 cm)")]
        public float unitScaleMeters = 0.01f;
        public Vector2 originTargetMm;
        public Vector3 originOffsetMeters;

        [Header("Mathematical Specification")]
        public string exerciseType = "volume";
        public string expression;
        public string expression2;
        public Vector2 domain;
        public double exactArea;
        public double exactVolume;
        public List<Vector2> curveSamples = new List<Vector2>();
        public List<Vector2> curve2Samples = new List<Vector2>();

        /// <summary>
        /// Parents <paramref name="graphRoot"/> under a Vuforia <paramref name="imageTarget"/>
        /// and applies exact physical alignment so local (0,0,0) matches paper origin O(0,0)
        /// with 1 unit = 1 cm (localScale = 0.01).
        /// </summary>
        /// <remarks>
        /// Vuforia Engine Note: Enable <b>Device Pose Observer (Extended Tracking)</b> in
        /// <c>Window &gt; Vuforia Configuration</c> (and on the <c>ImageTarget</c> Tracking Mode)
        /// so the 3D solid of revolution does not drift when students bring the camera close (~20 cm)
        /// to the printed worksheet.
        /// </remarks>
        public void AttachAndCalibrateGraphRoot(Transform imageTarget, Transform graphRoot)
        {
            if (imageTarget == null) throw new ArgumentNullException(nameof(imageTarget));
            if (graphRoot == null) throw new ArgumentNullException(nameof(graphRoot));

            graphRoot.SetParent(imageTarget, worldPositionStays: false);
            graphRoot.localPosition = new Vector3(originOffsetMeters.x, 0f, originOffsetMeters.z);
            graphRoot.localRotation = Quaternion.identity;
            graphRoot.localScale = Vector3.one * unitScaleMeters;
        }
    }

    /// <summary>
    /// Optional runtime component placed on a Vuforia ImageTarget to calibrate its child
    /// GraphRoot automatically on Awake or from the Inspector context menu.
    /// </summary>
    [DisallowMultipleComponent]
    public class WorksheetGraphRootAnchor : MonoBehaviour
    {
        [Tooltip("WorksheetData asset imported from out/unity/manifest.json.")]
        public WorksheetData worksheetData;

        [Tooltip("Child transform representing math coordinate system Oxy (1 unit = 1 cm).")]
        public Transform graphRoot;

        [Tooltip("Reminder: Enable Vuforia Device Pose Observer (Extended Tracking) for ~20 cm close-up stability.")]
        [SerializeField]
        private bool extendedTrackingConfigured = true;

        private void Awake()
        {
            if (worksheetData != null && graphRoot != null)
            {
                worksheetData.AttachAndCalibrateGraphRoot(transform, graphRoot);
            }
        }

        [ContextMenu("Calibrate GraphRoot Now")]
        public void CalibrateNow()
        {
            if (worksheetData == null || graphRoot == null)
            {
                Debug.LogWarning("[ARMath] Assign both worksheetData and graphRoot before calibrating.", this);
                return;
            }
            worksheetData.AttachAndCalibrateGraphRoot(transform, graphRoot);
            if (!extendedTrackingConfigured)
            {
                Debug.LogWarning("[ARMath] Enable Vuforia Device Pose Observer (Extended Tracking) to prevent close-range (~20 cm) drift.", this);
            }
        }
    }
}
