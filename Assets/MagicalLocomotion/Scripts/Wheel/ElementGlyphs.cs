using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The element symbols from the sketchbook, as strokes in a -1..1 square.
    /// Drawn with LineRenderers so they look like brush strokes on the painted discs.
    /// </summary>
    public static class ElementGlyphs
    {
        public static List<Vector2[]> Get(MagicElement e)
        {
            switch (e)
            {
                case MagicElement.Water: return Water();
                case MagicElement.Earth: return Earth();
                case MagicElement.Light: return Light();
                case MagicElement.Fire: return Fire();
                case MagicElement.Electricity: return Electricity();
                case MagicElement.Air: return Air();
                case MagicElement.Darkness: return Darkness();
                case MagicElement.Nature: return Nature();
            }
            return new List<Vector2[]>();
        }

        /// <summary>Glyph stroke width relative to the glyph size.</summary>
        public static float StrokeWidth(MagicElement e)
        {
            switch (e)
            {
                case MagicElement.Electricity: return 0.26f;
                case MagicElement.Darkness: return 0.24f;
                case MagicElement.Light: return 0.12f;
                default: return 0.14f;
            }
        }

        // Three rolling waves, like the white swirls on the navy disc.
        static List<Vector2[]> Water()
        {
            var strokes = new List<Vector2[]>();
            for (int w = 0; w < 3; w++)
            {
                float y = 0.5f - w * 0.5f;
                var pts = new List<Vector2>();
                for (int i = 0; i <= 24; i++)
                {
                    float t = i / 24f;
                    float x = Mathf.Lerp(-0.75f, 0.75f, t);
                    pts.Add(new Vector2(x, y + Mathf.Sin(t * Mathf.PI * 2.2f + w * 0.9f) * 0.13f));
                }
                if (w == 0)
                {
                    // little curl at the crest
                    Vector2 end = pts[pts.Count - 1];
                    for (int i = 1; i <= 10; i++)
                    {
                        float a = i / 10f * Mathf.PI * 1.4f;
                        pts.Add(end + new Vector2(-Mathf.Sin(a) * 0.14f, -0.14f + Mathf.Cos(a) * 0.14f));
                    }
                }
                strokes.Add(pts.ToArray());
            }
            return strokes;
        }

        // Square frame around an arch, like the blue frame and gold "A" on the peach disc.
        static List<Vector2[]> Earth()
        {
            return new List<Vector2[]>
            {
                new[] { new Vector2(-0.78f, -0.25f), new Vector2(-0.78f, 0.78f), new Vector2(0.78f, 0.78f), new Vector2(0.78f, -0.25f) },
                new[] { new Vector2(-0.42f, -0.75f), new Vector2(-0.42f, 0.32f), new Vector2(0.42f, 0.32f), new Vector2(0.42f, -0.75f) },
                new[] { new Vector2(-0.42f, -0.18f), new Vector2(0.42f, -0.18f) },
            };
        }

        // Eight pointed star.
        static List<Vector2[]> Light()
        {
            var pts = new Vector2[17];
            for (int i = 0; i <= 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                float r = (i % 2 == 0) ? 0.88f : 0.36f;
                pts[i] = new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r);
            }
            var core = new Vector2[13];
            for (int i = 0; i <= 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                core[i] = new Vector2(Mathf.Sin(a) * 0.16f, Mathf.Cos(a) * 0.16f);
            }
            return new List<Vector2[]> { pts, core };
        }

        // Flame with an inner flame.
        static List<Vector2[]> Fire()
        {
            Vector2[] outer =
            {
                new Vector2(0f, -0.82f), new Vector2(0.52f, -0.6f), new Vector2(0.66f, -0.12f), new Vector2(0.44f, 0.32f),
                new Vector2(0.24f, 0.5f), new Vector2(0.3f, 0.88f), new Vector2(-0.06f, 0.58f), new Vector2(-0.36f, 0.66f),
                new Vector2(-0.52f, 0.2f), new Vector2(-0.66f, -0.2f), new Vector2(-0.5f, -0.62f), new Vector2(0f, -0.82f),
            };
            Vector2[] inner =
            {
                new Vector2(0f, -0.56f), new Vector2(0.26f, -0.36f), new Vector2(0.24f, 0f), new Vector2(0.06f, 0.22f),
                new Vector2(0f, 0.02f), new Vector2(-0.2f, 0.06f), new Vector2(-0.26f, -0.3f), new Vector2(0f, -0.56f),
            };
            return new List<Vector2[]> { CatmullRom(outer, 6), CatmullRom(inner, 6) };
        }

        // Zig-zag bolt.
        static List<Vector2[]> Electricity()
        {
            return new List<Vector2[]>
            {
                new[] { new Vector2(0.28f, 0.86f), new Vector2(-0.24f, 0.12f), new Vector2(0.22f, 0.04f), new Vector2(-0.28f, -0.86f) },
            };
        }

        // Spiral.
        static List<Vector2[]> Air()
        {
            var pts = new List<Vector2>();
            const int n = 60;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float a = t * Mathf.PI * 2f * 2.2f;
                float r = Mathf.Lerp(0.08f, 0.82f, t);
                pts.Add(new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r));
            }
            return new List<Vector2[]> { pts.ToArray() };
        }

        // Crescent "C" with a small moon, as on the plum disc.
        static List<Vector2[]> Darkness()
        {
            var arc = new List<Vector2>();
            for (int i = 0; i <= 28; i++)
            {
                float a = (130f + 280f * i / 28f) * Mathf.Deg2Rad;
                arc.Add(new Vector2(Mathf.Sin(a) * 0.6f, Mathf.Cos(a) * 0.6f));
            }
            var dot = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                dot.Add(new Vector2(0.42f + Mathf.Sin(a) * 0.1f, 0.02f + Mathf.Cos(a) * 0.1f));
            }
            return new List<Vector2[]> { arc.ToArray(), dot.ToArray() };
        }

        // Sprout: stem and two leaves.
        static List<Vector2[]> Nature()
        {
            var stem = CatmullRom(new[] { new Vector2(0.05f, -0.85f), new Vector2(-0.05f, -0.35f), new Vector2(0.02f, 0.1f), new Vector2(0.12f, 0.45f) }, 6);
            return new List<Vector2[]>
            {
                stem,
                Leaf(new Vector2(0f, -0.2f), new Vector2(-0.72f, 0.3f), 0.26f),
                Leaf(new Vector2(0.06f, 0.08f), new Vector2(0.64f, 0.72f), 0.24f),
            };
        }

        static Vector2[] Leaf(Vector2 from, Vector2 to, float width)
        {
            Vector2 dir = to - from;
            Vector2 n = new Vector2(-dir.y, dir.x).normalized;
            var pts = new List<Vector2>();
            const int k = 12;
            for (int i = 0; i <= k; i++)
            {
                float t = i / (float)k;
                pts.Add(from + dir * t + n * Mathf.Sin(t * Mathf.PI) * width);
            }
            for (int i = k - 1; i >= 0; i--)
            {
                float t = i / (float)k;
                pts.Add(from + dir * t - n * Mathf.Sin(t * Mathf.PI) * width * 0.6f);
            }
            return pts.ToArray();
        }

        public static Vector2[] CatmullRom(Vector2[] p, int subdivisions)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector2 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, p.Length - 1)];
                for (int s = 0; s < subdivisions; s++)
                {
                    float t = s / (float)subdivisions;
                    float t2 = t * t, t3 = t2 * t;
                    result.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            result.Add(p[p.Length - 1]);
            return result.ToArray();
        }
    }
}
