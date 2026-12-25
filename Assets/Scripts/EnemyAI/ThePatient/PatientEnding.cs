using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TheHunted
{
    public sealed class PatientEnding : MonoBehaviour
    {
        public enum ScreenState { Playing, Scare, GameOver, Menu, Victory }
        public ScreenState ScreenMode { get; private set; }
        [Range(0,4)] public float shakeDegrees = 1.35f;
        [Range(.1f,1)] public float fadeSeconds = .42f;
        public Color accent = new Color(.63f,.86f,.76f);
        [Range(40,75)] public float scareFov = 51;
        Camera view;
        float initialFov;
        HospitalWalker player;
        Transform head;
        float start, length;
        int selected;
        bool loading;
        Vector2 lastMouse;

        HospitalMenu title;
        static bool directStart;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStartup() => directStart=false;

        void Start()
        {
            if(directStart){ directStart=false; return; }
            var brain=GetComponent<PatientBrain>();
            if(!brain || !brain.player) return;
            ScreenMode=ScreenState.Menu;
            title=new HospitalMenu(brain.player,brain);
        }

        void OnDestroy() => title?.Dispose();

        void Reload(bool play)
        {
            loading=true;
            directStart=play;
            SceneManager.LoadScene(gameObject.scene.path);
        }

        public void Win()
        {
            ScreenMode=ScreenState.Victory;
            selected=0;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }

        public void Begin(HospitalWalker target,Animator rig,float duration)
        {
            player=target;
            player.enabled=false;
            view=player.eyes.GetComponent<Camera>();
            initialFov=view.fieldOfView;
            // Keep the face readable at close range even if the torch was off.
            player.flashlight.enabled=true;
            player.flashlight.color=new Color(.73f,.88f,.87f);
            Cursor.lockState=CursorLockMode.Locked;
            Cursor.visible=false;
            Vector3 direction=Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up);
            if (direction.sqrMagnitude>.0001f) transform.rotation=Quaternion.LookRotation(direction);
            player.transform.rotation=Quaternion.LookRotation(-transform.forward);
            head=rig.GetBoneTransform(HumanBodyBones.Head);
            start=Time.time;
            length=duration;
            ScreenMode=ScreenState.Scare;
        }

        void LateUpdate()
        {
            if (ScreenMode!=ScreenState.Scare) return;
            float t=Time.time-start;
            Vector3 target=head.position+Vector3.up*.07f;
            var eyes=player.eyes;
            view.fieldOfView=Mathf.SmoothStep(initialFov,scareFov,t/.38f);
            player.flashlight.intensity=.72f*Mathf.Clamp((target-eyes.position).sqrMagnitude,.12f,1.4f);
            var look=Quaternion.LookRotation(target-eyes.position);
            float amplitude=shakeDegrees*Mathf.Clamp01(t*6)*Mathf.Clamp01(length-t);
            eyes.rotation=look*Quaternion.Euler(Mathf.Sin(43*t)*amplitude,Mathf.Cos(31*t)*amplitude,0);
            if (t<length+fadeSeconds) return;
            ScreenMode=ScreenState.GameOver;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }

        Rect Button(int i) => new Rect(Screen.width*.5f-148,Screen.height*.52f+i*62,296,49);

        void Update()
        {
            if (loading || ScreenMode is ScreenState.Playing or ScreenState.Scare) return;
            if(title!=null)
            {
                int action=title.Input();
                if(action==0) Reload(true);
                if(action==2)
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.ExitPlaymode();
#else
                    Application.Quit();
#endif
                }
                return;
            }
            var k=Keyboard.current;
            var m=Mouse.current;
            bool enter=false;
            if (k!=null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame ||
                    k.tabKey.wasPressedThisFrame) selected=1-selected;
                enter=k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
            }
            if (m!=null)
            {
                var pos=m.position.ReadValue();
                pos.y=Screen.height-pos.y;
                for (int i=0;i<2;i++)
                {
                    if (!Button(i).Contains(pos)) continue;
                    bool click=m.leftButton.wasPressedThisFrame;
                    if (click || pos!=lastMouse) selected=i;
                    enter |= click;
                }
                lastMouse=pos;
            }
            if (!enter) return;
            Reload(selected==0);
        }

        static void Panel(Rect rect, Color color)
        {
            GUI.color=color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }

        void OnGUI()
        {
            if (ScreenMode==ScreenState.Playing || Event.current.type!=EventType.Repaint) return;
            GUI.depth=-100;
            if(title!=null){ title.Draw(); return; }
            bool scare=ScreenMode==ScreenState.Scare;
            float alpha=scare ? Mathf.Clamp01((Time.time-start-length)/fadeSeconds) : 1;
            Panel(new Rect(0,0,Screen.width,Screen.height),new Color(.009f,.017f,.016f,alpha));
            if (scare) return;
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=16};
            style.normal.textColor=accent;
            float y=Screen.height*.52f;
            GUI.Label(new Rect(0,y-164,Screen.width,32),ScreenMode==ScreenState.Victory ? "T H E   H U N T E D" : "T H E   P A T I E N T",style);
            style.fontSize=Mathf.Min(56,Screen.width/12);
            style.normal.textColor=Color.white;
            GUI.Label(new Rect(0,y-135,Screen.width,88),ScreenMode==ScreenState.Victory ? "YOU ESCAPED" : "GAME OVER",style);
            style.fontSize=19;
            for (int i=0;i<2;i++)
            {
                var r=Button(i);
                Panel(r,selected==i ? accent : new Color(.07f,.11f,.105f));
                style.normal.textColor=selected==i ? Color.black : Color.white;
                GUI.Label(r,i==0 ? "Restart" : "Main Menu",style);
            }
        }
    }
}



