using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// ELECTRICITY - Storm Rider. Choosing Electricity brings a thunderstorm in (<see cref="Storm"/>).
    /// Press Tab (both thumbsticks on Quest): you shoot up as a bolt into the storm clouds and travel
    /// among them (move with the stick or WASD, Shift for speed) looking down at the land through the
    /// rain. A flickering bolt always shows where lightning would strike: the nearest tree or water below
    /// you. Pull the trigger (left click) or press Tab again to come down as lightning: you strike the
    /// tree's top or the water and stand beside the trunk or on the bank. Shift + Tab opens the wheel.
    /// </summary>
    public partial class LightningBlink
    {
        /// <summary>Height (m) you travel at in the clouds: just inside the deck's base.</summary>
        public static float CloudAltitude = 128f;
        /// <summary>Travel speed in the clouds (m/s), and how much faster with Shift / B.</summary>
        public static float CloudSpeed = 35f, CloudBoost = 3f;
        /// <summary>How far around the point below you lightning looks for a tree or water (m).</summary>
        public static float StrikeSearch = 400f;

        bool inClouds;
        bool hasStrike;
        StormTargets.Target strike;
        float strikeSearchTimer, previewTimer;

        public override bool KeepsStateOnWrap => inClouds;
        public override bool AdvancedStart => L.Input.FireBombPressed && !L.Wheel.IsOpen;
        public override bool AdvancedBusy => inClouds;
        public override bool AdvancedUsesTab => true;

        public override void Enter()
        {
            L.Input.TabIsFireBomb = true; // Tab = ride the storm, Shift + Tab = wheel
            Storm.Set(true, L.Rig.Head);
            Storm.Struck += OnStormStrike;
        }

        void ExitCloud()
        {
            Storm.Struck -= OnStormStrike;
            L.Input.TabIsFireBomb = false;
            Storm.Set(false, null);
            if (inClouds)
            {
                // Leaving Electricity up in the clouds: you simply fall from there.
                inClouds = false;
                Storm.InClouds = false;
                L.Controller.enabled = true;
            }
            ShowPreview(false);
        }

        /// <summary>True while the clouds take over the movement.</summary>
        bool CloudTick(float dt)
        {
            bool tab = L.Input.FireBombPressed && !L.Wheel.IsOpen;
            if (!inClouds)
            {
                if (tab && AllowAdvanced) RiseToClouds();
                return inClouds;
            }

            // Glide through the clouds, steady at cloud height (higher over the mountain).
            float speed = CloudSpeed * (L.Input.ModifierHeld ? CloudBoost : 1f);
            L.Steer(speed, 2.5f, dt);
            Vector3 feet = L.Rig.Feet;
            float height = Mathf.Max(CloudAltitude, StormTargets.GroundY(feet, feet.y) + 35f);
            L.Velocity.y = Mathf.Clamp((height - feet.y) * 2f, -20f, 20f);
            L.Integrate(dt);

            // Where lightning would strike right now.
            strikeSearchTimer -= dt;
            if (strikeSearchTimer <= 0f)
            {
                strikeSearchTimer = 0.15f;
                feet = L.Rig.Feet;
                Vector3 below = new Vector3(feet.x, StormTargets.GroundY(feet, feet.y - 100f), feet.z);
                hasStrike = StormTargets.Find(below, StrikeSearch, out strike);
                if (!hasStrike) strike = new StormTargets.Target { Hit = below, Landing = below, Water = false };
            }
            DrawPreview(dt);

            if (Time.frameCount % 20 == 0) Haptic(0.06f, 0.03f, Random.value < 0.5f); // static in the air
            if (tab || L.CastPressed) StrikeDown();
            return true;
        }

        void RiseToClouds()
        {
            Vector3 from = L.Rig.Feet;
            float y = Mathf.Max(CloudAltitude, StormTargets.GroundY(from, from.y) + 35f);
            Vector3 to = new Vector3(from.x, y, from.z);
            SetAiming(false);
            Storm.Lightning(from, to + Vector3.up * 4f, 1.3f);
            Storm.Flash(0.8f);
            Fx.Burst(from + Vector3.up, Info, 80, 5f, true, 0.1f);
            Fx.Streak(from, to, Info, 40, 0.5f);

            L.Controller.enabled = false;
            L.Teleport(to);
            L.Velocity = Vector3.zero;
            inClouds = true;
            Storm.InClouds = true;
            strikeSearchTimer = 0f;

            Fx.Burst(L.Rig.BodyCenter, Info, 60, 4f, false, 0.08f);
            Fx.Flash(Info.GlowColor, 0.7f);
            L.Staff.Pulse();
            Haptic(1f, 0.2f);
            Haptic(1f, 0.2f, false);
        }

        void StrikeDown()
        {
            Vector3 from = L.Rig.BodyCenter;
            ShowPreview(false);
            Storm.Lightning(from, strike.Hit, 2f);
            Storm.Flash(1f);

            // The bolt hits the tree top or the water...
            if (strike.Water)
            {
                Fx.Burst(strike.Hit + Vector3.up * 0.2f, Info, 150, 9f, true, 0.12f);
                Fx.Burst(strike.Hit + Vector3.up * 0.5f, Info, 60, 3f, false, 0.08f);
            }
            else Fx.Burst(strike.Hit, Info, 100, 6f, false, 0.1f);
            Fx.Streak(strike.Hit, strike.Landing + Vector3.up, Info, 30, 0.25f);

            // ...and you are standing beside it.
            L.Controller.enabled = true;
            L.Teleport(strike.Landing + Vector3.up * 0.05f);
            for (int i = 0; i < 10 && L.BodyOverlapsWorld(); i++) L.Teleport(L.Rig.Feet + Vector3.up * 0.4f);
            L.Velocity = Vector3.zero;
            inClouds = false;
            Storm.InClouds = false;

            Fx.Burst(L.Rig.BodyCenter, Info, 80, 4f, true, 0.09f);
            Fx.Flash(Color.white, 0.85f);
            L.Staff.Pulse();
            Haptic(1f, 0.3f);
            Haptic(1f, 0.3f, false);
            cooldown = 0.5f;
            waitRelease = true;
        }

        /// <summary>A thin, flickering bolt to the strike point and a ring where you will land.</summary>
        void DrawPreview(float dt)
        {
            ShowPreview(true);
            previewTimer -= dt;
            if (previewTimer > 0f) return;
            previewTimer = 0.06f;
            bolt.widthMultiplier = Random.value < 0.25f ? 0.5f : 0.2f;
            boltCore.widthMultiplier = bolt.widthMultiplier * 0.35f;
            DrawBolt(L.Rig.BodyCenter + Vector3.down * 0.6f, strike.Hit);
            marker.widthMultiplier = 0.35f;
            DrawMarker(strike.Landing, 2.5f);
        }

        void ShowPreview(bool on)
        {
            if (bolt == null) return;
            bolt.gameObject.SetActive(on);
            boltCore.gameObject.SetActive(on);
            marker.gameObject.SetActive(on);
            if (!on)
            {
                bolt.widthMultiplier = 0.06f;
                boltCore.widthMultiplier = 0.02f;
                marker.widthMultiplier = 0.04f;
            }
        }

        /// <summary>Thunder: a rumble in the hands, later the further away the bolt hit.</summary>
        void OnStormStrike(Vector3 at)
        {
            float d = Vector3.Distance(L.Rig.Feet, at);
            if (d > 300f || !L.isActiveAndEnabled) return;
            L.StartCoroutine(Thunder(d / 343f, 1f - d / 300f));
        }

        System.Collections.IEnumerator Thunder(float delay, float strength)
        {
            yield return new WaitForSeconds(delay);
            Haptic(0.25f + 0.6f * strength, 0.25f + 0.3f * strength);
            Haptic(0.25f + 0.6f * strength, 0.25f + 0.3f * strength, false);
        }
    }
}
