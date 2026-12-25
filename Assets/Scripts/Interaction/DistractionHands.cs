using UnityEngine;
using UnityEngine.InputSystem;

namespace TheHunted
{
    // Run before HospitalWalker so the click used to regain focus never throws an item.
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(HospitalWalker))]
    public sealed class DistractionHands : MonoBehaviour
    {
        [Range(.3f,3)] public float reach=3;
        public float throwSpeed=10, bumpSpeed=2.8f;
        public Vector3 holdOffset=new Vector3(.27f,-.21f,.59f);
        public LayerMask interactionMask=~0;
        [Range(0,.12f)] public float aimTolerance=.075f;
        public NoiseProp Held {get;private set;}
        HospitalWalker player;
        CharacterController motor;
        Camera view;
        NoiseProp focus;
        EscapeTarget target, holding;
        float elapsed;
        Vector3 startedAt;

        void CancelHold()
        {
            holding=null;
            elapsed=0;
        }

        void Use(EscapeTarget selected, Keyboard keyboard)
        {
            if(holding && (selected!=holding || !keyboard.eKey.isPressed ||
                Vector3.Distance(transform.position,startedAt)>.35f)) CancelHold();
            if(!selected) return;
            if(keyboard.eKey.wasPressedThisFrame)
            {
                if(!selected.NeedsHold) { selected.Interact(); return; }
                holding=selected;
                startedAt=transform.position;
            }
            if(!holding) return;
            elapsed+=Time.deltaTime;
            if(elapsed<holding.power.startDuration) return;
            holding.Interact();
            CancelHold();
        }
        bool blocked;
        float bumpReady;
        readonly RaycastHit[] hits=new RaycastHit[24];

        void Awake()
        {
            player=GetComponent<HospitalWalker>();
            motor=GetComponent<CharacterController>();
            view=player.eyes.GetComponent<Camera>();
        }

        bool Active => player.enabled && Cursor.lockState==CursorLockMode.Locked;

        // Looking down can intersect our own controller. Keep the nearest other hit,
        // including walls and furniture, rather than filtering only for pickups.
        Collider FirstHit(Vector3 direction,float radius=0,bool essentialsOnly=false)
        {
            var origin=player.eyes.position;
            int count=radius>0
                ? Physics.SphereCastNonAlloc(origin,radius,direction.normalized,hits,reach,interactionMask,QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin,direction.normalized,hits,reach,interactionMask,QueryTriggerInteraction.Ignore);
            Collider best=null;
            float distance=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                if(hits[i].collider==motor || hits[i].distance>=distance) continue;
                if(essentialsOnly && (!hits[i].collider.TryGetComponent<EscapeTarget>(out var e) ||
                    (e.kind!=UseKind.Key && e.kind!=UseKind.Fuse && e.kind!=UseKind.Card))) continue;
                best=hits[i].collider;
                distance=hits[i].distance;
            }
            return best;
        }

        void Update()
        {
            if(!Active) { CancelHold(); return; }
            var mouse=Mouse.current;
            var keyboard=Keyboard.current;
            if(mouse==null || keyboard==null) return;
            var eyes=player.eyes;
            var hit=FirstHit(eyes.forward);
            target=hit ? hit.GetComponentInParent<EscapeTarget>() : null;
            if(!target && aimTolerance>0)
            {
                var nearby=FirstHit(eyes.forward,aimTolerance,true);
                var small=nearby ? nearby.GetComponentInParent<EscapeTarget>() : null;
                if(small && (small.kind==UseKind.Key || small.kind==UseKind.Fuse || small.kind==UseKind.Card)
                    && FirstHit(nearby.bounds.center-eyes.position)==nearby) target=small;
            }
            focus=null;
            Use(target,keyboard);
            if(Held)
            {
                if(mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                    Release(mouse.rightButton.wasPressedThisFrame);
                return;
            }
            if(target) return;
            NoiseProp item=hit ? hit.GetComponent<NoiseProp>() : null;
            if(!item && aimTolerance>0)
            {
                hit=FirstHit(eyes.forward,aimTolerance);
                if(!hit || !hit.TryGetComponent(out item)) return;
                // Confirm a direct camera ray can actually reach the assisted target.
                if(FirstHit(item.transform.position-eyes.position)!=hit) return;
            }
            if(!item || !item.throwable) return;
            focus=item;
            if(!keyboard.eKey.wasPressedThisFrame) return;
            blocked=false;
            Held=item;
            Held.Hold();
            focus=null;
        }

        void LateUpdate()
        {
            if(!Held) return;
            if(!player.enabled) { Held.gameObject.SetActive(false); Held=null; return; }
            var eyes=player.eyes;
            Vector3 offset=eyes.rotation*holdOffset;
            float distance=Clearance(offset,Held.clearance);
            Held.transform.SetPositionAndRotation(eyes.position+offset.normalized*distance,
                Quaternion.Euler(0,eyes.eulerAngles.y,0));
            if(blocked && distance>.4f) blocked=false;
        }

        float Clearance(Vector3 direction,float radius)
        {
            float length=direction.magnitude;
            int n=Physics.SphereCastNonAlloc(player.eyes.position,radius,direction.normalized,hits,length,
                interactionMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(hits[i].collider!=motor) length=Mathf.Min(length,Mathf.Max(.05f,hits[i].distance-.025f));
            return length;
        }

        void Release(bool quiet)
        {
            var eyes=player.eyes;
            Vector3 delta=quiet ? transform.forward*.64f-Vector3.up*.25f : eyes.forward*.63f;
            float distance=Clearance(delta,Held.clearance);
            Vector3 point=eyes.position+delta.normalized*distance;
            blocked=distance<Held.clearance+.09f;
            if(blocked) return;
            Held.Release(point,quiet ? Vector3.zero : eyes.forward*throwSpeed,motor,quiet);
            Held=null;
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if(Time.time<bumpReady || !hit.collider.TryGetComponent<NoiseProp>(out var prop)) return;
            var body=hit.rigidbody;
            if(!body || body.isKinematic) return;
            Vector3 push=Vector3.ProjectOnPlane(hit.moveDirection,Vector3.up);
            if(push.sqrMagnitude<.01f) return;
            bumpReady=Time.time+.22f;
            body.AddForceAtPosition((push.normalized+Vector3.up*.22f)*bumpSpeed,
                body.worldCenterOfMass+Vector3.up*.045f,ForceMode.VelocityChange);
        }

        void OnGUI()
        {
            if(!Active || !view || Event.current.type!=EventType.Repaint) return;
            float x=Screen.width*.5f,y=Screen.height*.5f;
            GUI.DrawTexture(new Rect(x-1.5f,y-1.5f,3,3),Texture2D.whiteTexture);
            if(target)
            {
                var r=new Rect(x-165,y+44,330,36);
                GUI.color=new Color(.02f,.035f,.03f,.83f);
                GUI.DrawTexture(r,Texture2D.whiteTexture);
                GUI.color=Color.white;
                GUI.Label(r,target.Prompt,new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=16});
                if(holding) GUI.DrawTexture(new Rect(r.x,r.yMax,r.width*Mathf.Clamp01(elapsed/holding.power.startDuration),3),Texture2D.whiteTexture);
                return;
            }
            if(!Held && !focus) return;
            string text=Held ? (blocked ? "Make room to release" : "LMB   Throw       RMB   Drop quietly") :
                "E   Pick up "+focus.itemName;
            var rect=new Rect(x-164,y+54,328,36);
            GUI.color=new Color(.02f,.04f,.04f,.84f);
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;
            GUI.Label(rect,text,new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=16});
        }
    }
}


