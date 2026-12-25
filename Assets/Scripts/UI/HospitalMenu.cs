using UnityEngine;
using UnityEngine.InputSystem;

namespace TheHunted
{
    // Owned by PatientEnding so the title and the ending never process the same click.
    internal sealed class HospitalMenu
    {
        static readonly string[] Options = { "Start Game", "Controls", "Quit" };
        static readonly string[,] Keys = {
            {"W A S D", "Move"}, {"Mouse", "Look around"}, {"Left Shift", "Sprint"},
            {"Left Ctrl", "Crouch"}, {"E", "Interact / pick up"}, {"Hold E", "Start generator"},
            {"Left click", "Throw"}, {"Right click", "Drop quietly"}, {"F", "Flashlight"}
        };
        static readonly Color Paper = new Color(.92f,.91f,.86f);
        static readonly Color Rose = new Color(.96f,.33f,.27f);
        static readonly Color Muted = new Color(.70f,.73f,.71f);
        readonly Texture2D veil;
        bool controls;
        int selected;
        Vector2 lastPointer;
        float Scale => Mathf.Min(Screen.width/1280f,Screen.height/720f);
        float X => Screen.width*.095f;
        float Y => (Screen.height-720*Scale)*.5f;
        Rect Area(float x,float y,float width,float height) =>
            new Rect(X+x*Scale,Y+y*Scale,width*Scale,height*Scale);
        Rect Button(int i) => Area(0,controls ? 561 : 355+i*63,318,52);

        public HospitalMenu(HospitalWalker walker, PatientBrain brain)
        {
            walker.enabled=false;
            brain.enabled=false;
            walker.flashlight.enabled=false;
            walker.eyes.SetPositionAndRotation(new Vector3(14,1.43f,8.12f),Quaternion.Euler(1,69,0));
            walker.eyes.GetComponent<Camera>().fieldOfView=61;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            veil=new Texture2D(256,128,TextureFormat.RGBA32,false);
            veil.wrapMode=TextureWrapMode.Clamp;
            for (int y=0;y<128;y++)
            for (int x=0;x<256;x++)
            {
                float u=x/255f, v=y/127f;
                float a=Mathf.Lerp(.97f,.08f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.71f,u)));
                a+=.66f*Mathf.Pow(Mathf.Abs(2*v-1),3)+.36f*Mathf.Pow(u,9);
                veil.SetPixel(x,y,new Color(.012f,.022f,.024f,Mathf.Clamp01(a)));
            }
            veil.Apply(false,true);
        }

        public void Dispose() { if (veil) Object.Destroy(veil); }

        // 0 starts a new round, 2 exits, -1 stays on this screen.
        public int Input()
        {
            var k=Keyboard.current;
            var m=Mouse.current;
            bool choose=false;
            int count=controls ? 1 : Options.Length;
            if(k!=null)
            {
                if(controls && k.escapeKey.wasPressedThisFrame){ controls=false; selected=1; return -1; }
                if(k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame)
                    selected=(selected+count-1)%count;
                if(k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame)
                    selected=(selected+1)%count;
                choose=k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
            }
            if(m!=null)
            {
                Vector2 pos=m.position.ReadValue();
                pos.y=Screen.height-pos.y;
                for(int i=0;i<count;i++)
                {
                    if(!Button(i).Contains(pos))continue;
                    bool click=m.leftButton.wasPressedThisFrame;
                    if(click || pos!=lastPointer)selected=i;
                    choose|=click;
                }
                lastPointer=pos;
            }
            if(!choose)return -1;
            if(controls || selected==1){controls=!controls; selected=controls ? 0 : 1;return -1;}
            return selected;
        }

        void Text(Rect r,string value,float size,Color color,bool bold=false)
        {
            var style=new GUIStyle(GUI.skin.label) {
                fontSize=Mathf.Max(9,Mathf.RoundToInt(size*Scale)),
                fontStyle=bold ? FontStyle.Bold : FontStyle.Normal,
                alignment=TextAnchor.MiddleLeft,padding=new RectOffset(),wordWrap=false
            };
            style.normal.textColor=color;
            GUI.Label(r,value,style);
        }
        static void Block(Rect r,Color color)
        {
            GUI.color=color;
            GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
        public void Draw()
        {
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),veil);
            Block(Area(0,99,7,7),Color.Lerp(Rose,new Color(.55f,.1f,.08f),.5f+.5f*Mathf.Sin(Time.unscaledTime*2)));
            Text(Area(19,87,400,30),controls ? "T H E   H U N T E D" : "H O S P I T A L    /    W A R D   0 1",13,Muted,true);
            if(controls)
            {
                Text(Area(-2,123,480,66),"Controls",48,Paper,true);
                for(int i=0;i<Keys.GetLength(0);i++)
                {
                    Text(Area(0,206+i*37,140,32),Keys[i,0],17,Paper,true);
                    Text(Area(145,206+i*37,300,32),Keys[i,1],17,Muted);
                }
            }
            else
            {
                Text(Area(1,144,300,48),"T H E",34,Paper,true);
                Text(Area(-5,173,650,126),"HUNTED",106,Paper,true);
                Block(Area(0,308,72,3),Rose);
            }
            for(int i=0;i<(controls ? 1 : 3);i++)
            {
                var r=Button(i);
                bool hot=i==selected;
                Block(r,hot ? new Color(.91f,.90f,.85f,.98f) : new Color(.2f,.24f,.23f,.32f));
                if(hot)Block(new Rect(r.x,r.y,5*Scale,r.height),Rose);
                Text(new Rect(r.x+22*Scale,r.y,r.width-48*Scale,r.height),controls ? "Back" : Options[i],21,
                    hot ? new Color(.06f,.08f,.08f) : Paper,hot);
                if(hot)Text(new Rect(r.xMax-34*Scale,r.y,32*Scale,r.height),controls ? "<" : ">",20,Color.black,true);
            }
            Text(Area(0,642,560,30),controls ? "ESC   Back" : "W / S   Navigate      ENTER   Select",14,Muted);
        }
    }
}
