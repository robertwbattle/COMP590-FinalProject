using System;
using System.Collections.Generic;
using System.Reflection;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace BlindSpot.Audio.Editor
{
    /// <summary>
    /// Builds AUD-04 assets:
    /// - Configures audio clip import settings (mono for 3D emitters, stereo/2D for wind bed)
    /// - Generates Assets/Amit/Audio/Mixers/BlindSpotMixer.mixer with Ambience, Enemies, Weapons, Drone, UI, Heartbeat
    /// - Generates Assets/Amit/Audio/Prefabs/TownAmbience.prefab
    /// - Generates Assets/Amit/Audio/Prefabs/Presence.prefab (root at world origin, identity rotation)
    /// - Generates Assets/Amit/Audio/Scenes/AmbienceSandbox.unity with Town, Presence, PlayerRig, and 30 m TestTarget footsteps
    /// </summary>
    public static class BuildPresenceAmbience
    {
        private const string AudioRoot = "Assets/Amit/Audio";
        private const string MixerPath = AudioRoot + "/Mixers/BlindSpotMixer.mixer";
        private const string TownAmbiencePrefabPath = AudioRoot + "/Prefabs/TownAmbience.prefab";
        private const string PresencePrefabPath = AudioRoot + "/Prefabs/Presence.prefab";
        private const string SandboxScenePath = AudioRoot + "/Scenes/AmbienceSandbox.unity";

        private const string WindClipPath = AudioRoot + "/ThirdParty/SketchMan3_WindWhoosh/wind_whoosh_loop.ogg";
        private const string CrowClipPath = AudioRoot + "/ThirdParty/ZeroIsNotNull_CrowCaw/crow_caw.wav";
        private const string KenneyDir = AudioRoot + "/ThirdParty/Kenney_RPGSoundEffects";

        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";
        private const string TestTargetPrefabPath = "Assets/Shared/Testing/TestTarget.prefab";

        private static readonly (string Name, float VolumeDb)[] MixerGroupSpecs =
        {
            ("Ambience", -12f),
            ("Enemies", 0f),
            ("Weapons", 0f),
            ("Drone", -2f),
            ("UI", -2f),
            ("Heartbeat", -1f)
        };

        [MenuItem("BlindSpot/Audio/Build Presence, Mixer, and Ambience Sandbox")]
        public static void BuildAll()
        {
            EnsureFolder(AudioRoot, "Mixers");
            EnsureFolder(AudioRoot, "Prefabs");
            EnsureFolder(AudioRoot, "Scenes");

            ConfigureAudioClipImporters();
            AudioMixer mixer = CreateOrUpdateAudioMixer();
            GameObject townAmbiencePrefab = BuildTownAmbiencePrefab(mixer);
            GameObject presencePrefab = BuildPresencePrefab(mixer, townAmbiencePrefab);
            BuildAmbienceSandbox(mixer, presencePrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildPresenceAmbience] Built BlindSpotMixer.mixer, TownAmbience.prefab, Presence.prefab, and AmbienceSandbox.unity cleanly.");
        }

        private static void ConfigureAudioClipImporters()
        {
            ConfigureImporter(WindClipPath, forceToMono: false, loadType: AudioClipLoadType.Streaming);
            ConfigureImporter(CrowClipPath, forceToMono: true, loadType: AudioClipLoadType.DecompressOnLoad);

            string[] monoKenneyClips =
            {
                "cloth1.ogg", "cloth2.ogg", "cloth3.ogg", "cloth4.ogg",
                "creak1.ogg", "creak2.ogg", "creak3.ogg",
                "footstep00.ogg", "footstep01.ogg", "footstep02.ogg", "footstep03.ogg"
            };

            for (int i = 0; i < monoKenneyClips.Length; i++)
            {
                ConfigureImporter($"{KenneyDir}/{monoKenneyClips[i]}", forceToMono: true, loadType: AudioClipLoadType.DecompressOnLoad);
            }
        }

        private static void ConfigureImporter(string assetPath, bool forceToMono, AudioClipLoadType loadType)
        {
            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[BuildPresenceAmbience] AudioImporter not found for {assetPath}");
                return;
            }

            bool dirty = false;
            if (importer.forceToMono != forceToMono)
            {
                importer.forceToMono = forceToMono;
                dirty = true;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType != loadType)
            {
                settings.loadType = loadType;
                importer.defaultSampleSettings = settings;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static AudioMixer CreateOrUpdateAudioMixer()
        {
            Assembly editorAsm = typeof(UnityEditor.Editor).Assembly;
            Type controllerType = editorAsm.GetType("UnityEditor.Audio.AudioMixerController");
            Type groupType = editorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");
            Type snapshotType = editorAsm.GetType("UnityEditor.Audio.AudioMixerSnapshotController");

            if (controllerType == null || groupType == null || snapshotType == null)
            {
                throw new InvalidOperationException("[BuildPresenceAmbience] Could not locate UnityEditor.Audio.AudioMixerController reflection types.");
            }

            AudioMixer existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(MixerPath);
            }

            MethodInfo createAtPath = controllerType.GetMethod("CreateMixerControllerAtPath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (createAtPath == null)
            {
                throw new InvalidOperationException("[BuildPresenceAmbience] AudioMixerController.CreateMixerControllerAtPath not found.");
            }

            object controllerObj = createAtPath.Invoke(null, new object[] { MixerPath });
            AudioMixer mixer = controllerObj as AudioMixer;
            if (mixer == null)
            {
                throw new InvalidOperationException($"[BuildPresenceAmbience] Failed to create AudioMixer at {MixerPath}.");
            }

            PropertyInfo masterGroupProp = controllerType.GetProperty("masterGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            PropertyInfo startSnapshotProp = controllerType.GetProperty("startSnapshot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo createNewGroup = controllerType.GetMethod("CreateNewGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(bool) }, null);
            MethodInfo addChildToParent = controllerType.GetMethod("AddChildToParent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo setVolume = groupType.GetMethod("SetValueForVolume", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo getVolumeGuid = groupType.GetMethod("GetGUIDForVolume", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            object masterGroup = masterGroupProp.GetValue(controllerObj);
            object startSnapshot = startSnapshotProp.GetValue(controllerObj);

            List<(object GroupObj, string ExposedName)> groupsToExpose = new List<(object, string)>(MixerGroupSpecs.Length);

            for (int i = 0; i < MixerGroupSpecs.Length; i++)
            {
                var (groupName, volumeDb) = MixerGroupSpecs[i];
                object childGroup = createNewGroup.Invoke(controllerObj, new object[] { groupName, false });
                addChildToParent.Invoke(controllerObj, new[] { childGroup, masterGroup });

                if (setVolume != null && startSnapshot != null)
                {
                    setVolume.Invoke(childGroup, new[] { controllerObj, startSnapshot, volumeDb });
                }

                groupsToExpose.Add((childGroup, $"{groupName}Volume"));
            }

            ExposeVolumeParameters(editorAsm, controllerType, controllerObj, getVolumeGuid, groupsToExpose);

            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();

            AudioMixer reloaded = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            for (int i = 0; i < MixerGroupSpecs.Length; i++)
            {
                string paramName = $"{MixerGroupSpecs[i].Name}Volume";
                if (!reloaded.GetFloat(paramName, out float actualDb))
                {
                    throw new InvalidOperationException(
                        $"[BuildPresenceAmbience] Failed to verify exposed parameter '{paramName}' on {MixerPath}.");
                }

                Debug.Log($"[BuildPresenceAmbience] Verified exposed mixer parameter {paramName} = {actualDb:F1} dB.");
            }

            return reloaded;
        }

        private static void ExposeVolumeParameters(
            Assembly editorAsm,
            Type controllerType,
            object controllerObj,
            MethodInfo getVolumeGuid,
            List<(object GroupObj, string ExposedName)> groupsToExpose)
        {
            if (getVolumeGuid == null)
            {
                throw new InvalidOperationException("[BuildPresenceAmbience] AudioMixerGroupController.GetGUIDForVolume not found.");
            }

            Type exposedParamType = editorAsm.GetType("UnityEditor.Audio.ExposedAudioParameter");
            PropertyInfo exposedParamsProp = controllerType.GetProperty("exposedParameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (exposedParamType == null || exposedParamsProp == null)
            {
                throw new InvalidOperationException("[BuildPresenceAmbience] Could not locate ExposedAudioParameter or AudioMixerController.exposedParameters.");
            }

            FieldInfo guidField = exposedParamType.GetField("guid", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo nameField = exposedParamType.GetField("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (guidField == null || nameField == null)
            {
                throw new InvalidOperationException("[BuildPresenceAmbience] ExposedAudioParameter does not expose expected guid/name fields.");
            }

            Array exposedArray = Array.CreateInstance(exposedParamType, groupsToExpose.Count);
            for (int i = 0; i < groupsToExpose.Count; i++)
            {
                object guidObj = getVolumeGuid.Invoke(groupsToExpose[i].GroupObj, null);
                object paramStruct = Activator.CreateInstance(exposedParamType);
                guidField.SetValue(paramStruct, guidObj);
                nameField.SetValue(paramStruct, groupsToExpose[i].ExposedName);
                exposedArray.SetValue(paramStruct, i);
            }

            exposedParamsProp.SetValue(controllerObj, exposedArray);

            MethodInfo onChanged = controllerType.GetMethod("OnChangedExposedParameter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            onChanged?.Invoke(controllerObj, null);
        }

        private static GameObject BuildTownAmbiencePrefab(AudioMixer mixer)
        {
            AudioMixerGroup ambienceGroup = FindExactGroup(mixer, "Ambience");
            AudioClip windClip = AssetDatabase.LoadAssetAtPath<AudioClip>(WindClipPath);
            AudioClip crowClip = AssetDatabase.LoadAssetAtPath<AudioClip>(CrowClipPath);
            AudioClip[] flagClips = LoadClips(KenneyDir, "cloth1.ogg", "cloth2.ogg", "cloth3.ogg", "cloth4.ogg");
            AudioClip[] shutterClips = LoadClips(KenneyDir, "creak1.ogg", "creak2.ogg", "creak3.ogg");

            GameObject root = new GameObject("TownAmbience");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            TownAmbience townAmbience = root.AddComponent<TownAmbience>();

            // 2D dusk wind / distant town bed (quiet so footsteps cut through clearly)
            GameObject windGo = new GameObject("AmbienceBed_2D_DuskWind");
            windGo.transform.SetParent(root.transform, false);
            AudioSource windSource = windGo.AddComponent<AudioSource>();
            windSource.clip = windClip;
            windSource.outputAudioMixerGroup = ambienceGroup;
            windSource.playOnAwake = true;
            windSource.loop = true;
            windSource.spatialBlend = 0f;
            windSource.spatialize = false;
            windSource.volume = 0.22f;
            windSource.priority = 200;

            // 3D emitters positioned around Town.prefab (Nest is at (0, 15, 3.8), eye at (0, 16.6, 3.8))
            List<AmbientEmitter> emitters = new List<AmbientEmitter>
            {
                // 1. Flag near the front-left corner of the clock tower (~5.6 m from nest)
                CreateSpatialEmitter(
                    root.transform,
                    "Emitter_TowerFlag",
                    new Vector3(-5.4f, 17.8f, 4.4f),
                    ambienceGroup,
                    flagClips,
                    minInterval: 1.8f,
                    maxInterval: 4.0f,
                    initialDelayMax: 1.5f,
                    baseVolume: 0.28f,
                    minDistance: 2.0f,
                    maxDistance: 28.0f),

                // 2. Dusk crows perched on the east stone roof front-right (~29 m from nest)
                CreateSpatialEmitter(
                    root.transform,
                    "Emitter_DuskBirds",
                    new Vector3(21.0f, 12.5f, 24.0f),
                    ambienceGroup,
                    crowClip != null ? new[] { crowClip } : Array.Empty<AudioClip>(),
                    minInterval: 7.0f,
                    maxInterval: 14.0f,
                    initialDelayMax: 4.0f,
                    baseVolume: 0.26f,
                    minDistance: 4.0f,
                    maxDistance: 65.0f),

                // 3. Loose wooden shutter on front-left building StoneBlock_IW1 (~22 m from nest)
                CreateSpatialEmitter(
                    root.transform,
                    "Emitter_LooseShutter_West",
                    new Vector3(-14.0f, 6.0f, 18.0f),
                    ambienceGroup,
                    shutterClips,
                    minInterval: 4.5f,
                    maxInterval: 10.0f,
                    initialDelayMax: 2.5f,
                    baseVolume: 0.28f,
                    minDistance: 3.0f,
                    maxDistance: 50.0f),

                // 4. Loose shutter behind-right of tower (~24 m from nest) for rear 3D localization
                CreateSpatialEmitter(
                    root.transform,
                    "Emitter_LooseShutter_RearEast",
                    new Vector3(15.0f, 5.5f, -14.0f),
                    ambienceGroup,
                    shutterClips,
                    minInterval: 6.0f,
                    maxInterval: 13.0f,
                    initialDelayMax: 3.5f,
                    baseVolume: 0.24f,
                    minDistance: 3.0f,
                    maxDistance: 50.0f)
            };

            SerializedObject so = new SerializedObject(townAmbience);
            so.FindProperty("windBedSource").objectReferenceValue = windSource;
            SerializedProperty emittersProp = so.FindProperty("emitters");
            emittersProp.arraySize = emitters.Count;
            for (int i = 0; i < emitters.Count; i++)
            {
                emittersProp.GetArrayElementAtIndex(i).objectReferenceValue = emitters[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, TownAmbiencePrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static AmbientEmitter CreateSpatialEmitter(
            Transform parent,
            string emitterName,
            Vector3 worldPos,
            AudioMixerGroup mixerGroup,
            AudioClip[] clips,
            float minInterval,
            float maxInterval,
            float initialDelayMax,
            float baseVolume,
            float minDistance,
            float maxDistance)
        {
            GameObject go = new GameObject(emitterName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = worldPos;

            AudioSource src = go.AddComponent<AudioSource>();
            src.outputAudioMixerGroup = mixerGroup;
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            src.spatialize = true;
            src.spatializePostEffects = false;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.volume = 1f;
            src.priority = 180;
            if (clips != null && clips.Length > 0)
            {
                src.clip = clips[0];
            }

            MetaXRAudioSource meta = go.AddComponent<MetaXRAudioSource>();
            meta.EnableSpatialization = true;

            AmbientEmitter emitter = go.AddComponent<AmbientEmitter>();
            SerializedObject so = new SerializedObject(emitter);
            so.FindProperty("playbackMode").enumValueIndex = (int)AmbientPlaybackMode.IntermittentOneShot;
            SerializedProperty clipsProp = so.FindProperty("clips");
            clipsProp.arraySize = clips != null ? clips.Length : 0;
            for (int i = 0; i < clipsProp.arraySize; i++)
            {
                clipsProp.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            }
            so.FindProperty("minIntervalSeconds").floatValue = minInterval;
            so.FindProperty("maxIntervalSeconds").floatValue = maxInterval;
            so.FindProperty("initialDelayMaxSeconds").floatValue = initialDelayMax;
            so.FindProperty("baseVolume").floatValue = baseVolume;
            so.FindProperty("volumeJitter").floatValue = 0.05f;
            so.FindProperty("basePitch").floatValue = 1f;
            so.FindProperty("pitchJitter").floatValue = 0.08f;
            so.ApplyModifiedPropertiesWithoutUndo();

            return emitter;
        }

        private static GameObject BuildPresencePrefab(AudioMixer mixer, GameObject townAmbiencePrefab)
        {
            GameObject root = new GameObject("Presence");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            PresenceRoot presenceRoot = root.AddComponent<PresenceRoot>();
            SerializedObject so = new SerializedObject(presenceRoot);
            so.FindProperty("audioMixer").objectReferenceValue = mixer;
            so.FindProperty("ambienceGroup").objectReferenceValue = FindExactGroup(mixer, "Ambience");
            so.FindProperty("enemiesGroup").objectReferenceValue = FindExactGroup(mixer, "Enemies");
            so.FindProperty("weaponsGroup").objectReferenceValue = FindExactGroup(mixer, "Weapons");
            so.FindProperty("droneGroup").objectReferenceValue = FindExactGroup(mixer, "Drone");
            so.FindProperty("uiGroup").objectReferenceValue = FindExactGroup(mixer, "UI");
            so.FindProperty("heartbeatGroup").objectReferenceValue = FindExactGroup(mixer, "Heartbeat");
            so.ApplyModifiedPropertiesWithoutUndo();

            if (townAmbiencePrefab != null)
            {
                GameObject ambienceInstance = (GameObject)PrefabUtility.InstantiatePrefab(townAmbiencePrefab, root.transform);
                ambienceInstance.name = "TownAmbience";
                ambienceInstance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PresencePrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildAmbienceSandbox(AudioMixer mixer, GameObject presencePrefab)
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

            if (presencePrefab != null)
            {
                GameObject presenceInstance = (GameObject)PrefabUtility.InstantiatePrefab(presencePrefab, scene);
                presenceInstance.name = "Presence";
                presenceInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            Vector3 nestEye = new Vector3(0f, 16.6f, 3.8f);
            if (rigPrefab != null && anchors != null && anchors.Nest != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
                rig.name = "PlayerRig";
                rig.transform.SetPositionAndRotation(anchors.Nest.position, anchors.Nest.rotation);
                nestEye = anchors.Nest.position + new Vector3(0f, 1.6f, 0f);
            }

            // Place a TestTarget at 30 m 3D distance from the Nest eye down Center Avenue
            // Horizontal distance = sqrt(30^2 - 16.6^2) = ~25.0 m => Z = 3.8 + 25.0 = 28.8 m
            GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPrefabPath);
            if (targetPrefab != null)
            {
                float dy = nestEye.y;
                float horizontal = Mathf.Sqrt(Mathf.Max(1f, 30f * 30f - dy * dy));
                Vector3 targetPos = new Vector3(0f, 0f, nestEye.z + horizontal);

                GameObject target = (GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene);
                target.name = "TestTarget_Footstep30m";
                target.transform.SetPositionAndRotation(targetPos, Quaternion.Euler(0f, 180f, 0f));

                AudioSource stepSource = target.AddComponent<AudioSource>();
                stepSource.outputAudioMixerGroup = FindExactGroup(mixer, "Enemies");
                stepSource.playOnAwake = false;
                stepSource.loop = false;
                stepSource.spatialBlend = 1f;
                stepSource.spatialize = true;
                stepSource.rolloffMode = AudioRolloffMode.Logarithmic;
                stepSource.minDistance = 2.5f;
                stepSource.maxDistance = 45.0f;
                stepSource.volume = 1f;

                MetaXRAudioSource meta = target.AddComponent<MetaXRAudioSource>();
                meta.EnableSpatialization = true;

                TestFootstepBeacon beacon = target.AddComponent<TestFootstepBeacon>();
                AudioClip[] stepClips = LoadClips(KenneyDir, "footstep00.ogg", "footstep01.ogg", "footstep02.ogg", "footstep03.ogg");
                SerializedObject beaconSo = new SerializedObject(beacon);
                SerializedProperty clipsProp = beaconSo.FindProperty("footstepClips");
                clipsProp.arraySize = stepClips.Length;
                for (int i = 0; i < stepClips.Length; i++)
                {
                    clipsProp.GetArrayElementAtIndex(i).objectReferenceValue = stepClips[i];
                }
                beaconSo.FindProperty("stepIntervalSeconds").floatValue = 0.55f;
                beaconSo.FindProperty("stepVolume").floatValue = 0.95f;
                beaconSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static AudioMixerGroup FindExactGroup(AudioMixer mixer, string name)
        {
            if (mixer == null)
            {
                return null;
            }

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

        private static void EnsureFolder(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }
}
