using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// EARTH - Stone Leap.
    /// Slow, heavy and perfectly steady: no sliding, strong gravity, footsteps you can feel.
    /// Hold the trigger to gather the earth (rumble grows). Every second you hold it adds pillars:
    /// 1 s = 1 pillar, 2 s = 3, 3 s = 5 ... up to 30 s = 59 pillars. Holding an arrow key or Space
    /// (A on Quest) while charging makes the charge run BoostMultiplier times faster. On release a pillar
    /// bursts up under your feet and launches you up to the height of the row; then you ride along the
    /// tops of the row in the direction you look, while each next pillar erupts just ahead of you. You
    /// ride at the speed the pillars were charged at (2 pillars per second, times BoostMultiplier while
    /// a boost key is held), and drop off the far end with some forward momentum.
    /// Landing shakes the ground.
    /// Earth is unstoppable: whatever you bump into (walls, trees, rocks, props) is smashed.
    /// The floor under your feet, terrain and very large objects (islands) are spared so you never
    /// smash the ground away from under yourself.
    /// </summary>
    public class StoneLeap : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Earth;

        /// <summary>Objects bigger than this (metres, largest bounds axis) are too big to smash.</summary>
        public static float MaxSmashSize = 80f;
        /// <summary>Contacts whose normal points up more than this are the floor and are never smashed.</summary>
        const float FloorNormalY = 0.7f;

        /// <summary>Holding longer than this adds no more pillars.</summary>
        public const float MaxChargeSeconds = 30f;
        /// <summary>Hold time for a full-power launch (the jump itself does not grow past this).</summary>
        const float FullLaunchSeconds = 1.1f;
        /// <summary>
        /// Charge speed while a boost key is held during the charge (arrows / Space, A on Quest):
        /// at 5x, a "second" of charge (two more pillars) takes 0.2 s and the full 30 s takes 6 s.
        /// Also sets the ride speed along the row while a boost key is held.
        /// </summary>
        public static float BoostMultiplier = 50f;

        // Row layout: pillars in one straight line along the look direction (your forward / z axis).
        const float FirstPillarDistance = 3f;
        const float PillarSpacing = 1.3f;          // centre to centre along the row
        const float EruptStagger = 0.025f;         // seconds between pillars, so they ripple away from you
        const float LaunchPillarStandSeconds = 1.2f;
        /// <summary>Forward speed you keep when you leave the end of the row (the ride itself can be much faster).</summary>
        const float MaxDismountSpeed = 8f;

        // Ride along the row after release.
        readonly System.Collections.Generic.List<Vector3> rowGround = new System.Collections.Generic.List<Vector3>(); // NaN x = no ground
        readonly System.Collections.Generic.List<float> rowTop = new System.Collections.Generic.List<float>();       // feet height on top
        Vector3 rowFwd, rowStart;
        float rowHeight, rideDistance, rideStartY, stuckTimer;
        int nextErupt;
        bool rising, riding;

        float chargeTime;
        int chargeSeconds;
        bool charging;
        float rumbleTimer;
        float stepDistance;
        bool wasGrounded = true;
        float fallSpeed;

        // Craters: with Earth, every fall of at least MinCraterFall (off a cliff, off the end of the pillar
        // row, a jump) digs a crater where you land (MeteorCrater: depth 5 % of the fall) and blows the
        // plants and trees around it apart. Meteor: in the air, hold Shift + Space (B + A on Quest) to
        // plunge faster. A meteor dive, or any fall of MinMeteorFall or more, also buries you in the crater
        // floor for a moment.
        /// <summary>Gravity multiplier while plunging.</summary>
        public static float MeteorGravity = 3f;
        /// <summary>Shortest fall (m, from the highest point since you left the ground) that digs a crater.</summary>
        public static float MinCraterFall = 1.5f;
        /// <summary>Falls at least this high (m) bury you in the crater floor even without a meteor dive.</summary>
        public static float MinMeteorFall = 6f;
        /// <summary>How long you stay buried in the crater floor after the impact.</summary>
        public static float BurySeconds = 0.2f;
        /// <summary>How deep under the crater floor you are buried (m).</summary>
        public static float BuryDepth = 0.6f;
        bool meteor;
        float airPeak, buryTimer;
        Vector3 buryFloor;

        public override bool CanExit => buryTimer <= 0f;
        public override bool AdvancedStart => !L.Grounded && L.Input.ModifierHeld && L.Input.JumpHeld && !L.Wheel.IsOpen;
        public override bool AdvancedBusy => meteor || buryTimer > 0f;

        protected override void OnSetup()
        {
            // Warm up the pillar shapes and materials so the first eruption does not hitch.
            for (int i = 0; i < RockPillar.VariantCount; i++) RockPillar.GetMesh(i);
            _ = RockPillar.Materials;
        }

        public override void Enter()
        {
            chargeTime = 0f; chargeSeconds = 0; charging = false; rising = riding = false;
            meteor = false; buryTimer = 0f; airPeak = L.Rig.Feet.y;
        }

        public override void Exit()
        {
            charging = false; rising = riding = false; L.Input.BoostKeysMode = false;
            meteor = false;
            if (buryTimer > 0f) Unbury();
        }

        /// <summary>Pillars for a hold of this many seconds: 1 s = 1, 2 s = 3, 3 s = 5 ... (capped at 30 s).</summary>
        public static int PillarCount(float holdSeconds)
        {
            int seconds = Mathf.Clamp(Mathf.CeilToInt(holdSeconds), 1, (int)MaxChargeSeconds);
            return 2 * seconds - 1;
        }

        public override void Tick(float dt)
        {
            // After a release you are launched onto the pillar row and carried along it.
            if (rising || riding)
            {
                RideTick(dt);
                fallSpeed = 0f;
                airPeak = L.Rig.Feet.y; // a fall off the end of the row counts from up here
                wasGrounded = L.Grounded;
                return;
            }

            if (buryTimer > 0f) { BuryTick(dt); return; }

            // Meteor: the highest point since leaving the ground, and Shift + Space held in the air.
            float feetY = L.Rig.Feet.y;
            if (L.Grounded) { airPeak = feetY; meteor = false; }
            else
            {
                airPeak = Mathf.Max(airPeak, feetY);
                if (AllowAdvanced && !meteor && !charging && L.Input.ModifierHeld && L.Input.JumpHeld)
                {
                    meteor = true;
                    Fx.Burst(L.Rig.BodyCenter, Info, 40, 3f, true, 0.12f);
                    Haptic(0.8f, 0.12f);
                    Haptic(0.8f, 0.12f, false);
                }
            }
            if (meteor && Time.frameCount % 2 == 0)
                Fx.Streak(L.Rig.Feet + Random.insideUnitSphere * 0.5f, L.Rig.Feet + Vector3.up * 2.5f + Random.insideUnitSphere * 0.5f, Info, 3, 0.15f);

            // Heavy, immediate, no drift.
            L.Steer(3f, L.Grounded ? 20f : 2f, dt);
            L.ApplyGravity(Info.GravityScale * (meteor ? MeteorGravity : 1f), dt, meteor ? -60f : -30f);
            L.TryJump(4.5f);

            if (L.CastPressed && L.Grounded)
            {
                charging = true;
                chargeTime = 0f;
                chargeSeconds = 0;
            }
            if (charging)
            {
                // Boost keys make the charge run much faster (more pillars sooner).
                bool boosting = L.Input.BoostHeld;
                chargeTime = Mathf.Min(chargeTime + dt * (boosting ? BoostMultiplier : 1f), MaxChargeSeconds);
                if (boosting && chargeTime < MaxChargeSeconds && Time.frameCount % 3 == 0)
                    Fx.Streak(L.Rig.Feet + Random.insideUnitSphere * 0.6f, L.Rig.Feet + Vector3.up * 0.8f, Info, 2, 0.05f);
                float power = Mathf.Clamp01(chargeTime / FullLaunchSeconds);

                // A strong thump each time a new second starts = two more pillars (one on each side).
                int seconds = Mathf.Min(Mathf.CeilToInt(chargeTime), (int)MaxChargeSeconds);
                if (seconds > chargeSeconds)
                {
                    chargeSeconds = seconds;
                    bool max = seconds >= (int)MaxChargeSeconds;
                    Fx.Burst(L.Rig.Feet + Vector3.up * 0.1f, Info, max ? 60 : 20, max ? 3f : 1.6f, true, 0.09f);
                    Haptic(max ? 1f : 0.7f, 0.08f);
                    Haptic(max ? 1f : 0.7f, 0.08f, false);
                }

                rumbleTimer -= dt;
                if (rumbleTimer <= 0f)
                {
                    rumbleTimer = 0.09f;
                    Haptic(0.15f + 0.45f * power, 0.09f);
                    Haptic(0.1f + 0.3f * power, 0.09f, false);
                    Fx.Burst(L.Rig.Feet + Random.insideUnitSphere * 0.3f, Info, 2, 0.6f + power, true, 0.07f);
                }
                // While charging, arrows / Space only boost (no walking on arrows, no jump).
                L.Input.BoostKeysMode = true;

                if (!L.CastHeld)
                {
                    L.Input.BoostKeysMode = false;
                    if (chargeTime > 0.12f) Erupt();
                    charging = false;
                    chargeTime = 0f;
                    chargeSeconds = 0;
                }
            }

            fallSpeed = Mathf.Min(fallSpeed, L.Velocity.y);
            L.Integrate(dt);

            // Footsteps.
            if (L.Grounded)
            {
                stepDistance += new Vector3(L.Velocity.x, 0f, L.Velocity.z).magnitude * dt;
                if (stepDistance > 0.75f)
                {
                    stepDistance = 0f;
                    Haptic(0.25f, 0.04f, false);
                    Haptic(0.25f, 0.04f);
                }
            }

            // Landing impact.
            if (L.Grounded && !wasGrounded)
            {
                float fell = airPeak - L.Rig.Feet.y;
                bool dive = meteor;
                meteor = false;
                if (fell >= MinCraterFall)
                {
                    fallSpeed = 0f;
                    wasGrounded = true;
                    airPeak = L.Rig.Feet.y;
                    MeteorImpact(fell, dive || fell >= MinMeteorFall);
                    return;
                }
                if (fallSpeed < -5f)
                {
                    float k = Mathf.InverseLerp(5f, 16f, -fallSpeed);
                    Fx.Burst(L.Rig.Feet + Vector3.up * 0.1f, Info, (int)(30 + 60 * k), 2f + 4f * k, true, 0.12f);
                    Haptic(0.5f + 0.5f * k, 0.2f);
                    Haptic(0.5f + 0.5f * k, 0.2f, false);
                }
                fallSpeed = 0f;
            }
            if (L.Grounded) fallSpeed = 0f;
            wasGrounded = L.Grounded;
        }

        /// <summary>
        /// Landing after a fall: a crater 5 % as deep as the fall (MeteorCrater.DepthPerHeight), the plants
        /// and trees around it torn apart and thrown (further for bigger falls), and, if
        /// <paramref name="bury"/>, you sunk into the crater floor for a moment.
        /// No crater when you land on something above the terrain (a pillar, a rock): only the blast.
        /// </summary>
        void MeteorImpact(float fell, bool bury)
        {
            Vector3 feet = L.Rig.Feet;
            float depth = fell * MeteorCrater.DepthPerHeight;
            float radius = Mathf.Max(MeteorCrater.MinRadius, depth * MeteorCrater.RadiusPerDepth);
            bool dug = MeteorCrater.Dig(feet, depth, radius, out float floorY);
            MeteorCrater.Scatter(feet, radius, Mathf.Clamp(fell / 30f, 0.3f, 2.5f), L.Controller);

            float big = Mathf.InverseLerp(MinCraterFall, 40f, fell);
            Fx.Burst(feet + Vector3.up * 0.3f, Info, (int)Mathf.Lerp(40f, 160f, big), 3f + radius * 0.4f + 3f * big, true, 0.12f + 0.08f * big);
            Fx.Burst(feet + Vector3.up * 0.5f, Info, (int)Mathf.Lerp(20f, 90f, big), 2f + 3f * big, false, 0.25f);
            if (fell >= MinMeteorFall) { Fx.Flash(Info.GlowColor, 0.55f); L.Staff.Pulse(); }
            Haptic(0.5f + 0.5f * big, 0.2f + 0.25f * big);
            Haptic(0.5f + 0.5f * big, 0.2f + 0.25f * big, false);
            if (!bury || !dug) return;

            // Buried: sunk into the crater floor, still, for BurySeconds.
            buryFloor = new Vector3(feet.x, floorY, feet.z);
            L.Velocity = Vector3.zero;
            L.Controller.enabled = false;
            L.Teleport(buryFloor + Vector3.down * BuryDepth);
            buryTimer = BurySeconds;
        }

        void BuryTick(float dt)
        {
            L.Velocity = Vector3.zero;
            buryTimer -= dt;
            if (buryTimer > 0f) return;
            Unbury();
            Fx.Burst(buryFloor + Vector3.up * 0.2f, Info, 40, 2.5f, true, 0.12f);
            Haptic(0.6f, 0.1f);
            Haptic(0.6f, 0.1f, false);
        }

        /// <summary>Back up onto the crater floor.</summary>
        void Unbury()
        {
            buryTimer = 0f;
            L.Teleport(buryFloor + Vector3.up * 0.05f);
            L.Controller.enabled = true;
            airPeak = buryFloor.y;
            wasGrounded = true;
            fallSpeed = 0f;
        }

        public override void OnControllerHit(ControllerColliderHit hit)
        {
            Collider col = hit.collider;
            if (col == null || col is TerrainCollider) return;
            if (hit.normal.y > FloorNormalY) return;                                  // the ground we stand on
            if (col.transform.IsChildOf(L.transform)) return;                         // our own rig
            if (col.GetComponentInParent<StonePillar>() != null) return;              // our own pillar
            if (MaxExtent(col.bounds) > MaxSmashSize) return;                         // islands, big walls

            GameObject target = SmashTarget(col.gameObject);
            Bounds b = RendererBounds(target, col.bounds);

            Fx.Burst(hit.point, Info, 40 + (int)(20f * MaxExtent(b)), 3.5f, false, 0.12f);
            Fx.Burst(b.center, Info, 30, 2.5f, true, 0.1f);
            Haptic(0.9f, 0.18f);
            Haptic(0.9f, 0.18f, false);
            Object.Destroy(target);
        }

        /// <summary>
        /// The thing to destroy: the hit object, or a small parent that groups it (a tree with trunk
        /// and crowns, a crystal cluster), so no floating leftovers remain. Stops at scene groups.
        /// </summary>
        static GameObject SmashTarget(GameObject hit)
        {
            Transform t = hit.transform;
            while (t.parent != null && t.parent.childCount <= 12
                   && t.parent.GetComponent<Collider>() == null
                   && MaxExtent(RendererBounds(t.parent.gameObject, new Bounds(t.position, Vector3.zero))) <= MaxSmashSize)
                t = t.parent;
            return t.gameObject;
        }

        static Bounds RendererBounds(GameObject go, Bounds fallback)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return fallback;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        static float MaxExtent(Bounds b) => Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));

        /// <summary>Plans the row of pillars in the look direction and launches the player onto it.</summary>
        void Erupt()
        {
            Vector3 fwd = Flat(L.Rig.Head.forward);
            if (fwd == Vector3.zero) fwd = Flat(L.AimDir);
            if (fwd == Vector3.zero) fwd = Vector3.forward;

            float power = MagicBuild.Smooth01(Mathf.Clamp01(chargeTime / FullLaunchSeconds));
            // The pillars rise exactly as high as the launch carries you (top of the jump arc),
            // so they mark how far you climbed: about 1.6 m for a tap, 6.2 m at full power.
            float launchSpeed = 7f + 7f * power;
            float height = launchSpeed * launchSpeed / (2f * MagicLocomotion.Gravity * Info.GravityScale);
            Vector3 feet = L.Rig.Feet;

            // One straight row along your forward (z) axis: pillar i stands FirstPillarDistance + i * PillarSpacing
            // ahead of you. Find the ground under every spot now; spots over the void get no pillar.
            int count = PillarCount(chargeTime);
            rowGround.Clear();
            rowTop.Clear();
            bool anyGround = false;
            float lastTop = feet.y + height - 0.1f;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = feet + fwd * RowDistance(i);
                bool ok = Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f,
                              Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                          && !hit.collider.transform.IsChildOf(L.transform);
                rowGround.Add(ok ? hit.point : new Vector3(float.NaN, 0f, 0f));
                if (ok) { lastTop = hit.point.y + PillarHeight(height, i) - 0.1f; anyGround = true; }
                rowTop.Add(lastTop); // over a gap you keep the height of the last pillar
            }

            Fx.Burst(feet + fwd * FirstPillarDistance + Vector3.up * 0.2f, Info, 50, 3f, true, 0.12f);
            L.Staff.Pulse();
            Haptic(1f, 0.25f);
            Haptic(1f, 0.25f, false);

            rowFwd = fwd;
            rowStart = feet;
            rowHeight = height;
            nextErupt = 0;
            rideDistance = 0f;

            if (L.Grounded && anyGround)
            {
                // Launch: a pillar bursts up under your feet and throws you up to the height of the row.
                // At the top of the jump the ride starts (see RideTick).
                StonePillar.Spawn(feet, Mathf.Min(height * 0.35f, 2.2f), 0f, LaunchPillarStandSeconds);
                Fx.Burst(feet + Vector3.up * 0.2f, Info, 50, 3f, true, 0.12f);
                L.Velocity = Vector3.up * launchSpeed;
                L.Displace(Vector3.up * 0.05f);
                rising = true;
                L.Input.BoostKeysMode = true;
            }
            else
            {
                // In mid-air (or nothing to stand on ahead): just raise the whole row, no ride.
                for (int i = 0; i < count; i++)
                    if (!float.IsNaN(rowGround[i].x)) StonePillar.Spawn(rowGround[i], PillarHeight(height, i), i * EruptStagger);
            }
        }

        static float RowDistance(int i) => FirstPillarDistance + i * PillarSpacing;

        /// <summary>Every this many pillars along the row, the pillars step up by <see cref="StepHeight"/>.</summary>
        public static int StepEvery = 5;
        /// <summary>Metres each step adds: pillars 1-5 stand at the launch height, 6-10 are 5 m taller, and so on.</summary>
        public static float StepHeight = 5f;

        /// <summary>
        /// Height of pillar i (0 = the first one ahead of you): a staircase, so the longer you charge
        /// (more pillars), the higher the row climbs. Up to 59 pillars = 11 steps = 55 m extra.
        /// </summary>
        static float PillarHeight(float baseHeight, int i) => baseHeight + (i / Mathf.Max(1, StepEvery)) * StepHeight;

        /// <summary>
        /// Rise to the top of the launch, then ride along the tops of the row. The ride speed is the
        /// speed the pillars were charged at: 2 pillars per second, times <see cref="BoostMultiplier"/>
        /// while a boost key (arrows / Space, A on Quest) is held. Each next pillar erupts just ahead of you.
        /// </summary>
        void RideTick(float dt)
        {
            float rate = 2f * (L.Input.BoostHeld ? BoostMultiplier : 1f);   // pillars per second
            float speed = rate * PillarSpacing;                              // metres per second

            if (rising)
            {
                L.ApplyGravity(Info.GravityScale, dt);
                L.Integrate(dt);
                EruptAhead(speed);
                if (L.Velocity.y <= 0f || L.Rig.Feet.y >= rowTop[0])
                {
                    rising = false;
                    riding = true;
                    rideStartY = L.Rig.Feet.y;
                    stuckTimer = 0f;
                    L.Velocity = Vector3.zero;
                }
                else if (L.Grounded) EndRide(0f); // knocked back down before reaching the top
                return;
            }

            float end = RowDistance(rowTop.Count - 1);
            int pillarBefore = Mathf.FloorToInt((rideDistance - FirstPillarDistance) / PillarSpacing);
            rideDistance = Mathf.Min(rideDistance + speed * dt, end);
            EruptAhead(speed);

            Vector3 target = rowStart + rowFwd * rideDistance;
            target.y = RideHeight(rideDistance);
            Vector3 before = L.Rig.Feet;
            L.Displace(target - before);
            L.Velocity = rowFwd * speed;

            // A small thump for every pillar you pass over.
            if (Mathf.FloorToInt((rideDistance - FirstPillarDistance) / PillarSpacing) != pillarBefore)
            {
                Haptic(0.3f, 0.04f);
                Haptic(0.3f, 0.04f, false);
            }

            // Blocked by something too big to smash: stop the ride and drop.
            stuckTimer = (L.Rig.Feet - target).sqrMagnitude > 1f ? stuckTimer + dt : 0f;
            if (stuckTimer > 0.4f || rideDistance >= end) EndRide(speed);
        }

        /// <summary>Feet height while riding: on top of the pillar under you, smoothly in between.</summary>
        float RideHeight(float d)
        {
            float idx = (d - FirstPillarDistance) / PillarSpacing;
            if (idx <= 0f) return Mathf.Lerp(rideStartY, rowTop[0], Mathf.Clamp01(d / FirstPillarDistance));
            int i = Mathf.Min(Mathf.FloorToInt(idx), rowTop.Count - 1);
            int n = Mathf.Min(i + 1, rowTop.Count - 1);
            float f = idx - i;
            // A step up (every StepEvery pillars): hop up early, before you reach the taller pillar's side.
            if (rowTop[n] > rowTop[i] + 0.5f) return Mathf.Lerp(rowTop[i], rowTop[n], MagicBuild.Smooth01(f / 0.3f));
            return Mathf.Lerp(rowTop[i], rowTop[n], f);
        }

        /// <summary>Raises the next pillars so they are up just before you reach them.</summary>
        void EruptAhead(float speed)
        {
            float lead = speed * 0.25f + 1.5f;
            while (nextErupt < rowGround.Count && RowDistance(nextErupt) <= rideDistance + lead)
            {
                if (!float.IsNaN(rowGround[nextErupt].x))
                {
                    StonePillar.Spawn(rowGround[nextErupt], PillarHeight(rowHeight, nextErupt));
                    Fx.Burst(rowGround[nextErupt] + Vector3.up * 0.2f, Info, 12, 1.5f, true, 0.08f);
                }
                nextErupt++;
            }
        }

        /// <summary>Ends the ride: you leave the end of the row with some forward momentum and fall.</summary>
        void EndRide(float speed)
        {
            rising = riding = false;
            L.Velocity = rowFwd * Mathf.Min(speed, MaxDismountSpeed);
            L.Input.BoostKeysMode = false;
        }
    }

    /// <summary>A rock column that erupts from the ground and sinks back.</summary>
    public class StonePillar : MonoBehaviour
    {
        float height, age, stand;
        Vector3 basePos;

        /// <param name="delay">Seconds the pillar waits underground before it erupts.</param>
        /// <param name="standSeconds">How long it stands before sinking (negative = <see cref="StandSeconds"/>).</param>
        public static void Spawn(Vector3 feet, float height, float delay = 0f, float standSeconds = -1f)
        {
            var go = new GameObject("Stone Pillar");
            var p = go.AddComponent<StonePillar>();
            p.height = height;
            p.basePos = feet;
            p.age = -delay;
            p.stand = standSeconds >= 0f ? standSeconds : StandSeconds;
            // The painted rock column (see RockPillar), hanging below this object so its top is at
            // local y = 0. A random shape, turn and slight tilt so a row of them never looks repeated.
            var rock = RockPillar.Create(go.transform, height, 0.95f, Random.Range(0, RockPillar.VariantCount));
            rock.transform.localPosition = new Vector3(0f, -height, 0f);
            rock.transform.localRotation = Quaternion.Euler(Random.Range(-5f, 5f), Random.Range(0f, 360f), Random.Range(-5f, 5f));
            MagicBuild.NoShadows(go);
            go.transform.position = feet + Vector3.down * 0.1f;
        }

        /// <summary>How long the pillars stand before sinking, so you can still see them after landing.</summary>
        public static float StandSeconds = 6f;
        const float RiseSeconds = 0.15f;
        const float SinkSeconds = 1.2f;

        void Update()
        {
            age += Time.deltaTime;
            float rise = MagicBuild.Smooth01(Mathf.Clamp01(age / RiseSeconds));
            float sink = MagicBuild.Smooth01(Mathf.Clamp01((age - stand) / SinkSeconds));
            transform.position = basePos + Vector3.up * ((rise - sink) * height - 0.1f);
            if (age > stand + SinkSeconds) Destroy(gameObject);
        }
    }
}
