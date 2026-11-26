using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// AIR - Zephyr Flight.
    /// Almost weightless: big floaty jumps and a slow, feather-like fall. Holding the trigger
    /// lets the wind carry you wherever the staff points, in full 3D. Steering is airy, you drift.
    /// </summary>
    public class ZephyrFlight : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Air;

        const float FlySpeed = 8f;
        const float FeatherFall = -2.2f;
        float windTimer;

        public override void Tick(float dt)
        {
            if (L.CastPressed) { L.Staff.Pulse(); Fx.Burst(L.AimOrigin, Info, 30, 2f); }

            if (L.CastHeld)
            {
                Vector3 target = L.AimDir * FlySpeed + L.MoveDirFlat() * 2f;
                L.Velocity = Vector3.Lerp(L.Velocity, target, MagicBuild.ExpLerp(2.2f, dt));
                windTimer -= dt;
                if (windTimer <= 0f)
                {
                    windTimer = 0.03f;
                    Vector3 around = Random.insideUnitSphere * 1.2f;
                    Fx.Streak(L.Rig.BodyCenter + around + L.Velocity * 0.25f, L.Rig.BodyCenter + around - L.Velocity * 0.1f, Info, 2, 0.05f);
                }
                if (Time.frameCount % 10 == 0) Haptic(0.08f, 0.05f);
            }
            else
            {
                // Drift: slow to react, slow to stop.
                L.Steer(4.5f, L.Grounded ? 6f : 1.4f, dt);
                L.ApplyGravity(Info.GravityScale, dt, FeatherFall);
                L.TryJump(6.5f);
            }

            L.Integrate(dt);
        }
    }
}
