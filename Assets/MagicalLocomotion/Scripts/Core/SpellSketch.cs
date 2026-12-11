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
    /// One piece of a spell's BLAST shape, in metres around your feet (+Z = where you ride, +Y up): a
    /// primitive, a tube drawn freehand, or a surface stretched between two drawn rails. Tubes and surfaces
    /// keep their points around the piece's own pivot, so every piece moves, turns and scales the same way.
    /// </summary>
    [Serializable]
    public class BlastPiece
    {
        public const int Sphere = 0, Cube = 1, Cylinder = 2, Cone = 3, Torus = 4, Tube = 5, Surface = 6;
        public static readonly string[] KindNames = { "Sphere", "Cube", "Cylinder", "Cone", "Torus", "Tube", "Surface" };

        public int Kind;
        public Vector3 Position;
        public Vector3 Euler;
        public Vector3 Scale = Vector3.one;
        /// <summary>Tube: its centre line. Surface: its first rail.</summary>
        public List<Vector3> Points = new List<Vector3>();
        /// <summary>Surface: its second rail.</summary>
        public List<Vector3> Points2 = new List<Vector3>();
        /// <summary>Tube thickness (m, before scaling).</summary>
        public float Radius = 0.2f;

        public Matrix4x4 Matrix => Matrix4x4.TRS(Position, Quaternion.Euler(Euler), Scale);

        public BlastPiece Copy() => JsonUtility.FromJson<BlastPiece>(JsonUtility.ToJson(this));

        /// <summary>This piece mirrored across the middle (x = 0): position, turn and drawn points.</summary>
        public BlastPiece Mirrored()
        {
            var m = Copy();
            m.Position.x = -m.Position.x;
            m.Euler = new Vector3(m.Euler.x, -m.Euler.y, -m.Euler.z);
            for (int i = 0; i < m.Points.Count; i++) m.Points[i] = new Vector3(-m.Points[i].x, m.Points[i].y, m.Points[i].z);
            for (int i = 0; i < m.Points2.Count; i++) m.Points2[i] = new Vector3(-m.Points2[i].x, m.Points2[i].y, m.Points2[i].z);
            return m;
        }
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
        /// <summary>Path units across the ground: the PATH grid (1.2 wide) is the whole 360 m map.</summary>
        public const float PathWorldScale = 300f;
        /// <summary>Path units upward: drawing up a little lifts you tens of metres, not hundreds.</summary>
        public const float PathHeightScale = 40f;
        public const float LookWorldScale = 1.8f;
        public static readonly string[] ProfileNames = { "Round", "Flat", "Ribbon" };

        public List<SketchStroke> Strokes = new List<SketchStroke>();
        /// <summary>The BLAST shape: ridden on the trigger like Water's wave (see <see cref="BlastRide"/>).</summary>
        public List<BlastPiece> Blast = new List<BlastPiece>();

        public bool HasPath => PathPoints().Count > 1;
        public bool HasLook => Strokes.Exists(s => !s.Path && s.Points.Count > 1);
        public bool HasBlast => Blast != null && Blast.Count > 0;

        /// <summary>
        /// The 3D SHAPE picked in the SHAPE tab (0 = none). It is part of the spell's look and also a vehicle with
        /// its own way of moving you, ridden on the trigger (see <see cref="VehicleRide"/>).
        /// </summary>
        public int Vehicle;
        /// <summary>The vehicle's size (1 = normal); bigger ones are faster and heavier.</summary>
        public float VehicleSize = 1f;

        public const int NoVehicle = 0, Ball = 1, Pod = 2, Tunnel = 3, Board = 4, Lift = 5;
        /// <summary>The SHAPE tab's buttons (None = no shape: the trigger is the basic move, or the blast ride).</summary>
        public static readonly string[] VehicleLabels = { "None", "Sphere", "Capsule", "Tube", "Disc", "Cube" };
        public static readonly string[] VehicleShapes = { "your blast shape", "a sphere", "a capsule", "a tube", "a disc", "a cube" };
        public static readonly string[] VehicleMoves = { "Blast Ride", "Rolling Orb", "Sky Pod", "Tunnel Dash", "Hover Disc", "Cube Launch" };
        public static readonly string[] VehicleHow =
        {
            "hold V to ride your blast shape like a wave (look to steer), let go to glide off",
            "hold V to roll inside a ball where you look: it speeds up downhill and bounces off walls, Space hops",
            "hold V to fly a pod where you look, Space / Ctrl to climb and sink, let go to drop out",
            "press V: a tube shoots out where you look and pulls you through it, hold to chain the next one",
            "hold V to skim on a hover disc above the ground, drifting round corners, Space to hop",
            "hold V: a cube under your feet launches you into the air with a shockwave in your colours; steer with the stick, land still holding V to launch again",
        };

        public bool HasVehicle => Vehicle > NoVehicle && Vehicle < VehicleLabels.Length;
        /// <summary>The vehicle's size, safe for sketches saved before sizes existed.</summary>
        public float VehicleScale => VehicleSize > 0.01f ? Mathf.Clamp(VehicleSize, 0.5f, 2.5f) : 1f;

        public bool IsEmpty => Strokes.Count == 0 && !HasBlast && !HasVehicle;

        /// <summary>True if the trigger move is replaced: by a vehicle, or else by riding the blast shape.</summary>
        public bool ReplacesTrigger => HasVehicle || HasBlast;
        /// <summary>Index into <see cref="VehicleMoves"/> / <see cref="VehicleHow"/> of the trigger move (0 = Blast Ride).</summary>
        public int TriggerMove => HasVehicle ? Vehicle : NoVehicle;
        public string TriggerName => VehicleMoves[TriggerMove];
        public string TriggerHow => VehicleHow[TriggerMove];

        /// <summary>
        /// How much of the map the PATH grid covers: 1 = the whole map, down to <see cref="MinPathScale"/> (an 18 m patch).
        /// Saved with the sketch (older sketches load as the whole map).
        /// </summary>
        public float PathScale = 1f;
        public const float MinPathScale = 0.05f;
        /// <summary>Metres per path unit across the ground, at this sketch's scale.</summary>
        public float PathMetres => PathWorldScale * Mathf.Clamp(PathScale, MinPathScale, 1f);
        /// <summary>Metres per path unit upward: <see cref="PathHeightScale"/>, but never more than across (small maps stay low).</summary>
        public float PathHeightMetres => Mathf.Min(PathHeightScale, PathMetres);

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

        /// <summary>A two-element spell's key (below 128).</summary>
        public static int PairKey(MagicElement a, MagicElement b) => (int)a * 16 + (int)b;

        /// <summary>A four-element spell's key (1000 and up, so it never meets a pair's).</summary>
        public static int QuadKey(MagicElement a, MagicElement b, MagicElement c, MagicElement d)
            => 1000 + (((int)a * 8 + (int)b) * 8 + (int)c) * 8 + (int)d;

        /// <summary>A six-element spell's key (10000 and up, above every four-element key).</summary>
        public static int HexKey(MagicElement a, MagicElement b, MagicElement c, MagicElement d, MagicElement e, MagicElement f)
            => 10000 + ((((((int)a * 8 + (int)b) * 8 + (int)c) * 8 + (int)d) * 8 + (int)e) * 8 + (int)f);

        public static SpellSketch Get(MagicElement a, MagicElement b) => Get(PairKey(a, b));
        public static void Set(MagicElement a, MagicElement b, SpellSketch sketch) => Set(PairKey(a, b), sketch);

        /// <summary>The spell's sketch, or null if nothing was drawn for it.</summary>
        public static SpellSketch Get(int k)
        {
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

        public static void Set(int k, SpellSketch sketch)
        {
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
