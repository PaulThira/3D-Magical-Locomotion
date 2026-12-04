using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// WATER - Tidal Glide.
    /// On foot: low friction and lots of momentum: you accelerate slowly, keep sliding when you let go,
    /// and drift gently with the current.
    ///
    /// Wave riding: hold the trigger (left mouse) and a wave rises under you and carries you along.
    /// You stand on its back just below the crest; it follows where you look (a smooth curve), A / D
    /// slide you sideways. While you ride, the wave swells: it slowly grows taller and wider, and the
    /// ride surges - faster and slower, up and down - more and more as it grows. Bigger waves are faster.
    /// Let go and you drop off: the wave rolls on by itself, still growing, until it reaches the edge
    /// of the world, where it sinks away (see <see cref="WaterWave"/>).
    ///
    /// Shaping the wave (desktop: hold Shift; Quest: hold B and use the right stick):
    /// - Shift + Up: taller, Shift + Down: lower;
    /// - Shift + Left: stretches the left side, Shift + Right: stretches the right side.
    /// While Shift is held the arrow keys only shape the wave (WASD still moves). Let go of Shift and
    /// your shaping slowly goes back to the initial size (the swell from riding comes on top).
    ///
    /// Special power - river form: Tab (both thumbsticks on Quest) turns you into a river that leaves a
    /// lasting river behind you, which carries you again whenever Water is selected. See TidalGlide.River.cs.
    /// </summary>
    public partial class TidalGlide : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Water;

        /// <summary>Riding speed on a wave of the initial height (m/s).</summary>
        public static float WaveSpeed = 11f;
        /// <summary>Initial wave height (m).</summary>
        public static float StartHeight = 2.5f;
        /// <summary>Initial width on each side of you (m), so the wave starts 2 x this wide.</summary>
        public static float StartSideWidth = 4f;
        public static float MinHeight = 1.2f, MaxHeight = 15f;
        public static float MinSideWidth = 1.5f, MaxSideWidth = 30f;
        /// <summary>How fast Shift + Up / Down changes the height (m/s).</summary>
        public static float HeightRate = 10f;
        /// <summary>How fast Shift + Left / Right stretches a side (m/s).</summary>
        public static float WidthRate = 20f;
        /// <summary>How quickly the wave goes back to its initial size after Shift is released (higher = faster; 0.5 takes ~5 s).</summary>
        public static float ReturnRate = 0.75f;
        /// <summary>
        /// Bigger waves are faster: speed = WaveSpeed x sqrt(size), where size = how many times bigger
        /// than the initial wave it is (height ratio x width ratio, square-rooted). Capped at this factor.
        /// </summary>
        public static float MaxSpeedFactor = 3f;

        /// <summary>Glide-off: after you let go you slide on along the wave's path. Distance for the initial wave size (m).</summary>
        public static float GlideDistance = 12f;
        /// <summary>Longest glide-off (m).</summary>
        public static float MaxGlideDistance = 250f;
        /// <summary>Push when letting go: you start the glide this many times faster than the wave was carrying you.</summary>
        public static float ReleaseBoost = 1.2f;

        /// <summary>Swell: the wave grows this much taller per second while it moves (m/s), riding or rolling on.</summary>
        public static float HeightGrowthPerSecond = 0.35f;
        /// <summary>Swell: each side grows this much wider per second while it moves (m/s).</summary>
        public static float WidthGrowthPerSecond = 0.7f;
        /// <summary>
        /// How strongly the movement surges (0 = steady): speed swings by up to this share and the
        /// wave's height (and you with it) by half of it. It builds up as the wave swells.
        /// </summary>
        public static float FluctuationAmount = 0.25f;
        /// <summary>Seconds of riding until the surging is at full strength.</summary>
        public static float FluctuationBuildUp = 6f;

        const float StrideSpeed = 5f;
        const float SideSlide = 3f;
        const float RiseSeconds = 0.6f;

        WaterWave wave;
        float height, leftWidth, rightWidth;   // your shaping (Shift + arrows)
        float swellHeight, swellWidth;         // growth from riding
        float rise;                            // 0 = no wave yet, 1 = fully risen
        float rideTime;
        bool riding;
        Vector3 heading = Vector3.forward;
        float groundY;
        float hapticTimer;
        float sprayTimer;
        float lastHeight, lastWidth, lastSpeed;   // the ridden wave on the last frame
        bool gliding;
        float glideSpeed, glideDecay;
        Vector3 glideDir;

        /// <summary>True while sliding on after letting go of a wave.</summary>
        public bool Gliding => gliding;

        /// <summary>Wave height / left width / right width as currently shaped (m, without the swell).</summary>
        public float WaveHeight => height;
        public float WaveLeftWidth => leftWidth;
        public float WaveRightWidth => rightWidth;

        // Keep riding a wave across the world edge; a river ride ends there (the river does not go on).
        public override bool KeepsStateOnWrap => !onRail;

        /// <summary>
        /// How many times bigger than the initial wave this one is (1 = initial size): the height ratio
        /// times the width ratio, square-rooted (a wave twice as tall and twice as wide is 2).
        /// </summary>
        public static float SizeFactor(float waveHeight, float totalWidth) =>
            Mathf.Sqrt(Mathf.Max(0.01f, (waveHeight / StartHeight) * (totalWidth / (2f * StartSideWidth))));

        /// <summary>Riding / rolling speed of a wave of this height and total width (m/s), before surging.</summary>
        public static float SpeedFor(float waveHeight, float totalWidth) =>
            WaveSpeed * Mathf.Clamp(Mathf.Sqrt(SizeFactor(waveHeight, totalWidth)), 0.7f, MaxSpeedFactor);

        /// <summary>How far you glide on after letting go of a wave of this size (m).</summary>
        public static float GlideDistanceFor(float waveHeight, float totalWidth) =>
            Mathf.Min(GlideDistance * SizeFactor(waveHeight, totalWidth), MaxGlideDistance);

        /// <summary>Speed surge factor at time t (1 = steady), strength 0..1.</summary>
        public static float Surge(float t, float strength = 1f) =>
            1f + FluctuationAmount * strength * (0.7f * Mathf.Sin(t * 1.3f) + 0.3f * Mathf.Sin(t * 3.1f + 1f));

        public override void Enter()
        {
            height = StartHeight;
            leftWidth = rightWidth = StartSideWidth;
            gliding = false;
            rise = 0f;
            riding = false;
            L.Input.ResizeKeysMode = true;
            EnterRiverState();
        }

        public override void Exit()
        {
            L.Input.ResizeKeysMode = false;
            ExitRiverState();
            if (riding) EndRide(); // the wave rolls on without you
            riding = false;
        }

        public override void Tick(float dt)
        {
            ShapeWave(dt);
            if (!L.Input.CastHeld) waitCastRelease = false;
            if (!TryMakeLake()) UpdateRiverToggle(); // wave + river together make a lake

            if (riverForm)
            {
                RiverFormMove(dt);
                L.Integrate(dt);
                RiverFormAfterMove(dt);
                return;
            }

            bool wantRide = L.CastHeld && !waitCastRelease;
            if (wantRide && !riding) { if (onRail) StepOffRiver(glide: false); StartRide(); }
            if (!wantRide && riding) EndRide();

            if (riding) Ride(dt);
            else if (!RideRiver(dt)) Glide(dt);

            L.Integrate(dt);
            if (onRail) L.MarkGrounded(); // carried on the river (the controller is off meanwhile)
            CheckLakeTeleport();          // into a lake: out on the opposite shore

            hapticTimer -= dt;
            if (riding && hapticTimer <= 0f)
            {
                hapticTimer = 0.12f;
                float h = CurrentHeight();
                Haptic(0.1f + 0.3f * rise * Mathf.Clamp01(h / MaxHeight * 2f + 0.3f), 0.08f);
            }
        }

        /// <summary>Shift + arrows shape the wave; without Shift it slowly returns to its initial size.</summary>
        void ShapeWave(float dt)
        {
            var input = L.Input;
            if (input.ModifierHeld && !L.Wheel.IsOpen)
            {
                Vector2 a = input.ResizeAxis;
                height = Mathf.Clamp(height + a.y * HeightRate * dt, MinHeight, MaxHeight);
                if (a.x < 0f) leftWidth = Mathf.Min(leftWidth - a.x * WidthRate * dt, MaxSideWidth);
                if (a.x > 0f) rightWidth = Mathf.Min(rightWidth + a.x * WidthRate * dt, MaxSideWidth);
                if (a.sqrMagnitude > 0.01f && Time.frameCount % 6 == 0) Haptic(0.15f, 0.03f);
            }
            else
            {
                float k = MagicBuild.ExpLerp(ReturnRate, dt);
                height = Mathf.Lerp(height, StartHeight, k);
                leftWidth = Mathf.Lerp(leftWidth, StartSideWidth, k);
                rightWidth = Mathf.Lerp(rightWidth, StartSideWidth, k);
            }
            leftWidth = Mathf.Max(leftWidth, MinSideWidth);
            rightWidth = Mathf.Max(rightWidth, MinSideWidth);
        }

        float SurgeStrength() => Mathf.Clamp01(rideTime / Mathf.Max(0.01f, FluctuationBuildUp));

        /// <summary>Height of the ridden wave right now: shaping + swell, surging up and down.</summary>
        float CurrentHeight()
        {
            float h = Mathf.Clamp(height + swellHeight, MinHeight, MaxHeight);
            return h * (1f + FluctuationAmount * 0.5f * SurgeStrength() * Mathf.Sin(rideTime * 0.9f));
        }

        void StartRide()
        {
            riding = true;
            rise = 0f;
            rideTime = 0f;
            swellHeight = swellWidth = 0f;
            gliding = false;
            heading = Flat(L.Rig.Head.forward);
            if (heading == Vector3.zero) heading = Flat(L.AimDir);
            if (heading == Vector3.zero) heading = Vector3.forward;
            groundY = GroundBelow(L.Rig.Feet, L.Rig.Feet.y);
            wave = WaterWave.Create(Fx); // a new wave each ride; earlier ones keep rolling on their own
            L.Staff.Pulse();
            Fx.Burst(L.Rig.Feet + Vector3.up * 0.2f, Info, 50, 3f, true, 0.12f);
            Haptic(0.6f, 0.12f);
            Haptic(0.6f, 0.12f, false);
        }

        void EndRide()
        {
            riding = false;
            // You drop off; the wave rolls on by itself to the edge of the world.
            if (wave != null) wave.Release();
            wave = null;

            // Glide-off: you slide on along the wave's path; bigger waves push you faster and further.
            float distance = GlideDistanceFor(lastHeight, lastWidth);
            Vector3 hv = new Vector3(L.Velocity.x, 0f, L.Velocity.z);
            glideSpeed = Mathf.Max(hv.magnitude, lastSpeed) * ReleaseBoost;
            glideDecay = glideSpeed / Mathf.Max(1f, distance);   // exponential slow-down covering ~distance
            glideDir = heading;
            gliding = glideSpeed > StrideSpeed;
            Fx.Burst(L.Rig.Feet, Info, 40, 3f, true, 0.12f);
            Haptic(0.4f, 0.1f);
        }

        void Ride(float dt)
        {
            rideTime += dt;
            rise = Mathf.MoveTowards(rise, 1f, dt / RiseSeconds);

            // Swell: the wave grows while it moves.
            swellHeight += HeightGrowthPerSecond * dt;
            swellWidth += WidthGrowthPerSecond * dt;
            float h = CurrentHeight();
            float left = Mathf.Min(leftWidth + swellWidth, MaxSideWidth);
            float right = Mathf.Min(rightWidth + swellWidth, MaxSideWidth);

            // Follow the look direction in a smooth curve.
            Vector3 look = Flat(L.Rig.Head.forward);
            if (look != Vector3.zero)
                heading = Vector3.Slerp(heading, look, MagicBuild.ExpLerp(1.5f, dt)).normalized;
            Vector3 rightDir = Vector3.Cross(Vector3.up, heading);

            // Speed grows with the wave and surges.
            float speed = SpeedFor(h, left + right) * Surge(rideTime, SurgeStrength()) * MagicBuild.Smooth01(rise);
            lastHeight = h; lastWidth = left + right; lastSpeed = speed;
            float side = L.Wheel.IsOpen ? 0f : L.Input.Move.x;
            Vector3 target = heading * speed + rightDir * (side * SideSlide);
            Vector3 hv = Vector3.Lerp(new Vector3(L.Velocity.x, 0f, L.Velocity.z), target, MagicBuild.ExpLerp(2f, dt));

            // Stand on the wave: the feet ride the rider spot on its back (bobbing as it surges).
            Vector3 feet = L.Rig.Feet;
            float g = GroundBelow(feet, groundY);
            groundY = Mathf.Lerp(groundY, g, MagicBuild.ExpLerp(8f, dt));
            float rs = MagicBuild.Smooth01(rise);
            float targetY = groundY + WaterWave.RiderSpot.y * h * rs;
            float vy = Mathf.Clamp((targetY - feet.y) * 6f, -15f, 15f);
            L.Velocity = new Vector3(hv.x, vy, hv.z);

            wave.Ride(feet, groundY, heading, h, left, right, rs);

            sprayTimer -= dt;
            if (sprayTimer <= 0f)
            {
                sprayTimer = 0.04f;
                Fx.Burst(feet - heading * 0.3f + Vector3.up * 0.05f, Info, 2, 1.5f + speed * 0.08f, false, 0.07f);
            }
        }

        /// <summary>On foot: momentum, low friction, a gentle sway.</summary>
        void Glide(float dt)
        {
            if (gliding)
            {
                GlideOff(dt);
                return;
            }

            Vector3 target = L.MoveDirFlat() * StrideSpeed;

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

            float speed = h.magnitude;
            sprayTimer -= dt;
            if (speed > 2.5f && L.Grounded && sprayTimer <= 0f)
            {
                sprayTimer = 0.05f;
                Vector3 side2 = Vector3.Cross(Vector3.up, h.normalized);
                Fx.Burst(L.Rig.Feet + side2 * 0.35f + Vector3.up * 0.1f, Info, 2, 1.2f + speed * 0.1f, false, 0.06f);
                Fx.Burst(L.Rig.Feet - side2 * 0.35f + Vector3.up * 0.1f, Info, 2, 1.2f + speed * 0.1f, false, 0.06f);
            }
        }

        /// <summary>
        /// Sliding on after a ride: along the wave's path, slowing down smoothly so that the distance
        /// matches the wave's size. Look to curve it gently, WASD nudges it. Ends at walking speed.
        /// </summary>
        void GlideOff(float dt)
        {
            glideSpeed *= Mathf.Exp(-glideDecay * dt);
            Vector3 look = Flat(L.Rig.Head.forward);
            if (look != Vector3.zero) glideDir = Vector3.Slerp(glideDir, look, MagicBuild.ExpLerp(0.6f, dt)).normalized;

            Vector3 target = glideDir * glideSpeed + L.MoveDirFlat() * (StrideSpeed * 0.4f);
            Vector3 hv = Vector3.Lerp(new Vector3(L.Velocity.x, 0f, L.Velocity.z), target, MagicBuild.ExpLerp(4f, dt));
            L.Velocity.x = hv.x;
            L.Velocity.z = hv.z;
            L.ApplyGravity(Info.GravityScale, dt);

            // Water hissing off your feet, more the faster you go.
            sprayTimer -= dt;
            if (sprayTimer <= 0f)
            {
                sprayTimer = 0.03f;
                Vector3 side = Vector3.Cross(Vector3.up, glideDir);
                int n = 1 + Mathf.RoundToInt(glideSpeed / 10f);
                Fx.Burst(L.Rig.Feet + side * 0.35f + Vector3.up * 0.1f, Info, n, 1.5f + glideSpeed * 0.08f, false, 0.07f);
                Fx.Burst(L.Rig.Feet - side * 0.35f + Vector3.up * 0.1f, Info, n, 1.5f + glideSpeed * 0.08f, false, 0.07f);
            }
            if (Time.frameCount % 8 == 0) Haptic(Mathf.Clamp01(0.05f + glideSpeed / 60f), 0.05f);

            if (glideSpeed <= StrideSpeed) gliding = false;
        }

        /// <summary>Height of the ground below p (ignoring the player), or fallback if there is none.</summary>
        float GroundBelow(Vector3 p, float fallback)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(L.transform)) continue;
                if (hit.point.y > best) best = hit.point.y;
            }
            return float.IsNegativeInfinity(best) ? fallback : best;
        }
    }
}
