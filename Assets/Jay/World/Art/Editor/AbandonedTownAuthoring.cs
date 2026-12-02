using System;
using System.Collections.Generic;
using System.Linq;
using BlindSpot.Shared;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BlindSpot.Jay.World.Art.Editor
{
    /// <summary>Render-only WLD-04 dressing. Existing collider objects and thin wood stay authoritative.</summary>
    public static class AbandonedTownAuthoring
    {
        public const string Root = "Assets/Jay/World/Art";
        public const string TownPath = "Assets/Amit/World/Prefabs/Town.prefab";
        public const string SandboxPath = Root + "/Scenes/AbandonedTownSandbox.unity";
        const string ArtPath = Root + "/Prefabs/AbandonedTownArt.prefab";
        const string NavPath = Root + "/Navigation/TownArt_NavMesh.asset";
        static readonly Dictionary<string, Batch> batches = new Dictionary<string, Batch>();
        static Mesh cube, disc;
        static Material stone, plaster, timber, roof, iron;
        static string region;

        [MenuItem("Blind Spot/Jay/World/Build Abandoned Town Art (WLD-04)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Build town art in Edit Mode.");
            foreach (string folder in new[] { "Meshes", "Materials", "Prefabs", "Navigation", "Scenes" })
                EnsureFolder(Root + "/" + folder);
            stone = LoadMaterial("Mat_Stone"); timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Jay/World/Materials/ThinWoodPlanks.mat"); roof = LoadMaterial("Mat_Roof");
            plaster = MaterialAsset("WeatheredMasonry", stone, new Color(0.53f, 0.49f, 0.40f));
            plaster.SetTexture("_BaseMap", null);
            plaster.SetTexture("_BumpMap", null);
            plaster.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(plaster); AssetDatabase.SaveAssetIfDirty(plaster);
            timber.SetColor("_BaseColor", new Color(.48f, .45f, .39f));
            timber.SetFloat("_Smoothness", .06f);
            EditorUtility.SetDirty(timber); AssetDatabase.SaveAssetIfDirty(timber);
            iron = MaterialAsset("OxidizedIron", roof, new Color(0.075f, 0.105f, 0.10f));
            cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            disc = DiscMesh();
            var bevel = BeveledBlock();
            var lowRoof = LowRoof();
            batches.Clear();
            var town = PrefabUtility.LoadPrefabContents(TownPath);
            var contract = GameplayContract(town);
            var art = new GameObject("AbandonedTownArt");
            try
            {
                var oldArt = town.transform.Find("AbandonedTownArt");
                if (oldArt) Object.DestroyImmediate(oldArt.gameObject);
                // Replace only render meshes/materials on the original objects. Never rebuild collider GOs.
                foreach (var renderer in town.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.sharedMaterial == stone && !renderer.name.StartsWith("Perimeter_") && !renderer.name.StartsWith("GateWall_"))
                        renderer.sharedMaterial = plaster;
                    if (renderer.name == "ClockTowerSpire" || renderer.transform.parent && renderer.transform.parent.name == "ClockTowerSpire")
                        renderer.sharedMaterial = roof;
                    if (renderer.name.StartsWith("Perimeter_", StringComparison.Ordinal))
                        renderer.GetComponent<MeshFilter>().sharedMesh = WorldUvCube(renderer.name, renderer.transform.localScale);
                    if (renderer.name.StartsWith("StoneBlock_", StringComparison.Ordinal))
                    {
                        region = Region(renderer.transform.position);
                        if (renderer.name.EndsWith("_Roof", StringComparison.Ordinal))
                            renderer.GetComponent<MeshFilter>().sharedMesh = lowRoof;
                        else
                        {
                            renderer.GetComponent<MeshFilter>().sharedMesh = bevel;
                            renderer.sharedMaterial = plaster;
                            Building(renderer.transform.position, renderer.transform.localScale);
                        }
                    }
                }
                region = "Tower";
                Tower();
                foreach (var r in town.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("ClockFace_")))
                    r.enabled = false; // Original clock placeholder has no collider or gameplay reference.
                foreach (var gate in town.GetComponentsInChildren<BoxCollider>().Where(c => c.name.StartsWith("GateWall_")))
                {
                    region = Region(gate.transform.position);
                    var p = gate.transform.position; var s = gate.transform.localScale;
                    Box(stone, p + Vector3.up * (s.y / 2f - 0.12f), new Vector3(s.x, .24f, s.z + .12f));
                    for (float x = -s.x / 2f + 1f; x < s.x / 2f; x += 2.4f)
                        Box(stone, p + new Vector3(x, 0f, -s.z / 2f - .03f), new Vector3(.24f, s.y, .15f));
                }
                // Dress the existing wagons inside their unchanged collider envelopes.
                foreach (var cart in town.GetComponentsInChildren<BoxCollider>().Where(c => c.name.StartsWith("Cart_")))
                {
                    region = Region(cart.transform.position);
                    foreach (var r in cart.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
                    Wagon(cart.bounds);
                }
                foreach (float x in new[] { -39f, 39f })
                {
                    region = x < 0 ? "West" : "East";
                    foreach (float z in new[] { 20f, 49f })
                    {
                        // Fascias sit above the window and doorway openings; plank gaps remain visible.
                        Box(timber, new Vector3(x, 5.40f, z - 11.04f), new Vector3(10f, .17f, .12f));
                        Box(timber, new Vector3(x, 5.40f, z + 11.04f), new Vector3(10f, .17f, .12f));
                    }
                }
                foreach (var batch in batches.Values) batch.Save(art.transform);
                PrefabUtility.SaveAsPrefabAsset(art, ArtPath);
                Object.DestroyImmediate(art);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ArtPath), town.scene);
                instance.transform.SetParent(town.transform, false);
                instance.name = "AbandonedTownArt";
                var surface = town.GetComponent<NavMeshSurface>();
                if (surface.useGeometry != NavMeshCollectGeometry.PhysicsColliders)
                    throw new InvalidOperationException("Town navigation must continue to use existing physics colliders.");
                surface.BuildNavMesh();
                var baked = Object.Instantiate(surface.navMeshData);
                baked.name = "TownArt_NavMesh";
                surface.RemoveData();
                var saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavPath);
                if (!saved) { AssetDatabase.CreateAsset(baked, NavPath); saved = baked; }
                else { EditorUtility.CopySerialized(baked, saved); Object.DestroyImmediate(baked); EditorUtility.SetDirty(saved); }
                surface.navMeshData = saved;
                if (GameplayContract(town) != contract)
                    throw new InvalidOperationException("Art authoring changed the gameplay contract; Town was not saved.");
                PrefabUtility.SaveAsPrefabAsset(town, TownPath);
                AssetDatabase.SaveAssetIfDirty(saved);
            }
            finally
            {
                if (art) Object.DestroyImmediate(art);
                PrefabUtility.UnloadPrefabContents(town);
                if (disc) Object.DestroyImmediate(disc);
                batches.Clear();
            }
        }

        static void Building(Vector3 center, Vector3 size)
        {
            float h = size.y;
            // Four shallow facade layers; nothing extends more than 16 cm from existing masonry.
            for (int face = 0; face < 4; face++)
            {
                Quaternion q = Quaternion.Euler(0f, face * 90f, 0f);
                float width = face % 2 == 0 ? size.x : size.z;
                float depth = face % 2 == 0 ? size.z : size.x;
                Vector3 origin = center + q * new Vector3(0f, -h / 2f, depth / 2f + .025f);
                Action<Material, Vector3, Vector3, float> panel = (m, p, s, angle) =>
                    Box(m, origin + q * p, s, q * Quaternion.Euler(0f, 0f, angle));
                panel(stone, new Vector3(0f, .24f, 0f), new Vector3(width, .46f, .10f), 0f);
                panel(stone, new Vector3(0f, h - .16f, 0f), new Vector3(width, .24f, .13f), 0f);
                for (int side = -1; side <= 1; side += 2)
                    for (float y = .85f; y < h - .25f; y += 1.25f)
                        panel(stone, new Vector3(side * (width / 2f - .23f), y, 0f), new Vector3(y % 1.5f < .8f ? .46f : .32f, .36f, .13f), 0f);
                int columns = Mathf.Max(1, Mathf.FloorToInt((width - 1.6f) / 3.8f));
                for (int floor = 0; floor < (h >= 6f ? 2 : 1); floor++)
                    for (int i = 0; i < columns; i++)
                    {
                        float x = (i - (columns - 1) / 2f) * 3.8f;
                        float y = floor == 0 ? 2.05f : h - 1.55f;
                        Window(panel, x, y, i + floor + face);
                    }
                // Exposed masonry where plaster has fallen away; irregular low-profile patches.
                for (int patch = 0; patch < 4; patch++)
                {
                    float px = (patch % 2 == 0 ? -1f : 1f) * (width / 2f - .78f);
                    float py = patch < 2 ? 1.15f : h - .85f;
                    panel(stone, new Vector3(px, py, .01f), new Vector3(.77f, .36f, .055f), patch * 4f - 6f);
                    panel(stone, new Vector3(px + .13f, py + .25f, .01f), new Vector3(.40f, .16f, .055f), 0f);
                }
                // Broken stone and timber stay on the facade ledge, clear of movement space.
                for (int i = 0; i < 3; i++)
                {
                    float x = (i - 1) * Mathf.Min(width * .30f, 3f);
                    panel(i == 1 ? timber : stone, new Vector3(x, .10f, .17f), new Vector3(.58f + i * .12f, .16f, .42f), i * 9f - 7f);
                }
            }
            // Low pitched roof stays in the greybox roof's original half-metre envelope.
            Box(roof, center + new Vector3(0f, h / 2f + .37f, 0f), new Vector3(size.x + .55f, .10f, .16f));
        }

        static void Window(Action<Material, Vector3, Vector3, float> p, float x, float y, int variant)
        {
            p(iron, new Vector3(x, y, .045f), new Vector3(1.10f, 1.55f, .025f), 0f);
            p(timber, new Vector3(x - .59f, y, .075f), new Vector3(.11f, 1.72f, .075f), 0f);
            p(timber, new Vector3(x + .59f, y, .075f), new Vector3(.11f, 1.72f, .075f), 0f);
            p(timber, new Vector3(x, y + .84f, .075f), new Vector3(1.32f, .13f, .09f), 0f);
            p(stone, new Vector3(x, y - .84f, .065f), new Vector3(1.4f, .15f, .13f), 0f);
            p(timber, new Vector3(x, y - .35f, .105f), new Vector3(1.17f, .22f, .07f), variant % 2 == 0 ? 9f : -8f);
            p(timber, new Vector3(x + .05f, y + .19f, .11f), new Vector3(1.10f, .23f, .07f), variant % 3 == 0 ? -19f : 13f);
            if (variant % 3 == 1)
                p(timber, new Vector3(x + .24f, y + .50f, .12f), new Vector3(.65f, .19f, .065f), -26f);
            // Crossbar visible in the empty parts makes broken/boarded windows legible from the drone.
            p(iron, new Vector3(x, y, .065f), new Vector3(.055f, 1.55f, .03f), 0f);
        }

        static void Tower()
        {
            for (int face = 0; face < 4; face++)
            {
                Quaternion q = Quaternion.Euler(0f, face * 90f, 0f);
                for (int side = -1; side <= 1; side += 2)
                    for (float y = .5f; y < 14.4f; y += 1.05f)
                        Box(stone, q * new Vector3(side * 4.72f, y, 5.015f), new Vector3(.54f, .45f, .13f), q);
                foreach (float y in new[] { .25f, 7.3f, 14.25f })
                    Box(stone, q * new Vector3(0f, y, 5.02f), new Vector3(10.1f, .22f, .16f), q);
                // Keep the rear stair annex and its openings untouched.
                if (face == 2) continue;
                Vector3 c = q * new Vector3(0f, 11f, 5.115f);
                Add(plaster, disc, Matrix4x4.TRS(c, q, new Vector3(1.7f, 1.7f, .05f)));
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    Box(iron, c + q * new Vector3(Mathf.Sin(a) * 1.4f, Mathf.Cos(a) * 1.4f, .05f),
                        new Vector3(.09f, i % 3 == 0 ? .30f : .18f, .04f), q * Quaternion.Euler(0f, 0f, -i * 30f));
                }
                Box(iron, c + q * new Vector3(-.31f, .26f, .08f), new Vector3(.82f, .10f, .05f), q * Quaternion.Euler(0f, 0f, -40f));
                Box(iron, c + q * new Vector3(.20f, .50f, .09f), new Vector3(.10f, 1.12f, .05f), q * Quaternion.Euler(0f, 0f, -22f));
                Add(iron, disc, Matrix4x4.TRS(c + q * Vector3.forward * .12f, q, new Vector3(.14f, .14f, .04f)));
                for (int i = 0; i < 24; i++)
                {
                    float a = i * 15f * Mathf.Deg2Rad;
                    Box(stone, c + q * new Vector3(Mathf.Sin(a) * 1.79f, Mathf.Cos(a) * 1.79f, 0f), new Vector3(.44f, .18f, .14f), q * Quaternion.Euler(0f, 0f, -i * 15f));
                }
                // Tall blind windows below the clock, on solid shaft masonry.
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = q * new Vector3(side * 2.8f, 4.4f, 5.045f);
                    Box(iron, p, new Vector3(.85f, 2.4f, .04f), q);
                    for (int i = 0; i < 3; i++)
                        Box(timber, p + Vector3.up * (i * .65f - .65f) + q * Vector3.forward * .04f,
                            new Vector3(.94f, .19f, .065f), q * Quaternion.Euler(0f, 0f, i * 6f - 5f));
                }
            }
        }

        static void Wagon(Bounds b)
        {
            // Native broken wagon geometry fits wholly within the original prop's box collider.
            Vector3 c = b.center;
            Vector3 s = b.size * .84f;
            float width = Mathf.Min(s.x, 2.4f), length = Mathf.Min(s.z, 3.2f);
            float floor = b.min.y + s.y * .37f;
            for (int i = 0; i < 5; i++)
                Box(timber, new Vector3(c.x + (i - 2) * width / 5f, floor, c.z), new Vector3(width / 5f - .04f, .13f, length * (i == 1 ? .68f : .93f)));
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < 3; i++)
                    Box(timber, new Vector3(c.x + side * width * .45f, floor + .22f + i * .24f, c.z + (i == 2 ? .23f : 0f)),
                        new Vector3(.12f, .17f, length * (i == 2 ? .6f : .91f)), Quaternion.Euler(i == 2 ? 8f : 0f, 0f, 0f));
                for (int axle = -1; axle <= 1; axle += 2)
                {
                    Vector3 w = new Vector3(c.x + side * width * .48f, b.min.y + .48f, c.z + axle * length * .29f);
                    Quaternion q = Quaternion.Euler(0f, 90f, side == -1 && axle == 1 ? 22f : 0f);
                    Add(iron, disc, Matrix4x4.TRS(w, q, new Vector3(.48f, .48f, .11f)));
                    Add(timber, disc, Matrix4x4.TRS(w + Vector3.right * side * .07f, q, new Vector3(.37f, .37f, .025f)));
                    for (int spoke = 0; spoke < 3; spoke++)
                        Box(iron, w + Vector3.right * side * .09f, new Vector3(.72f, .055f, .03f), q * Quaternion.Euler(0f, 0f, spoke * 60f));
                }
            }
            Box(timber, new Vector3(c.x, floor + .13f, c.z), new Vector3(width * .8f, .11f, .20f), Quaternion.Euler(0f, 27f, 0f));
        }

        static void Box(Material material, Vector3 p, Vector3 s, Quaternion? q = null) =>
            Add(material, cube, Matrix4x4.TRS(p, q ?? Quaternion.identity, s));
        static void Add(Material material, Mesh mesh, Matrix4x4 matrix)
        {
            string key = region + "_" + material.name;
            if (!batches.TryGetValue(key, out var batch)) batches[key] = batch = new Batch(key, material);
            batch.parts.Add(new CombineInstance { mesh = mesh, transform = matrix });
        }
        static string GameplayContract(GameObject town)
        {
            Func<Transform, string> path = t => AnimationUtility.CalculateTransformPath(t, town.transform);
            var rows = town.GetComponentsInChildren<Collider>(true).OrderBy(c => path(c.transform)).Select(c =>
                path(c.transform) + "|" + c.GetType().Name + "|" + c.transform.position.ToString("R") + "|" +
                c.transform.rotation.ToString("R") + "|" + c.transform.lossyScale.ToString("R") + "|" +
                c.enabled + "|" + c.isTrigger + "|" + c.gameObject.layer + "|" +
                AssetDatabase.GetAssetPath(c.sharedMaterial) + "|" + (c.GetComponent<PenetrableSurface>() != null) + "|" +
                (c is BoxCollider b ? b.center.ToString("R") + b.size.ToString("R") : EditorJsonUtility.ToJson(c)));
            var anchors = town.GetComponent<TowerAnchors>();
            var points = new[] { anchors.Nest, anchors.RifleMount, anchors.StairBottom, anchors.StairTop, anchors.BackApproach, anchors.DroneLaunch }
                .Concat(town.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("SpawnArea_")))
                .Select(t => path(t) + "|" + t.position.ToString("R") + "|" + t.rotation.ToString("R"));
            return string.Join("\n", rows.Concat(points)) + town.GetComponent<MapBounds>().Bounds.ToString("R");
        }
        static string Region(Vector3 p) => p.z < -5f ? "South" : p.x < -28f ? "West" : p.x > 28f ? "East" : p.x < 0f ? "PlazaWest" : "PlazaEast";
        static Material LoadMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Amit/World/Materials/" + name + ".mat");
        static Material MaterialAsset(string name, Material source, Color color)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(source) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", .08f);
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
        }
        static Mesh SaveMesh(string name, Mesh mesh)
        {
            mesh.name = name;
            mesh.RecalculateBounds();
            if (!Unwrapping.GenerateSecondaryUVSet(mesh)) throw new InvalidOperationException("UV2 unwrap failed: " + name);
            string path = Root + "/Meshes/" + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!old) { AssetDatabase.CreateAsset(mesh, path); old = mesh; }
            else { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(old); }
            AssetDatabase.SaveAssetIfDirty(old); return old;
        }
        static Mesh WorldUvCube(string name, Vector3 size)
        {
            var mesh = Object.Instantiate(cube);
            var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = Vector3.Scale(vertices[i], size);
                uv[i] = Mathf.Abs(normals[i].x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }
            mesh.uv = uv;
            return SaveMesh(name + "_Masonry", mesh);
        }
        static Mesh BeveledBlock()
        {
            var p = new[] { new Vector2(-.46f,-.5f), new Vector2(.46f,-.5f), new Vector2(.5f,-.46f), new Vector2(.5f,.46f), new Vector2(.46f,.5f), new Vector2(-.46f,.5f), new Vector2(-.5f,.46f), new Vector2(-.5f,-.46f) };
            var vertices = new List<Vector3>(); var triangles = new List<int>(); var uv = new List<Vector2>();
            for (int i = 0; i < p.Length; i++)
            {
                var a=p[i]; var b=p[(i+1)%p.Length];
                Quad(vertices,triangles,uv,new Vector3(a.x,-.5f,a.y),new Vector3(a.x,.5f,a.y),new Vector3(b.x,.5f,b.y),new Vector3(b.x,-.5f,b.y));
                int n=vertices.Count;
                vertices.AddRange(new[]{new Vector3(0,.5f,0),new Vector3(b.x,.5f,b.y),new Vector3(a.x,.5f,a.y),new Vector3(0,-.5f,0),new Vector3(a.x,-.5f,a.y),new Vector3(b.x,-.5f,b.y)});
                for(int j=0;j<6;j++){triangles.Add(n+j);uv.Add(new Vector2(vertices[n+j].x+.5f,vertices[n+j].z+.5f));}
            }
            return SaveMesh("ChamferedMasonry", MakeMesh(vertices,triangles,uv));
        }
        static Mesh LowRoof()
        {
            var v=new List<Vector3>();var t=new List<int>();var uv=new List<Vector2>();
            Vector3 a=new Vector3(-.5f,-.5f,-.5f),b=new Vector3(.5f,-.5f,-.5f),c=new Vector3(0,.5f,-.5f),d=new Vector3(-.5f,-.5f,.5f),e=new Vector3(.5f,-.5f,.5f),f=new Vector3(0,.5f,.5f);
            Quad(v,t,uv,a,c,f,d);Quad(v,t,uv,c,b,e,f);Quad(v,t,uv,b,a,d,e);
            foreach(var p in new[]{a,b,c,e,d,f}){t.Add(v.Count);v.Add(p);uv.Add(new Vector2(p.x+.5f,p.y+.5f));}
            ReverseWinding(t);
            return SaveMesh("LowPitchedRoof",MakeMesh(v,t,uv));
        }
        static void Quad(List<Vector3> v,List<int> t,List<Vector2> uv,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            int n=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right});t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
        }
        static Mesh MakeMesh(List<Vector3> v,List<int> t,List<Vector2> uv)
        {
            var m=new Mesh();m.SetVertices(v);m.SetTriangles(t,0);m.SetUVs(0,uv);m.RecalculateNormals();return m;
        }
        static Mesh DiscMesh()
        {
            var v=new List<Vector3>();var t=new List<int>();var uv=new List<Vector2>();
            const int steps=24;
            for(int i=0;i<steps;i++)
            {
                float a=i*2f*Mathf.PI/steps,b=(i+1)*2f*Mathf.PI/steps;
                Vector3 p=new Vector3(Mathf.Cos(a),Mathf.Sin(a),.5f),q=new Vector3(Mathf.Cos(b),Mathf.Sin(b),.5f);
                int n=v.Count;
                v.AddRange(new[]{new Vector3(0,0,.5f),q,p,new Vector3(0,0,-.5f),new Vector3(p.x,p.y,-.5f),new Vector3(q.x,q.y,-.5f)});
                for(int j=0;j<6;j++){t.Add(n+j);uv.Add(new Vector2(v[n+j].x*.5f+.5f,v[n+j].y*.5f+.5f));}
                Quad(v,t,uv,p,q,new Vector3(q.x,q.y,-.5f),new Vector3(p.x,p.y,-.5f));
            }
            ReverseWinding(t);
            return MakeMesh(v,t,uv);
        }
        static void ReverseWinding(List<int> triangles)
        {
            for(int i=0;i<triangles.Count;i+=3){int a=triangles[i];triangles[i]=triangles[i+2];triangles[i+2]=a;}
        }
        sealed class Batch
        {
            readonly string name;readonly Material material;
            public readonly List<CombineInstance> parts=new List<CombineInstance>();
            public Batch(string name,Material material){this.name=name;this.material=material;}
            public void Save(Transform parent)
            {
                var mesh=new Mesh {indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(parts.ToArray(),true,true);
                var saved=SaveMesh(name,mesh);
                var go=new GameObject(name);go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=saved;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.receiveGI=ReceiveGI.Lightmaps;
                GameObjectUtility.SetStaticEditorFlags(go,StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic|StaticEditorFlags.OccluderStatic|StaticEditorFlags.ContributeGI);
            }
        }
        static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            int slash=path.LastIndexOf('/');EnsureFolder(path.Substring(0,slash));AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1));
        }

        [MenuItem("Blind Spot/Jay/World/Open Abandoned Town Sandbox (WLD-04)")]
        public static void CreateSandbox()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Use Edit Mode.");
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save current scene changes first.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TownPath),scene);
            var camera=Object.FindAnyObjectByType<Camera>();
            camera.transform.SetPositionAndRotation(new Vector3(0,16.6f,3.8f),Quaternion.Euler(17f,0f,0f));camera.fieldOfView=90f;camera.farClipPlane=250f;
            var sun=Object.FindAnyObjectByType<Light>();sun.transform.rotation=Quaternion.Euler(42f,235f,0f);sun.intensity=1.25f;
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.68f,.72f);RenderSettings.fog=false;
            EditorSceneManager.SaveScene(scene,SandboxPath);
        }
    }
}
