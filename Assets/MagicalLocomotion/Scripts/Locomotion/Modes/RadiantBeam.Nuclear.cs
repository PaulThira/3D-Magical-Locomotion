using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// LIGHT - Nuclear Light. In the air, press Tab (both thumbsticks on Quest): a blinding flash turns
    /// a circle of the ground below you into pure chrome (<see cref="NuclearZone"/>). The higher you are
    /// when you cast it, the bigger the circle (radius = <see cref="NuclearRadiusPerHeight"/> x your height
    /// above the ground). Standing inside a chrome circle, point anywhere and press Tab again: you are
    /// teleported to the circle's edge in that direction. Shift + Tab opens the wheel.
    /// </summary>
    public partial class RadiantBeam
    {
        /// <summary>Circle radius per metre of height above the ground when cast.</summary>
        public static float NuclearRadiusPerHeight = 2f;
        public static float NuclearMinRadius = 5f, NuclearMaxRadius = 250f;
        /// <summary>Lowest height above the ground (m) to cast nuclear light.</summary>
        public static float NuclearMinHeight = 1.5f;

        LineRenderer edgeMarker;

        void SetupNuclear()
        {
            edgeMarker = WorldLine("Nuclear Edge Marker", MagicMaterials.Additive(), 0.25f, Color.white);
        }

        void EnterNuclear() { L.Input.TabIsFireBomb = true; } // Tab = nuclear light, Shift + Tab = wheel

        void ExitNuclear()
        {
            L.Input.TabIsFireBomb = false;
            if (edgeMarker != null) edgeMarker.gameObject.SetActive(false);
        }

        public override bool AdvancedStart => !L.Wheel.IsOpen && (L.Input.JumpPressed || L.Input.FireBombPressed);
        public override bool AdvancedBusy => aiming || dashing;
        public override bool AdvancedUsesTab => true;

        void NuclearTick()
        {
            Vector3 feet = L.Rig.Feet;
            if (!AllowAdvanced) { edgeMarker.gameObject.SetActive(false); return; }
            NuclearZone zone = L.Grounded ? NuclearZone.At(feet) : null;

            // Where the teleport would take you: a pillar of light on the edge you point at.
            if (zone != null && !L.Wheel.IsOpen)
            {
                Vector3 to = zone.EdgeToward(AimFlat());
                edgeMarker.gameObject.SetActive(true);
                float pulse = 1f + 0.3f * Mathf.Sin(Time.time * 8f);
                edgeMarker.widthMultiplier = 0.25f * pulse;
                MagicBuild.SetPoints(edgeMarker, new[] { to, to + Vector3.up * 8f });
            }
            else edgeMarker.gameObject.SetActive(false);

            if (!L.Input.FireBombPressed || L.Wheel.IsOpen) return;

            if (!L.Grounded) CastNuclear(feet);
            else if (zone != null) TeleportToEdge(zone);
            else
            {
                // On the ground outside any chrome: nothing to do, a little fizzle.
                Fx.Burst(L.AimOrigin, Info, 8, 1f);
                Haptic(0.15f, 0.05f);
            }
        }

        void CastNuclear(Vector3 feet)
        {
            if (!GroundUnder(feet, out Vector3 ground) || feet.y - ground.y < NuclearMinHeight)
            {
                Fx.Burst(L.AimOrigin, Info, 10, 1.2f);
                Haptic(0.2f, 0.05f);
                return;
            }
            float height = feet.y - ground.y;
            float radius = Mathf.Clamp(height * NuclearRadiusPerHeight, NuclearMinRadius, NuclearMaxRadius);
            NuclearZone.Create(ground, radius);

            Fx.Flash(Color.white, 0.95f);
            Fx.Burst(L.Rig.BodyCenter, Info, 120, 8f, true, 0.2f);
            Fx.Streak(L.Rig.Feet, ground, Info, 40, 0.3f);
            Fx.Burst(ground + Vector3.up * 0.5f, Info, 150, 10f + radius * 0.2f, true, 0.25f);
            L.Staff.Pulse();
            Haptic(1f, 0.5f);
            Haptic(1f, 0.5f, false);
        }

        void TeleportToEdge(NuclearZone zone)
        {
            Vector3 from = L.Rig.Feet;
            Vector3 to = zone.EdgeToward(AimFlat());
            Fx.Burst(from + Vector3.up, Info, 60, 4f, true, 0.12f);
            L.Teleport(to + Vector3.up * 0.05f);
            for (int i = 0; i < 8 && L.BodyOverlapsWorld(); i++) L.Teleport(L.Rig.Feet + Vector3.up * 0.4f);
            L.Velocity = Vector3.zero;
            Fx.Burst(L.Rig.Feet + Vector3.up, Info, 60, 4f, true, 0.12f);
            Fx.Flash(Info.GlowColor, 0.45f);
            L.Staff.Pulse();
            Haptic(0.8f, 0.15f);
            Haptic(0.8f, 0.15f, false);
        }

        Vector3 AimFlat()
        {
            Vector3 d = Flat(L.AimDir);
            if (d == Vector3.zero) d = Flat(L.Rig.Head.forward);
            return d == Vector3.zero ? Vector3.forward : d;
        }

        /// <summary>The ground straight below (ignoring the player).</summary>
        bool GroundUnder(Vector3 feet, out Vector3 ground)
        {
            ground = feet;
            var hits = Physics.RaycastAll(feet + Vector3.up * 0.2f, Vector3.down, 3000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(L.transform)) continue;
                if (h.distance < best) { best = h.distance; ground = h.point; }
            }
            return best < float.MaxValue;
        }
    }
}
