using UnityEngine;
using UnityEngine.Rendering;

namespace MagicalLocomotion
{
    /// <summary>Looping particle emitters that are saved with the scene (play on awake).</summary>
    public static class Emitters
    {
        public struct Settings
        {
            public Color A, B;
            public float Rate, LifeMin, LifeMax, SpeedMin, SpeedMax, SizeMin, SizeMax, Gravity, Noise;
            public ParticleSystemShapeType Shape;
            public Vector3 BoxSize;
            public float Radius;
            public bool Additive;
            public Vector3 Velocity;
            public int Max;
        }

        public static Settings Default(Color a, Color b) => new Settings
        {
            A = a, B = b, Rate = 20f, LifeMin = 1f, LifeMax = 2f, SpeedMin = 0.1f, SpeedMax = 0.5f,
            SizeMin = 0.05f, SizeMax = 0.15f, Shape = ParticleSystemShapeType.Sphere, Radius = 1f,
            BoxSize = Vector3.one, Additive = true, Max = 300, Noise = 0.2f,
        };

        public static ParticleSystem Create(string name, Transform parent, Vector3 position, Settings s)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = s.Max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.LifeMin, s.LifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(s.SpeedMin, s.SpeedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(s.SizeMin, s.SizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(s.A, s.B);
            main.gravityModifier = s.Gravity;

            var emission = ps.emission;
            emission.rateOverTime = s.Rate;

            var shape = ps.shape;
            shape.shapeType = s.Shape;
            shape.radius = s.Radius;
            shape.scale = s.BoxSize;
            if (s.Shape == ParticleSystemShapeType.Circle) shape.rotation = new Vector3(90f, 0f, 0f);

            if (s.Velocity != Vector3.zero)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(s.Velocity.x, s.Velocity.x);
                vel.y = new ParticleSystem.MinMaxCurve(s.Velocity.y, s.Velocity.y);
                vel.z = new ParticleSystem.MinMaxCurve(s.Velocity.z, s.Velocity.z);
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            if (s.Noise > 0f)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = s.Noise;
                noise.frequency = 0.6f;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = s.Additive ? MagicMaterials.Additive(MagicMaterials.SoftDot) : MagicMaterials.Alpha(MagicMaterials.SoftDot);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }
    }

    /// <summary>Rotates around its local Y axis.</summary>
    public class Spinner : MonoBehaviour
    {
        public float DegreesPerSecond = 30f;
        void Update() => transform.Rotate(0f, DegreesPerSecond * Time.deltaTime, 0f, Space.Self);
    }

    /// <summary>Moves its children around in a circle (orbs around the Heart of Magic).</summary>
    public class Orbiter : MonoBehaviour
    {
        public float Radius = 1.5f;
        public float Speed = 25f;
        public float Wobble = 0.3f;

        void Update()
        {
            int n = transform.childCount;
            for (int i = 0; i < n; i++)
            {
                float a = (Time.time * Speed + i * 360f / n) * Mathf.Deg2Rad;
                transform.GetChild(i).localPosition = new Vector3(Mathf.Cos(a) * Radius, Mathf.Sin(a * 2f + i) * Wobble, Mathf.Sin(a) * Radius);
            }
        }
    }

    /// <summary>A bolt that strikes now and then between two points.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public class LightningFlicker : MonoBehaviour
    {
        public Vector3 From, To;          // world positions
        public Light Flash;
        LineRenderer lr;
        float next, visibleUntil;

        void Awake()
        {
            lr = GetComponent<LineRenderer>();
            lr.enabled = false;
        }

        void Update()
        {
            float t = Time.time;
            if (t >= next)
            {
                next = t + Random.Range(0.8f, 3.5f);
                visibleUntil = t + Random.Range(0.08f, 0.25f);
            }
            bool on = t < visibleUntil;
            lr.enabled = on;
            if (Flash != null) Flash.intensity = on ? 6f : 0f;
            if (!on) return;

            const int segments = 12;
            var pts = new Vector3[segments + 1];
            Vector3 d = To - From;
            Vector3 n1 = Vector3.Cross(d, Vector3.forward).normalized;
            Vector3 n2 = Vector3.Cross(d, n1).normalized;
            for (int i = 0; i <= segments; i++)
            {
                float k = i / (float)segments;
                float env = Mathf.Sin(k * Mathf.PI);
                pts[i] = From + d * k + (n1 * Random.Range(-1f, 1f) + n2 * Random.Range(-1f, 1f)) * 0.5f * env;
            }
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
        }
    }

    /// <summary>Gently pulses a light's intensity (fires, glowing crystals).</summary>
    [RequireComponent(typeof(Light))]
    public class LightPulse : MonoBehaviour
    {
        public float Base = 2f;
        public float Amount = 0.5f;
        public float Speed = 3f;
        Light l;
        float phase;

        void Awake() { l = GetComponent<Light>(); phase = Random.value * 10f; }

        void Update()
        {
            float t = Time.time * Speed + phase;
            l.intensity = Base + Amount * (Mathf.Sin(t) * 0.6f + Mathf.Sin(t * 2.7f) * 0.4f);
        }
    }
}
