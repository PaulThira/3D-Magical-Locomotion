using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// NATURE - Verdant Vine.
    /// Organic and rhythmic. Pull the trigger to grow a vine to whatever the staff points at;
    /// while holding, you swing on it like a pendulum (the vine slowly reels you in, and the
    /// thumbstick pumps the swing). Release to fling yourself with all the momentum you built.
    /// </summary>
    public class VerdantVine : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Nature;

        const float Range = 28f;
        const float ReelSpeed = 2.5f;
        const int Points = 24;

        LineRenderer vine;
        Vector3 anchor;
        float ropeLength;
        bool attached;
        float grow;
        float leafTimer;

        protected override void OnSetup()
        {
            vine = WorldLine("Vine", MagicMaterials.Alpha(), 0.05f, Info.GlowColor);
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(ElementDatabase.Hex(0x2E8B57), 0f), new GradientColorKey(ElementDatabase.Hex(0x8BE07A), 0.6f), new GradientColorKey(ElementDatabase.Hex(0xE2C27A), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            vine.colorGradient = g;
            vine.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.45f));
        }

        public override void Exit() => Detach(false);

        public override void Tick(float dt)
        {
            if (L.CastPressed) TryAttach();
            if (attached && !L.CastHeld) Detach(true);

            if (!attached)
            {
                BaseStride(4.2f, 10f, 5f, dt);
                L.Integrate(dt);
                return;
            }

            grow = Mathf.MoveTowards(grow, 1f, dt / 0.12f);

            // Pendulum: gravity + pump from the stick, then project onto the rope sphere.
            L.ApplyGravity(1f, dt);
            L.Velocity += L.MoveDirFlat() * 7f * dt;
            ropeLength = Mathf.Max(1.5f, ropeLength - ReelSpeed * dt);

            Vector3 pos = L.Rig.BodyCenter;
            Vector3 desired = pos + L.Velocity * dt;
            Vector3 offset = desired - anchor;
            if (offset.magnitude > ropeLength)
            {
                desired = anchor + offset.normalized * ropeLength;
                L.Velocity = (desired - pos) / dt;
            }
            L.Displace(desired - pos);

            DrawVine();
            leafTimer -= dt;
            if (leafTimer <= 0f)
            {
                leafTimer = 0.08f;
                Fx.Streak(L.AimOrigin, anchor, Info, 1, 0.1f);
            }
            if (Time.frameCount % 8 == 0) Haptic(Mathf.Clamp01(L.Velocity.magnitude / 15f) * 0.3f, 0.05f);
        }

        void TryAttach()
        {
            L.Staff.Pulse();
            if (!L.AimRaycast(Range, out RaycastHit hit)) { Haptic(0.1f, 0.04f); return; }
            anchor = hit.point;
            ropeLength = Vector3.Distance(L.Rig.BodyCenter, anchor);
            attached = true;
            grow = 0f;
            vine.gameObject.SetActive(true);
            Fx.Burst(anchor, Info, 35, 1.8f, false, 0.09f);
            Haptic(0.6f, 0.1f);
        }

        void Detach(bool fling)
        {
            if (!attached) return;
            attached = false;
            vine.gameObject.SetActive(false);
            if (fling)
            {
                L.Velocity *= 1.15f;
                if (L.Velocity.y > -1f) L.Velocity.y += 1.5f;
                Fx.Burst(L.Rig.BodyCenter, Info, 25, 2f, false, 0.08f);
                Haptic(0.4f, 0.08f);
            }
        }

        void DrawVine()
        {
            Vector3 a = L.AimOrigin;
            Vector3 b = Vector3.Lerp(a, anchor, grow);
            Vector3 dir = b - a;
            Vector3 n = Vector3.Cross(dir, Vector3.up).normalized;
            if (n == Vector3.zero) n = Vector3.right;
            float slack = Mathf.Clamp01(1f - (Vector3.Distance(L.Rig.BodyCenter, anchor) / Mathf.Max(ropeLength, 0.01f))) * 2f;
            var pts = new Vector3[Points];
            for (int i = 0; i < Points; i++)
            {
                float t = i / (float)(Points - 1);
                float env = Mathf.Sin(t * Mathf.PI);
                Vector3 p = a + dir * t;
                p += n * Mathf.Sin(t * 18f + Time.time * 6f) * 0.06f * env;     // curling tendril
                p += Vector3.down * env * (0.15f + slack);                        // a little sag
                pts[i] = p;
            }
            MagicBuild.SetPoints(vine, pts);
        }
    }
}
