using UnityEngine;

namespace TheHunted
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class GlassPatch : MonoBehaviour
    {
        public float radius=14, cooldown=1.2f;
        public SpatialSound crunch=new SpatialSound();
        float ready;

        public void StepOn(Vector3 feet)
        {
            if(Time.time<ready) return;
            ready=Time.time+cooldown;
            NoiseBus.Emit(gameObject,feet,radius,NoiseKind.BrokenGlass);
            if(!HospitalAudio.Quiet) crunch.Play(feet);
        }
    }
}
