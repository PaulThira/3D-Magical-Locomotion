using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// DARKNESS - Shadow Phase.
    /// You dissolve into shadow: the world dims and walls do not stop you. Gravity still holds you
    /// (only Air can fly): you glide along the ground and pass straight through walls, trees and
    /// rocks (hold the trigger to rush). Low steps are climbed, the floor carries you, and walking off
    /// an edge makes you fall. The drawback: you can only take form again (switch element) in open space.
    /// </summary>
    public class ShadowPhase : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Darkness;

        const float DriftSpeed = 3.2f;
        const float RushSpeed = 7f;
        const float JumpSpeed = 4f;
        const float StepHeight = 0.5f;   // ledges lower than this are stepped onto, higher ones are passed through
        float smokeTimer;
        bool insideLast;
        bool grounded;

        public override bool CanExit => !L.BodyOverlapsWorld();
        public override bool KeepsStateOnWrap => true; // nothing aimed at the world, stay in shadow form

        public override void Enter()
        {
            L.Controller.enabled = false;
            L.Velocity *= 0.3f;
            grounded = L.Grounded;
            Fx.SetTint(new Color(0.12f, 0.02f, 0.16f, 0.38f));
            Fx.Burst(L.Rig.BodyCenter, Info, 70, 1.5f, false, 0.25f);
        }

        public override void Exit()
        {
            L.Controller.enabled = true;
            Fx.SetTint(Color.clear);
            Fx.Burst(L.Rig.BodyCenter, Info, 50, 1.5f, false, 0.25f);
        }

        public override void Tick(float dt)
        {
            // Horizontal drift (walls do not stop it), normal gravity vertically.
            float speed = L.CastHeld ? RushSpeed : DriftSpeed;
            L.Steer(speed, L.MoveDirFlat().sqrMagnitude > 0.01f ? 3f : 2f, dt);
            if (grounded && L.Input.JumpPressed && !L.Wheel.IsOpen)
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

            smokeTimer -= dt;
            if (smokeTimer <= 0f)
            {
                smokeTimer = 0.04f;
                Fx.Burst(L.Rig.BodyCenter + Random.insideUnitSphere * 0.4f, Info, 2, 0.3f, false, 0.35f);
            }

            // Feel the walls you are passing through.
            bool inside = L.BodyOverlapsWorld();
            if (inside && Time.frameCount % 5 == 0) Haptic(0.2f, 0.04f, false);
            if (inside != insideLast) Fx.SetTint(inside ? new Color(0.06f, 0f, 0.08f, 0.62f) : new Color(0.12f, 0.02f, 0.16f, 0.38f));
            insideLast = inside;
        }
    }
}
