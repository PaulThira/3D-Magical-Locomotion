using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// VEHICLES - a custom spell's trigger move when its creator picked a 3D SHAPE in the Spell Creator's LOOK
    /// tab. Each shape has its own way of moving you; all are drawn as glowing cages so you can see them
    /// from inside, in the spell's colours, and the vehicle's size makes it faster and bigger.
    ///
    ///   Ball   (sphere):  ROLLING ORB. Hold the trigger: you roll inside a ball where you look (or where the
    ///                     stick points). It keeps its momentum, speeds up downhill, bounces off walls; Space hops.
    ///   Pod    (capsule): SKY POD. Hold the trigger: the pod lifts off and flies where you look. Stick forward /
    ///                     back = faster / hover, sideways = strafe, Space / Ctrl (A / B) = climb / sink.
    ///                     Let go and you drop out, keeping your speed.
    ///   Tunnel (tube):    TUNNEL DASH. Press the trigger: a tube shoots out where you look (stopping short of
    ///                     walls) and pulls you through it fast. Keep holding to chain the next tube.
    ///   Board  (disc):    HOVER DISC. Hold the trigger: you skim on a disc above the ground, drifting round
    ///                     corners as you look. Stick forward / back = boost / brake, Space hops.
    ///   Lift   (cube):    CUBE LAUNCH. Hold V: a cube appears under your feet and launches you into the air, with
    ///                     a shockwave in the spell's colours below you (see Launch). Land holding V to launch
    ///                     again; let go for the finisher.
    /// Let go of the trigger and the vehicle rolls on by itself and fades (<see cref="BlastShape"/>).
    /// </summary>
    public class VehicleRide : ElementLocomotion
    {
        public static float BallSpeed = 18f, PodSpeed = 15f, TunnelSpeed = 34f, BoardSpeed = 17f;
        public static float TunnelLength = 22f, HoverHeight = 0.5f;

        const float StrideSpeed = 5f;
        const float FormSeconds = 0.35f;

        MagicElement element = MagicElement.Water;
        public override MagicElement Element => element;
        public override bool KeepsStateOnWrap => true;

        int kind = SpellSketch.Ball;
        float size = 1f;
        Color colour = Color.white;
        Material lineMat, shellMat, solidMat, tubeMat;
        Color[] colours = { Color.white };   // the spell's element colours, first to last
        Gradient lineGradient = new Gradient();
        Texture2D gradientTex;

        // The vehicle being ridden (a BlastShape, so it rolls on and fades when let go).
        BlastShape shape;
        Transform spin;
        bool riding;
        /// <summary>Riding, or a tube dash still carrying you.</summary>
        public override bool AdvancedBusy => riding || tubeBody != null;
        float form, rideTime, hapticTimer, fxTimer, bounceTimer;
        Vector3 heading = Vector3.forward;
        float spinAngle;

        // The next vehicle, built ahead of time and hidden, so pressing the trigger only has to show it.
        BlastShape spare;
        Transform spareSpin;
        float spareTimer;

        // Tunnel: the tube being dashed through.
        Transform tubeBody;
        Vector3 tubeStart, tubeDir;
        float tubeLength, tubeAt, tubeGrow, tunnelCooldown;

        /// <summary>How solid the shapes' gradient shells look (0 = clear, 1 = solid; you can still see out at this).</summary>
        public static float ShellAlpha = 0.85f;
        /// <summary>How solid the tube's gradient skin is while you dash through it.</summary>
        public static float TubeAlpha = 0.85f;

        protected override void OnSetup()
        {
            lineMat = MagicMaterials.Additive();
            shellMat = MagicMaterials.Lit(Color.white, 0.8f);
            MagicMaterials.MakeTransparent(shellMat, false);
            tubeMat = MagicMaterials.Lit(Color.white, 0.8f);
            MagicMaterials.MakeTransparent(tubeMat, false); // (two-sided: seen from inside too)
            solidMat = MagicMaterials.Lit(Color.white, 0.6f);
        }

        /// <summary>Takes a spell's vehicle: its kind and size from the sketch, colours from the spell.</summary>
        public void Configure(CustomSpell spell, SpellSketch sketch)
        {
            element = spell.A;
            UseInfo(spell.BuildInfo(spell.A));
            kind = sketch.Vehicle;
            size = sketch.VehicleScale;
            colour = Color.Lerp(spell.GlowColor, ElementDatabase.Get(spell.A).Color, 0.4f);

            // Every element's colour, as a gradient over the whole vehicle.
            colours = SpellColours.Of(spell);
            lineGradient = SpellColours.LineGradient(colours);
            gradientTex = SpellColours.Texture(colours, gradientTex);
            MagicMaterials.SetColor(shellMat, new Color(1f, 1f, 1f, ShellAlpha));
            SpellColours.UseGradient(shellMat, gradientTex);
            MagicMaterials.SetColor(tubeMat, new Color(1f, 1f, 1f, TubeAlpha));
            SpellColours.UseGradient(tubeMat, gradientTex);
            MagicMaterials.SetColor(solidMat, Color.white);
            SpellColours.UseGradient(solidMat, gradientTex);
            DropSpare();     // its colours or size changed
            PrepareSpare();
        }

        /// <summary>The prebuilt vehicle if there is one (shown now), otherwise a new one.</summary>
        BlastShape TakeVehicle(out Transform spinner)
        {
            if (spare == null) return BuildVehicle(kind, out spinner);
            var s = spare;
            spinner = spareSpin;
            spare = null;
            spareSpin = null;
            if (spinner != null) spinner.localRotation = Quaternion.identity;
            s.gameObject.SetActive(true);
            spareTimer = 0.4f; // build the next one a little after this ride ends, not right now
            return s;
        }

        /// <summary>Builds the next vehicle, hidden (not for the tunnel: each tube is built for its own length).</summary>
        void PrepareSpare()
        {
            if (spare != null || kind == SpellSketch.Tunnel || kind <= SpellSketch.NoVehicle || lineMat == null) return;
            spare = BuildVehicle(kind, out spareSpin);
            spare.gameObject.SetActive(false);
        }

        void DropSpare()
        {
            if (spare != null) Object.Destroy(spare.gameObject);
            spare = null;
            spareSpin = null;
        }

        /// <summary>
        /// A glowing cage line in the element colours: the whole gradient along it, or with <paramref name="t"/>
        /// (0..1) the one colour at that point of the gradient.
        /// </summary>
        LineRenderer CageLine(string name, Transform parent, float width, float t = -1f, bool loop = false)
        {
            var lr = MagicBuild.Line(name, parent, lineMat, width, colour, false, loop);
            lr.numCapVertices = 0;     // thin glowing lines: rounded caps and corners only add vertices
            lr.numCornerVertices = 0;
            if (t < 0f) lr.colorGradient = lineGradient;
            else MagicBuild.SetLineColor(lr, SpellColours.At(colours, t));
            return lr;
        }

        /// <summary>Speed factor from the vehicle's size and the spell's speed.</summary>
        float SpeedFactor => Mathf.Sqrt(size) * Mathf.Lerp(0.85f, 1.3f, Mathf.Clamp01(Info.Speed));

        public override void Enter()
        {
            riding = false;
            tubeBody = null;
            tunnelCooldown = 0f;
        }

        public override void Exit()
        {
            if (riding) EndRide();
            EndTube();
        }

        public override void Tick(float dt)
        {
            bounceTimer -= dt;
            if (!riding && spare == null && (spareTimer -= dt) <= 0f) PrepareSpare(); // the next vehicle, built while you walk
            if (kind == SpellSketch.Tunnel) TunnelTick(dt);
            else
            {
                bool want = L.ShapeHeld;
                if (want && !riding) StartRide();
                if (!want && riding) EndRide();
                if (riding)
                {
                    rideTime += dt;
                    form = Mathf.MoveTowards(form, 1f, dt / FormSeconds);
                    switch (kind)
                    {
                        case SpellSketch.Ball: Ball(dt); break;
                        case SpellSketch.Pod: Pod(dt); break;
                        case SpellSketch.Lift: LiftBox(dt); break;
                        default: Board(dt); break;
                    }
                }
                else BaseStride(StrideSpeed, 10f, 5f, dt);
                if (riding) ApplySway(dt);
                L.Integrate(dt);
                if (riding) PlaceVehicle(dt);
            }

            hapticTimer -= dt;
            if ((riding || tubeBody != null) && hapticTimer <= 0f)
            {
                hapticTimer = 0.12f;
                float v = new Vector3(L.Velocity.x, 0f, L.Velocity.z).magnitude;
                Haptic(0.08f + Mathf.Clamp01(v / 30f) * 0.3f, 0.08f);
            }
        }

        // ================================================================== start / end

        void StartRide()
        {
            riding = true;
            ResetSway();
            form = 0f;
            rideTime = 0f;
            spinAngle = 0f;
            heading = Flat(L.Rig.Head.forward);
            if (heading == Vector3.zero) heading = Vector3.forward;
            shape = TakeVehicle(out spin);
            if (kind == SpellSketch.Lift) { Launch(); return; } // the cube is a launch pad, not something you sit in
            PlaceVehicle(0f);
            L.Staff.Pulse();
            Fx.Burst(L.Rig.BodyCenter, Info, 40, 3f, true, 0.1f);
            Haptic(0.6f, 0.12f);
            Haptic(0.6f, 0.12f, false);
            if (kind == SpellSketch.Pod) L.Velocity.y = Mathf.Max(L.Velocity.y, 4f); // lift off
        }

        void EndRide()
        {
            riding = false;
            if (shape != null)
            {
                Vector3 v = L.Velocity;
                shape.Release(kind == SpellSketch.Ball ? v : v * 0.5f);
            }
            shape = null;
            spin = null;
            Fx.Burst(L.Rig.BodyCenter, Info, 30, 3f, true, 0.1f);
            Haptic(0.4f, 0.1f);
        }

        /// <summary>Puts the ridden vehicle around / under you, growing in as it forms.</summary>
        void PlaceVehicle(float dt)
        {
            if (shape == null) return;
            Vector3 v = L.Velocity;
            Vector3 hv = new Vector3(v.x, 0f, v.z);
            if (kind == SpellSketch.Pod)
            {
                // The pod points where it flies, nose up or down with the climb.
                Vector3 dir = v.sqrMagnitude > 1f ? v.normalized : heading;
                if (Flat(dir) == Vector3.zero) dir = heading;
                shape.Ride(L.Rig.Feet, dir, Mathf.Max(0.01f, MagicBuild.Smooth01(form)));
                return;
            }
            if (hv.sqrMagnitude > 0.25f) heading = hv.normalized;
            shape.Ride(L.Rig.Feet, heading, Mathf.Max(0.01f, MagicBuild.Smooth01(form)));
            if (kind == SpellSketch.Ball && spin != null)
            {
                // Roll: turn by the distance covered over the radius.
                spinAngle += hv.magnitude * dt / BallRadius * Mathf.Rad2Deg;
                spin.localRotation = Quaternion.AngleAxis(spinAngle, Vector3.right);
            }
        }

        // ================================================================== ball

        float BallRadius => 1.3f * size;

        void Ball(float dt)
        {
            // Roll where the stick points, or where you look.
            Vector3 dir = L.MoveDirFlat();
            if (dir.sqrMagnitude < 0.04f) dir = Flat(L.Rig.Head.forward);
            float max = BallSpeed * SpeedFactor;
            Vector3 hv = new Vector3(L.Velocity.x, 0f, L.Velocity.z);
            // Momentum: it picks up speed slowly and keeps it (a little more when grounded).
            hv = Vector3.MoveTowards(hv, dir * max, (L.Grounded ? 9f : 3f) * RideAccel * dt);

            // Downhill: gravity along the slope speeds it up, uphill slows it down.
            if (L.Grounded && Physics.Raycast(L.Rig.Feet + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1.2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(L.transform))
            {
                Vector3 slope = Vector3.ProjectOnPlane(Vector3.down, hit.normal);
                hv += new Vector3(slope.x, 0f, slope.z) * (MagicLocomotion.Gravity * 1.4f * dt);
            }
            hv = Vector3.ClampMagnitude(hv, max * 1.6f);
            L.Velocity.x = hv.x;
            L.Velocity.z = hv.z;
            L.ApplyGravity(Info.GravityScale, dt);
            L.TryJump(6f);
            Trail(L.Rig.Feet + Vector3.up * 0.1f, hv.magnitude, dt);
        }

        // ================================================================== pod

        void Pod(float dt)
        {
            var input = L.Input;
            bool wheel = L.Wheel.IsOpen;
            Vector3 look = L.Rig.Head.forward;
            Vector3 right = Vector3.Cross(Vector3.up, Flat(look) == Vector3.zero ? heading : Flat(look));
            float throttle = wheel ? 1f : 1f + 0.4f * Mathf.Max(0f, input.Move.y) - Mathf.Max(0f, -input.Move.y);
            float climb = wheel ? 0f : (input.JumpHeld ? 1f : 0f) - (input.DescendHeld ? 1f : 0f) + input.Vertical;
            float strafe = wheel ? 0f : input.Move.x;
            Vector3 target = look * (PodSpeed * SpeedFactor * Mathf.Max(0f, throttle))
                + right * (strafe * 5f) + Vector3.up * (climb * 7f);
            // Lift off first, then a gentle bob while it hovers.
            if (rideTime < 0.5f) target += Vector3.up * 5f * (1f - rideTime / 0.5f);
            target += Vector3.up * (Mathf.Sin(rideTime * 2.2f) * 0.4f);
            // The gravity element: a heavy pod sinks (Earth 1.6: -1.5 m/s), a light one drifts up (Air 0.2: +2 m/s).
            target += Vector3.down * ((Info.GravityScale - 1f) * 2.5f);
            L.Velocity = Vector3.Lerp(L.Velocity, target, MagicBuild.ExpLerp(2.5f * RideAccel, dt));
            Trail(L.Rig.BodyCenter - L.Velocity.normalized * 1.6f * size, L.Velocity.magnitude, dt);
        }

        // ================================================================== lift box

        // CUBE LAUNCH: holding V, the cube appears under your feet as a launch pad and propels you into the air,
        // with a shockwave in the spell's colours below you. Land while still holding and it launches you again.
        //   speed element        = how hard it launches (with the cube's size),
        //   acceleration element = how quickly the push builds up (a short sharp kick, or a longer shove),
        //   gravity element      = your arc: a light one (Air) hangs in the air for long, a heavy one (Earth) comes
        //                          back down fast (the launch is scaled so the height stays about 20-30 m),
        //   steadiness element   = how much you sway in the air (see ApplySway).
        public static float LaunchUp = 15f, LaunchForward = 8f, ShockwaveRadius = 7f;
        float LiftHalf => 0.9f * size;
        float LiftHeight => 2.2f * size;

        float launchLeft, launchRate, sinceLaunch;
        Vector3 launchTarget;

        /// <summary>The cube under your feet, the shockwave below it, and the push into the air.</summary>
        void Launch()
        {
            Vector3 feet = L.Rig.Feet;
            Vector3 look = Flat(L.Rig.Head.forward);
            if (look != Vector3.zero) heading = look.normalized;

            // The launch pad: the cube with its top at your feet, fading away behind you.
            if (shape == null) shape = TakeVehicle(out spin);
            if (shape != null)
            {
                shape.Ride(new Vector3(feet.x, feet.y - LiftHeight, feet.z), heading, 1f);
                shape.Release(Vector3.zero, 0.5f);
                shape = null;
                spin = null;
            }
            float ground = GroundBelow(feet, feet.y);
            ColourShockwave.Create(new Vector3(feet.x, Mathf.Min(ground, feet.y) + 0.05f, feet.z), ShockwaveRadius * Mathf.Sqrt(size), colours, 0.85f);

            // Speed sets the power; the gravity element is evened out so a light one is not sent 100 m up.
            float g = Mathf.Clamp(Info.GravityScale, 0.3f, 1.6f);
            float up = LaunchUp * SpeedFactor * Mathf.Sqrt(g);
            Vector3 fwd = L.MoveDirFlat();
            if (fwd.sqrMagnitude < 0.04f) fwd = heading;
            launchTarget = Flat(L.Velocity) * 0.5f + fwd.normalized * (LaunchForward * SpeedFactor) + Vector3.up * up;
            // The acceleration element: the push lasts 0.3 s for 1.0, 0.21 s for Electricity's 1.4, 0.5 s for Earth's 0.6.
            float stroke = 0.3f / RideAccel;
            launchLeft = stroke;
            launchRate = (launchTarget - L.Velocity).magnitude / stroke;
            sinceLaunch = 0f;

            L.Staff.Pulse();
            Fx.Burst(feet, Info, 50, 5f, true, 0.14f);
            Haptic(0.8f, 0.15f);
            Haptic(0.8f, 0.15f, false);
        }

        /// <summary>Pushed up, then flying: steer with the stick, the gravity element brings you down; land holding V to launch again.</summary>
        void LiftBox(float dt)
        {
            sinceLaunch += dt;
            if (launchLeft > 0f)
            {
                launchLeft -= dt;
                L.Velocity = Vector3.MoveTowards(L.Velocity, launchTarget, launchRate * dt);
                Trail(L.Rig.Feet - Vector3.up * 0.1f, L.Velocity.magnitude, dt);
                return;
            }
            if (L.Grounded && sinceLaunch > 0.3f)
            {
                Launch(); // landed still holding V: the next cube
                return;
            }
            Vector3 hv = Flat(L.Velocity);
            Vector3 dir = L.Wheel.IsOpen ? Vector3.zero : L.MoveDirFlat();
            if (dir.sqrMagnitude > 0.04f)
                hv = Vector3.MoveTowards(hv, dir.normalized * Mathf.Max(hv.magnitude, LaunchForward * SpeedFactor), 6f * RideAccel * dt);
            L.Velocity.x = hv.x;
            L.Velocity.z = hv.z;
            L.ApplyGravity(Info.GravityScale, dt);
            Trail(L.Rig.Feet, hv.magnitude, dt);
        }

        // ================================================================== board

        void Board(float dt)
        {
            var input = L.Input;
            bool wheel = L.Wheel.IsOpen;
            float boost = wheel ? 1f : 1f + 0.35f * Mathf.Max(0f, input.Move.y) - 0.6f * Mathf.Max(0f, -input.Move.y);
            float speed = BoardSpeed * SpeedFactor * boost;

            // Drift: the board carries its own direction and turns toward where you look only gradually.
            Vector3 hv = new Vector3(L.Velocity.x, 0f, L.Velocity.z);
            Vector3 dir = hv.sqrMagnitude > 1f ? hv.normalized : heading;
            Vector3 look = Flat(L.Rig.Head.forward);
            if (look != Vector3.zero) dir = Vector3.Slerp(dir, look, MagicBuild.ExpLerp(1.8f, dt)).normalized;
            float s = Mathf.MoveTowards(hv.magnitude, speed, 10f * RideAccel * dt);
            Vector3 side = Vector3.Cross(Vector3.up, dir) * ((wheel ? 0f : input.Move.x) * 3f);
            hv = dir * s + side;
            L.Velocity.x = hv.x;
            L.Velocity.z = hv.z;

            // Hover: a spring holds you above the ground; above it you fall back down.
            Vector3 feet = L.Rig.Feet;
            float ground = GroundBelow(feet, feet.y - 5f);
            float target = ground + HoverHeight;
            if (feet.y < target + 0.4f && L.Velocity.y <= 0.5f)
                L.Velocity.y = Mathf.Clamp((target - feet.y) * 8f, -6f, 8f);
            else
                L.ApplyGravity(Info.GravityScale, dt);
            if (!wheel && input.JumpPressed && feet.y < target + 0.5f) L.Velocity.y = 7f;
            Trail(feet, s, dt);
        }

        // ================================================================== tunnel

        void TunnelTick(float dt)
        {
            tunnelCooldown -= dt;
            if (tubeBody == null && L.ShapeHeld && tunnelCooldown <= 0f) StartTube();

            if (tubeBody != null)
            {
                tubeGrow = Mathf.MoveTowards(tubeGrow, 1f, dt / 0.25f);
                tubeBody.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, MagicBuild.Smooth01(tubeGrow)));
                // Pulled through: slow at the mouth, fast in the middle.
                // Up to full speed over 3 m from the mouth (shorter for a quick acceleration element).
                float speed = TunnelSpeed * SpeedFactor * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(tubeAt * RideAccel / 3f));
                L.Velocity = tubeDir * speed + SwayVelocity(tubeDir, dt); // an unsteady ride rocks inside the tube
                Vector3 before = L.Rig.Feet;
                L.Integrate(dt);
                float moved = Vector3.Dot(L.Rig.Feet - before, tubeDir);
                tubeAt += Mathf.Max(0f, moved);
                bool blocked = moved < speed * dt * 0.3f && tubeAt > 0.5f;
                if (tubeAt >= tubeLength || blocked)
                {
                    EndTube();
                    // Out of the far end: keep some speed, and chain the next tube if the trigger is still held.
                    L.Velocity = tubeDir * (speed * 0.45f);
                    tunnelCooldown = 0.15f;
                    if (L.ShapeHeld && !blocked) StartTube();
                }
                Trail(L.Rig.BodyCenter, speed, dt);
            }
            else
            {
                BaseStride(StrideSpeed, 10f, 5f, dt);
                L.Integrate(dt);
            }
        }

        void StartTube()
        {
            // Where you look, but never steeper than 60 degrees up or down.
            Vector3 look = L.Rig.Head.forward;
            Vector3 flat = Flat(look);
            if (flat == Vector3.zero) flat = heading;
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) * Mathf.Rad2Deg, -60f, 60f);
            tubeDir = Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, flat)) * flat;
            heading = flat;

            tubeStart = L.Rig.Feet;
            Vector3 centre = L.Rig.BodyCenter;
            tubeLength = TunnelLength * size;
            if (Physics.SphereCast(centre, 0.4f, tubeDir, out RaycastHit hit, tubeLength, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(L.transform))
                tubeLength = Mathf.Max(3f, hit.distance - 0.8f);
            tubeAt = 0f;
            tubeGrow = 0f;

            shape = BuildTube(tubeLength, out tubeBody);
            shape.Ride(centre, tubeDir, 1f);
            L.Staff.Pulse();
            Fx.Burst(centre, Info, 40, 4f, true, 0.1f);
            Haptic(0.7f, 0.1f);
            Haptic(0.7f, 0.1f, false);
        }

        void EndTube()
        {
            if (tubeBody == null) return;
            if (shape != null) shape.Release(Vector3.zero, 0.25f); // gone quickly, so chained tubes don't pile up
            shape = null;
            tubeBody = null;
            Fx.Burst(L.Rig.BodyCenter, Info, 30, 3f, true, 0.1f);
        }

        // ================================================================== looks

        /// <summary>A glowing cage for each vehicle, built around its origin at your feet (+Z forward).</summary>
        BlastShape BuildVehicle(int k, out Transform spinner)
        {
            var root = new GameObject(SpellSketch.VehicleMoves[k]);
            var s = root.AddComponent<BlastShape>();
            spinner = null;
            float w = 0.035f * Mathf.Sqrt(size);
            switch (k)
            {
                case SpellSketch.Ball:
                {
                    float r = BallRadius;
                    spinner = new GameObject("Spin").transform;
                    spinner.SetParent(root.transform, false);
                    var centre = new GameObject("Centre").transform;
                    centre.SetParent(root.transform, false);
                    centre.localPosition = new Vector3(0f, r, 0f);
                    spinner.SetParent(centre, false);
                    for (int i = 0; i < 4; i++) Ring(spinner, Vector3.zero, Quaternion.Euler(0f, i * 45f, 0f), r, w);
                    Ring(spinner, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), r, w);
                    Shell(PrimitiveType.Sphere, spinner, Vector3.zero, Vector3.one * (2f * r));
                    break;
                }
                case SpellSketch.Pod:
                {
                    // A capsule lying along Z around your body.
                    float r = 1.0f * size, half = 1.6f * size;
                    var body = new GameObject("Body").transform;
                    body.SetParent(root.transform, false);
                    body.localPosition = new Vector3(0f, 0.9f, 0f);
                    for (int i = -3; i <= 3; i++)
                    {
                        float z = i / 3f * half;
                        float cap = Mathf.Max(0f, Mathf.Abs(z) - (half - r));
                        float rr = Mathf.Sqrt(Mathf.Max(0.01f, r * r - cap * cap));
                        Ring(body, new Vector3(0f, 0f, z), Quaternion.identity, rr, w, (z + half) / (2f * half)); // back to front
                    }
                    for (int j = 0; j < 6; j++)
                    {
                        float a = j * 60f * Mathf.Deg2Rad;
                        var pts = new Vector3[13];
                        for (int i = 0; i < pts.Length; i++)
                        {
                            float z = Mathf.Lerp(-half, half, i / 12f);
                            float cap = Mathf.Max(0f, Mathf.Abs(z) - (half - r));
                            float rr = Mathf.Sqrt(Mathf.Max(0f, r * r - cap * cap));
                            pts[i] = new Vector3(Mathf.Sin(a) * rr, Mathf.Cos(a) * rr, z);
                        }
                        MagicBuild.SetPoints(CageLine("Rib", body, w), pts);
                    }
                    var shell = Shell(PrimitiveType.Capsule, body, Vector3.zero, new Vector3(2f * r, half, 2f * r));
                    shell.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    // The engine glow at the back.
                    Ring(body, new Vector3(0f, 0f, -half - 0.05f), Quaternion.identity, r * 0.45f, w * 2.5f, 0f);
                    break;
                }
                case SpellSketch.Lift:
                {
                    // A glowing box around you with a solid floor under your feet.
                    float h = LiftHalf, top = LiftHeight;
                    var c = new Vector3[8];
                    for (int i = 0; i < 8; i++)
                        c[i] = new Vector3((i & 1) == 0 ? -h : h, (i & 2) == 0 ? 0f : top, (i & 4) == 0 ? -h : h);
                    int[,] edges = { { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };
                    for (int e = 0; e < 12; e++)
                        MagicBuild.SetPoints(CageLine("Edge", root.transform, w * 1.3f, Mathf.Approximately(c[edges[e, 0]].y, c[edges[e, 1]].y) ? c[edges[e, 0]].y / top : -1f), new[] { c[edges[e, 0]], c[edges[e, 1]] });
                    Shell(PrimitiveType.Cube, root.transform, new Vector3(0f, top * 0.5f, 0f), new Vector3(2f * h, top, 2f * h));
                    var floor = MagicBuild.Primitive(PrimitiveType.Cube, "Floor", root.transform,
                        new Vector3(0f, -0.05f, 0f), new Vector3(2f * h, 0.1f, 2f * h), solidMat, false);
                    MagicBuild.NoShadows(floor);
                    break;
                }
                default:
                {
                    // A disc under your feet with a glowing rim.
                    float r = 0.85f * size;
                    var disc = MagicBuild.Primitive(PrimitiveType.Cylinder, "Disc", root.transform,
                        new Vector3(0f, -0.06f, 0f), new Vector3(2f * r, 0.035f, 2f * r), solidMat, false);
                    MagicBuild.NoShadows(disc);
                    Ring(root.transform, new Vector3(0f, -0.06f, 0f), Quaternion.Euler(90f, 0f, 0f), r * 1.02f, w * 1.6f);
                    Ring(root.transform, new Vector3(0f, -0.25f, 0f), Quaternion.Euler(90f, 0f, 0f), r * 0.7f, w);
                    break;
                }
            }
            return s;
        }

        /// <summary>An open glowing tube along +Z from the origin, <paramref name="length"/> long.</summary>
        BlastShape BuildTube(float length, out Transform body)
        {
            var root = new GameObject("Tunnel Dash");
            var s = root.AddComponent<BlastShape>();
            body = new GameObject("Tube").transform;
            body.SetParent(root.transform, false);
            body.localScale = new Vector3(1f, 1f, 0.01f);
            float r = 1.4f * size, w = 0.04f * Mathf.Sqrt(size);
            int rings = Mathf.Max(3, Mathf.RoundToInt(length / 3f)); // a ring every ~3 m
            for (int i = 0; i <= rings; i++)
                Ring(body, new Vector3(0f, 0f, length * i / rings), Quaternion.identity, r, i == 0 || i == rings ? w * 2f : w, i / (float)rings); // the colours run along the tube
            for (int j = 0; j < 6; j++)
            {
                float a = j * 60f * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f);
                MagicBuild.SetPoints(CageLine("Rail", body, w * 0.7f), new[] { p, p + Vector3.forward * length });
            }
            // The skin: a gradient cylinder along the tube (the cylinder's height runs along z, and so do the
            // colours, first element at the mouth), TubeAlpha solid, just inside the rings.
            var skin = MagicBuild.Primitive(PrimitiveType.Cylinder, "Skin", body, new Vector3(0f, 0f, length * 0.5f),
                new Vector3(2f * r * 0.98f, length * 0.5f, 2f * r * 0.98f), tubeMat, false);
            skin.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MagicBuild.NoShadows(skin);
            return s;
        }

        void Ring(Transform parent, Vector3 pos, Quaternion rot, float radius, float width, float t = -1f)
        {
            var lr = CageLine("Ring", parent, width, t, true);
            lr.transform.localPosition = pos;
            lr.transform.localRotation = rot;
            MagicBuild.SetPoints(lr, MagicBuild.Circle(radius, 24));
        }

        GameObject Shell(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = MagicBuild.Primitive(type, "Shell", parent, pos, scale, shellMat, false);
            MagicBuild.NoShadows(go);
            return go;
        }

        void Trail(Vector3 at, float speed, float dt)
        {
            fxTimer -= dt;
            if (fxTimer > 0f || speed < 1f) return;
            fxTimer = 0.05f;
            Fx.Burst(at, Info, 2, 1.5f + speed * 0.06f, false, 0.07f);
        }

        // ================================================================== physics

        /// <summary>Bounces the ball off walls.</summary>
        public override void OnControllerHit(ControllerColliderHit hit)
        {
            if (!riding || kind != SpellSketch.Ball || hit.normal.y > 0.5f || bounceTimer > 0f) return;
            Vector3 hv = new Vector3(L.Velocity.x, 0f, L.Velocity.z);
            Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            if (Vector3.Dot(hv, n) >= -1f) return;
            hv = Vector3.Reflect(hv, n) * 0.65f;
            L.Velocity.x = hv.x;
            L.Velocity.z = hv.z;
            bounceTimer = 0.2f;
            Fx.Burst(hit.point, Info, 20, 3f, true, 0.08f);
            Haptic(0.8f, 0.1f);
        }

        /// <summary>Height of the ground below p (ignoring the player), or fallback if there is none.</summary>
        float GroundBelow(Vector3 p, float fallback, float distance = 30f) => ProbeGround(p, fallback, distance);
    }
}
