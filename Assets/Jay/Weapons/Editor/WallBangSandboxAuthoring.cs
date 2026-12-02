using System;
using System.Linq;
using BlindSpot.Shared;
using BlindSpot.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BlindSpot.Jay.Weapons.Editor
{
    public static class WallBangSandboxAuthoring
    {
        public const string Root = "Assets/Jay/Weapons";
        public const string SandboxPath = Root + "/Scenes/WallBangSandbox.unity";
        public const string WoodPath = Root + "/Prefabs/TestWoodPanel.prefab";
        public const string StonePath = Root + "/Prefabs/TestStonePanel.prefab";

        [MenuItem("Blind Spot/Jay/Weapons/Create Wall Bang Sandbox (WPN-04)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Create the sandbox in Edit Mode.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save your current scene changes first.");
            EnsureFolder(Root + "/Scenes");
            EnsureFolder(Root + "/Prefabs");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            CreatePanel(WoodPath, "TestWoodPanel", "Assets/Amit/World/Materials/Mat_Wood.mat", true);
            CreatePanel(StonePath, "TestStonePanel", "Assets/Amit/World/Materials/Mat_Stone.mat", false);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "SandboxFloor";
            floor.transform.position = new Vector3(0f, -0.25f, 16f);
            floor.transform.localScale = new Vector3(48f, 0.5f, 40f);
            floor.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amit/World/Materials/Mat_Road.mat");
            var rifle = ((GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amit/Weapons/Prefabs/Rifle.prefab"), scene)).GetComponent<MountedRifle>();
            rifle.transform.position = new Vector3(0f, 1.1f, 0f);
            var ledge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ledge.name = "RifleLedge";
            ledge.transform.position = new Vector3(0f, 0.8f, 0f);
            ledge.transform.localScale = new Vector3(2f, 0.6f, 1.2f);
            ledge.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Amit/World/Materials/Mat_Stone.mat");
            var lanes = new GameObject("WallBangCases");
            float[] xs = { -12f, -6f, 0f, 6f, 12f };
            string[] names = { "01_OneWood_PASS", "02_TwoWood_PASS", "03_ThreeWood_BLOCK", "04_Stone_BLOCK", "05_Open_PASS" };
            int[] walls = { 1, 2, 3, 1, 0 };
            for (int lane = 0; lane < xs.Length; lane++)
            {
                var group = new GameObject(names[lane]);
                group.transform.SetParent(lanes.transform, false);
                var target = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Shared/Testing/TestTarget.prefab"), scene);
                target.name = "TestTarget";
                target.transform.SetParent(group.transform, false);
                target.transform.position = new Vector3(xs[lane], 0f, 30f);
                var direction = (target.transform.position + Vector3.up * 0.8f - rifle.Muzzle.position).normalized;
                for (int wall = 0; wall < walls[lane]; wall++)
                {
                    string path = lane == 3 ? StonePath : WoodPath;
                    var panel = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
                    panel.name = (lane == 3 ? "Stone_" : "Wood_") + (wall + 1);
                    panel.transform.SetParent(group.transform, false);
                    panel.transform.position = rifle.Muzzle.position + direction * (10f + wall * 4f);
                    panel.transform.rotation = Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.z));
                    panel.transform.localScale = new Vector3(1.8f, 2.6f, 0.3f);
                }
                var label = new GameObject("CaseLabel");
                label.transform.SetParent(group.transform, false);
                label.transform.position = target.transform.position + Vector3.up * 3f;
                label.transform.rotation = Quaternion.LookRotation(label.transform.position - new Vector3(0f, 2f, -5f));
                var text = label.AddComponent<TextMesh>();
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
                text.text = lane == 4 ? "OPEN\nPASS" : lane == 3 ? "STONE\nBLOCK" : (lane + 1) + " WOOD\n" + (lane < 2 ? "PASS" : "BLOCK");
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.fontSize = 48;
                text.characterSize = 0.18f;
                text.color = lane < 2 || lane == 4 ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.35f, 0.25f);
            }
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Amit/Foundation/Prefabs/PlayerRig.prefab"), scene);
            rig.transform.position = new Vector3(0f, 0f, -0.45f);
            var previewCamera = scene.GetRootGameObjects().First(g => g.GetComponent<Camera>());
            previewCamera.name = "SandboxReviewCamera";
            previewCamera.transform.SetPositionAndRotation(new Vector3(0f, 5f, -8f), Quaternion.Euler(7f, 0f, 0f));
            var camera = previewCamera.GetComponent<Camera>();
            camera.fieldOfView = 45f;
            camera.farClipPlane = 200f;
            camera.enabled = false; // The player rig renders in Play Mode; this camera is for Editor review.
            var sun = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>()).First(l => l.type == LightType.Directional);
            sun.transform.rotation = Quaternion.Euler(45f, -25f, 0f);
            sun.shadows = LightShadows.None;
            RenderSettings.ambientLight = new Color(0.65f, 0.65f, 0.65f);
            EditorSceneManager.SaveScene(scene, SandboxPath);
        }

        static void CreatePanel(string path, string name, string materialPath, bool penetrable)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path)) return;
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = name;
            panel.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (penetrable) panel.AddComponent<PenetrableSurface>();
            PrefabUtility.SaveAsPrefabAsset(panel, path);
            UnityEngine.Object.DestroyImmediate(panel);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            var parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
