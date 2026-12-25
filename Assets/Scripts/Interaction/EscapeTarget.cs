using UnityEngine;

namespace TheHunted
{
    public enum UseKind { Key, Fuse, Card, Door, Panel, Generator, Reader }

    public sealed class EscapeTarget : MonoBehaviour
    {
        public UseKind kind;
        public PowerManager power;
        public WardDoor door;
        public bool Collected { get; private set; }
        public bool NeedsHold => kind==UseKind.Generator && power.BreakerEnabled && !power.GeneratorRunning;
        public string Prompt => kind switch
        {
            UseKind.Key => "[E] Pick up Maintenance Key",
            UseKind.Fuse => "[E] Pick up Fuse",
            UseKind.Card => "[E] Pick up Access Card",
            UseKind.Panel => power.BreakerEnabled ? "Breaker enabled" :
                power.FuseInstalled ? "[E] Activate Breaker" : power.HasFuse ? "[E] Insert Fuse" : "[E] Inspect Electrical Panel",
            UseKind.Generator => power.GeneratorRunning ? "Generator running" :
                NeedsHold ? "[Hold E] Start Generator" : "[E] Inspect Generator",
            UseKind.Reader => power.ExitUnlocked ? "Access granted" : "[E] Use Access Card",
            _ => door.Prompt
        };

        public void Interact()
        {
            if(Collected || !power || power.Escaped) return;
            switch(kind)
            {
                case UseKind.Key:
                case UseKind.Card:
                case UseKind.Fuse:
                    if(!power.Collect(kind)) return;
                    Collected=true;
                    gameObject.SetActive(false);
                    break;
                case UseKind.Panel: power.Panel(); break;
                case UseKind.Generator: power.StartGenerator(); break;
                case UseKind.Reader: power.ReadCard(); break;
                case UseKind.Door: door.Use(); break;
            }
        }
    }
}
