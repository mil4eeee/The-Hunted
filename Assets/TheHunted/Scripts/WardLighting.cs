using UnityEngine;
namespace TheHunted
{
    public sealed class WardLighting : MonoBehaviour
    {
        public Light[] lamps;
        public Renderer[] fixtures;
        public Material warm, cold, failed;
        public bool flickering=true;
        public Color emergency=new Color(1,.19f,.115f);
        public Color fluorescent=new Color(.65f,.87f,.86f);
        public float restoreSeconds=4.2f;
        float restored=-1;
        float[] pulse, next;
        int[] skin;
        readonly System.Random variation=new System.Random(671);
        public void Restore() => restored=Time.time;
        void Awake()
        {
            pulse=new float[lamps.Length]; next=new float[lamps.Length]; skin=new int[lamps.Length];
            for(int i=0;i<lamps.Length;i++) next[i]=Time.time+1+(float)variation.NextDouble()*6;
            RenderSettings.ambientLight=new Color(.123f,.134f,.139f);
            Update();
        }
        void Update()
        {
            for(int i=0;i<lamps.Length;i++)
            {
                var l=lamps[i];
                bool broken=i==6 || i==19;
                float progress=restored<0 ? 0 : Mathf.SmoothStep(0,1,
                    (Time.time-restored-restoreSeconds*i/lamps.Length)*2);
                bool faulty=i%5==2;
                if(flickering && faulty && Time.time>=next[i])
                {
                    next[i]=Time.time+4+(float)variation.NextDouble()*10;
                    pulse[i]=Time.time+.19f;
                }
                bool dim=flickering && faulty && pulse[i]>Time.time;
                bool backup=i%4==1;
                int state=broken || dim ? 1 : backup || progress>.46f ? 2 : 3;
                if(skin[i]!=state)
                {
                    skin[i]=state;
                    if(fixtures[i]) fixtures[i].sharedMaterial=state==1 ? failed : state==2 ? cold : warm;
                }
                l.color=Color.Lerp(backup ? fluorescent : emergency,fluorescent,progress);
                l.intensity=broken ? 0 : (dim ? .14f : 1)*Mathf.Lerp(backup ? .28f : .48f,.94f,progress);
            }
        }
    }
}
