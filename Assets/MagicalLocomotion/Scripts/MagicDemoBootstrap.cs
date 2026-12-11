using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MagicalLocomotion
{
    /// <summary>
    /// Drop this on an empty GameObject (or use "Magical Locomotion / Create Demo Scene") and
    /// press Play: it builds the sky, the island track, the XR/desktop rig, the staff, the magic
    /// wheel and the eight element locomotion modes entirely from code.
    /// </summary>
    public class MagicDemoBootstrap : MonoBehaviour
    {
        public enum Environment
        {
            /// <summary>Floating fantasy island with a shrine for each element.</summary>
            FantasyGlade = 3,
            /// <summary>Open sandbox plateau with a test area per movement type.</summary>
            Playground = 0,
            /// <summary>Linear path of floating islands from the sanctuary to the goal portal.</summary>
            IslandTrack = 1,
            /// <summary>Nothing: use your own scene geometry (the rig spawns at this object's position).</summary>
            None = 2,
        }

        [Tooltip("Element active when the demo starts.")]
        public MagicElement startElement = MagicElement.Water;

        [Tooltip("Which world to build around the player.")]
        public Environment environment = Environment.FantasyGlade;

        [Tooltip("A moving sun: the game starts at sunrise, the sun crosses the sky casting shadows, then night falls (see SunCycle).")]
        public bool sunCycle = true;

        [Tooltip("Bloom/vignette on desktop. Off in XR for Quest performance unless enabled below.")]
        public bool postProcessingDesktop = true;
        public bool postProcessingXR = false;

        void Awake()
        {
            // The demo brings its own camera rig.
            foreach (var cam in Camera.allCameras)
                if (cam.GetComponentInParent<PlayerRig>() == null) cam.gameObject.SetActive(false);

            SkyAndLight.Apply();
            if (sunCycle && FindFirstObjectByType<SunCycle>() == null) SunCycle.Create();
            Vector3 spawn = transform.position;
            switch (environment)
            {
                case Environment.FantasyGlade:
                    FantasyGladeBuilder.Build();
                    spawn = FantasyGladeBuilder.SpawnPoint;
                    break;
                case Environment.Playground:
                    PlaygroundBuilder.Build();
                    spawn = PlaygroundBuilder.SpawnPoint;
                    break;
                case Environment.IslandTrack:
                    TrackBuilder.Build();
                    spawn = TrackBuilder.SpawnPoint;
                    break;
            }

            var rigGo = new GameObject("Player Rig");
            rigGo.transform.SetPositionAndRotation(spawn, Quaternion.identity);
            var input = rigGo.AddComponent<MagicInput>();
            var rig = rigGo.AddComponent<PlayerRig>();
            rig.Init(input, postProcessingDesktop);

            var staff = new GameObject("Staff").AddComponent<MagicStaff>();
            staff.Init(rig.RightHand);

            var fx = new GameObject("Magic FX").AddComponent<MagicFX>();
            fx.Init(rig);

            var wheel = new GameObject("Magic Wheel").AddComponent<MagicWheel>();
            wheel.Init(rig, input, staff.Tip);

            var loco = rigGo.AddComponent<MagicLocomotion>();
            loco.Init(rig, input, fx, wheel, staff, startElement);

            var hud = new GameObject("Element HUD").AddComponent<ElementHud>();
            hud.Init(rig, loco);

            new GameObject("Spell Aura").AddComponent<SpellAura>().Init(rig, loco);

            BuildAmbientMotes(rig.Head);
            if (postProcessingDesktop || postProcessingXR) BuildVolume();
            gameObject.AddComponent<XRPostProcessingToggle>().Init(rig, postProcessingDesktop, postProcessingXR);
        }

        static void BuildVolume()
        {
            var go = new GameObject("Magic Volume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            // Only real highlights glow: a lower threshold and wide scatter washed the pastel world out white.
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.5f);
            bloom.tint.Override(new Color(1f, 0.92f, 0.97f));
            // A little more contrast and colour, so the pastels stay clear (and read in a video).
            var grade = profile.Add<ColorAdjustments>(true);
            grade.contrast.Override(14f);
            grade.saturation.Override(8f);
            grade.postExposure.Override(-0.1f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.color.Override(new Color(0.45f, 0.3f, 0.5f));
            volume.sharedProfile = profile;
        }

        /// <summary>Slow pastel motes floating around the player, for a dreamy atmosphere.</summary>
        static void BuildAmbientMotes(Transform head)
        {
            var go = new GameObject("Ambient Motes");
            go.transform.SetParent(head, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.maxParticles = 400;
            main.startColor = new ParticleSystem.MinMaxGradient(MagicPalette.Pink, MagicPalette.SkyBlue);
            var emission = ps.emission;
            emission.rateOverTime = 45f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 8f, 16f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.3f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MagicMaterials.Additive(MagicMaterials.SoftDot);
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }
    }

    /// <summary>Turns camera post-processing on/off when the rig switches between desktop and XR.</summary>
    public class XRPostProcessingToggle : MonoBehaviour
    {
        PlayerRig rig;
        bool desktop, xr, lastXR;

        public void Init(PlayerRig playerRig, bool onDesktop, bool onXR)
        {
            rig = playerRig;
            desktop = onDesktop;
            xr = onXR;
            lastXR = !rig.XRActive;
        }

        void Update()
        {
            if (rig == null || rig.XRActive == lastXR) return;
            lastXR = rig.XRActive;
            var data = rig.Camera.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.renderPostProcessing = lastXR ? xr : desktop;
        }
    }
}
