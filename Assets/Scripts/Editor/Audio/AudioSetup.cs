using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace TheHunted.AudioTools
{
    public static class AudioSetup
    {
        public const string Bank="Assets/TheHunted/Audio/Clips/";
        const string Props="Assets/TheHunted/Noise/Prefabs/";
        static AudioClip Get(string name)
        {
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Bank+name+".wav");
            if (!clip || clip.frequency!=48000) throw new Exception("Missing or incorrect rate "+name);
            return clip;
        }
        static AudioClip[] Set(string name,int count) =>
            Enumerable.Range(1,count).Select(i=>Get(name+i)).ToArray();

        static SpatialSound Sound(string name,int count,float volume,float range)
        {
            return new SpatialSound {
                clips=Set(name,count), maxDistance=range,
                pitch=new Vector2(.945f,1.052f), volume=new Vector2(volume*.82f,volume)
            };
        }

        static void AssignProp(string name,string prefix,int count,float volume)
        {
            string path=Props+name+".prefab";
            var obj=PrefabUtility.LoadPrefabContents(path);
            try
            {
                if(obj.TryGetComponent<NoiseProp>(out var prop))
                {
                    prop.impact=Sound(prefix,count,volume,prop.radius+4);
                    if(prop.fragile) prop.shatter=Sound("Shatter",4,.61f,25);
                }
                else obj.GetComponent<GlassPatch>().crunch=Sound("Crunch",4,.51f,16);
                PrefabUtility.SaveAsPrefabAsset(obj,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(obj); }
        }

        public static void Install()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/Hospital.unity" || scene.isDirty || SceneManager.sceneCount!=1 ||
                EditorApplication.isPlaying || Object.FindAnyObjectByType<HospitalAudio>())
                throw new Exception("Expected clean Hospital without audio director.");
            var steps=Object.FindAnyObjectByType<PlayerFootsteps>();
            var patient=Object.FindAnyObjectByType<PatientBrain>();
            if(!steps || !patient) throw new Exception("Missing player or Patient");
            foreach(var guid in AssetDatabase.FindAssets("t:AudioClip",new[]{Bank.TrimEnd('/')}))
            {
                var path=AssetDatabase.GUIDToAssetPath(guid);
                var imp=(AudioImporter)AssetImporter.GetAtPath(path);
                var settings=imp.defaultSampleSettings;
                settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
                settings.compressionFormat=AudioCompressionFormat.PCM;
                settings.loadType=AudioClipLoadType.DecompressOnLoad;
                imp.defaultSampleSettings=settings;
                imp.SaveAndReimport();
            }
            AssignProp("Empty can","Can",3,.49f);
            AssignProp("Metal cup","Cup",3,.44f);
            AssignProp("Surgical tray","Tray",3,.47f);
            AssignProp("Metal bucket","Bucket",3,.48f);
            AssignProp("Medicine bottle","Medicine",4,.45f);
            AssignProp("Glass bottle","Clink",3,.42f);
            AssignProp("Broken glass","Crunch",4,.51f);
            steps.fallback=Sound("Tile",6,.46f,9);
            steps.running=Sound("Run",5,.49f,14);
            foreach(var surface in steps.surfaces)
            {
                surface.sound=Sound("Tile",6,.46f,9);
                if(surface.floorName=="floor_tile_2") surface.sound.pitch=new Vector2(1,1.08f);
            }
            EditorUtility.SetDirty(steps);
            PrefabUtility.RecordPrefabInstancePropertyModifications(steps);

            var audio=new GameObject("Hospital audio").AddComponent<HospitalAudio>();
            audio.player=steps.GetComponent<HospitalWalker>();
            audio.patient=patient;
            audio.wardDrone=Get("WardDrone");
            audio.pursuit=Get("Pursuit");
            audio.pulses=Set("Heart",4);
            audio.breaths=Set("Breath",5);
            audio.alerts=Set("Detection",3);
            audio.scares=Set("Scare",3);
            audio.drips=Set("Drip",6);
            audio.ballasts=Set("Buzz",2);
            audio.bareFeet=Sound("Bare",5,.55f,13);
            audio.buzzPoints=new[]{
                new Vector3(4,2.34f,3),new Vector3(9,2.34f,8),new Vector3(23,2.34f,8),
                new Vector3(16,2.34f,13),new Vector3(4,2.34f,23),new Vector3(23,2.34f,18),
                new Vector3(28,1.41f,23.1f)
            };
            audio.dripPoints=new[]{
                new Vector3(8.4f,.91f,11.45f),new Vector3(4.8f,.48f,14.55f),
                new Vector3(11.8f,.32f,24.1f),new Vector3(25.5f,.1f,13.8f),
                new Vector3(1.4f,.15f,8.7f),new Vector3(29.2f,.2f,17.4f)
            };
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new Exception("Hospital save failed");
            AssetDatabase.SaveAssets();
            Debug.Log("[WardAudio] saved audio setup");
            Validate();
        }

        [MenuItem("Tools/The Hunted/Audio/Validate sound bank")]
        static void Validate()
        {
            var director=Object.FindAnyObjectByType<HospitalAudio>();
            var steps=Object.FindAnyObjectByType<PlayerFootsteps>();
            var props=Object.FindObjectsByType<NoiseProp>();
            var patches=Object.FindObjectsByType<GlassPatch>();
            var bank=AssetDatabase.FindAssets("t:AudioClip",new[]{Bank.TrimEnd('/')})
                .Select(g=>AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            if(!director || !steps || !director.patient || !director.player)
                throw new Exception("Open Hospital and check the audio references");
            var assigned=director.pulses.Concat(director.breaths).Concat(director.alerts)
                .Concat(director.scares).Concat(director.drips).Concat(director.ballasts)
                .Concat(director.bareFeet.clips).Concat(new[]{director.wardDrone,director.pursuit})
                .Concat(steps.fallback.clips).Concat(steps.running.clips)
                .Concat(props.SelectMany(p=>p.impact.clips))
                .Concat(props.Where(p=>p.fragile).SelectMany(p=>p.shatter.clips))
                .Concat(patches.SelectMany(p=>p.crunch.clips)).Distinct().ToList();
            if(bank.Count!=68 || assigned.Contains(null) || bank.Any(c=>!c || c.frequency!=48000 || !assigned.Contains(c)) ||
                props.Any(p=>p.impact.clips.Length==0) || patches.Any(p=>p.crunch.clips.Length==0))
                throw new Exception("Audio bank incomplete. Assigned "+assigned.Count+" of "+bank.Count);
            Debug.Log($"[WardAudio] {assigned.Count} unique clips assigned at 48 kHz, {props.Length} props, {patches.Length} glass patches");
        }
    }
}
