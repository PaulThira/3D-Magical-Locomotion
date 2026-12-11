using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// NATURE - growing plants and plant power.
    ///
    /// Hold a direction (WASD / arrows, left stick on Quest) and press Space (A): plants sprout in that
    /// direction and spread on while you hold, following the direction you hold. The longer you hold,
    /// the bigger and lusher they get (grass and flowers, then sunflowers and cosmos, then bushes and
    /// trees). Space with no direction is still a jump. While growing you stand still.
    ///
    /// Plant power: the denser the plants around you (the meadow's own and the ones you grew), the more
    /// control you have: faster and snappier walking, full steering in the air, stronger vine pumping,
    /// longer vines. Green motes rise around you when it kicks in.
    /// </summary>
    public partial class VerdantVine
    {
        /// <summary>How fast the growth front moves away in the held direction (m/s).</summary>
        public static float GrowthFrontSpeed = 1.5f;
        /// <summary>How fast holding makes the growth lusher (bigger plants, more of them, taller species); 1 = the old pace.</summary>
        public static float GrowthPace = 0.5f;
        public static float MaxGrowthReach = 30f;
        const float SproutInterval = 0.16f;
        const float DensityInterval = 0.25f;

        bool growing;
        float growHeld, sproutTimer, densityTimer;
        Vector3 front, frontDir;

        /// <summary>0 (bare ground) .. 1 (lush plants all around): how much plant power you have.</summary>
        public float Control { get; private set; }

        public override bool AdvancedStart => L.Input.JumpPressed && !L.Wheel.IsOpen && (L.MoveDirFlat().sqrMagnitude > 0.04f || L.Input.GripAdvancedHeld);
        public override bool AdvancedBusy => growing;

        /// <summary>Returns true while growing plants (then you stand still).</summary>
        bool GrowthTick(float dt)
        {
            UpdateControl(dt);

            Vector3 dir = L.MoveDirFlat();
            if (dir.sqrMagnitude <= 0.04f && L.Input.GripAdvancedHeld && !growing)
            {
                // Grip + trigger (Quest) needs no stick direction: the plants grow where you look.
                dir = L.Rig.Head.forward;
                dir.y = 0f;
            }
            if (AllowAdvanced && !growing && L.Input.JumpPressed && !L.Wheel.IsOpen && !attached && dir.sqrMagnitude > 0.04f)
            {
                growing = true;
                growHeld = 0f;
                sproutTimer = 0f;
                frontDir = dir.normalized;
                front = L.Rig.Feet + frontDir * 1.5f;
                GrownPlants.Begin();
                L.Staff.Pulse();
                Fx.Burst(front, Info, 25, 2f, true, 0.08f);
                Haptic(0.4f, 0.08f);
            }
            if (!growing) return false;

            if (!L.Input.JumpHeld || attached)
            {
                growing = false;
                Fx.Burst(front + Vector3.up * 0.3f, Info, 30, 2f, false, 0.08f);
                return false;
            }

            growHeld += dt * GrowthPace;
            // The front follows the direction you hold; with none held it stays and the patch thickens.
            if (dir.sqrMagnitude > 0.04f)
            {
                frontDir = Vector3.Slerp(frontDir, dir.normalized, MagicBuild.ExpLerp(6f, dt));
                Vector3 next = front + frontDir * GrowthFrontSpeed * dt;
                Vector3 off = next - L.Rig.Feet; off.y = 0f;
                if (off.magnitude <= MaxGrowthReach) front = next;
            }

            sproutTimer -= dt;
            if (sproutTimer <= 0f)
            {
                sproutTimer = SproutInterval;
                float spread = 0.8f + growHeld * 0.35f;
                int n = GrownPlants.Grow(front, frontDir, growHeld, Mathf.Min(spread, 4f));
                if (n > 0)
                {
                    Fx.Burst(front + Vector3.up * 0.2f, Info, 4 + n * 2, 1.2f + growHeld * 0.3f, false, 0.07f);
                    if (Time.frameCount % 3 == 0) Fx.Streak(L.AimOrigin, front, Info, 2, 0.1f);
                    Haptic(0.12f + 0.05f * n, 0.04f);
                }
            }

            // Stand still while you grow.
            Vector3 v = L.Velocity;
            v.x = Mathf.Lerp(v.x, 0f, MagicBuild.ExpLerp(10f, dt));
            v.z = Mathf.Lerp(v.z, 0f, MagicBuild.ExpLerp(10f, dt));
            L.Velocity = v;
            L.ApplyGravity(Info.GravityScale, dt);
            L.Integrate(dt);
            return true;
        }

        void UpdateControl(float dt)
        {
            densityTimer -= dt;
            if (densityTimer > 0f) return;
            densityTimer = DensityInterval;
            float before = Control;
            Control = Mathf.MoveTowards(Control, GrownPlants.Density(L.Rig.Feet), 0.5f);
            if (Control > 0.3f)
            {
                Fx.Burst(L.Rig.Feet + Random.insideUnitSphere * 0.8f + Vector3.up * 0.3f, Info, (int)(2 + Control * 6), 0.6f, false, 0.06f);
                if (before <= 0.3f) Haptic(0.3f, 0.08f, false);
            }
        }
    }
}
