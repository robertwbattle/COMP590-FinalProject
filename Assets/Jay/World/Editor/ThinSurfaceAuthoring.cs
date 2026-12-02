using System;
using System.Collections.Generic;
using System.Linq;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace BlindSpot.Jay.World.Editor
{
    /// <summary>WLD-02 authoring only. Bullet penetration remains owned by WPN-04.</summary>
    public static class ThinSurfaceAuthoring
    {
        public const string TownPath = "Assets/Amit/World/Prefabs/Town.prefab";
        public const string SandboxPath = "Assets/Jay/World/Scenes/ThinSurfacesSandbox.unity";
        const string Root = "Assets/Jay/World";
        const string MaterialPath = Root + "/Materials/ThinWoodPlanks.mat";
        const string TargetPath = "Assets/Shared/Testing/TestTarget.prefab";

        [MenuItem("Blind Spot/Jay/World/Configure Thin Surfaces (WLD-02)")]
        public static void ConfigureTown()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Configure thin surfaces in Edit Mode.");
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Meshes/ThinWood");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!material)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amit/World/Materials/Mat_Wood.mat");
                material = new Material(source) { name = "ThinWoodPlanks" };
                material.SetTextureScale("_BaseMap", Vector2.one);
                material.SetFloat("_Smoothness", 0.15f);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            AssetDatabase.SaveAssetIfDirty(material);
            var contents = PrefabUtility.LoadPrefabContents(TownPath);
            try
            {
                foreach (var collider in contents.GetComponentsInChildren<Collider>(true))
                {
                    if (!IsThinWood(collider.name)) continue;
                    if (!collider.GetComponent<PenetrableSurface>())
                        collider.gameObject.AddComponent<PenetrableSurface>();
                    // Arcade posts are already thin timber beams; the panels need visible board gaps.
                    if (collider.name.Contains("_Arcade_Post")) continue;
                    var renderer = collider.GetComponent<MeshRenderer>();
                    var filter = collider.GetComponent<MeshFilter>();
                    if (!renderer || !filter || !(collider is BoxCollider))
                        throw new InvalidOperationException("Expected a box panel: " + collider.name);
                    var dimensions = collider.transform.localScale;
                    filter.sharedMesh = GetPlankMesh(dimensions, filter.sharedMesh);
                    renderer.sharedMaterial = material;
                }
                PrefabUtility.SaveAsPrefabAsset(contents, TownPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        [MenuItem("Blind Spot/Jay/World/Create Thin Surfaces Sandbox (WLD-02)")]
        public static void CreateSandbox()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Create the sandbox in Edit Mode.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save your current scene changes before creating the sandbox.");
            EnsureFolder(Root + "/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var town = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TownPath), scene);
            var anchors = town.GetComponent<TowerAnchors>();
            var cases = new GameObject("WallBangCases");
            AddTarget("West_OneWoodWall", new Vector3(-39f, 0f, 44f), cases.transform, scene);
            AddTarget("East_OneWoodWall", new Vector3(39f, 0f, 44f), cases.transform, scene);
            AddTarget("StoneControl_ParapetBlocksShot", new Vector3(-39f, 0f, 20f), cases.transform, scene);
            var camera = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>()).Single();
            camera.transform.SetPositionAndRotation(anchors.Nest.position + Vector3.up * 1.6f, Quaternion.Euler(14f, 0f, 0f));
            camera.fieldOfView = 90f;
            camera.farClipPlane = 250f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.43f, 0.50f, 0.60f);
            var sun = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>()).Single();
            sun.transform.rotation = Quaternion.Euler(50f, 325f, 0f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.None;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.7f, 0.7f, 0.7f);
            RenderSettings.fog = false;
            EditorSceneManager.SaveScene(scene, SandboxPath);
        }

        static bool IsThinWood(string name)
        {
            return name.Contains("_WoodWall_") || name.StartsWith("WoodFence_", StringComparison.Ordinal)
                || name.Contains("_Arcade_Post");
        }

        static Mesh GetPlankMesh(Vector3 size, Mesh source)
        {
            string key = Mathf.RoundToInt(size.x * 1000f) + "x" + Mathf.RoundToInt(size.y * 1000f)
                + "x" + Mathf.RoundToInt(size.z * 1000f);
            string path = Root + "/Meshes/ThinWood/Planks_" + key + ".asset";
            var cached = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (cached) return cached;
            // Use the original primitive cube to retain flat normals and closed board end faces.
            // Existing generated panels are handled by the cache above on repeat authoring runs.
            int rows = Mathf.Max(2, Mathf.CeilToInt(size.y / 0.38f));
            float gap = Mathf.Min(0.025f / size.y, 0.12f / rows);
            var parts = new CombineInstance[rows];
            for (int row = 0; row < rows; row++)
                parts[row] = new CombineInstance
                {
                    mesh = source,
                    transform = Matrix4x4.TRS(new Vector3(0f, (row + 0.5f) / rows - 0.5f, 0f),
                        Quaternion.identity, new Vector3(1f, 1f / rows - gap, 1f))
                };
            var result = new Mesh { name = "ThinWoodPlanks_" + key };
            result.CombineMeshes(parts, true, true);
            var uv = result.uv;
            float width = Mathf.Max(size.x, size.z);
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(uv[i].x * width / 2f, uv[i].y * 0.6f);
            result.uv = uv;
            if (!Unwrapping.GenerateSecondaryUVSet(result))
            {
                UnityEngine.Object.DestroyImmediate(result);
                throw new InvalidOperationException("Could not unwrap planks: " + key);
            }
            result.RecalculateBounds();
            AssetDatabase.CreateAsset(result, path);
            AssetDatabase.SaveAssetIfDirty(result);
            return result;
        }

        static void AddTarget(string name, Vector3 position, Transform parent, Scene scene)
        {
            var target = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TargetPath), scene);
            target.name = name;
            target.transform.SetParent(parent, false);
            target.transform.position = position;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
