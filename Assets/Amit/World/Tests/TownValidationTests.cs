using System.Collections;
using System.Collections.Generic;
using BlindSpot.Shared;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace BlindSpot.World.Tests
{
    public class TownValidationTests
    {
        private const string TownPrefabPath = "Assets/Amit/World/Prefabs/Town.prefab";
        private GameObject townInstance;

        [TearDown]
        public void TearDown()
        {
            if (townInstance != null)
            {
                Object.DestroyImmediate(townInstance);
                townInstance = null;
            }
        }

        private GameObject SpawnTown()
        {
#if UNITY_EDITOR
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownPrefabPath);
            Assert.IsNotNull(prefab, $"Town prefab missing at {TownPrefabPath}");
            townInstance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            return townInstance;
#else
            Assert.Fail("Requires UNITY_EDITOR.");
            return null;
#endif
        }

        [UnityTest]
        public IEnumerator Town_HasAllAnchorsBoundsNavMeshAndDistinctMaterials()
        {
            GameObject town = SpawnTown();
            yield return null;

            TowerAnchors anchors = town.GetComponent<TowerAnchors>();
            Assert.IsNotNull(anchors);
            Assert.IsNotNull(anchors.Nest);
            Assert.IsNotNull(anchors.RifleMount);
            Assert.IsNotNull(anchors.StairBottom);
            Assert.IsNotNull(anchors.StairTop);
            Assert.IsNotNull(anchors.BackApproach);
            Assert.IsNotNull(anchors.DroneLaunch);

            Assert.GreaterOrEqual(anchors.Nest.position.y, 15f);
            Assert.LessOrEqual(anchors.Nest.position.y, 20f);

            MapBounds mapBounds = town.GetComponent<MapBounds>();
            Assert.IsNotNull(mapBounds);
            Bounds b = mapBounds.Bounds;

            Renderer[] renderers = town.GetComponentsInChildren<Renderer>();
            HashSet<Material> uniqueMaterials = new HashSet<Material>();
            foreach (Renderer r in renderers)
            {
                Assert.IsTrue(b.Contains(r.bounds.min) && b.Contains(r.bounds.max),
                    $"Renderer {r.name} ({r.bounds}) is outside MapBounds ({b}).");
                foreach (Material m in r.sharedMaterials)
                {
                    if (m != null) uniqueMaterials.Add(m);
                }
            }

            Assert.LessOrEqual(uniqueMaterials.Count, 8, "Keep shared material count small for Quest static batching (<150 draw calls).");

            NavMeshSurface surface = town.GetComponent<NavMeshSurface>();
            Assert.IsNotNull(surface);
            Assert.IsNotNull(surface.navMeshData, "Town prefab must carry baked NavMeshData.");
        }

        [UnityTest]
        public IEnumerator Town_SpawnAreasOccluded_OpenRoutesVisible_CoveredRoutesHidden()
        {
            GameObject town = SpawnTown();
            yield return new WaitForFixedUpdate();

            TowerAnchors anchors = town.GetComponent<TowerAnchors>();
            Vector3 nestEye = anchors.Nest.position + new Vector3(0f, 1.6f, 0f);

            // 1. Every SpawnArea_* must exist (>= 4) and be occluded from Nest eye
            List<Transform> spawns = new List<Transform>();
            foreach (Transform t in town.GetComponentsInChildren<Transform>())
            {
                if (t.name.StartsWith("SpawnArea_"))
                {
                    spawns.Add(t);
                }
            }

            Assert.GreaterOrEqual(spawns.Count, 4, "Need at least 4 SpawnArea_* markers.");
            foreach (Transform spawn in spawns)
            {
                Vector3 target = spawn.position + new Vector3(0f, 1.5f, 0f);
                bool occluded = Physics.Linecast(nestEye, target);
                Assert.IsTrue(occluded, $"Spawn area {spawn.name} at {spawn.position} should be occluded from Nest.");
            }

            // 2. Three open routes inside rifle ±60 deg front arc are clearly visible from Nest
            Vector3[] openRoutePoints =
            {
                new Vector3(0f, 1.2f, 46f),    // Center Avenue
                new Vector3(-25f, 1.2f, 44f),  // West Boulevard
                new Vector3(25f, 1.2f, 44f)    // East Boulevard
            };

            foreach (Vector3 pt in openRoutePoints)
            {
                Vector3 flatDir = new Vector3(pt.x - nestEye.x, 0f, pt.z - nestEye.z).normalized;
                float angle = Vector3.Angle(Vector3.forward, flatDir);
                Assert.LessOrEqual(angle, 60f, $"Open route point {pt} should be within rifle ±60 deg arc.");
                bool blocked = Physics.Linecast(nestEye, pt, out RaycastHit hit);
                Assert.IsFalse(blocked, $"Open route point {pt} was unexpectedly blocked by {(blocked ? hit.collider.name : "")}.");
            }

            // 3. Covered routes (West X=-39, East X=+39, Z in [12..58]) occluded from Nest for most of their length
            foreach (float coveredX in new[] { -39f, 39f })
            {
                int totalSamples = 10;
                int occludedSamples = 0;
                for (int i = 0; i < totalSamples; i++)
                {
                    float z = Mathf.Lerp(12f, 58f, i / (float)(totalSamples - 1));
                    Vector3 sample = new Vector3(coveredX, 1.5f, z);
                    if (Physics.Linecast(nestEye, sample))
                    {
                        occludedSamples++;
                    }
                }

                Assert.GreaterOrEqual(occludedSamples, 8,
                    $"Covered route X={coveredX} should be hidden from Nest for >=80% of its length (was {occludedSamples}/{totalSamples}).");
            }

            // 4. Turning around from Nest shows the stairwell opening at StairTop
            Vector3 stairTopEye = anchors.StairTop.position + new Vector3(0f, 1.2f, 0f);
            bool stairBlocked = Physics.Linecast(nestEye, stairTopEye, out RaycastHit stairHit);
            Assert.IsFalse(stairBlocked, $"View from Nest to StairTop was blocked by {(stairBlocked ? stairHit.collider.name : "")}.");
        }

        [UnityTest]
        public IEnumerator Town_NavMeshAgentReachesStairTopFromEverySpawnAreaInRoughly60s()
        {
            GameObject town = SpawnTown();
            yield return null;

            TowerAnchors anchors = town.GetComponent<TowerAnchors>();
            Vector3 stairBottom = anchors.StairBottom.position;
            Vector3 stairTop = anchors.StairTop.position;

            List<Transform> spawns = new List<Transform>();
            foreach (Transform t in town.GetComponentsInChildren<Transform>())
            {
                if (t.name.StartsWith("SpawnArea_"))
                {
                    spawns.Add(t);
                }
            }

            Assert.GreaterOrEqual(spawns.Count, 4);

            foreach (Transform spawn in spawns)
            {
                // Verify complete NavMesh path from SpawnArea_* -> StairTop
                NavMeshPath fullPath = new NavMeshPath();
                Assert.IsTrue(NavMesh.SamplePosition(spawn.position, out NavMeshHit startHit, 2f, NavMesh.AllAreas),
                    $"Spawn {spawn.name} is not on NavMesh.");
                Assert.IsTrue(NavMesh.SamplePosition(stairTop, out NavMeshHit topHit, 2f, NavMesh.AllAreas),
                    "StairTop is not on NavMesh.");

                bool calcFull = NavMesh.CalculatePath(startHit.position, topHit.position, NavMesh.AllAreas, fullPath);
                Assert.IsTrue(calcFull && fullPath.status == NavMeshPathStatus.PathComplete,
                    $"NavMesh path from {spawn.name} to StairTop is {fullPath.status} (corners={fullPath.corners.Length}).");

                // Measure path length from SpawnArea_* to StairBottom (should be ~60 s at 1.5 m/s => ~70-115 m)
                NavMeshPath toBottom = new NavMeshPath();
                Assert.IsTrue(NavMesh.SamplePosition(stairBottom, out NavMeshHit bottomHit, 2f, NavMesh.AllAreas),
                    "StairBottom is not on NavMesh.");
                bool calcBottom = NavMesh.CalculatePath(startHit.position, bottomHit.position, NavMesh.AllAreas, toBottom);
                Assert.IsTrue(calcBottom && toBottom.status == NavMeshPathStatus.PathComplete,
                    $"NavMesh path from {spawn.name} to StairBottom is {toBottom.status}.");

                float lengthMeters = ComputePathLength(toBottom.corners);
                float walkSeconds = lengthMeters / 1.5f;
                Debug.Log($"[TownValidation] {spawn.name} -> StairBottom: {lengthMeters:F1} m ({walkSeconds:F1} s at 1.5 m/s); -> StairTop total: {ComputePathLength(fullPath.corners):F1} m");

                Assert.GreaterOrEqual(walkSeconds, 45f, $"{spawn.name} is too close to StairBottom ({walkSeconds:F1} s).");
                Assert.LessOrEqual(walkSeconds, 80f, $"{spawn.name} is too far from StairBottom ({walkSeconds:F1} s).");

                // Also verify a live NavMeshAgent spawns cleanly and begins moving along the path
                GameObject agentGo = new GameObject($"TestAgent_{spawn.name}");
                agentGo.transform.position = startHit.position;
                NavMeshAgent agent = agentGo.AddComponent<NavMeshAgent>();
                agent.speed = 1.5f;
                agent.radius = 0.35f;
                agent.height = 1.8f;
                agent.SetDestination(topHit.position);

                yield return null;
                Assert.IsTrue(agent.isOnNavMesh, $"Agent at {spawn.name} not on NavMesh.");
                Assert.IsTrue(agent.hasPath || agent.pathPending);
                Object.DestroyImmediate(agentGo);
            }
        }

        private static float ComputePathLength(Vector3[] corners)
        {
            float sum = 0f;
            for (int i = 1; i < corners.Length; i++)
            {
                sum += Vector3.Distance(corners[i - 1], corners[i]);
            }

            return sum;
        }
    }
}
