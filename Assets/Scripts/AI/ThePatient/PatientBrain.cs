using UnityEngine;
using UnityEngine.AI;

namespace TheHunted
{
    [RequireComponent(typeof(NavMeshAgent), typeof(PatientEnding))]
    public sealed class PatientBrain : MonoBehaviour
    {
        public enum Mode { Idle, Patrol, Detection, Chase, Jumpscare, Investigate, Listen }
        public Mode State { get; private set; }
        public Vector3 LastSeen { get; private set; }

        public Animator animator;
        public HospitalWalker player;
        public Vector3[] route;
        [Header("Patrol")]
        public float patrolSpeed = 1.2f;
        public float chaseSpeed = 4.5f;
        public float gracePeriod = 18;
        [Range(0,1)] public float idleChance = .26f;
        public Vector2 idleSeconds = new Vector2(2,5);
        [Header("Vision")]
        public float sightDistance = 12;
        [Range(1,360)] public float fieldOfView = 100;
        public float eyeHeight = 1.62f;
        public float catchDistance = 1.2f;
        public float searchSeconds = 5;
        [Header("Animation")]
        public AnimationClip detection;
        public AnimationClip jumpscare;
        [Min(.1f)] public float walkStrideSpeed = 1.2f;
        [Min(.1f)] public float runStrideSpeed = 4.5f;

        NavMeshAgent agent;
        PatientHearing hearing;
        bool orienting;
        public bool Listening => age >= gracePeriod && State != Mode.Detection &&
            State != Mode.Chase && State != Mode.Jumpscare;
        int waypoint;
        float age, remaining, repath;
        bool searching;
        static readonly int Action = Animator.StringToHash("Action");
        static readonly int Pace = Animator.StringToHash("Pace");

        void Start()
        {
            if (!player) player = FindAnyObjectByType<HospitalWalker>();
            agent = GetComponent<NavMeshAgent>();
            hearing = GetComponent<PatientHearing>();
            if (!agent.isOnNavMesh || !player || route == null || route.Length == 0)
            {
                Debug.LogError("The Patient needs a baked surface, patrol route and player.",this);
                enabled = false;
                return;
            }
            animator.applyRootMotion = false;
            Enter(Mode.Idle);
            remaining = Mathf.Min(4,gracePeriod);
        }

        public bool HasSight(bool requireCone = true)
        {
            Vector3 origin = transform.position + Vector3.up * eyeHeight;
            Vector3 delta = player.eyes.position - origin;
            if (requireCone && (delta.sqrMagnitude > sightDistance * sightDistance ||
                Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(delta,Vector3.up)) > fieldOfView*.5f)) return false;
            // The first solid collider must belong to the player. Trigger volumes never mask walls.
            if (Physics.Raycast(origin,delta,out var hit,delta.magnitude,Physics.AllLayers,QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(player.transform)) return false;
            // Reject pinholes, including the seam between the two closed exit leaves.
            if (!Physics.SphereCast(origin,.025f,delta,out hit,delta.magnitude,Physics.AllLayers,QueryTriggerInteraction.Ignore)) return true;
            return hit.transform.IsChildOf(player.transform);
        }

        void Update()
        {
            if (State == Mode.Jumpscare || !player || !agent.isOnNavMesh) return;
            age += Time.deltaTime;
            remaining -= Time.deltaTime;
            bool active = age >= gracePeriod;
            bool visible = active && HasSight();
            if (active && Vector3.Distance(transform.position,player.transform.position) <= catchDistance && HasSight(false))
            {
                Enter(Mode.Jumpscare);
                return;
            }
            if (visible)
            {
                LastSeen = player.transform.position;
                if (State == Mode.Investigate) Enter(Mode.Chase);
                else if (State == Mode.Patrol || State == Mode.Idle || State == Mode.Listen) Enter(Mode.Detection);
            }

            if (hearing && hearing.isActiveAndEnabled && hearing.Consume(agent, Listening && !visible))
            {
                if (State != Mode.Listen) Enter(Mode.Listen);
                else if (searching || orienting)
                {
                    searching=false;
                    orienting=true;
                    remaining=hearing.turnSeconds;
                }
                else agent.SetDestination(hearing.Destination);
            }

            switch(State)
            {
                case Mode.Idle:
                    if (remaining <= 0) Enter(Mode.Patrol);
                    break;
                case Mode.Patrol:
                    if (Arrived())
                    {
                        waypoint = (waypoint+1) % route.Length;
                        Enter(Random.value < idleChance ? Mode.Idle : Mode.Patrol);
                    }
                    break;
                case Mode.Detection:
                    Face(LastSeen);
                    if (remaining <= 0) Enter(visible ? Mode.Chase : Mode.Investigate);
                    break;
                case Mode.Chase:
                    if (!visible) Enter(Mode.Investigate);
                    else if (Time.time >= repath) Navigate(LastSeen);
                    break;
                case Mode.Listen:
                    if (!hearing || !hearing.isActiveAndEnabled) { Enter(Mode.Patrol); break; }
                    if (orienting)
                    {
                        Face(hearing.LastHeard);
                        if (remaining <= 0)
                        {
                            orienting=false;
                            agent.speed=hearing.travelSpeed;
                            agent.isStopped=false;
                            agent.SetDestination(hearing.Destination);
                            Animate(Mode.Patrol);
                        }
                        break;
                    }
                    goto case Mode.Investigate;
                case Mode.Investigate:
                    if (!searching && Arrived())
                    {
                        Stop();
                        searching = true;
                        remaining = State==Mode.Listen ? hearing.SearchTime : searchSeconds;
                        Animate(Mode.Idle);
                    }
                    else if (searching)
                    {
                        transform.Rotate(0,65*Time.deltaTime,0);
                        if (remaining <= 0) Enter(Mode.Patrol);
                    }
                    break;
            }
            if (!agent.isStopped)
            {
                var velocity = agent.desiredVelocity;
                if (velocity.sqrMagnitude > .01f) Face(transform.position + velocity);
                float stride = State == Mode.Patrol || State == Mode.Listen ? walkStrideSpeed : runStrideSpeed;
                animator.SetFloat(Pace,Mathf.Clamp(agent.velocity.magnitude/stride,.05f,2.5f),.07f,Time.deltaTime);
            }
        }

        void Face(Vector3 target)
        {
            Vector3 dir = Vector3.ProjectOnPlane(target-transform.position,Vector3.up);
            if (dir.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(dir),540*Time.deltaTime);
        }

        void Enter(Mode mode)
        {
            State = mode;
            searching = false;
            agent.updateRotation = false;
            orienting = mode == Mode.Listen;
            Animate(orienting ? Mode.Idle : mode == Mode.Investigate ? Mode.Chase : mode);
            switch (mode)
            {
                case Mode.Listen:
                    Stop();
                    remaining=hearing.turnSeconds;
                    break;
                case Mode.Patrol:
                    agent.speed = patrolSpeed;
                    Navigate(route[waypoint]);
                    break;
                case Mode.Idle:
                    Stop();
                    remaining = Random.Range(idleSeconds.x,idleSeconds.y);
                    break;
                case Mode.Detection:
                    Stop();
                    remaining = detection.length;
                    break;
                case Mode.Chase:
                case Mode.Investigate:
                    agent.speed = chaseSpeed;
                    Navigate(LastSeen);
                    break;
                case Mode.Jumpscare:
                    Stop();
                    GetComponent<PatientEnding>().Begin(player,animator,jumpscare.length);
                    break;
            }
        }

        void Animate(Mode state) => animator.SetInteger(Action,(int)state);

        void Navigate(Vector3 goal)
        {
            repath = Time.time + .12f;
            agent.isStopped = false;
            if (NavMesh.SamplePosition(goal,out var hit,1.4f,agent.areaMask)) goal=hit.position;
            agent.SetDestination(goal);
        }

        void Stop()
        {
            agent.velocity=Vector3.zero;
            agent.isStopped=true;
            agent.ResetPath();
        }

        bool Arrived() => !agent.pathPending && (!agent.hasPath ||
            agent.remainingDistance <= agent.stoppingDistance+.12f);
    }
}


