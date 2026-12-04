using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// NATURE - Verdant Vine.
    /// Organic and rhythmic. Pull the trigger to grow a vine to whatever the staff points at;
    /// while holding, you swing on it like a pendulum (the vine slowly reels you in, and the
    /// thumbstick pumps the swing). Release to fling yourself with all the momentum you built.
    /// </summary>
    public partial class VerdantVine : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Nature;

        const float Range = 28f;
        const float ReelSpeed = 2.5f;
        /// <summary>How much faster the vine shoots out and hauls you in (10 = ten times the original).</summary>
        public static float VineSpeedMultiplier = 10f;
        /// <summary>Fastest the vine can haul you in (m/s), so a 2 km vine still takes a moment.</summary>
        public static float MaxReelSpeed = 1500f;
        const int Points = 24;

        LineRenderer vine;
        Vector3 anchor;
        float ropeLength;
        bool attached;
        float grow;
        float leafTimer;

        // Charged vine: hold Space, then pull the trigger (left click) within ChargeKeepSeconds of
        // letting go (or while still holding): the longer Space was held, the longer (up to
        // MaxChargedRange), stronger and lusher the vine.
        /// <summary>Seconds of holding Space for a fully charged vine.</summary>
        public static float VineChargeSeconds = 5f;
        /// <summary>Reach of a fully charged vine (m): 2 km.</summary>
        public static float MaxChargedRange = 2000f;
        /// <summary>How much stronger (pumping, reeling) and thicker a fully charged vine is.</summary>
        public static float MaxVineStrength = 4f;
        const float ChargeKeepSeconds = 1.5f;
        float spaceHeld, chargeKeep, vineCharge, chargeTick, reelBoost;

        float Strength => 1f + (MaxVineStrength - 1f) * vineCharge;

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

        public override void Exit() { Detach(false); growing = false; }

        public override void Tick(float dt)
        {
            TrackCharge(dt);
            if (L.CastPressed) TryAttach();
            if (GrowthTick(dt)) return;
            if (attached && !L.CastHeld) Detach(true);

            if (!attached)
            {
                // Plant power: more speed, snappier turns and full steering in the air among dense plants.
                float speed = 4.2f * (1f + 0.9f * Control), sharp = 10f * (1f + 1.5f * Control);
                L.Steer(speed, L.Grounded ? sharp : sharp * Mathf.Lerp(0.35f, 1f, Control), dt);
                L.ApplyGravity(Info.GravityScale, dt);
                if (L.MoveDirFlat().sqrMagnitude <= 0.04f) L.TryJump(5f * (1f + 0.4f * Control)); // Space + a direction grows plants
                L.Integrate(dt);
                return;
            }

            grow = Mathf.MoveTowards(grow, 1f, dt * VineSpeedMultiplier / (0.12f + 0.4f * vineCharge));

            // Pendulum: gravity + pump from the stick, then project onto the rope sphere.
            L.ApplyGravity(1f, dt);
            L.Velocity += L.MoveDirFlat() * 7f * (1f + 1.5f * Control) * Strength * dt;   // stronger pumping among dense plants and on a charged vine
            float reel = Mathf.Min(MaxReelSpeed, (ReelSpeed * (1f + Control) * Strength + reelBoost) * VineSpeedMultiplier);
            ropeLength = Mathf.Max(1.5f, ropeLength - reel * dt);

            Vector3 pos = L.Rig.BodyCenter;
            Vector3 desired = pos + L.Velocity * dt;
            Vector3 offset = desired - anchor;
            if (offset.magnitude > ropeLength)
            {
                desired = anchor + offset.normalized * ropeLength;
                L.Velocity = (desired - pos) / dt;
            }
            L.Displace(desired - pos);

            HookGrowthTick(dt);
            DrawVine();
            leafTimer -= dt;
            if (leafTimer <= 0f)
            {
                leafTimer = 0.08f;
                Fx.Streak(L.AimOrigin, anchor, Info, 1 + Mathf.RoundToInt(vineCharge * 5f), 0.1f + 0.3f * vineCharge);
                // A charged vine is lush: leaves burst along it.
                if (vineCharge > 0.1f)
                    Fx.Burst(Vector3.Lerp(L.AimOrigin, anchor, Random.value * grow), Info, 2 + Mathf.RoundToInt(vineCharge * 6f), 0.8f, false, 0.06f + 0.06f * vineCharge);
            }
            if (Time.frameCount % 8 == 0) Haptic(Mathf.Clamp01(L.Velocity.magnitude / 15f) * 0.3f, 0.05f);
        }

        void TryAttach()
        {
            L.Staff.Pulse();
            float charge = Mathf.Clamp01(spaceHeld / VineChargeSeconds);
            float range = Mathf.Lerp(Range * (1f + 0.6f * Control), MaxChargedRange, charge * charge);
            spaceHeld = 0f; chargeKeep = 0f; // the charge is used up
            // Vines only hook to plants and trees.
            if (!GrownPlants.FindTarget(L.AimOrigin, L.AimDir, range, out Vector3 target))
            {
                Fx.Streak(L.AimOrigin, L.AimOrigin + L.AimDir * 3f, Info, 4, 0.15f); // the tendril curls back
                Haptic(0.1f, 0.04f);
                return;
            }
            anchor = target;
            BeginHookGrowth();
            ropeLength = Vector3.Distance(L.Rig.BodyCenter, anchor);
            vineCharge = charge;
            reelBoost = ropeLength * 0.15f * charge; // a long charged vine hauls you in fast
            if (charge > 0.05f) { Fx.Flash(Info.GlowColor, 0.3f * charge); Haptic(0.6f + 0.4f * charge, 0.15f, false); }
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
            EndHookGrowth();
            vine.gameObject.SetActive(false);
            if (fling)
            {
                L.Velocity *= 1.15f;
                if (L.Velocity.y > -1f) L.Velocity.y += 1.5f;
                Fx.Burst(L.Rig.BodyCenter, Info, 25, 2f, false, 0.08f);
                Haptic(0.4f, 0.08f);
            }
        }

        /// <summary>Holding Space charges the next vine; the charge stays a moment after you let go.</summary>
        void TrackCharge(float dt)
        {
            if (L.Input.JumpHeld && !attached)
            {
                float before = spaceHeld;
                spaceHeld = Mathf.Min(spaceHeld + dt, VineChargeSeconds);
                chargeKeep = ChargeKeepSeconds;
                // A tick every second of charge, and leaves gathering at the staff.
                if (Mathf.FloorToInt(spaceHeld) > Mathf.FloorToInt(before) || (spaceHeld >= VineChargeSeconds && before < VineChargeSeconds))
                    Haptic(spaceHeld >= VineChargeSeconds ? 0.9f : 0.35f, 0.06f);
                chargeTick -= dt;
                if (chargeTick <= 0f && spaceHeld > 0.3f)
                {
                    chargeTick = 0.1f;
                    float c = spaceHeld / VineChargeSeconds;
                    Fx.Burst(L.AimOrigin, Info, 1 + Mathf.RoundToInt(c * 5f), 0.5f + c, false, 0.05f + 0.05f * c);
                }
            }
            else if (chargeKeep > 0f)
            {
                chargeKeep -= dt;
                if (chargeKeep <= 0f) spaceHeld = 0f;
            }
        }

        void DrawVine()
        {
            vine.widthMultiplier = 0.05f * Strength;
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
