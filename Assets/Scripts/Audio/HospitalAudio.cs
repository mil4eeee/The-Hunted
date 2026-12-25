using UnityEngine;
using UnityEngine.AI;

namespace TheHunted
{
    // Presentation only. None of these cues issue gameplay noise events.
    public sealed class HospitalAudio : MonoBehaviour
    {
        [Header("Sound selection")]
        [Tooltip("Enable before entering Play Mode to hear the selected mix.")]
        public bool enablePlayback = false;
        static HospitalAudio active;
        public static bool PlaybackEnabled => active && active.isActiveAndEnabled && active.enablePlayback;
        [Tooltip("Set before Play. Disable to restore the original full mix.")]
        public bool quietHospital;
        public SpatialSound echoWalk=new SpatialSound(), echoRun=new SpatialSound();
        public SpatialSound flicker=new SpatialSound(), thud=new SpatialSound();
        public Vector2 flickerInterval=new Vector2(5.5f,12.5f);
        public static HospitalAudio Quiet {get; private set;}
        Light[] fixtures;
        float nextFlicker;
        bool quiet;

        void Awake()
        {
            if(!enablePlayback) { enabled=false; return; }
            active=this;
            quiet=quietHospital;
            if(quiet) Quiet=this;
        }

        void OnDestroy()
        {
            if(active==this) active=null;
            if(Quiet==this) Quiet=null;
        }

        void Flicker()
        {
            if(!player.enabled || Time.time<nextFlicker) return;
            nextFlicker=Time.time+Range(flickerInterval.x,flickerInterval.y);
            // Play intermittent starter clicks at a nearby fixture without altering illumination.
            Light picked=null;
            int candidates=0;
            foreach(var lamp in fixtures)
            {
                if(!lamp || !lamp.isActiveAndEnabled || lamp.name!="Emergency light") continue;
                if((lamp.transform.position-player.eyes.position).sqrMagnitude>49) continue;
                if(random.Next(++candidates)==0) picked=lamp;
            }
            if(picked) flicker.Play(picked.transform.position);
        }

        [Header("Full mix")]
        public HospitalWalker player;
        public PatientBrain patient;
        public AudioClip wardDrone, pursuit;
        public AudioClip[] pulses, breaths, alerts, scares, drips, ballasts;
        public SpatialSound bareFeet=new SpatialSound();
        [Header("Mix")]
        [Range(0,1)] public float ambience=.21f, music=.35f, heart=.24f, breathing=.39f;
        [Range(0,1)] public float detection=.43f, scare=.54f, electricity=.17f, water=.34f;
        [Header("Timing")]
        public Vector2 bpm=new Vector2(60,144);
        public Vector2 dripInterval=new Vector2(2.5f,8.6f);
        [Min(.2f)] public float walkStep=.82f, chaseStep=1.43f;
        [Header("World emitters")]
        public Vector3[] buzzPoints, dripPoints;

        AudioSource drone, chase, pulse, lungs, sting;
        AudioSource[] taps, hums;
        PatientEnding ending;
        NavMeshAgent agent;
        PatientBrain.Mode previous;
        Vector3 lastPosition;
        float tension, travelled, nextBeat, nextBreath, nextDrip, occlusionCheck, muffling=1;
        int lastBeat=-1,lastBreath=-1,lastDrip=-1,lastTap=-1,lastAlert=-1;
        readonly System.Random random=new System.Random();

        float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
        int Next(int length,ref int last)
        {
            int index=random.Next(length);
            if(index==last && length>1) index=(index+1+random.Next(length-1))%length;
            return last=index;
        }

        AudioSource Source(string label,float range=0)
        {
            var obj=new GameObject(label);
            obj.transform.SetParent(transform,false);
            var src=obj.AddComponent<AudioSource>();
            src.playOnAwake=false;
            src.dopplerLevel=0;
            if(range>0)
            {
                src.spatialBlend=1;
                src.minDistance=1;
                src.maxDistance=range;
                src.rolloffMode=AudioRolloffMode.Linear;
            }
            return src;
        }

        static void Loop(AudioSource src,AudioClip clip,float level)
        {
            if(!clip) return;
            src.loop=true;
            src.clip=clip;
            src.volume=level;
            src.Play();
        }

        void Start()
        {
            if(quiet)
            {
                fixtures=FindObjectsByType<Light>();
                nextFlicker=Time.time+Range(2,3.6f);
                return;
            }
            agent=patient.GetComponent<NavMeshAgent>();
            ending=patient.GetComponent<PatientEnding>();
            lastPosition=patient.transform.position;
            drone=Source("Ward air");
            chase=Source("Pursuit");
            pulse=Source("Pulse");
            lungs=Source("Patient breath",12);
            sting=Source("Threat cue");
            sting.priority=24;
            Loop(drone,wardDrone,0);
            hums=new AudioSource[buzzPoints.Length];
            for(int i=0;i<hums.Length;i++)
            {
                var src=hums[i]=Source("Ballast "+i,6.6f);
                src.transform.position=buzzPoints[i];
                src.pitch=Range(.974f,1.026f);
                if(ballasts.Length==0) continue;
                Loop(src,ballasts[i%ballasts.Length],electricity);
                src.time=Range(0,src.clip.length*.9f);
            }
            taps=new AudioSource[dripPoints.Length];
            for(int i=0;i<taps.Length;i++)
            {
                taps[i]=Source("Leak "+i,11);
                taps[i].transform.position=dripPoints[i];
            }
            nextDrip=Time.time+Range(.5f,2.8f);
        }

        void LateUpdate()
        {
            if(!player || !patient) return;
            if(quiet) { Flicker(); return; }
            var state=patient.State;
            bool caught=state==PatientBrain.Mode.Jumpscare;
            bool pursuing=state==PatientBrain.Mode.Chase;
            float now=Time.time, dt=Time.deltaTime;
            if(state!=previous)
            {
                if(state==PatientBrain.Mode.Detection && alerts.Length>0)
                    sting.PlayOneShot(alerts[Next(alerts.Length,ref lastAlert)],detection);
                if(pursuing && !chase.isPlaying)
                {
                    Loop(chase,pursuit,0);
                    if(pursuit) chase.time=6.4f*random.Next(6);
                }
                if(caught)
                {
                    sting.Stop();
                    lungs.Stop();
                    pulse.Stop();
                    if(scares.Length>0) sting.PlayOneShot(scares[random.Next(scares.Length)],scare);
                }
                previous=state;
            }
            float blend=caught ? 3.2f : pursuing ? 1.4f : .21f;
            chase.volume=Mathf.MoveTowards(chase.volume,pursuing ? music : 0,dt*blend);
            if(!pursuing && chase.volume<=0 && chase.isPlaying) chase.Stop();
            drone.volume=Mathf.MoveTowards(drone.volume,caught ? 0 : ambience*(pursuing?.39f:1),dt*(caught?1.6f:.1f));
            foreach(var src in hums) src.volume=Mathf.MoveTowards(src.volume,caught ? 0 : electricity,dt);
            if(caught || ending.ScreenMode!=PatientEnding.ScreenState.Playing) return;

            if(now>=nextDrip && taps.Length>0 && drips.Length>0)
            {
                var tap=taps[Next(taps.Length,ref lastTap)];
                tap.pitch=Range(.84f,1.18f);
                tap.PlayOneShot(drips[Next(drips.Length,ref lastDrip)],water*Range(.64f,1));
                nextDrip=now+Range(dripInterval.x,dripInterval.y);
            }

            Vector3 here=patient.transform.position;
            Vector3 head=here+Vector3.up*1.48f;
            lungs.transform.position=head;
            if(now>=occlusionCheck)
            {
                Vector3 ray=player.eyes.position-head;
                bool blocked=Physics.Raycast(head,ray,out var hit,ray.magnitude,~0,QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(player.transform) && !hit.transform.IsChildOf(patient.transform);
                muffling=blocked ? .26f : 1;
                occlusionCheck=now+.18f;
            }
            lungs.volume=Mathf.MoveTowards(lungs.volume,breathing*muffling,dt);
            if(now>=nextBreath && !lungs.isPlaying && breaths.Length>0)
            {
                lungs.pitch=Range(.91f,1.05f)*(pursuing?1.19f:1);
                lungs.clip=breaths[Next(breaths.Length,ref lastBreath)];
                lungs.Play();
                nextBreath=now+lungs.clip.length/lungs.pitch+Range(.06f,.74f);
            }

            float distance=Vector3.Distance(here,lastPosition);
            lastPosition=here;
            if(agent.isOnNavMesh && !agent.isStopped && distance<1.5f)
            {
                travelled+=distance;
                float stride=agent.speed>3 ? chaseStep : walkStep;
                if(travelled>=stride)
                {
                    travelled%=stride;
                    bareFeet.Play(here,muffling*(pursuing?1:.8f));
                }
            }
            else travelled=0;

            float effort=1-player.Fraction;
            float fear=pursuing ? 1 : state==PatientBrain.Mode.Detection ? .81f :
                state==PatientBrain.Mode.Investigate ? .5f : state==PatientBrain.Mode.Listen ? .19f : 0;
            float demand=Mathf.Max(fear,effort*.72f);
            tension=Mathf.MoveTowards(tension,demand,dt*(demand>tension ? 1.25f : .13f));
            if(now>=nextBeat && tension>.04f && pulses.Length>0)
            {
                pulse.pitch=Range(.96f,1.04f)+tension*.075f;
                pulse.PlayOneShot(pulses[Next(pulses.Length,ref lastBeat)],heart*tension);
                nextBeat=now+60/Mathf.Max(40,Mathf.Lerp(bpm.x,bpm.y,tension))*Range(.97f,1.03f);
            }
        }
    }
}

