using UnityEditor;
using UnityEngine;
using System.Linq;
using Object=UnityEngine.Object;

namespace TheHunted.NoiseTools
{
    static class NoiseCheck
    {
        [MenuItem("Tools/The Hunted/Noise/Validate hospital noise")]
        static void Validate()
        {
            var walker=Object.FindAnyObjectByType<HospitalWalker>();
            var patient=Object.FindAnyObjectByType<PatientBrain>();
            if(!walker || !walker.GetComponent<PlayerFootsteps>() || !walker.GetComponent<DistractionHands>()
                || !patient || !patient.GetComponent<PatientHearing>())
            {
                Debug.LogError("Open Hospital and check the footstep, interaction and hearing components.");
                return;
            }
            var props=Object.FindObjectsByType<NoiseProp>();
            var glass=Object.FindObjectsByType<GlassPatch>();
            foreach(var prop in props)
                if(!prop.GetComponent<Rigidbody>() || !prop.GetComponent<Collider>() || prop.radius<=0)
                    Debug.LogError("Check physics and radius on "+prop.name,prop);
            foreach(var patch in glass)
                if(!patch.GetComponent<BoxCollider>().isTrigger) Debug.LogError("Glass needs a trigger",patch);
            Debug.Log($"[Noise] {glass.Length} patches, {props.Length} loose props, {props.Count(p=>p.throwable)} throwable. " +
                "Enable Debug Scene on Patient Hearing during play to see noise ranges and targets.");
        }
    }
}
