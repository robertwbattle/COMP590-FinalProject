using UnityEditor;
using UnityEngine;

namespace BlindSpot.Shared.Editor
{
    /// <summary>Custom Inspector for SignalsDebugger adding live state readouts and one-click buttons for every state and event.</summary>
    [CustomEditor(typeof(SignalsDebugger))]
    public class SignalsDebuggerEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            SignalsDebugger debugger = (SignalsDebugger)target;

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Quick State Controls", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Ready")) debugger.SetRunState(RunState.Ready);
                if (GUILayout.Button("Playing")) debugger.SetRunState(RunState.Playing);
                if (GUILayout.Button("GameOver")) debugger.SetRunState(RunState.GameOver);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Tower Mode")) debugger.SetCurrentMode(PlayerMode.Tower);
                if (GUILayout.Button("Drone Mode")) debugger.SetCurrentMode(PlayerMode.Drone);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Danger 0s")) debugger.SetDangerSeconds(0f);
                if (GUILayout.Button("Danger 12s")) debugger.SetDangerSeconds(12f);
                if (GUILayout.Button("Danger 22s")) debugger.SetDangerSeconds(22f);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Apply Danger")) debugger.ApplyDangerSeconds();
                if (GUILayout.Button("Apply Wave")) debugger.ApplyCurrentWave();
                if (GUILayout.Button("Apply Score")) debugger.ApplyScore();
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Raise Events", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("RunStarted")) debugger.TriggerRunStarted();
                if (GUILayout.Button("RunEnded")) debugger.TriggerRunEnded();
                if (GUILayout.Button("PlayerCaught")) debugger.TriggerPlayerCaught();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("WaveStarted")) debugger.TriggerWaveStarted();
                if (GUILayout.Button("WaveCleared")) debugger.TriggerWaveCleared();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("EnemySpawned")) debugger.TriggerEnemySpawned();
                if (GUILayout.Button("EnemyKilled")) debugger.TriggerEnemyKilled();
                if (GUILayout.Button("EnemyTagged")) debugger.TriggerEnemyTagged();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("ModeChanged")) debugger.TriggerModeChanged();
                if (GUILayout.Button("DangerStageChanged")) debugger.TriggerDangerStageChanged();
                if (GUILayout.Button("ScoreChanged")) debugger.TriggerScoreChanged();
            }
        }
    }
}
