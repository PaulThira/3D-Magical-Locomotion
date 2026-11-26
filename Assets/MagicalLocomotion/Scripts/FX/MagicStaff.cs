using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The sorcerer's staff from the character sketches: a silver-lavender shaft topped by a
    /// crescent moon cradling a glowing orb. The orb, its light and its sparkle trail take the
    /// colour of the active element.
    /// </summary>
    public class MagicStaff : MonoBehaviour
    {
        public Transform Tip { get; private set; }

        Material orbMaterial;
        Light orbLight;
        ParticleSystem trail;
        ParticleSystemRenderer trailRenderer;
        Material trailAdditive, trailAlpha;
        Transform orb, crescent;
        Color glow = Color.white;
        float castPulse;

        public void Init(Transform hand)
        {
            transform.SetParent(hand, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            var shaftMat = MagicMaterials.Lit(ElementDatabase.Hex(0xB6AECB), 0.6f);
            const float length = 0.5f;
            var shaft = MagicBuild.Primitive(PrimitiveType.Cylinder, "Shaft", transform, new Vector3(0, 0, length * 0.5f - 0.12f),
                new Vector3(0.018f, length * 0.5f, 0.018f), shaftMat);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Little heart-shaped guard (from the sketch) and wrapped grip.
            var gold = MagicMaterials.Lit(MagicPalette.Gold, 0.7f);
            MagicBuild.Primitive(PrimitiveType.Sphere, "Guard", transform, new Vector3(0, 0, 0.08f), new Vector3(0.035f, 0.035f, 0.02f), gold);
            MagicBuild.Primitive(PrimitiveType.Sphere, "Pommel", transform, new Vector3(0, 0, -0.13f), Vector3.one * 0.03f, gold);

            Tip = new GameObject("Tip").transform;
            Tip.SetParent(transform, false);
            Tip.localPosition = new Vector3(0, 0, length - 0.06f);

            // Crescent: a 260 degree arc with tapered width.
            crescent = new GameObject("Crescent").transform;
            crescent.SetParent(Tip, false);
            var lr = MagicBuild.Line("Arc", crescent, MagicMaterials.Alpha(), 0.022f, ElementDatabase.Hex(0xE9E6F2));
            MagicBuild.SetPoints(lr, MagicBuild.Circle(0.045f, 28, 0f, 140f, 260f));
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.05f));
            crescent.localRotation = Quaternion.Euler(0f, 0f, 0f);
            crescent.localPosition = new Vector3(0f, 0f, 0.01f);
            lr.alignment = LineAlignment.TransformZ;

            orbMaterial = MagicMaterials.Glow(Color.white, 2f);
            orb = MagicBuild.Primitive(PrimitiveType.Sphere, "Orb", Tip, new Vector3(0.012f, 0f, 0.01f), Vector3.one * 0.04f, orbMaterial).transform;
            MagicBuild.NoShadows(gameObject);

            var lightGo = new GameObject("Orb Light");
            lightGo.transform.SetParent(Tip, false);
            orbLight = lightGo.AddComponent<Light>();
            orbLight.type = LightType.Point;
            orbLight.range = 3.5f;
            orbLight.intensity = 1.2f;
            orbLight.shadows = LightShadows.None;

            BuildTrail();
        }

        void BuildTrail()
        {
            var go = new GameObject("Sparkles");
            go.transform.SetParent(Tip, false);
            trail = go.AddComponent<ParticleSystem>();
            trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = trail.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.025f);
            main.maxParticles = 300;
            var shape = trail.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.03f;
            var emission = trail.emission;
            emission.rateOverTime = 30f;
            emission.rateOverDistance = 25f;
            var size = trail.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var noise = trail.noise;
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 1.5f;

            trailRenderer = go.GetComponent<ParticleSystemRenderer>();
            trailAdditive = MagicMaterials.Additive(MagicMaterials.SoftDot);
            trailAlpha = MagicMaterials.Alpha(MagicMaterials.SoftDot);
            trailRenderer.sharedMaterial = trailAdditive;
            trailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.Play();
        }

        public void SetElement(ElementInfo info)
        {
            glow = info.GlowColor;
            MagicMaterials.SetColor(orbMaterial, Color.Lerp(info.GlowColor, Color.white, 0.3f));
            MagicMaterials.SetEmission(orbMaterial, info.GlowColor * (info.AdditiveFx ? 2.2f : 0.6f));
            orbLight.color = info.GlowColor;

            trailRenderer.sharedMaterial = info.AdditiveFx ? trailAdditive : trailAlpha;
            var main = trail.main;
            Color a = info.GlowColor, b = Color.Lerp(info.GlowColor, Color.white, 0.5f);
            if (!info.AdditiveFx) { a = new Color(0.12f, 0.03f, 0.15f, 0.8f); b = info.GlowColor; }
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);

            var vel = trail.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            float up = 0f;
            switch (info.Element)
            {
                case MagicElement.Fire: up = 0.6f; break;     // embers rise
                case MagicElement.Water: up = -0.5f; break;   // droplets fall
                case MagicElement.Earth: up = -0.3f; break;   // dust settles
                case MagicElement.Nature: up = -0.15f; break; // leaves drift
                case MagicElement.Air: up = 0.15f; break;
                case MagicElement.Darkness: up = 0.05f; break;
            }
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(up, up);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = trail.noise;
            noise.strength = info.Element == MagicElement.Electricity ? 0.6f : info.Element == MagicElement.Air ? 0.35f : 0.12f;
            noise.frequency = info.Element == MagicElement.Electricity ? 6f : 1.5f;

            main.startSize = info.Element == MagicElement.Darkness
                ? new ParticleSystem.MinMaxCurve(0.03f, 0.07f)
                : new ParticleSystem.MinMaxCurve(0.008f, 0.025f);

            castPulse = 1f;
        }

        /// <summary>Makes the orb flare (called when a spell is cast).</summary>
        public void Pulse(float amount = 1f) => castPulse = Mathf.Max(castPulse, amount);

        void Update()
        {
            float t = Time.time;
            castPulse = Mathf.MoveTowards(castPulse, 0f, Time.deltaTime * 2.5f);
            float flicker = 1f + 0.08f * Mathf.Sin(t * 9f) + 0.05f * Mathf.Sin(t * 23f);
            orb.localScale = Vector3.one * (0.04f * (1f + 0.6f * castPulse) * flicker);
            orb.localPosition = new Vector3(0.012f, Mathf.Sin(t * 2.3f) * 0.004f, 0.01f);
            orbLight.intensity = (1.0f + 2.5f * castPulse) * flicker;
        }
    }
}
