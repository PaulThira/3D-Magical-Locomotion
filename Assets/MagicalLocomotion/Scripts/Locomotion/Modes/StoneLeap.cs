using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// EARTH - Stone Leap.
    /// Slow, heavy and perfectly steady: no sliding, strong gravity, footsteps you can feel.
    /// Hold the trigger to gather the earth beneath you (rumble grows), release to erupt a stone
    /// pillar that launches you in a high arc. Landing shakes the ground.
    /// </summary>
    public class StoneLeap : ElementLocomotion
    {
        public override MagicElement Element => MagicElement.Earth;

        float charge;
        bool charging;
        float rumbleTimer;
        float stepDistance;
        bool wasGrounded = true;
        float fallSpeed;
        Material rockMat;

        protected override void OnSetup()
        {
            rockMat = MagicMaterials.Lit(ElementDatabase.Hex(0xD9A07E), 0.1f);
        }

        public override void Enter() { charge = 0f; charging = false; }

        public override void Tick(float dt)
        {
            // Heavy, immediate, no drift.
            L.Steer(3f, L.Grounded ? 20f : 2f, dt);
            L.ApplyGravity(Info.GravityScale, dt);
            L.TryJump(4.5f);

            if (L.CastPressed && L.Grounded) charging = true;
            if (charging)
            {
                charge = Mathf.MoveTowards(charge, 1f, dt / 1.1f);
                rumbleTimer -= dt;
                if (rumbleTimer <= 0f)
                {
                    rumbleTimer = 0.09f;
                    Haptic(0.15f + 0.6f * charge, 0.09f);
                    Haptic(0.1f + 0.4f * charge, 0.09f, false);
                    Fx.Burst(L.Rig.Feet + Random.insideUnitSphere * 0.3f, Info, 2, 0.6f + charge, true, 0.07f);
                }
                if (!L.CastHeld)
                {
                    if (charge > 0.12f && L.Grounded) Launch();
                    charging = false;
                    charge = 0f;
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

        void Launch()
        {
            Vector3 dir = Flat(L.AimDir);
            if (dir == Vector3.zero) dir = Flat(L.Rig.Head.forward);
            float power = MagicBuild.Smooth01(charge);
            L.Velocity = dir * (3f + 7f * power) + Vector3.up * (7f + 7f * power);
            StonePillar.Spawn(L.Rig.Feet, 0.8f + 1.8f * power, rockMat);
            Fx.Burst(L.Rig.Feet + Vector3.up * 0.2f, Info, 50, 3f, true, 0.12f);
            L.Staff.Pulse();
            Haptic(1f, 0.25f);
            Haptic(1f, 0.25f, false);
            L.Displace(Vector3.up * 0.05f);
        }
    }

    /// <summary>A rock column that erupts from the ground and sinks back.</summary>
    public class StonePillar : MonoBehaviour
    {
        float height, age;
        Vector3 basePos;

        public static void Spawn(Vector3 feet, float height, Material mat)
        {
            var go = new GameObject("Stone Pillar");
            var p = go.AddComponent<StonePillar>();
            p.height = height;
            p.basePos = feet;
            // Main column (top at local y = 0) plus two cracked shards around it.
            var main = MagicBuild.Primitive(PrimitiveType.Cylinder, "Column", go.transform,
                new Vector3(0f, -height * 0.5f, 0f), new Vector3(0.8f, height * 0.5f, 0.8f), mat);
            main.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            for (int i = 0; i < 2; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                var shard = MagicBuild.Primitive(PrimitiveType.Cube, "Shard", go.transform,
                    new Vector3(Mathf.Cos(a) * 0.5f, -height * 0.5f - 0.25f, Mathf.Sin(a) * 0.5f), new Vector3(0.3f, height, 0.3f), mat);
                shard.transform.localRotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), Random.Range(-15f, 15f));
            }
            MagicBuild.NoShadows(go);
            go.transform.position = feet + Vector3.down * 0.1f;
        }

        void Update()
        {
            age += Time.deltaTime;
            float rise = MagicBuild.Smooth01(age / 0.15f);
            float sink = MagicBuild.Smooth01((age - 1.6f) / 1.2f);
            transform.position = basePos + Vector3.up * ((rise - sink) * height * 0.7f - 0.1f);
            if (age > 3f) Destroy(gameObject);
        }
    }
}
