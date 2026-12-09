using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// LIGHT - Prism Dash. While Light is selected the meadow's plants and trees are chrome
    /// (<see cref="ChromeGarden"/>). Hold Space (A on Quest): a beam of light shoots from your head
    /// where you look and grows the longer you hold; it reflects off up to <see cref="MaxBounces"/>
    /// chrome plants and trees. Let go and you travel along it, bounce by bounce, at 200 km/h
    /// (10x faster while the sun is up).
    /// </summary>
    public partial class RadiantBeam
    {
        /// <summary>Travel speed (m/s): 200 km/h.</summary>
        public static float PrismSpeed = 200f / 3.6f;
        /// <summary>Speed multiplier while the sun is up (not at night).</summary>
        public static float DaySpeedMultiplier = 10f;
        /// <summary>Most chrome objects the beam reflects off (and you travel to) in one dash.</summary>
        public static int MaxBounces = 10;
        /// <summary>How fast the beam grows while Space is held (m per second held).</summary>
        public static float BeamGrowth = 120f;
        public static float MaxBeamLength = 1500f;
        /// <summary>Speed you keep when the dash ends in the air (m/s).</summary>
        const float ExitSpeed = 12f;
        const float PathRefresh = 0.05f;

        LineRenderer prism, prismHalo;
        readonly List<Vector3> path = new List<Vector3>();
        readonly List<float> pathAt = new List<float>();   // distance along the path to each point
        int bounces;
        bool pathEndsOnGround;
        bool aiming, dashing;
        float aimTime, refreshTimer, dashDistance, dashSpeed;
        int nextBounce;
        Vector3 headOffset;

        static bool Daytime => SunCycle.Instance != null && !SunCycle.MoonUp;

        void SetupPrism()
        {
            var add = MagicMaterials.Additive();
            prismHalo = WorldLine("Prism Beam Halo", add, 0.2f, new Color(1f, 0.85f, 0.95f, 0.4f));
            prism = WorldLine("Prism Beam", add, 0.05f, Color.white);
            prism.positionCount = 0;
        }

        void EnterPrism()
        {
            ChromeGarden.Apply();
            aiming = dashing = false;
        }

        void ExitPrism()
        {
            if (dashing) EndDash(false);
            aiming = false;
            HidePrism();
            ChromeGarden.Restore();
        }

        /// <summary>Returns true while the prism dash owns the movement this frame.</summary>
        bool PrismTick(float dt)
        {
            if (dashing) { DashTick(dt); return true; }

            if (!aiming && AllowAdvanced && L.Input.JumpPressed && !L.Wheel.IsOpen && !beaming)
            {
                aiming = true;
                aimTime = 0f;
                refreshTimer = 0f;
                prism.gameObject.SetActive(true);
                prismHalo.gameObject.SetActive(true);
                L.Staff.Pulse();
                Haptic(0.3f, 0.05f);
            }
            if (!aiming) return false;

            aimTime += dt;
            refreshTimer -= dt;
            if (refreshTimer <= 0f)
            {
                refreshTimer = PathRefresh;
                int before = bounces;
                PlanPath(Mathf.Min(MaxBeamLength, 2f + aimTime * BeamGrowth));
                if (bounces > before) Haptic(0.25f, 0.03f);
            }
            DrawPrism(1f);

            if (!L.Input.JumpHeld)
            {
                aiming = false;
                if (pathAt.Count >= 2 && pathAt[pathAt.Count - 1] > 2f) StartDash();
                else HidePrism();
            }
            return false; // you can still walk while aiming
        }

        /// <summary>The beam from the head along the gaze, reflecting off chrome plants.</summary>
        void PlanPath(float length)
        {
            path.Clear();
            pathAt.Clear();
            bounces = 0;
            pathEndsOnGround = false;

            Transform head = L.Rig.Head;
            Vector3 p = head.position + head.forward * 0.4f;
            Vector3 d = head.forward;
            float left = length, along = 0f;
            int skip = -1;
            path.Add(p);
            pathAt.Add(0f);

            for (int guard = 0; guard < MaxBounces + 2 && left > 0.01f; guard++)
            {
                bool canBounce = bounces < MaxBounces;
                float tPlant = left;
                Vector3 nPlant = Vector3.up;
                int plant = canBounce ? ChromeGarden.Intersect(p, d, left, skip, out tPlant, out nPlant) : -1;
                if (plant < 0) tPlant = left;

                bool solid = SolidHit(p, d, tPlant, out RaycastHit hit);
                if (solid && canBounce && ChromeGarden.IsPlant(hit.collider.gameObject))
                {
                    // A chrome tree trunk: a mirror too.
                    p = hit.point + hit.normal * 0.05f;
                    Add(p, ref along, hit.distance);
                    d = Vector3.Reflect(d, hit.normal);
                    left -= hit.distance;
                    bounces++;
                    skip = -1;
                    continue;
                }
                if (solid)
                {
                    // The ground, a rock, a wall: the beam (and the dash) ends there.
                    Add(hit.point, ref along, hit.distance);
                    pathEndsOnGround = hit.normal.y > 0.5f;
                    return;
                }
                if (plant >= 0)
                {
                    p += d * tPlant;
                    Add(p, ref along, tPlant);
                    d = Vector3.Reflect(d, nPlant);
                    left -= tPlant;
                    bounces++;
                    skip = plant;
                    continue;
                }
                // Nothing in the way: the beam fades out in the air.
                Add(p + d * left, ref along, left);
                return;
            }
        }

        void Add(Vector3 point, ref float along, float step)
        {
            along += step;
            path.Add(point);
            pathAt.Add(along);
        }

        bool SolidHit(Vector3 p, Vector3 d, float max, out RaycastHit hit)
        {
            var hits = Physics.RaycastAll(p, d, max, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            hit = default;
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(L.transform)) continue;
                if (h.distance < best) { best = h.distance; hit = h; }
            }
            return best < float.MaxValue;
        }

        void StartDash()
        {
            dashing = true;
            dashDistance = 0f;
            nextBounce = 1;
            dashSpeed = PrismSpeed * (Daytime ? DaySpeedMultiplier : 1f);
            headOffset = L.Rig.Head.position - L.Rig.Feet;
            L.Controller.enabled = false;
            L.Velocity = Vector3.zero;
            Fx.Burst(path[0], Info, 50, 3f, true, 0.1f);
            Fx.Flash(Info.GlowColor, 0.3f);
            Haptic(0.8f, 0.12f);
            Haptic(0.8f, 0.12f, false);
        }

        void DashTick(float dt)
        {
            float total = pathAt[pathAt.Count - 1];
            dashDistance = Mathf.Min(dashDistance + dashSpeed * dt, total);

            // Flash and buzz at every chrome object you bounce off.
            while (nextBounce < path.Count - 1 && pathAt[nextBounce] <= dashDistance)
            {
                Fx.Burst(path[nextBounce], Info, 30, 4f, true, 0.1f);
                Haptic(0.6f, 0.05f);
                Haptic(0.6f, 0.05f, false);
                nextBounce++;
            }

            Vector3 point = PointAlong(dashDistance, out Vector3 dir);
            Vector3 feet = point - headOffset;
            float ground = GroundBelow(feet);
            if (feet.y < ground) feet.y = ground;
            L.Teleport(feet);
            L.Velocity = dir * Mathf.Min(dashSpeed, ExitSpeed); // what you keep if the dash is cut short
            if (Time.frameCount % 2 == 0) Fx.Streak(point - dir * 3f, point, Info, 3, 0.1f);

            // The beam behind you fades; the part ahead stays.
            DrawPrism(1f - dashDistance / Mathf.Max(total, 0.01f) * 0.6f, dashDistance);

            if (dashDistance >= total) EndDash(true);
        }

        void EndDash(bool arrived)
        {
            dashing = false;
            HidePrism();
            Vector3 dir = Vector3.forward;
            if (path.Count >= 2) PointAlong(pathAt[pathAt.Count - 1], out dir);

            if (arrived && pathEndsOnGround) L.Teleport(path[path.Count - 1] + Vector3.up * 0.05f);
            L.Controller.enabled = true;
            // Never end up inside something: step back along the beam until the body is free.
            for (int i = 0; i < 8 && L.BodyOverlapsWorld(); i++) L.Teleport(L.Rig.Feet - dir * 0.5f + Vector3.up * 0.3f);

            L.Velocity = arrived && pathEndsOnGround ? Vector3.zero : dir * ExitSpeed;
            Fx.Burst(L.Rig.Feet + Vector3.up * 0.3f, Info, 40, 2.5f, true, 0.1f);
            Haptic(0.5f, 0.1f);
        }

        Vector3 PointAlong(float along, out Vector3 dir)
        {
            int i = 1;
            while (i < pathAt.Count - 1 && pathAt[i] < along) i++;
            Vector3 a = path[i - 1], b = path[i];
            float seg = pathAt[i] - pathAt[i - 1];
            float t = seg > 1e-4f ? Mathf.Clamp01((along - pathAt[i - 1]) / seg) : 1f;
            dir = (b - a).sqrMagnitude > 1e-6f ? (b - a).normalized : L.Rig.Head.forward;
            return Vector3.Lerp(a, b, t);
        }

        static float GroundBelow(Vector3 feet)
        {
            var t = Terrain.activeTerrain;
            if (t == null) return float.NegativeInfinity;
            return t.SampleHeight(feet) + t.transform.position.y;
        }

        void DrawPrism(float strength, float from = 0f)
        {
            if (path.Count < 2) return;
            var pts = new List<Vector3>();
            if (from > 0f) pts.Add(PointAlong(from, out _));
            for (int i = 0; i < path.Count; i++) if (pathAt[i] > from || from <= 0f) pts.Add(path[i]);
            if (pts.Count < 2) return;
            float pulse = 1f + 0.25f * Mathf.Sin(Time.time * 20f);
            prism.widthMultiplier = 0.05f * pulse * strength;
            prismHalo.widthMultiplier = 0.2f * pulse * strength;
            // The beam shimmers through the colours of a prism.
            Color c = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.5f, 1f), 0.35f, 1f);
            prismHalo.startColor = prismHalo.endColor = new Color(c.r, c.g, c.b, 0.45f);
            MagicBuild.SetPoints(prism, pts.ToArray());
            MagicBuild.SetPoints(prismHalo, pts.ToArray());
        }

        void HidePrism()
        {
            if (prism != null) prism.gameObject.SetActive(false);
            if (prismHalo != null) prismHalo.gameObject.SetActive(false);
        }
    }
}
