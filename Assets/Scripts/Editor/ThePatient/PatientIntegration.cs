using System;
using System.Linq;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
using static TheHunted.PatientTools.PatientSetup;

namespace TheHunted.PatientTools
{
    public static class PatientIntegration
    {
        const string Hospital="Assets/Scenes/Hospital.unity";
        public const string Prefab=Root+"Prefabs/ThePatient.prefab";
        const string Data=Root+"HospitalNavigation.asset";
        const string Controller=Root+"Controllers/PatientAnimator.controller";

        static AnimatorController CreateAnimator()
        {
            var ac=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if(ac) return ac;
            ac=AnimatorController.CreateAnimatorControllerAtPath(Controller);
            ac.AddParameter("Action",AnimatorControllerParameterType.Int);
            ac.AddParameter(new AnimatorControllerParameter{name="Pace",type=AnimatorControllerParameterType.Float,defaultFloat=1});
            var sm=ac.layers[0].stateMachine;
            string[] names={"Idle","Patrol","Detection","Chase","Jumpscare"};
            for(int i=0;i<names.Length;i++)
            {
                var state=sm.AddState(names[i],new Vector3(330,40+i*74,0));
                state.motion=Clip(i==1 ? Walk : i==3 ? Run : Body,names[i]);
                if(i==1 || i==3)
                {
                    state.speedParameter="Pace";
                    state.speedParameterActive=true;
                    state.iKOnFeet=true;
                }
                var tr=sm.AddAnyStateTransition(state);
                tr.hasExitTime=false;
                tr.hasFixedDuration=true;
                tr.duration=i==4 ? .055f : .14f;
                tr.canTransitionToSelf=false;
                tr.AddCondition(AnimatorConditionMode.Equals,i,"Action");
                if(i==0) sm.defaultState=state;
            }
            return ac;
        }

        static GameObject CreatePrefab()
        {
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if(existing) return existing;
            var obj=new GameObject("The Patient");
            var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Body),obj.transform);
            var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
            string path=Root+"Materials/Patient.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Textures/ghostly_woman_3d_model_basecolor.jpg"));
                mat.SetFloat("_Smoothness",.22f);
                mat.SetFloat("_Cull",0);
                AssetDatabase.CreateAsset(mat,path);
            }
            skin.sharedMaterial=mat;
            skin.updateWhenOffscreen=true;
            var rig=model.GetComponent<Animator>();
            if (!rig.avatar || !rig.avatar.isValid || !rig.avatar.isHuman) throw new Exception("Invalid Patient avatar");
            rig.runtimeAnimatorController=CreateAnimator();
            rig.applyRootMotion=false;
            rig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var mesh=new Mesh();
            skin.BakeMesh(mesh);
            var heights=mesh.vertices.Select(p=>skin.transform.TransformPoint(p).y).ToArray();
            // The standing idle stretches about 6 percent above the FBX rest pose.
            float scale=1.9f/(1.06f*(heights.Max()-heights.Min()));
            Object.DestroyImmediate(mesh);
            model.transform.localScale=Vector3.one*scale;
            model.transform.localPosition=Vector3.zero;
            foreach(var component in new Component[]{skin,rig,model.transform})
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            var capsule=obj.AddComponent<CapsuleCollider>();
            capsule.height=1.9f;
            capsule.radius=.3f;
            capsule.center=Vector3.up*.95f;
            var agent=obj.AddComponent<NavMeshAgent>();
            agent.height=1.9f;
            agent.radius=.32f;
            agent.speed=1.2f;
            agent.angularSpeed=540;
            agent.acceleration=19;
            agent.stoppingDistance=.16f;
            agent.updateRotation=false;
            var brain=obj.AddComponent<PatientBrain>();
            brain.animator=rig;
            brain.detection=Clip(Body,"Detection");
            brain.jumpscare=Clip(Body,"Jumpscare");
            Vector3 Point(float x,float z)=>new Vector3(x,0,z);
            brain.route=new[]{
                Point(30,8),Point(16,8),Point(16,18),Point(2,18),Point(2,8),
                Point(16,8),Point(16,18),Point(30,18)
            };
            var result=PrefabUtility.SaveAsPrefabAsset(obj,Prefab);
            Object.DestroyImmediate(obj);
            return result;
        }

        // The door lintels leave 2 m of clearance. Use the actual colliders and a fine voxel size.
        static NavMeshData Bake()
        {
            var bounds=new Bounds(new Vector3(16,1,13),new Vector3(34,5,28));
            var sources=new List<NavMeshBuildSource>();
            UnityEngine.AI.NavMeshBuilder.CollectSources(bounds,~0,NavMeshCollectGeometry.PhysicsColliders,
                0,new List<NavMeshBuildMarkup>(),sources);
            sources.RemoveAll(s=>s.component && (s.component.GetComponentInParent<HospitalWalker>() ||
                s.component.GetComponentInParent<PatientBrain>() || s.component is Collider col && col.isTrigger));
            var settings=NavMesh.GetSettingsByID(0);
            settings.agentRadius=.32f;
            settings.agentHeight=1.9f;
            settings.agentClimb=.18f;
            settings.overrideVoxelSize=true;
            settings.voxelSize=.05f;
            settings.minRegionArea=1;
            var data=UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings,sources,bounds,Vector3.zero,Quaternion.identity);
            if(!data) throw new Exception("No NavMesh data");
            Debug.Log("[Patient] baked "+sources.Count+" collider sources");
            return data;
        }

        public static void CheckRoutes()
        {
            var brain=Object.FindAnyObjectByType<PatientBrain>();
            var path=new NavMeshPath();
            int count=0;
            var points=brain.route.Concat(new[]{
                new Vector3(4.5f,0,1.6f),new Vector3(12.5f,0,3),new Vector3(20.5f,0,1),
                new Vector3(28.5f,0,3),new Vector3(6.5f,0,13),new Vector3(11.5f,0,13),
                new Vector3(21.5f,0,13),new Vector3(24.5f,0,13),
                new Vector3(4.5f,0,21.5f),new Vector3(12.5f,0,21.5f),
                new Vector3(20.5f,0,21.5f),new Vector3(28.5f,0,21.5f)});
            Vector3 start=brain.transform.position;
            foreach(var dest in points)
            {
                if(!NavMesh.SamplePosition(dest,out var hit,.45f,NavMesh.AllAreas) ||
                    !NavMesh.CalculatePath(start,hit.position,NavMesh.AllAreas,path) || path.status!=NavMeshPathStatus.PathComplete)
                    throw new Exception("Unreachable "+dest);
                start=hit.position;
                count++;
            }
            Debug.Log("[Patient] "+count+" complete paths");
        }

        public static void Install()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=Hospital || scene.isDirty || SceneManager.sceneCount!=1 || Object.FindAnyObjectByType<PatientBrain>())
                throw new Exception("Install requires the clean, original Hospital scene alone.");
            var player=Object.FindAnyObjectByType<HospitalWalker>();
            if(!player) throw new Exception("Missing walker");
            var prefab=CreatePrefab();
            var data=AssetDatabase.LoadAssetAtPath<NavMeshData>(Data);
            if (!data)
            {
                data=Bake();
                AssetDatabase.CreateAsset(data,Data);
            }
            var nav=new GameObject("Hospital Navigation").AddComponent<NavMeshSurface>();
            nav.useGeometry=NavMeshCollectGeometry.PhysicsColliders;
            nav.overrideVoxelSize=true;
            nav.voxelSize=.05f;
            nav.navMeshData=data;
            nav.AddData();
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(new Vector3(30,0,18),Quaternion.Euler(0,180,0));
            var brain=instance.GetComponent<PatientBrain>();
            brain.player=player;
            foreach(var c in new Component[]{instance.transform,brain}) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            try { CheckRoutes(); }
            catch { Object.DestroyImmediate(instance); Object.DestroyImmediate(nav.gameObject); throw; }
            var scenes=EditorBuildSettings.scenes.Where(s=>s.path!=Hospital).ToList();
            scenes.Insert(0,new EditorBuildSettingsScene(Hospital,true));
            EditorBuildSettings.scenes=scenes.ToArray();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new Exception("Could not save");
            AssetDatabase.SaveAssets();
            Debug.Log("[Patient] saved Hospital");
        }
    }
}

