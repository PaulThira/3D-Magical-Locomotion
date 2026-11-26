using UnityEngine;
using UnityEngine.Rendering;

namespace MagicalLocomotion
{
    /// <summary>
    /// Shared visual feedback: one-shot particle bursts, an element ring at the player's feet,
    /// a motion trail behind the player and a head overlay used for tints and flashes.
    /// Every effect is tinted by the active element so the user always "sees" their magic.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class MagicFX : MonoBehaviour
    {
        PlayerRig rig;
        ParticleSystem burstAdd, burstAlpha, feetTrail;
        ParticleSystemRenderer feetRenderer;
        Material addMat, alphaMat;
        LineRenderer aura;
        LineRenderer auraInner;
        Transform auraRoot;
        GameObject overlay;
        MeshRenderer overlayRenderer;
        Color tint = Color.clear, tintTarget = Color.clear, flash = Color.clear;
        float flashAlpha;
        ElementInfo info;
        float switchPulse;

        public void Init(PlayerRig playerRig)
        {
            rig = playerRig;
            addMat = MagicMaterials.Additive(MagicMaterials.SoftDot);
            alphaMat = MagicMaterials.Alpha(MagicMaterials.SoftDot);
            burstAdd = CreateSystem("Burst Additive", transform, addMat, 600);
            burstAlpha = CreateSystem("Burst Alpha", transform, alphaMat, 400);

            feetTrail = CreateSystem("Feet Trail", transform, addMat, 400);
            feetRenderer = feetTrail.GetComponent<ParticleSystemRenderer>();
            var main = feetTrail.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            var shape = feetTrail.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var emission = feetTrail.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            var col = feetTrail.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            feetTrail.Play();

            // Rune ring around the feet.
            auraRoot = new GameObject("Aura").transform;
            auraRoot.SetParent(transform, false);
            aura = MagicBuild.Line("Aura Ring", auraRoot, MagicMaterials.Additive(), 0.025f, Color.white, false, true);
            MagicBuild.SetPoints(aura, MagicBuild.GroundCircle(0.5f, 64, 0.03f));
            auraInner = MagicBuild.Line("Aura Star", auraRoot, MagicMaterials.Additive(), 0.018f, Color.white, false, false);
            BuildDashes(auraInner);

            // Overlay sphere around the head (tints for darkness, flashes for teleports).
            overlay = new GameObject("Head Overlay");
            overlay.transform.SetParent(rig.Head, false);
            overlay.transform.localScale = Vector3.one * 0.35f;
            overlay.AddComponent<MeshFilter>().sharedMesh = MagicBuild.InvertedSphere();
            overlayRenderer = overlay.AddComponent<MeshRenderer>();
            overlayRenderer.sharedMaterial = MagicMaterials.Alpha();
            overlayRenderer.shadowCastingMode = ShadowCastingMode.Off;
            overlayRenderer.receiveShadows = false;
            overlay.SetActive(false);
        }

        static void BuildDashes(LineRenderer lr)
        {
            // Eight pointed star inside the ring: one point per element.
            var pts = new Vector3[17];
            for (int i = 0; i <= 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                float r = (i % 2 == 0) ? 0.42f : 0.3f;
                pts[i] = new Vector3(Mathf.Cos(a) * r, 0.03f, Mathf.Sin(a) * r);
            }
            MagicBuild.SetPoints(lr, pts);
        }

        static ParticleSystem CreateSystem(string name, Transform parent, Material mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.playOnAwake = false;
            main.startLifetime = 1f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ API

        public void SetElement(ElementInfo element)
        {
            info = element;
            switchPulse = 1f;
            var main = feetTrail.main;
            if (element.AdditiveFx)
            {
                feetRenderer.sharedMaterial = addMat;
                main.startColor = new ParticleSystem.MinMaxGradient(element.GlowColor, Color.Lerp(element.GlowColor, Color.white, 0.4f));
            }
            else
            {
                feetRenderer.sharedMaterial = alphaMat;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.1f, 0.02f, 0.14f, 0.7f), new Color(element.GlowColor.r, element.GlowColor.g, element.GlowColor.b, 0.5f));
            }
            main.gravityModifier = element.Element == MagicElement.Fire ? -0.15f : element.Element == MagicElement.Water ? 0.4f : 0f;

            Burst(rig.Feet + Vector3.up * 0.1f, element, 60, 2.5f, ring: true);
        }

        /// <summary>One-shot burst in the element's colours.</summary>
        public void Burst(Vector3 position, ElementInfo element, int count, float speed, bool ring = false, float size = 0.08f)
        {
            var ps = element.AdditiveFx ? burstAdd : burstAlpha;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                if (ring) { dir.y *= 0.15f; dir.Normalize(); }
                p.position = position + dir * 0.05f;
                p.velocity = dir * speed * Random.Range(0.5f, 1f);
                p.startLifetime = Random.Range(0.4f, 1.0f);
                p.startSize = size * Random.Range(0.5f, 1.3f);
                Color c = element.AdditiveFx
                    ? Color.Lerp(element.GlowColor, Color.white, Random.value * 0.5f)
                    : Color.Lerp(new Color(0.08f, 0.02f, 0.1f, 0.8f), element.GlowColor, Random.value * 0.6f);
                p.startColor = c;
                ps.Emit(p, 1);
            }
        }

        /// <summary>Particles strewn along a line (beams, bolts, vines).</summary>
        public void Streak(Vector3 a, Vector3 b, ElementInfo element, int count, float jitter = 0.1f)
        {
            var ps = element.AdditiveFx ? burstAdd : burstAlpha;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = Vector3.Lerp(a, b, Random.value) + Random.insideUnitSphere * jitter;
                p.velocity = Random.insideUnitSphere * 0.3f;
                p.startLifetime = Random.Range(0.3f, 0.8f);
                p.startSize = Random.Range(0.03f, 0.08f);
                p.startColor = Color.Lerp(element.GlowColor, Color.white, Random.value * 0.4f);
                ps.Emit(p, 1);
            }
        }

        /// <summary>Persistent tint around the head (e.g. shadow form). Alpha 0 to clear.</summary>
        public void SetTint(Color color) => tintTarget = color;

        /// <summary>Short full-view flash (teleport, landing).</summary>
        public void Flash(Color color, float alpha)
        {
            flash = color;
            flashAlpha = Mathf.Max(flashAlpha, alpha);
        }

        // ------------------------------------------------------------------ update

        public void SetMotion(float speed, bool grounded)
        {
            var emission = feetTrail.emission;
            emission.rateOverTime = Mathf.Clamp(speed * 9f, 0f, 120f) + (grounded ? 0f : 4f);
        }

        void LateUpdate()
        {
            if (rig == null || info == null) return;
            float dt = Time.deltaTime;
            Vector3 feet = rig.Feet;
            feetTrail.transform.position = feet + Vector3.up * 0.05f;

            // Aura ring follows the feet and slowly rotates.
            switchPulse = Mathf.MoveTowards(switchPulse, 0f, dt * 1.5f);
            auraRoot.position = feet;
            auraRoot.rotation = Quaternion.Euler(0f, Time.time * 25f, 0f);
            float s = 1f + switchPulse * 1.5f;
            auraRoot.localScale = new Vector3(s, 1f, s);
            Color c = info.AdditiveFx ? info.GlowColor : new Color(0.25f, 0.05f, 0.3f);
            float a = 0.45f + 0.15f * Mathf.Sin(Time.time * 3f) + switchPulse * 0.5f;
            MagicBuild.SetLineColor(aura, new Color(c.r, c.g, c.b, a));
            MagicBuild.SetLineColor(auraInner, new Color(c.r, c.g, c.b, a * 0.6f));

            // Head overlay.
            tint = Color.Lerp(tint, tintTarget, MagicBuild.ExpLerp(5f, dt));
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, dt * 4f);
            Color o = Color.Lerp(tint, new Color(flash.r, flash.g, flash.b, 1f), flashAlpha);
            o.a = Mathf.Max(tint.a, flashAlpha);
            bool show = o.a > 0.01f;
            if (overlay.activeSelf != show) overlay.SetActive(show);
            if (show) MagicMaterials.SetColor(overlayRenderer.sharedMaterial, o);
        }
    }
}
