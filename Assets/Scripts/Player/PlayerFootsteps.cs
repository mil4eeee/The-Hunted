using UnityEngine;

namespace TheHunted
{
    [RequireComponent(typeof(HospitalWalker))]
    public sealed class PlayerFootsteps : MonoBehaviour
    {
        [System.Serializable]
        public class Surface
        {
            public Material material;
            [Tooltip("Optional floor prefab name for meshes sharing one material atlas.")]
            public string floorName;
            public SpatialSound sound=new SpatialSound();
        }

        [Min(0)] public float crouchRadius=1, walkRadius=5, sprintRadius=12;
        [Min(.1f)] public float crouchStride=.62f, walkStride=1.18f, sprintStride=1.65f;
        public LayerMask floors=~0;
        public Surface[] surfaces=System.Array.Empty<Surface>();
        public SpatialSound fallback=new SpatialSound();
        public SpatialSound running=new SpatialSound();
        float distance;
        readonly Collider[] patches=new Collider[8];
        GlassPatch currentPatch;
        [Range(.05f,.3f)] public float footprint=.16f;

        void CheckGlass()
        {
            // CharacterController contacts can miss a thin trigger near the skin width.
            int count=Physics.OverlapSphereNonAlloc(transform.position+Vector3.up*.055f,footprint,patches,
                floors,QueryTriggerInteraction.Collide);
            GlassPatch patch=null;
            for(int i=0;i<count;i++)
                if(patches[i].isTrigger && patches[i].TryGetComponent(out patch)) break;
            if(patch && patch!=currentPatch) patch.StepOn(transform.position);
            currentPatch=patch;
        }

        void OnEnable() => GetComponent<HospitalWalker>().Moved+=Step;
        void OnDisable() => GetComponent<HospitalWalker>().Moved-=Step;

        void Step(float travelled,bool grounded,bool low,bool fast)
        {
            if(!grounded) { distance=0; return; }
            if(travelled<.0001f) return;
            CheckGlass();
            distance+=travelled;
            float stride=Mathf.Max(.1f,low ? crouchStride : fast ? sprintStride : walkStride);
            if(distance<stride) return;
            distance%=stride;
            var point=transform.position;
            var sound=fallback;
            if(Physics.Raycast(point+Vector3.up*.24f,Vector3.down,out var hit,.55f,floors,QueryTriggerInteraction.Ignore))
            {
                point=hit.point;
                var renderer=hit.collider.GetComponentInChildren<Renderer>();
                foreach(var s in surfaces)
                {
                    if(!string.IsNullOrEmpty(s.floorName) && hit.collider.name!=s.floorName) continue;
                    if(s.material && (!renderer || renderer.sharedMaterial!=s.material)) continue;
                    if(!s.material && string.IsNullOrEmpty(s.floorName)) continue;
                    if(s.sound.clips.Length>0) sound=s.sound;
                    break;
                }
            }
            NoiseBus.Emit(gameObject,point,low ? crouchRadius : fast ? sprintRadius : walkRadius,
                low ? NoiseKind.Crouch : fast ? NoiseKind.Sprint : NoiseKind.Walk);
            var quiet=HospitalAudio.Quiet;
            if(quiet)
            {
                if(!low) (fast ? quiet.echoRun : quiet.echoWalk).Play(point);
                return;
            }
            if(fast && running.clips.Length>0) sound=running;
            sound.Play(point,low ? .45f : fast ? 1 : .8f);
        }
    }
}

