using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Vuforia;
using Grapher.Tracking.Calibration;
using Grapher.Tracking.Editor;
using Object = UnityEngine.Object;

namespace Grapher.Tracking.Tests
{
    public class CalibrationToolTests
    {
        private const string SampleManifestJson = @"{
  ""schema_version"": ""1.0"",
  ""target_width_meters"": 0.18,
  ""target_height_meters"": 0.135,
  ""unit_scale_meters"": 0.01,
  ""targets"": [
    {
      ""target_id"": ""WS-01"",
      ""seed_code_final"": 101,
      ""corner_code_16bit"": ""0xA3F1"",
      ""image_file"": ""targets/WS-01.png"",
      ""origin_mm"": { ""x"": 57.0, ""y"": 91.5 },
      ""origin_offset_meters"": { ""x"": -0.033, ""z"": -0.024 },
      ""math"": {
        ""expr"": ""sqrt(x)"",
        ""domain"": [0.0, 4.0],
        ""x_axis_range"": [-0.5, 5.5],
        ""y_axis_range"": [-0.5, 3.2]
      }
    }
  ]
}";

        private const string GenMakerManifestJson = @"{
  ""schemaVersion"": ""1.0"",
  ""cornerStyle"": ""A1.5"",
  ""vuforiaTargetWidthMeters"": 0.18,
  ""worksheets"": [
    {
      ""ws_id"": ""WS-01"",
      ""code16_hex"": ""0x45D1"",
      ""targetWidthMeters"": 0.18,
      ""targetHeightMeters"": 0.135,
      ""unitScaleMeters"": 0.01,
      ""originTargetMm"": [73.5, 49.5],
      ""originOffsetMeters"": { ""x"": -0.0165, ""y"": 0.0, ""z"": -0.018 },
      ""expression"": ""sqrt(x)"",
      ""domain"": [0.0, 4.0],
      ""exactVolume"": 25.132741,
      ""curveSamples"": [[0.0, 0.00032], [4.0, 2.0]]
    },
    {
      ""ws_id"": ""WS-02"",
      ""code16_hex"": ""0x9CB7"",
      ""targetWidthMeters"": 0.18,
      ""targetHeightMeters"": 0.135,
      ""unitScaleMeters"": 0.01,
      ""originTargetMm"": [78.5, 50.5],
      ""originOffsetMeters"": { ""x"": -0.0115, ""y"": 0.0, ""z"": -0.017 },
      ""expression"": ""2*sin(x)""
    }
  ]
}";

        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private readonly List<string> _usedTargetIds = new List<string>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            for (var i = 0; i < _usedTargetIds.Count; i++)
            {
                CalibrationPersistence.Clear(_usedTargetIds[i]);
            }
            _usedTargetIds.Clear();
        }

        private string NewTestTargetId(string suffix)
        {
            var id = "test_calib_" + suffix + "_" + Guid.NewGuid().ToString("N");
            _usedTargetIds.Add(id);
            return id;
        }

        private TargetOrigin CreateTargetOrigin(string targetId, bool withGraphRoot)
        {
            var go = new GameObject("TestTarget_" + targetId);
            _createdObjects.Add(go);

            go.AddComponent<ImageTargetBehaviour>();
            var origin = go.AddComponent<TargetOrigin>();

            var serialized = new SerializedObject(origin);
            serialized.FindProperty("_targetId").stringValue = targetId;

            if (withGraphRoot)
            {
                var rootGo = new GameObject("GraphRoot");
                rootGo.transform.SetParent(go.transform, false);
                serialized.FindProperty("_graphRoot").objectReferenceValue = rootGo.transform;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return origin;
        }

        [Test]
        public void ManifestParse_SampleJson_ExtractsOffsetAndScale()
        {
            var manifest = CalibrationManifest.Parse(SampleManifestJson);

            Assert.AreEqual("1.0", manifest.schema_version);
            Assert.AreEqual(0.18f, manifest.target_width_meters, 1e-6f);
            Assert.AreEqual(0.135f, manifest.target_height_meters, 1e-6f);
            Assert.AreEqual(0.01f, manifest.unit_scale_meters, 1e-6f);
            Assert.IsNotNull(manifest.targets);
            Assert.AreEqual(1, manifest.targets.Length);

            var entry = manifest.FindTarget("ws-01", ignoreCase: true);
            Assert.IsNotNull(entry);
            Assert.AreEqual("WS-01", entry.ResolveTargetId());
            Assert.AreEqual(new Vector2(-0.033f, -0.024f), entry.ResolveOffsetMeters());
        }

        [Test]
        public void ManifestParse_GenMakerCamelCaseJson_ExtractsWorksheetsOffsetWidthAndScale()
        {
            var manifest = CalibrationManifest.Parse(GenMakerManifestJson);

            Assert.AreEqual("1.0", manifest.EffectiveSchemaVersion);
            Assert.AreEqual(0.18f, manifest.EffectiveTargetWidthMeters, 1e-6f);
            var entries = manifest.GetEntries();
            Assert.IsNotNull(entries);
            Assert.AreEqual(2, entries.Length);

            var ws01 = manifest.FindTarget("ws-01", ignoreCase: true);
            Assert.IsNotNull(ws01);
            Assert.AreEqual("WS-01", ws01.ResolveTargetId());
            Assert.AreEqual(new Vector2(-0.0165f, -0.018f), ws01.ResolveOffsetMeters());
            Assert.AreEqual(0.01f, ws01.ResolveUnitScale(manifest.EffectiveUnitScaleMeters), 1e-6f);
            Assert.AreEqual(0.18f, ws01.ResolveTargetWidth(manifest.EffectiveTargetWidthMeters), 1e-6f);
            Assert.AreEqual(0.135f, ws01.ResolveTargetHeight(manifest.target_height_meters), 1e-6f);

            var origin = CreateTargetOrigin("ws-01", withGraphRoot: true);
            var plan = ManifestOriginSyncWindow.BuildSyncPlan(manifest, new[] { origin }, true, false);
            Assert.AreEqual(1, plan.Matched.Count);
            Assert.AreEqual(1, plan.MissingInScene.Count);

            ManifestOriginSyncWindow.ApplySyncPlan(plan, createMissingGraphRoot: true, syncImageTargetWidth: true);
            Assert.AreEqual(new Vector2(-0.0165f, -0.018f), origin.DefaultOriginOffsetMeters);
            Assert.AreEqual(0.18f, origin.GetComponent<ImageTargetBehaviour>().GetSize().x, 1e-4f);
        }

        [Test]
        public void ManifestParse_InvalidJson_ThrowsVietnameseFormatException()
        {
            Assert.Throws<FormatException>(() => CalibrationManifest.Parse(""));
            Assert.Throws<FormatException>(() => CalibrationManifest.Parse("{}"));
        }

        [Test]
        public void Persistence_SaveAndTryLoad_MatchingSignatureRestoresValues()
        {
            var targetId = NewTestTargetId("match");
            var sig = CalibrationPersistence.ComputeDefaultSignature(new Vector2(-0.033f, -0.024f), 0.01f);
            var tunedOffset = new Vector2(-0.0315f, -0.0225f);
            var tunedScale = 0.0103f;

            CalibrationPersistence.Save(targetId, tunedOffset, tunedScale, sig);

            Assert.IsTrue(CalibrationPersistence.HasSavedData(targetId));
            Assert.IsTrue(CalibrationPersistence.TryLoad(targetId, sig, out var loadedOffset, out var loadedScale));
            Assert.AreEqual(tunedOffset.x, loadedOffset.x, 1e-6f);
            Assert.AreEqual(tunedOffset.y, loadedOffset.y, 1e-6f);
            Assert.AreEqual(tunedScale, loadedScale, 1e-6f);
        }

        [Test]
        public void Persistence_ChangedDefaultSignature_ClearsStaleDataAndReturnsFalse()
        {
            var targetId = NewTestTargetId("stale");
            var oldSig = CalibrationPersistence.ComputeDefaultSignature(new Vector2(-0.033f, -0.024f), 0.01f);
            var newSig = CalibrationPersistence.ComputeDefaultSignature(new Vector2(-0.035f, -0.024f), 0.01f);

            CalibrationPersistence.Save(targetId, new Vector2(-0.031f, -0.022f), 0.0102f, oldSig);
            Assert.IsTrue(CalibrationPersistence.HasSavedData(targetId));

            var loaded = CalibrationPersistence.TryLoad(targetId, newSig, out _, out _);

            Assert.IsFalse(loaded);
            Assert.IsFalse(CalibrationPersistence.HasSavedData(targetId), "Dữ liệu cũ phải tự động bị xóa khi APK đổi mặc định.");
        }

        [Test]
        public void TargetOrigin_SetDefaultAndApplyRuntime_UpdatesGraphRootPositionAndScale()
        {
            var targetId = NewTestTargetId("transform");
            var origin = CreateTargetOrigin(targetId, withGraphRoot: true);

            origin.SetDefaultCalibrationInEditor(new Vector2(-0.033f, -0.024f), 0.01f);

            Assert.AreEqual(new Vector3(-0.033f, TargetOrigin.DefaultSurfaceLiftMeters, -0.024f),
                origin.GraphRoot.localPosition);
            Assert.AreEqual(Quaternion.identity, origin.GraphRoot.localRotation);
            Assert.AreEqual(Vector3.one * 0.01f, origin.GraphRoot.localScale);

            origin.ApplyRuntimeCalibration(new Vector2(-0.030f, -0.020f), 0.020f);

            Assert.AreEqual(TargetOrigin.MaxMetersPerUnit, origin.ActiveMetersPerUnit, 1e-6f);
            Assert.AreEqual(new Vector3(-0.030f, TargetOrigin.DefaultSurfaceLiftMeters, -0.020f),
                origin.GraphRoot.localPosition);
            Assert.AreEqual(Vector3.one * TargetOrigin.MaxMetersPerUnit, origin.GraphRoot.localScale);
        }

        [Test]
        public void TargetOrigin_SaveAndResetRuntime_RestoresDefaultAndClearsOverride()
        {
            var targetId = NewTestTargetId("reset");
            var origin = CreateTargetOrigin(targetId, withGraphRoot: true);
            origin.SetDefaultCalibrationInEditor(new Vector2(-0.033f, -0.024f), 0.01f);

            origin.ApplyRuntimeCalibration(new Vector2(-0.031f, -0.022f), 0.0105f);
            origin.SaveRuntimeCalibration();
            Assert.IsTrue(origin.HasSavedOverride);
            Assert.IsTrue(CalibrationPersistence.HasSavedData(targetId));

            origin.ResetRuntimeCalibration(clearSaved: true);

            Assert.IsFalse(origin.HasSavedOverride);
            Assert.IsFalse(CalibrationPersistence.HasSavedData(targetId));
            Assert.AreEqual(new Vector2(-0.033f, -0.024f), origin.ActiveOriginOffsetMeters);
            Assert.AreEqual(0.01f, origin.ActiveMetersPerUnit, 1e-6f);
            Assert.AreEqual(new Vector3(-0.033f, TargetOrigin.DefaultSurfaceLiftMeters, -0.024f),
                origin.GraphRoot.localPosition);
        }

        [Test]
        public void TestRig_SetVisible_TogglesContainerAndCreatesGate1Cube()
        {
            var targetId = NewTestTargetId("rig");
            var origin = CreateTargetOrigin(targetId, withGraphRoot: true);
            var rig = origin.gameObject.AddComponent<CalibrationTestRig>();

            rig.SetRigVisible(true);
            Assert.IsTrue(rig.IsRigVisible);

            var rigRoot = origin.GraphRoot.Find("_CalibrationRig");
            Assert.IsNotNull(rigRoot);
            Assert.IsTrue(rigRoot.gameObject.activeSelf);

            var cube = rigRoot.Find("Gate1Cube_1x1x1");
            Assert.IsNotNull(cube);
            Assert.AreEqual(new Vector3(1f, 0.5f, 1f), cube.localPosition);
            Assert.AreEqual(Vector3.one, cube.localScale);
            Assert.IsNull(cube.GetComponent<Collider>());

            rig.SetRigVisible(false);
            Assert.IsFalse(rig.IsRigVisible);
            Assert.IsFalse(rigRoot.gameObject.activeSelf);
        }

        [Test]
        public void ManifestSync_BuildAndApplyPlan_MatchesCaseInsensitiveAndCreatesGraphRoot()
        {
            var manifest = CalibrationManifest.Parse(SampleManifestJson);
            var matchingOrigin = CreateTargetOrigin("ws-01", withGraphRoot: false);
            var unmatchedOrigin = CreateTargetOrigin("other_target", withGraphRoot: true);

            var plan = ManifestOriginSyncWindow.BuildSyncPlan(
                manifest,
                new[] { matchingOrigin, unmatchedOrigin },
                caseInsensitive: true,
                fallbackToObserverTargetName: false);

            Assert.AreEqual(1, plan.Matched.Count);
            Assert.AreEqual(0, plan.MissingInScene.Count);
            Assert.AreEqual(1, plan.MissingInManifest.Count);

            ManifestOriginSyncWindow.ApplySyncPlan(plan, createMissingGraphRoot: true, syncImageTargetWidth: false);

            Assert.IsNotNull(matchingOrigin.GraphRoot);
            Assert.AreEqual(new Vector2(-0.033f, -0.024f), matchingOrigin.DefaultOriginOffsetMeters);
            Assert.AreEqual(0.01f, matchingOrigin.DefaultMetersPerUnit, 1e-6f);
            Assert.AreEqual(new Vector3(-0.033f, TargetOrigin.DefaultSurfaceLiftMeters, -0.024f),
                matchingOrigin.GraphRoot.localPosition);
        }

        [Test]
        public void TargetOrigin_EnsureGraphRootExists_CreatesChildAndAppliesDefaults()
        {
            var targetId = NewTestTargetId("ensure_root");
            var origin = CreateTargetOrigin(targetId, withGraphRoot: false);

            var root = origin.EnsureGraphRootExists();

            Assert.IsNotNull(root);
            Assert.AreEqual("GraphRoot", root.name);
            Assert.AreEqual(origin.transform, root.parent);
            Assert.AreEqual(root, origin.OriginTransform);
        }
    }
}
