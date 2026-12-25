using UnityEngine;
using UnityEngine.InputSystem;

namespace TheHunted
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class HospitalWalker : MonoBehaviour
    {
        public Transform eyes;
        public Light flashlight;

        [Header("Look")]
        [Range(.01f, .5f)] public float sensitivity = .095f;
        [Range(30, 89)] public float pitchLimit = 82;

        [Header("Movement")]
        public float walkSpeed = 3.5f;
        public float sprintSpeed = 6.5f;
        public float crouchSpeed = 1.8f;
        public float acceleration = 16;
        public float gravity = 20;
        [Range(1.5f, 1.95f)] public float standingHeight = 1.8f;
        [Range(.8f, 1.45f)] public float crouchedHeight = 1.1f;
        public float stanceSpeed = 3.4f;

        [Header("Stamina")]
        [Min(1)] public float maxStamina = 100;
        [Min(.01f)] public float drainRate = 14;
        [Min(0)] public float recoveryDelay = 2;
        [Min(.01f)] public float recoveryRate = 10;
        [Min(0)] public float recoveryThreshold = 25;
        public StaminaFeedback.Settings feedback = new StaminaFeedback.Settings();
        public bool Exhausted { get; private set; }
        public bool Sprinting { get; private set; }
        public float Fraction => Mathf.Clamp01(Stamina / maxStamina);
        public float Strain => Mathf.Clamp01(1 - Fraction / feedback.lowThreshold);
        public event System.Action<bool> ExhaustionChanged;
        public float Stamina { get; private set; }

        public event System.Action<float,bool,bool,bool> Moved;
        CharacterController motor;
        Vector3 velocity;
        float vertical, pitch, delayLeft;
        bool needsRelease;
        StaminaFeedback display;

        void Awake()
        {
            motor = GetComponent<CharacterController>();
            Stamina = maxStamina;
            display = new StaminaFeedback(eyes.GetComponent<Camera>(), feedback);
        }

        void OnEnable() => Capture(true);
        void OnDisable()
        {
            Sprinting = false;
            display?.Reset();
            if (eyes) eyes.localPosition = Vector3.up * (motor.height - .15f);
            Capture(false);
        }

        void OnDestroy() => display?.Dispose();

        void UpdateStamina(float dt, float effort)
        {
            Sprinting = effort > 0;
            if (Sprinting)
            {
                delayLeft = recoveryDelay;
                Stamina = Mathf.Max(0, Stamina - dt * drainRate * effort);
                if (Stamina <= 0)
                {
                    Sprinting = false;
                    Exhausted = needsRelease = true;
                    ExhaustionChanged?.Invoke(true);
                }
                return;
            }

            float resting = Mathf.Max(0, dt - delayLeft);
            delayLeft = Mathf.Max(0, delayLeft - dt);
            Stamina = Mathf.Min(maxStamina, Stamina + recoveryRate * resting);
            if (Exhausted && Stamina >= Mathf.Clamp(recoveryThreshold,.01f,maxStamina))
            {
                Exhausted = false;
                ExhaustionChanged?.Invoke(false);
            }
        }

        static void Capture(bool active)
        {
            Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
        }

        bool HasHeadroom()
        {
            // Cast only through the space above the current capsule.
            Vector3 top = transform.position + Vector3.up * (motor.height - motor.radius);
            return !Physics.SphereCast(top, motor.radius - .01f, Vector3.up,
                out _, standingHeight - motor.height + .02f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
        }

        void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (Time.deltaTime <= 0 || keys == null || mouse == null) return;
            if (keys.escapeKey.wasPressedThisFrame) Capture(false);
            if (mouse.leftButton.wasPressedThisFrame) Capture(true);
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 look = mouse.delta.ReadValue() * sensitivity;
            transform.Rotate(0, look.x, 0);
            pitch = Mathf.Clamp(pitch - look.y, -pitchLimit, pitchLimit);
            eyes.localRotation = Quaternion.Euler(pitch, 0, 0);
            if (keys.fKey.wasPressedThisFrame) flashlight.enabled = !flashlight.enabled;

            float dt = Time.deltaTime;
            bool low = keys.leftCtrlKey.isPressed || (motor.height < standingHeight && !HasHeadroom());
            float height = Mathf.MoveTowards(motor.height, low ? crouchedHeight : standingHeight, stanceSpeed * dt);
            if (height != motor.height)
            {
                motor.height = height;
                motor.center = Vector3.up * (height / 2);
            }
            eyes.localPosition = Vector3.up * (height - .15f);

            Vector3 input = new Vector3(keys.dKey.ReadValue() - keys.aKey.ReadValue(), 0,
                keys.wKey.ReadValue() - keys.sKey.ReadValue()).normalized;
            // A held key cannot restart a sprint, even after recovery.
            if (!keys.leftShiftKey.isPressed) needsRelease = false;
            bool sprint = !low && !Exhausted && !needsRelease && keys.leftShiftKey.isPressed && input.sqrMagnitude > 0;
            if (Exhausted && keys.leftShiftKey.isPressed) needsRelease = true;
            float speed = low ? crouchSpeed : sprint ? sprintSpeed : walkSpeed;
            velocity = Vector3.MoveTowards(velocity, transform.TransformDirection(input) * speed, acceleration * dt);
            vertical = motor.isGrounded ? -2 : vertical - gravity * dt;
            Vector3 before = transform.position;
            bool grounded = motor.isGrounded;
            motor.Move((velocity + Vector3.up * vertical) * dt);
            Vector3 displacement = transform.position - before;
            displacement.y = 0;
            float travel = displacement.magnitude;
            float effort = sprint ? Mathf.InverseLerp(walkSpeed, sprintSpeed, travel / dt) : 0;
            UpdateStamina(dt, effort);
            Moved?.Invoke(travel, grounded && motor.isGrounded, low, Sprinting);
            float breath = display.Tick(this, dt);
            eyes.localPosition = Vector3.up * (height - .15f + breath);
        }
    }
}



