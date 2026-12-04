using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// ELECTRICITY - Lightning Blink.
    /// The fastest and least steady element. Holding the trigger draws a crackling bolt to where
    /// the staff points; releasing it turns you into lightning and you are instantly there.
    /// Walking is quick and twitchy.
    /// </summary>
    public partial class LightningBlink : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Electricity;

        const float Range = 18f;
        const int Segments = 14;

        LineRenderer bolt, boltCore;
        LineRenderer marker;
        Vector3 target;
        bool aiming;
        float jagTimer;
        float cooldown;
        float twitchTimer;
        bool waitRelease; // after a strike, let go of the trigger before the next blink

        protected override void OnSetup()
        {
            var add = MagicMaterials.Additive();
            bolt = WorldLine("Lightning Bolt", add, 0.06f, Info.GlowColor);
            boltCore = WorldLine("Lightning Core", add, 0.02f, Color.white);
            marker = WorldLine("Blink Marker", add, 0.04f, Info.GlowColor);
            marker.loop = true;
        }

        public override void Exit() { SetAiming(false); ExitCloud(); }

        public override void Tick(float dt)
        {
            cooldown -= dt;
            if (CloudTick(dt)) return;
            if (waitRelease && !L.CastHeld) waitRelease = false;

            // Quick, slightly jittery stride.
            BaseStride(4.8f, 14f, 5f, dt);
            if (L.MoveDirFlat().sqrMagnitude > 0.1f && L.Grounded)
            {
                twitchTimer -= dt;
                if (twitchTimer <= 0f)
                {
                    twitchTimer = Random.Range(0.25f, 0.6f);
                    Vector3 side = Vector3.Cross(Vector3.up, Flat(L.Velocity));
                    L.Velocity += side * Random.Range(-1f, 1f) * (1f - Info.Steadiness) * 2f;
                    Fx.Burst(L.Rig.Feet + Vector3.up * 0.1f, Info, 4, 1.5f, false, 0.04f);
                }
            }
            L.Integrate(dt);

            if (L.CastHeld && cooldown <= 0f && !waitRelease)
            {
                SetAiming(true);
                target = FindTarget();
                jagTimer -= dt;
                if (jagTimer <= 0f) { jagTimer = 0.045f; DrawBolt(L.AimOrigin, target); }
                DrawMarker(target);
                if (Time.frameCount % 6 == 0) Haptic(0.12f, 0.03f);
            }
            else if (aiming)
            {
                SetAiming(false);
                if (!L.CastHeld) Blink();
            }
        }

        Vector3 FindTarget()
        {
            if (L.AimRaycast(Range, out RaycastHit hit))
            {
                if (hit.normal.y > 0.5f) return hit.point;
                // Hit a wall: land just in front of it, on the floor if there is one.
                Vector3 p = hit.point + hit.normal * 0.45f;
                if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return floor.point;
                return p;
            }
            return L.AimOrigin + L.AimDir * Range;
        }

        void Blink()
        {
            Vector3 from = L.Rig.BodyCenter;
            Fx.Burst(from, Info, 60, 4f, false, 0.07f);
            DrawBolt(from, target + Vector3.up);
            L.Teleport(target + Vector3.up * 0.05f);
            L.Velocity = Vector3.zero;
            Fx.Burst(L.Rig.BodyCenter, Info, 60, 3f, false, 0.07f);
            Fx.Streak(from, L.Rig.BodyCenter, Info, 40, 0.15f);
            Fx.Flash(Info.GlowColor, 0.55f);
            L.Staff.Pulse();
            Haptic(1f, 0.08f);
            Haptic(0.6f, 0.06f, false);
            cooldown = 0.3f;
            // Let the afterimage of the bolt linger for a moment.
            bolt.gameObject.SetActive(true);
            boltCore.gameObject.SetActive(true);
            L.StartCoroutine(HideBoltSoon());
        }

        System.Collections.IEnumerator HideBoltSoon()
        {
            yield return new WaitForSeconds(0.08f);
            if (!aiming) { bolt.gameObject.SetActive(false); boltCore.gameObject.SetActive(false); }
        }

        void SetAiming(bool on)
        {
            aiming = on;
            bolt.gameObject.SetActive(on);
            boltCore.gameObject.SetActive(on);
            marker.gameObject.SetActive(on);
        }

        void DrawBolt(Vector3 a, Vector3 b)
        {
            var pts = new Vector3[Segments + 1];
            Vector3 dir = b - a;
            Vector3 n1 = Vector3.Cross(dir, Vector3.up).normalized;
            if (n1 == Vector3.zero) n1 = Vector3.right;
            Vector3 n2 = Vector3.Cross(dir, n1).normalized;
            float amp = Mathf.Clamp(dir.magnitude * 0.03f, 0.05f, 0.4f);
            for (int i = 0; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                float env = Mathf.Sin(t * Mathf.PI);
                pts[i] = a + dir * t + (n1 * Random.Range(-1f, 1f) + n2 * Random.Range(-1f, 1f)) * amp * env;
            }
            MagicBuild.SetPoints(bolt, pts);
            MagicBuild.SetPoints(boltCore, pts);
        }

        void DrawMarker(Vector3 p, float radius = 0.45f)
        {
            var pts = MagicBuild.GroundCircle(radius * (1f + 0.11f * Mathf.Sin(Time.time * 20f)), 24);
            for (int i = 0; i < pts.Length; i++) pts[i] += p + Vector3.up * 0.05f;
            MagicBuild.SetPoints(marker, pts);
        }
    }
}
