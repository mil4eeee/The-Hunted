using System;
using UnityEngine;

namespace TheHunted
{
    public enum NoiseKind { Crouch, Walk, Sprint, BrokenGlass, Can, Tray, Medicine, Bucket, Bottle, Cup, Shatter, Door, Generator, Exit }

    public readonly struct NoiseEvent
    {
        public readonly Vector3 Position;
        public readonly float Radius, Intensity, Timestamp;
        public readonly NoiseKind Category;
        public readonly GameObject Source;

        public NoiseEvent(Vector3 position,float radius,NoiseKind category,float intensity,GameObject source)
        {
            Position=position;
            Radius=radius;
            Category=category;
            Intensity=Mathf.Clamp01(intensity);
            Source=source;
            Timestamp=Time.time;
        }
        public float Range => Radius*Intensity;
    }

    public static class NoiseBus
    {
        public static event Action<NoiseEvent> Emitted;

        // The editor uses fast Play Mode with domain reload disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Emitted=null;

        public static void Emit(GameObject source, Vector3 point, float radius, NoiseKind category, float intensity=1)
        {
            if(radius>0 && intensity>0)
                Emitted?.Invoke(new NoiseEvent(point,radius,category,intensity,source));
        }
    }

    [Serializable]
    public class SpatialSound
    {
        public AudioClip[] clips=Array.Empty<AudioClip>();
        public Vector2 pitch=new Vector2(.93f,1.07f);
        public Vector2 volume=new Vector2(.65f,.9f);
        [Min(1)] public float maxDistance=18;

        [NonSerialized] int lastChoice=-1;
        static readonly System.Random variation=new System.Random();

        public void Play(Vector3 point,float strength=1)
        {
            if(!HospitalAudio.PlaybackEnabled || clips==null || clips.Length==0) return;
            int index=variation.Next(clips.Length);
            if(index==lastChoice && clips.Length>1)
                index=(index+1+variation.Next(clips.Length-1))%clips.Length;
            lastChoice=index;
            var clip=clips[index];
            if(!clip) return;
            // Independent source survives the destruction of a broken bottle.
            var obj=new GameObject("Sound - "+clip.name);
            obj.transform.position=point;
            var audio=obj.AddComponent<AudioSource>();
            audio.clip=clip;
            audio.spatialBlend=1;
            audio.rolloffMode=AudioRolloffMode.Linear;
            audio.maxDistance=maxDistance;
            audio.pitch=Mathf.Clamp(Mathf.Lerp(pitch.x,pitch.y,(float)variation.NextDouble()),.1f,3);
            audio.volume=Mathf.Clamp01(strength*Mathf.Lerp(volume.x,volume.y,(float)variation.NextDouble()));
            audio.Play();
            UnityEngine.Object.Destroy(obj,clip.length/audio.pitch+.15f);
        }
    }
}


