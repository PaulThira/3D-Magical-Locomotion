using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// WATER - Lake (the wave and the river form together).
    ///
    /// Use both at once and the water pools into a lake just ahead of you:
    /// - as a river (Tab), pull the trigger; or
    /// - while riding a wave (trigger), tap Tab.
    /// The lake's size comes from the wave: bigger (Shift + arrows, or a wave that swelled while you
    /// rode it) makes a bigger lake. The river form ends (its river stays, flowing into the lake), the
    /// wave sinks into the lake.
    ///
    /// The lake stays. With Water selected, go into it (walking, gliding or on a wave) and you come out
    /// on the opposite shore, straight across through its middle, still moving the same way.
    /// </summary>
    public partial class TidalGlide
    {
        /// <summary>Lake radius for a wave of the initial size (m); scales with the wave's size.</summary>
        public static float LakeBaseRadius = 8f;
        /// <summary>Smallest and largest lake radius (m).</summary>
        public static float LakeMinRadius = 5f, LakeMaxRadius = 40f;

        bool waitCastRelease;   // the trigger that made a lake must be let go before it rides a wave

        /// <summary>Wave + river: true if a lake was made this frame.</summary>
        bool TryMakeLake()
        {
            var input = L.Input;
            if (L.Wheel.IsOpen) return false;

            if (riverForm && L.Input.CastPressed) // raw trigger: also works when the river form is a spell's advanced move
            {
                float h = Mathf.Clamp(height, MinHeight, MaxHeight);
                Vector3 dir = riverHeading;
                EndRiverForm(glide: false);         // the river stays and runs into the lake
                MakeLake(dir, h, leftWidth + rightWidth);
                return true;
            }

            if (AllowAdvanced && riding && input.FireBombPressed)
            {
                Vector3 dir = heading;
                float h = lastHeight > 0f ? lastHeight : height, w = lastWidth > 0f ? lastWidth : leftWidth + rightWidth;
                riding = false;
                if (wave != null) wave.Sink();      // the wave pours into the lake
                wave = null;
                gliding = false;
                MakeLake(dir, h, w);
                return true;
            }
            return false;
        }

        void MakeLake(Vector3 dir, float waveHeight, float waveWidth)
        {
            dir = Flat(dir);
            if (dir == Vector3.zero) dir = Flat(L.Rig.Head.forward);
            if (dir == Vector3.zero) dir = Vector3.forward;

            float radius = Mathf.Clamp(LakeBaseRadius * SizeFactor(waveHeight, waveWidth), LakeMinRadius, LakeMaxRadius);
            Vector3 feet = L.Rig.Feet;
            Vector3 centre = feet + dir * (radius + 2f);   // the shore just in front of you
            if (Physics.Raycast(centre + Vector3.up * 10f, Vector3.down, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                centre.y = hit.point.y;
            else
                centre.y = feet.y;

            WaterLake.Create(Fx, centre, radius);

            // Stop at the shore.
            L.Velocity = new Vector3(L.Velocity.x * 0.2f, Mathf.Min(L.Velocity.y, 0f), L.Velocity.z * 0.2f);
            waitCastRelease = true;

            L.Staff.Pulse();
            Fx.Flash(Info.GlowColor, 0.5f);
            Fx.Burst(centre + Vector3.up * 0.5f, Info, 120, 6f, true, 0.18f);
            Fx.Streak(L.AimOrigin, centre + Vector3.up * 0.3f, Info, 30, 0.2f);
            Haptic(0.9f, 0.25f);
            Haptic(0.9f, 0.25f, false);
        }

        /// <summary>In a lake: out on the opposite shore, keeping your speed and direction.</summary>
        void CheckLakeTeleport()
        {
            if (riverForm || onRail) return;
            Vector3 feet = L.Rig.Feet;
            var lake = WaterLake.Find(feet);
            if (lake == null) return;

            Vector3 v = L.Velocity;
            Vector3 dir = Flat(v);
            if (dir == Vector3.zero) dir = Flat(L.Rig.Head.forward);
            Vector3 exit = lake.OppositeShore(feet, dir);

            Fx.Burst(feet + Vector3.up * 0.5f, Info, 70, 4f, true, 0.14f);   // swallowed by the lake
            L.Teleport(exit);
            L.Velocity = v;
            if (riding) groundY = GroundBelow(L.Rig.Feet, exit.y);         // the wave comes with you
            Fx.Burst(exit + Vector3.up * 0.5f, Info, 90, 4.5f, true, 0.14f); // and out on the other side
            Fx.Flash(Info.GlowColor, 0.35f);
            Haptic(0.8f, 0.15f);
            Haptic(0.8f, 0.15f, false);
        }
    }
}
