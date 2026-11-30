using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlindSpot.Weapons.Editor
{
    /// <summary>
    /// Builds the nested RifleScope.prefab (eyepiece lens + bezel + barrel-aligned scope camera)
    /// and mounts it under Rifle/Pivot on Assets/Amit/Weapons/Prefabs/Rifle.prefab.
    /// </summary>
    public static class BuildRifleScope
    {
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";
        private const string ScopePrefabPath = "Assets/Amit/Weapons/Prefabs/RifleScope.prefab";
        private const string LensMaterialPath = "Assets/Amit/Weapons/Materials/RifleScopeLens.mat";
        private const string BezelMaterialPath = "Assets/Amit/Weapons/Materials/RifleScopeBezel.mat";
        private const string LensShaderName = "BlindSpot/RifleScopeLens";

        [MenuItem("BlindSpot/Weapons/Build Rifle Scope Prefab")]
        public static void Build()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer < 0) playerLayer = 6;

            Material lensMat = CreateOrUpdateLensMaterial();
            Material bezelMat = CreateOrUpdateBezelMaterial();

            // Measure the rifle model's top scope bounds inside Rifle.prefab to place the eyepiece cleanly.
            Vector3 eyepieceLocalPos = MeasureScopeEyepieceLocalPosition();
            Vector3 muzzleLocalPos = MeasureMuzzleLocalPosition();

            Debug.Log($"[BuildRifleScope] Eyepiece local pos under Pivot: {eyepieceLocalPos}, Muzzle local pos: {muzzleLocalPos}");

            // 1. Build standalone RifleScope.prefab
            GameObject scopeRoot = new GameObject("RifleScope");
            scopeRoot.layer = playerLayer;
            scopeRoot.transform.localPosition = Vector3.zero;
            scopeRoot.transform.localRotation = Quaternion.identity;
            scopeRoot.transform.localScale = Vector3.one;

            // Eyepiece container positioned at the rear of the rifle's scope tube
            GameObject eyepiece = new GameObject("ScopeEyepiece");
            eyepiece.layer = playerLayer;
            eyepiece.transform.SetParent(scopeRoot.transform, false);
            eyepiece.transform.localPosition = eyepieceLocalPos;
            eyepiece.transform.localRotation = Quaternion.identity;

            // Matte bezel ring framing the circular lens (subtle dark rim around lens edge)
            GameObject bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bezel.name = "Bezel";
            bezel.layer = playerLayer;
            Object.DestroyImmediate(bezel.GetComponent<Collider>());
            bezel.transform.SetParent(eyepiece.transform, false);
            bezel.transform.localPosition = new Vector3(0f, 0f, 0.008f);
            bezel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bezel.transform.localScale = new Vector3(0.046f, 0.010f, 0.046f);
            var bezelRenderer = bezel.GetComponent<MeshRenderer>();
            bezelRenderer.sharedMaterial = bezelMat;
            bezelRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // Circular scope lens quad facing -Z (toward the shooter's aiming eye)
            GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Quad);
            lens.name = "Lens";
            lens.layer = playerLayer;
            Object.DestroyImmediate(lens.GetComponent<Collider>());
            lens.transform.SetParent(eyepiece.transform, false);
            lens.transform.localPosition = new Vector3(0f, 0f, -0.0025f);
            lens.transform.localRotation = Quaternion.identity;
            lens.transform.localScale = new Vector3(0.044f, 0.044f, 1f);
            var lensRenderer = lens.GetComponent<MeshRenderer>();
            lensRenderer.sharedMaterial = lensMat;
            lensRenderer.shadowCastingMode = ShadowCastingMode.Off;
            lensRenderer.receiveShadows = false;

            // Barrel-aligned scope camera (zero parallax with Muzzle ray at every distance)
            GameObject camGo = new GameObject("ScopeCamera");
            camGo.layer = playerLayer;
            camGo.transform.SetParent(scopeRoot.transform, false);
            camGo.transform.localPosition = muzzleLocalPos;
            camGo.transform.localRotation = Quaternion.identity;

            Camera scopeCam = camGo.AddComponent<Camera>();
            scopeCam.enabled = false;
            scopeCam.fieldOfView = RifleScope.ComputeScopeFieldOfView(60f, 4f);
            scopeCam.nearClipPlane = 0.15f;
            scopeCam.farClipPlane = 350f;
            scopeCam.depth = -10f;
            scopeCam.clearFlags = CameraClearFlags.Skybox;
            scopeCam.stereoTargetEye = StereoTargetEyeMask.None;
            scopeCam.allowMSAA = false;
            scopeCam.cullingMask = ~(1 << playerLayer);

            var urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderShadows = true;
            urpData.renderPostProcessing = false;
            urpData.antialiasing = AntialiasingMode.None;

            // Wire RifleScope component
            RifleScope scope = scopeRoot.AddComponent<RifleScope>();
            SerializedObject so = new SerializedObject(scope);
            so.FindProperty("_scopeCamera").objectReferenceValue = scopeCam;
            so.FindProperty("_lensRenderer").objectReferenceValue = lensRenderer;
            so.FindProperty("_magnification").floatValue = 4f;
            so.FindProperty("_referenceFieldOfView").floatValue = 60f;
            so.FindProperty("_nearClip").floatValue = 0.15f;
            so.FindProperty("_farClip").floatValue = 350f;
            so.FindProperty("_alignCameraToMuzzleAxis").boolValue = true;
            so.FindProperty("_resolution").intValue = 1024;
            so.FindProperty("_updateIntervalFrames").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureDirectory(ScopePrefabPath);
            GameObject savedScopePrefab = PrefabUtility.SaveAsPrefabAsset(scopeRoot, ScopePrefabPath);
            Object.DestroyImmediate(scopeRoot);

            // 2. Nest RifleScope.prefab cleanly under Rifle/Pivot in Rifle.prefab
            GameObject rifleRoot = PrefabUtility.LoadPrefabContents(RiflePrefabPath);
            try
            {
                Transform pivot = rifleRoot.transform.Find("Pivot");
                if (pivot == null)
                {
                    Debug.LogError("[BuildRifleScope] Pivot not found on Rifle.prefab!");
                    return;
                }

                Transform existing = pivot.Find("RifleScope");
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }

                GameObject nested = (GameObject)PrefabUtility.InstantiatePrefab(savedScopePrefab, pivot);
                nested.name = "RifleScope";
                nested.transform.localPosition = Vector3.zero;
                nested.transform.localRotation = Quaternion.identity;
                nested.transform.localScale = Vector3.one;

                PrefabUtility.SaveAsPrefabAsset(rifleRoot, RiflePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(rifleRoot);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildRifleScope] Built RifleScope.prefab and nested it into Rifle.prefab.");
        }

        private static Vector3 MeasureScopeEyepieceLocalPosition()
        {
            // Fallback matches AmmoDisplay height (y=0.092) and scope rear (z=-0.43)
            Vector3 fallback = new Vector3(0f, 0.092f, -0.435f);

            GameObject rifleRoot = PrefabUtility.LoadPrefabContents(RiflePrefabPath);
            try
            {
                Transform pivot = rifleRoot.transform.Find("Pivot");
                if (pivot == null) return fallback;

                // Inspect mesh vertices in Pivot space to locate the upper scope tube rear face!
                float maxY = float.NegativeInfinity;
                float scopeRearZ = float.PositiveInfinity;
                float scopeTopY = float.NegativeInfinity;
                float scopeBotY = float.PositiveInfinity;

                foreach (var mf in pivot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    string n = mf.name;
                    if (n == "BoltKnob" || n == "Quad0" || n == "Quad1" || n == "Lens" || n == "Bezel")
                        continue;

                    Matrix4x4 toPivot = pivot.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    var verts = mf.sharedMesh.vertices;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 p = toPivot.MultiplyPoint3x4(verts[i]);
                        if (p.y > maxY) maxY = p.y;
                    }
                }

                if (maxY > 0.06f && maxY < 0.25f)
                {
                    // Vertices near the top of the rifle (within 4.5 cm of maxY) belong to the scope tube
                    float scopeThresholdY = maxY - 0.042f;
                    foreach (var mf in pivot.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null) continue;
                        string n = mf.name;
                        if (n == "BoltKnob" || n == "Quad0" || n == "Quad1" || n == "Lens" || n == "Bezel")
                            continue;

                        Matrix4x4 toPivot = pivot.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                        var verts = mf.sharedMesh.vertices;
                        for (int i = 0; i < verts.Length; i++)
                        {
                            Vector3 p = toPivot.MultiplyPoint3x4(verts[i]);
                            if (p.y >= scopeThresholdY && Mathf.Abs(p.x) < 0.04f)
                            {
                                if (p.z < scopeRearZ) scopeRearZ = p.z;
                                if (p.y > scopeTopY) scopeTopY = p.y;
                                if (p.y < scopeBotY) scopeBotY = p.y;
                            }
                        }
                    }

                    if (scopeRearZ < 0f && scopeRearZ > -0.7f)
                    {
                        float centerY = (scopeTopY + scopeBotY) * 0.5f;
                        Debug.Log($"[BuildRifleScope] Measured scope tube: maxY={maxY:F4}, centerY={centerY:F4}, rearZ={scopeRearZ:F4}");
                        return new Vector3(0f, centerY, scopeRearZ - 0.004f);
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(rifleRoot);
            }

            return fallback;
        }

        private static Vector3 MeasureMuzzleLocalPosition()
        {
            Vector3 fallback = new Vector3(0f, 0.045f, 0.489f);
            GameObject rifleRoot = PrefabUtility.LoadPrefabContents(RiflePrefabPath);
            try
            {
                Transform muzzle = rifleRoot.transform.Find("Pivot/Muzzle");
                if (muzzle != null) return muzzle.localPosition;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(rifleRoot);
            }

            return fallback;
        }

        private static Material CreateOrUpdateLensMaterial()
        {
            Shader shader = Shader.Find(LensShaderName);
            if (shader == null)
            {
                Debug.LogError($"[BuildRifleScope] Shader '{LensShaderName}' not found!");
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(LensMaterialPath);
            if (mat == null)
            {
                EnsureDirectory(LensMaterialPath);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, LensMaterialPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetFloat("_Active", 0f);
            mat.SetColor("_ReticleColor", new Color(0.04f, 0.04f, 0.04f, 0.95f));
            mat.SetColor("_CenterDotColor", new Color(0.95f, 0.16f, 0.12f, 0.95f));
            mat.SetColor("_IdleGlassColor", new Color(0.03f, 0.05f, 0.06f, 1f));
            mat.SetColor("_RimColor", new Color(0.02f, 0.02f, 0.02f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateBezelMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(BezelMaterialPath);
            if (mat == null)
            {
                EnsureDirectory(BezelMaterialPath);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, BezelMaterialPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", new Color(0.07f, 0.075f, 0.08f, 1f));
            mat.SetFloat("_Metallic", 0.65f);
            mat.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureDirectory(string assetPath)
        {
            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }
    }
}
