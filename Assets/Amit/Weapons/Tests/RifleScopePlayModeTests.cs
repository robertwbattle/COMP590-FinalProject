using System;
using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BlindSpot.Weapons.Tests
{
    public class RifleScopePlayModeTests
    {
        private const string RiflePrefabPath = "Assets/Amit/Weapons/Prefabs/Rifle.prefab";
        private const string TestTargetPath = "Assets/Shared/Testing/TestTarget.prefab";

        private GameObject _root;
        private MountedRifle _rifle;
        private RifleScope _scope;
        private Camera _eyeCamera;
        private FakeInteractable _gripInteractable;
        private FakeHand _rightHand;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("RifleScopeTestRoot");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePrefabPath);
            Assert.IsNotNull(prefab, "Rifle prefab missing");

            var instance = Object.Instantiate(prefab, new Vector3(0f, 1.1f, 0f), Quaternion.identity, _root.transform);
            _rifle = instance.GetComponent<MountedRifle>();
            _scope = instance.GetComponentInChildren<RifleScope>(true);

            Assert.IsNotNull(_rifle, "MountedRifle missing on Rifle prefab");
            Assert.IsNotNull(_scope, "RifleScope nested prefab missing on Rifle prefab");
            Assert.IsNotNull(_scope.ScopeCamera, "ScopeCamera missing on RifleScope");
            Assert.IsNotNull(_scope.LensRenderer, "LensRenderer missing on RifleScope");

            // MainCamera at realistic 14 cm eye relief behind the eyepiece
            var eyeGo = new GameObject("TestEyeCamera");
            eyeGo.tag = "MainCamera";
            eyeGo.transform.SetParent(_root.transform, false);
            eyeGo.transform.position = _scope.LensRenderer.transform.position - _scope.LensRenderer.transform.forward * 0.14f;
            eyeGo.transform.rotation = _scope.LensRenderer.transform.rotation;
            _eyeCamera = eyeGo.AddComponent<Camera>();

            _gripInteractable = _rifle.Grip.gameObject.AddComponent<FakeInteractable>();
            _rifle.Grip.SetInteractables(new MonoBehaviour[] { _gripInteractable });

            var handGo = new GameObject("RightHand");
            handGo.transform.SetParent(_root.transform, false);
            handGo.transform.position = _rifle.Grip.transform.position;
            _rightHand = handGo.AddComponent<FakeHand>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_root);
        }

        private TestTarget SpawnTarget(Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TestTargetPath);
            Assert.IsNotNull(prefab, "TestTarget prefab missing");
            return Object.Instantiate(prefab, position, Quaternion.identity, _root.transform).GetComponent<TestTarget>();
        }

        private void AimAt(Vector3 point)
        {
            for (int i = 0; i < 4; i++)
            {
                var dir = _rifle.transform.InverseTransformDirection(point - _rifle.Muzzle.position);
                MountedRifle.DirectionToAim(dir, out var yaw, out var pitch);
                _rifle.SetAim(yaw, pitch);
            }

            _scope.AlignCameraToMuzzle();
        }

        [UnityTest]
        public IEnumerator Scope_CameraIsOffWhenNotHeld_AndActiveWhileHeld()
        {
            yield return null;
            yield return null;

            Assert.IsFalse(_rifle.IsHeld);
            Assert.IsFalse(_scope.IsActive);
            Assert.IsFalse(_scope.ScopeCamera.enabled, "Scope camera must be off when rifle is not held");
            Assert.AreEqual(0, _scope.CameraRenderCount, "Scope camera must not render when rifle is not held");

            // Hold the grip (two frames so Update + LateUpdate both run)
            _rightHand.transform.position = _rifle.Grip.transform.position;
            _gripInteractable.SetSelector(_rightHand);
            yield return null;
            yield return null;

            Assert.IsTrue(_rifle.IsHeld);
            Assert.IsTrue(_scope.IsActive);
            Assert.IsTrue(_scope.ScopeCamera.enabled, "Scope camera must be enabled while rifle is held");
            Assert.IsNotNull(_scope.TargetTexture);
            Assert.AreEqual(1024, _scope.TargetTexture.width);
            Assert.AreEqual(1024, _scope.TargetTexture.height);

            // Release the grip (two frames so Update + LateUpdate both run)
            _gripInteractable.SetSelector(null);
            yield return null;
            yield return null;

            Assert.IsFalse(_rifle.IsHeld);
            Assert.IsFalse(_scope.ScopeCamera.enabled, "Scope camera must turn off when rifle is released");
        }

        [UnityTest]
        public IEnumerator Scope_ProvidesTrue4xEyeRelativeMagnification_AtVaryingEyeDistances()
        {
            _gripInteractable.SetSelector(_rightHand);
            yield return null;

            float[] eyeDistances = { 0.12f, 0.18f, 0.30f };
            foreach (float eyeDist in eyeDistances)
            {
                _eyeCamera.transform.position =
                    _scope.LensRenderer.transform.position - _scope.LensRenderer.transform.forward * eyeDist;
                yield return null;
                yield return null;

                float lensAngularDeg = 2f * Mathf.Atan((_scope.LensDiameter * 0.5f) / eyeDist) * Mathf.Rad2Deg;
                float expectedFov = Mathf.Clamp(lensAngularDeg / 4f, 2f, 30f);

                Assert.AreEqual(expectedFov, _scope.ScopeCamera.fieldOfView, 0.15f,
                    $"At eye distance {eyeDist:F2}m, scope FOV must equal lens angular size ({lensAngularDeg:F2} deg) / 4");

                float effectiveMag = lensAngularDeg / _scope.ScopeCamera.fieldOfView;
                Assert.AreEqual(4f, effectiveMag, 0.08f,
                    $"Effective visual magnification at {eyeDist:F2}m must be 4x (got {effectiveMag:F2}x)");
            }
        }

        [UnityTest]
        public IEnumerator ReticleCenter_MatchesHitPoint_At25_75_And150Meters()
        {
            var positions = new[]
            {
                new Vector3(0f, 0f, 25f),
                new Vector3(-12f, 0f, 75f),
                new Vector3(20f, 0f, 150f),
            };

            foreach (var pos in positions)
            {
                var target = SpawnTarget(pos);
                yield return new WaitForFixedUpdate();

                Vector3 aimPoint = pos + Vector3.up * 0.9f;
                AimAt(aimPoint);
                _eyeCamera.transform.position =
                    _scope.LensRenderer.transform.position - _scope.LensRenderer.transform.forward * 0.14f;
                _scope.UpdateEyeRelativeFieldOfView();

                var shot = _rifle.Fire();
                Assert.IsTrue(shot.Hit, $"Shot must hit TestTarget at {pos}");
                Assert.IsNotNull(shot.Zone, $"Shot must hit a HitZone on TestTarget at {pos}");

                // Reticle center is UV (0.5, 0.5) of ScopeCamera
                Vector3 vp = _scope.ScopeCamera.WorldToViewportPoint(shot.Point);
                Assert.Greater(vp.z, 0f, $"Hit point at {pos} must be in front of scope camera");
                Assert.AreEqual(0.5f, vp.x, 0.002f, $"Reticle center X must match hit point at {pos.z}m (got {vp.x:F4})");
                Assert.AreEqual(0.5f, vp.y, 0.002f, $"Reticle center Y must match hit point at {pos.z}m (got {vp.y:F4})");

                // At 150 m with 4x eye-relative FOV (~6 deg at 14 cm), a 1.8 m target spans >10% of the lens height!
                if (pos.z >= 149f)
                {
                    Vector3 feetVp = _scope.ScopeCamera.WorldToViewportPoint(pos);
                    Vector3 topVp = _scope.ScopeCamera.WorldToViewportPoint(pos + Vector3.up * 1.8f);
                    float heightFraction = topVp.y - feetVp.y;
                    Assert.Greater(heightFraction, 0.10f,
                        $"TestTarget at 150 m should span >10% of 4x scope lens height at 14 cm eye relief, got {heightFraction:F4}");
                }

                Object.Destroy(target.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Scope_ResolutionAndUpdateInterval_AreConfigurable()
        {
            Assert.AreEqual(1024, _scope.Resolution);
            Assert.AreEqual(1, _scope.UpdateIntervalFrames);
            Assert.AreEqual(4f, _scope.Magnification, 0.001f);

            // Lower resolution and switch to every-2nd-frame updates
            _gripInteractable.SetSelector(_rightHand);
            yield return null;
            yield return null;

            _scope.Configure(512, 2);
            yield return null;
            yield return null;

            Assert.AreEqual(512, _scope.Resolution);
            Assert.AreEqual(512, _scope.TargetTexture.width);
            Assert.AreEqual(512, _scope.TargetTexture.height);
            Assert.AreEqual(2, _scope.UpdateIntervalFrames);
            Assert.IsFalse(_scope.ScopeCamera.enabled, "Interval mode uses manual Camera.Render() instead of auto-rendering every frame");

            // Restore default config
            _scope.Configure(1024, 1);
            yield return null;
            yield return null;
            Assert.AreEqual(1024, _scope.TargetTexture.width);
            Assert.IsTrue(_scope.ScopeCamera.enabled);
        }

        [Test]
        public void Scope_CullingMaskAndPrefabRules_PreserveOutlinesAndSkipPlayer()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int defaultLayer = 0;

            int mask = _scope.ScopeCamera.cullingMask;
            Assert.AreEqual(0, mask & (1 << playerLayer), "Scope camera must skip Player layer");
            Assert.AreNotEqual(0, mask & (1 << enemyLayer), "Scope camera must render Enemy layer (for enemies and DRN-05 outlines)");
            Assert.AreNotEqual(0, mask & (1 << defaultLayer), "Scope camera must render Default layer");

            // Scope must have zero colliders and all children on Player layer
            Assert.AreEqual(0, _scope.GetComponentsInChildren<Collider>(true).Length, "RifleScope should not add colliders");
            foreach (var tr in _scope.GetComponentsInChildren<Transform>(true))
            {
                Assert.AreEqual(playerLayer, tr.gameObject.layer, $"{tr.name} must be on Player layer");
            }
        }

        private class FakeInteractable : MonoBehaviour, IInteractableView
        {
            private readonly List<IInteractorView> _selecting = new List<IInteractorView>();

            public void SetSelector(IInteractorView interactor)
            {
                _selecting.Clear();
                if (interactor != null) _selecting.Add(interactor);
            }

            public object Data => null;
            public InteractableState State => _selecting.Count > 0 ? InteractableState.Select : InteractableState.Normal;
            public int MaxInteractors => 1;
            public int MaxSelectingInteractors => 1;
            public IEnumerable<IInteractorView> InteractorViews => _selecting;
            public IEnumerable<IInteractorView> SelectingInteractorViews => _selecting;
            public event Action<InteractableStateChangeArgs> WhenStateChanged { add { } remove { } }
            public event Action<IInteractorView> WhenInteractorViewAdded { add { } remove { } }
            public event Action<IInteractorView> WhenInteractorViewRemoved { add { } remove { } }
            public event Action<IInteractorView> WhenSelectingInteractorViewAdded { add { } remove { } }
            public event Action<IInteractorView> WhenSelectingInteractorViewRemoved { add { } remove { } }
        }

        private class FakeHand : MonoBehaviour, IInteractorView, IController
        {
            public Handedness Handedness => Handedness.Right;
            public float Scale => 1f;
            public bool IsConnected => true;
            public bool IsPoseValid => true;
            public ControllerInput ControllerInput => default;

            public int Identifier => GetHashCode();
            public object Data => null;
            public bool HasCandidate => false;
            public object CandidateProperties => null;
            public bool HasInteractable => true;
            public bool HasSelectedInteractable => true;
            public InteractorState State => InteractorState.Select;

            public event Action WhenUpdated { add { } remove { } }
            public event Action<InteractorStateChangeArgs> WhenStateChanged { add { } remove { } }
            public event Action WhenPreprocessed { add { } remove { } }
            public event Action WhenProcessed { add { } remove { } }
            public event Action WhenPostprocessed { add { } remove { } }

            public bool TryGetPose(out Pose pose)
            {
                pose = new Pose(transform.position, transform.rotation);
                return true;
            }

            public bool TryGetPointerPose(out Pose pose) => TryGetPose(out pose);
            public bool IsButtonUsageAnyActive(ControllerButtonUsage buttonUsage) => false;
            public bool IsButtonUsageAllActive(ControllerButtonUsage buttonUsage) => false;
        }
    }
}
