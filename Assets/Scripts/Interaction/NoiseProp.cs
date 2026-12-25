using UnityEngine;

namespace TheHunted
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class NoiseProp : MonoBehaviour
    {
        public string itemName;
        public NoiseKind kind;
        public bool throwable=true, fragile;
        [Min(.1f)] public float radius=13, breakRadius=21;
        [Min(.1f)] public float minimumImpact=1.1f, fullImpact=6, breakSpeed=4.8f;
        [Min(.05f)] public float cooldown=.65f;
        public SpatialSound impact=new SpatialSound(), shatter=new SpatialSound();
        public float clearance=.16f;

        Rigidbody body;
        Collider shape;
        float ready, quietUntil;
        bool held, broken, thrown;
        bool upright;
        Collider owner;

        void Awake()
        {
            body=GetComponent<Rigidbody>();
            shape=GetComponent<Collider>();
            upright=transform.up.y>.7f;
        }

        public void Hold()
        {
            thrown=false;
            held=true;
            shape.enabled=false;
            body.collisionDetectionMode=CollisionDetectionMode.Discrete;
            body.isKinematic=true;
            body.interpolation=RigidbodyInterpolation.None;
        }

        public void Release(Vector3 position,Vector3 velocity,Collider player,bool quiet)
        {
            transform.position=position;
            thrown=!quiet;
            held=false;
            body.isKinematic=false;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.interpolation=RigidbodyInterpolation.Interpolate;
            shape.enabled=true;
            owner=player;
            Physics.IgnoreCollision(shape,player,true);
            body.linearVelocity=velocity;
            body.angularVelocity=quiet ? Vector3.zero : transform.right*6;
            quietUntil=quiet ? Time.time+1.4f : 0;
            ready=0;
            upright=transform.up.y>.7f;
        }

        void FixedUpdate()
        {
            if(held || broken) return;
            if(owner && !shape.bounds.Intersects(owner.bounds))
            {
                Physics.IgnoreCollision(shape,owner,false);
                owner=null;
            }
            if(body.IsSleeping()) { thrown=false; return; }
            if(transform.up.y>.8f) upright=true;
            if(!upright || transform.up.y>.36f) return;
            upright=false;
            float speed=body.linearVelocity.magnitude+body.angularVelocity.magnitude*clearance;
            // A thrown bottle must hit a surface before it makes noise or breaks.
            if(Physics.Raycast(body.worldCenterOfMass,Vector3.down,clearance+.08f,~0,QueryTriggerInteraction.Ignore))
                Strike(transform.position,speed,false);
        }

        void OnCollisionEnter(Collision collision)
        {
            if(collision.contactCount==0) return;
            var contact=collision.GetContact(0);
            // One thud at the first physical contact, independently of AI impact cooldowns.
            if(thrown)
            {
                thrown=false;
                var mix=HospitalAudio.Quiet;
                if(mix) mix.thud.Play(contact.point,Mathf.Lerp(.55f,1,Mathf.InverseLerp(0,9,collision.relativeVelocity.magnitude)));
            }
            float speed=Mathf.Abs(Vector3.Dot(contact.normal,collision.relativeVelocity));
            Strike(contact.point,speed,true);
        }

        void Strike(Vector3 point,float speed,bool contact)
        {
            if(held || broken || Time.time<quietUntil || speed<minimumImpact) return;
            bool smash=contact && fragile && speed>=breakSpeed;
            if(!smash && Time.time<ready) return;
            ready=Time.time+cooldown;
            float strength=smash ? 1 : Mathf.Lerp(.38f,1,Mathf.InverseLerp(minimumImpact,fullImpact,speed));
            NoiseBus.Emit(gameObject,point,smash ? breakRadius : radius,smash ? NoiseKind.Shatter : kind,strength);
            if(!HospitalAudio.Quiet) (smash ? shatter : impact).Play(point,strength);
            if(!smash) return;
            broken=true;
            shape.enabled=false;
            Destroy(gameObject);
        }
    }
}

