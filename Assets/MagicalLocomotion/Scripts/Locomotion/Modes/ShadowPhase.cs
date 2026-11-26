using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// DARKNESS - Shadow Phase.
    /// You dissolve into shadow: the world dims, gravity no longer holds you and solid matter does
    /// not stop you. Drift slowly wherever you look (hold the trigger to rush). The drawback:
    /// you can only take form again (switch element) in open space.
    /// </summary>
    public class ShadowPhase : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Darkness;

        const float DriftSpeed = 3.2f;
        const float RushSpeed = 7f;
        float smokeTimer;
        bool insideLast;

        public override bool CanExit => !L.BodyOverlapsWorld();

        public override void Enter()
        {
            L.Controller.enabled = false;
            L.Velocity *= 0.3f;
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
            float speed = L.CastHeld ? RushSpeed : DriftSpeed;
            Vector3 target = L.MoveDir3D() * speed;
            L.Velocity = Vector3.Lerp(L.Velocity, target, MagicBuild.ExpLerp(target.sqrMagnitude > 0.01f ? 3f : 2f, dt));
            L.Integrate(dt);

            // Keep the shadow inside the world.
            Vector3 p = L.transform.position;
            if (p.y < -8f || p.y > 70f) L.transform.position = new Vector3(p.x, Mathf.Clamp(p.y, -8f, 70f), p.z);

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
