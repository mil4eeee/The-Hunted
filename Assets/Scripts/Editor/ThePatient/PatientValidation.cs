using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor.Animations;
using System.Linq;

namespace TheHunted.PatientTools
{
    // This check only reads the current scene and imported clips.
    static class PatientValidation
    {
        [MenuItem("Tools/The Hunted/Patient/Validate Patient and routes")]
        static void Validate()
        {
            var brain=Object.FindAnyObjectByType<PatientBrain>();
            if(!brain || !brain.player || !brain.animator)
            {
                Debug.LogError("Open Hospital and check The Patient's player and animator references.");
                return;
            }
            var rig=brain.animator;
            if(!rig.avatar || !rig.avatar.isValid || !rig.isHuman || rig.applyRootMotion)
                Debug.LogError("Check Humanoid avatar and root motion.",rig);
            var controller=(AnimatorController)rig.runtimeAnimatorController;
            var states=controller.layers[0].stateMachine.states;
            foreach(string name in new[]{"Idle","Patrol","Detection","Chase","Jumpscare"})
            {
                var state=states.FirstOrDefault(x=>x.state.name==name).state;
                bool loop=name is "Idle" or "Patrol" or "Chase";
                if (!state || !(state.motion is AnimationClip clip) || !clip.humanMotion || clip.isLooping!=loop)
                    Debug.LogError("Missing or misconfigured animation: "+name,controller);
                else Debug.Log($"[Patient] {name} {clip.length:F3}s loop={clip.isLooping}");
            }
            var mat=rig.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
            if(!mat || !mat.shader.isSupported || !mat.GetTexture("_BaseMap"))
                Debug.LogError("Check the patient's material.",rig);
            if (!NavMesh.SamplePosition(brain.transform.position,out _,.5f,NavMesh.AllAreas))
                Debug.LogError("The Patient is off the NavMesh.",brain);
            PatientIntegration.CheckRoutes();
        }
    }
}
