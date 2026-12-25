using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheHunted
{
    // Presentation only. The walker owns all timing and movement decisions.
    public sealed class StaminaFeedback
    {
        [System.Serializable]
        public sealed class Settings
        {
            [Range(.05f,.6f)] public float lowThreshold = .30f;
            [Range(0,10)] public float sprintFov = 5;
            [Min(.01f)] public float fovResponse = 6;
            public bool breathing = true;
            [Range(0,.025f)] public float breathHeight = .009f;
            [Range(.1f,1)] public float breathsPerSecond = .54f;
            public bool vignette = true;
            [Range(0,.5f)] public float darkness = .25f;
            [Min(0)] public float fullHold = 1.5f;
            public Vector2 margin = new Vector2(40,40);
            public Vector2 size = new Vector2(220,6);
            public Color rested = new Color(.86f,.89f,.87f);
            public Color amber = new Color(.8f,.66f,.44f);
            public Color low = new Color(.60f,.22f,.19f);
        }

        readonly Settings settings;
        readonly Camera camera;
        readonly float baseFov;
        readonly GameObject root;
        readonly CanvasGroup track;
        readonly Image fill, background;
        readonly RawImage edges;
        readonly Texture2D gradient;
        readonly Volume volume;
        readonly VolumeProfile profile;
        float phase, stress, peak, linger, shown = 1;
        bool depleted;

        static T Add<T>(string name, Transform parent) where T : Graphic
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var graphic = obj.AddComponent<T>();
            graphic.raycastTarget = false;
            var rect = graphic.rectTransform;
            rect.anchorMin = rect.pivot = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return graphic;
        }

        public StaminaFeedback(Camera view, Settings config)
        {
            camera = view;
            settings = config;
            baseFov = view.fieldOfView;
            root = new GameObject("Stamina HUD", typeof(RectTransform), typeof(Canvas));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -20;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.matchWidthOrHeight = .5f;

            if (view.TryGetComponent<UniversalAdditionalCameraData>(out var data) &&
                data.renderPostProcessing && (data.volumeLayerMask.value & 1) != 0)
            {
                volume = root.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 100;
                volume.weight = 0;
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.hideFlags = HideFlags.DontSave;
                profile.Add<Vignette>().intensity.Override(1);
                volume.sharedProfile = profile;
            }
            else
            {
                // The original Hospital camera has no post stack. Keep the centre clear.
                edges = Add<RawImage>("Peripheral shadow", root.transform);
                const int n = 128;
                gradient = new Texture2D(n,n,TextureFormat.RGBA32,false);
                gradient.wrapMode = TextureWrapMode.Clamp;
                for (int y=0;y<n;y++)
                for (int x=0;x<n;x++)
                {
                    float u = 2f*x/(n-1)-1, v = 2f*y/(n-1)-1;
                    float a = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,1.32f,Mathf.Sqrt(u*u+v*v)));
                    gradient.SetPixel(x,y,new Color(0,0,0,a));
                }
                gradient.Apply(false,true);
                edges.texture = gradient;
                edges.enabled = false;
            }
            var bar = background = Add<Image>("Stamina track", root.transform);
            bar.color = new Color(.012f,.017f,.018f,.72f);
            var r = bar.rectTransform;
            r.anchorMax = Vector2.zero;
            r.anchoredPosition = config.margin;
            r.sizeDelta = config.size;
            track = bar.gameObject.AddComponent<CanvasGroup>();
            track.blocksRaycasts = false;
            track.alpha = 0;
            fill = Add<Image>("Reserve",r);
            fill.color = config.rested;
        }

        void Shade(float amount)
        {
            if (volume) volume.weight = amount;
            if (!edges) return;
            edges.enabled = amount > .001f;
            edges.color = new Color(1,1,1,amount);
        }

        public float Tick(HospitalWalker player, float dt)
        {
            float value = player.Fraction;
            if (value < 1 || player.Sprinting) linger = settings.fullHold;
            else linger = Mathf.Max(0, linger-dt);
            bool show = value < 1 || player.Sprinting || linger > 0;
            if (show && track.alpha == 0) track.alpha = .24f;
            track.alpha = Mathf.MoveTowards(track.alpha,show ? 1 : 0,dt*(show ? 7 : 2.4f));
            shown = Mathf.Lerp(shown,value,1-Mathf.Exp(-18*dt));
            if (Mathf.Abs(shown-value)<.001f) shown = value;
            fill.rectTransform.anchorMax = new Vector2(shown,1);
            float pulse = .5f+.5f*Mathf.Sin(Time.time*3.3f);
            fill.color = value < .25f ? settings.low :
                Color.Lerp(settings.amber,settings.rested,Mathf.InverseLerp(.25f,.5f,value));
            // Pulse the track itself so even a completely empty bar reads clearly.
            if (player.Exhausted != depleted)
            {
                depleted = player.Exhausted;
                if (depleted) peak = 1;
            }
            background.color = depleted ?
                Color.Lerp(new Color(.35f,.08f,.07f,.93f),new Color(.56f,.135f,.11f,.98f),pulse) :
                new Color(.012f,.017f,.018f,.72f);
            float target = baseFov + (player.Sprinting ? settings.sprintFov : 0);
            camera.fieldOfView = Mathf.Lerp(camera.fieldOfView,target,1-Mathf.Exp(-settings.fovResponse*dt));
            stress = Mathf.Lerp(stress,player.Strain,1-Mathf.Exp(-5*dt));
            peak = Mathf.Max(0,peak-dt);
            Shade(settings.vignette ? settings.darkness*(stress+.45f*peak) : 0);
            phase += dt*settings.breathsPerSecond*2*Mathf.PI;
            return settings.breathing ? Mathf.Sin(phase)*settings.breathHeight*stress : 0;
        }

        public void Reset()
        {
            if (camera) camera.fieldOfView = baseFov;
            if (track) track.alpha = 0;
            Shade(0);
            phase = stress = peak = linger = 0;
            depleted = false;
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root);
            if (gradient) Object.Destroy(gradient);
            if (profile) Object.Destroy(profile);
        }
    }
}

