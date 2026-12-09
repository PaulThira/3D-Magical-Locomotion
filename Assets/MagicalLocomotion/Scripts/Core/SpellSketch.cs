using System;
using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>One 3D line drawn in the Spell Creator's sketch stage.</summary>
    [Serializable]
    public class SketchStroke
    {
        /// <summary>True: part of the spell's PATH (its movement). False: part of its LOOK (the shape around you).</summary>
        public bool Path;
        /// <summary>0 round, 1 flat, 2 ribbon (see <see cref="SpellSketch.ProfileNames"/>).</summary>
        public int Profile;
        public List<Vector3> Points = new List<Vector3>();
    }

    /// <summary>
    /// What a spell's creator drew for it, Gravity Sketch style:
    ///   PATH strokes, in path units (1 = <see cref="PathWorldScale"/> metres; you start at 0, facing +Z,
    ///        +Y up). They chain into one line the special move flies you along.
    ///   LOOK strokes, in figure heights (0 = your feet, 1 = the top of your head, facing +Z). They glow
    ///        around you while you cast.
    /// </summary>
    [Serializable]
    public class SpellSketch
    {
        public const float PathWorldScale = 30f;
        public const float LookWorldScale = 1.8f;
        public static readonly string[] ProfileNames = { "Round", "Flat", "Ribbon" };

        public List<SketchStroke> Strokes = new List<SketchStroke>();

        public bool HasPath => PathPoints().Count > 1;
        public bool HasLook => Strokes.Exists(s => !s.Path && s.Points.Count > 1);
        public bool IsEmpty => Strokes.Count == 0;

        public SpellSketch Clone() => JsonUtility.FromJson<SpellSketch>(JsonUtility.ToJson(this));

        /// <summary>All path strokes as one line, in drawing order (each stroke continues the last one).</summary>
        public List<Vector3> PathPoints()
        {
            var pts = new List<Vector3>();
            foreach (var s in Strokes)
            {
                if (!s.Path) continue;
                foreach (var p in s.Points)
                    if (pts.Count == 0 || (pts[pts.Count - 1] - p).sqrMagnitude > 1e-8f) pts.Add(p);
            }
            return pts;
        }

        /// <summary>Where the next path stroke starts: the end of the path so far (or your feet).</summary>
        public Vector3 PathEnd()
        {
            for (int i = Strokes.Count - 1; i >= 0; i--)
                if (Strokes[i].Path && Strokes[i].Points.Count > 0) return Strokes[i].Points[Strokes[i].Points.Count - 1];
            return Vector3.zero;
        }

        /// <summary>Width along a stroke for its profile (the ribbon swells in the middle and tapers).</summary>
        public static AnimationCurve WidthCurve(int profile)
        {
            switch (profile)
            {
                case 1: return AnimationCurve.Constant(0f, 1f, 0.45f);
                case 2: return new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.5f, 1.8f), new Keyframe(1f, 0.2f));
                default: return AnimationCurve.Constant(0f, 1f, 1f);
            }
        }

        /// <summary>Applies a profile to a line: round caps for round strokes, none for flat and ribbon.</summary>
        public static void Style(LineRenderer lr, int profile, float width)
        {
            lr.widthMultiplier = width;
            lr.widthCurve = WidthCurve(profile);
            lr.numCapVertices = profile == 0 ? 6 : 0;
            lr.numCornerVertices = profile == 0 ? 4 : 2;
            lr.alignment = profile == 1 ? LineAlignment.TransformZ : LineAlignment.View;
        }
    }

    /// <summary>The sketches of the spells, one per spell (first + second element), kept in PlayerPrefs.</summary>
    public static class SketchStore
    {
        const string PrefsKey = "MagicalLocomotion.Sketch.";
        static readonly Dictionary<int, SpellSketch> cache = new Dictionary<int, SpellSketch>();

        static int Key(MagicElement a, MagicElement b) => (int)a * 16 + (int)b;

        /// <summary>The spell's sketch, or null if nothing was drawn for it.</summary>
        public static SpellSketch Get(MagicElement a, MagicElement b)
        {
            int k = Key(a, b);
            if (cache.TryGetValue(k, out var s)) return s;
            string json = PlayerPrefs.GetString(PrefsKey + k, "");
            s = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { s = JsonUtility.FromJson<SpellSketch>(json); } catch (Exception) { s = null; }
                if (s != null && s.IsEmpty) s = null;
            }
            cache[k] = s;
            return s;
        }

        public static void Set(MagicElement a, MagicElement b, SpellSketch sketch)
        {
            int k = Key(a, b);
            if (sketch == null || sketch.IsEmpty)
            {
                cache[k] = null;
                PlayerPrefs.DeleteKey(PrefsKey + k);
            }
            else
            {
                cache[k] = sketch.Clone();
                PlayerPrefs.SetString(PrefsKey + k, JsonUtility.ToJson(sketch));
            }
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache.Clear();
    }
}
