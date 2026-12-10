using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// V (right stick click): ride the spell's 3D shape (sphere, capsule, tube, disc, cube) or its BLAST shape,
    /// every element of the spell merged into it, each with a job (<see cref="ShapeElements"/>):
    ///   1st element = the SURFACE (speed, weight and a feel of its own the whole ride),
    ///   Z / X mid-ride = the 2nd / 3rd element's ABILITY (a two-element spell: X is the 1st's),
    ///   letting go of V = the 4th element's FINISHER (a two-element spell: the 2nd's).
    /// The shape itself (<see cref="VehicleRide"/> / <see cref="BlastRide"/>) still does the moving.
    /// </summary>
    public class ShapeRideSpecial : ComboSpecial
    {
        const float AbilityCooldown = 1f;
        const float MaxAfterSeconds = 4f;

        readonly ElementLocomotion ride;
        bool started, released;
        float afterTime;                 // since letting go
        float afterGravity = 1f;         // the finisher's glide (Water, Air)
        float zCooldown, xCooldown, fxTimer, airTime, slideBoost;
        bool slamming, wasGrounded = true;
        Vector3 lastHv;

        MagicElement surface, abilityZ, abilityX, finisher, mark;

        public ShapeRideSpecial(ElementLocomotion ride) { this.ride = ride; }

        static ElementInfo E(MagicElement e) => ElementDatabase.Get(e);

        protected override void OnBegin()
        {
            surface = ShapeElements.Surface(Spell);
            mark = ShapeElements.MarkElement(Spell);
            abilityZ = ShapeElements.AbilityZ(Spell);
            abilityX = ShapeElements.AbilityX(Spell);
            finisher = ShapeElements.Finisher(Spell);

            ride.UseInfo(Spell.ShapeInfo());
            ride.AllowAdvanced = false;
            L.SetSpecialMods(Spell.SpecialModifiersFor(Spell.A));
            ride.Enter();
            int n = Spell.IsQuad ? 4 : 2;
            for (int i = 0; i < n; i++)
                Fx.Burst(L.Rig.BodyCenter, E(Spell.ElementAt(i)), 18, 2.5f, true, 0.1f);
            Haptic(0.5f, 0.1f);
            lastHv = Flat(L.Velocity);
        }

        public override bool Tick(float dt)
        {
            zCooldown -= dt;
            xCooldown -= dt;
            if (!released)
            {
                ride.Tick(dt);
                if (ride.AdvancedBusy) started = true;
                if (started)
                {
                    Surface(dt);
                    int slot = L.Input.SlotPressed;
                    if (slot == 1 && zCooldown <= 0f) { Ability(abilityZ); zCooldown = AbilityCooldown; }
                    else if (slot == 2 && xCooldown <= 0f) { Ability(abilityX); xCooldown = AbilityCooldown; }
                }
                if (started && !L.ShapeHeld)
                {
                    released = true;
                    EndTrails();
                    Finisher();
                    return true;
                }
                // A tap too short to start the ride is over at once.
                return L.ShapeHeld || ride.AdvancedBusy || Age < 0.15f;
            }

            afterTime += dt;
            if (ride.AdvancedBusy) ride.Tick(dt);   // a blast glide or a tube still carrying you
            else AfterFlight(dt);
            return ride.AdvancedBusy || (!L.Grounded && afterTime < MaxAfterSeconds) || afterTime < 0.1f;
        }

        public override void End()
        {
            EndTrails();
            ride.Exit();
            ride.UseInfo(null);
        }

        public override void OnControllerHit(ControllerColliderHit hit)
        {
            if (!released) ride.OnControllerHit(hit);
        }

        // ================================================================== surface (1st element), every frame

        void Surface(float dt)
        {
            Vector3 hv = Flat(L.Velocity);
            bool grounded = L.Grounded;
            var info = E(surface);
            slideBoost -= dt;

            switch (surface)
            {
                case MagicElement.Water:
                {
                    // Slides: a new direction only takes slowly, and it never slows the shape down.
                    float k = 1f - Mathf.Exp(-(slideBoost > 0f ? 2f : 4f) * dt);
                    Vector3 v = Vector3.Lerp(lastHv, hv, k);
                    if (v.sqrMagnitude > 0.0001f && v.magnitude < hv.magnitude) v = v.normalized * hv.magnitude;
                    SetFlat(v);
                    break;
                }
                case MagicElement.Electricity:
                {
                    // Snaps up to speed: any gain in speed is half again as big.
                    float gain = hv.magnitude - lastHv.magnitude;
                    if (gain > 0f && hv.sqrMagnitude > 0.01f) SetFlat(hv + hv.normalized * gain * 0.5f);
                    break;
                }
                case MagicElement.Nature:
                {
                    // Climbs walls on vines: a wall right ahead lifts you up it.
                    Vector3 dir = hv.sqrMagnitude > 1f ? hv.normalized : Flat(L.Rig.Head.forward).normalized;
                    float reach = L.Controller.radius + 0.6f + 1.3f * (Spell.Sketch != null ? Spell.Sketch.VehicleScale : 1f);
                    if (dir != Vector3.zero && Physics.Raycast(L.Rig.BodyCenter, dir, out RaycastHit hit, reach,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && !hit.collider.transform.IsChildOf(L.transform) && Mathf.Abs(hit.normal.y) < 0.5f)
                    {
                        L.Velocity.y = Mathf.Max(L.Velocity.y, 6f);
                        Trail(hit.point, info, 3);
                    }
                    break;
                }
                case MagicElement.Earth:
                {
                    // Heavy: lands with a slam (bigger after a ground slam).
                    if (!grounded) airTime += dt;
                    if (grounded && !wasGrounded && (airTime > 0.5f || slamming))
                    {
                        Fx.Burst(L.Rig.Feet, info, slamming ? 60 : 30, slamming ? 7f : 4f, true, 0.14f);
                        Haptic(slamming ? 0.9f : 0.5f, 0.15f);
                        if (slamming)
                        {
                            // A ground slam digs a small crater and throws the plants around it (like Earth's meteor).
                            MeteorCrater.Dig(L.Rig.Feet, 0.6f, 2.4f, out _);
                            MeteorCrater.Scatter(L.Rig.Feet, 2.4f, 0.6f, L.Controller);
                        }
                        slamming = false;
                    }
                    if (grounded) airTime = 0f;
                    break;
                }
            }
            if (surface == MagicElement.Fire || surface == MagicElement.Light || surface == MagicElement.Darkness || surface == MagicElement.Air
                || surface == MagicElement.Electricity)
            {
                fxTimer -= dt;
                if (fxTimer <= 0f && hv.magnitude > 2f)
                {
                    fxTimer = 0.06f;
                    Trail(L.Rig.Feet + Vector3.up * 0.15f, info, 3);
                }
            }
            wasGrounded = grounded;
            lastHv = Flat(L.Velocity);
            WorldMark();
        }

        // ================================================================== the mark on the world

        // Metres between two marks, by element (Water's river and Light's chrome trail space their own points).
        static float MarkSpacing(MagicElement e)
        {
            switch (e)
            {
                case MagicElement.Fire: return 1.2f;
                case MagicElement.Electricity: return 2.5f;
                case MagicElement.Nature: return 2.5f;
                case MagicElement.Earth: return 5f;
                case MagicElement.Air: return 1.6f;
                case MagicElement.Darkness: return 1.5f;
                default: return 0.6f;
            }
        }

        const float MarkMaxHeight = 3f;   // ground marks only while the shape is this close to the ground
        Vector3 lastMarkAt;
        bool hasMark;
        float roseSide = 1f;
        WaterRiver river;
        ChromeTrail chrome;

        /// <summary>
        /// While riding, ONE element of the spell changes the world behind you: the highest of them in
        /// <see cref="ShapeElements.MarkOrder"/> (Fire, Earth, Water, Nature, Electricity, Light, Air, Darkness).
        /// Fire scorches, Earth raises stone pillars, Water lays a river, Nature grows rose bushes, Electricity leaves
        /// charred strike marks, Light a chrome trail, Air a trail of clouds (in the air too), Darkness shadow spikes.
        /// </summary>
        void WorldMark()
        {
            Vector3 feet = L.Rig.Feet;
            Vector3 dir = Forward();

            if (mark == MagicElement.Air)
            {
                // Clouds behind you wherever you are, on the ground or in the sky.
                Vector3 at = L.Rig.BodyCenter - dir * 1.5f;
                if (hasMark && (at - lastMarkAt).sqrMagnitude > 40f * 40f) hasMark = false;
                if (hasMark && (at - lastMarkAt).sqrMagnitude < MarkSpacing(mark) * MarkSpacing(mark)) return;
                hasMark = true;
                lastMarkAt = at;
                CloudPuff.Create(at, 0.9f + Random.Range(0f, 0.5f));
                return;
            }

            bool near = Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out RaycastHit g, MarkMaxHeight + 0.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !g.collider.transform.IsChildOf(L.transform);
            if (!near)
            {
                EndTrails();
                hasMark = false;
                return;
            }
            Vector3 p = g.point;

            if (mark == MagicElement.Water)
            {
                if (river == null) river = WaterRiver.Begin(Fx, p);
                else if (!river.Extend(p)) { river.Finish(); river = WaterRiver.Begin(Fx, p); }
                return;
            }
            if (mark == MagicElement.Light)
            {
                if (chrome == null || !chrome.Extend(p, g.normal)) chrome = ChromeTrail.Begin(p, g.normal);
                return;
            }

            // Not across a world wrap (a jump of many metres in one frame).
            if (hasMark && (p - lastMarkAt).sqrMagnitude > 40f * 40f) hasMark = false;
            if (hasMark && (p - lastMarkAt).sqrMagnitude < MarkSpacing(mark) * MarkSpacing(mark)) return;
            hasMark = true;
            lastMarkAt = p;

            switch (mark)
            {
                case MagicElement.Fire:
                    BurnTrail.Get(Fx, L.Rig.Head).Scorch(p, g.normal, 2.2f);
                    break;
                case MagicElement.Electricity:
                    BurnTrail.Get(Fx, L.Rig.Head).Scorch(p + Vector3.Cross(Vector3.up, dir) * Random.Range(-1f, 1f), g.normal, 0.9f);
                    break;
                case MagicElement.Nature:
                    // Rose bushes behind you, to one side then the other, so a hedge lines your path.
                    roseSide = -roseSide;
                    Vector3 roseAt = p - dir * 1.5f + Vector3.Cross(Vector3.up, dir) * roseSide * Random.Range(0.9f, 1.6f);
                    RoseBush.Create(roseAt, Random.Range(0.9f, 1.4f));
                    break;
                case MagicElement.Earth:
                    StonePillar.Spawn(p - dir * 3f, Random.Range(1f, 1.8f), 0.15f, 3f);
                    break;
                case MagicElement.Darkness:
                    // A cluster of spikes erupting just behind you.
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    int n = Random.Range(2, 4);
                    for (int i = 0; i < n; i++)
                        ShadowSpike.Create(p - dir * Random.Range(1.5f, 2.5f) + side * Random.Range(-1.2f, 1.2f), g.normal, Random.Range(0.8f, 1.9f));
                    break;
            }
        }

        void EndTrails()
        {
            EndRiver();
            if (chrome != null) chrome.Finish();
            chrome = null;
        }

        void EndRiver()
        {
            if (river != null) river.Finish();
            river = null;
        }

        // ================================================================== Z / X: an element's ability

        void Ability(MagicElement e)
        {
            var info = E(e);
            Vector3 fwd = Forward();
            switch (e)
            {
                case MagicElement.Fire:
                    L.Velocity += fwd * 14f + Vector3.up * 2f;
                    break;
                case MagicElement.Water:
                    L.Velocity += fwd * 9f;
                    slideBoost = 1.5f;
                    break;
                case MagicElement.Air:
                    L.Velocity.y = Mathf.Max(L.Velocity.y, 11f);
                    break;
                case MagicElement.Earth:
                    if (L.Grounded) L.Velocity.y = Mathf.Max(L.Velocity.y, 7f);
                    else { L.Velocity.y = -28f; slamming = true; }
                    break;
                case MagicElement.Light:
                    L.Velocity += fwd * 22f;
                    break;
                case MagicElement.Electricity:
                    Blink(fwd, 7f, info);
                    break;
                case MagicElement.Nature:
                    if (Physics.Raycast(L.Rig.Head.position, L.Rig.Head.forward, out RaycastHit hit, 30f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(L.transform))
                    {
                        Vector3 to = (hit.point - L.Rig.BodyCenter).normalized;
                        L.Velocity = to * 18f + Vector3.up * 4f;
                        Fx.Streak(L.Rig.BodyCenter, hit.point, info, 30, 0.05f);
                    }
                    else Fx.Burst(L.AimOrigin, info, 10, 1f); // nothing to grab
                    break;
                case MagicElement.Darkness:
                {
                    Vector3 side = Vector3.Cross(Vector3.up, fwd) * (L.Input.Move.x < -0.2f ? -1f : 1f);
                    Blink(side, 4f, info);
                    break;
                }
            }
            Fx.Burst(L.Rig.BodyCenter, info, 30, 4f, true, 0.12f);
            L.Staff.Pulse(0.5f);
            Haptic(0.6f, 0.1f);
        }

        // ================================================================== letting go: the finisher

        void Finisher()
        {
            var info = E(finisher);
            Vector3 fwd = Forward();
            Vector3 feet = L.Rig.Feet;
            switch (finisher)
            {
                case MagicElement.Fire:
                    L.Velocity.y = Mathf.Max(L.Velocity.y, 15f);
                    Fx.Burst(feet, info, 80, 8f, false, 0.16f);
                    break;
                case MagicElement.Water:
                    afterGravity = 0.35f; // glide on the wave
                    Fx.Burst(feet, info, 60, 4f, true, 0.14f);
                    break;
                case MagicElement.Air:
                    L.Velocity.y = Mathf.Max(L.Velocity.y, 18f);
                    afterGravity = 0.4f;
                    break;
                case MagicElement.Earth:
                {
                    // A stone pillar from the ground (or 4 m below you) up to 3 m above your feet; you stand on top.
                    float ground = Physics.Raycast(feet + Vector3.up * 0.2f, Vector3.down, out RaycastHit g, 60f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !g.collider.transform.IsChildOf(L.transform)
                        ? g.point.y : feet.y - 4f;
                    float top = feet.y + 3f;
                    TempBlock.Create(new Vector3(feet.x, ground - 0.5f, feet.z), new Vector3(1.8f, top - ground + 0.5f, 1.8f), info.Color, 6f);
                    L.Teleport(new Vector3(feet.x, top + 0.05f, feet.z));
                    L.Velocity = Vector3.zero;
                    break;
                }
                case MagicElement.Nature:
                    LilyPad.Create(feet - Vector3.up * 0.02f, 1.7f); // a giant lily pad to stand on (3.4 m across)
                    L.Velocity = new Vector3(L.Velocity.x * 0.3f, 0f, L.Velocity.z * 0.3f);
                    break;
                case MagicElement.Light:
                    L.Velocity += fwd * 25f + Vector3.up * 5f;
                    break;
                case MagicElement.Electricity:
                    if (Physics.Raycast(L.Rig.Head.position, L.Rig.Head.forward, out RaycastHit hit, 45f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(L.transform))
                    {
                        Vector3 to = hit.point + hit.normal * 0.6f + Vector3.up * 0.2f;
                        Fx.Streak(L.Rig.BodyCenter, to, info, 50, 0.3f);
                        L.Teleport(to);
                    }
                    else Blink(fwd, 10f, info);
                    break;
                case MagicElement.Darkness:
                    Blink(fwd, 12f, info);
                    break;
            }
            Fx.Burst(L.Rig.BodyCenter, info, 40, 5f, true, 0.14f);
            L.Staff.Pulse(0.8f);
            Haptic(0.8f, 0.15f);
        }

        /// <summary>After the finisher, once the shape no longer carries you: fly on, steering a little, until you land.</summary>
        void AfterFlight(float dt)
        {
            Vector3 hv = Flat(L.Velocity);
            Vector3 want = L.MoveDirFlat() * Mathf.Max(hv.magnitude, 6f);
            if (want.sqrMagnitude > 0.01f) hv = Vector3.MoveTowards(hv, want, 4f * dt);
            if (L.Grounded) hv = Vector3.MoveTowards(hv, Vector3.zero, 20f * dt);
            SetFlat(hv);
            L.ApplyGravity(E(ShapeElements.GravityFrom(Spell)).GravityScale * afterGravity, dt);
            L.Integrate(dt);
        }

        // ================================================================== helpers

        Vector3 Forward()
        {
            Vector3 hv = Flat(L.Velocity);
            if (hv.sqrMagnitude > 1f) return hv.normalized;
            Vector3 look = Flat(L.Rig.Head.forward);
            return look != Vector3.zero ? look.normalized : Vector3.forward;
        }

        /// <summary>Jump up to <paramref name="distance"/> along dir, stopping short of walls.</summary>
        void Blink(Vector3 dir, float distance, ElementInfo info)
        {
            if (dir == Vector3.zero) return;
            Vector3 from = L.Rig.BodyCenter;
            float d = distance;
            if (Physics.SphereCast(from, 0.3f, dir, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(L.transform))
                d = hit.distance - 0.5f;
            if (d < 0.5f) return;
            Fx.Streak(from, from + dir * d, info, 25, 0.15f);
            L.Teleport(L.Rig.Feet + dir * d + Vector3.up * 0.05f);
        }

        void Trail(Vector3 at, ElementInfo info, int count) => Fx.Burst(at, info, count, 1.2f, false, 0.08f);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void SetFlat(Vector3 hv)
        {
            L.Velocity.x = hv.x;
            L.Velocity.z = hv.z;
        }
    }
}
