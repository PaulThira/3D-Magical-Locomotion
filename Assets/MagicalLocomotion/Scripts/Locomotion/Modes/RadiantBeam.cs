using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// LIGHT - Radiant Beam.
    /// Perfectly steady and predictable. Pull the trigger to cast a beam of light onto any surface;
    /// keep holding and you glide along that straight line at constant speed, untouched by gravity.
    /// Let go to stop and drop gently.
    /// </summary>
    public partial class RadiantBeam : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Light;

        const float Range = 45f;
        const float GlideSpeed = 12f;
        const float Warmup = 0.25f;

        LineRenderer beam, halo;
        Vector3 anchor;
        bool beaming;
        float beamTime;
        float hover;
        float fizzle;
        Vector3 fizzleEnd;

        protected override void OnSetup()
        {
            var add = MagicMaterials.Additive();
            halo = WorldLine("Light Beam Halo", add, 0.14f, new Color(Info.GlowColor.r, Info.GlowColor.g, Info.GlowColor.b, 0.35f));
            beam = WorldLine("Light Beam", add, 0.035f, Color.white);
            SetupPrism();
            SetupNuclear();
        }

        public override void Enter() { EnterPrism(); EnterNuclear(); }
        public override void Exit() { StopBeam(); fizzle = 0f; ExitPrism(); ExitNuclear(); }

        public override void Tick(float dt)
        {
            if (PrismTick(dt)) return;
            NuclearTick();

            if (L.CastPressed) TryStartBeam();
            if (beaming && !L.CastHeld) StopBeam();

            if (beaming)
            {
                beamTime += dt;
                Vector3 body = L.Rig.BodyCenter;
                Vector3 to = anchor - body;
                float dist = to.magnitude;
                if (beamTime < Warmup)
                {
                    // Brief stillness while the light gathers.
                    L.Velocity = Vector3.Lerp(L.Velocity, Vector3.zero, MagicBuild.ExpLerp(10f, dt));
                }
                else if (dist > 1.1f)
                {
                    float ease = MagicBuild.Smooth01((beamTime - Warmup) / 0.3f);
                    L.Velocity = to / dist * GlideSpeed * ease;
                }
                else
                {
                    L.Velocity = Vector3.zero;
                    hover = 0.35f;
                }
                if (Time.frameCount % 3 == 0) Fx.Streak(L.AimOrigin, anchor, Info, 3, 0.05f);
                DrawBeam(L.AimOrigin, anchor, 1f);
                L.Integrate(dt);

                // Blocked by something on the way: stop cleanly.
                if (beamTime > Warmup + 0.1f && (L.LastFlags & CollisionFlags.Sides) != 0 && dist < 2.5f) StopBeam();
                return;
            }

            if (hover > 0f)
            {
                hover -= dt;
                L.Velocity = Vector3.Lerp(L.Velocity, Vector3.zero, MagicBuild.ExpLerp(6f, dt));
                L.Integrate(dt);
                return;
            }

            // Like BaseStride, but Space (A) does not jump: it aims the prism dash.
            L.Steer(4.2f, L.Grounded ? 12f : 12f * 0.35f, dt);
            if (!AllowAdvanced) L.TryJump(5f); // a spell's basic movement: Space jumps, the prism belongs to the other element
            L.ApplyGravity(Info.GravityScale, dt);
            L.Integrate(dt);

            if (fizzle > 0f)
            {
                fizzle -= dt;
                DrawBeam(L.AimOrigin, fizzleEnd, fizzle / 0.25f);
                if (fizzle <= 0f) { beam.gameObject.SetActive(false); halo.gameObject.SetActive(false); }
            }
        }

        void TryStartBeam()
        {
            L.Staff.Pulse();
            if (L.AimRaycast(Range, out RaycastHit hit))
            {
                anchor = hit.point + hit.normal * 0.6f;
                beaming = true;
                beamTime = 0f;
                fizzle = 0f;
                beam.gameObject.SetActive(true);
                halo.gameObject.SetActive(true);
                Fx.Burst(hit.point, Info, 40, 2f);
                Haptic(0.5f, 0.1f);
            }
            else
            {
                // Nothing to anchor to: the beam fades into the sky.
                fizzleEnd = L.AimOrigin + L.AimDir * Range;
                fizzle = 0.25f;
                beam.gameObject.SetActive(true);
                halo.gameObject.SetActive(true);
                Haptic(0.15f, 0.05f);
            }
        }

        void StopBeam()
        {
            if (!beaming) return;
            beaming = false;
            L.Velocity *= 0.3f;
            beam.gameObject.SetActive(false);
            halo.gameObject.SetActive(false);
        }

        void DrawBeam(Vector3 a, Vector3 b, float strength)
        {
            float pulse = 1f + 0.25f * Mathf.Sin(Time.time * 18f);
            beam.widthMultiplier = 0.035f * pulse * strength;
            halo.widthMultiplier = 0.14f * pulse * strength;
            MagicBuild.SetPoints(beam, new[] { a, b });
            MagicBuild.SetPoints(halo, new[] { a, b });
        }
    }
}
