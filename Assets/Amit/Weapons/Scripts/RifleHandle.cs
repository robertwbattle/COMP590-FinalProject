using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;

namespace BlindSpot.Weapons
{
    /// <summary>
    /// One place on a weapon a hand can hold (rifle grip/fore-end/bolt or sidearm grip).
    /// Reads which Interaction SDK interactor is selecting this handle's interactables,
    /// and exposes that hand's controller and pose. It never moves anything itself.
    /// </summary>
    public class RifleHandle : MonoBehaviour
    {
        [Tooltip("Interaction SDK interactables on this handle (GrabInteractable, HandGrabInteractable).")]
        [SerializeField] private MonoBehaviour[] _interactables = new MonoBehaviour[0];

        private readonly List<IInteractableView> _views = new List<IInteractableView>();
        private IInteractorView _holder;
        private IController _controller;
        private Transform _holderTransform;

        /// <summary>True while a hand is holding this handle.</summary>
        public bool IsHeld => _holder != null;

        /// <summary>The controller of the holding hand, or null if none (or a bare tracked hand).</summary>
        public IController Controller => _controller;

        /// <summary>World transform of the selecting interactor, if any.</summary>
        public Transform HolderTransform => _holderTransform;

        private void Awake()
        {
            CacheViews();
        }

        private void CacheViews()
        {
            _views.Clear();
            foreach (var mb in _interactables)
            {
                if (mb is IInteractableView view)
                {
                    _views.Add(view);
                }
            }
        }

        /// <summary>Refreshes who is holding the handle. Called by the weapon once per frame.</summary>
        public void Refresh()
        {
            IInteractorView current = null;
            foreach (var view in _views)
            {
                foreach (var interactor in view.SelectingInteractorViews)
                {
                    current = interactor;
                    break;
                }

                if (current != null)
                {
                    break;
                }
            }

            if (!ReferenceEquals(current, _holder))
            {
                _holder = current;
                _holderTransform = (current as Component) != null ? ((Component)current).transform : null;
                _controller = _holderTransform != null ? _holderTransform.GetComponentInParent<IController>() : null;
            }
        }

        /// <summary>World position of the holding hand. Uses the controller pose when there is one.</summary>
        public bool TryGetHandPosition(out Vector3 position)
        {
            if (TryGetHandPose(out var pose))
            {
                position = pose.position;
                return true;
            }

            position = transform.position;
            return false;
        }

        /// <summary>World pose (position and rotation) of the holding hand.</summary>
        public bool TryGetHandPose(out Pose pose)
        {
            if (_controller != null && _controller.TryGetPose(out pose))
            {
                return true;
            }

            if (_holderTransform != null)
            {
                pose = new Pose(_holderTransform.position, _holderTransform.rotation);
                return true;
            }

            pose = new Pose(transform.position, transform.rotation);
            return false;
        }

        /// <summary>Returns the handedness of the holding controller, if held by a controller.</summary>
        public bool TryGetHandedness(out Handedness handedness)
        {
            if (_holder != null && _controller != null)
            {
                handedness = _controller.Handedness;
                return true;
            }

            handedness = Handedness.Right;
            return false;
        }

        /// <summary>True while the holding hand's index trigger is pressed.</summary>
        public bool IsTriggerPressed =>
            _controller != null && _controller.IsButtonUsageAnyActive(ControllerButtonUsage.TriggerButton);

        /// <summary>True while the holding hand has this button pressed.</summary>
        public bool IsButtonPressed(ControllerButtonUsage usage) =>
            _controller != null && _controller.IsButtonUsageAnyActive(usage);

        public void SetInteractables(MonoBehaviour[] interactables)
        {
            _interactables = interactables;
            CacheViews();
        }
    }
}
