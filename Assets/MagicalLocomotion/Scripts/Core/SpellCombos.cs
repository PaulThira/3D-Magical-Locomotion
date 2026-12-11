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
    /// The movement components of a SIX-element spell (slots 5 and 6 in the Spell Creator; not playable yet,
    /// this is the rule they will use).
    ///
    /// Light elements form a priority queue, FIRE > LIGHT > ELECTRICITY > AIR: of those in the spell, the
    /// 1st gives acceleration, the 2nd speed, the 3rd air control and the 4th steadiness.
    /// Dark elements give the control half: gravity is 50 / 50 Water and Darkness, steadiness 50 / 50 Earth
    /// and Nature.
    ///
    /// A six-element spell always has at least two light and two dark elements, so some roles can be empty:
    /// - fewer than 3 light elements: air control is the average of the light elements there are;
    /// - a 4th light element shares steadiness 50 / 50 with the dark elements' steadiness;
    /// - Water or Darkness missing: gravity from the one there is; both missing: from Earth and Nature;
    /// - Earth or Nature missing: steadiness from the one there is; both missing: from Water and Darkness;
    /// - friction (no rule given): the average of the dark elements.
    /// </summary>
    public static class SixElementStats
    {
        public static readonly MagicElement[] LightOrder = { MagicElement.Fire, MagicElement.Light, MagicElement.Electricity, MagicElement.Air };

        public static SpellStats For(IReadOnlyList<MagicElement> elements)
        {
            var light = new List<ElementInfo>();
            foreach (var e in LightOrder)
                if (Contains(elements, e)) light.Add(ElementDatabase.Get(e));
            var dark = new List<ElementInfo>();
            foreach (var e in elements)
                if (Array.IndexOf(LightOrder, e) < 0) dark.Add(ElementDatabase.Get(e));

            float lightAvgAir = Average(light, i => i.AirControl, 1f);
            float acceleration = light.Count > 0 ? light[0].Acceleration : 1f;
            float speed = light.Count > 1 ? light[1].Speed : light.Count > 0 ? light[0].Speed : 0.6f;
            float airControl = light.Count > 2 ? light[2].AirControl : lightAvgAir;

            float gravity = Pair(elements, MagicElement.Water, MagicElement.Darkness, i => i.GravityScale)
                ?? Pair(elements, MagicElement.Earth, MagicElement.Nature, i => i.GravityScale) ?? 1f;
            float steadiness = Pair(elements, MagicElement.Earth, MagicElement.Nature, i => i.Steadiness)
                ?? Pair(elements, MagicElement.Water, MagicElement.Darkness, i => i.Steadiness) ?? 0.7f;
            if (light.Count > 3) steadiness = (steadiness + light[3].Steadiness) * 0.5f;
            float friction = Average(dark, i => i.Friction, 1f);

            return new SpellStats(speed, acceleration, airControl, steadiness, friction, gravity);
        }

        static bool Contains(IReadOnlyList<MagicElement> list, MagicElement e)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == e) return true;
            return false;
        }

        /// <summary>50 / 50 of the two elements' value; the one there is if only one is in the spell; null if neither.</summary>
        static float? Pair(IReadOnlyList<MagicElement> list, MagicElement a, MagicElement b, Func<ElementInfo, float> value)
        {
            bool hasA = Contains(list, a), hasB = Contains(list, b);
            if (hasA && hasB) return (value(ElementDatabase.Get(a)) + value(ElementDatabase.Get(b))) * 0.5f;
            if (hasA) return value(ElementDatabase.Get(a));
            if (hasB) return value(ElementDatabase.Get(b));
            return null;
        }

        static float Average(List<ElementInfo> infos, Func<ElementInfo, float> value, float fallback)
        {
            if (infos.Count == 0) return fallback;
            float sum = 0f;
            foreach (var i in infos) sum += value(i);
            return sum / infos.Count;
        }
    }

    /// <summary>
    /// A spell the user made from two elements: the BASIC movement (trigger cast) of the first element A and
    /// the ADVANCED movement (Tab / Space / Shift move) of the second element B.
    ///
    /// A FOUR-element spell merges two combos (A + B and C + D, all four different): A still gives the basic
    /// move and B the advanced one, and the special move (Shift + Tab + Space) chains the advanced moves of
    /// C and D. Its components are all four elements' components added together.
    /// </summary>
    public sealed class CustomSpell
    {
        public readonly MagicElement A, B;
        /// <summary>The merged second combo of a four-element spell (both null for a two-element spell).</summary>
        public readonly MagicElement? C, D;
        /// <summary>Four elements or more (a six-element spell is a four-element one with a third combo).</summary>
        public bool IsQuad => C.HasValue;
        /// <summary>The third combo of a six-element spell (both null otherwise).</summary>
        public readonly MagicElement? E, F;
        /// <summary>
        /// A six-element spell: elements 1 and 2 are basic moves, 3 and 4 advanced moves, 5 and 6 go off
        /// together, and V rides the merged shape. Its stats follow <see cref="SixElementStats"/>.
        /// </summary>
        public bool IsHexa => E.HasValue;
        /// <summary>How many elements: 2, 4 or 6.</summary>
        public int Count => IsHexa ? 6 : IsQuad ? 4 : 2;
        /// <summary>"both", "all four" or "all six".</summary>
        public string AllWord => IsHexa ? "all six" : IsQuad ? "all four" : "both";
        /// <summary>The special's first move (its shape): A, C in a four-element spell, E in a six-element one.</summary>
        public MagicElement SpecialFirst => IsHexa ? E.Value : IsQuad ? C.Value : A;
        /// <summary>The special's second move (the finisher, and its colour): B, D, or F in a six-element spell.</summary>
        public MagicElement SpecialSecond => IsHexa ? F.Value : IsQuad ? D.Value : B;
        /// <summary>The basic element (= A): the spell starts in its mode.</summary>
        public readonly MagicElement Core;
        public readonly string Name;
        public readonly SpellStats Stats;
        /// <summary>Which element gave each half ("Fire", or "Fire + Air" for hand-made combos).</summary>
        public readonly string PowerFrom, ControlFrom;
        public readonly Color Color, GlowColor;

        /// <summary>A two-element spell, or with <paramref name="c"/> and <paramref name="d"/> a four-element one.</summary>
        public CustomSpell(MagicElement core, MagicElement other, MagicElement? c = null, MagicElement? d = null,
            MagicElement? e = null, MagicElement? f = null)
        {
            Core = core;
            A = core;
            B = other;
            if (c.HasValue && d.HasValue) { C = c; D = d; }
            if (IsQuad && e.HasValue && f.HasValue) { E = e; F = f; }
            var a = ElementDatabase.Get(A);
            var b = ElementDatabase.Get(B);
            if (IsHexa)
            {
                Name = SpellCombos.NameOf(A, B, C.Value, D.Value) + " " + SpellCombos.NameOf(E.Value, F.Value);
                Stats = SixElementStats.For(new[] { A, B, C.Value, D.Value, E.Value, F.Value });
                PowerFrom = "the light queue: Fire > Light > Electricity > Air";
                ControlFrom = "Water + Darkness: gravity, Earth + Nature: steadiness";
                Color = GlowColor = Color.clear;
                foreach (var el in new[] { A, B, C.Value, D.Value, E.Value, F.Value })
                {
                    var i = ElementDatabase.Get(el);
                    Color += i.Color / 6f;
                    GlowColor += i.GlowColor / 6f;
                }
            }
            else if (IsQuad)
            {
                Name = SpellCombos.NameOf(A, B, C.Value, D.Value);
                Stats = SpellCombos.StatsOf(A, B, C.Value, D.Value);
                PowerFrom = ControlFrom = "all four elements, added";
                var ic = ElementDatabase.Get(C.Value);
                var id = ElementDatabase.Get(D.Value);
                Color = (a.Color + b.Color + ic.Color + id.Color) * 0.25f;
                GlowColor = (a.GlowColor + b.GlowColor + ic.GlowColor + id.GlowColor) * 0.25f;
            }
            else
            {
                Name = SpellCombos.NameOf(core, other);
                Stats = SpellCombos.StatsOf(core, other, out PowerFrom, out ControlFrom);
                Color = Color.Lerp(a.Color, b.Color, 0.5f);
                GlowColor = Color.Lerp(a.GlowColor, b.GlowColor, 0.5f);
            }
        }

        /// <summary>The merged combos' names, e.g. "Steam" and "Super Jump" (the second is null for two elements).</summary>
        public string FirstComboName => SpellCombos.NameOf(A, B);
        public string SecondComboName => IsQuad ? SpellCombos.NameOf(C.Value, D.Value) : null;
        public string ThirdComboName => IsHexa ? SpellCombos.NameOf(E.Value, F.Value) : null;

        /// <summary>Same elements in the same slots.</summary>
        public bool SameRecipe(CustomSpell o) => o != null && A == o.A && B == o.B && C == o.C && D == o.D && E == o.E && F == o.F;

        public ElementInfo CoreInfo => ElementDatabase.Get(Core);
        public MagicElement Other => B;

        /// <summary>The first element: the spell's BASIC movement (its trigger cast).</summary>
        public ElementInfo BasicInfo => ElementDatabase.Get(A);
        /// <summary>The second element: the spell's ADVANCED movement (its Tab / Space / Shift move).</summary>
        public ElementInfo AdvancedInfo => ElementDatabase.Get(B);

        /// <summary>A BLAST shape was built for this spell: the trigger rides it instead of the first element's basic move.</summary>
        public bool HasBlast => Sketch != null && Sketch.HasBlast;
        /// <summary>A 3D shape or a BLAST shape was made for this spell: V rides it, every element merged.</summary>
        public bool HasShapeRide => Sketch != null && Sketch.ReplacesTrigger;
        /// <summary>The shape ride's name (a vehicle, or Blast Ride), "" without one.</summary>
        public string ShapeRideName => HasShapeRide ? Sketch.TriggerName : "";
        /// <summary>The trigger (Click) is always the first element's basic move.</summary>
        public string BasicName => ElementMoves.Basic(A);
        public string BasicHow => ElementMoves.BasicHow(A);

        /// <summary>V's line in the how-to: the shape ride, all elements merged.</summary>
        public string ShapeRideText => "SHAPE  " + QuadSpecialKey + ": " + ShapeRideName + ", " + AllWord
            + " elements merged - " + Sketch.TriggerHow + "\n" + ShapeElements.RolesText(this);

        /// <summary>"Blaze Blast (Fire)  +  River Form (Water)".</summary>
        public string MovesText => BasicName + " (" + BasicInfo.DisplayName + ")  +  " + ElementMoves.Advanced(B) + " (" + AdvancedInfo.DisplayName + ")"
            + (IsQuad ? "  |  special: " + ComboSpecials.NameFor(this) : "")
            + (HasShapeRide ? "  |  V: " + ShapeRideName : "");

        /// <summary>
        /// A four-element spell's fixed buttons, one per element (desktop, then Quest): the trigger for
        /// element 1's basic move, then the advanced moves of elements 2, 3 and 4, and the special.
        /// </summary>
        public static readonly string[] QuadKeys = { "Click (trigger)", "Z (left trigger)", "X (right grip)", "C (left stick click)" };
        public const string QuadSpecialKey = "V (right stick click)";
        public static readonly string[] QuadKeysDesktop = { "Click", "Z", "X", "C" };
        public static readonly string[] QuadKeysXR = { "Trigger", "L trigger", "R grip", "L stick" };

        /// <summary>
        /// A six-element spell's buttons, one per slot (5 and 6 share one: they go off together). The right grip
        /// is the modifier, like the advanced move of a two-element spell.
        /// </summary>
        public static readonly string[] HexKeys =
        {
            "Click (R trigger)", "Z (hold L trigger)", "X (R grip + R trigger)", "C (R grip + L trigger)",
            "G (left stick click)", "G (left stick click)",
        };
        public static readonly string[] HexKeysDesktop = { "Click", "Z", "X", "C", "G", "G" };
        public static readonly string[] HexKeysXR = { "R trigger", "L trigger", "grip+R trig", "grip+L trig", "L stick", "L stick" };

        /// <summary>The element in slot i (0 to 3; 2 and 3 only in a four-element spell).</summary>
        public MagicElement ElementAt(int i) => i == 0 ? A : i == 1 ? B : i == 2 ? C.Value : i == 3 ? D.Value : i == 4 ? E.Value : F.Value;

        /// <summary>How to use the moves, one line each.</summary>
        public string HowText => IsHexa ? HexHowText : IsQuad ? QuadHowText
            : "BASIC  " + BasicName + ": " + BasicHow
            + "\nADVANCED  " + ElementMoves.Advanced(B) + ": " + ElementMoves.AdvancedHow(B)
            + "\n" + SpecialText
            + (HasShapeRide ? "\n" + ShapeRideText : "");

        /// <summary>A four-element spell: one fixed button per element, the same in every spell.</summary>
        string QuadHowText
        {
            get
            {
                var sb = new StringBuilder();
                sb.Append(QuadKeys[0]).Append(": ").Append(BasicName).Append(" - ").Append(BasicHow).Append('\n');
                for (int i = 1; i < 4; i++)
                    sb.Append(QuadKeys[i]).Append(": ").Append(ElementMoves.Advanced(ElementAt(i)))
                      .Append(" (").Append(ElementDatabase.Get(ElementAt(i)).DisplayName).Append(")").Append(i < 3 ? "   " : "\n");
                sb.Append(SpecialText);
                if (HasShapeRide) sb.Append('\n').Append(ShapeRideText);
                return sb.ToString();
            }
        }

        /// <summary>A six-element spell: two basic moves, two advanced moves, 5 + 6 together, the merged ride.</summary>
        string HexHowText
        {
            get
            {
                var sb = new StringBuilder();
                sb.Append(HexKeys[0]).Append(": ").Append(BasicName).Append(" (").Append(BasicInfo.DisplayName).Append(")   ")
                  .Append(HexKeys[1]).Append(": ").Append(ElementMoves.Basic(B)).Append(" (").Append(AdvancedInfo.DisplayName).Append(")\n");
                for (int i = 2; i < 4; i++)
                    sb.Append(HexKeys[i]).Append(": ").Append(ElementMoves.Advanced(ElementAt(i)))
                      .Append(" (").Append(ElementDatabase.Get(ElementAt(i)).DisplayName).Append(")").Append(i < 3 ? "   " : "\n");
                sb.Append(SpecialText);
                if (HasShapeRide) sb.Append('\n').Append(ShapeRideText);
                return sb.ToString();
            }
        }

        /// <summary>The combo's special move and its chord (four- and six-element spells also have their own key).</summary>
        public string SpecialText => (IsHexa ? "5 + 6  " : "SPECIAL  ") + ComboSpecials.NameFor(this) + ": "
            + (IsHexa ? HexKeys[4] + " or " : IsQuad && !HasShapeRide ? QuadSpecialKey + " or " : "") + "Shift + Tab + Space (B + A + click the left stick)"
            + (Sketch != null && Sketch.HasPath ? " - flies your drawn path, then " + ElementMoves.Advanced(SpecialSecond)
                : IsQuad ? " - " + ElementDatabase.Get(SpecialFirst).DisplayName + " and " + ElementDatabase.Get(SpecialSecond).DisplayName
                    + (IsHexa ? "'s advanced moves together" : "'s advanced moves in a row")
                : " - both advanced moves in a row")
            + ", in " + ElementDatabase.Get(SpecialSecond).DisplayName + "'s colour, " + AllWord + " elements' stats " + (IsHexa ? "(six-element rule)" : "added");

        // ------------------------------------------------------------------ the special move

        /// <summary>
        /// The special's components: both elements' components added together (gravity multiplies, so two
        /// light elements float, steadiness tops out at 1). A four-element spell already adds all four.
        /// </summary>
        public SpellStats SpecialStats
        {
            get
            {
                if (IsQuad) return Stats; // four: all added; six: the six-element rule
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
            var colour = ElementDatabase.Get(SpecialSecond);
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

        /// <summary>
        /// The info a 3D shape (or BLAST shape) ride runs with on V: every element of the spell merged:
        /// their movement components added up and their colours mixed.
        /// </summary>
        public ElementInfo ShapeInfo()
        {
            var info = SpecialInfo(A);
            info.MovementName = ShapeRideName;
            info.Color = Color;
            info.GlowColor = GlowColor;
            info.AdditiveFx = true;
            // Each movement stat from one element of the spell (see ShapeElements), so every order feels different.
            info.Speed = ElementDatabase.Get(ShapeElements.SpeedFrom(this)).Speed;
            info.Acceleration = ElementDatabase.Get(ShapeElements.AccelerationFrom(this)).Acceleration;
            info.GravityScale = ElementDatabase.Get(ShapeElements.GravityFrom(this)).GravityScale;
            info.Steadiness = ElementDatabase.Get(ShapeElements.SteadinessFrom(this)).Steadiness;
            if (IsHexa)
            {
                // Six elements: the six-element rule (light queue, dark 50 / 50) for the merged ride too.
                info.Speed = Stats.Speed;
                info.Acceleration = Stats.Acceleration;
                info.GravityScale = Stats.Gravity;
                info.Steadiness = Stats.Steadiness;
                info.AirControl = Stats.AirControl;
                info.Friction = Stats.Friction;
            }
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
        public SpellSketch Sketch => SketchStore.Get(SketchKey);

        /// <summary>Where this recipe's sketch is kept.</summary>
        public int SketchKey => IsHexa ? SketchStore.HexKey(A, B, C.Value, D.Value, E.Value, F.Value)
            : IsQuad ? SketchStore.QuadKey(A, B, C.Value, D.Value) : SketchStore.PairKey(A, B);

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
            info.MovementName = BasicName + " + " + ElementMoves.Advanced(B) + (IsQuad ? " + " + ComboSpecials.NameFor(this) : "");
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

        /// <summary>"Water + Fire", or "Steam (Water + Fire)  +  Super Jump (Earth + Air)".</summary>
        public string Recipe => !IsQuad ? PairRecipe(A, B)
            : FirstComboName + " (" + PairRecipe(A, B) + ")  +  " + SecondComboName + " (" + PairRecipe(C.Value, D.Value) + ")"
              + (IsHexa ? "  +  " + ThirdComboName + " (" + PairRecipe(E.Value, F.Value) + ")" : "");

        static string PairRecipe(MagicElement a, MagicElement b) => ElementDatabase.Get(a).DisplayName + " + " + ElementDatabase.Get(b).DisplayName;

        public string StatsText()
        {
            var sb = new StringBuilder();
            float k = IsQuad && !IsHexa ? 3f : 1f; // four elements added go well past one element's scale (six take one element each)
            sb.Append("POWER  (from ").Append(PowerFrom).Append(")\n");
            Bar(sb, "Speed", Stats.Speed, 1f * k);
            Bar(sb, "Acceleration", Stats.Acceleration, 2f * k);
            Bar(sb, "Air control", Stats.AirControl, 2f * k);
            sb.Append("CONTROL  (from ").Append(ControlFrom).Append(")\n");
            Bar(sb, "Steadiness", Stats.Steadiness, 1f);
            Bar(sb, "Friction", Stats.Friction, 2f * k);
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
            "Tab (grip + trigger): up into the storm clouds, Tab or trigger again to strike down",
            "hold Tab (grip + trigger) to charge, release to explode and fly up",
            "hold Space (A, or grip + trigger) to aim a bouncing beam, release to dash; Tab (grip + trigger) in the air: nuclear light",
            "in the air hold Shift + Space (B + A, or grip + trigger) to plunge and dig a crater",
            "hold a direction + Space (stick + A), or grip + trigger where you look, to grow plants",
            "Tab (grip + trigger): become a river, Tab again to take shape; trigger as a river: a lake",
            "at night hold Shift (B) to aim, Space (A) to teleport there; or hold grip + trigger to aim, let go of the trigger to go",
            "Space (A, or grip + trigger) to take off, hold to climb, Ctrl / F (B) to sink, double-tap: super speed",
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

        // ------------------------------------------------------------------ four elements

        const MagicElement W = MagicElement.Water, E = MagicElement.Earth, F = MagicElement.Fire, A = MagicElement.Air,
            L = MagicElement.Light, N = MagicElement.Nature, D = MagicElement.Darkness, X = MagicElement.Electricity;

        /// <summary>One name per set of four elements (all 70), the same whichever two combos were merged.</summary>
        static readonly Dictionary<int, string> QuadNames = new Dictionary<int, string>
        {
            { Mask(W, E, F, A), "Primal Elements" },
            { Mask(W, E, F, L), "Hot Springs" },
            { Mask(W, E, F, N), "Volcanic Island" },
            { Mask(W, E, F, D), "Obsidian" },
            { Mask(W, E, F, X), "Forge" },
            { Mask(W, E, A, L), "Rainbow" },
            { Mask(W, E, A, N), "Gaia" },
            { Mask(W, E, A, D), "Swamp Mist" },
            { Mask(W, E, A, X), "Hurricane" },
            { Mask(W, E, L, N), "Garden" },
            { Mask(W, E, L, D), "Eclipse Tide" },
            { Mask(W, E, L, X), "Crystal" },
            { Mask(W, E, N, D), "Bog" },
            { Mask(W, E, N, X), "Primordial Soup" },
            { Mask(W, E, D, X), "Abyss" },

            { Mask(W, F, A, L), "Sun Shower" },
            { Mask(W, F, A, N), "Monsoon" },
            { Mask(W, F, A, D), "Smog" },
            { Mask(W, F, A, X), "Tempest" },
            { Mask(W, F, L, N), "Tropics" },
            { Mask(W, F, L, D), "Sunset" },
            { Mask(W, F, L, X), "Plasma" },
            { Mask(W, F, N, D), "Witch's Brew" },
            { Mask(W, F, N, X), "Jungle Storm" },
            { Mask(W, F, D, X), "Hellstorm" },

            { Mask(W, A, L, N), "Springtime" },
            { Mask(W, A, L, D), "Moon Tide" },
            { Mask(W, A, L, X), "Northern Lights" },
            { Mask(W, A, N, D), "Haunted Marsh" },
            { Mask(W, A, N, X), "Rainforest" },
            { Mask(W, A, D, X), "Dark Tempest" },
            { Mask(W, L, N, D), "Lotus" },
            { Mask(W, L, N, X), "Bioluminescence" },
            { Mask(W, L, D, X), "Lunar Storm" },
            { Mask(W, N, D, X), "Toxic Swamp" },

            { Mask(E, F, A, L), "Sky Forge" },
            { Mask(E, F, A, N), "Wildfire" },
            { Mask(E, F, A, D), "Ash Cloud" },
            { Mask(E, F, A, X), "Volcanic Lightning" },
            { Mask(E, F, L, N), "Harvest" },
            { Mask(E, F, L, D), "Planet Core" },
            { Mask(E, F, L, X), "Machine Age" },
            { Mask(E, F, N, D), "Charred Forest" },
            { Mask(E, F, N, X), "Wild Machine" },
            { Mask(E, F, D, X), "Underworld" },

            { Mask(E, A, L, N), "Mountain Meadow" },
            { Mask(E, A, L, D), "Starry Peak" },
            { Mask(E, A, L, X), "Sky Tower" },
            { Mask(E, A, N, D), "Wolf Woods" },
            { Mask(E, A, N, X), "Thunder Valley" },
            { Mask(E, A, D, X), "Dust Storm" },
            { Mask(E, L, N, D), "Ancient Ruins" },
            { Mask(E, L, N, X), "Solar Garden" },
            { Mask(E, L, D, X), "Geode" },
            { Mask(E, N, D, X), "Cursed Roots" },

            { Mask(F, A, L, N), "Phoenix" },
            { Mask(F, A, L, D), "Comet" },
            { Mask(F, A, L, X), "Supernova" },
            { Mask(F, A, N, D), "Dragon" },
            { Mask(F, A, N, X), "Fireflies" },
            { Mask(F, A, D, X), "Inferno Storm" },
            { Mask(F, L, N, D), "Solstice" },
            { Mask(F, L, N, X), "Life Spark" },
            { Mask(F, L, D, X), "Black Hole" },
            { Mask(F, N, D, X), "Hellvine" },

            { Mask(A, L, N, D), "Spirit Forest" },
            { Mask(A, L, N, X), "Heavenly Garden" },
            { Mask(A, L, D, X), "Galaxy" },
            { Mask(A, N, D, X), "Nightmare" },
            { Mask(L, N, D, X), "Balance" },
        };

        static int Mask(MagicElement a, MagicElement b, MagicElement c, MagicElement d)
            => (1 << (int)a) | (1 << (int)b) | (1 << (int)c) | (1 << (int)d);

        /// <summary>How many four-element sets have a name (70).</summary>
        public static int QuadNameCount => QuadNames.Count;

        public static string NameOf(MagicElement a, MagicElement b, MagicElement c, MagicElement d)
            => QuadNames.TryGetValue(Mask(a, b, c, d), out var n) ? n : NameOf(a, b) + " " + NameOf(c, d);

        /// <summary>
        /// A four-element spell's components: all four elements' components added together. Steadiness tops
        /// out at 1 and gravity multiplies (like the special), so Air still makes you light.
        /// </summary>
        public static SpellStats StatsOf(MagicElement a, MagicElement b, MagicElement c, MagicElement d)
        {
            var s = new SpellStats(0f, 0f, 0f, 0f, 0f, 1f);
            foreach (var e in new[] { a, b, c, d })
            {
                var i = ElementDatabase.Get(e);
                s.Speed += i.Speed;
                s.Acceleration += i.Acceleration;
                s.AirControl += i.AirControl;
                s.Steadiness += i.Steadiness;
                s.Friction += i.Friction;
                s.Gravity *= i.GravityScale;
            }
            s.Steadiness = Mathf.Min(1f, s.Steadiness);
            return s;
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
                if (spells[i] == spell || spells[i].SameRecipe(spell)) return i;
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
                // "a,b" for two elements, "a,b,c,d" for four, "a,b,c,d,e,f" for six.
                string[] p = entry.Split(',');
                if (p.Length != 2 && p.Length != 4 && p.Length != 6) continue;
                var e = new int[p.Length];
                bool ok = true;
                for (int i = 0; i < p.Length && ok; i++)
                    ok = int.TryParse(p[i], out e[i]) && e[i] >= 0 && e[i] < ElementDatabase.Count;
                for (int i = 0; i < p.Length && ok; i++)
                    for (int j = i + 1; j < p.Length; j++) ok &= e[i] != e[j];
                if (!ok) continue;
                spells.Add(p.Length == 2
                    ? new CustomSpell((MagicElement)e[0], (MagicElement)e[1])
                    : p.Length == 4
                    ? new CustomSpell((MagicElement)e[0], (MagicElement)e[1], (MagicElement)e[2], (MagicElement)e[3])
                    : new CustomSpell((MagicElement)e[0], (MagicElement)e[1], (MagicElement)e[2], (MagicElement)e[3], (MagicElement)e[4], (MagicElement)e[5]));
            }
        }

        static void Save()
        {
            var sb = new StringBuilder();
            foreach (var s in spells)
            {
                sb.Append((int)s.A).Append(',').Append((int)s.B);
                if (s.IsQuad) sb.Append(',').Append((int)s.C.Value).Append(',').Append((int)s.D.Value);
                if (s.IsHexa) sb.Append(',').Append((int)s.E.Value).Append(',').Append((int)s.F.Value);
                sb.Append(';');
            }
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
