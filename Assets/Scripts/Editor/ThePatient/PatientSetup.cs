using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheHunted.PatientTools
{
    public static class PatientSetup
    {
        public const string Root = "Assets/TheHunted/Enemies/ThePatient/";
        public const string Body = Root+"Models/ThePatient.fbx";
        public const string Walk = Root+"Animations/Zombie Walk.fbx";
        public const string Run = Root+"Animations/Zombie Running.fbx";
        public static AnimationClip Clip(string path,string name) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c=>c.name==name);

        [MenuItem("Tools/The Hunted/Patient/Configure Humanoid imports")]
        public static void Import()
        {
            foreach(string path in new[]{Body,Walk,Run})
            {
                var imp=(ModelImporter)AssetImporter.GetAtPath(path);
                imp.animationType=ModelImporterAnimationType.Human;
                imp.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation=true;
                imp.materialImportMode=ModelImporterMaterialImportMode.None;
                imp.animationCompression=ModelImporterAnimationCompression.Off;
                var clips=imp.defaultClipAnimations;
                foreach(var clip in clips)
                {
                    Debug.Log("[Patient] take "+clip.takeName.Replace("\n"," ")+" "+clip.firstFrame+" to "+clip.lastFrame);
                    clip.name=path==Walk ? "Patrol" : path==Run ? "Chase" :
                        clip.takeName.Contains("performs") ? "Jumpscare" :
                        clip.takeName.Contains("detects") ? "Detection" :
                        clip.takeName.Contains("standing") ? "Idle" : throw new Exception(clip.takeName);
                    clip.loopTime=clip.name is "Idle" or "Patrol" or "Chase";
                    clip.loopPose=clip.loopTime;
                    clip.lockRootRotation=true;
                    clip.keepOriginalOrientation=true;
                    clip.lockRootHeightY=true;
                    clip.heightFromFeet=true;
                    clip.lockRootPositionXZ=false;
                    clip.keepOriginalPositionXZ=false;
                }
                imp.clipAnimations=clips;
                imp.SaveAndReimport();
                var assets=AssetDatabase.LoadAllAssetsAtPath(path);
                var av=assets.OfType<Avatar>().FirstOrDefault();
                Debug.Log("[Patient] "+path+" avatar "+(av ? av.isValid+" human="+av.isHuman : "missing"));
                foreach(var c in assets.OfType<AnimationClip>().Where(a=>!a.name.StartsWith("__")))
                    Debug.Log($"[Patient] {c.name} {c.length:F3}s human={c.humanMotion} loop={c.isLooping} speed={c.averageSpeed}");
            }
            var obj=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Body));
            var skin=obj.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh=new Mesh();
            skin.BakeMesh(mesh);
            var points=mesh.vertices.Select(p=>skin.transform.TransformPoint(p)).ToArray();
            var bounds=new Bounds(points[0],Vector3.zero);
            foreach(var p in points) bounds.Encapsulate(p);
            Debug.Log("[Patient] rest "+bounds+" root "+obj.transform.localScale+" "+obj.transform.eulerAngles+" skin "+skin.name);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(obj);
        }
    }
}
