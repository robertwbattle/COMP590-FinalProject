using BlindSpot.Shared;
using Oculus.Interaction;
using Oculus.Interaction.Editor.QuickActions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace BlindSpot.GameFlow.Editor
{
    [CustomEditor(typeof(RunFlowController))]
    public class RunFlowControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            RunFlowController controller = (RunFlowController)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Runtime State", controller.CurrentState.ToString());
            EditorGUILayout.LabelField("Last Run Score / Wave",
                $"{controller.LastRunResult.Score} / Wave {controller.LastRunResult.WaveReached}");

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Start Run"))
                {
                    controller.StartRun();
                }
            }
        }
    }

    public static class BuildGameFlowPrefab
    {
        private const string ConfigDir = "Assets/Amit/GameFlow/Config";
        private const string PrefabsDir = "Assets/Amit/GameFlow/Prefabs";
        private const string ScenesDir = "Assets/Amit/GameFlow/Scenes";
        private const string UiDir = "Assets/Amit/GameFlow/UI";
        private const string UiFontsDir = UiDir + "/Fonts";
        private const string UiPrefabsDir = UiDir + "/Prefabs";
        private const string UiResourcesDir = UiDir + "/Resources";
        private const string UiAudioDir = UiDir + "/Audio";

        private const string ScoreTablePath = ConfigDir + "/ScoreTable.asset";
        private const string PrefabPath = PrefabsDir + "/GameFlow.prefab";
        private const string RunScreensPrefabPath = UiPrefabsDir + "/RunScreens.prefab";
        private const string GameHudPrefabPath = UiPrefabsDir + "/GameHud.prefab";
        private const string WaveCueClipPath = UiAudioDir + "/wave_cue.ogg";
        private const string TmpSettingsPath = UiResourcesDir + "/TMP Settings.asset";
        private const string SandboxScenePath = ScenesDir + "/GameFlowSandbox.unity";
        private const string PlayerRigPrefabPath = "Assets/Amit/Foundation/Prefabs/PlayerRig.prefab";

        private const string BoldTtfPath = UiFontsDir + "/ChakraPetch-Bold.ttf";
        private const string RegularTtfPath = UiFontsDir + "/ChakraPetch-Regular.ttf";
        private const string BoldSdfPath = UiFontsDir + "/ChakraPetch-Bold SDF.asset";
        private const string RegularSdfPath = UiFontsDir + "/ChakraPetch-Regular SDF.asset";

        private const string PrebakedCharacters =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,!?:;-+/'\"()[]%#—";

        private static readonly Color PanelBackgroundColor = new Color(0.06f, 0.08f, 0.11f, 0.94f);
        private static readonly Color HudBackgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.86f);
        private static readonly Color StartAccentColor = new Color(0.92f, 0.68f, 0.22f, 1f);
        private static readonly Color CaughtAccentColor = new Color(0.88f, 0.25f, 0.22f, 1f);
        private static readonly Color PrimaryTextColor = new Color(0.96f, 0.97f, 0.98f, 1f);
        private static readonly Color SecondaryTextColor = new Color(0.80f, 0.84f, 0.88f, 1f);
        private static readonly Color ButtonNormalColor = new Color(0.18f, 0.48f, 0.36f, 1f);
        private static readonly Color ButtonHighlightColor = new Color(0.24f, 0.62f, 0.46f, 1f);
        private static readonly Color ButtonPressedColor = new Color(0.13f, 0.36f, 0.27f, 1f);
        private static readonly Color RestartNormalColor = new Color(0.76f, 0.24f, 0.20f, 1f);
        private static readonly Color RestartHighlightColor = new Color(0.90f, 0.32f, 0.26f, 1f);
        private static readonly Color RestartPressedColor = new Color(0.58f, 0.17f, 0.14f, 1f);
        private static readonly Color NewBestBadgeColor = new Color(0.95f, 0.74f, 0.18f, 1f);
        private static readonly Color NewBestTextColor = new Color(0.08f, 0.09f, 0.11f, 1f);

        [MenuItem("BlindSpot/GameFlow/Build GameFlow Prefab and Sandbox")]
        public static void BuildAll()
        {
            EnsureFolder("Assets/Amit", "GameFlow");
            EnsureFolder("Assets/Amit/GameFlow", "Config");
            EnsureFolder("Assets/Amit/GameFlow", "Prefabs");
            EnsureFolder("Assets/Amit/GameFlow", "Scenes");
            EnsureFolder("Assets/Amit/GameFlow", "UI");
            EnsureFolder(UiDir, "Fonts");
            EnsureFolder(UiDir, "Prefabs");
            EnsureFolder(UiDir, "Resources");

            TMP_Settings tmpSettings = EnsureTmpSettings();
            TMP_FontAsset boldFont = CreateOrUpdateFontAsset(BoldTtfPath, BoldSdfPath);
            TMP_FontAsset regularFont = CreateOrUpdateFontAsset(RegularTtfPath, RegularSdfPath);
            AssignDefaultTmpFont(tmpSettings, regularFont);

            ScoreTable scoreTable = CreateOrUpdateScoreTable();
            GameObject runScreensPrefab = BuildRunScreensPrefab(boldFont, regularFont);
            GameObject gameHudPrefab = BuildGameHudPrefab(boldFont, regularFont);
            GameObject gameFlowPrefab = BuildPrefab(scoreTable, runScreensPrefab, gameHudPrefab);
            BuildSandboxScene(gameFlowPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildGameFlowPrefab] Built ScoreTable.asset, RunScreens.prefab, GameHud.prefab, GameFlow.prefab, and GameFlowSandbox.unity cleanly.");
        }

        private static TMP_Settings EnsureTmpSettings()
        {
            TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings == null)
            {
                settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            }

            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<TMP_Settings>();
                AssetDatabase.CreateAsset(settings, TmpSettingsPath);
            }

            SerializedObject so = new SerializedObject(settings);
            SerializedProperty versionProp = so.FindProperty("assetVersion");
            if (versionProp != null)
            {
                versionProp.stringValue = "2";
            }

            SerializedProperty clearDynamicProp = so.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearDynamicProp != null)
            {
                clearDynamicProp.boolValue = false;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            TMP_Settings.LoadDefaultSettings();
            return settings;
        }

        private static void AssignDefaultTmpFont(TMP_Settings settings, TMP_FontAsset defaultFont)
        {
            if (settings == null || defaultFont == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(settings);
            SerializedProperty defaultFontProp = so.FindProperty("m_defaultFontAsset");
            if (defaultFontProp != null)
            {
                defaultFontProp.objectReferenceValue = defaultFont;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }

        private static TMP_FontAsset CreateOrUpdateFontAsset(string ttfPath, string assetPath)
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null && existing.material != null && existing.atlasTexture != null)
            {
                return existing;
            }

            if (existing != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null)
            {
                throw new System.InvalidOperationException($"Missing source font at {ttfPath}");
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                48,
                6,
                GlyphRenderMode.SDFAA,
                512,
                512,
                AtlasPopulationMode.Dynamic);

            if (fontAsset == null)
            {
                throw new System.InvalidOperationException($"Failed to generate TMP_FontAsset from {ttfPath}");
            }

            fontAsset.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            fontAsset.TryAddCharacters(PrebakedCharacters, out _);

            Shader sdfShader = Shader.Find("TextMeshPro/Mobile/Distance Field");
            if (sdfShader != null && fontAsset.material != null)
            {
                fontAsset.material.shader = sdfShader;
            }

            AssetDatabase.CreateAsset(fontAsset, assetPath);

            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = fontAsset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }

            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static ScoreTable CreateOrUpdateScoreTable()
        {
            ScoreTable table = AssetDatabase.LoadAssetAtPath<ScoreTable>(ScoreTablePath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<ScoreTable>();
                AssetDatabase.CreateAsset(table, ScoreTablePath);
            }

            SerializedObject so = new SerializedObject(table);
            so.FindProperty("rifleKillPoints").intValue = ScoreTable.DefaultRifleKill;
            so.FindProperty("rifleHeadshotBonus").intValue = ScoreTable.DefaultRifleHeadshotBonus;
            so.FindProperty("rifleWallBangBonus").intValue = ScoreTable.DefaultRifleWallBangBonus;
            so.FindProperty("sidearmKillPoints").intValue = ScoreTable.DefaultSidearmKill;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(table);
            return table;
        }

        private static GameObject BuildRunScreensPrefab(TMP_FontAsset boldFont, TMP_FontAsset regularFont)
        {
            Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject("RunScreens");
            SceneManager.MoveGameObjectToScene(root, tempScene);
            root.transform.localPosition = new Vector3(0f, 1.44f, 0.62f);
            root.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            root.transform.localScale = Vector3.one;

            RunScreensController controller = root.AddComponent<RunScreensController>();

            GameObject canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(root.transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;
            canvasGo.AddComponent<GraphicRaycaster>();

            RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(860f, 540f);
            canvasRect.localPosition = Vector3.zero;
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = new Vector3(0.001f, 0.001f, 0.001f);

            QuickActionsAPI.AddRayCanvasInteraction(canvasGo, false);
            QuickActionsAPI.AddPokeCanvasInteraction(canvasGo, false);

            GameObject startPanel = CreatePanelContainer(canvasGo.transform, "StartPanel", StartAccentColor);
            CreateTmpText(startPanel.transform, "TitleText", "BLIND SPOT", boldFont, 64f, PrimaryTextColor,
                TextAlignmentOptions.Center, new Vector2(0f, 185f), new Vector2(760f, 84f));

            CreateTmpText(startPanel.transform, "Line1Text",
                "SNIPE  —  Hold the rifle and clear enemies before they reach the tower.",
                regularFont, 25f, SecondaryTextColor, TextAlignmentOptions.Left,
                new Vector2(0f, 86f), new Vector2(740f, 54f));
            CreateTmpText(startPanel.transform, "Line2Text",
                "SCOUT  —  Press Y to switch to your drone and spot covered routes.",
                regularFont, 25f, SecondaryTextColor, TextAlignmentOptions.Left,
                new Vector2(0f, 22f), new Vector2(740f, 54f));
            CreateTmpText(startPanel.transform, "Line3Text",
                "SURVIVE  —  Hold the tower. One climber at the top ends the run.",
                regularFont, 25f, SecondaryTextColor, TextAlignmentOptions.Left,
                new Vector2(0f, -42f), new Vector2(740f, 54f));

            Button startButton = CreateActionButton(startPanel.transform, "StartButton", "START", boldFont,
                new Vector2(0f, -158f), new Vector2(320f, 88f),
                ButtonNormalColor, ButtonHighlightColor, ButtonPressedColor);

            GameObject gameOverPanel = CreatePanelContainer(canvasGo.transform, "GameOverPanel", CaughtAccentColor);
            CreateTmpText(gameOverPanel.transform, "CaughtTitleText", "CAUGHT", boldFont, 68f, CaughtAccentColor,
                TextAlignmentOptions.Center, new Vector2(0f, 185f), new Vector2(760f, 86f));

            TMP_Text finalScoreText = CreateTmpText(gameOverPanel.transform, "FinalScoreText", "SCORE: 0",
                boldFont, 38f, PrimaryTextColor, TextAlignmentOptions.Center,
                new Vector2(0f, 92f), new Vector2(720f, 52f));

            TMP_Text waveReachedText = CreateTmpText(gameOverPanel.transform, "WaveReachedText", "WAVE REACHED: 1",
                regularFont, 30f, SecondaryTextColor, TextAlignmentOptions.Center,
                new Vector2(0f, 36f), new Vector2(720f, 44f));

            TMP_Text bestScoreText = CreateTmpText(gameOverPanel.transform, "BestScoreText", "BEST SCORE: 0",
                regularFont, 30f, SecondaryTextColor, TextAlignmentOptions.Center,
                new Vector2(0f, -14f), new Vector2(720f, 44f));

            GameObject newBestBadge = CreateBadge(gameOverPanel.transform, "NewBestHighlight", "NEW BEST!",
                boldFont, new Vector2(0f, -66f), new Vector2(220f, 42f),
                NewBestBadgeColor, NewBestTextColor);
            newBestBadge.SetActive(false);

            Button restartButton = CreateActionButton(gameOverPanel.transform, "RestartButton", "RESTART", boldFont,
                new Vector2(0f, -158f), new Vector2(320f, 88f),
                RestartNormalColor, RestartHighlightColor, RestartPressedColor);

            startPanel.SetActive(true);
            gameOverPanel.SetActive(false);

            SerializedObject ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("canvasRoot").objectReferenceValue = canvasGo;
            ctrlSo.FindProperty("startPanelRoot").objectReferenceValue = startPanel;
            ctrlSo.FindProperty("startButton").objectReferenceValue = startButton;
            ctrlSo.FindProperty("gameOverPanelRoot").objectReferenceValue = gameOverPanel;
            ctrlSo.FindProperty("finalScoreText").objectReferenceValue = finalScoreText;
            ctrlSo.FindProperty("waveReachedText").objectReferenceValue = waveReachedText;
            ctrlSo.FindProperty("bestScoreText").objectReferenceValue = bestScoreText;
            ctrlSo.FindProperty("newBestHighlight").objectReferenceValue = newBestBadge;
            ctrlSo.FindProperty("restartButton").objectReferenceValue = restartButton;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, RunScreensPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildGameHudPrefab(TMP_FontAsset boldFont, TMP_FontAsset regularFont)
        {
            Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject("GameHud");
            SceneManager.MoveGameObjectToScene(root, tempScene);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            HudController hudController = root.AddComponent<HudController>();

            // Non-spatial AudioSource so wave cue audio plays cleanly in both Tower and Drone modes.
            AudioSource audioSource = root.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
            audioSource.volume = 0.85f;
            AudioClip waveCueClip = AssetDatabase.LoadAssetAtPath<AudioClip>(WaveCueClipPath);

            // Compact score & wave panel to the lower-left of the rifle near the parapet ledge, never blocking the scope or main approach.
            GameObject hudPanelRoot = new GameObject("ScoreWaveHud");
            hudPanelRoot.transform.SetParent(root.transform, false);
            hudPanelRoot.transform.localPosition = new Vector3(-0.48f, 1.04f, 0.80f);
            hudPanelRoot.transform.localRotation = Quaternion.Euler(10f, -26f, 0f);
            hudPanelRoot.transform.localScale = new Vector3(0.001f, 0.001f, 0.001f); // 0.34 m x 0.136 m

            Canvas hudCanvas = hudPanelRoot.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.WorldSpace;
            CanvasScaler hudScaler = hudPanelRoot.AddComponent<CanvasScaler>();
            hudScaler.dynamicPixelsPerUnit = 2f;

            RectTransform hudRect = hudPanelRoot.GetComponent<RectTransform>();
            hudRect.sizeDelta = new Vector2(340f, 136f);

            Image hudBg = hudPanelRoot.AddComponent<Image>();
            hudBg.color = HudBackgroundColor;
            hudBg.raycastTarget = false;

            GameObject hudAccent = new GameObject("LeftAccentBar");
            hudAccent.transform.SetParent(hudPanelRoot.transform, false);
            RectTransform hudAccentRt = hudAccent.AddComponent<RectTransform>();
            hudAccentRt.anchorMin = new Vector2(0f, 0f);
            hudAccentRt.anchorMax = new Vector2(0f, 1f);
            hudAccentRt.pivot = new Vector2(0f, 0.5f);
            hudAccentRt.anchoredPosition = Vector2.zero;
            hudAccentRt.sizeDelta = new Vector2(8f, 0f);
            Image hudAccentImg = hudAccent.AddComponent<Image>();
            hudAccentImg.color = StartAccentColor;
            hudAccentImg.raycastTarget = false;

            CreateTmpText(hudPanelRoot.transform, "ScoreLabel", "SCORE", regularFont, 20f, SecondaryTextColor,
                TextAlignmentOptions.Left, new Vector2(8f, 38f), new Vector2(290f, 28f));
            TMP_Text scoreValueText = CreateTmpText(hudPanelRoot.transform, "ScoreValueText", "0", boldFont, 46f,
                PrimaryTextColor, TextAlignmentOptions.Left, new Vector2(8f, -2f), new Vector2(290f, 52f));
            TMP_Text waveValueText = CreateTmpText(hudPanelRoot.transform, "WaveValueText", "WAVE 1", boldFont, 24f,
                StartAccentColor, TextAlignmentOptions.Left, new Vector2(8f, -44f), new Vector2(290f, 32f));

            // Large "WAVE N" cue banner high above the rifle sightline.
            GameObject waveCueRoot = new GameObject("WaveCueBanner");
            waveCueRoot.transform.SetParent(root.transform, false);
            waveCueRoot.transform.localPosition = new Vector3(0f, 1.94f, 1.35f);
            waveCueRoot.transform.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            waveCueRoot.transform.localScale = new Vector3(0.001f, 0.001f, 0.001f); // 0.90 m x 0.18 m

            Canvas waveCanvas = waveCueRoot.AddComponent<Canvas>();
            waveCanvas.renderMode = RenderMode.WorldSpace;
            CanvasScaler waveScaler = waveCueRoot.AddComponent<CanvasScaler>();
            waveScaler.dynamicPixelsPerUnit = 2f;
            CanvasGroup waveCueCanvasGroup = waveCueRoot.AddComponent<CanvasGroup>();
            waveCueCanvasGroup.alpha = 0f;
            waveCueCanvasGroup.interactable = false;
            waveCueCanvasGroup.blocksRaycasts = false;

            RectTransform waveRect = waveCueRoot.GetComponent<RectTransform>();
            waveRect.sizeDelta = new Vector2(900f, 180f);

            Image waveBg = waveCueRoot.AddComponent<Image>();
            waveBg.color = new Color(0.05f, 0.07f, 0.10f, 0.72f);
            waveBg.raycastTarget = false;

            TMP_Text waveCueText = CreateTmpText(waveCueRoot.transform, "WaveCueText", "WAVE 1", boldFont, 96f,
                StartAccentColor, TextAlignmentOptions.Center, Vector2.zero, new Vector2(860f, 150f));

            // Both hidden outside Playing.
            hudPanelRoot.SetActive(false);
            waveCueRoot.SetActive(false);

            SerializedObject hudSo = new SerializedObject(hudController);
            hudSo.FindProperty("hudVisualRoot").objectReferenceValue = hudPanelRoot;
            hudSo.FindProperty("scoreValueText").objectReferenceValue = scoreValueText;
            hudSo.FindProperty("waveValueText").objectReferenceValue = waveValueText;
            hudSo.FindProperty("waveCueVisualRoot").objectReferenceValue = waveCueRoot;
            hudSo.FindProperty("waveCueCanvasGroup").objectReferenceValue = waveCueCanvasGroup;
            hudSo.FindProperty("waveCueText").objectReferenceValue = waveCueText;
            hudSo.FindProperty("waveCueAudioSource").objectReferenceValue = audioSource;
            hudSo.FindProperty("waveCueClip").objectReferenceValue = waveCueClip;
            hudSo.FindProperty("waveCueHoldSeconds").floatValue = 1.2f;
            hudSo.FindProperty("waveCueFadeSeconds").floatValue = 0.8f;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, GameHudPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildPrefab(ScoreTable scoreTable, GameObject runScreensPrefab, GameObject gameHudPrefab)
        {
            Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject("GameFlow");
            SceneManager.MoveGameObjectToScene(root, tempScene);
            RunFlowController runFlow = root.AddComponent<RunFlowController>();

            GameObject scoreKeeperGo = new GameObject("ScoreKeeper");
            scoreKeeperGo.transform.SetParent(root.transform, false);
            ScoreKeeper scoreKeeper = scoreKeeperGo.AddComponent<ScoreKeeper>();

            SerializedObject skSo = new SerializedObject(scoreKeeper);
            skSo.FindProperty("scoreTable").objectReferenceValue = scoreTable;
            skSo.FindProperty("bestScorePrefsKey").stringValue = ScoreKeeper.DefaultBestScoreKey;
            skSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject runScreensInstance = (GameObject)PrefabUtility.InstantiatePrefab(runScreensPrefab, tempScene);
            runScreensInstance.name = "RunScreens";
            runScreensInstance.transform.SetParent(root.transform, false);

            RunScreensController screensController = runScreensInstance.GetComponent<RunScreensController>();
            SerializedObject screensSo = new SerializedObject(screensController);
            screensSo.FindProperty("runFlow").objectReferenceValue = runFlow;
            screensSo.FindProperty("scoreKeeper").objectReferenceValue = scoreKeeper;
            screensSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject gameHudInstance = (GameObject)PrefabUtility.InstantiatePrefab(gameHudPrefab, tempScene);
            gameHudInstance.name = "GameHud";
            gameHudInstance.transform.SetParent(root.transform, false);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildSandboxScene(GameObject gameFlowPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "SandboxFloor";
            floor.transform.position = new Vector3(0f, -0.1f, 0f);
            floor.transform.localScale = new Vector3(8f, 0.2f, 8f);

            GameObject playerRigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPrefabPath);
            if (playerRigPrefab != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(playerRigPrefab, scene);
                rig.name = "PlayerRig";
                rig.transform.position = Vector3.zero;
                rig.transform.rotation = Quaternion.identity;
            }
            else
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.transform.position = new Vector3(0f, 1.5f, 0f);
            }

            GameObject eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<PointableCanvasModule>();

            GameObject gameFlowInstance = (GameObject)PrefabUtility.InstantiatePrefab(gameFlowPrefab, scene);
            gameFlowInstance.name = "GameFlow";
            gameFlowInstance.transform.position = Vector3.zero;
            gameFlowInstance.transform.rotation = Quaternion.identity;

            GameObject debuggerGo = new GameObject("SignalsDebugger");
            debuggerGo.AddComponent<SignalsDebugger>();

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
        }

        private static GameObject CreatePanelContainer(Transform parent, string name, Color accentColor)
        {
            GameObject panel = new GameObject(name);
            panel.transform.SetParent(parent, false);
            RectTransform rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = panel.AddComponent<Image>();
            bg.color = PanelBackgroundColor;

            GameObject accent = new GameObject("TopAccentBar");
            accent.transform.SetParent(panel.transform, false);
            RectTransform accentRt = accent.AddComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 1f);
            accentRt.anchorMax = new Vector2(1f, 1f);
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.anchoredPosition = Vector2.zero;
            accentRt.sizeDelta = new Vector2(0f, 12f);
            Image accentImg = accent.AddComponent<Image>();
            accentImg.color = accentColor;
            accentImg.raycastTarget = false;

            return panel;
        }

        private static TMP_Text CreateTmpText(
            Transform parent,
            string name,
            string text,
            TMP_FontAsset font,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchoredPos,
            Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static GameObject CreateBadge(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color textColor)
        {
            GameObject badge = new GameObject(name);
            badge.transform.SetParent(parent, false);
            RectTransform rt = badge.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image bg = badge.AddComponent<Image>();
            bg.color = bgColor;
            bg.raycastTarget = false;

            CreateTmpText(badge.transform, "Label", label, font, 26f, textColor,
                TextAlignmentOptions.Center, Vector2.zero, size);
            return badge;
        }

        private static Button CreateActionButton(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            Vector2 anchoredPos,
            Vector2 size,
            Color normalColor,
            Color highlightedColor,
            Color pressedColor)
        {
            GameObject btnGo = new GameObject(name);
            btnGo.transform.SetParent(parent, false);
            RectTransform rt = btnGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = btnGo.AddComponent<Image>();
            img.color = Color.white;

            Button button = btnGo.AddComponent<Button>();
            button.targetGraphic = img;
            ColorBlock colors = button.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = highlightedColor;
            colors.selectedColor = highlightedColor;
            colors.pressedColor = pressedColor;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            CreateTmpText(btnGo.transform, "Label", label, font, 36f, PrimaryTextColor,
                TextAlignmentOptions.Center, Vector2.zero, size);

            return button;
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
