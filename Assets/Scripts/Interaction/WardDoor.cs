using UnityEngine;
using UnityEngine.AI;

namespace TheHunted
{
    public enum DoorAccess { Ordinary, Maintenance, Security, Emergency }

    public sealed class WardDoor : MonoBehaviour
    {
        public DoorAccess access;
        public Transform left,right;
        public PowerManager power;
        public NavMeshObstacle barrier;
        public Collider exitSeal;
        public float swingTime=.65f;
        public int swingSide=1;
        public bool CanReverse=true;
        public bool Open {get;private set;}
        public bool FullyOpen => fraction>=1;
        float fraction;
        NavMeshAgent agent;
        int side;
        public bool Locked => access switch
        {
            DoorAccess.Maintenance => !power.MaintenanceOpen,
            DoorAccess.Security => !power.SecurityRoomUnlocked,
            DoorAccess.Emergency => true,
            _ => false
        };
        public string Prompt => access==DoorAccess.Emergency ?
            (power.ExitUnlocked ? "Exit opening" : "Use the reader beside the exit") :
            Locked ? "[E] Check lock" : Open ? "[E] Close door" : "[E] Open door";

        void Start()
        {
            agent=power.patient.GetComponent<NavMeshAgent>();
            side=swingSide;
        }

        public void Use()
        {
            if(access==DoorAccess.Emergency){power.Notify("Use the reader beside the exit.");return;}
            if(Locked)
            {
                if(access==DoorAccess.Security){power.Notify("Electronic lock offline.");return;}
                if(!power.UnlockMaintenance()) return;
            }
            if(Open && (InOpening(power.player.transform) || InOpening(agent.transform)))
            {
                power.Notify("Doorway obstructed.");
                return;
            }
            if(!Open && fraction<=0) ChooseSide(power.player.transform);
            Open=!Open;
            NoiseBus.Emit(gameObject,transform.position,6,NoiseKind.Door);
        }

        void ChooseSide(Transform actor)
        {
            side=CanReverse && transform.InverseTransformPoint(actor.position).z>0 ? -1 :
                CanReverse ? 1 : swingSide;
        }

        bool InOpening(Transform actor)
        {
            Vector3 v=transform.InverseTransformPoint(actor.position);
            return Mathf.Abs(v.x)<1.28f && Mathf.Abs(v.z)<.54f;
        }

        public void BeginExit()
        {
            if(access!=DoorAccess.Emergency || !power.ExitUnlocked) return;
            side=-1;
            Open=true;
        }

        // Unlocked doors are traversable links in the original baked floor. Check the
        // agent's next segment so passing alongside a room never opens its door.
        void LetPatientThrough()
        {
            if(!agent.isOnNavMesh || agent.isStopped || !agent.hasPath || agent.pathPending) return;
            Vector3 local=transform.InverseTransformPoint(agent.transform.position);
            if(Mathf.Abs(local.z)>2.25f || Mathf.Abs(local.x)>2.35f) return;
            Vector3 target=transform.InverseTransformPoint(agent.steeringTarget);
            if(target.z*local.z>0 || Mathf.Abs(target.z-local.z)<.01f) return;
            float u=-local.z/(target.z-local.z);
            if(Mathf.Abs(Mathf.Lerp(local.x,target.x,u))>1.07f) return;
            if(!Open)
            {
                if(fraction<=0) ChooseSide(agent.transform);
                Open=true;
                NoiseBus.Emit(power.patient.gameObject,transform.position,6,NoiseKind.Door);
            }
            if(Mathf.Abs(local.z)<.86f && fraction<.91f) agent.velocity=Vector3.zero;
        }

        void Update()
        {
            if(barrier && barrier.enabled!=Locked) barrier.enabled=Locked;
            if(!Locked && !FullyOpen) LetPatientThrough();
            if(!Open && fraction>0 && (InOpening(power.player.transform) || InOpening(agent.transform))) Open=true;
            float goal=Open ? 1 : 0;
            if(fraction==goal) return;
            fraction=Mathf.MoveTowards(fraction,goal,Time.deltaTime/Mathf.Max(.1f,swingTime));
            float angle=side*Mathf.SmoothStep(0,90,fraction);
            left.localRotation=Quaternion.Euler(0,-angle,0);
            right.localRotation=Quaternion.Euler(0,angle,0);
            if(exitSeal && FullyOpen) exitSeal.enabled=false;
        }
    }
}
