using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// WATER - River form (the Water element's special power).
    ///
    /// Tap Tab (both thumbsticks clicked on Quest) and you turn into a river: you flow along the ground
    /// in the direction the staff points (on desktop: where you look), stick forward / back flows faster /
    /// slower, A / D drift sideways. Behind you a river is laid on the ground (see <see cref="WaterRiver"/>).
    /// Tap Tab again (or switch element) and you take shape again; the river stays in the world.
    /// If you end near where you started, the river closes into a loop.
    /// While Water is active Tab is this power, so the wheel opens with Shift + Tab, as in Fire.
    ///
    /// Riding a river, like a carousel: with Water selected, touch any river you made and you are
    /// carried along it, locked to its middle, for as long as you like. A loop goes round and round; on
    /// an open river you turn round at each end and ride back. Up arrow or U (left stick up on Quest)
    /// speeds the ride up, Down arrow or D (left stick down) slows it down; the speed stays where you
    /// leave it. Press Shift (B on Quest) to step off: you glide on, and the river only takes you
    /// again once you have stepped off it and touch it anew.
    /// </summary>
    public partial class TidalGlide
    {
        /// <summary>Flowing speed in river form (m/s).</summary>
        public static float RiverFormSpeed = 14f;
        /// <summary>How quickly the river form turns towards where the staff points (higher = sharper).</summary>
        public static float RiverTurnRate = 3f;
        /// <summary>Sideways speed when steering with A / D in river form (m/s).</summary>
        public static float RiverSideSpeed = 4f;
        /// <summary>How far you glide on after stepping off a river or out of the river form (m).</summary>
        public static float RiverExitGlide = 15f;

        /// <summary>Riding speed when you touch a river while walking slower than this (m/s).</summary>
        public static float RailStartSpeed = 8f;
        /// <summary>Slowest and fastest riding speed (m/s).</summary>
        public static float RailMinSpeed = 1f, RailMaxSpeed = 45f;
        /// <summary>How fast holding Up / Down changes the riding speed (m/s per second).</summary>
        public static float RailAcceleration = 10f;

        WaterRiver drawing;            // the river being laid behind you in river form
        bool riverForm;
        Vector3 riverHeading = Vector3.forward;
        float riverFormSpeed;
        float riverFxTimer;

        bool onRail;                   // riding a river
        WaterRiver rail;
        float railAlong;               // where you are along it (m from its start)
        float railDir = 1f;            // +1 downstream (the drawing direction), -1 upstream
        float railSpeed;
        Vector3 railHeading = Vector3.forward;
        bool mustLeaveRiver;           // stepped off (or just made one): touch a river anew to ride

        /// <summary>True while you are a river.</summary>
        public bool InRiverForm => riverForm;
        /// <summary>True while you ride a river.</summary>
        public bool OnRiver => onRail;
        /// <summary>Current riding speed (m/s).</summary>
        public float RiverRideSpeed => railSpeed;

        void EnterRiverState()
        {
            riverForm = false;
            onRail = false;
            rail = null;
            drawing = null;
            mustLeaveRiver = false;
            L.Input.TabIsFireBomb = true; // Tab = river form, Shift + Tab = wheel
        }

        void ExitRiverState()
        {
            if (riverForm) EndRiverForm(glide: false);
            if (onRail) StepOffRiver(glide: false);
            L.Input.TabIsFireBomb = false;
        }

        // ---------------------------------------------------------------- river form

        public override bool AdvancedStart => L.Input.FireBombPressed && !L.Wheel.IsOpen;
        public override bool AdvancedBusy => riverForm || onRail;
        public override bool AdvancedUsesTab => true;

        /// <summary>The special button toggles the river form.</summary>
        void UpdateRiverToggle()
        {
            if (!AllowAdvanced || !L.Input.FireBombPressed || L.Wheel.IsOpen) return;
            if (riverForm) EndRiverForm(glide: true);
            else StartRiverForm();
        }

        void StartRiverForm()
        {
            if (riding) EndRide();   // the wave rolls on without you
            if (onRail) StepOffRiver(glide: false);
            gliding = false;
            riverForm = true;

            riverHeading = Flat(L.AimDir);
            if (riverHeading == Vector3.zero) riverHeading = Flat(L.Rig.Head.forward);
            if (riverHeading == Vector3.zero) riverHeading = Vector3.forward;
            riverFormSpeed = new Vector3(L.Velocity.x, 0f, L.Velocity.z).magnitude;

            Vector3 feet = L.Rig.Feet;
            drawing = WaterRiver.Begin(Fx, new Vector3(feet.x, GroundBelow(feet, feet.y), feet.z));

            L.Staff.Pulse();
            Fx.Flash(Info.GlowColor, 0.45f);
            Fx.Burst(feet + Vector3.up * 0.4f, Info, 90, 4f, true, 0.14f);
            Haptic(0.7f, 0.15f);
            Haptic(0.7f, 0.15f, false);
        }

        void EndRiverForm(bool glide)
        {
            riverForm = false;
            if (drawing != null) drawing.Finish(); // the river stays
            drawing = null;

            Vector3 feet = L.Rig.Feet;
            Fx.Burst(feet + Vector3.up * 0.8f, Info, 70, 3.5f, false, 0.12f);
            Fx.Flash(Info.GlowColor, 0.3f);
            Haptic(0.5f, 0.12f);
            Haptic(0.5f, 0.12f, false);

            if (glide) StartGlideOff(riverHeading, riverFormSpeed, RiverExitGlide);
            // You stand on the river you just made: it takes you once you step off and touch it again.
            mustLeaveRiver = true;
        }

        /// <summary>Flowing as a river: along the ground, where the staff points.</summary>
        void RiverFormMove(float dt)
        {
            Vector2 stick = L.Wheel.IsOpen ? Vector2.zero : L.Input.Move;

            Vector3 aim = Flat(L.AimDir);
            if (aim == Vector3.zero) aim = Flat(L.Rig.Head.forward);
            if (aim != Vector3.zero)
                riverHeading = Vector3.Slerp(riverHeading, aim, MagicBuild.ExpLerp(RiverTurnRate, dt)).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, riverHeading);

            float factor = stick.y >= 0f ? 1f + 0.6f * stick.y : 1f + 0.7f * stick.y; // 0.3x .. 1.6x
            riverFormSpeed = Mathf.MoveTowards(riverFormSpeed, RiverFormSpeed * factor, 20f * dt);

            Vector3 target = riverHeading * riverFormSpeed + side * (stick.x * RiverSideSpeed);
            Vector3 hv = Vector3.Lerp(new Vector3(L.Velocity.x, 0f, L.Velocity.z), target, MagicBuild.ExpLerp(4f, dt));
            L.Velocity.x = hv.x;
            L.Velocity.z = hv.z;
            L.ApplyGravity(Info.GravityScale, dt);
        }

        /// <summary>After moving: lays the river behind you, and the water you are made of.</summary>
        void RiverFormAfterMove(float dt)
        {
            Vector3 feet = L.Rig.Feet;
            float ground = GroundBelow(feet, float.NegativeInfinity);
            bool overGround = !float.IsNegativeInfinity(ground) && feet.y - ground < 2.5f;

            if (overGround)
            {
                Vector3 p = new Vector3(feet.x, ground, feet.z);
                if (drawing == null) drawing = WaterRiver.Begin(Fx, p);
                else if (!drawing.Extend(p))
                {
                    // Too long, or you jumped across the world edge: carry on as a new river.
                    drawing.Finish();
                    drawing = WaterRiver.Begin(Fx, p);
                }
            }
            else if (drawing != null)
            {
                // Falling over an edge: the river ends there and starts again where you land.
                drawing.Finish();
                drawing = null;
            }

            // You are water: a churning body of droplets and spray.
            riverFxTimer -= dt;
            if (riverFxTimer <= 0f)
            {
                riverFxTimer = 0.03f;
                Vector3 side = Vector3.Cross(Vector3.up, riverHeading);
                Vector3 c = feet + Vector3.up * Random.Range(0.1f, 1.1f) + side * Random.Range(-0.6f, 0.6f);
                Fx.Burst(c, Info, 3, 1.5f + riverFormSpeed * 0.1f, false, 0.12f);
                Fx.Burst(feet + Vector3.up * 0.1f - riverHeading * 0.4f, Info, 2, 2f, true, 0.1f);
            }
            if (Time.frameCount % 6 == 0)
            {
                float a = 0.1f + 0.25f * Mathf.Clamp01(riverFormSpeed / (RiverFormSpeed * 1.6f));
                Haptic(a, 0.06f);
                Haptic(a * 0.8f, 0.06f, false);
            }
        }

        // ---------------------------------------------------------------- riding a river (carousel)

        /// <summary>
        /// Riding: touching a river locks you onto it. Returns false (and does nothing) when you are not
        /// on a river. Sets the velocity; the caller integrates it.
        /// </summary>
        bool RideRiver(float dt)
        {
            if (!onRail)
            {
                bool touching = WaterRiver.Find(L.Rig.Feet, 1f, out WaterRiver.Hit hit);
                if (!touching) { mustLeaveRiver = false; return false; }
                if (mustLeaveRiver) return false;
                StepOnRiver(hit);
            }
            RailMove(dt);
            return onRail;
        }

        void StepOnRiver(WaterRiver.Hit hit)
        {
            onRail = true;
            rail = hit.River;
            railAlong = hit.Along;
            gliding = false;

            // Carried the way you were moving, or else the way you look.
            Vector3 hv = new Vector3(L.Velocity.x, 0f, L.Velocity.z);
            Vector3 want = hv.magnitude > 1f ? hv : Flat(L.Rig.Head.forward);
            railDir = Vector3.Dot(hit.Tangent, want) >= 0f ? 1f : -1f;
            railSpeed = Mathf.Clamp(hv.magnitude, RailStartSpeed, RailMaxSpeed);
            railHeading = hit.Tangent * railDir;

            // Locked to the river: no collisions while it carries you (it runs where you could walk).
            L.Controller.enabled = false;

            Fx.Burst(L.Rig.Feet + Vector3.up * 0.2f, Info, 40, 3f, true, 0.12f);
            Haptic(0.5f, 0.1f);
            Haptic(0.3f, 0.1f, false);
        }

        void RailMove(float dt)
        {
            if (rail == null || !rail.IsUsable) { StepOffRiver(glide: true); return; } // the river dried up
            var input = L.Input;
            if (input.ModifierHeld && !L.Wheel.IsOpen) { StepOffRiver(glide: true); return; }

            // Up / U faster, Down / D slower; the speed stays where you leave it.
            float axis = L.Wheel.IsOpen ? 0f : input.RiverSpeedAxis;
            float before = railSpeed;
            railSpeed = Mathf.Clamp(railSpeed + axis * RailAcceleration * dt, RailMinSpeed, RailMaxSpeed);
            if (Mathf.Abs(axis) > 0.1f && Time.frameCount % 5 == 0 && railSpeed != before) Haptic(0.08f + railSpeed / RailMaxSpeed * 0.2f, 0.03f);

            // Along the river: round and round on a loop, back and forth on an open river.
            float length = rail.Length;
            railAlong += railDir * railSpeed * dt;
            if (rail.IsLoop) railAlong = Mathf.Repeat(railAlong, length);
            else if (railAlong > length || railAlong < 0f)
            {
                railAlong = railAlong > length ? 2f * length - railAlong : -railAlong;
                railAlong = Mathf.Clamp(railAlong, 0f, length);
                railDir = -railDir;
                Fx.Burst(L.Rig.Feet + Vector3.up * 0.3f, Info, 50, 3.5f, true, 0.12f); // turning round at the end
                Haptic(0.4f, 0.08f);
            }

            Vector3 goal = rail.PointAt(railAlong, out Vector3 tangent);
            railHeading = tangent * railDir;

            // Glide onto the middle when you step on, then stay locked to it.
            Vector3 feet = L.Rig.Feet;
            Vector3 next = Vector3.MoveTowards(feet, goal, (railSpeed + 6f) * dt);
            L.Velocity = (next - feet) / Mathf.Max(dt, 1e-4f);

            sprayTimer -= dt;
            if (sprayTimer <= 0f)
            {
                sprayTimer = 0.035f;
                Vector3 side = Vector3.Cross(Vector3.up, railHeading);
                Fx.Burst(feet + side * 0.35f + Vector3.up * 0.1f, Info, 2, 1.5f + railSpeed * 0.08f, false, 0.08f);
                Fx.Burst(feet - side * 0.35f + Vector3.up * 0.1f, Info, 2, 1.5f + railSpeed * 0.08f, false, 0.08f);
            }
            if (Time.frameCount % 8 == 0) Haptic(0.08f + 0.15f * railSpeed / RailMaxSpeed, 0.05f);
        }

        /// <summary>Off the river (Shift / B): collisions back on, glide on with the ride's speed.</summary>
        void StepOffRiver(bool glide)
        {
            if (!onRail) return;
            onRail = false;
            rail = null;
            mustLeaveRiver = true;
            L.Controller.enabled = true;
            Physics.SyncTransforms();

            Vector3 v = railHeading * railSpeed;
            L.Velocity = new Vector3(v.x, 0f, v.z);
            if (glide) StartGlideOff(v, railSpeed, RiverExitGlide);
            Fx.Burst(L.Rig.Feet + Vector3.up * 0.2f, Info, 30, 2.5f, true, 0.1f);
            Haptic(0.3f, 0.08f);
        }

        /// <summary>Slide on in a direction, slowing down so that you cover about <paramref name="distance"/> metres.</summary>
        void StartGlideOff(Vector3 dir, float speed, float distance)
        {
            dir = Flat(dir);
            if (dir == Vector3.zero || speed <= StrideSpeed) return;
            glideDir = dir;
            glideSpeed = speed;
            glideDecay = speed / Mathf.Max(1f, distance);
            gliding = true;
        }
    }
}
