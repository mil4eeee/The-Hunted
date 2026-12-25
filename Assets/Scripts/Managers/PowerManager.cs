using UnityEngine;
using UnityEngine.AI;

namespace TheHunted
{
    public sealed class PowerManager : MonoBehaviour
    {
        public HospitalWalker player;
        public PatientBrain patient;
        public GameObject installedFuse;
        public Transform breaker, generator, reader;
        public Renderer panelLamp, generatorLamp, readerLamp;
        public Material green;
        public WardDoor exit;
        public WardLighting lightingSystem;
        [Min(.5f)] public float startDuration=4;
        public float generatorRange=46,exitRange=27;
        public bool HasKey {get;private set;}
        public bool HasFuse {get;private set;}
        public bool HasCard {get;private set;}
        public bool MaintenanceOpen {get;private set;}
        public bool Inspected {get;private set;}
        public bool FuseInstalled {get;private set;}
        public bool BreakerEnabled {get;private set;}
        public bool GeneratorRunning {get;private set;}
        public bool MainPowerRestored => GeneratorRunning;
        public bool SecurityRoomUnlocked => MainPowerRestored;
        public bool ExitUnlocked {get;private set;}
        public bool Escaped {get;private set;}
        string message;
        float until;
        public string Objective => ExitUnlocked ? (exit.FullyOpen ? "Cross the emergency exit" : "Exit opening — stay alive") :
            HasCard && MainPowerRestored ? "Use the card at Reception’s emergency exit" :
            MainPowerRestored ? "Search Security for the exit access card" :
            BreakerEnabled ? "Start the generator" :
            FuseInstalled ? "Activate the breaker" :
            !HasKey ? "Find the Maintenance Key at Reception" :
            !MaintenanceOpen ? "Unlock Maintenance" :
            HasFuse ? "Install the fuse in Maintenance" :
            !Inspected ? "Inspect the electrical panel in Maintenance" :
            "Find the electrical fuse in Storage";

        public void Notify(string text)
        {
            message=text;
            until=Time.time+2.65f;
        }

        public bool Collect(UseKind kind)
        {
            switch(kind)
            {
                case UseKind.Key when !HasKey: HasKey=true; Notify("Maintenance Key collected"); return true;
                case UseKind.Fuse when !HasFuse && !FuseInstalled: HasFuse=true; Notify("Electrical Fuse collected"); return true;
                case UseKind.Card when !HasCard: HasCard=true; Notify("Exit Access Card collected"); return true;
                default:return false;
            }
        }

        public bool UnlockMaintenance()
        {
            if(!HasKey){ Notify("Locked. A maintenance key is required."); return false; }
            MaintenanceOpen=true;
            Notify("Maintenance unlocked");
            return true;
        }

        public void Panel()
        {
            Inspected=true;
            if(!FuseInstalled)
            {
                if(!HasFuse){ Notify("Electrical failure. Missing fuse."); return; }
                HasFuse=false;
                FuseInstalled=true;
                installedFuse.SetActive(true);
                Notify("Fuse installed");
                return;
            }
            if(BreakerEnabled) return;
            BreakerEnabled=true;
            panelLamp.sharedMaterial=green;
            Notify("Breaker enabled");
        }

        public void StartGenerator()
        {
            if(GeneratorRunning) return;
            if(!FuseInstalled){ Notify("Install the missing fuse first."); return; }
            if(!BreakerEnabled){ Notify("Activate the breaker first."); return; }
            GeneratorRunning=true;
            generatorLamp.sharedMaterial=green;
            lightingSystem.Restore();
            patient.sightDistance+=1;
            patient.searchSeconds+=1;
            var ears=patient.GetComponent<PatientHearing>();
            ears.searchDuration+=new Vector2(1,0);
            // The sound is tied to the machine, not to the player's position.
            NoiseBus.Emit(generator.gameObject,generator.position+Vector3.back*1.2f,generatorRange,NoiseKind.Generator);
            Notify("Power restored. Security unlocked.");
        }

        public void ReadCard()
        {
            if(ExitUnlocked) return;
            if(!MainPowerRestored){Notify("ACCESS DENIED — Main power offline.");return;}
            if(!HasCard){Notify("ACCESS DENIED — Exit access card required.");return;}
            ExitUnlocked=true;
            readerLamp.sharedMaterial=green;
            exit.BeginExit();
            NoiseBus.Emit(reader.gameObject,reader.position,exitRange,NoiseKind.Exit);
            Notify("Access granted. Opening emergency exit.");
        }

        void Update()
        {
            if(BreakerEnabled)
                breaker.localRotation=Quaternion.RotateTowards(breaker.localRotation,Quaternion.Euler(-34,0,0),240*Time.deltaTime);
        }

        void OnTriggerEnter(Collider other) => TryEscape(other);
        void OnTriggerStay(Collider other) => TryEscape(other);
        void TryEscape(Collider other)
        {
            if(!ExitUnlocked || !exit.FullyOpen || Escaped || !player.enabled ||
                other.gameObject!=player.gameObject || player.transform.position.z>-.65f ||
                patient.State==PatientBrain.Mode.Jumpscare) return;
            Escaped=true;
            player.enabled=false;
            patient.enabled=false;
            var agent=patient.GetComponent<NavMeshAgent>();
            if(agent.isOnNavMesh){ agent.isStopped=true; agent.ResetPath(); }
            patient.GetComponent<PatientEnding>().Win();
        }

        void OnGUI()
        {
            if(!player.enabled || Event.current.type!=EventType.Repaint) return;
            var style=new GUIStyle(GUI.skin.label){fontSize=Mathf.Clamp(Screen.height/53,14,21)};
            float x=Screen.width*.025f,y=Screen.height*.045f;
            Text(new Rect(x,y,Screen.width-x,36),Objective,style);
            if(Time.time<until)
            {
                style.alignment=TextAnchor.MiddleCenter;
                Text(new Rect(0,Screen.height*.77f,Screen.width,44),message,style);
            }
        }
        static void Text(Rect r,string value,GUIStyle style)
        {
            style.normal.textColor=Color.black;
            GUI.Label(new Rect(r.x+1,r.y+1,r.width,r.height),value,style);
            style.normal.textColor=new Color(.89f,.93f,.91f);
            GUI.Label(r,value,style);
        }
    }
}

