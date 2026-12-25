using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using static TheHunted.EditorTools.HospitalKit;

namespace TheHunted.EditorTools
{
    internal static class HospitalBuilder
    {
        const string PathName = "Assets/Scenes/Hospital.unity";
        const string PlayerPath = "Assets/Prefabs/Player/HospitalWalker.prefab";

        [MenuItem("Tools/The Hunted/Create or Open Hospital")]
        static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(PathName))
            {
                Scene existing = SceneManager.GetSceneByPath(PathName);
                if (!existing.isLoaded)
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                    existing = EditorSceneManager.OpenScene(PathName, OpenSceneMode.Single);
                }
                SceneManager.SetActiveScene(existing);
                Debug.Log("[Hospital] Existing scene preserved. Keep only Hospital open for Play.");
                return;
            }
            var previous = SceneManager.GetActiveScene();
            bool closeSample = SceneManager.sceneCount == 1 && !previous.isDirty &&
                previous.path == "Assets/Scenes/SampleScene.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            Prepare();
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.115f,.16f,.165f);
            RenderSettings.reflectionIntensity = .12f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.025f,.048f,.052f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .043f;
            Layout();
            Spawn();
            Physics.SyncTransforms();
            if (!EditorSceneManager.SaveScene(scene, PathName)) throw new IOException(PathName);
            if (closeSample && !previous.isDirty) EditorSceneManager.CloseScene(previous, true);
            Debug.Log("[Hospital] Saved " + PathName);
            HospitalChecks.Validate();
        }

        static Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static GameObject Put(Transform group, string id, float x, float z, float yaw = 0, float y = 0)
        {
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(Parts[id], group);
            obj.transform.SetPositionAndRotation(new Vector3(x,y,z), Quaternion.Euler(0,yaw,0));
            return obj;
        }

        static void Spawn()
        {
            if (!File.Exists(PlayerPath))
            {
                var root = new GameObject("Hospital Walker");
                root.tag = "Player";
                var motor = root.AddComponent<CharacterController>();
                motor.height = 1.8f;
                motor.radius = .29f;
                motor.skinWidth = .035f;
                motor.center = Vector3.up * .9f;
                motor.stepOffset = .24f;
                var walker = root.AddComponent<HospitalWalker>();
                walker.eyes = Group("Eyes", root.transform);
                walker.eyes.localPosition = Vector3.up * 1.65f;
                var cam = walker.eyes.gameObject.AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.nearClipPlane = .045f;
                cam.farClipPlane = 55;
                cam.fieldOfView = 72;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.gameObject.AddComponent<AudioListener>();
                var beam = Group("Flashlight", walker.eyes).gameObject.AddComponent<Light>();
                beam.transform.localPosition = new Vector3(.09f,-.09f,.06f);
                beam.type = LightType.Spot;
                beam.spotAngle = 60;
                beam.innerSpotAngle = 29;
                beam.range = 16;
                beam.intensity = 5.2f;
                beam.color = new Color(1,.95f,.84f);
                beam.shadows = LightShadows.Hard;
                beam.shadowNormalBias = .14f;
                walker.flashlight = beam;
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
                Object.DestroyImmediate(root);
            }
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
            obj.transform.position = new Vector3(4.5f,.04f,1.6f);
        }

        // A run starts at its west or south endpoint. A wide frame occupies three metres.
        static void Run(Transform parent, int x, int z, int length, bool north = false,
            int opening = -1, bool window = false)
        {
            for (int i = 0; i < length;)
            {
                bool door = i == opening;
                int left = (i < opening ? opening : length) - i;
                int span = door ? 3 : Mathf.Min(2, left);
                string id = door ? "tile_doorway_2" : span == 1 ? "tile_wall_half" :
                    window && i == 0 ? "tile_window" : "tile_wall";
                float offset = i + span * .5f;
                Put(parent,id,north ? x : x+offset,north ? z+offset : z,north ? 90 : 0);
                i += span;
            }
        }

        static void Lamp(Transform parent, float x, float z, float intensity = 2.2f)
        {
            Put(parent,"ceiling_light",x,z,0,2.437f);
            var l = Group("Emergency light", parent).gameObject.AddComponent<Light>();
            l.transform.position = new Vector3(x,2.28f,z);
            l.type = LightType.Point;
            l.color = new Color(.63f,.91f,.86f);
            l.intensity = intensity * .36f;
            l.range = 5.4f;
        }

        static void Block(Transform parent, string name, Vector3 centre, Vector3 size, Material mat)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            o.name = name;
            o.transform.SetParent(parent);
            o.transform.position = centre;
            o.transform.localScale = size;
            o.GetComponent<Renderer>().sharedMaterial = mat;
        }

        internal static Material Lettering(Font font)
        {
            const string path = "Assets/Art/Materials/Hospital/Lettering.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            mat = new Material(Shader.Find("The Hunted/Ward Lettering"));
            mat.mainTexture = font.material.mainTexture;
            AssetDatabase.CreateAsset(mat,path);
            return mat;
        }

        static void Label(Transform p, string title, float x, float z, bool faceNorth)
        {
            var t = Group(title, p);
            t.position = new Vector3(x,2.22f,z + (faceNorth ? .105f : -.105f));
            t.rotation = Quaternion.Euler(0,faceNorth ? 180 : 0,0);
            var text = t.gameObject.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.GetComponent<MeshRenderer>().sharedMaterial = Lettering(text.font);
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 64;
            text.characterSize = .026f;
            text.color = new Color(.64f,.83f,.76f);
            text.text = title;
        }


        static void Layout()
        {
            var shell = Group("Structure");
            var floor = Group("Floor", shell);
            var ceiling = Group("Ceiling", shell);
            for (int x = 1; x < 32; x += 2)
            for (int z = 1; z < 26; z += 2)
            {
                bool hall = z is 7 or 9 or 17 or 19 || z > 10 && z < 16 && (x < 4 || x > 28 || x is 15 or 17);
                Put(floor,hall ? "floor_tile_2" : "floor_tile_1",x,z,0,-.1f);
                Put(ceiling,"ceiling_tile",x,z,0,2.5f);
            }
            Run(shell,0,0,32,false,19);
            Run(shell,0,26,32);
            Run(shell,0,0,26,true);
            Run(shell,32,0,26,true);
            var rooms = Group("Wards and services");
            string[] names = {"01   PATIENT","02   PATIENT","RECEPTION","SECURITY",
                "OPERATING","MORGUE","STORES","GENERATOR"};
            Transform[] room = new Transform[8];
            for (int i = 0; i < 8; i++)
            {
                int x = i % 4 * 8;
                bool south = i < 4;
                int wall = south ? 6 : 20;
                var r = room[i] = Group(names[i],rooms);
                Run(r,x,wall,8,false,3,i == 3);
                Label(r,names[i],x+4.5f,wall,south);
                if (x > 0) Run(r,x,south ? 0 : 20,6,true,i is 1 or 3 or 5 or 7 ? 2 : -1);
                Lamp(r,x+4,south ? 3 : 23,i is 1 or 5 ? .72f : 2.1f);
            }
            var main = Group("Main hallway");
            var back = Group("Secondary hallway");
            for (int x = 2; x < 32; x += 7)
            {
                Lamp(main,x,8,x == 9 ? .6f : 2.4f);
                Lamp(back,32-x,18,1.65f);
            }
            foreach (int x in new[]{2,16,30}) Lamp(main,x,13,1.3f);
            Put(main,"wheel_chair",10,9,113).transform.localScale = Vector3.one * .8f;
            Put(back,"bed",22,16.95f,87).transform.localScale = Vector3.one * .76f;
            Put(main,"bench",26,7,0).transform.localScale = Vector3.one * .75f;

            for (int i = 0; i < 2; i++)
            {
                var r = room[i];
                float x = 8*i;
                Put(r,"bed",x+1.65f,2.4f,i == 0 ? -7 : 5).transform.localScale = Vector3.one*.78f;
                Put(r,"IV_Bag_holder",x+2.62f,1.35f);
                Put(r,"cabinet_3",x+1,4.8f);
                Put(r,"chair",x+6.55f,1.3f,144).transform.localScale = Vector3.one*.78f;
                Put(r,"cabinet_1",x+6.5f,5.29f,180);
            }
            var exit = Group("Main exit",room[2]);
            Put(exit,"door_1",20,0,180);
            Put(exit,"door_2",21,0);
            Put(exit,"Exit_sign",20.5f,.23f,180,2.10f);
            Put(room[2],"cabinet_1",17.6f,4.3f);
            Put(room[2],"cabinet_1",17.6f,3.48f,180);
            Put(room[2],"chair",17.6f,2.5f).transform.localScale = Vector3.one*.75f;
            Put(room[2],"bench",22.98f,1.45f,90).transform.localScale = Vector3.one*.7f;
            Put(room[3],"table",29,1.2f);
            Put(room[3],"chair",29.62f,2.8f,180).transform.localScale = Vector3.one*.78f;
            Put(room[3],"cabinet_1",31.25f,4,90);
            var steel = Finish("Brushed steel",new Color(.34f,.42f,.42f));
            var enamel = Finish("Enamel",new Color(.72f,.76f,.71f));
            var dark = Finish("Graphite",new Color(.105f,.14f,.15f));
            var screen = Finish("Standby",new Color(.16f,.48f,.39f),false,.45f);
            for(int i=0;i<2;i++)
            {
                float x = 28.55f+i*.9f;
                Block(room[3],"Monitor stand",new Vector3(x,1.16f,1),new Vector3(.09f,.23f,.1f),steel);
                Block(room[3],"Monitor",new Vector3(x,1.46f,1),new Vector3(.83f,.46f,.1f),dark);
                Block(room[3],"Display",new Vector3(x,1.46f,1.055f),new Vector3(.75f,.38f,.01f),screen);
            }
            Put(room[4],"bed",3.2f,23,90).transform.localScale = Vector3.one*.83f;
            Put(room[4],"IV_Bag_holder",2,22);
            Put(room[4],"cabinet_1",3,25.35f);
            Put(room[4],"cabinet_2",.7f,22,90);
            Put(room[5],"table",11.5f,23);
            for(int i=0;i<5;i++)
            for(int j=0;j<3;j++)
            {
                float x=9.35f+1.26f*i, y=.38f+.72f*j;
                Block(room[5],"Cold drawer",new Vector3(x,y,25.15f),new Vector3(1.24f,.70f,1.4f),steel);
                Block(room[5],"Handle",new Vector3(x,y,24.41f),new Vector3(.34f,.055f,.08f),dark);
            }
            for(int i=0;i<3;i++)
            {
                Put(room[6],"cabinet_1",17.55f+2.36f*i,25.35f);
                Put(room[6],"cabinet_2",16.7f,21.25f+1.28f*i,90);
            }
            Put(room[6],"wheel_chair",22.85f,21,34).transform.localScale = Vector3.one*.77f;
            Block(room[7],"Generator base",new Vector3(28,.18f,24),new Vector3(4,.36f,1.72f),dark);
            Block(room[7],"Generator housing",new Vector3(28,1,24),new Vector3(3.8f,1.28f,1.55f),
                Finish("Oxide",new Color(.55f,.34f,.11f)));
            for(int i=0;i<10;i++)
                Block(room[7],"Vent",new Vector3(27.35f,.55f+i*.10f,23.2f),new Vector3(1.93f,.05f,.05f),dark);
            Block(room[7],"Panel",new Vector3(29.27f,1.15f,23.18f),new Vector3(.8f,.57f,.09f),steel);

            // Two central blocks leave three routes between the long halls.
            var wash = Group("Bathrooms",rooms);
            var ward = Group("03   PATIENT",rooms);
            var recovery = Group("Recovery",rooms);
            foreach (int x in new[]{4,9,14,18,28}) Run(shell,x,10,6,true);
            foreach(int z in new[]{10,16})
            {
                Run(wash,4,z,5,false,1);
                Run(ward,9,z,5,false,1);
                Run(recovery,18,z,10,false,z==10 ? 2 : 5);
                Label(wash,"WC",6.5f,z,z==16);
                Label(ward,"03   PATIENT",11.5f,z,z==16);
                Label(recovery,"RECOVERY",z==10 ? 21.5f : 24.5f,z,z==16);
            }
            Lamp(wash,6.5f,13,1);
            Lamp(ward,11,13,1.5f);
            Lamp(recovery,23,13);
            foreach(float z in new[]{11.45f,14.55f})
            {
                Block(wash,"Cistern",new Vector3(4.33f,.48f,z),new Vector3(.35f,.96f,.57f),enamel);
                Block(wash,"WC",new Vector3(4.82f,.22f,z),new Vector3(.63f,.44f,.54f),enamel);
                Block(wash,"Basin",new Vector3(8.52f,.87f,z),new Vector3(.65f,.23f,.85f),enamel);
            }
            Block(wash,"Divider",new Vector3(5.1f,1,13),new Vector3(1.95f,2,.08f),steel);
            Put(ward,"bed",10,13).transform.localScale=Vector3.one*.74f;
            Put(ward,"cabinet_2",13.35f,11,90);
            Put(recovery,"bed",19.4f,12.75f).transform.localScale=Vector3.one*.8f;
            Put(recovery,"bed",26.65f,13.1f).transform.localScale=Vector3.one*.8f;
            Put(recovery,"IV_Bag_holder",25.72f,14.15f);
            Block(recovery,"Privacy screen",new Vector3(23,1,13),new Vector3(.07f,1.85f,2.65f),steel);
        }
    }
}




