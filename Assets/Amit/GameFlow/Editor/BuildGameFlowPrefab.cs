using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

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
        private const string ScoreTablePath = ConfigDir + "/ScoreTable.asset";
        private const string PrefabPath = PrefabsDir + "/GameFlow.prefab";
        private const string SandboxScenePath = ScenesDir + "/GameFlowSandbox.unity";

        [MenuItem("BlindSpot/GameFlow/Build GameFlow Prefab and Sandbox")]
        public static void BuildAll()
        {
            EnsureFolder("Assets/Amit", "GameFlow");
            EnsureFolder("Assets/Amit/GameFlow", "Config");
            EnsureFolder("Assets/Amit/GameFlow", "Prefabs");
            EnsureFolder("Assets/Amit/GameFlow", "Scenes");

            ScoreTable scoreTable = CreateOrUpdateScoreTable();
            GameObject prefab = BuildPrefab(scoreTable);
            BuildSandboxScene(prefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BuildGameFlowPrefab] Built ScoreTable.asset, GameFlow.prefab, and GameFlowSandbox.unity cleanly.");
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

        private static GameObject BuildPrefab(ScoreTable scoreTable)
        {
            GameObject root = new GameObject("GameFlow");
            root.AddComponent<RunFlowController>();

            GameObject scoreKeeperGo = new GameObject("ScoreKeeper");
            scoreKeeperGo.transform.SetParent(root.transform, false);
            ScoreKeeper scoreKeeper = scoreKeeperGo.AddComponent<ScoreKeeper>();

            SerializedObject skSo = new SerializedObject(scoreKeeper);
            skSo.FindProperty("scoreTable").objectReferenceValue = scoreTable;
            skSo.FindProperty("bestScorePrefsKey").stringValue = ScoreKeeper.DefaultBestScoreKey;
            skSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildSandboxScene(GameObject gameFlowPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 1.6f, -5f);

            GameObject gameFlowInstance = (GameObject)PrefabUtility.InstantiatePrefab(gameFlowPrefab, scene);
            gameFlowInstance.name = "GameFlow";

            GameObject debuggerGo = new GameObject("SignalsDebugger");
            debuggerGo.AddComponent<SignalsDebugger>();

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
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
