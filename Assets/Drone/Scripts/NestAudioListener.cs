using System.Collections.Generic;
using BlindSpot.Shared;
using UnityEngine;

namespace BlindSpot.Drone
{
    /// <summary>
    /// Keeps the active AudioListener anchored at the tower nest in both Tower and Drone modes
    /// while matching the player's Head rotation so sounds behind the tower stay behind the player.
    /// </summary>
    public class NestAudioListener : MonoBehaviour
    {
        private AudioListener listener;
        private PlayerRigRefs playerRig;
        private Vector3 nestRootPosition;
        private Quaternion nestRootRotation = Quaternion.identity;
        private bool isConfigured;
        private readonly List<AudioListener> disabledRigListeners = new List<AudioListener>();

        public AudioListener Listener => listener;

        public void Configure(PlayerRigRefs rig, Vector3 nestPos, Quaternion nestRot)
        {
            playerRig = rig;
            nestRootPosition = nestPos;
            nestRootRotation = nestRot;
            isConfigured = true;

            if (listener == null)
            {
                listener = GetComponent<AudioListener>();
                if (listener == null)
                {
                    listener = gameObject.AddComponent<AudioListener>();
                }
            }

            DisableRigAudioListeners();
            listener.enabled = true;
            SyncPose();
        }

        public void UpdateNestAnchor(Vector3 nestPos, Quaternion nestRot)
        {
            nestRootPosition = nestPos;
            nestRootRotation = nestRot;
            if (isConfigured)
            {
                SyncPose();
            }
        }

        private void LateUpdate()
        {
            if (!isConfigured)
            {
                return;
            }

            DisableRigAudioListeners();
            SyncPose();
        }

        public void SyncPose()
        {
            if (!isConfigured)
            {
                return;
            }

            Vector3 localHeadOffset = Vector3.zero;
            Quaternion headRotation = nestRootRotation;

            if (playerRig != null && playerRig.Head != null)
            {
                headRotation = playerRig.Head.rotation;
                if (playerRig.Root != null)
                {
                    localHeadOffset = playerRig.Root.InverseTransformPoint(playerRig.Head.position);
                }
                else
                {
                    localHeadOffset = playerRig.Head.localPosition;
                }
            }

            Vector3 earPosition = nestRootPosition + (nestRootRotation * localHeadOffset);
            transform.SetPositionAndRotation(earPosition, headRotation);
        }

        private void DisableRigAudioListeners()
        {
            if (playerRig == null)
            {
                return;
            }

            Transform searchRoot = playerRig.Root != null ? playerRig.Root : playerRig.transform;
            AudioListener[] rigListeners = searchRoot.GetComponentsInChildren<AudioListener>(true);
            for (int i = 0; i < rigListeners.Length; i++)
            {
                AudioListener al = rigListeners[i];
                if (al == null || al == listener)
                {
                    continue;
                }

                if (al.enabled)
                {
                    al.enabled = false;
                    if (!disabledRigListeners.Contains(al))
                    {
                        disabledRigListeners.Add(al);
                    }
                }
            }
        }
    }
}
