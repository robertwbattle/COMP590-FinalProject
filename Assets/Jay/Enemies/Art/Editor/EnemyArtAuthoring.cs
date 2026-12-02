using System;
using System.Collections.Generic;
using System.Linq;
using BlindSpot.Enemies;
using BlindSpot.Shared;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BlindSpot.Jay.Enemies.Art.Editor
{
    /// <summary>Original faceted humanoid, skeletal clips and nested art prefab for ENM-05.</summary>
    public static class EnemyArtAuthoring
    {
        public const string Root = "Assets/Jay/Enemies/Art";
        public const string EnemyPath = "Assets/Amit/Enemies/Prefabs/Enemy.prefab";
        public const string ModelPath = Root + "/Prefabs/TownHumanoid.prefab";
        public const string SandboxPath = Root + "/Scenes/EnemyArtSandbox.unity";
        static readonly Color Coat = new Color(.27f,.34f,.28f);
        static readonly Color Trousers = new Color(.17f,.20f,.23f);
        static readonly Color Skin = new Color(.64f,.49f,.36f);
        static readonly Color Leather = new Color(.11f,.085f,.065f);
        static readonly Color Hair = new Color(.095f,.073f,.057f);
        static readonly Color Eyes = new Color(.055f,.052f,.044f);
        const int EnemyLayer = 7;

        [MenuItem("Blind Spot/Jay/Enemies/Build Enemy Model and Animations (ENM-05)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build enemy art in Edit Mode.");
            foreach (string f in new[] { "Meshes", "Materials", "Animations", "Prefabs", "Scenes" }) Folder(Root + "/" + f);
            var model = new GameObject("TownHumanoid") { layer = EnemyLayer };
            try
            {
                var bones = new List<Transform>();
                Transform rig = Child("Rig", model.transform, Vector3.zero);
                Transform hips = Bone("Hips", rig, new Vector3(0,.92f,0), bones);
                Transform spine = Bone("Spine", hips, new Vector3(0,.22f,0), bones);
                Transform chest = Bone("Chest", spine, new Vector3(0,.22f,0), bones);
                Transform neck = Bone("Neck", chest, new Vector3(0,.15f,0), bones);
                Transform head = Bone("Head", neck, new Vector3(0,.10f,0), bones);
                var mesh = new Sculpt(bones);
                mesh.Tube(Coat, new[] {
                    new Ring(new Vector3(0,.91f,0),.205f,.14f,Weight(0)),
                    new Ring(new Vector3(0,1.11f,0),.18f,.13f,Weight(1)),
                    new Ring(new Vector3(0,1.35f,0),.24f,.15f,Weight(2)),
                    new Ring(new Vector3(0,1.44f,0),.25f,.13f,Weight(2)),
                    new Ring(new Vector3(0,1.51f,0),.075f,.07f,Weight(3)) });
                mesh.Tube(Trousers, new[] {
                    new Ring(new Vector3(0,.85f,0),.185f,.12f,Weight(0)),
                    new Ring(new Vector3(0,.98f,0),.195f,.13f,Weight(0)) });
                mesh.Tube(Leather, new[] {
                    new Ring(new Vector3(0,.95f,0),.199f,.139f,Weight(0)),
                    new Ring(new Vector3(0,.99f,0),.199f,.139f,Weight(0)) });
                mesh.Box(new Vector3(0,.971f,.14f),new Vector3(.055f,.045f,.02f),new Color(.44f,.40f,.30f),Weight(0));
                mesh.Tube(Skin, new[] {
                    new Ring(new Vector3(0,1.48f,0),.061f,.06f,Weight(3)),
                    new Ring(new Vector3(0,1.60f,0),.061f,.06f,Weight(4)) });
                mesh.Tube(Skin, new[] {
                    new Ring(new Vector3(0,1.565f,.005f),.067f,.066f,Weight(4)),
                    new Ring(new Vector3(0,1.65f,0),.105f,.101f,Weight(4)),
                    new Ring(new Vector3(0,1.735f,0),.12f,.112f,Weight(4)),
                    new Ring(new Vector3(0,1.805f,-.007f),.103f,.095f,Weight(4)),
                    new Ring(new Vector3(0,1.835f,-.012f),.06f,.058f,Weight(4)) });
                mesh.Tube(Hair, new[] {
                    new Ring(new Vector3(0,1.762f,-.016f),.123f,.108f,Weight(4)),
                    new Ring(new Vector3(0,1.825f,-.016f),.100f,.085f,Weight(4)),
                    new Ring(new Vector3(0,1.857f,-.012f),.045f,.045f,Weight(4)) });
                foreach (float side in new[] {-1f,1f})
                {
                    mesh.Box(new Vector3(side*.043f,1.715f,.108f),new Vector3(.025f,.014f,.012f),Eyes,Weight(4));
                    mesh.Box(new Vector3(side*.043f,1.740f,.110f),new Vector3(.032f,.009f,.009f),Hair,Weight(4));
                    mesh.Tube(Skin, new[] {
                        new Ring(new Vector3(side*.115f,1.665f,-.006f),.024f,.031f,Weight(4)),
                        new Ring(new Vector3(side*.115f,1.730f,-.006f),.024f,.031f,Weight(4)) },6);
                }
                mesh.Box(new Vector3(0,1.672f,.108f),new Vector3(.039f,.008f,.008f),new Color(.36f,.23f,.19f),Weight(4));
                mesh.Triangle(new Vector3(-.016f,1.707f,.108f),new Vector3(0,1.681f,.145f),new Vector3(.016f,1.707f,.108f),Skin*.88f,Weight(4));
                mesh.Triangle(new Vector3(-.016f,1.707f,.108f),new Vector3(.016f,1.707f,.108f),new Vector3(0,1.723f,.108f),Skin,Weight(4));
                // Jacket placket and two worn pockets read from the tower without extra materials/textures.
                mesh.Box(new Vector3(0,1.21f,.145f),new Vector3(.022f,.37f,.018f),Coat*.65f,Weight(1,2,.35f));
                foreach(float side in new[]{-1f,1f})
                    mesh.Box(new Vector3(side*.115f,1.16f,.135f),new Vector3(.09f,.085f,.028f),Coat*.82f,Weight(1));

                foreach (int side in new[] {-1,1})
                {
                    string prefix = side < 0 ? "Left" : "Right";
                    Transform thigh = Bone(prefix+"UpperLeg",hips,new Vector3(side*.115f,-.03f,0),bones);
                    Transform knee = Bone(prefix+"LowerLeg",thigh,new Vector3(0,-.41f,0),bones);
                    Transform foot = Bone(prefix+"Foot",knee,new Vector3(0,-.38f,0),bones);
                    int a=bones.IndexOf(thigh), b=bones.IndexOf(knee), c=bones.IndexOf(foot);
                    mesh.Tube(Trousers,new[]{
                        new Ring(foot.position,.069f,.077f,Weight(c,b,.4f)),
                        new Ring(knee.position,.083f,.087f,Weight(a,b,.5f)),
                        new Ring(thigh.position,.098f,.108f,Weight(a)) });
                    mesh.Box(foot.position+new Vector3(0,-.023f,.06f),new Vector3(.15f,.135f,.28f),Leather,Weight(c));
                    Transform arm=Bone(prefix+"UpperArm",chest,new Vector3(side*.255f,.02f,0),bones);
                    Transform elbow=Bone(prefix+"LowerArm",arm,new Vector3(0,-.27f,0),bones);
                    Transform hand=Bone(prefix+"Hand",elbow,new Vector3(0,-.245f,0),bones);
                    a=bones.IndexOf(arm);b=bones.IndexOf(elbow);c=bones.IndexOf(hand);
                    mesh.Tube(Coat,new[]{
                        new Ring(hand.position+Vector3.up*.03f,.055f,.057f,Weight(b)),
                        new Ring(elbow.position,.07f,.075f,Weight(a,b,.5f)),
                        new Ring(arm.position+Vector3.up*.025f,.093f,.10f,Weight(a)) });
                    mesh.Tube(Skin,new[]{
                        new Ring(hand.position-Vector3.up*.09f,.031f,.037f,Weight(c)),
                        new Ring(hand.position-Vector3.up*.015f,.047f,.046f,Weight(c)),
                        new Ring(hand.position+Vector3.up*.04f,.033f,.034f,Weight(c)) },6);
                    Capsule(thigh,"ThighHitZone",new Vector3(0,-.205f,0),.095f,.41f,HitZoneType.Body);
                    Capsule(knee,"ShinHitZone",new Vector3(0,-.19f,0),.08f,.38f,HitZoneType.Body);
                }
                Capsule(spine,"TorsoHitZone",new Vector3(0,.07f,0),.215f,.58f,HitZoneType.Body);
                Capsule(neck,"NeckHitZone",Vector3.zero,.065f,.16f,HitZoneType.Body);
                Transform headZone=Child("HeadHitZone",head,new Vector3(0,.105f,0));
                headZone.gameObject.AddComponent<SphereCollider>().radius=.132f;
                headZone.gameObject.AddComponent<HitZone>().Zone=HitZoneType.Head;

                var savedMesh=Save(mesh.Finish(model.transform),Root+"/Meshes/TownHumanoid.asset");
                var material=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/TownHumanoid.mat");
                if(!material)
                {
                    var shader=Shader.Find("BlindSpot/Jay/Enemy Vertex Color");
                    if(!shader)throw new InvalidOperationException("Import the enemy shader first.");
                    material=new Material(shader){name="TownHumanoid"};
                    AssetDatabase.CreateAsset(material,Root+"/Materials/TownHumanoid.mat");
                }
                var renderer=Child("HumanoidMesh",model.transform,Vector3.zero).gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh=savedMesh;renderer.sharedMaterial=material;renderer.bones=bones.ToArray();renderer.rootBone=hips;
                renderer.quality=SkinQuality.Bone2;renderer.updateWhenOffscreen=true;
                // Include the whole walking and falling envelope, including poses behind the live actor.
                renderer.localBounds=new Bounds(new Vector3(0,.88f,-.45f),new Vector3(1.4f,2.1f,2.3f));
                renderer.skinnedMotionVectors=false;
                var avatar=AvatarBuilder.BuildGenericAvatar(model,"");avatar.name="TownHumanoidAvatar";
                if(!avatar.isValid)throw new InvalidOperationException("Generated skeleton avatar is invalid.");
                var savedAvatar=Save(avatar,Root+"/Animations/TownHumanoidAvatar.asset");
                var idle=Clip(model.transform,bones,"Idle",true);
                var walk=Clip(model.transform,bones,"Walk",true);
                var death=Clip(model.transform,bones,"Death",false);
                var animator=model.AddComponent<Animator>();animator.avatar=savedAvatar;
                animator.runtimeAnimatorController=Controller(idle,walk,death);
                animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.SaveAsPrefabAsset(model,ModelPath);
            }
            finally { Object.DestroyImmediate(model); }
            Integrate();
        }

        static void Integrate()
        {
            var enemy=PrefabUtility.LoadPrefabContents(EnemyPath);
            try
            {
                var visuals=enemy.transform.Find("Visuals");
                if(!visuals)throw new InvalidOperationException("Enemy visual root is missing.");
                foreach(Transform child in visuals.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath),enemy.scene);
                model.transform.SetParent(visuals,false);
                var so=new SerializedObject(enemy.GetComponent<EnemyController>());
                so.FindProperty("animator").objectReferenceValue=model.GetComponent<Animator>();
                var rs=model.GetComponentsInChildren<Renderer>(true);
                var list=so.FindProperty("renderers");list.arraySize=rs.Length;
                for(int i=0;i<rs.Length;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=rs[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(enemy,EnemyPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(enemy); }
        }

        static AnimationClip Clip(Transform root,List<Transform> bones,string name,bool loop)
        {
            var clip=new AnimationClip{name=name,frameRate=30f,wrapMode=loop?WrapMode.Loop:WrapMode.ClampForever};
            foreach(var bone in bones)
            {
                string path=AnimationUtility.CalculateTransformPath(bone,root);
                var positions=new[]{new AnimationCurve(),new AnimationCurve(),new AnimationCurve()};
                var rotations=new[]{new AnimationCurve(),new AnimationCurve(),new AnimationCurve(),new AnimationCurve()};
                for(int i=0;i<=30;i++)
                {
                    float t=i/30f, phase=t*2f*Mathf.PI;
                    Vector3 p=bone.localPosition;Vector3 e=Vector3.zero;
                    bool left=bone.name.StartsWith("Left");float gait=Mathf.Sin(phase+(left?0f:Mathf.PI));
                    if(name=="Idle")
                    {
                        if(bone.name=="Hips")p.y+=Mathf.Sin(phase)*.007f;
                        if(bone.name=="Chest")e.x=Mathf.Sin(phase)*.7f;
                        if(bone.name=="Head")e.y=Mathf.Sin(phase)*1.4f;
                    }
                    else if(name=="Walk")
                    {
                        if(bone.name=="Hips"){p.y-=Mathf.Abs(Mathf.Sin(phase))*.09f;e.z=Mathf.Sin(phase)*1.8f;}
                        if(bone.name=="Chest"){e.x=3f;e.y=Mathf.Sin(phase)*-4f;}
                        if(bone.name=="Head")e.y=Mathf.Sin(phase)*2f;
                        if(bone.name.EndsWith("UpperLeg"))e.x=-gait*28f;
                        if(bone.name.EndsWith("LowerLeg"))e.x=Mathf.Max(0f,-gait)*44f;
                        if(bone.name.EndsWith("Foot"))e.x=gait*9f-Mathf.Max(0f,-gait)*11f;
                        if(bone.name.EndsWith("UpperArm")){e.x=gait*21f;e.z=left?-5f:5f;}
                        if(bone.name.EndsWith("LowerArm"))e.x=-12f-Mathf.Max(0f,gait)*10f;
                    }
                    else
                    {
                        float fall=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.82f));
                        if(bone.name=="Hips"){p.y=Mathf.Lerp(p.y,.24f,fall);p.z=-.37f*fall;e.x=-83f*fall;}
                        if(bone.name=="Chest")e.x=14f*fall;
                        if(bone.name=="Head")e.x=12f*fall;
                        if(bone.name.EndsWith("UpperLeg"))e.x=-18f*fall;
                        if(bone.name.EndsWith("LowerLeg"))e.x=26f*fall;
                        if(bone.name.EndsWith("UpperArm")){e.x=-24f*fall;e.z=(left?-32f:32f)*fall;}
                        if(bone.name.EndsWith("LowerArm"))e.x=-20f*fall;
                    }
                    Quaternion q=Quaternion.Euler(e);
                    for(int axis=0;axis<3;axis++)positions[axis].AddKey(t,p[axis]);
                    for(int axis=0;axis<4;axis++)rotations[axis].AddKey(t,q[axis]);
                }
                for(int axis=0;axis<3;axis++)AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(Transform),"m_LocalPosition."+"xyz"[axis]),positions[axis]);
                for(int axis=0;axis<4;axis++)AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(Transform),"m_LocalRotation."+"xyzw"[axis]),rotations[axis]);
            }
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=loop;AnimationUtility.SetAnimationClipSettings(clip,settings);
            clip.EnsureQuaternionContinuity();
            return Save(clip,Root+"/Animations/"+name+".anim");
        }

        static AnimatorController Controller(AnimationClip idle,AnimationClip walk,AnimationClip death)
        {
            string path=Root+"/Animations/TownHumanoid.controller";
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if(!controller)controller=AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.parameters=new[]{
                new AnimatorControllerParameter{name="MoveSpeed",type=AnimatorControllerParameterType.Float},
                new AnimatorControllerParameter{name="WalkRate",type=AnimatorControllerParameterType.Float,defaultFloat=1f},
                new AnimatorControllerParameter{name="Dead",type=AnimatorControllerParameterType.Bool}};
            var sm=controller.layers[0].stateMachine;
            Func<string,AnimatorState> state=n=>sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name==n)??sm.AddState(n);
            var a=state("Idle");var b=state("Walk");var c=state("Death");a.motion=idle;b.motion=walk;c.motion=death;
            b.speedParameter="WalkRate";b.speedParameterActive=true;sm.defaultState=a;
            foreach(var s in new[]{a,b,c})foreach(var t in s.transitions)s.RemoveTransition(t);
            foreach(var t in sm.anyStateTransitions)sm.RemoveAnyStateTransition(t);
            var move=a.AddTransition(b);move.hasExitTime=false;move.duration=.10f;move.AddCondition(AnimatorConditionMode.Greater,.08f,"MoveSpeed");
            var stop=b.AddTransition(a);stop.hasExitTime=false;stop.duration=.15f;stop.AddCondition(AnimatorConditionMode.Less,.08f,"MoveSpeed");
            var die=sm.AddAnyStateTransition(c);die.hasExitTime=false;die.duration=.05f;die.canTransitionToSelf=false;die.AddCondition(AnimatorConditionMode.If,0f,"Dead");
            EditorUtility.SetDirty(controller);AssetDatabase.SaveAssetIfDirty(controller);return controller;
        }

        [MenuItem("Blind Spot/Jay/Enemies/Open Enemy Art Sandbox (ENM-05)")]
        public static void CreateSandbox()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Use Edit Mode.");
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save current scene changes first.");
            Folder(Root+"/Scenes");
            if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(SandboxPath))
                if(!AssetDatabase.CopyAsset("Assets/Amit/Enemies/Scenes/EnemyNavigationSandbox.unity",SandboxPath))throw new InvalidOperationException("Could not copy the navigation sandbox.");
            var scene=EditorSceneManager.OpenScene(SandboxPath);
            var preview=scene.GetRootGameObjects().FirstOrDefault(go=>go.name=="ModelPreview");
            if(!preview)
            {
                preview=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPath),scene);
                preview.name="ModelPreview";preview.transform.position=new Vector3(-12,0,-16);
                EditorSceneManager.SaveScene(scene);
            }
            Selection.activeGameObject=preview;
            var view=SceneView.lastActiveSceneView;
            if(view){view.sceneLighting=true;view.orthographic=false;view.LookAtDirect(preview.transform.position+Vector3.up*.95f,Quaternion.Euler(7,205,0),1.4f);view.Repaint();}
        }
        static void Capsule(Transform parent,string name,Vector3 center,float radius,float height,HitZoneType zone)
        {
            var go=Child(name,parent,Vector3.zero).gameObject;
            var c=go.AddComponent<CapsuleCollider>();c.center=center;c.radius=radius;c.height=height;
            go.AddComponent<HitZone>().Zone=zone;
        }
        static Transform Child(string name,Transform parent,Vector3 position)
        {
            var go=new GameObject(name){layer=EnemyLayer};go.transform.SetParent(parent,false);go.transform.localPosition=position;return go.transform;
        }
        static Transform Bone(string name,Transform parent,Vector3 position,List<Transform> bones)
        {
            var b=Child(name,parent,position);bones.Add(b);return b;
        }
        static BoneWeight Weight(int bone,int other=-1,float otherWeight=0)
        {
            return new BoneWeight{boneIndex0=bone,weight0=1f-otherWeight,boneIndex1=other<0?bone:other,weight1=otherWeight};
        }
        static T Save<T>(T value,string path) where T:Object
        {
            var old=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!old){AssetDatabase.CreateAsset(value,path);old=value;}
            else{EditorUtility.CopySerialized(value,old);Object.DestroyImmediate(value);EditorUtility.SetDirty(old);}
            AssetDatabase.SaveAssetIfDirty(old);return old;
        }
        static void Folder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;int slash=path.LastIndexOf('/');Folder(path.Substring(0,slash));AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1));
        }
        readonly struct Ring
        {
            public readonly Vector3 center;public readonly float x,z;public readonly BoneWeight weight;
            public Ring(Vector3 center,float x,float z,BoneWeight weight){this.center=center;this.x=x;this.z=z;this.weight=weight;}
        }
        sealed class Sculpt
        {
            readonly List<Transform> bones;
            readonly List<Vector3> vertices=new List<Vector3>();
            readonly List<int> triangles=new List<int>();
            readonly List<Color> colors=new List<Color>();
            readonly List<BoneWeight> weights=new List<BoneWeight>();
            public Sculpt(List<Transform> bones){this.bones=bones;}
            void Vertex(Vector3 p,Color color,BoneWeight w){vertices.Add(p);colors.Add(color);weights.Add(w);}
            public void Triangle(Vector3 a,Vector3 b,Vector3 c,Color color,BoneWeight w)
            {
                int n=vertices.Count;Vertex(a,color,w);Vertex(b,color,w);Vertex(c,color,w);triangles.AddRange(new[]{n,n+1,n+2});
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,BoneWeight wa,BoneWeight wb)
            {
                int n=vertices.Count;Vertex(a,color,wa);Vertex(b,color,wa);Vertex(c,color,wb);Vertex(d,color,wb);triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            public void Tube(Color color,Ring[] rings,int sides=8)
            {
                Array.Sort(rings,(a,b)=>a.center.y.CompareTo(b.center.y));
                Func<Ring,int,Vector3> point=(r,i)=>r.center+new Vector3(Mathf.Sin((i+.5f)*2f*Mathf.PI/sides)*r.x,0,Mathf.Cos((i+.5f)*2f*Mathf.PI/sides)*r.z);
                for(int j=0;j<rings.Length-1;j++)for(int i=0;i<sides;i++)
                    Quad(point(rings[j],i),point(rings[j],i+1),point(rings[j+1],i+1),point(rings[j+1],i),color,rings[j].weight,rings[j+1].weight);
                for(int i=0;i<sides;i++)
                {
                    Triangle(rings[0].center,point(rings[0],i+1),point(rings[0],i),color*.93f,rings[0].weight);
                    var top=rings[rings.Length-1];Triangle(top.center,point(top,i),point(top,i+1),color,top.weight);
                }
            }
            public void Box(Vector3 center,Vector3 size,Color color,BoneWeight weight)
            {
                Vector3 h=size*.5f;
                Func<float,float,float,Vector3> p=(x,y,z)=>center+Vector3.Scale(new Vector3(x,y,z),h);
                Quad(p(-1,-1,1),p(1,-1,1),p(1,1,1),p(-1,1,1),color,weight,weight);
                Quad(p(1,-1,-1),p(-1,-1,-1),p(-1,1,-1),p(1,1,-1),color,weight,weight);
                Quad(p(1,-1,1),p(1,-1,-1),p(1,1,-1),p(1,1,1),color,weight,weight);
                Quad(p(-1,-1,-1),p(-1,-1,1),p(-1,1,1),p(-1,1,-1),color,weight,weight);
                Quad(p(-1,1,1),p(1,1,1),p(1,1,-1),p(-1,1,-1),color,weight,weight);
                Quad(p(-1,-1,-1),p(1,-1,-1),p(1,-1,1),p(-1,-1,1),color,weight,weight);
            }
            public Mesh Finish(Transform root)
            {
                var m=new Mesh{name="TownHumanoid"};m.SetVertices(vertices);m.SetTriangles(triangles,0);m.SetColors(colors);m.boneWeights=weights.ToArray();
                m.bindposes=bones.Select(b=>b.worldToLocalMatrix*root.localToWorldMatrix).ToArray();m.RecalculateNormals();m.RecalculateBounds();return m;
            }
        }
    }
}
