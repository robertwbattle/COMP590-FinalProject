using System.Collections;
using UnityEngine;

/// <summary>Reopens Android audio after the headset grants VR focus.</summary>
public sealed class QuestAudioOutput : MonoBehaviour
{
    private Coroutine pendingRestart;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        var owner = new GameObject("QuestAudioOutput");
        DontDestroyOnLoad(owner);
        owner.AddComponent<QuestAudioOutput>();
#endif
    }

    private void OnEnable()
    {
        OVRManager.VrFocusAcquired += QueueRestart;
        OVRManager.HMDMounted += QueueRestart;
        if (OVRManager.hasVrFocus) QueueRestart();
    }

    private void OnDisable()
    {
        OVRManager.VrFocusAcquired -= QueueRestart;
        OVRManager.HMDMounted -= QueueRestart;
        if (pendingRestart != null) StopCoroutine(pendingRestart);
        pendingRestart = null;
    }

    private void QueueRestart()
    {
        if (pendingRestart != null) StopCoroutine(pendingRestart);
        pendingRestart = StartCoroutine(RestartAfterFocus());
    }

    private IEnumerator RestartAfterFocus()
    {
        yield return new WaitForSecondsRealtime(1);
        pendingRestart = null;
        if (!OVRManager.hasVrFocus) yield break;
        var configuration = AudioSettings.GetConfiguration();
        configuration.sampleRate = 48000;
        AudioSettings.Reset(configuration);
    }
}
