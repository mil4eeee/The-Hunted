using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using Object=UnityEngine.Object;

namespace TheHunted.NoiseTools
{
    public static class NoiseSetup
    {
        const string Root="Assets/TheHunted/Noise/";
        static readonly Dictionary<NoiseKind,GameObject> parts=new();

        static Material Finish(string name,Color color,float metallic=0)
        {
            string path=Root+"Materials/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat) return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor",color);
            mat.SetFloat("_Metallic",metallic);
            mat.SetFloat("_Smoothness",.6f);
            AssetDatabase.CreateAsset(mat,path);
            return mat;
        }

        static void Piece(Transform parent,Material mat,Vector3 local,Vector3 size,bool round=false,float angle=0)
        {
            var obj=GameObject.CreatePrimitive(round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.name=mat.name;
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition=local;
            obj.transform.localRotation=Quaternion.Euler(0,angle,0);
            obj.transform.localScale=round ? new Vector3(size.x,size.y*.5f,size.z) : size;
            obj.GetComponent<MeshRenderer>().sharedMaterial=mat;
        }

        static GameObject Build(NoiseKind kind,string name,float width,float height,float radius)
        {
            string path=Root+"Prefabs/"+name+".prefab";
            var previous=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(previous) return previous;
            var obj=new GameObject(name);
            var holder=new GameObject("Placeholder").transform;
            holder.SetParent(obj.transform,false);
            var metal=Finish("Surgical steel",new Color(.57f,.66f,.68f),.62f);
            var enamel=Finish("Ivory",new Color(.82f,.81f,.68f));
            var dark=Finish("Inset",new Color(.075f,.109f,.111f));
            var glass=Finish("Sea glass",new Color(.29f,.57f,.48f),.2f);
            var band=Finish("Vermilion",new Color(.62f,.15f,.065f));
            var amber=Finish("Amber",new Color(.51f,.245f,.064f));
            void Disc(Material m,float y,float w,float h) => Piece(holder,m,Vector3.up*y,new Vector3(w,h,w),true);
            var box=obj.AddComponent<BoxCollider>();
            box.size=new Vector3(width,height,kind==NoiseKind.Tray ? .26f : width);
            if(kind==NoiseKind.BrokenGlass)
            {
                var patch=obj.AddComponent<GlassPatch>();
                patch.radius=radius;
                box.isTrigger=true;
                box.center=Vector3.up*.045f;
                box.size=new Vector3(1.32f,.12f,.89f);
                var rng=new System.Random(30);
                for(int i=0;i<33;i++)
                    Piece(holder,i%3==0 ? metal : glass,new Vector3((float)rng.NextDouble()*1.18f-.59f,
                        .004f+i*.0002f,(float)rng.NextDouble()*.74f-.37f),
                        new Vector3(.04f+i%5*.019f,.006f,.024f+i%3*.012f),false,rng.Next(180));
            }
            else
            {
                var body=obj.AddComponent<Rigidbody>();
                body.mass=kind switch { NoiseKind.Bucket=>1.1f, NoiseKind.Tray=>.55f, NoiseKind.Bottle=>.38f, _=>.16f };
                body.interpolation=RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                var prop=obj.AddComponent<NoiseProp>();
                prop.kind=kind;
                prop.itemName=name;
                prop.radius=radius;
                prop.throwable=kind!=NoiseKind.Tray && kind!=NoiseKind.Bucket;
                prop.fragile=kind==NoiseKind.Bottle;
                prop.clearance=box.size.magnitude*.5f;
                float top=height*.5f;
                if(kind==NoiseKind.Tray)
                {
                    Piece(holder,metal,Vector3.down*.02f,new Vector3(width,.02f,.26f));
                    foreach(float sign in new[]{-1f,1f})
                    {
                        Piece(holder,metal,new Vector3(sign*(width*.5f-.008f),.01f,0),new Vector3(.016f,.04f,.26f));
                        Piece(holder,metal,new Vector3(0,.01f,sign*.122f),new Vector3(width-.032f,.04f,.016f));
                    }
                }
                else if(kind==NoiseKind.Bottle)
                {
                    Disc(glass,-.05f,width,height-.1f);
                    Disc(glass,top-.05f,.055f,.10f);
                    Disc(dark,top-.002f,.06f,.009f);
                    Disc(enamel,-.038f,width+.002f,.087f);
                    Disc(band,-.06f,width+.004f,.012f);
                }
                else
                {
                    bool meds=kind==NoiseKind.Medicine;
                    Disc(meds ? amber : metal,0,width*.96f,height);
                    Disc(meds ? enamel : metal,top-.012f,width,.024f);
                    if(!meds) Disc(dark,top+.001f,width*.82f,.003f);
                    if(kind==NoiseKind.Can || meds)
                    {
                        Disc(meds ? enamel : band,-.01f,width*.98f,height*.53f);
                        Disc(meds ? band : enamel,-.023f,width,.012f);
                    }
                    if(kind==NoiseKind.Bucket) Disc(enamel,-.025f,width*.98f,.055f);
                }
            }
            var prefab=PrefabUtility.SaveAsPrefabAsset(obj,path);
            Object.DestroyImmediate(obj);
            return prefab;
        }

        [MenuItem("Tools/The Hunted/Noise/Install hospital props")]
        public static void Install()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/Hospital.unity" || SceneManager.sceneCount!=1 || scene.isDirty ||
                EditorApplication.isPlaying || GameObject.Find("Noise props"))
            {
                Debug.Log("[Noise] Install skipped. Requires clean Hospital alone without Noise props.");
                return;
            }
            var player=Object.FindAnyObjectByType<HospitalWalker>();
            var brain=Object.FindAnyObjectByType<PatientBrain>();
            if(!player || !brain) return;
            parts[NoiseKind.Can]=Build(NoiseKind.Can,"Empty can",.115f,.18f,13);
            parts[NoiseKind.Cup]=Build(NoiseKind.Cup,"Metal cup",.13f,.15f,12);
            parts[NoiseKind.Medicine]=Build(NoiseKind.Medicine,"Medicine bottle",.105f,.155f,10);
            parts[NoiseKind.Bottle]=Build(NoiseKind.Bottle,"Glass bottle",.12f,.32f,11);
            parts[NoiseKind.Tray]=Build(NoiseKind.Tray,"Surgical tray",.42f,.06f,16);
            parts[NoiseKind.Bucket]=Build(NoiseKind.Bucket,"Metal bucket",.34f,.35f,17);
            parts[NoiseKind.BrokenGlass]=Build(NoiseKind.BrokenGlass,"Broken glass",1,.01f,14);
            var group=new GameObject("Noise props").transform;
            void Place(NoiseKind kind,float x,float z)
            {
                var item=(GameObject)PrefabUtility.InstantiatePrefab(parts[kind],group);
                float y=kind==NoiseKind.BrokenGlass ? 0 : item.GetComponent<BoxCollider>().size.y*.5f+.012f;
                if(!Physics.Raycast(new Vector3(x,1.38f,z),Vector3.down,out var hit,1.5f,~0,QueryTriggerInteraction.Ignore))
                    throw new System.Exception("No support at "+x+", "+z);
                item.transform.position=new Vector3(x,hit.point.y+y,z);
                Debug.Log($"[Noise] {kind} {item.transform.position} on {hit.collider.name}");
            }

            Place(NoiseKind.Bottle,6.15f,5.25f);
            Place(NoiseKind.Medicine,1,4.8f);
            Place(NoiseKind.Can,5.65f,4.1f);
            Place(NoiseKind.Cup,17.55f,4.3f);
            Place(NoiseKind.Can,18.16f,4.3f);
            Place(NoiseKind.Bottle,28.4f,1.68f);
            Place(NoiseKind.Medicine,13.35f,11);
            Place(NoiseKind.Tray,3.95f,21.1f);
            Place(NoiseKind.Tray,13.6f,22.3f);
            Place(NoiseKind.Bucket,7.95f,13.1f);
            Place(NoiseKind.Bucket,17.45f,18.9f);
            Place(NoiseKind.Bucket,30.9f,10.2f);
            Place(NoiseKind.Bottle,19.9f,25.35f);
            Place(NoiseKind.Cup,10.85f,23);
            Place(NoiseKind.Can,7.35f,8.86f);
            Place(NoiseKind.Can,24.2f,17.63f);
            Place(NoiseKind.Medicine,2.83f,25.35f);
            Place(NoiseKind.BrokenGlass,12.4f,6.86f);
            Place(NoiseKind.BrokenGlass,15.32f,12.24f);
            Place(NoiseKind.BrokenGlass,2.63f,15.5f);
            Place(NoiseKind.BrokenGlass,22.24f,18.74f);
            Place(NoiseKind.BrokenGlass,29.35f,8.64f);
            var steps=player.gameObject.AddComponent<PlayerFootsteps>();
            steps.surfaces=new[]{new PlayerFootsteps.Surface{floorName="floor_tile_1"},
                new PlayerFootsteps.Surface{floorName="floor_tile_2"}};
            player.gameObject.AddComponent<DistractionHands>();
            brain.gameObject.AddComponent<PatientHearing>();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new System.Exception("Could not save");
            Debug.Log("[Noise] saved "+group.childCount+" placements");
        }
    }
}
