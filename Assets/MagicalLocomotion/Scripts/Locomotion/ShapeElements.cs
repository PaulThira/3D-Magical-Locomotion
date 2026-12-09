using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// What each element brings to a 3D shape ride (V), by the slot it is in:
    ///   1st element = the SURFACE: how the shape meets the world, the whole ride.
    ///   2nd element = Z mid-ride, 3rd element = X mid-ride (a two-element spell: X is the 1st's): an ABILITY.
    ///   4th element (a two-element spell: the 2nd) = the FINISHER when you let go of V.
    /// The same element does the same thing in the same slot, whatever the shape.
    /// </summary>
    public static class ShapeElements
    {
        // ------------------------------------------------------------------ surface (1st element)

        /// <summary>The shape's top speed, times.</summary>
        public static float SurfaceSpeed(MagicElement e)
        {
            switch (e)
            {
                case MagicElement.Light: return 1.25f;
                case MagicElement.Electricity: return 1.12f;
                case MagicElement.Fire: return 1.1f;
                case MagicElement.Water: return 1.05f;
                case MagicElement.Earth: return 0.95f;
                default: return 1f;
            }
        }

        /// <summary>The shape's gravity, times.</summary>
        public static float SurfaceGravity(MagicElement e)
        {
            switch (e)
            {
                case MagicElement.Air: return 0.5f;
                case MagicElement.Darkness: return 0.7f;
                case MagicElement.Earth: return 1.5f;
                default: return 1f;
            }
        }

        static readonly string[] Surfaces =
        {
            "crackles: snaps up to speed",               // Electricity
            "burns a fire trail, a little faster",       // Fire
            "fastest, trailing light",                   // Light
            "heavy: grips and lands with a slam",        // Earth
            "climbs walls on vines",                     // Nature
            "slides, keeping its momentum",              // Water
            "falls slowly, trailing shadow",             // Darkness
            "light: floats, longer hops",                // Air
        };

        static readonly string[] Abilities =
        {
            "blink a few metres ahead",                  // Electricity
            "fire blast forward",                        // Fire
            "light dash",                                // Light
            "ground slam (in the air) / stone hop",      // Earth
            "vine grapple where you look",               // Nature
            "water surge, slipperier for a moment",      // Water
            "shadow dodge to the side",                  // Darkness
            "updraft",                                   // Air
        };

        static readonly string[] Finishers =
        {
            "chain-zap to where you look",               // Electricity
            "explodes, launching you up",                // Fire
            "flash forward",                             // Light
            "a stone pillar rises under you",            // Earth
            "grows a platform under you",                // Nature
            "becomes a wave: glide on",                  // Water
            "shadow-jump forward",                       // Darkness
            "flings you high to glide down",             // Air
        };

        public static string SurfaceText(MagicElement e) => Surfaces[(int)e];
        public static string AbilityText(MagicElement e) => Abilities[(int)e];
        public static string FinisherText(MagicElement e) => Finishers[(int)e];

        // ------------------------------------------------------------------ which element does what

        public static MagicElement Surface(CustomSpell s) => s.A;
        public static MagicElement AbilityZ(CustomSpell s) => s.B;
        public static MagicElement AbilityX(CustomSpell s) => s.IsQuad ? s.C.Value : s.A;
        public static MagicElement Finisher(CustomSpell s) => s.IsQuad ? s.D.Value : s.B;

        static string Name(MagicElement e) => ElementDatabase.Get(e).DisplayName;

        /// <summary>The four jobs in one line each, for the how-to texts.</summary>
        public static string RolesText(CustomSpell s, string z = "Z (L trigger)", string x = "X (R grip)")
        {
            return "  surface (" + Name(Surface(s)) + "): " + SurfaceText(Surface(s))
                + "\n  " + z + " (" + Name(AbilityZ(s)) + "): " + AbilityText(AbilityZ(s))
                + "\n  " + x + " (" + Name(AbilityX(s)) + "): " + AbilityText(AbilityX(s))
                + "\n  let go (" + Name(Finisher(s)) + "): " + FinisherText(Finisher(s));
        }
    }

    /// <summary>A block an element makes for a moment (Earth's pillar, Nature's platform): solid, then it shrinks away.</summary>
    public class TempBlock : MonoBehaviour
    {
        float life, age;
        Vector3 full;

        public static TempBlock Create(Vector3 bottomCentre, Vector3 size, Color colour, float life)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Element Block";
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = MagicMaterials.Lit(colour, 0.4f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = bottomCentre + Vector3.up * (size.y * 0.5f);
            go.transform.localScale = size;
            var b = go.AddComponent<TempBlock>();
            b.life = life;
            b.full = size;
            return b;
        }

        void Update()
        {
            age += Time.deltaTime;
            float k = 1f - Mathf.Clamp01((age - life) / 0.6f);
            if (age > life) transform.localScale = new Vector3(full.x * k, full.y, full.z * k);
            if (k <= 0f) Destroy(gameObject);
        }

        void OnDestroy()
        {
            var r = GetComponent<MeshRenderer>();
            if (r != null && r.sharedMaterial != null) Destroy(r.sharedMaterial);
        }
    }
}
