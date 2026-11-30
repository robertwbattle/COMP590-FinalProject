using System.Collections;
using BlindSpot.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlindSpot.Drone.Tests
{
    public class DroneFlightPlayModeTests
    {
        private const string DronePrefabPath = "Assets/Amit/Drone/Prefabs/Drone.prefab";

        private GameObject testRoot;
        private PlayerRigRefs rigRefs;
        private TowerAnchors anchors;
        private MapBounds mapBounds;
        private DroneModeController modeController;
        private DroneFlightController flight;

        [SetUp]
        public void SetUp()
        {
            GameSignals.Reset();
            GameSignals.RunState = RunState.Playing;

            testRoot = new GameObject("DroneFlightTestRoot");

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(testRoot.transform, false);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(120f, 1f, 120f);

            GameObject boundsGo = new GameObject("MapBounds");
            boundsGo.transform.SetParent(testRoot.transform, false);
            mapBounds = boundsGo.AddComponent<MapBounds>();
            mapBounds.Bounds = new Bounds(new Vector3(0f, 10f, 0f), new Vector3(40f, 20f, 40f));

            GameObject anchorsGo = new GameObject("TowerAnchors");
            anchorsGo.transform.SetParent(testRoot.transform, false);
            anchors = anchorsGo.AddComponent<TowerAnchors>();
            anchors.Nest = CreateAnchor(anchorsGo.transform, "Nest", new Vector3(0f, 8f, -15f));
            anchors.DroneLaunch = CreateAnchor(anchorsGo.transform, "DroneLaunch", new Vector3(0f, 2f, 0f));
            anchors.StairBottom = CreateAnchor(anchorsGo.transform, "StairBottom", new Vector3(0f, 0f, -15f));

            GameObject rigGo = new GameObject("MockPlayerRig");
            rigGo.transform.SetParent(testRoot.transform, false);
            rigGo.transform.position = anchors.Nest.position;
            rigRefs = rigGo.AddComponent<PlayerRigRefs>();
            rigRefs.Root = rigGo.transform;

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(rigGo.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            headGo.transform.localRotation = Quaternion.identity;
            rigRefs.Head = headGo.transform;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabPath);
            Assert.IsNotNull(prefab, $"Missing Drone prefab at {DronePrefabPath}");
            GameObject droneGo = Object.Instantiate(prefab, testRoot.transform);
            modeController = droneGo.GetComponent<DroneModeController>();
            flight = droneGo.GetComponent<DroneFlightController>();

            Assert.IsNotNull(modeController);
            Assert.IsNotNull(flight, "DroneFlightController must be wired on Drone.prefab");
            Assert.IsNotNull(flight.Config, "DroneFlightConfig must be wired on DroneFlightController");

            modeController.FadeDurationSeconds = 0f;
            modeController.SetReferences(rigRefs, anchors);
            flight.SetReferences(rigRefs, mapBounds);
        }

        [TearDown]
        public void TearDown()
        {
            if (testRoot != null)
            {
                Object.DestroyImmediate(testRoot);
            }

            GameSignals.Reset();
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        private GameObject CreateBox(string name, Vector3 pos, Vector3 scale, Quaternion? rot = null)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(testRoot.transform, false);
            box.transform.position = pos;
            box.transform.localScale = scale;
            if (rot.HasValue) box.transform.rotation = rot.Value;
            return box;
        }

        private void SimulateSteps(Vector2 left, Vector2 right, int steps, float dt = 0.02f)
        {
            for (int i = 0; i < steps; i++)
            {
                flight.StepFlight(left, right, dt);
            }
        }

        [UnityTest]
        public IEnumerator SticksDoNothing_InTowerMode()
        {
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);

            Vector3 startPos = flight.transform.position;
            Quaternion startRot = flight.transform.rotation;

            flight.SetSimulatedInput(new Vector2(1f, 1f), new Vector2(1f, 1f));
            for (int i = 0; i < 15; i++)
            {
                yield return null;
            }

            Assert.Less(Vector3.Distance(startPos, flight.transform.position), 0.0001f,
                "Sticks must not move the drone in tower mode");
            Assert.Less(Quaternion.Angle(startRot, flight.transform.rotation), 0.001f,
                "Sticks must not snap-turn the drone in tower mode");
            Assert.AreEqual(0f, flight.Velocity.magnitude, 0.0001f);
        }

        [UnityTest]
        public IEnumerator LeftStick_MovesRelativeToHeadLook_AndReaches8msWithAccelDecel()
        {
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(modeController.ToggleMode());
            Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);

            // Look 90 deg right (+X)
            rigRefs.Head.rotation = Quaternion.Euler(0f, 90f, 0f);
            Vector3 startPos = flight.transform.position;

            // Push left stick forward for 0.15 s (half accel time) -> partial speed
            SimulateSteps(new Vector2(0f, 1f), Vector2.zero, 7, 0.02f);
            Assert.Greater(flight.HorizontalSpeed, 2f);
            Assert.Less(flight.HorizontalSpeed, 7.5f, "Acceleration should ramp over ~0.3 s, not instant");

            // Continue to 0.5 s total -> reaches top speed 8 m/s along +X
            SimulateSteps(new Vector2(0f, 1f), Vector2.zero, 20, 0.02f);
            Assert.AreEqual(8f, flight.HorizontalSpeed, 0.1f, "Top horizontal speed must be 8 m/s");
            Assert.Greater(flight.transform.position.x - startPos.x, 2f, "Forward stick while looking +X moves along +X");
            Assert.AreEqual(startPos.z, flight.transform.position.z, 0.15f);

            // Release stick -> decelerates smoothly to 0 in ~0.3 s
            SimulateSteps(Vector2.zero, Vector2.zero, 7, 0.02f);
            Assert.Greater(flight.HorizontalSpeed, 0.5f, "Deceleration should ramp over ~0.3 s");
            SimulateSteps(Vector2.zero, Vector2.zero, 20, 0.02f);
            Assert.AreEqual(0f, flight.HorizontalSpeed, 0.05f, "Drone must come to a full stop after ~0.3 s");
        }

        [UnityTest]
        public IEnumerator RightStick_ChangesAltitudeAt4ms_AndSnapTurns30Degrees()
        {
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(modeController.ToggleMode());

            float startY = flight.transform.position.y;
            float startYaw = flight.transform.eulerAngles.y;

            // Right stick up -> climbs at 4 m/s
            SimulateSteps(Vector2.zero, new Vector2(0f, 1f), 25, 0.02f);
            Assert.AreEqual(4f, flight.VerticalSpeed, 0.1f, "Top vertical speed must be 4 m/s");
            Assert.Greater(flight.transform.position.y - startY, 1f);

            // Right stick right -> single 30 deg snap turn (holding does NOT spin continuously)
            SimulateSteps(Vector2.zero, new Vector2(0.9f, 0f), 10, 0.02f);
            float deltaYaw = Mathf.DeltaAngle(startYaw, flight.transform.eulerAngles.y);
            Assert.AreEqual(30f, deltaYaw, 0.1f, "Right stick X must snap-turn exactly 30 degrees once");

            // Center stick to re-arm, then snap left -> returns to startYaw
            SimulateSteps(Vector2.zero, Vector2.zero, 2, 0.02f);
            SimulateSteps(Vector2.zero, new Vector2(-0.9f, 0f), 5, 0.02f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(startYaw, flight.transform.eulerAngles.y), 0.1f,
                "Left snap-turn after centering must turn -30 degrees");
        }

        [UnityTest]
        public IEnumerator Drone_SlidesAlongWalls_AndPassesThrough120cmDoorwayAndWindow()
        {
            // Build a 1.2 m doorway at z=4 (gap x in [-0.6, +0.6], y in [0, 2.4])
            CreateBox("DoorLeft", new Vector3(-2.6f, 2f, 4f), new Vector3(4f, 4f, 0.4f));
            CreateBox("DoorRight", new Vector3(2.6f, 2f, 4f), new Vector3(4f, 4f, 0.4f));
            CreateBox("DoorLintel", new Vector3(0f, 3.2f, 4f), new Vector3(1.2f, 1.6f, 0.4f));

            // Build a 1.2 m x 1.2 m window at z=8 (x in [-0.6, +0.6], y in [1.2, 2.4])
            CreateBox("WinLeft", new Vector3(-2.6f, 2f, 8f), new Vector3(4f, 4f, 0.4f));
            CreateBox("WinRight", new Vector3(2.6f, 2f, 8f), new Vector3(4f, 4f, 0.4f));
            CreateBox("WinSill", new Vector3(0f, 0.6f, 8f), new Vector3(1.2f, 1.2f, 0.4f));
            CreateBox("WinHeader", new Vector3(0f, 3.2f, 8f), new Vector3(1.2f, 1.6f, 0.4f));

            // Solid wall at z=12 to verify wall collision & sliding
            CreateBox("SolidBackWall", new Vector3(0f, 3f, 12f), new Vector3(10f, 6f, 0.4f));

            yield return new WaitForFixedUpdate();
            Assert.IsTrue(modeController.ToggleMode());

            // Start aligned with doorway & window at (0, 1.85, 0) looking +Z
            flight.transform.position = new Vector3(0f, 1.85f, 0f);
            rigRefs.Head.rotation = Quaternion.identity;

            // Fly straight through both 1.2 m doorway (z=4) and 1.2 m window (z=8)
            SimulateSteps(new Vector2(0f, 1f), Vector2.zero, 90, 0.02f);
            Assert.Greater(flight.transform.position.z, 9.5f,
                "Drone must fly cleanly through both 1.2 m doorway and 1.2 m window");
            Assert.Less(flight.transform.position.z, 11.6f,
                "Drone must not pass through solid back wall at z=12 (front face z=11.8, radius 0.3)");

            // Push diagonally into solid back wall (forward + right) -> must slide right along +X without stopping dead!
            float xBeforeSlide = flight.transform.position.x;
            SimulateSteps(new Vector2(0.7f, 0.7f), Vector2.zero, 40, 0.02f);
            Assert.Greater(flight.transform.position.x - xBeforeSlide, 2f,
                "Drone must slide laterally along walls instead of stopping dead");
            Assert.Less(flight.transform.position.z, 11.6f,
                "Drone must remain outside the solid wall while sliding");
        }

        [UnityTest]
        public IEnumerator Drone_StaysInsideMapBounds_AndAboveGroundClearance()
        {
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(modeController.ToggleMode());
            rigRefs.Head.rotation = Quaternion.identity;

            // Fly hard toward +Z boundary (MapBounds max.z = 20)
            flight.transform.position = new Vector3(0f, 3f, 15f);
            SimulateSteps(new Vector2(0f, 1f), Vector2.zero, 150, 0.02f);

            Bounds b = mapBounds.Bounds;
            Assert.LessOrEqual(flight.transform.position.z, b.max.z - flight.Config.collisionRadius + 0.01f,
                "Drone cannot leave MapBounds +Z");
            Assert.Less(flight.HorizontalSpeed, 0.5f, "Soft stop should taper velocity near MapBounds edge");

            // Fly hard downward toward ground (y = 0)
            flight.transform.position = new Vector3(0f, 2f, 0f);
            SimulateSteps(Vector2.zero, new Vector2(0f, -1f), 100, 0.02f);
            Assert.GreaterOrEqual(flight.transform.position.y, 0.49f,
                "Drone must stay at least 0.5 m above the ground");
        }

        [UnityTest]
        public IEnumerator DroneBody_TurnsToFaceTravelDirection_AndResumesAfterTowerSwitch()
        {
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(modeController.ToggleMode());
            rigRefs.Head.rotation = Quaternion.identity;

            // Fly right (+X) -> DroneVisuals should turn to face +X (without spinning root camera yaw)
            float rootYawBefore = flight.transform.eulerAngles.y;
            SimulateSteps(new Vector2(1f, 0f), Vector2.zero, 60, 0.02f);

            Assert.AreEqual(rootYawBefore, flight.transform.eulerAngles.y, 0.1f,
                "Strafing must not spin the drone camera root yaw");
            Assert.Greater(Vector3.Dot(flight.BodyVisuals.forward, Vector3.right), 0.9f,
                "Drone visual body must turn to face horizontal travel direction (+X)");

            Vector3 flownPos = flight.transform.position;

            // Switch to Tower and back to Drone -> must resume from exact flown position
            Assert.IsTrue(modeController.ToggleMode());
            Assert.AreEqual(PlayerMode.Tower, GameSignals.CurrentMode);
            yield return null;

            Assert.IsTrue(modeController.ToggleMode());
            Assert.AreEqual(PlayerMode.Drone, GameSignals.CurrentMode);
            yield return null;

            Assert.Less(Vector3.Distance(flownPos, flight.transform.position), 0.01f,
                "Returning to drone mode must resume from where the drone was");
        }
    }
}
