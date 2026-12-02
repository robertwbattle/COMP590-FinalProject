using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using BlindSpot.Shared;

namespace BlindSpot.Jay.World.Editor
{
    /// <summary>WLD-03 scene-only lighting overrides; never applies changes to Town's source prefab.</summary>
    public static class DuskLightingAuthoring
    {
        const string MainScene = "Assets/Scenes/Main.unity";
        const string WorldFolder = "Assets/Jay/World";
        const string LightingRootName = "WLD03_DuskLighting";

        [MenuItem("Blind Spot/Jay/World/Configure Main Dusk Lighting")]
        public static void Configure()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != MainScene || Lightmapping.isRunning)
                throw new InvalidOperationException("Open Main in Edit Mode and wait for any lighting bake to finish first.");
            var anchors = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TowerAnchors>(true)).Single();
            var town = anchors.gameObject;
            var sun = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true))
                .Single(l => l.type == LightType.Directional);
            var shader = Shader.Find("BlindSpot/Jay/DuskSkybox");
            if (!shader) throw new InvalidOperationException("The Jay dusk sky shader is unavailable.");
            EnsureFolder(WorldFolder + "/Materials");
            EnsureFolder(WorldFolder + "/Lighting");
            EnsureFolder(WorldFolder + "/Lighting/Meshes");

            var sky = AssetDatabase.LoadAssetAtPath<Material>(WorldFolder + "/Materials/DuskSkybox.mat");
            if (!sky)
            {
                sky = new Material(shader) { name = "DuskSkybox" };
                AssetDatabase.CreateAsset(sky, WorldFolder + "/Materials/DuskSkybox.mat");
            }
            Undo.RecordObject(sky, "Configure dusk sky");
            sky.shader = shader;
            sky.SetColor("_ZenithColor", new Color(0.12f, 0.18f, 0.32f));
            sky.SetColor("_HorizonColor", new Color(0.66f, 0.43f, 0.36f));
            sky.SetColor("_GroundColor", new Color(0.20f, 0.17f, 0.23f));
            sky.SetColor("_SunColor", new Color(1f, 0.70f, 0.43f));
            sky.SetVector("_SunDirection", -(Quaternion.Euler(9f, 235f, 0f) * Vector3.forward));
            EditorUtility.SetDirty(sky);
            AssetDatabase.SaveAssetIfDirty(sky);

            Undo.RecordObjects(new UnityEngine.Object[] { sun, sun.transform }, "Configure baked dusk sun");
            sun.transform.rotation = Quaternion.Euler(9f, 235f, 0f);
            sun.color = new Color(1f, 0.70f, 0.46f);
            sun.intensity = 1.5f;
            sun.useColorTemperature = false;
            sun.lightmapBakeType = LightmapBakeType.Baked;
            sun.shadows = LightShadows.Soft; // Baked shadows only; this sun has no realtime light/shadow pass.
            sun.bounceIntensity = 1.15f;
            RenderSettings.sun = sun;
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.76f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.31f, 0.29f, 0.36f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0.45f;
            RenderSettings.defaultReflectionResolution = 128;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.53f, 0.44f, 0.47f);
            // Only ~15% fog at 150 m; preserve scope silhouettes and distant target contrast.
            RenderSettings.fogStartDistance = 100f;
            RenderSettings.fogEndDistance = 420f;

            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(WorldFolder + "/Lighting/DuskLighting.lighting");
            if (!settings)
            {
                settings = new LightingSettings { name = "DuskLighting" };
                AssetDatabase.CreateAsset(settings, WorldFolder + "/Lighting/DuskLighting.lighting");
            }
            Undo.RecordObject(settings, "Configure dusk bake settings");
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
            settings.lightmapResolution = 4f;
            settings.lightmapMaxSize = 1024;
            settings.lightmapPadding = 4;
            settings.directionalityMode = LightmapsMode.NonDirectional;
            settings.lightmapCompression = LightmapCompression.NormalQuality;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = 128;
            settings.environmentSampleCount = 128;
            settings.maxBounces = 3;
            settings.lightProbeSampleCountMultiplier = 4f;
            settings.ao = true;
            settings.aoMaxDistance = 1.5f;
            settings.aoExponentIndirect = 0.6f;
            settings.aoExponentDirect = 0f;
            settings.filteringMode = LightingSettings.FilterMode.Advanced;
            settings.denoiserTypeDirect = LightingSettings.DenoiserType.None;
            settings.denoiserTypeIndirect = LightingSettings.DenoiserType.None;
            settings.denoiserTypeAO = LightingSettings.DenoiserType.None;
            Lightmapping.lightingSettings = settings;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);

            foreach (var renderer in town.GetComponentsInChildren<MeshRenderer>(true))
            {
                Undo.RecordObjects(new UnityEngine.Object[] { renderer.gameObject, renderer }, "Enable town lightmaps");
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) | StaticEditorFlags.ContributeGI);
                renderer.receiveGI = ReceiveGI.Lightmaps;
                PrepareLightmapMesh(renderer.GetComponent<MeshFilter>());
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }

            var world = scene.GetRootGameObjects().Single(g => g.name == "World");
            var existing = world.transform.Find(LightingRootName);
            var root = existing ? existing.gameObject : new GameObject(LightingRootName);
            if (!existing)
            {
                Undo.RegisterCreatedObjectUndo(root, "Create dusk light probes");
                root.transform.SetParent(world.transform, false);
            }
            var probes = root.GetComponent<LightProbeGroup>();
            if (!probes) probes = Undo.AddComponent<LightProbeGroup>(root);
            Undo.RecordObject(probes, "Place town and stair light probes");
            Physics.SyncTransforms();
            var positions = new List<Vector3>();
            var occupied = new HashSet<Vector3Int>();
            var townColliders = new HashSet<Collider>(town.GetComponentsInChildren<Collider>(true));
            void Add(Vector3 position)
            {
                if (Physics.CheckSphere(position, 0.2f, ~0, QueryTriggerInteraction.Ignore)) return;
                var key = Vector3Int.RoundToInt(position * 2f);
                if (occupied.Add(key)) positions.Add(root.transform.InverseTransformPoint(position));
            }
            // Two probe heights above every walkable horizontal surface, including covered interiors.
            // RaycastAll avoids placing only roof probes while leaving rooms underneath unlit.
            var bounds = town.GetComponentsInChildren<MeshRenderer>(true)[0].bounds;
            foreach (var r in town.GetComponentsInChildren<MeshRenderer>(true)) bounds.Encapsulate(r.bounds);
            for (float x = bounds.min.x + 3f; x <= bounds.max.x; x += 8f)
            for (float z = bounds.min.z + 3f; z <= bounds.max.z; z += 8f)
            {
                foreach (var hit in Physics.RaycastAll(new Vector3(x, bounds.max.y + 5f, z), Vector3.down,
                             bounds.size.y + 10f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (!townColliders.Contains(hit.collider) || hit.normal.y < 0.9f) continue;
                    Add(hit.point + Vector3.up * 0.8f);
                    Add(hit.point + Vector3.up * 2.5f);
                }
            }
            // Densely sample the real stair treads/landings; no enemy-system dependencies.
            foreach (var r in town.GetComponentsInChildren<MeshRenderer>(true)
                         .Where(r => r.name.StartsWith("Stair") && r.bounds.size.y < 1f))
            {
                var p = r.bounds.center; p.y = r.bounds.max.y;
                Add(p + Vector3.up * 0.8f);
                Add(p + Vector3.up * 2f);
            }
            // The three stair flights are tilted cubes: sample their actual local top face.
            foreach (var flight in town.GetComponentsInChildren<MeshRenderer>(true)
                         .Where(r => r.name.StartsWith("StairFlight")))
            {
                for (int step = 0; step <= 6; step++)
                foreach (float side in new[] { -0.22f, 0.22f })
                {
                    var surface = flight.transform.TransformPoint(new Vector3(side, 0.5f, Mathf.Lerp(-0.45f, 0.45f, step / 6f)));
                    Add(surface + Vector3.up * 0.8f);
                    Add(surface + Vector3.up * 2f);
                }
            }
            foreach (var anchor in new[] { anchors.Nest, anchors.StairBottom, anchors.StairTop, anchors.BackApproach })
            {
                if (!anchor) continue;
                foreach (float x in new[] { -0.7f, 0.7f })
                foreach (float z in new[] { -0.7f, 0.7f })
                {
                    Add(anchor.position + new Vector3(x, 0.8f, z));
                    Add(anchor.position + new Vector3(x, 2.5f, z));
                }
            }
            probes.probePositions = positions.ToArray();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // Imported palette-mapped props share texture UVs across faces. Give the scene its own
        // unwrapped mesh copies so lightmaps have unique UVs without changing teammates' importers.
        static void PrepareLightmapMesh(MeshFilter filter)
        {
            if (!filter || !filter.sharedMesh) return;
            var source = filter.sharedMesh;
            var sourcePath = AssetDatabase.GetAssetPath(source);
            if (!sourcePath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || source.uv2.Length == source.vertexCount)
                return;
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long fileId))
                throw new InvalidOperationException("Could not identify mesh: " + sourcePath);
            var meshPath = WorldFolder + "/Lighting/Meshes/" + guid + "_" + fileId + ".asset";
            var unwrapped = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (!unwrapped)
            {
                unwrapped = UnityEngine.Object.Instantiate(source);
                unwrapped.name = source.name + "_DuskLightmap";
                if (!Unwrapping.GenerateSecondaryUVSet(unwrapped))
                {
                    UnityEngine.Object.DestroyImmediate(unwrapped);
                    throw new InvalidOperationException("Could not generate lightmap UVs for: " + sourcePath);
                }
                AssetDatabase.CreateAsset(unwrapped, meshPath);
                AssetDatabase.SaveAssetIfDirty(unwrapped);
            }
            Undo.RecordObject(filter, "Assign scene lightmap mesh");
            filter.sharedMesh = unwrapped;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var slash = path.LastIndexOf('/');
            var parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
