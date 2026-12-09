using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// FIRE - Blaze Blast.
    /// Hold the trigger (left mouse / right trigger) to blast a stream of fire out of the staff and
    /// ride it: you are carried in the direction of the blast (where the staff points, upward too).
    ///
    /// The blast builds up while held:
    /// - Speed: starts at <see cref="SpeedStartMultiplier"/> x <see cref="InitialSpeed"/> and grows to
    ///   <see cref="SpeedMaxMultiplier"/> x (1.5x -> 4.5x of 6 m/s = 9 -> 27 m/s, full after ~5 s).
    /// - Length: <see cref="StartLength"/> metres, x <see cref="LengthGrowthPerSecond"/> for every second
    ///   held (3 m, 3.75 m, 4.7 m, ...), up to <see cref="MaxLength"/>. It stops at the first surface.
    /// - The flame snakes toward its end in soft curves (see <see cref="FireBlast"/>).
    /// - The ground you ride over (and where the flame touches it) catches fire: flames, then embers,
    ///   then ash that slowly fades until the meadow looks as before (see <see cref="BurnTrail"/>).
    /// Gravity is suspended while blasting; let go and you keep your momentum and fall normally.
    /// Without the trigger you walk and jump as usual.
    /// </summary>
    public class BlazeDash : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Fire;

        /// <summary>The "initial" speed the multipliers apply to (m/s, Fire's walking speed).</summary>
        public static float InitialSpeed = 6f;
        /// <summary>Speed multiplier the moment the blast starts.</summary>
        public static float SpeedStartMultiplier = 1.5f;
        /// <summary>Highest speed multiplier, reached after holding long enough.</summary>
        public static float SpeedMaxMultiplier = 4.5f;
        /// <summary>The speed multiplier grows by this factor per second held (1.5 -> 4.5 in ~4.9 s).</summary>
        public static float SpeedGrowthPerSecond = 1.25f;

        /// <summary>Length of the flame when the blast starts (m).</summary>
        public static float StartLength = 3f;
        /// <summary>The flame gets this many times longer for every second the trigger is held.</summary>
        public static float LengthGrowthPerSecond = 1.25f;
        /// <summary>Longest flame (m).</summary>
        public static float MaxLength = 60f;

        const float Response = 5f;          // how quickly you pick up the blast's speed
        const float AirCoastSharpness = 0.5f; // after letting go in the air, momentum fades slowly

        /// <summary>Width of a scorch mark on the ground (m); a little wider the faster you go.</summary>
        public static float TrailWidth = 2.4f;
        /// <summary>The ground below you burns while you ride the blast at most this high above it (m).</summary>
        public static float TrailMaxHeight = 4f;

        /// <summary>Fire bomb (Tab, both thumbsticks on Quest): how high the explosion throws you (m).</summary>
        public static float BombLaunchHeight = 50f;
        /// <summary>Seconds before the next fire bomb.</summary>
        public static float BombCooldown = 4f;
        /// <summary>Charging: the fireball grows by this much (x normal size) per second Tab is held.</summary>
        public static float BombGrowthPerSecond = 5f;
        /// <summary>Largest fireball (x normal size), reached after (Max - 1) / Growth seconds (~6.7 s).</summary>
        public static float BombMaxScale = 4f;

        bool bombCharging;
        float bombBlastTime = -10f;

        public override bool AdvancedStart => L.Input.FireBombPressed && !L.Wheel.IsOpen && Time.time >= bombReadyTime;
        // Charging, and the flight up after the blast (until you land again).
        public override bool AdvancedBusy => bombCharging || Time.time - bombBlastTime < 0.5f || (Time.time - bombBlastTime < 10f && !L.Grounded);
        public override bool AdvancedUsesTab => true;
        float bombCharge;
        float bombFxTimer;
        Light chargeLight;

        float bombReadyTime;
        bool waitForCastRelease;

        FireBlast blast;
        bool blasting;
        Vector3 lastFeet;
        bool hasLastFeet;
        float flameScorchTimer;
        float heldTime;
        float trailTimer;

        /// <summary>Current speed multiplier (1.5..4.5) while blasting, 0 otherwise.</summary>
        public float SpeedMultiplier => blasting ? CurrentMultiplier() : 0f;
        /// <summary>Current flame length while blasting (m).</summary>
        public float BlastLength => Mathf.Min(StartLength * Mathf.Pow(LengthGrowthPerSecond, heldTime), MaxLength);

        public override void Enter() { blasting = false; heldTime = 0f; L.Input.TabIsFireBomb = true; }

        public override void Exit()
        {
            blasting = false;
            L.Input.TabIsFireBomb = false; // Tab opens the wheel again
            bombCharging = false; // a charging bomb fizzles out
            if (chargeLight != null) chargeLight.enabled = false;
            if (blast != null) blast.Hide();
        }

        float CurrentMultiplier() =>
            Mathf.Clamp(SpeedStartMultiplier * Mathf.Pow(SpeedGrowthPerSecond, heldTime), SpeedStartMultiplier, SpeedMaxMultiplier);

        public override void Tick(float dt)
        {
            if (!L.CastHeld) waitForCastRelease = false;
            if (L.CastHeld && !waitForCastRelease)
            {
                if (!blasting) StartBlast();
                heldTime += dt;
                Blast(dt);
            }
            else
            {
                if (blasting) EndBlast();
                if (L.Grounded) BaseStride(InitialSpeed, 9f, 5.5f, dt);
                else
                {
                    // Coasting after a blast: keep most of the momentum, gravity pulls you down.
                    L.Steer(InitialSpeed, AirCoastSharpness, dt);
                    L.ApplyGravity(Info.GravityScale, dt);
                }
            }

            UpdateBomb(dt);

            L.Integrate(dt);
        }

        void StartBlast()
        {
            blasting = true;
            heldTime = 0f;
            hasLastFeet = false;
            if (blast == null) blast = FireBlast.Create(Fx);
            Fx.Burst(L.AimOrigin, Info, 40, 3.5f, false, 0.1f);
            Fx.Flash(Info.GlowColor, 0.12f);
            L.Staff.Pulse();
            Haptic(0.8f, 0.12f);
        }

        void Blast(float dt)
        {
            Vector3 dir = L.AimDir.sqrMagnitude > 1e-6f ? L.AimDir.normalized : Flat(L.Rig.Head.forward);

            // The flame: from the staff tip, growing x1.25 per second, wobbling toward its end.
            blast.Show(L.AimOrigin, dir, BlastLength);
            ScorchGround();

            // You travel with the blast. On the ground never push into the floor.
            Vector3 move = dir;
            if (L.Grounded && move.y < 0.1f) { move.y = 0.1f; move.Normalize(); }

            // The flame is not perfectly steady: a slight sway.
            Vector3 side = Vector3.Cross(move, Vector3.up);
            if (side.sqrMagnitude > 1e-4f) side.Normalize();
            float sway = (1f - Info.Steadiness) * 1.5f * (Mathf.PerlinNoise(Time.time * 3f, 0.5f) - 0.5f) * 2f;

            float speed = InitialSpeed * CurrentMultiplier();
            Vector3 target = move * speed + side * sway;
            L.Velocity = Vector3.Lerp(L.Velocity, target, MagicBuild.ExpLerp(Response, dt)); // no gravity while blasting

            // Heat trail behind you and a rumble that grows with the speed.
            trailTimer -= dt;
            if (trailTimer <= 0f)
            {
                trailTimer = 0.025f;
                Vector3 c = L.Rig.BodyCenter;
                Fx.Streak(c - move * 0.3f, c - move * (0.8f + speed * 0.06f), Info, 2, 0.15f);
            }
            if (Time.frameCount % 6 == 0) Haptic(0.15f + 0.1f * CurrentMultiplier(), 0.05f);
        }

        /// <summary>
        /// Leaves a trail of flames and ash on the meadow: under you while you ride low over the ground,
        /// where the flame hits the ground, and wherever the flame cone brushes the ground.
        /// </summary>
        void ScorchGround()
        {
            var trail = BurnTrail.Get(Fx, L.Rig.Head);
            float size = TrailWidth + L.Velocity.magnitude * 0.04f;

            // Under the rider, filling the gap since the last frame so fast rides leave no holes.
            Vector3 feet = L.Rig.Feet;
            Vector3 from = hasLastFeet && (lastFeet - feet).sqrMagnitude < 15f * 15f ? lastFeet : feet; // not across a world wrap
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from, feet) / 1f), 1, 8);
            for (int i = 1; i <= steps; i++)
                ScorchBelow(trail, Vector3.Lerp(from, feet, i / (float)steps), TrailMaxHeight, size);
            lastFeet = feet;
            hasLastFeet = true;

            // Where the flame runs into the ground.
            if (blast.HitSurface && blast.Hit.normal.y > 0.45f && !IsMine(blast.Hit.collider))
                trail.Scorch(blast.Hit.point, blast.Hit.normal, size * 1.3f);

            // Where the cone sweeps low over the ground.
            flameScorchTimer -= Time.deltaTime;
            if (flameScorchTimer <= 0f)
            {
                flameScorchTimer = 0.08f;
                for (int k = 1; k <= 5; k++)
                {
                    float u = k / 6f;
                    ScorchBelow(trail, blast.PointAt(u), blast.RadiusAt(u) + 0.4f, size);
                }
            }
        }

        void ScorchBelow(BurnTrail trail, Vector3 point, float maxHeight, float size)
        {
            if (Physics.Raycast(point + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, maxHeight + 0.3f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.45f && !IsMine(hit.collider))
                trail.Scorch(hit.point, hit.normal, size);
        }

        bool IsMine(Collider c) => c != null && c.transform.IsChildOf(L.transform);

        /// <summary>Current fireball size while charging (x normal size).</summary>
        public float BombScale => Mathf.Min(1f + bombCharge * BombGrowthPerSecond, BombMaxScale);

        /// <summary>
        /// Fire bomb: press Tab (both thumbsticks on Quest) to start charging; a ball of fire swells at
        /// the staff tip the longer you hold. Release to set it off: the fireball is as big as the
        /// charge, the blast radius and the launch height stay the same.
        /// </summary>
        void UpdateBomb(float dt)
        {
            var input = L.Input;
            if (!bombCharging)
            {
                if (AllowAdvanced && input.FireBombPressed && Time.time >= bombReadyTime)
                {
                    bombCharging = true;
                    bombCharge = 0f;
                    L.Staff.Pulse();
                    Haptic(0.4f, 0.08f);
                }
                return;
            }

            if (input.FireBombHeld)
            {
                bombCharge += dt;
                float scale = BombScale;
                bool full = scale >= BombMaxScale;

                // A swelling ball of fire at the staff tip.
                bombFxTimer -= dt;
                if (bombFxTimer <= 0f)
                {
                    bombFxTimer = 0.03f;
                    Vector3 tip = L.AimOrigin;
                    Fx.Burst(tip + Random.insideUnitSphere * 0.08f * scale, Info, 2 + Mathf.RoundToInt(scale * 2f), 0.3f + 0.25f * scale, false, 0.05f + 0.03f * scale);
                    Fx.Streak(tip + Random.onUnitSphere * (0.4f + 0.3f * scale), tip, Info, 2, 0.05f); // heat being drawn in
                }
                if (chargeLight == null)
                {
                    var go = new GameObject("Fire Bomb Charge Light");
                    chargeLight = go.AddComponent<Light>();
                    chargeLight.type = LightType.Point;
                    chargeLight.color = new Color(1f, 0.55f, 0.2f);
                    chargeLight.shadows = LightShadows.None;
                }
                chargeLight.enabled = true;
                chargeLight.transform.position = L.AimOrigin;
                chargeLight.range = 3f + 2f * scale;
                chargeLight.intensity = (1f + scale) * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 10f, 0f));

                // Rumble grows with the charge; a steady buzz once it is full.
                if (Time.frameCount % (full ? 4 : 8) == 0) Haptic(Mathf.Min(1f, 0.1f + 0.15f * scale), 0.05f);
                return;
            }

            // Released: boom.
            bombCharging = false;
            if (chargeLight != null) chargeLight.enabled = false;
            FireBombBlast(BombScale);
        }

        /// <summary>
        /// Sets off the fire bomb at your feet (see <see cref="FireBomb"/>) and throws you
        /// <see cref="BombLaunchHeight"/> metres up. A running blast stops; pull the trigger again to blast.
        /// </summary>
        void FireBombBlast(float flameScale)
        {
            bombReadyTime = Time.time + BombCooldown;
            bombBlastTime = Time.time;
            if (blasting) EndBlast();
            waitForCastRelease = L.CastHeld;

            FireBomb.Explode(L.Rig.Feet, Fx, L.Rig.Head, L.transform, flameScale);

            // Launch: the upward speed that reaches exactly BombLaunchHeight under Fire's gravity.
            float g = MagicLocomotion.Gravity * Mathf.Max(0.01f, Info.GravityScale);
            float up = Mathf.Sqrt(2f * g * BombLaunchHeight);
            L.Velocity = new Vector3(L.Velocity.x * 0.3f, up, L.Velocity.z * 0.3f);

            L.Staff.Pulse();
            Haptic(1f, 0.4f);
            Haptic(1f, 0.4f, false);
        }

        void EndBlast()
        {
            blasting = false;
            blast.Hide();
            Fx.Burst(L.AimOrigin, Info, 15, 1.5f, false, 0.08f);
            Haptic(0.3f, 0.06f);
        }
    }
}
