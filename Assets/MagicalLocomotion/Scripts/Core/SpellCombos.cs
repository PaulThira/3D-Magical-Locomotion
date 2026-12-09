using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The movement components of a custom spell, made from two elements.
    ///
    /// Power half (from the LIGHT element: Air, Fire, Light, Electricity): speed, acceleration, air control.
    /// Control half (from the HEAVY element: Earth, Water, Nature, Darkness): steadiness, friction, gravity.
    /// Gravity is the light element's gravity times the heavy one's, so light elements make you lighter
    /// and heavy elements heavier (Air + Earth = 0.2 x 1.6 = 0.32).
    /// Two light or two heavy elements have no clean split: those twelve combos use hand-made stats
    /// (see <see cref="SpellCombos"/>), and a few mixed ones get an override where the rule felt wrong.
    /// </summary>
    [Serializable]
    public struct SpellStats
    {
        public float Speed, Acceleration, AirControl;   // power half
        public float Steadiness, Friction, Gravity;     // control half

        public SpellStats(float speed, float acceleration, float airControl, float steadiness, float friction, float gravity)
        {
            Speed = speed; Acceleration = acceleration; AirControl = airControl;
            Steadiness = steadiness; Friction = friction; Gravity = gravity;
        }
    }

    /// <summary>
    /// A spell the user made from two elements: the BASIC movement (trigger cast) of the first element A and
    /// the ADVANCED movement (Tab / Space / Shift move) of the second element B.
    /// </summary>
    public sealed class CustomSpell
    {
        public readonly MagicElement A, B;
        /// <summary>The basic element (= A): the spell starts in its mode.</summary>
        public readonly MagicElement Core;
        public readonly string Name;
        public readonly SpellStats Stats;
        /// <summary>Which element gave each half ("Fire", or "Fire + Air" for hand-made combos).</summary>
        public readonly string PowerFrom, ControlFrom;
        public readonly Color Color, GlowColor;

        public CustomSpell(MagicElement core, MagicElement other)
        {
            Core = core;
            A = core;
            B = other;
            Name = SpellCombos.NameOf(core, other);
            Stats = SpellCombos.StatsOf(core, other, out PowerFrom, out ControlFrom);
            var a = ElementDatabase.Get(A);
            var b = ElementDatabase.Get(B);
            Color = Color.Lerp(a.Color, b.Color, 0.5f);
            GlowColor = Color.Lerp(a.GlowColor, b.GlowColor, 0.5f);
        }

        public ElementInfo CoreInfo => ElementDatabase.Get(Core);
        public MagicElement Other => B;

        /// <summary>The first element: the spell's BASIC movement (its trigger cast).</summary>
        public ElementInfo BasicInfo => ElementDatabase.Get(A);
        /// <summary>The second element: the spell's ADVANCED movement (its Tab / Space / Shift move).</summary>
        public ElementInfo AdvancedInfo => ElementDatabase.Get(B);

        /// <summary>"Blaze Blast (Fire)  +  River Form (Water)".</summary>
        public string MovesText => ElementMoves.Basic(A) + " (" + BasicInfo.DisplayName + ")  +  " + ElementMoves.Advanced(B) + " (" + AdvancedInfo.DisplayName + ")";

        /// <summary>How to use both moves, one line each.</summary>
        public string HowText => "BASIC  " + ElementMoves.Basic(A) + ": " + ElementMoves.BasicHow(A)
            + "\nADVANCED  " + ElementMoves.Advanced(B) + ": " + ElementMoves.AdvancedHow(B)
            + "\n" + SpecialText;

        /// <summary>The combo's special move and its chord.</summary>
        public string SpecialText => "SPECIAL  " + ComboSpecials.NameFor(this) + ": Shift + Tab + Space (B + A + click the left stick)"
            + (Sketch != null && Sketch.HasPath ? " - flies your drawn path, then " + ElementMoves.Advanced(B) : " - both advanced moves in a row")
            + ", in " + ElementDatabase.Get(B).DisplayName + "'s colour, both elements' stats added";

        // ------------------------------------------------------------------ the special move

        /// <summary>
        /// The special's components: both elements' components added together (gravity multiplies, so two
        /// light elements float, steadiness tops out at 1).
        /// </summary>
        public SpellStats SpecialStats
        {
            get
            {
                var a = ElementDatabase.Get(A);
                var b = ElementDatabase.Get(B);
                return new SpellStats(
                    a.Speed + b.Speed,
                    a.Acceleration + b.Acceleration,
                    a.AirControl + b.AirControl,
                    Mathf.Min(1f, a.Steadiness + b.Steadiness),
                    a.Friction + b.Friction,
                    a.GravityScale * b.GravityScale);
            }
        }

        /// <summary>
        /// The info a mode runs with during the special: that element's moves (the shape), the SECOND
        /// element's colours, and the added-up components.
        /// </summary>
        public ElementInfo SpecialInfo(MagicElement mode)
        {
            var core = ElementDatabase.Get(mode);
            var colour = ElementDatabase.Get(B);
            var st = SpecialStats;
            var info = core.Clone();
            info.DisplayName = Name;
            info.MovementName = ComboSpecials.NameFor(this);
            info.Description = Recipe;
            info.Color = colour.Color;
            info.GlowColor = colour.GlowColor;
            info.AdditiveFx = colour.AdditiveFx;
            info.Speed = st.Speed;
            info.Steadiness = st.Steadiness;
            info.GravityScale = st.Gravity;
            info.Acceleration = st.Acceleration;
            info.AirControl = st.AirControl;
            info.Friction = st.Friction;
            return info;
        }

        /// <summary>The stride during the special, relative to the element whose mode is running.</summary>
        public SpellModifiers SpecialModifiersFor(MagicElement mode)
        {
            var c = ElementDatabase.Get(mode);
            var st = SpecialStats;
            return new SpellModifiers
            {
                Active = true,
                Speed = Mathf.Clamp(st.Speed / Mathf.Max(0.05f, c.Speed), 0.5f, 3f),
                Acceleration = Mathf.Clamp(st.Acceleration / Mathf.Max(0.05f, c.Acceleration), 0.5f, 4f),
                AirControl = Mathf.Clamp(st.AirControl / Mathf.Max(0.05f, c.AirControl), 0.5f, 5f),
                Friction = Mathf.Clamp(st.Friction / Mathf.Max(0.05f, c.Friction), 0.5f, 5f),
                Wobble = Mathf.Clamp01(1f - st.Steadiness),
            };
        }

        /// <summary>What was drawn for this spell in the Spell Creator (its path and look), or null.</summary>
        public SpellSketch Sketch => SketchStore.Get(A, B);

        public ElementInfo BuildInfo() => BuildInfo(A);

        /// <summary>
        /// The element info a mode (<paramref name="mode"/>: the basic or the advanced element) runs with while
        /// the spell is active: that element's info with the spell's name, colours, gravity and steadiness.
        /// </summary>
        public ElementInfo BuildInfo(MagicElement mode)
        {
            var core = ElementDatabase.Get(mode);
            var other = ElementDatabase.Get(mode == A ? B : A);
            var info = core.Clone();
            info.DisplayName = Name;
            info.MovementName = ElementMoves.Basic(A) + " + " + ElementMoves.Advanced(B);
            info.Description = Recipe;
            info.CastHint = HowText.Replace("\n", "   |   ");
            info.Color = Color;
            info.GlowColor = GlowColor;
            info.Speed = Stats.Speed;
            info.Steadiness = Stats.Steadiness;
            info.GravityScale = Stats.Gravity;
            info.Acceleration = Stats.Acceleration;
            info.AirControl = Stats.AirControl;
            info.Friction = Stats.Friction;
            info.AdditiveFx = core.AdditiveFx && other.AdditiveFx;
            return info;
        }

        public SpellModifiers ModifiersForCore() => ModifiersFor(A);

        /// <summary>How the shared stride differs from the stride of the element whose mode is running.</summary>
        public SpellModifiers ModifiersFor(MagicElement mode)
        {
            var c = ElementDatabase.Get(mode);
            return new SpellModifiers
            {
                Active = true,
                Speed = Mathf.Clamp(Stats.Speed / Mathf.Max(0.05f, c.Speed), 0.35f, 2.5f),
                Acceleration = Mathf.Clamp(Stats.Acceleration / Mathf.Max(0.05f, c.Acceleration), 0.3f, 3f),
                AirControl = Mathf.Clamp(Stats.AirControl / Mathf.Max(0.05f, c.AirControl), 0.2f, 4f),
                Friction = Mathf.Clamp(Stats.Friction / Mathf.Max(0.05f, c.Friction), 0.2f, 4f),
                // Less steady than the core: the stride sways (the core's own casts already use Steadiness).
                Wobble = Mathf.Clamp01(c.Steadiness - Stats.Steadiness + (1f - Stats.Steadiness) * 0.4f),
            };
        }

        public string Recipe => ElementDatabase.Get(A).DisplayName + " + " + ElementDatabase.Get(B).DisplayName;

        public string StatsText()
        {
            var sb = new StringBuilder();
            sb.Append("POWER  (from ").Append(PowerFrom).Append(")\n");
            Bar(sb, "Speed", Stats.Speed, 1f);
            Bar(sb, "Acceleration", Stats.Acceleration, 2f);
            Bar(sb, "Air control", Stats.AirControl, 2f);
            sb.Append("CONTROL  (from ").Append(ControlFrom).Append(")\n");
            Bar(sb, "Steadiness", Stats.Steadiness, 1f);
            Bar(sb, "Friction", Stats.Friction, 2f);
            Bar(sb, "Gravity", Stats.Gravity, 2f);
            return sb.ToString();
        }

        static void Bar(StringBuilder sb, string label, float value, float max)
        {
            int filled = Mathf.Clamp(Mathf.RoundToInt(value / max * 10f), 0, 10);
            sb.Append(label.PadRight(14)).Append(new string('|', filled)).Append(new string('.', 10 - filled))
              .Append("  ").Append(value.ToString("0.00")).Append('\n');
        }
    }

    /// <summary>
    /// Each element's two kinds of movement: the BASIC one (the trigger cast) and the ADVANCED one (its
    /// special button). A custom spell takes the basic move of its first element and the advanced move of
    /// its second.
    /// </summary>
    public static class ElementMoves
    {
        static readonly string[] BasicNames =
        {
            "Lightning Blink", "Blaze Blast", "Radiant Beam", "Stone Leap",
            "Verdant Vine", "Tidal Glide", "Shadow Paths", "Zephyr Soar",
        };
        static readonly string[] BasicHows =
        {
            "hold the trigger to aim, release to blink",
            "hold the trigger to ride a fire blast",
            "hold the trigger to glide along a beam",
            "hold the trigger to charge pillars, release to ride them",
            "trigger: a vine to a plant, swing, release to fling (hold Space / A first: charged vine)",
            "hold the trigger to ride a wave",
            "point at a shadow path, trigger to slip along it",
            "hold the trigger to soar where the staff points",
        };
        static readonly string[] AdvancedNames =
        {
            "Storm Ride", "Fire Bomb", "Prism Dash & Nuclear Light", "Meteor Dive",
            "Plant Growth", "River Form", "Moon Teleport", "Flight",
        };
        static readonly string[] AdvancedHows =
        {
            "Tab (both sticks): up into the storm clouds, Tab or trigger again to strike down",
            "hold Tab (both sticks) to charge, release to explode and fly up",
            "hold Space (A) to aim a bouncing beam, release to dash; Tab (both sticks) in the air: nuclear light",
            "in the air hold Shift + Space (B + A) to plunge and dig a crater",
            "hold a direction + Space (stick + A) to grow plants that way",
            "Tab (both sticks): become a river, Tab again to take shape; trigger as a river: a lake",
            "at night hold Shift (B) to aim, Space (A) to teleport there",
            "Space (A) to take off, hold to climb, Ctrl / F (B) to sink, double-tap: super speed",
        };

        public static string Basic(MagicElement e) => BasicNames[(int)e];
        public static string BasicHow(MagicElement e) => BasicHows[(int)e];
        public static string Advanced(MagicElement e) => AdvancedNames[(int)e];
        public static string AdvancedHow(MagicElement e) => AdvancedHows[(int)e];
    }

    /// <summary>Multipliers MagicLocomotion applies to the shared stride while a custom spell is active.</summary>
    public struct SpellModifiers
    {
        public bool Active;
        public float Speed, Acceleration, AirControl, Friction, Wobble;
    }

    /// <summary>The 28 two-element combos: names (from the design table) and their movement components.</summary>
    public static class SpellCombos
    {
        static readonly Dictionary<int, string> Names = new Dictionary<int, string>
        {
            { Key(MagicElement.Water, MagicElement.Earth), "Clay" },
            { Key(MagicElement.Water, MagicElement.Fire), "Steam" },
            { Key(MagicElement.Water, MagicElement.Air), "Ice" },
            { Key(MagicElement.Water, MagicElement.Light), "Holy Water" },
            { Key(MagicElement.Water, MagicElement.Nature), "Sea Magic" },
            { Key(MagicElement.Water, MagicElement.Darkness), "Poison" },
            { Key(MagicElement.Water, MagicElement.Electricity), "Storm" },

            { Key(MagicElement.Earth, MagicElement.Fire), "Lava" },
            { Key(MagicElement.Earth, MagicElement.Air), "Super Jump" },
            { Key(MagicElement.Earth, MagicElement.Light), "Desert" },
            { Key(MagicElement.Earth, MagicElement.Nature), "Mountain Woods" },
            { Key(MagicElement.Earth, MagicElement.Darkness), "Coal" },
            { Key(MagicElement.Earth, MagicElement.Electricity), "Technology" },

            { Key(MagicElement.Fire, MagicElement.Air), "Star Explosion" },
            { Key(MagicElement.Fire, MagicElement.Light), "Star" },
            { Key(MagicElement.Fire, MagicElement.Nature), "Spicy Peppers" },
            { Key(MagicElement.Fire, MagicElement.Darkness), "Hell" },
            { Key(MagicElement.Fire, MagicElement.Electricity), "Solar Storm" },

            { Key(MagicElement.Air, MagicElement.Light), "Angelic Flight" },
            { Key(MagicElement.Air, MagicElement.Nature), "Birds" },
            { Key(MagicElement.Air, MagicElement.Darkness), "CO2" },
            { Key(MagicElement.Air, MagicElement.Electricity), "Cloud Magic" },

            { Key(MagicElement.Light, MagicElement.Nature), "Blooming Power" },
            { Key(MagicElement.Light, MagicElement.Darkness), "Cosmos" },
            { Key(MagicElement.Light, MagicElement.Electricity), "Radioactivity" },

            { Key(MagicElement.Nature, MagicElement.Darkness), "Carnivorous Plants" },
            { Key(MagicElement.Nature, MagicElement.Electricity), "Acid" },

            { Key(MagicElement.Darkness, MagicElement.Electricity), "Depression" },
        };

        // Hand-made stats: speed, acceleration, air control | steadiness, friction, gravity.
        static readonly Dictionary<int, SpellStats> Presets = new Dictionary<int, SpellStats>
        {
            // light + light: the sky and energy combos
            { Key(MagicElement.Fire, MagicElement.Air), new SpellStats(0.95f, 1.6f, 1.3f, 0.35f, 0.8f, 0.5f) },          // Star Explosion
            { Key(MagicElement.Air, MagicElement.Light), new SpellStats(0.8f, 1.0f, 1.8f, 1.0f, 1.0f, 0.15f) },          // Angelic Flight
            { Key(MagicElement.Air, MagicElement.Electricity), new SpellStats(0.75f, 1.2f, 1.6f, 0.5f, 0.7f, 0.1f) },    // Cloud Magic
            { Key(MagicElement.Fire, MagicElement.Light), new SpellStats(0.95f, 1.3f, 1.2f, 0.85f, 1.0f, 0.8f) },        // Star
            { Key(MagicElement.Fire, MagicElement.Electricity), new SpellStats(1.0f, 1.6f, 1.0f, 0.2f, 0.9f, 1.0f) },    // Solar Storm
            { Key(MagicElement.Light, MagicElement.Electricity), new SpellStats(0.95f, 1.4f, 1.1f, 0.4f, 1.0f, 0.9f) },  // Radioactivity
            // heavy + heavy: the ground combos
            { Key(MagicElement.Water, MagicElement.Earth), new SpellStats(0.4f, 0.6f, 0.4f, 0.9f, 0.5f, 1.5f) },         // Clay
            { Key(MagicElement.Water, MagicElement.Nature), new SpellStats(0.65f, 0.9f, 0.9f, 0.8f, 0.5f, 0.9f) },       // Sea Magic
            { Key(MagicElement.Water, MagicElement.Darkness), new SpellStats(0.5f, 0.8f, 0.7f, 0.6f, 0.6f, 1.0f) },      // Poison
            { Key(MagicElement.Earth, MagicElement.Nature), new SpellStats(0.45f, 0.7f, 0.6f, 0.95f, 1.4f, 1.4f) },      // Mountain Woods
            { Key(MagicElement.Earth, MagicElement.Darkness), new SpellStats(0.35f, 0.6f, 0.4f, 0.95f, 1.5f, 1.7f) },    // Coal
            { Key(MagicElement.Nature, MagicElement.Darkness), new SpellStats(0.6f, 1.3f, 0.8f, 0.55f, 1.2f, 1.0f) },    // Carnivorous Plants
        };

        /// <summary>Mixed combos where the light/heavy rule felt wrong: these fields replace the computed ones.</summary>
        static SpellStats Override(int key, SpellStats s)
        {
            if (key == Key(MagicElement.Water, MagicElement.Electricity)) s.Steadiness = 0.3f;   // Storm: chaotic, not smooth
            if (key == Key(MagicElement.Darkness, MagicElement.Electricity))                     // Depression: slow and heavy
            {
                s.Speed = 0.3f; s.Acceleration = 0.5f; s.AirControl = 0.4f; s.Gravity = 1.4f;
            }
            return s;
        }

        static int Key(MagicElement a, MagicElement b)
        {
            int x = (int)a, y = (int)b;
            return x < y ? x * 16 + y : y * 16 + x;
        }

        public static string NameOf(MagicElement a, MagicElement b)
        {
            if (a == b) return ElementDatabase.Get(a).DisplayName;
            return Names.TryGetValue(Key(a, b), out var n) ? n : ElementDatabase.Get(a).DisplayName + " " + ElementDatabase.Get(b).DisplayName;
        }

        public static SpellStats StatsOf(MagicElement a, MagicElement b, out string powerFrom, out string controlFrom)
        {
            var ia = ElementDatabase.Get(a);
            var ib = ElementDatabase.Get(b);
            int key = Key(a, b);
            SpellStats s;
            if (ia.IsLight != ib.IsLight)
            {
                var light = ia.IsLight ? ia : ib;
                var heavy = ia.IsLight ? ib : ia;
                s = new SpellStats(light.Speed, light.Acceleration, light.AirControl,
                    heavy.Steadiness, heavy.Friction, light.GravityScale * heavy.GravityScale);
                powerFrom = light.DisplayName;
                controlFrom = heavy.DisplayName;
            }
            else
            {
                if (!Presets.TryGetValue(key, out s))
                    s = new SpellStats((ia.Speed + ib.Speed) * 0.5f, (ia.Acceleration + ib.Acceleration) * 0.5f,
                        (ia.AirControl + ib.AirControl) * 0.5f, (ia.Steadiness + ib.Steadiness) * 0.5f,
                        (ia.Friction + ib.Friction) * 0.5f, (ia.GravityScale + ib.GravityScale) * 0.5f);
                powerFrom = controlFrom = ia.DisplayName + " + " + ib.DisplayName;
            }
            return Override(key, s);
        }
    }

    /// <summary>
    /// The user's forged spells (up to 8, one wheel page). Saved between sessions in PlayerPrefs.
    /// Forging a spell that is already in the book moves it to the newest slot; a full book drops the oldest.
    /// </summary>
    public static class SpellBook
    {
        public const int Capacity = 8;
        const string PrefsKey = "MagicalLocomotion.SpellBook";

        static List<CustomSpell> spells;
        public static event Action Changed;

        public static IReadOnlyList<CustomSpell> Spells { get { Load(); return spells; } }
        public static int Count => Spells.Count;
        public static CustomSpell Get(int i) => i >= 0 && i < Count ? spells[i] : null;

        public static int IndexOf(CustomSpell spell)
        {
            if (spell == null) return -1;
            Load();
            for (int i = 0; i < spells.Count; i++)
                if (spells[i] == spell || (spells[i].Core == spell.Core && spells[i].B == spell.B)) return i;
            return -1;
        }

        /// <summary>Adds the spell (or finds the same recipe) and returns the instance stored in the book.</summary>
        public static CustomSpell Add(CustomSpell spell)
        {
            Load();
            int existing = IndexOf(spell);
            if (existing >= 0) spells.RemoveAt(existing);
            while (spells.Count >= Capacity) spells.RemoveAt(0);
            spells.Add(spell);
            Save();
            Changed?.Invoke();
            return spell;
        }

        public static void Clear()
        {
            Load();
            spells.Clear();
            Save();
            Changed?.Invoke();
        }

        static void Load()
        {
            if (spells != null) return;
            spells = new List<CustomSpell>();
            string data = PlayerPrefs.GetString(PrefsKey, "");
            foreach (string entry in data.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = entry.Split(',');
                if (p.Length == 2 && int.TryParse(p[0], out int a) && int.TryParse(p[1], out int b)
                    && a >= 0 && a < ElementDatabase.Count && b >= 0 && b < ElementDatabase.Count && a != b)
                    spells.Add(new CustomSpell((MagicElement)a, (MagicElement)b));
            }
        }

        static void Save()
        {
            var sb = new StringBuilder();
            foreach (var s in spells) sb.Append((int)s.Core).Append(',').Append((int)s.B).Append(';');
            PlayerPrefs.SetString(PrefsKey, sb.ToString());
            PlayerPrefs.Save();
        }

        // Domain reload may be off in the editor: start each Play with a fresh load.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            spells = null;
            Changed = null;
        }
    }
}
