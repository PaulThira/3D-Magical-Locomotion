using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The eight elements of the magic system. The order is the clockwise order on the
    /// hand-drawn wheel (Electricity on top, then Fire, Light, Earth, Nature, Water, Darkness, Air).
    /// </summary>
    public enum MagicElement
    {
        Electricity = 0,
        Fire = 1,
        Light = 2,
        Earth = 3,
        Nature = 4,
        Water = 5,
        Darkness = 6,
        Air = 7,
    }

    /// <summary>
    /// Static description of one element: look (colours from the painted wheel) and the
    /// "movement components" from the slides (speed, steadiness, weight).
    /// These stats are what a later composite spell (2, 4, 6 or 8 elements) would blend.
    /// </summary>
    public sealed class ElementInfo
    {
        public MagicElement Element;
        public string DisplayName;
        public string MovementName;
        public string Description;   // one line, shown on the wheel
        public string CastHint;      // what the trigger does
        public Color Color;          // disc colour
        public Color GlyphColor;     // symbol colour painted on the disc
        public Color GlowColor;      // particles / light / staff orb

        [Range(0, 1)] public float Speed;       // relative top speed
        [Range(0, 1)] public float Steadiness;  // 1 = perfectly predictable, 0 = chaotic
        public float GravityScale;              // weight while this element is active
        public bool AdditiveFx = true;          // false for darkness (dark smoke needs alpha blending)

        // Extra movement components used by custom spells (SpellCombos). 1 = average.
        public float Acceleration = 1f;         // how quickly the stride reaches its speed
        public float AirControl = 1f;           // how well you steer while in the air
        public float Friction = 1f;             // how quickly you stop (low = slides and drifts)

        /// <summary>
        /// Light elements (Air, Fire, Light, Electricity) give a custom spell its power half (speed,
        /// acceleration, air control); heavy ones (Earth, Water, Nature, Darkness) its control half
        /// (steadiness, friction, gravity). See SpellCombos.
        /// </summary>
        public bool IsLight => Element == MagicElement.Air || Element == MagicElement.Fire
            || Element == MagicElement.Light || Element == MagicElement.Electricity;

        public ElementInfo Clone() => (ElementInfo)MemberwiseClone();
    }

    public static class ElementDatabase
    {
        public const int Count = 8;

        static readonly ElementInfo[] Infos =
        {
            new ElementInfo
            {
                Element = MagicElement.Electricity, DisplayName = "Electricity", MovementName = "Lightning Blink",
                Description = "Snap from point to point along a bolt.",
                CastHint = "Hold trigger to aim, release to blink. Tab: up into the storm clouds, then trigger or Tab: strike down into the nearest tree or water",
                Color = Hex(0xF2D64B), GlyphColor = Hex(0x6E7183), GlowColor = Hex(0xFFE66B),
                Speed = 1.0f, Steadiness = 0.25f, GravityScale = 1f,
                Acceleration = 1.4f, AirControl = 1.0f, Friction = 1.2f,
            },
            new ElementInfo
            {
                Element = MagicElement.Fire, DisplayName = "Fire", MovementName = "Blaze Blast",
                Description = "Ride your own fire blast: the longer you hold, the faster and longer it gets.",
                CastHint = "Hold trigger to blast fire and ride it. Hold Tab (grip + trigger) to charge a fire bomb, release to blow. Shift+Tab: wheel",
                Color = Hex(0xE8578A), GlyphColor = Hex(0xE7C77A), GlowColor = Hex(0xFF7A45),
                Speed = 0.85f, Steadiness = 0.5f, GravityScale = 1f,
                Acceleration = 1.2f, AirControl = 0.8f, Friction = 0.9f,
            },
            new ElementInfo
            {
                Element = MagicElement.Light, DisplayName = "Light", MovementName = "Radiant Beam",
                Description = "Ride a perfectly straight beam of light.",
                CastHint = "Hold trigger to cast a beam and glide along it. Plants turn to chrome: hold Space (A, or grip + trigger) where you look, longer = further, the beam bounces off up to 10, release to dash along it at 200 km/h (10x by day). In the air Tab (grip + trigger): nuclear light turns the ground below to chrome, bigger the higher you are; inside it Tab teleports you to its edge where you point. Shift+Tab: wheel",
                Color = Hex(0xF6EBCB), GlyphColor = Hex(0x5A4636), GlowColor = Hex(0xFFF4C9),
                Speed = 0.9f, Steadiness = 1.0f, GravityScale = 1f,
                Acceleration = 1.0f, AirControl = 1.2f, Friction = 1.0f,
            },
            new ElementInfo
            {
                Element = MagicElement.Earth, DisplayName = "Earth", MovementName = "Stone Leap",
                Description = "Heavy, grounded and rock steady. Smashes what it hits.",
                CastHint = "Hold trigger: each second adds 2 pillars (1, 3, 5 ...), every 5 pillars step up 5 m. Release: ride the row as it erupts ahead. Every fall digs a crater where you land. In the air hold Shift+Space (B+A, or grip + trigger): meteor dive",
                Color = Hex(0xEE9A6E), GlyphColor = Hex(0xB9C8D8), GlowColor = Hex(0xF2B27C),
                Speed = 0.35f, Steadiness = 1.0f, GravityScale = 1.6f,
                Acceleration = 0.6f, AirControl = 0.4f, Friction = 1.6f,
            },
            new ElementInfo
            {
                Element = MagicElement.Nature, DisplayName = "Nature", MovementName = "Verdant Vine",
                Description = "Swing on living vines.",
                CastHint = "Pull trigger to grow a vine, hold to swing, release to fling. Hold Space (A) first: a longer, stronger, lusher vine, up to 2 km after 5 s. Vines hook only to plants and trees, and the plants there grow 4x bigger and 4x more every second. Hold a direction + Space (stick + A), or grip + trigger where you look: plants grow that way, bigger and lusher the longer you hold. Dense plants around you = more control",
                Color = Hex(0x146257), GlyphColor = Hex(0xE2C27A), GlowColor = Hex(0x8BE07A),
                Speed = 0.7f, Steadiness = 0.7f, GravityScale = 1f,
                Acceleration = 0.9f, AirControl = 1.0f, Friction = 1.0f,
            },
            new ElementInfo
            {
                Element = MagicElement.Water, DisplayName = "Water", MovementName = "Tidal Glide",
                Description = "Flow with momentum, like surfing a current.",
                CastHint = "Hold trigger to ride a wave. Shift + arrows (B + right stick): shape it. Tab (grip + trigger): become a river. Touch a river to ride it: Up/U faster, Down/D slower, Shift (B) off. Wave + river together: a lake that takes you across. Shift+Tab: wheel",
                Color = Hex(0x2B3D73), GlyphColor = Hex(0xE9EDF5), GlowColor = Hex(0x6FC6FF),
                Speed = 0.65f, Steadiness = 0.8f, GravityScale = 1f,
                Acceleration = 0.8f, AirControl = 0.8f, Friction = 0.4f,
            },
            new ElementInfo
            {
                Element = MagicElement.Darkness, DisplayName = "Darkness", MovementName = "Shadow Phase",
                Description = "Become shadow and walk through solid matter.",
                CastHint = "Point at a shadow path, pull trigger to slip into that shadow. No shadow near: hold to rush. Moon up: 10x range and speed, Shift+Space (B+A), or grip + trigger then let go of the trigger: teleport where you point. Leave only in open space",
                Color = Hex(0x55205C), GlyphColor = Hex(0xE6E1EE), GlowColor = Hex(0x7A3C8C),
                Speed = 0.4f, Steadiness = 0.9f, GravityScale = 1f, AdditiveFx = false,
                Acceleration = 0.8f, AirControl = 0.7f, Friction = 1.1f,
            },
            new ElementInfo
            {
                Element = MagicElement.Air, DisplayName = "Air", MovementName = "Zephyr Flight",
                Description = "Weightless flight and gentle floating.",
                CastHint = "Jump (A, or grip + trigger) to take off: you glide forward, left / right to steer, hold jump to climb, Ctrl / F to sink, double-tap jump for super speed",
                Color = Hex(0xB9BCCB), GlyphColor = Hex(0xF4F5FA), GlowColor = Hex(0xDDEBFF),
                Speed = 0.6f, Steadiness = 0.6f, GravityScale = 0.2f,
                Acceleration = 0.9f, AirControl = 1.6f, Friction = 0.6f,
            },
        };

        public static ElementInfo Get(MagicElement e) => Infos[(int)e];
        public static ElementInfo Get(int index) => Infos[Mod(index, Count)];

        public static int Mod(int a, int n) => ((a % n) + n) % n;

        public static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }

    /// <summary>Pastel palette taken from the slide deck background gradient.</summary>
    public static class MagicPalette
    {
        public static readonly Color SkyBlue = ElementDatabase.Hex(0xC3E9FF);
        public static readonly Color Butter = ElementDatabase.Hex(0xFFF6A8);
        public static readonly Color Peach = ElementDatabase.Hex(0xFAD8C6);
        public static readonly Color Pink = ElementDatabase.Hex(0xF3C6E6);
        public static readonly Color Lavender = ElementDatabase.Hex(0xF4DCFF);
        public static readonly Color Mist = ElementDatabase.Hex(0xF7F6FD);
        public static readonly Color Mint = ElementDatabase.Hex(0xDDF7E3);
        public static readonly Color Cream = ElementDatabase.Hex(0xF4EAD2);
        public static readonly Color Gold = ElementDatabase.Hex(0xE2C27A);
        public static readonly Color Silver = ElementDatabase.Hex(0xB7B9C6);
        public static readonly Color Plum = ElementDatabase.Hex(0x3B2A40);
    }
}
