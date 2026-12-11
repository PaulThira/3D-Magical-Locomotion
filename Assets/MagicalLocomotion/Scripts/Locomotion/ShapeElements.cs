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
        // ------------------------------------------------------------------ the ride's movement stats

        // Each movement stat of the ride comes from ONE element, not added up:
        //   four elements: speed 1st, acceleration 2nd, gravity 3rd, steadiness 4th;
        //   two elements:  speed and acceleration 1st, gravity and steadiness 2nd.
        public static MagicElement SpeedFrom(CustomSpell s) => s.A;
        public static MagicElement AccelerationFrom(CustomSpell s) => s.IsQuad ? s.B : s.A;
        public static MagicElement GravityFrom(CustomSpell s) => s.IsQuad ? s.C.Value : s.B;
        public static MagicElement SteadinessFrom(CustomSpell s) => s.IsQuad ? s.D.Value : s.B;

        /// <summary>"speed Fire 0.85, acceleration Water 0.8, gravity Air 0.2, steadiness Earth 1.0".</summary>
        public static string StatsText(CustomSpell s)
        {
            if (s.IsHexa)
            {
                var t = s.Stats;
                return "  six-element rule: speed " + t.Speed.ToString("0.0#") + ", acceleration " + t.Acceleration.ToString("0.0#")
                    + ", air control " + t.AirControl.ToString("0.0#") + ",\n  gravity " + t.Gravity.ToString("0.0#") + ", steadiness " + t.Steadiness.ToString("0.0#");
            }
            var sp = ElementDatabase.Get(SpeedFrom(s));
            var ac = ElementDatabase.Get(AccelerationFrom(s));
            var gr = ElementDatabase.Get(GravityFrom(s));
            var st = ElementDatabase.Get(SteadinessFrom(s));
            return "  speed " + sp.DisplayName + " " + sp.Speed.ToString("0.0#") + ", acceleration " + ac.DisplayName + " " + ac.Acceleration.ToString("0.0#")
                + ",\n  gravity " + gr.DisplayName + " " + gr.GravityScale.ToString("0.0#") + ", steadiness " + st.DisplayName + " " + st.Steadiness.ToString("0.0#");
        }

        // ------------------------------------------------------------------ surface (1st element)

        static readonly string[] Surfaces =
        {
            "crackles: snaps up to speed",               // Electricity
            "throws fire sparks",                        // Fire
            "sparkles with light",                       // Light
            "lands with a slam",                         // Earth
            "climbs walls on vines",                     // Nature
            "slides, keeping its momentum",              // Water
            "trails wisps of shadow",                    // Darkness
            "trails wind",                               // Air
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
            "a giant lily pad under you",                // Nature
            "becomes a wave: glide on",                  // Water
            "shadow-jump forward",                       // Darkness
            "flings you high to glide down",             // Air
        };

        public static string SurfaceText(MagicElement e) => Surfaces[(int)e];
        public static string AbilityText(MagicElement e) => Abilities[(int)e];
        public static string FinisherText(MagicElement e) => Finishers[(int)e];

        // ------------------------------------------------------------------ which element does what

        public static MagicElement Surface(CustomSpell s) => s.A;

        /// <summary>Which element leaves its mark on the world while you ride: the first of these the spell has.</summary>
        public static readonly MagicElement[] MarkOrder =
        {
            MagicElement.Fire, MagicElement.Earth, MagicElement.Water, MagicElement.Nature,
            MagicElement.Electricity, MagicElement.Light, MagicElement.Air, MagicElement.Darkness,
        };

        public static MagicElement MarkElement(CustomSpell s)
        {
            foreach (var e in MarkOrder)
                if (s.A == e || s.B == e || (s.IsQuad && (s.C.Value == e || s.D.Value == e))
                    || (s.IsHexa && (s.E.Value == e || s.F.Value == e))) return e;
            return s.A;
        }

        static readonly string[] Marks =
        {
            "charred strike marks",                      // Electricity
            "a burning trail",                           // Fire
            "a chrome trail",                            // Light
            "stone pillars rise behind you",             // Earth
            "rose bushes grow along your path",          // Nature
            "a river behind you",                        // Water
            "shadow spikes behind you",                  // Darkness
            "a trail of clouds",                         // Air
        };

        public static string MarkText(MagicElement e) => Marks[(int)e];
        public static MagicElement AbilityZ(CustomSpell s) => s.B;
        public static MagicElement AbilityX(CustomSpell s) => s.IsQuad ? s.C.Value : s.A;
        /// <summary>The last element: the 2nd, 4th or 6th.</summary>
        public static MagicElement Finisher(CustomSpell s) => s.IsHexa ? s.F.Value : s.IsQuad ? s.D.Value : s.B;

        static string Name(MagicElement e) => ElementDatabase.Get(e).DisplayName;

        /// <summary>The four jobs in one line each, for the how-to texts.</summary>
        public static string RolesText(CustomSpell s, string z = "Z (L trigger)", string x = "X (R grip)")
        {
            return StatsText(s) + "\n"
                + "  surface (" + Name(Surface(s)) + "): " + SurfaceText(Surface(s))
                + "\n  " + z + " (" + Name(AbilityZ(s)) + "): " + AbilityText(AbilityZ(s))
                + "\n  " + x + " (" + Name(AbilityX(s)) + "): " + AbilityText(AbilityX(s))
                + "\n  let go (" + Name(Finisher(s)) + "): " + FinisherText(Finisher(s))
                + "\n  mark (" + Name(MarkElement(s)) + "): " + MarkText(MarkElement(s));
        }
    }

    /// <summary>
    /// Darkness's mark: a jagged spike of shadow that erupts from the ground behind you, stands a few seconds
    /// and sinks back. No collider (it never trips you). At most <see cref="MaxSpikes"/> at once.
    /// </summary>
    public class ShadowSpike : MonoBehaviour
    {
        public static int MaxSpikes = 90;
        public static float StandSeconds = 4f;
        static readonly System.Collections.Generic.List<ShadowSpike> all = new System.Collections.Generic.List<ShadowSpike>();
        static Mesh cone;
        static Material mat;
        float age, height;
        Vector3 basePos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); cone = null; mat = null; }

        public static void Create(Vector3 groundPoint, Vector3 normal, float height)
        {
            if (cone == null) cone = BuildCone(7);
            if (mat == null) mat = MagicMaterials.Glow(new Color(0.16f, 0.03f, 0.22f), 0.6f);
            var go = new GameObject("Shadow Spike");
            go.AddComponent<MeshFilter>().sharedMesh = cone;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Up along the ground's normal, leaning out a little at random.
            var up = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(0f, 360f), Random.Range(-18f, 18f));
            go.transform.SetPositionAndRotation(groundPoint, up);
            var s = go.AddComponent<ShadowSpike>();
            s.height = height;
            s.basePos = groundPoint;
            go.transform.localScale = new Vector3(height * 0.28f, 0.01f, height * 0.28f);
            all.Add(s);
            while (all.Count > MaxSpikes)
            {
                if (all[0] != null) Destroy(all[0].gameObject);
                all.RemoveAt(0);
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            // Erupts in 0.15 s, stands, then sinks back into the ground over 0.6 s.
            float up = MagicBuild.Smooth01(Mathf.Clamp01(age / 0.15f));
            float down = 1f - Mathf.Clamp01((age - StandSeconds) / 0.6f);
            float h = height * up * down;
            transform.localScale = new Vector3(height * 0.28f, Mathf.Max(0.01f, h), height * 0.28f);
            if (age > StandSeconds + 0.6f) Destroy(gameObject);
        }

        void OnDestroy() => all.Remove(this);

        /// <summary>A unit cone (radius 1, height 1, tip up) with a ragged base, flat-shaded.</summary>
        static Mesh BuildCone(int sides)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            Vector3 tip = Vector3.up;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                float k0 = 0.75f + 0.25f * ((i * 37) % 5) / 4f, k1 = 0.75f + 0.25f * (((i + 1) % sides * 37) % 5) / 4f;
                var b0 = new Vector3(Mathf.Sin(a0) * k0, 0f, Mathf.Cos(a0) * k0);
                var b1 = new Vector3(Mathf.Sin(a1) * k1, 0f, Mathf.Cos(a1) * k1);
                int n = v.Count;
                v.Add(b0); v.Add(tip); v.Add(b1);
                // Outward-facing: clockwise seen from outside.
                if (Vector3.Dot(Vector3.Cross(tip - b0, b1 - b0), (b0 + b1)) > 0f) { t.Add(n); t.Add(n + 1); t.Add(n + 2); }
                else { t.Add(n); t.Add(n + 2); t.Add(n + 1); }
            }
            var m = new Mesh { name = "Shadow Spike" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>
    /// Light's mark: a ribbon of mirror chrome laid along the ground behind you, following the terrain.
    /// It stays a while, then narrows away from its oldest end. At most <see cref="MaxTrails"/> trails.
    /// </summary>
    public class ChromeTrail : MonoBehaviour
    {
        public static float Width = 1.6f;
        public static float LifeSeconds = 20f;
        public static float Spacing = 0.7f;
        public static int MaxPoints = 400, MaxTrails = 4;
        static readonly System.Collections.Generic.List<ChromeTrail> all = new System.Collections.Generic.List<ChromeTrail>();
        static Material mat;

        readonly System.Collections.Generic.List<Vector3> pts = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<Vector3> normals = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<float> born = new System.Collections.Generic.List<float>();
        readonly System.Collections.Generic.List<Vector3> verts = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<int> tris = new System.Collections.Generic.List<int>();
        Mesh mesh;
        bool finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); mat = null; }

        public static ChromeTrail Begin(Vector3 groundPoint, Vector3 normal)
        {
            if (mat == null)
            {
                mat = MagicMaterials.Lit(new Color(0.92f, 0.94f, 0.98f), 0.97f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
            }
            var go = new GameObject("Chrome Trail");
            var c = go.AddComponent<ChromeTrail>();
            c.mesh = new Mesh { name = "Chrome Trail" };
            c.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = c.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.Add(groundPoint, normal);
            all.Add(c);
            while (all.Count > MaxTrails)
            {
                if (all[0] != null) Destroy(all[0].gameObject);
                all.RemoveAt(0);
            }
            return c;
        }

        /// <summary>Adds the next point; false when this trail is full or the step is too long (start a new one).</summary>
        public bool Extend(Vector3 groundPoint, Vector3 normal)
        {
            if (finished || pts.Count >= MaxPoints) return false;
            float d = (groundPoint - pts[pts.Count - 1]).magnitude;
            if (d > 8f) return false;
            if (d < Spacing) return true;
            Add(groundPoint, normal);
            return true;
        }

        public void Finish() => finished = true;

        void Add(Vector3 p, Vector3 n)
        {
            pts.Add(p + n * 0.04f);
            normals.Add(n);
            born.Add(Time.time);
        }

        void LateUpdate()
        {
            // Width shrinks to nothing over the last 3 s of each point's life.
            float now = Time.time;
            verts.Clear();
            tris.Clear();
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 fwd = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)];
                if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                Vector3 side = Vector3.Cross(normals[i], fwd).normalized;
                float life = 1f - Mathf.Clamp01((now - born[i] - (LifeSeconds - 3f)) / 3f);
                float grow = Mathf.Clamp01((now - born[i]) / 0.2f);
                float w = Width * 0.5f * life * grow;
                verts.Add(pts[i] - side * w);
                verts.Add(pts[i] + side * w);
                if (i > 0)
                {
                    int a = (i - 1) * 2;
                    // Facing up along the ground's normal (side = normal x forward, so left-then-ahead winds clockwise from above).
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 1); tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (pts.Count > 0 && now - born[born.Count - 1] > LifeSeconds && finished) Destroy(gameObject);
        }

        void OnDestroy()
        {
            all.Remove(this);
            if (mesh != null) Destroy(mesh);
        }
    }

    /// <summary>
    /// Air's mark: a small soft cloud left in the air behind you. It puffs up, drifts upward and thins away.
    /// At most <see cref="MaxPuffs"/> at once.
    /// </summary>
    public class CloudPuff : MonoBehaviour
    {
        public static int MaxPuffs = 70;
        public static float LifeSeconds = 7f;
        static readonly System.Collections.Generic.List<CloudPuff> all = new System.Collections.Generic.List<CloudPuff>();
        static Material mat;
        float age, size;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); mat = null; }

        public static void Create(Vector3 at, float size)
        {
            if (mat == null)
            {
                mat = MagicMaterials.Lit(new Color(1f, 1f, 1f, 0.8f), 0.05f);
                MagicMaterials.MakeTransparent(mat, false);
            }
            var go = new GameObject("Cloud Puff");
            go.transform.position = at;
            // A few overlapping soft balls make a cloud.
            int n = Random.Range(3, 6);
            for (int i = 0; i < n; i++)
            {
                Vector3 o = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.15f, 0.25f), Random.Range(-0.6f, 0.6f));
                float s = Random.Range(0.6f, 1f);
                var ball = MagicBuild.Primitive(PrimitiveType.Sphere, "Puff", go.transform, o, new Vector3(s * 1.2f, s * 0.75f, s * 1.2f), mat, false);
                MagicBuild.NoShadows(ball);
            }
            var p = go.AddComponent<CloudPuff>();
            p.size = size;
            go.transform.localScale = Vector3.one * 0.01f;
            all.Add(p);
            while (all.Count > MaxPuffs)
            {
                if (all[0] != null) Destroy(all[0].gameObject);
                all.RemoveAt(0);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            // Puffs up in 0.4 s, drifts up slowly, shrinks away over the last 2 s.
            float grow = MagicBuild.Smooth01(Mathf.Clamp01(age / 0.4f));
            float fade = 1f - Mathf.Clamp01((age - (LifeSeconds - 2f)) / 2f);
            transform.localScale = Vector3.one * Mathf.Max(0.01f, size * grow * MagicBuild.Smooth01(fade) * (1f + age * 0.05f));
            transform.position += Vector3.up * (0.25f * dt);
            if (age >= LifeSeconds) Destroy(gameObject);
        }

        void OnDestroy() => all.Remove(this);
    }

    /// <summary>
    /// A flat ring that races out along the ground (the cube's launch): coloured all the way round in the
    /// spell's element colours, starting at <c>opacity</c> and fading as it reaches its full radius.
    /// </summary>
    public class ColourShockwave : MonoBehaviour
    {
        public static float Seconds = 0.7f;
        const int Segments = 64;
        const float Inner = 0.72f;   // the band's inner edge, as a share of the radius

        static Material mat;
        Mesh mesh;
        Color[] baseColours, live;
        float age, radius, opacity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => mat = null;

        public static ColourShockwave Create(Vector3 groundPoint, float radius, Color[] colours, float opacity)
        {
            if (mat == null) mat = MagicMaterials.Alpha();
            var go = new GameObject("Colour Shockwave");
            go.transform.position = groundPoint;
            var w = go.AddComponent<ColourShockwave>();
            w.radius = radius;
            w.opacity = opacity;
            w.Build(colours != null && colours.Length > 0 ? colours : new[] { Color.white });
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.transform.localScale = new Vector3(0.3f, 1f, 0.3f);
            return w;
        }

        void Build(Color[] colours)
        {
            // A band in the ground plane: outer and inner vertex per step, both sides drawn.
            int n = Segments + 1;
            var verts = new Vector3[n * 2];
            baseColours = new Color[n * 2];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[i * 2] = d;
                verts[i * 2 + 1] = d * Inner;
                // Round the ring through every element's colour and back, so the seam does not show.
                Color c = SpellColours.At(colours, Mathf.PingPong(i * 2f / Segments, 1f));
                baseColours[i * 2] = new Color(c.r, c.g, c.b, 1f);
                baseColours[i * 2 + 1] = new Color(c.r, c.g, c.b, 0.35f); // softer on the inside
            }
            var tris = new int[Segments * 12];
            int t = 0;
            for (int i = 0; i < Segments; i++)
            {
                int o0 = i * 2, i0 = i * 2 + 1, o1 = i * 2 + 2, i1 = i * 2 + 3;
                // Up-facing.
                tris[t++] = o0; tris[t++] = i0; tris[t++] = o1;
                tris[t++] = i0; tris[t++] = i1; tris[t++] = o1;
                // Down-facing (seen from below, e.g. a launch over a slope).
                tris[t++] = o0; tris[t++] = o1; tris[t++] = i0;
                tris[t++] = i0; tris[t++] = o1; tris[t++] = i1;
            }
            mesh = new Mesh { name = "Shockwave" };
            mesh.vertices = verts;
            live = new Color[baseColours.Length];
            SetAlpha(opacity);
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        void SetAlpha(float a)
        {
            for (int i = 0; i < live.Length; i++)
            {
                var c = baseColours[i];
                live[i] = new Color(c.r, c.g, c.b, c.a * a);
            }
            mesh.colors = live;
        }

        void Update()
        {
            age += Time.deltaTime;
            float k = Mathf.Clamp01(age / Seconds);
            // Out fast, slowing at the edge; full opacity for the first 40 %, then fading out.
            float r = Mathf.Lerp(0.3f, radius, 1f - (1f - k) * (1f - k));
            transform.localScale = new Vector3(r, 1f, r);
            SetAlpha(opacity * (1f - Mathf.Clamp01((k - 0.4f) / 0.6f)));
            if (k >= 1f) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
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
