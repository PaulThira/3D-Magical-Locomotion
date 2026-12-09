using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// BLAST RIDE - a custom spell's trigger move when its creator built a BLAST shape in the Spell Creator.
    /// It replaces the first element's basic move and plays like Water's wave, with your shape instead of
    /// water: hold the trigger and the shape rises under you (you stand on its top, see BlastMesh.RiderSpot)
    /// and surges forward where you look; A / D slide you sideways. While you ride it slowly grows and the
    /// ride surges. Let go and you glide off; the shape rushes on by itself and shrinks away.
    /// Bigger shapes are faster, and the spell's speed adds to it.
    /// </summary>
    public class BlastRide : ElementLocomotion
    {
        /// <summary>Riding speed of a shape about 4 m across (m/s).</summary>
        public static float RideSpeed = 11f;
        public static float RiseSeconds = 0.6f;
        /// <summary>How much bigger the shape gets per second of riding, up to <see cref="MaxGrowth"/> times.</summary>
        public static float GrowthPerSecond = 0.06f, MaxGrowth = 1.8f;
        /// <summary>How strongly the ride surges once it has built up (0 = steady).</summary>
        public static float SurgeAmount = 0.2f;
        public static float GlideDistance = 12f;

        const float StrideSpeed = 5f;
        const float SideSlide = 3f;

        MagicElement element = MagicElement.Water;
        public override MagicElement Element => element;
        public override bool KeepsStateOnWrap => true;

        Mesh mesh;
        Color colour = Color.white;
        Texture2D gradient; // all the spell's element colours, bottom to top
        float lift;        // how high your feet stand above the ground on the full-size shape (m)
        Vector3 spot;      // where your feet are on the shape (its top, see BlastMesh.RiderSpot), mesh space
        float sizeFactor;  // speed factor from the shape's size

        BlastShape shape;
        bool riding, gliding;
        float rise, rideTime, groundY, lastSpeed, lastGrowth = 1f;
        float glideSpeed, glideDecay;
        Vector3 heading = Vector3.forward, glideDir;
        float hapticTimer, sprayTimer;

        /// <summary>True while the shape carries you.</summary>
        public bool Riding => riding;

        /// <summary>Takes a spell's blast shape: its first element (the info) and the sketch's pieces.</summary>
        public void Configure(CustomSpell spell, SpellSketch sketch)
        {
            element = spell.A;
            UseInfo(spell.BuildInfo(spell.A));
            // The old mesh stays with shapes still rushing on; it is small, so let it go with them.
            mesh = BlastMesh.Build(sketch.Blast);
            var b = mesh.bounds;
            // You stand on top of the shape (above the figure, or its middle), its bottom on the ground.
            spot = BlastMesh.RiderSpot(mesh);
            lift = Mathf.Clamp(spot.y - b.min.y, 0f, 20f);
            sizeFactor = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0.5f, b.size.magnitude) / 4f), 0.7f, 2f);
            colour = Color.Lerp(spell.GlowColor, ElementDatabase.Get(spell.A).Color, 0.4f);
            gradient = SpellColours.Texture(SpellColours.Of(spell), gradient);
        }

        public override void Enter()
        {
            riding = false;
            gliding = false;
            rise = 0f;
        }

        public override void Exit()
        {
            if (riding) EndRide(); // the shape rushes on without you
            riding = false;
            gliding = false;
        }

        public override void Tick(float dt)
        {
            bool want = L.CastHeld && mesh != null;
            if (want && !riding) StartRide();
            if (!want && riding) EndRide();

            if (riding) Ride(dt);
            else if (gliding) GlideOff(dt);
            else BaseStride(StrideSpeed, 10f, 5f, dt);
            L.Integrate(dt);

            hapticTimer -= dt;
            if (riding && hapticTimer <= 0f)
            {
                hapticTimer = 0.12f;
                Haptic(0.1f + 0.25f * rise, 0.08f);
            }
        }

        void StartRide()
        {
            riding = true;
            gliding = false;
            rise = 0f;
            rideTime = 0f;
            heading = Flat(L.Rig.Head.forward);
            if (heading == Vector3.zero) heading = Flat(L.AimDir);
            if (heading == Vector3.zero) heading = Vector3.forward;
            groundY = GroundBelow(L.Rig.Feet, L.Rig.Feet.y);
            shape = BlastShape.Create(mesh, colour, gradient);
            L.Staff.Pulse();
            Fx.Burst(L.Rig.Feet + Vector3.up * 0.2f, Info, 50, 3f, true, 0.12f);
            Haptic(0.6f, 0.12f);
            Haptic(0.6f, 0.12f, false);
        }

        void EndRide()
        {
            riding = false;
            if (shape != null) shape.Release(heading * lastSpeed);
            shape = null;

            // Glide off along the ride, further for bigger shapes.
            float distance = GlideDistance * sizeFactor * lastGrowth;
            Vector3 hv = new Vector3(L.Velocity.x, 0f, L.Velocity.z);
            glideSpeed = Mathf.Max(hv.magnitude, lastSpeed) * 1.1f;
            glideDecay = glideSpeed / Mathf.Max(1f, distance);
            glideDir = heading;
            gliding = glideSpeed > StrideSpeed;
            Fx.Burst(L.Rig.Feet, Info, 40, 3f, true, 0.12f);
            Haptic(0.4f, 0.1f);
        }

        void Ride(float dt)
        {
            rideTime += dt;
            rise = Mathf.MoveTowards(rise, 1f, dt / RiseSeconds);
            float rs = MagicBuild.Smooth01(rise);
            float growth = Mathf.Min(1f + GrowthPerSecond * rideTime, MaxGrowth);
            float surgeStrength = Mathf.Clamp01(rideTime / 5f);
            float surge = 1f + SurgeAmount * surgeStrength * (0.7f * Mathf.Sin(rideTime * 1.3f) + 0.3f * Mathf.Sin(rideTime * 3.1f + 1f));
            float size = rs * growth * (1f + 0.1f * surgeStrength * Mathf.Sin(rideTime * 0.9f));

            // Follow the look direction in a smooth curve.
            Vector3 look = Flat(L.Rig.Head.forward);
            if (look != Vector3.zero) heading = Vector3.Slerp(heading, look, MagicBuild.ExpLerp(1.5f, dt)).normalized;
            Vector3 rightDir = Vector3.Cross(Vector3.up, heading);

            float speed = RideSpeed * sizeFactor * Mathf.Sqrt(growth) * surge * rs * Mathf.Lerp(0.85f, 1.3f, Mathf.Clamp01(Info.Speed));
            lastSpeed = speed;
            lastGrowth = growth;
            float side = L.Wheel.IsOpen ? 0f : L.Input.Move.x;
            Vector3 target = heading * speed + rightDir * (side * SideSlide);
            Vector3 hv = Vector3.Lerp(new Vector3(L.Velocity.x, 0f, L.Velocity.z), target, MagicBuild.ExpLerp(2f, dt));

            // Stand on top of the shape, its bottom on the ground.
            Vector3 feet = L.Rig.Feet;
            float g = GroundBelow(feet, groundY);
            groundY = Mathf.Lerp(groundY, g, MagicBuild.ExpLerp(8f, dt));
            float targetY = groundY + lift * size;
            float vy = Mathf.Clamp((targetY - feet.y) * 6f, -15f, 15f);
            L.Velocity = new Vector3(hv.x, vy, hv.z);

            if (shape != null)
            {
                // The shape's origin sits so that its rider spot is under your feet.
                float sz = Mathf.Max(0.001f, size);
                Quaternion rot = Quaternion.LookRotation(heading, Vector3.up);
                shape.Ride(new Vector3(feet.x, targetY, feet.z) - rot * (spot * sz), heading, sz);
            }

            sprayTimer -= dt;
            if (sprayTimer <= 0f)
            {
                sprayTimer = 0.05f;
                Fx.Burst(new Vector3(feet.x, groundY, feet.z) - heading * (0.5f + lift * 0.3f) + Vector3.up * 0.1f, Info, 2, 1.5f + speed * 0.08f, false, 0.07f);
            }
        }

        /// <summary>Sliding on after letting go, slowing down; look to curve it, WASD nudges it.</summary>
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
