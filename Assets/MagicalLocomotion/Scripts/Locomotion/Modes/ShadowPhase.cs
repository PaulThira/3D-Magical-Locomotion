using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// DARKNESS - Shadow Phase.
    /// You dissolve into shadow: the world dims and walls do not stop you. Gravity still holds you
    /// (only Air can fly): you glide along the ground and pass straight through walls, trees and
    /// rocks. Low steps are climbed, the floor carries you, and walking off an edge makes you fall.
    /// The drawback: you can only take form again (switch element) in open space.
    ///
    /// Shadow paths: your own shadow lies on the ground, cast by the sun (see <see cref="SunCycle"/>),
    /// and from it dark paths lead to the shadows of the 4 closest objects (trees, rocks, bushes ...,
    /// see <see cref="ShadowCasters"/>). Point the staff (on desktop: look) at one to choose it - it
    /// glows - and pull the trigger: you slip along the path into that shadow. From there the paths
    /// lead on to the next 4 shadows (never back to the one you are in), so you move from shadow to
    /// shadow, one at a time. As the sun moves the shadows move, and the paths with them.
    /// With no shadow nearby, holding the trigger rushes you along as before.
    /// </summary>
    public class ShadowPhase : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Darkness;

        /// <summary>How many shadows your shadow connects to.</summary>
        public static int PathCount = 4;
        /// <summary>Longest shadow path (m).</summary>
        public static float MaxPathLength = 30f;
        /// <summary>Travel speed along a shadow path (m/s).</summary>
        public static float TravelSpeed = 12f;
        /// <summary>Your height for your own shadow (m).</summary>
        public static float OwnHeight = 1.7f;
        /// <summary>While the moon is up, path range and all shadow speeds are this many times bigger.</summary>
        public static float MoonBoost = 10f;
        /// <summary>Farthest moon teleport (m): Shift + Space (B + A on Quest) while the moon is up.</summary>
        public static float MoonTeleportRange = 1500f;

        /// <summary>10x under the moon (see <see cref="MoonBoost"/>), 1 by day.</summary>
        static float Boost => SunCycle.MoonUp ? MoonBoost : 1f;

        const float DriftSpeed = 3.2f;
        const float RushSpeed = 7f;
        const float JumpSpeed = 4f;
        const float StepHeight = 0.5f;   // ledges lower than this are stepped onto, higher ones are passed through
        const float PathStep = 1f;       // ground samples along a path (m)

        float smokeTimer;
        bool insideLast;
        bool grounded;

        ShadowPathView view;
        readonly List<ShadowCasters.Caster> options = new List<ShadowCasters.Caster>();
        readonly Vector3[][] pathPoints = new Vector3[ShadowPathView.MaxPaths][];
        readonly int[] pathCounts = new int[ShadowPathView.MaxPaths];
        int chosen = -1;
        float refreshTimer;
        float viewAlpha;
        ShadowCasters.Caster here;        // the shadow you are in (no path back to it)
        Vector3 hereSpot;

        bool travelling;
        Vector3[] travel = new Vector3[64];
        int travelCount;
        float travelAlong, travelLength;
        ShadowCasters.Caster travelTarget;

        public override bool CanExit => !travelling && !L.BodyOverlapsWorld();
        public override bool KeepsStateOnWrap => !travelling; // nothing aimed at the world, stay in shadow form
        public override bool AdvancedStart => L.Input.ModifierHeld && SunCycle.MoonUp && !L.Wheel.IsOpen;

        /// <summary>Set by a combo special: the moon teleport works by day too.</summary>
        public bool ForceMoon;
        public override bool AdvancedBusy => travelling || L.Input.ModifierHeld;

        protected override void OnSetup()
        {
            view = ShadowPathView.Create(Info.GlowColor);
            for (int i = 0; i < pathPoints.Length; i++) pathPoints[i] = new Vector3[64];
        }

        public override void Enter()
        {
            L.Controller.enabled = false;
            L.Velocity *= 0.3f;
            grounded = L.Grounded;
            travelling = false;
            here = null;
            chosen = -1;
            refreshTimer = 0f;
            viewAlpha = 0f;
            view.gameObject.SetActive(true);
            Fx.SetTint(new Color(0.12f, 0.02f, 0.16f, 0.38f));
            Fx.Burst(L.Rig.BodyCenter, Info, 70, 1.5f, false, 0.25f);
        }

        public override void Exit()
        {
            travelling = false;
            view.gameObject.SetActive(false);
            L.Controller.enabled = true;
            Fx.SetTint(Color.clear);
            Fx.Burst(L.Rig.BodyCenter, Info, 50, 1.5f, false, 0.25f);
        }

        public override void Tick(float dt)
        {
            if (L.Rig.XRActive) TrackBodyShadow(); // your real shadow, from the headset and controllers
            if (travelling)
            {
                Travel(dt);
                UpdateView(dt);
                return;
            }

            refreshTimer -= dt;
            if (refreshTimer <= 0f) { refreshTimer = L.Rig.XRActive ? 0.1f : 0.2f; RefreshPaths(); }
            Choose();

            if (MoonTeleport())
            {
                UpdateView(dt);
                return;
            }

            if (L.CastPressed && chosen >= 0 && grounded)
            {
                StartTravel(chosen);
                UpdateView(dt);
                return;
            }

            // Horizontal drift (walls do not stop it), normal gravity vertically.
            float speed = (L.CastHeld && options.Count == 0 ? RushSpeed : DriftSpeed) * Boost;
            L.Steer(speed, L.MoveDirFlat().sqrMagnitude > 0.01f ? 3f : 2f, dt);
            if (grounded && L.Input.JumpPressed && !L.Input.ModifierHeld && !L.Wheel.IsOpen) // Shift + Space teleports instead
            {
                L.Velocity.y = JumpSpeed;
                grounded = false;
            }
            else
            {
                L.ApplyGravity(Info.GravityScale, dt);
            }
            L.Integrate(dt); // controller is off: moves freely through everything

            // The capsule is off, so find the floor ourselves. The ray starts a step above the feet:
            // a low step is climbed, while inside a tall wall the ray starts inside it and finds the
            // floor below instead, so the shadow walks straight through.
            grounded = false;
            Vector3 feet = L.Rig.Feet;
            float reach = StepHeight + Mathf.Max(0f, -L.Velocity.y * dt) + 0.05f;
            if (L.Velocity.y <= 0f &&
                Physics.Raycast(feet + Vector3.up * StepHeight, Vector3.down, out RaycastHit hit, reach,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                L.transform.position += Vector3.up * (hit.point.y - feet.y);
                L.Velocity.y = 0f;
                grounded = true;
                L.MarkGrounded();
            }

            // Walked out of the shadow you slipped into: it can be chosen again.
            if (here != null && new Vector2(feet.x - hereSpot.x, feet.z - hereSpot.z).magnitude > 4f) here = null;

            Smoke(dt);
            UpdateView(dt);

            // Feel the walls you are passing through.
            bool inside = L.BodyOverlapsWorld();
            if (inside && Time.frameCount % 5 == 0) Haptic(0.2f, 0.04f, false);
            if (inside != insideLast) Fx.SetTint(inside ? new Color(0.06f, 0f, 0.08f, 0.62f) : new Color(0.12f, 0.02f, 0.16f, 0.38f));
            insideLast = inside;
        }

        void Smoke(float dt)
        {
            smokeTimer -= dt;
            if (smokeTimer <= 0f)
            {
                smokeTimer = travelling ? 0.02f : 0.04f;
                Fx.Burst(L.Rig.BodyCenter + Random.insideUnitSphere * 0.4f, Info, travelling ? 3 : 2, 0.3f, false, 0.35f);
            }
        }

        // ---------------------------------------------------------------- paths

        /// <summary>
        /// Where your paths start. Headset on: the shadow of your real head (crouch, lean or step and it
        /// moves). Without a headset: the middle of your shadow.
        /// </summary>
        Vector3 OwnSpot => L.Rig.XRActive ? bodyShadow.Head : ShadowCasters.OwnShadowSpot(L.Rig.Feet, OwnHeight);

        ShadowPathView.BodyShadow bodyShadow;

        /// <summary>
        /// Your real shadow (headset on): the tracked head and controllers, with shoulders, hips and feet
        /// placed from them, each projected onto the ground along the sunlight.
        /// </summary>
        void TrackBodyShadow()
        {
            var rig = L.Rig;
            Vector3 feet = rig.Feet;
            Vector3 headPos = rig.Head.position;
            Vector3 right = Flat(rig.Head.right);
            if (right == Vector3.zero) right = Vector3.right;
            Vector3 up = Vector3.up;

            float tall = Mathf.Max(0.6f, headPos.y - feet.y);            // shorter when you crouch
            Vector3 neck = headPos - up * Mathf.Min(0.22f, tall * 0.13f);
            Vector3 pelvis = new Vector3(feet.x, feet.y + tall * 0.53f, feet.z);
            pelvis = Vector3.Lerp(pelvis, new Vector3(neck.x, pelvis.y, neck.z), 0.35f); // follows a lean a little
            Vector3 shoulderL = neck - right * 0.19f - up * 0.04f, shoulderR = neck + right * 0.19f - up * 0.04f;
            Vector3 hipL = pelvis - right * 0.1f, hipR = pelvis + right * 0.1f;
            Vector3 footL = feet - right * 0.12f, footR = feet + right * 0.12f;

            float g = feet.y;
            bodyShadow.Head = ShadowCasters.ProjectToGround(headPos, g);
            bodyShadow.Neck = ShadowCasters.ProjectToGround(neck, g);
            bodyShadow.Pelvis = ShadowCasters.ProjectToGround(pelvis, g);
            bodyShadow.ShoulderL = ShadowCasters.ProjectToGround(shoulderL, g);
            bodyShadow.ShoulderR = ShadowCasters.ProjectToGround(shoulderR, g);
            bodyShadow.HandL = ShadowCasters.ProjectToGround(rig.LeftHand.position, g);
            bodyShadow.HandR = ShadowCasters.ProjectToGround(rig.RightHand.position, g);
            bodyShadow.HipL = ShadowCasters.ProjectToGround(hipL, g);
            bodyShadow.HipR = ShadowCasters.ProjectToGround(hipR, g);
            bodyShadow.FootL = ShadowCasters.ProjectToGround(footL, g);
            bodyShadow.FootR = ShadowCasters.ProjectToGround(footR, g);
            bodyShadow.StaffTip = ShadowCasters.ProjectToGround(L.Staff.Tip.position, g);
            bodyShadow.Dir = ShadowCasters.ShadowDirection();
            bodyShadow.Stretch = ShadowCasters.Stretch();
        }

        /// <summary>
        /// Headset on: the path whose pool your shadow's hand (or staff tip) is touching, or -1.
        /// Reach out so that your shadow touches the pool you want.
        /// </summary>
        int TouchedByShadow()
        {
            if (!L.Rig.XRActive) return -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (!options[i].Alive) continue;
                Vector3 pool = pathPoints[i][pathCounts[i] - 1];
                float r = PoolRadius(options[i]);
                if (Near(bodyShadow.HandL, pool, r) || Near(bodyShadow.HandR, pool, r) || Near(bodyShadow.StaffTip, pool, r)) return i;
            }
            return -1;
        }

        static bool Near(Vector3 a, Vector3 b, float r) => new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude < r * r;

        static float PoolRadius(ShadowCasters.Caster c) => Mathf.Clamp(c.Radius * 0.8f + 0.5f, 0.8f, 2.5f);

        /// <summary>Finds the closest shadows and lays a path from your shadow to each.</summary>
        void RefreshPaths()
        {
            Vector3 from = OwnSpot;
            ShadowCasters.Nearest(from, Mathf.Min(PathCount, ShadowPathView.MaxPaths), MaxPathLength * Boost, here, options);
            for (int i = 0; i < options.Count; i++)
                pathCounts[i] = LayPath(from, ShadowCasters.ShadowSpot(options[i]), ref pathPoints[i]);
        }

        /// <summary>Ground points from a to b, every <see cref="PathStep"/> metres.</summary>
        static int LayPath(Vector3 a, Vector3 b, ref Vector3[] pts)
        {
            float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
            float step = Mathf.Max(PathStep, len / 200f);   // long moonlit paths: fewer, wider samples
            int n = Mathf.Clamp(Mathf.CeilToInt(len / step) + 1, 2, 256);
            if (pts.Length < n) pts = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, k / (float)(n - 1));
                p.y = ShadowCasters.GroundY(p, Mathf.Lerp(a.y, b.y, k / (float)(n - 1)));
                pts[k] = p;
            }
            return n;
        }

        /// <summary>The path closest to where the staff points (desktop: where you look).</summary>
        void Choose()
        {
            int was = chosen;
            chosen = TouchedByShadow(); // headset on: your shadow's hand or staff on a pool chooses it
            if (chosen >= 0)
            {
                if (chosen != was) Haptic(0.3f, 0.05f);
                return;
            }
            Vector3 aim = Flat(L.AimDir);
            if (aim == Vector3.zero) aim = Flat(L.Rig.Head.forward);
            Vector3 from = L.Rig.Feet;
            float best = 0.2f;   // roughly in front of you
            for (int i = 0; i < options.Count; i++)
            {
                if (!options[i].Alive) continue;
                Vector3 end = pathPoints[i][pathCounts[i] - 1];
                float score = Vector3.Dot(aim, Flat(end - from));
                if (score > best) { best = score; chosen = i; }
            }
            if (chosen != was && chosen >= 0) Haptic(0.15f, 0.03f);
        }

        void StartTravel(int i)
        {
            // From your feet into your shadow, then along the path.
            Vector3 feet = L.Rig.Feet;
            int n = pathCounts[i];
            if (travel.Length < n + 1) travel = new Vector3[n + 1];
            travel[0] = feet;
            for (int k = 0; k < n; k++) travel[k + 1] = pathPoints[i][k];
            travelCount = n + 1;
            travelLength = 0f;
            for (int k = 1; k < travelCount; k++) travelLength += Vector3.Distance(travel[k - 1], travel[k]);
            travelAlong = 0f;
            travelTarget = options[i];
            travelling = true;
            L.Velocity = Vector3.zero;

            Fx.SetTint(new Color(0.05f, 0f, 0.07f, 0.6f));
            Fx.Burst(feet + Vector3.up * 0.3f, Info, 60, 2f, true, 0.3f);
            L.Staff.Pulse();
            Haptic(0.5f, 0.1f);
            Haptic(0.3f, 0.1f, false);
        }

        void Travel(float dt)
        {
            // Ease in and out: quick in the middle, gentle at both ends.
            float remaining = travelLength - travelAlong;
            float boost = Boost, ease = 3f * Mathf.Sqrt(boost);
            float speed = TravelSpeed * boost * Mathf.Clamp(Mathf.Min(travelAlong + 1.5f, remaining + 0.8f) / ease, 0.25f, 1f);
            travelAlong = Mathf.Min(travelAlong + speed * dt, travelLength);

            Vector3 target = PointOnTravel(travelAlong);
            Vector3 feet = L.Rig.Feet;
            if ((target - feet).sqrMagnitude > 225f) { EndTravel(arrived: false); return; } // wrapped away: stop
            L.Velocity = (target - feet) / Mathf.Max(dt, 1e-4f);
            L.Displace(target - feet);
            L.MarkGrounded();
            grounded = true;

            Smoke(dt);
            if (Time.frameCount % 6 == 0) Haptic(0.12f, 0.05f);
            if (travelAlong >= travelLength - 1e-3f) EndTravel(arrived: true);
        }

        Vector3 PointOnTravel(float along)
        {
            for (int k = 1; k < travelCount; k++)
            {
                float seg = Vector3.Distance(travel[k - 1], travel[k]);
                if (along <= seg || k == travelCount - 1)
                    return Vector3.Lerp(travel[k - 1], travel[k], seg > 1e-4f ? Mathf.Clamp01(along / seg) : 1f);
                along -= seg;
            }
            return travel[travelCount - 1];
        }

        void EndTravel(bool arrived)
        {
            travelling = false;
            L.Velocity = Vector3.zero;
            Fx.SetTint(new Color(0.12f, 0.02f, 0.16f, 0.38f));
            if (arrived)
            {
                here = travelTarget;
                hereSpot = L.Rig.Feet;
                Fx.Burst(L.Rig.Feet + Vector3.up * 0.3f, Info, 60, 2f, true, 0.3f);
                Haptic(0.4f, 0.08f);
            }
            travelTarget = null;
            refreshTimer = 0f; // the next shadows, from here
        }

        // ---------------------------------------------------------------- moon teleport

        bool moonAiming;
        Vector3 moonTarget;

        /// <summary>
        /// Under the moon: hold Shift (B on Quest) to aim - a ring of darkness marks the spot the staff
        /// points at (desktop: where you look), as far as <see cref="MoonTeleportRange"/> - and press Space
        /// (A) to be there at once. By day Shift + Space does nothing (a dull buzz). Returns true on a teleport.
        /// </summary>
        bool MoonTeleport()
        {
            var input = L.Input;
            bool aimingNow = AllowAdvanced && input.ModifierHeld && !L.Wheel.IsOpen;
            bool moon = SunCycle.MoonUp || ForceMoon;
            moonAiming = aimingNow && moon && FindMoonTarget(out moonTarget);
            if (!aimingNow || !input.JumpPressed) return false;

            if (!moon)
            {
                Haptic(0.3f, 0.05f);
                Fx.Flash(new Color(0.2f, 0f, 0.25f), 0.15f);
                return false;
            }
            if (!moonAiming) return false; // pointing at the sky

            Vector3 from = L.Rig.Feet;
            Fx.Burst(from + Vector3.up * 0.8f, Info, 80, 2.5f, false, 0.35f);
            Fx.Streak(from + Vector3.up, moonTarget + Vector3.up, Info, 50, 0.3f);
            L.Teleport(moonTarget);
            L.Velocity = Vector3.zero;
            L.MarkGrounded();
            grounded = true;
            here = null;
            refreshTimer = 0f;
            moonAiming = false;
            Fx.Burst(moonTarget + Vector3.up * 0.8f, Info, 100, 3f, true, 0.35f);
            Fx.Flash(new Color(0.15f, 0.05f, 0.3f), 0.5f);
            L.Staff.Pulse();
            Haptic(0.9f, 0.2f);
            Haptic(0.9f, 0.2f, false);
            return true;
        }

        /// <summary>The ground where the staff points (in front of a wall or tree if it points at one).</summary>
        bool FindMoonTarget(out Vector3 target)
        {
            target = default;
            Vector3 dir = L.AimDir;
            if (!Physics.Raycast(L.AimOrigin, dir, out RaycastHit hit, MoonTeleportRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.normal.y > 0.5f) { target = hit.point; return true; }
            // A wall or a trunk: the ground just in front of it.
            Vector3 p = hit.point - Flat(dir) * 0.6f + Vector3.up * 0.5f;
            if (Physics.Raycast(p, Vector3.down, out RaycastHit ground, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                target = ground.point;
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- view

        void UpdateView(float dt)
        {
            bool show = (grounded || travelling) && !L.Wheel.IsOpen;
            viewAlpha = Mathf.MoveTowards(viewAlpha, show ? 1f : 0f, dt * 3f);

            Vector3 feet = L.Rig.Feet;
            Vector3 dir = ShadowCasters.ShadowDirection();
            if (L.Rig.XRActive)
            {
                TrackBodyShadow(); // after this frame's movement
                view.SetBody(bodyShadow, viewAlpha);
            }
            else view.SetSelf(feet, dir, Mathf.Max(1f, ShadowCasters.ShadowLength(OwnHeight)), viewAlpha);

            view.SetMarker(moonAiming && !travelling, moonTarget);

            for (int i = 0; i < ShadowPathView.MaxPaths; i++)
            {
                bool has = i < options.Count && options[i].Alive && viewAlpha > 0.01f && !travelling;
                if (travelling && i < options.Count && options[i] == travelTarget) has = true; // keep the one you travel on
                float pool = i < options.Count ? PoolRadius(options[i]) : 1f;
                view.SetPath(i, has ? pathPoints[i] : null, has ? pathCounts[i] : 0, pool, i == chosen, viewAlpha);
            }
        }
    }
}
