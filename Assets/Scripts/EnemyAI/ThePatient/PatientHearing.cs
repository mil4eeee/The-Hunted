using UnityEngine;
using UnityEngine.AI;

namespace TheHunted
{
    [RequireComponent(typeof(PatientBrain))]
    public sealed class PatientHearing : MonoBehaviour
    {
        [Range(0,1)] public float wallTransmission=.38f, doorTransmission=.55f;
        public LayerMask obstructionMask=~0;
        public Vector2 searchDuration=new Vector2(5,8);
        [Min(0)] public float retargetDelay=1.35f, sameArea=1.8f;
        [Min(.1f)] public float travelSpeed=2.15f;
        [Min(.1f)] public float turnSeconds=.35f;
        [Min(.1f)] public float sampleRadius=6;
        public bool debugScene;
        public Vector3 LastHeard {get;private set;}
        public Vector3 Destination {get;private set;}
        public float SearchTime => Random.Range(searchDuration.x,searchDuration.y);

        PatientBrain brain;
        NoiseEvent candidate, recent;
        bool hasHeard, queued;
        float nextChange,score;
        bool machinePending;
        readonly RaycastHit[] hits=new RaycastHit[48];
        readonly float[] barriers=new float[48];
        NavMeshPath path;

        void Awake() => path=new NavMeshPath();

        void OnEnable()
        {
            brain=GetComponent<PatientBrain>();
            NoiseBus.Emitted+=Receive;
        }

        void OnDisable()
        {
            NoiseBus.Emitted-=Receive;
            queued=false;
            machinePending=false;
        }

        // Measure across the single floor, so crouching footsteps retain their full one metre range.
        public float EffectiveRange(NoiseEvent noise)
        {
            Vector3 from=transform.position+Vector3.up*1.2f;
            Vector3 delta=noise.Position-from;
            delta.y=0;
            float range=noise.Range;
            if(delta.sqrMagnitude>range*range || delta.sqrMagnitude<.0001f) return range;
            int count=Physics.SphereCastNonAlloc(from,.02f,delta.normalized,hits,delta.magnitude,
                obstructionMask,QueryTriggerInteraction.Ignore);
            int crossings=0;
            for(int i=0;i<count;i++)
            {
                var col=hits[i].collider;
                if(col.attachedRigidbody || col is CharacterController || col.transform.IsChildOf(transform) ||
                    col.gameObject==noise.Source) continue;
                // Adjacent panels and double doors share seams. Attenuate each crossing once.
                bool duplicate=false;
                for(int j=0;j<crossings;j++)
                    if(Mathf.Abs(hits[i].distance-barriers[j])<.2f) { duplicate=true; break; }
                if(duplicate) continue;
                barriers[crossings++]=hits[i].distance;
                range*=col.name.StartsWith("door_") ? doorTransmission : wallTransmission;
            }
            return range;
        }

        void Receive(NoiseEvent noise)
        {
            recent=noise;
            if(!brain || !brain.enabled) return;
            // Structure-borne startup reaches the ward through the mains. Remember
            // it through the opening grace period, but never override a live pursuit.
            if(noise.Category==NoiseKind.Generator)
            {
                if(brain.State==PatientBrain.Mode.Chase || brain.State==PatientBrain.Mode.Detection ||
                    brain.State==PatientBrain.Mode.Jumpscare || Vector3.Distance(noise.Position,transform.position)>noise.Range) return;
                candidate=noise;
                machinePending=queued=true;
                return;
            }
            if(machinePending || !brain.Listening || Time.time<nextChange) return;
            if(noise.Source && noise.Source.transform.IsChildOf(transform)) return;
            Vector3 offset=noise.Position-transform.position;
            offset.y=0;
            if(offset.sqrMagnitude>noise.Range*noise.Range) return;
            float range=EffectiveRange(noise);
            if(range<=0 || offset.magnitude>range) return;
            if(brain.State==PatientBrain.Mode.Listen && (LastHeard-noise.Position).sqrMagnitude<sameArea*sameArea) return;
            float priority=range-offset.magnitude;
            if(queued && priority<=score) return;
            candidate=noise;
            score=priority;
            queued=true;
        }

        // Drain once per frame after the vision check. Never follow the emitting Transform.
        public bool Consume(NavMeshAgent agent,bool allow)
        {
            if(!queued) return false;
            if(machinePending && !allow && (brain.State==PatientBrain.Mode.Patrol || brain.State==PatientBrain.Mode.Idle)) return false;
            bool machine=machinePending;
            queued=false;
            machinePending=false;
            if(!allow || (!machine && Time.time-candidate.Timestamp>.35f)) return false;
            if(!Reachable(agent,candidate.Position,out var destination)) return false;
            LastHeard=candidate.Position;
            Destination=destination;
            hasHeard=true;
            nextChange=Time.time+(machine ? 4f : retargetDelay);
            return true;
        }

        bool Reachable(NavMeshAgent agent,Vector3 point,out Vector3 result)
        {
            point.y=agent.transform.position.y;
            result=point;
            if(NavMesh.SamplePosition(point,out var nearest,sampleRadius,agent.areaMask) &&
               agent.CalculatePath(nearest.position,path) && path.status==NavMeshPathStatus.PathComplete)
            {
                result=nearest.position;
                return true;
            }
            // A nearer island may be disconnected. Probe outward and keep the nearest complete route.
            float best=float.PositiveInfinity;
            for(float r=.5f;r<=sampleRadius && r<best+1;r+=.75f)
            for(int i=0;i<12;i++)
            {
                Vector3 probe=point+Quaternion.Euler(0,i*30,0)*Vector3.forward*r;
                if(!NavMesh.SamplePosition(probe,out var hit,1,agent.areaMask)) continue;
                float d=Vector3.Distance(point,hit.position);
                if(d>=best || !agent.CalculatePath(hit.position,path) || path.status!=NavMeshPathStatus.PathComplete) continue;
                best=d;
                result=hit.position;
            }
            return !float.IsInfinity(best);
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            if(!debugScene || !Application.isPlaying || !brain) return;
            UnityEditor.Handles.Label(transform.position+2.18f*Vector3.up,"Patient / "+brain.State);
            if(recent.Radius>0 && Time.time-recent.Timestamp<1.6f)
            {
                UnityEditor.Handles.color=Color.yellow;
                UnityEditor.Handles.DrawWireDisc(recent.Position+Vector3.up*.06f,Vector3.up,recent.Range);
                UnityEditor.Handles.Label(recent.Position+Vector3.up*.25f,recent.Category.ToString());
            }
            if(hasHeard)
            {
                Gizmos.color=Color.magenta;
                Gizmos.DrawSphere(LastHeard,.11f);
                UnityEditor.Handles.Label(LastHeard+Vector3.up*.45f,"Last heard");
            }
            if(brain.State!=PatientBrain.Mode.Listen && brain.State!=PatientBrain.Mode.Investigate) return;
            var target=brain.State==PatientBrain.Mode.Listen ? Destination : brain.LastSeen;
            Gizmos.color=Color.cyan;
            Gizmos.DrawLine(transform.position,target);
            Gizmos.DrawWireSphere(target,.3f);
        }
#endif
    }
}

