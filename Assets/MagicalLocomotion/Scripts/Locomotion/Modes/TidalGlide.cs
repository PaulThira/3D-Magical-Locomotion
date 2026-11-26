using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// WATER - Tidal Glide.
    /// Low friction and lots of momentum: you accelerate slowly, keep sliding when you let go,
    /// and drift gently with the current. Holding the trigger builds a wave that carries you
    /// faster and faster in the direction of the staff.
    /// </summary>
    public class TidalGlide : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Water;

        const float StrideSpeed = 5f;
        const float WaveSpeed = 11f;
        float surge;
        float hapticTimer;
        float sprayTimer;

        public override void Enter() => surge = 0f;

        public override void Tick(float dt)
        {
            surge = L.CastHeld ? Mathf.MoveTowards(surge, 1f, dt * 0.7f) : Mathf.MoveTowards(surge, 0f, dt * 1.2f);
            if (L.CastPressed) { L.Staff.Pulse(); Fx.Burst(L.AimOrigin, Info, 25, 1.5f); }

            Vector3 target = L.MoveDirFlat() * StrideSpeed;
            Vector3 waveDir = Flat(L.AimDir);
            target += waveDir * (WaveSpeed * MagicBuild.Smooth01(surge));

            // A slow sideways sway, as if riding a current.
            Vector3 side = Vector3.Cross(Vector3.up, Flat(L.Velocity) == Vector3.zero ? Flat(L.Rig.Head.forward) : Flat(L.Velocity));
            float flow = Mathf.Sin(Time.time * 1.3f) * 0.5f * Mathf.Clamp01(target.magnitude / StrideSpeed);
            target += side * flow;

            // Momentum: gentle acceleration and very little friction.
            float sharp = target.sqrMagnitude > 0.01f ? 1.6f : 0.6f;
            Vector3 h = new Vector3(L.Velocity.x, 0f, L.Velocity.z);
            h = Vector3.Lerp(h, target, MagicBuild.ExpLerp(sharp, dt));
            L.Velocity.x = h.x;
            L.Velocity.z = h.z;

            L.ApplyGravity(Info.GravityScale, dt);
            L.TryJump(5f);
            L.Integrate(dt);

            float speed = h.magnitude;
            sprayTimer -= dt;
            if (speed > 2.5f && L.Grounded && sprayTimer <= 0f)
            {
                sprayTimer = 0.05f;
                Vector3 side2 = Vector3.Cross(Vector3.up, h.normalized);
                Fx.Burst(L.Rig.Feet + side2 * 0.35f + Vector3.up * 0.1f, Info, 2, 1.2f + speed * 0.1f, false, 0.06f);
                Fx.Burst(L.Rig.Feet - side2 * 0.35f + Vector3.up * 0.1f, Info, 2, 1.2f + speed * 0.1f, false, 0.06f);
            }

            hapticTimer -= dt;
            if (surge > 0.05f && hapticTimer <= 0f)
            {
                hapticTimer = 0.12f;
                Haptic(0.1f + 0.3f * surge, 0.08f);
            }
        }
    }
}
