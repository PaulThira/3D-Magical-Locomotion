using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// AIR - Zephyr Flight.
    /// On the ground: low gravity, floaty drifting steps.
    /// Press jump (Space / A) to take off. In flight you glide forward at a constant speed in the
    /// direction you look. Left / right (A / D, arrows, left stick) slides you sideways, holding jump
    /// climbs (the longer you hold it, the higher you go), and when you let go you hold your altitude.
    /// Hold Left Ctrl or F (B on Quest) to sink; touching the ground ends the flight.
    /// Holding the trigger still lets the wind carry you fast wherever the staff points.
    /// Flight exists only in this mode: switching to another element ends it.
    /// </summary>
    public class ZephyrFlight : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Air;

        /// <summary>Constant forward speed while flying (m/s).</summary>
        public static float CruiseSpeed = 6f;
        /// <summary>Sideways speed at full left / right input (m/s).</summary>
        public static float SideSpeed = 4.5f;
        /// <summary>Climb speed while jump is held (m/s).</summary>
        public static float ClimbSpeed = 4f;
        /// <summary>Sink speed while descend is held (m/s).</summary>
        public static float DescendSpeed = 3.5f;

        const float SoarSpeed = 8f;     // trigger: wind carries you
        const float FeatherFall = -2.2f;
        float windTimer;
        bool flying;

        public bool Flying => flying;

        public override void Enter() { flying = false; }
        public override void Exit() { flying = false; }

        public override void Tick(float dt)
        {
            if (L.CastPressed) { L.Staff.Pulse(); Fx.Burst(L.AimOrigin, Info, 30, 2f); }

            // Take off with jump, from the ground or while falling.
            if (!flying && L.Input.JumpPressed && !L.Wheel.IsOpen)
            {
                flying = true;
                if (L.Velocity.y < ClimbSpeed) L.Velocity.y = ClimbSpeed;
                Fx.Burst(L.Rig.Feet, Info, 40, 2.5f, true);
                Haptic(0.4f, 0.08f);
                Haptic(0.4f, 0.08f, false);
            }

            float vertical = 0f;
            if (L.CastHeld)
            {
                Vector3 target = L.AimDir * SoarSpeed + L.MoveDirFlat() * 2f;
                L.Velocity = Vector3.Lerp(L.Velocity, target, MagicBuild.ExpLerp(2.2f, dt));
                WindTrail(dt);
                if (Time.frameCount % 10 == 0) Haptic(0.08f, 0.05f);
            }
            else if (flying)
            {
                // Constant forward glide where you look, left / right slides, jump climbs, descend sinks.
                Vector3 heading = Flat(L.Rig.Head.forward);
                if (heading == Vector3.zero) heading = Flat(L.Rig.Head.up);
                Vector3 right = Vector3.Cross(Vector3.up, heading);
                float side = L.Wheel.IsOpen ? 0f : L.Input.Move.x;
                if (L.Input.JumpHeld && !L.Wheel.IsOpen) vertical = ClimbSpeed;
                else if (L.Input.DescendHeld && !L.Wheel.IsOpen) vertical = -DescendSpeed;

                Vector3 target = heading * CruiseSpeed + right * (side * SideSpeed) + Vector3.up * vertical;
                L.Velocity = Vector3.Lerp(L.Velocity, target, MagicBuild.ExpLerp(3f, dt));
                WindTrail(dt);
            }
            else
            {
                // On the ground or falling: drift with reduced gravity, feather fall.
                L.Steer(4.5f, L.Grounded ? 6f : 1.4f, dt);
                L.ApplyGravity(Info.GravityScale, dt, FeatherFall);
            }

            L.Integrate(dt);

            // Touching the ground ends the flight (unless you are climbing away from it).
            if (flying && L.Grounded && vertical <= 0f)
            {
                flying = false;
                Fx.Burst(L.Rig.Feet, Info, 15, 1.2f, true);
                Haptic(0.2f, 0.08f);
                Haptic(0.2f, 0.08f, false);
            }
        }

        void WindTrail(float dt)
        {
            windTimer -= dt;
            if (windTimer > 0f) return;
            windTimer = 0.03f;
            Vector3 around = Random.insideUnitSphere * 1.2f;
            Fx.Streak(L.Rig.BodyCenter + around + L.Velocity * 0.25f, L.Rig.BodyCenter + around - L.Velocity * 0.1f, Info, 2, 0.05f);
        }
    }
}
