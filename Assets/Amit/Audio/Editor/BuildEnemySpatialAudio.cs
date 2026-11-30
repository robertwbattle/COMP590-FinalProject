using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace BlindSpot.Audio.Editor
{
    /// <summary>
    /// Builds AUD-01 assets:
    /// - Configures mono import settings for TinyWorlds footsteps and HaelDB voice barks
    /// - Builds Assets/Amit/Audio/Prefabs/EnemyAudio.prefab with 8 pooled Meta XR Audio HRTF emitters
    /// - Nests EnemyAudio.prefab inside Assets/Amit/Audio/Prefabs/Presence.prefab
    /// - Builds Assets/Amit/Audio/Scenes/EnemyAudioSandbox.unity with Town, Presence, PlayerRig, Drone,
    ///   a walking street TestTarget, and a climbing rear-stairwell TestTarget (IsOnStairs = true).
    /// </summary>
    public static class BuildEnemySpatialAudio
    {
        private const string AudioRoot = "Assets/Amit/Audio";
        private const string MixerPath = AudioRoot + "/Mixers/BlindSpotMixer.mixer";
        private const string EnemyAudioPrefabPath = AudioRoot + "/Prefabs/EnemyAudio.prefab";
        private const string PresencePrefabPath = AudioRoot + "/Prefabs/Presence.prefab";
        private const string SandboxScenePath = AudioRoot + "/Scenes/EnemyAudioSandbox.unity";

        private const string KenneyDir = AudioRoot + "/ThirdParty/Kenney_RPGSoundEffects";
        private const string TinyWorldsDir = AudioRoot + "/ThirdParty/TinyWorlds_DifferentSteps";
        private const string HaelDbDir = AudioRoot + "/ThirdParty/HaelDB_MaleVocals";

        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";

        [MenuItem("BlindSpot/Audio/Build Enemy Spatial Audio (AUD-01)")]
        public static void BuildAll()
        {
            ConfigureMonoAudioImporters();

            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                throw new System.InvalidOperationException($"[BuildEnemySpatialAudio] Missing BlindSpotMixer at {MixerPath}. Run AUD-04 builder first.");
            }

            AudioMixerGroup enemiesGroup = FindExactGroup(mixer, "Enemies");
            if (enemiesGroup == null)
            {
                throw new System.InvalidOperationException("[BuildEnemySpatialAudio] Missing 'Enemies' group in BlindSpotMixer.");
            }

            GameObject enemyAudioPrefab = BuildEnemyAudioPrefab(enemiesGroup);
            AttachEnemyAudioToPresencePrefab(enemyAudioPrefab);
            BuildEnemyAudioSandbox();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildEnemySpatialAudio] Built EnemyAudio.prefab, updated Presence.prefab, and created EnemyAudioSandbox.unity cleanly.");
        }

        private static void ConfigureMonoAudioImporters()
        {
            string[] tinyWorldsClips = { "stone01.ogg", "gravel.ogg", "wood01.ogg", "wood02.ogg", "wood03.ogg" };
            for (int i = 0; i < tinyWorldsClips.Length; i++)
            {
                ConfigureMonoClip($"{TinyWorldsDir}/{tinyWorldsClips[i]}");
            }

            string[] haelDbClips = { "3grunt1.wav", "3grunt2.wav", "3grunt3.wav", "3grunt4.wav", "3grunt5.wav", "1yell1.wav", "2yell1.wav" };
            for (int i = 0; i < haelDbClips.Length; i++)
            {
                ConfigureMonoClip($"{HaelDbDir}/{haelDbClips[i]}");
            }
        }

        private static void ConfigureMonoClip(string assetPath)
        {
            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[BuildEnemySpatialAudio] AudioImporter not found for {assetPath}");
                return;
            }

            bool dirty = false;
            if (!importer.forceToMono)
            {
                importer.forceToMono = true;
                dirty = true;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings = settings;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static GameObject BuildEnemyAudioPrefab(AudioMixerGroup enemiesGroup)
        {
            GameObject root = new GameObject("EnemyAudio");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            EnemyAudioManager manager = root.AddComponent<EnemyAudioManager>();

            List<EnemyAudioEmitter> pool = new List<EnemyAudioEmitter>(EnemyAudioManager.HardMaxVoices);
            for (int i = 0; i < EnemyAudioManager.HardMaxVoices; i++)
            {
                GameObject voiceGo = new GameObject($"EnemyVoice_{i:D2}");
                voiceGo.transform.SetParent(root.transform, false);

                EnemyAudioEmitter emitter = voiceGo.AddComponent<EnemyAudioEmitter>();
                emitter.Configure(enemiesGroup, minDistance: 3.5f, maxDistance: 48f);

                SerializedObject emitterSo = new SerializedObject(emitter);
                emitterSo.FindProperty("audioSource").objectReferenceValue = voiceGo.GetComponent<AudioSource>();
                emitterSo.FindProperty("metaAudioSource").objectReferenceValue = voiceGo.GetComponent<MetaXRAudioSource>();
                emitterSo.FindProperty("stairEchoFilter").objectReferenceValue = voiceGo.GetComponent<AudioEchoFilter>();
                emitterSo.ApplyModifiedPropertiesWithoutUndo();

                voiceGo.SetActive(false);
                pool.Add(emitter);
            }

            AudioClip[] groundSteps = CombineClips(
                LoadClips(KenneyDir, "footstep00.ogg", "footstep01.ogg", "footstep02.ogg", "footstep03.ogg"),
                LoadClips(TinyWorldsDir, "stone01.ogg", "gravel.ogg"));
            AudioClip[] stairSteps = LoadClips(TinyWorldsDir, "wood01.ogg", "wood02.ogg", "wood03.ogg");
            AudioClip[] stairCreaks = LoadClips(KenneyDir, "creak1.ogg", "creak2.ogg", "creak3.ogg");
            AudioClip[] voiceBarks = LoadClips(HaelDbDir, "3grunt1.wav", "3grunt2.wav", "3grunt3.wav", "3grunt4.wav", "3grunt5.wav", "1yell1.wav", "2yell1.wav");

            SerializedObject so = new SerializedObject(manager);
            so.FindProperty("enemiesGroup").objectReferenceValue = enemiesGroup;
            so.FindProperty("maxSimultaneousVoices").intValue = EnemyAudioManager.HardMaxVoices;

            SerializedProperty poolProp = so.FindProperty("voicePool");
            poolProp.arraySize = pool.Count;
            for (int i = 0; i < pool.Count; i++)
            {
                poolProp.GetArrayElementAtIndex(i).objectReferenceValue = pool[i];
            }

            WriteClipArray(so.FindProperty("groundFootstepClips"), groundSteps);
            WriteClipArray(so.FindProperty("stairFootstepClips"), stairSteps);
            WriteClipArray(so.FindProperty("stairCreakClips"), stairCreaks);
            WriteClipArray(so.FindProperty("voiceBarkClips"), voiceBarks);

            so.FindProperty("groundStrideMeters").floatValue = 1.15f;
            so.FindProperty("stairStrideMeters").floatValue = 0.72f;
            so.FindProperty("minStepSpeed").floatValue = 0.15f;
            so.FindProperty("groundFootstepVolume").floatValue = 0.92f;
            so.FindProperty("stairFootstepVolume").floatValue = 1.0f;
            so.FindProperty("stairCreakVolume").floatValue = 0.65f;
            so.FindProperty("minBarkIntervalSeconds").floatValue = 5f;
            so.FindProperty("maxBarkIntervalSeconds").floatValue = 12f;
            so.FindProperty("barkMaxDistanceMeters").floatValue = 30f;
            so.FindProperty("voiceBarkVolume").floatValue = 0.85f;
            so.FindProperty("emitterMinDistance").floatValue = 3.5f;
            so.FindProperty("emitterMaxDistance").floatValue = 48f;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, EnemyAudioPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void AttachEnemyAudioToPresencePrefab(GameObject enemyAudioPrefab)
        {
            GameObject presenceRoot = PrefabUtility.LoadPrefabContents(PresencePrefabPath);
            try
            {
                presenceRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                presenceRoot.transform.localScale = Vector3.one;

                // Remove any previous EnemyAudio child so re-running is idempotent
                for (int i = presenceRoot.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = presenceRoot.transform.GetChild(i);
                    if (child.name == "EnemyAudio" || child.GetComponent<EnemyAudioManager>() != null)
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(enemyAudioPrefab, presenceRoot.transform);
                instance.name = "EnemyAudio";
                instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                instance.transform.localScale = Vector3.one;

                PrefabUtility.SaveAsPrefabAsset(presenceRoot, PresencePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(presenceRoot);
            }
        }

        private static void BuildEnemyAudioSandbox()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.0f;
            dirLight.color = new Color(1.0f, 0.74f, 0.50f);
            lightGo.transform.rotation = Quaternion.Euler(22f, -35f, 0f);

            GameObject townPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            TowerAnchors anchors = null;
            if (townPrefab != null)
            {
                GameObject townInstance = (GameObject)PrefabUtility.InstantiatePrefab(townPrefab, scene);
                townInstance.name = "Town";
                townInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                anchors = townInstance.GetComponent<TowerAnchors>();
            }

            GameObject presencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PresencePrefabPath);
            if (presencePrefab != null)
            {
                GameObject presenceInstance = (GameObject)PrefabUtility.InstantiatePrefab(presencePrefab, scene);
                presenceInstance.name = "Presence";
                presenceInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            if (rigPrefab != null && anchors != null && anchors.Nest != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
                rig.name = "PlayerRig";
                rig.transform.SetPositionAndRotation(anchors.Nest.position, anchors.Nest.rotation);
            }

            GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            if (dronePrefab != null)
            {
                GameObject drone = (GameObject)PrefabUtility.InstantiatePrefab(dronePrefab, scene);
                drone.name = "Drone";
                if (anchors != null && anchors.DroneLaunch != null)
                {
                    drone.transform.SetPositionAndRotation(anchors.DroneLaunch.position, anchors.DroneLaunch.rotation);
                }
            }

            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            if (targetPrefab != null)
            {
                // 1. Street walker patrolling laterally ~22 m in front of the tower
                GameObject streetWalker = (GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene);
                streetWalker.name = "TestTarget_StreetWalker";
                streetWalker.transform.SetPositionAndRotation(new Vector3(0f, 0f, 22f), Quaternion.Euler(0f, 180f, 0f));
                ConfigurePatrollingTarget(streetWalker, enablePatrol: true, distance: 12f, speed: 2.2f, axis: Vector3.right, isOnStairs: false);

                // 2. Rear stairwell climber behind the player at the rifle (IsOnStairs = true)
                Vector3 stairPos = anchors != null && anchors.StairBottom != null && anchors.StairTop != null
                    ? Vector3.Lerp(anchors.StairBottom.position, anchors.StairTop.position, 0.55f)
                    : new Vector3(0f, 8f, -2.5f);
                Vector3 stairAxis = anchors != null && anchors.StairBottom != null && anchors.StairTop != null
                    ? (anchors.StairTop.position - anchors.StairBottom.position).normalized
                    : Vector3.up;

                GameObject stairWalker = (GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene);
                stairWalker.name = "TestTarget_StairWalker";
                stairWalker.transform.SetPositionAndRotation(stairPos, Quaternion.identity);
                ConfigurePatrollingTarget(stairWalker, enablePatrol: true, distance: 4.5f, speed: 1.4f, axis: stairAxis, isOnStairs: true);
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static void ConfigurePatrollingTarget(
            GameObject targetGo,
            bool enablePatrol,
            float distance,
            float speed,
            Vector3 axis,
            bool isOnStairs)
        {
            TestTarget target = targetGo.GetComponent<TestTarget>();
            if (target == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(target);
            so.FindProperty("enablePatrol").boolValue = enablePatrol;
            so.FindProperty("patrolDistance").floatValue = distance;
            so.FindProperty("patrolSpeed").floatValue = speed;
            so.FindProperty("patrolAxis").vector3Value = axis;
            so.FindProperty("isOnStairs").boolValue = isOnStairs;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WriteClipArray(SerializedProperty prop, AudioClip[] clips)
        {
            prop.arraySize = clips != null ? clips.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            }
        }

        private static AudioClip[] LoadClips(string dir, params string[] filenames)
        {
            List<AudioClip> list = new List<AudioClip>(filenames.Length);
            for (int i = 0; i < filenames.Length; i++)
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{dir}/{filenames[i]}");
                if (clip != null)
                {
                    list.Add(clip);
                }
            }
            return list.ToArray();
        }

        private static AudioClip[] CombineClips(AudioClip[] first, AudioClip[] second)
        {
            List<AudioClip> list = new List<AudioClip>();
            if (first != null) list.AddRange(first);
            if (second != null) list.AddRange(second);
            return list.ToArray();
        }

        private static AudioMixerGroup FindExactGroup(AudioMixer mixer, string name)
        {
            AudioMixerGroup[] groups = mixer.FindMatchingGroups(name);
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] != null && groups[i].name == name)
                {
                    return groups[i];
                }
            }
            return groups.Length > 0 ? groups[0] : null;
        }
    }
}
