using System;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Owns the active element and runs its movement mode. Each element is a self-contained
    /// <see cref="ElementLocomotion"/> strategy, so a future composite spell can simply blend or
    /// chain several of them.
    /// </summary>
    public class MagicLocomotion : MonoBehaviour
    {
        public const float Gravity = 9.81f;
        public const float KillHeight = -40f;

        public PlayerRig Rig { get; private set; }
        public MagicInput Input { get; private set; }
        public MagicFX Fx { get; private set; }
        public MagicWheel Wheel { get; private set; }
        public MagicStaff Staff { get; private set; }

        public MagicElement Current { get; private set; }
        public ElementInfo CurrentInfo => ElementDatabase.Get(Current);
        public event Action<MagicElement> ElementChanged;

        /// <summary>World-space velocity shared by all modes, so momentum carries over when switching.</summary>
        [NonSerialized] public Vector3 Velocity;

        public bool Grounded { get; private set; }
        public CollisionFlags LastFlags { get; private set; }
        public CharacterController Controller => Rig.Controller;

        ElementLocomotion[] modes;
        ElementLocomotion active;
        Vector3 spawnPoint;
        Vector3 safePoint;
        float safeTimer;
        float deniedCooldown;

        public void Init(PlayerRig rig, MagicInput input, MagicFX fx, MagicWheel wheel, MagicStaff staff, MagicElement start)
        {
            Rig = rig; Input = input; Fx = fx; Wheel = wheel; Staff = staff;
            spawnPoint = safePoint = rig.Feet;

            modes = new ElementLocomotion[ElementDatabase.Count];
            modes[(int)MagicElement.Electricity] = new LightningBlink();
            modes[(int)MagicElement.Fire] = new BlazeDash();
            modes[(int)MagicElement.Light] = new RadiantBeam();
            modes[(int)MagicElement.Earth] = new StoneLeap();
            modes[(int)MagicElement.Nature] = new VerdantVine();
            modes[(int)MagicElement.Water] = new TidalGlide();
            modes[(int)MagicElement.Darkness] = new ShadowPhase();
            modes[(int)MagicElement.Air] = new ZephyrFlight();
            foreach (var m in modes) m.Setup(this);

            Current = start;
            active = modes[(int)start];
            active.Enter();
            Staff.SetElement(CurrentInfo);
            Fx.SetElement(CurrentInfo);
            Wheel.SetCurrent((int)start);
        }

        void Update()
        {
            if (active == null) return;
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            deniedCooldown -= dt;

            if (Controller.enabled) Rig.SyncCollider();
            HandleElementSelection();

            active.Tick(dt);

            float horizontal = new Vector3(Velocity.x, 0f, Velocity.z).magnitude;
            Fx.SetMotion(horizontal + Mathf.Abs(Velocity.y) * 0.3f, Grounded);
            TrackSafePoint(dt);

            if (Rig.Feet.y < KillHeight) Respawn();
        }

        // CharacterController.Move reports every collider it touches here (same GameObject as the controller).
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            active?.OnControllerHit(hit);
        }

        // ------------------------------------------------------------------ element selection

        void HandleElementSelection()
        {
            if (Input.WheelOpened) Wheel.Open((int)Current);
            if (Input.WheelClosed && Wheel.IsOpen)
            {
                int chosen = Wheel.Close();
                if (chosen >= 0) SetElement((MagicElement)chosen);
            }
            if (Input.Cycle != 0) SetElement((MagicElement)ElementDatabase.Mod((int)Current + Input.Cycle, ElementDatabase.Count));
            if (Input.DirectSelect >= 0) SetElement((MagicElement)Input.DirectSelect);
        }

        public void SetElement(MagicElement element)
        {
            if (element == Current) return;
            if (!active.CanExit)
            {
                if (deniedCooldown <= 0f)
                {
                    deniedCooldown = 0.4f;
                    Input.Haptic(false, 0.6f, 0.15f);
                    Fx.Flash(new Color(0.2f, 0f, 0.25f), 0.35f);
                }
                Wheel.SetCurrent((int)Current);
                return;
            }

            active.Exit();
            Current = element;
            active = modes[(int)element];
            active.Enter();

            Wheel.SetCurrent((int)element);
            Staff.SetElement(CurrentInfo);
            Fx.SetElement(CurrentInfo);
            Input.Haptic(false, 0.5f, 0.08f);
            Input.Haptic(true, 0.3f, 0.06f);
            ElementChanged?.Invoke(element);
        }

        // ------------------------------------------------------------------ helpers for modes

        /// <summary>Move input in the horizontal plane, relative to where the user looks.</summary>
        public Vector3 MoveDirFlat()
        {
            Vector2 m = Input.Move;
            Vector3 fwd = Vector3.ProjectOnPlane(Rig.Head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.ProjectOnPlane(Rig.Head.up, Vector3.up);
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            return Vector3.ClampMagnitude(right * m.x + fwd * m.y, 1f);
        }

        /// <summary>Move input in 3D: forward follows the gaze, including looking up or down.</summary>
        public Vector3 MoveDir3D()
        {
            Vector2 m = Input.Move;
            Vector3 dir = Rig.Head.right * m.x + Rig.Head.forward * m.y + Vector3.up * Input.Vertical;
            return Vector3.ClampMagnitude(dir, 1f);
        }

        public Vector3 AimOrigin => Staff.Tip.position;
        public Vector3 AimDir => Rig.RightAim.forward;

        public bool CastHeld => Input.CastHeld && !Wheel.IsOpen;
        public bool CastPressed => Input.CastPressed && !Wheel.IsOpen;
        public bool CastReleased => Input.CastReleased;

        public bool AimRaycast(float maxDistance, out RaycastHit hit)
        {
            return Physics.Raycast(AimOrigin, AimDir, out hit, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Accelerates the horizontal velocity toward the stick direction.</summary>
        public void Steer(float speed, float sharpness, float dt)
        {
            Vector3 target = MoveDirFlat() * speed;
            Vector3 h = new Vector3(Velocity.x, 0f, Velocity.z);
            h = Vector3.Lerp(h, target, MagicBuild.ExpLerp(sharpness, dt));
            Velocity.x = h.x;
            Velocity.z = h.z;
        }

        public void ApplyGravity(float scale, float dt, float terminal = -30f)
        {
            Velocity.y = Mathf.Max(Velocity.y - Gravity * scale * dt, terminal);
        }

        public void TryJump(float speed)
        {
            if (Input.JumpPressed && Grounded && !Wheel.IsOpen)
            {
                Velocity.y = speed;
                Grounded = false;
            }
        }

        /// <summary>Moves the capsule by velocity * dt, resolving collisions.</summary>
        public void Integrate(float dt)
        {
            Displace(Velocity * dt);
        }

        public void Displace(Vector3 delta)
        {
            if (!Controller.enabled)
            {
                transform.position += delta;
                Grounded = false;
                return;
            }

            LastFlags = Controller.Move(delta);
            Grounded = (LastFlags & CollisionFlags.Below) != 0;
            if (Grounded && Velocity.y < 0f) Velocity.y = -2f;            // stay glued to slopes
            if ((LastFlags & CollisionFlags.Above) != 0 && Velocity.y > 0f) Velocity.y = 0f;
        }

        /// <summary>For modes that move with the controller off and find the floor themselves.</summary>
        public void MarkGrounded() => Grounded = true;

        /// <summary>
        /// Moves the player across the world edge to the opposite side, keeping velocity (and flight).
        /// Modes that aim at points in the world are restarted, see <see cref="ElementLocomotion.KeepsStateOnWrap"/>.
        /// </summary>
        public void WrapTo(Vector3 feet)
        {
            bool restart = !active.KeepsStateOnWrap;
            Vector3 v = Velocity;
            if (restart) active.Exit();
            Teleport(feet);
            Velocity = v;
            if (restart) active.Enter();
            Fx.Burst(Rig.BodyCenter, CurrentInfo, 40, 2f);
        }

        public void Teleport(Vector3 feet)
        {
            Rig.TeleportFeetTo(feet);
            Physics.SyncTransforms();
        }

        public bool BodyOverlapsWorld()
        {
            float r = Controller.radius * 0.9f;
            Vector3 c = Rig.BodyCenter;
            float half = Mathf.Max(0f, Controller.height * 0.5f - r);
            int mask = Physics.DefaultRaycastLayers;
            return Physics.CheckCapsule(c + Vector3.up * half, c - Vector3.up * half, r, mask, QueryTriggerInteraction.Ignore);
        }

        void TrackSafePoint(float dt)
        {
            safeTimer -= dt;
            if (Grounded && Controller.enabled && safeTimer <= 0f)
            {
                safeTimer = 0.5f;
                // Only remember spots with solid ground well under the whole capsule.
                Vector3 c = Rig.BodyCenter;
                bool solid = true;
                for (int i = 0; i < 4 && solid; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.6f;
                    solid = Physics.Raycast(c + o, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                }
                if (solid) safePoint = Rig.Feet;
            }
        }

        public void Respawn()
        {
            active.Exit();
            Velocity = Vector3.zero;
            Teleport(safePoint.y > KillHeight + 5f ? safePoint + Vector3.up * 0.2f : spawnPoint);
            active.Enter();
            Fx.Flash(CurrentInfo.GlowColor, 0.8f);
            Fx.Burst(Rig.Feet + Vector3.up, CurrentInfo, 80, 3f);
        }
    }
}
