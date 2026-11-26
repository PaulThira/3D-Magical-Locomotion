using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// FIRE - Blaze Dash.
    /// Fast and aggressive but not very steady. Each trigger pull is an explosive dash in the
    /// direction the staff points (also upward, so you can chain dashes to cross gaps).
    /// Three charges, refilled while standing on the ground. The flame flickers: dashes wobble a little.
    /// </summary>
    public class BlazeDash : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Fire;

        const int MaxCharges = 3;
        const float DashSpeed = 15f;
        const float DashTime = 0.22f;

        int charges = MaxCharges;
        float dashTimer;
        float rechargeTimer;
        float cooldown;
        Vector3 dashDir;
        float emberTimer;

        public override void Enter() { dashTimer = 0f; }

        public override void Tick(float dt)
        {
            cooldown -= dt;

            if (L.CastPressed && cooldown <= 0f && charges > 0) StartDash();

            if (dashTimer > 0f)
            {
                dashTimer -= dt;
                // Flicker: the flame is not perfectly steady.
                float wobble = (1f - Info.Steadiness) * 4f;
                Vector3 side = Vector3.Cross(dashDir, Vector3.up).normalized;
                L.Velocity = dashDir * DashSpeed + side * (Mathf.PerlinNoise(Time.time * 12f, 0f) - 0.5f) * wobble;
                emberTimer -= dt;
                if (emberTimer <= 0f)
                {
                    emberTimer = 0.015f;
                    Fx.Burst(L.Rig.BodyCenter - dashDir * 0.4f, Info, 4, 1.5f, false, 0.1f);
                }
                if (dashTimer <= 0f) L.Velocity *= 0.55f;
            }
            else
            {
                BaseStride(6f, 9f, 5.5f, dt);
            }

            L.Integrate(dt);

            if (L.Grounded && charges < MaxCharges)
            {
                rechargeTimer -= dt;
                if (rechargeTimer <= 0f) { charges++; rechargeTimer = 0.35f; Haptic(0.1f, 0.03f); }
            }
        }

        void StartDash()
        {
            dashDir = L.AimDir;
            if (L.Grounded && dashDir.y < 0.1f) dashDir.y = 0.1f;   // never dash into the floor
            dashDir.Normalize();
            dashTimer = DashTime;
            cooldown = 0.28f;
            charges--;
            rechargeTimer = 0.5f;
            Fx.Burst(L.AimOrigin, Info, 40, 3.5f, false, 0.1f);
            Fx.Burst(L.Rig.Feet + Vector3.up * 0.2f, Info, 30, 2f, true, 0.12f);
            Fx.Flash(Info.GlowColor, 0.15f);
            L.Staff.Pulse();
            Haptic(0.9f, 0.12f);
        }
    }
}
