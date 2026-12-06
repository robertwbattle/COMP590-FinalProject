using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlindSpot.Weapons.Editor
{
    /// <summary>
    /// Creates unlit laser materials and wires <see cref="WeaponLaserSight"/> onto both
    /// Rifle.prefab (vivid red sniper laser) and Sidearm.prefab (vivid green pistol laser).
    /// </summary>
    public static class BuildWeaponLasers
    {
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";
        private const string SidearmPrefabPath = "Assets/Amit/Weapons/Prefabs/Sidearm.prefab";

        private const string RifleBeamMatPath = "Assets/Amit/Weapons/Materials/LaserBeamRifle.mat";
        private const string RifleDotMatPath = "Assets/Amit/Weapons/Materials/LaserDotRifle.mat";
        private const string SidearmBeamMatPath = "Assets/Amit/Weapons/Materials/LaserBeamSidearm.mat";
        private const string SidearmDotMatPath = "Assets/Amit/Weapons/Materials/LaserDotSidearm.mat";

        private const string LaserRootName = "LaserSight";
        private const int IgnoreRaycastLayer = 2;

        [MenuItem("BlindSpot/Weapons/Build Weapon Laser Sights")]
        public static void BuildAll()
        {
            Material rifleBeamMat = CreateOrUpdateUnlitMaterial(
                RifleBeamMatPath,
                new Color(1.0f, 0.08f, 0.08f, 0.72f),
                transparent: true);
            Material rifleDotMat = CreateOrUpdateUnlitMaterial(
                RifleDotMatPath,
                new Color(1.0f, 0.14f, 0.14f, 1.0f),
                transparent: false);

            Material sidearmBeamMat = CreateOrUpdateUnlitMaterial(
                SidearmBeamMatPath,
                new Color(0.18f, 1.0f, 0.38f, 0.70f),
                transparent: true);
            Material sidearmDotMat = CreateOrUpdateUnlitMaterial(
                SidearmDotMatPath,
                new Color(0.25f, 1.0f, 0.45f, 1.0f),
                transparent: false);

            WireRifleLaser(rifleBeamMat, rifleDotMat);
            WireSidearmLaser(sidearmBeamMat, sidearmDotMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildWeaponLasers] Built sniper and sidearm laser sights successfully.");
        }

        private static void WireRifleLaser(Material beamMat, Material dotMat)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(RiflePrefabPath);
            try
            {
                MountedRifle rifle = root.GetComponent<MountedRifle>();
                if (rifle == null)
                {
                    Debug.LogError("[BuildWeaponLasers] MountedRifle not found on Rifle.prefab!");
                    return;
                }

                WeaponLaserSight sight = CreateOrReplaceLaserRig(
                    root.transform,
                    beamMat,
                    dotMat,
                    new Color(1.0f, 0.12f, 0.12f, 0.85f),
                    new Color(1.0f, 0.12f, 0.12f, 0.65f));

                SerializedObject so = new SerializedObject(sight);
                so.FindProperty("_rifle").objectReferenceValue = rifle;
                so.FindProperty("_sidearm").objectReferenceValue = null;
                so.FindProperty("_requireHeld").boolValue = false;
                so.FindProperty("_hideInDroneMode").boolValue = true;
                so.FindProperty("_emitterVerticalOffset").floatValue = -0.028f;
                so.FindProperty("_beamStartWidth").floatValue = 0.0022f;
                so.FindProperty("_beamEndWidth").floatValue = 0.006f;
                so.FindProperty("_dotSurfaceOffset").floatValue = 0.008f;
                so.FindProperty("_dotBaseDiameter").floatValue = 0.018f;
                so.FindProperty("_dotDistanceScale").floatValue = 0.002f;
                so.FindProperty("_dotMinDiameter").floatValue = 0.02f;
                so.FindProperty("_dotMaxDiameter").floatValue = 0.24f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, RiflePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void WireSidearmLaser(Material beamMat, Material dotMat)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(SidearmPrefabPath);
            try
            {
                SidearmController sidearm = root.GetComponent<SidearmController>();
                if (sidearm == null)
                {
                    Debug.LogError("[BuildWeaponLasers] SidearmController not found on Sidearm.prefab!");
                    return;
                }

                WeaponLaserSight sight = CreateOrReplaceLaserRig(
                    root.transform,
                    beamMat,
                    dotMat,
                    new Color(0.22f, 1.0f, 0.42f, 0.85f),
                    new Color(0.22f, 1.0f, 0.42f, 0.65f));

                SerializedObject so = new SerializedObject(sight);
                so.FindProperty("_rifle").objectReferenceValue = null;
                so.FindProperty("_sidearm").objectReferenceValue = sidearm;
                so.FindProperty("_requireHeld").boolValue = true;
                so.FindProperty("_hideInDroneMode").boolValue = true;
                so.FindProperty("_emitterVerticalOffset").floatValue = -0.018f;
                so.FindProperty("_beamStartWidth").floatValue = 0.002f;
                so.FindProperty("_beamEndWidth").floatValue = 0.004f;
                so.FindProperty("_dotSurfaceOffset").floatValue = 0.006f;
                so.FindProperty("_dotBaseDiameter").floatValue = 0.014f;
                so.FindProperty("_dotDistanceScale").floatValue = 0.0025f;
                so.FindProperty("_dotMinDiameter").floatValue = 0.016f;
                so.FindProperty("_dotMaxDiameter").floatValue = 0.10f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, SidearmPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static WeaponLaserSight CreateOrReplaceLaserRig(
            Transform weaponRoot,
            Material beamMat,
            Material dotMat,
            Color startColor,
            Color endColor)
        {
            Transform existing = weaponRoot.Find(LaserRootName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            GameObject laserRoot = new GameObject(LaserRootName);
            laserRoot.layer = IgnoreRaycastLayer;
            laserRoot.transform.SetParent(weaponRoot, false);
            laserRoot.transform.localPosition = Vector3.zero;
            laserRoot.transform.localRotation = Quaternion.identity;
            laserRoot.transform.localScale = Vector3.one;

            GameObject beamGo = new GameObject("LaserBeam");
            beamGo.layer = IgnoreRaycastLayer;
            beamGo.transform.SetParent(laserRoot.transform, false);
            beamGo.transform.localPosition = Vector3.zero;
            beamGo.transform.localRotation = Quaternion.identity;
            beamGo.transform.localScale = Vector3.one;

            LineRenderer line = beamGo.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.allowOcclusionWhenDynamic = false;
            line.sharedMaterial = beamMat;
            line.startColor = startColor;
            line.endColor = endColor;
            line.enabled = false;

            GameObject dotGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dotGo.name = "LaserDot";
            dotGo.layer = IgnoreRaycastLayer;
            Object.DestroyImmediate(dotGo.GetComponent<Collider>());
            dotGo.transform.SetParent(laserRoot.transform, false);
            dotGo.transform.localPosition = Vector3.zero;
            dotGo.transform.localRotation = Quaternion.identity;
            dotGo.transform.localScale = Vector3.one * 0.02f;

            MeshRenderer dotRenderer = dotGo.GetComponent<MeshRenderer>();
            dotRenderer.sharedMaterial = dotMat;
            dotRenderer.shadowCastingMode = ShadowCastingMode.Off;
            dotRenderer.receiveShadows = false;
            dotRenderer.enabled = false;

            WeaponLaserSight sight = laserRoot.AddComponent<WeaponLaserSight>();
            SerializedObject so = new SerializedObject(sight);
            so.FindProperty("_beam").objectReferenceValue = line;
            so.FindProperty("_dot").objectReferenceValue = dotGo.transform;
            so.FindProperty("_dotRenderer").objectReferenceValue = dotRenderer;
            so.ApplyModifiedPropertiesWithoutUndo();

            return sight;
        }

        private static Material CreateOrUpdateUnlitMaterial(string assetPath, Color color, bool transparent)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                EnsureDirectory(assetPath);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);

            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = -1;
            }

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
