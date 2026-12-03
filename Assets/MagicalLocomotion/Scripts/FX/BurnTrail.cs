using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Scorch marks the Fire blast leaves on the meadow. Every mark goes through three stages:
    /// 1. Flames: a tongue of fire stands on the spot for <see cref="FlameSeconds"/>, flickering,
    ///    throwing sparks, then dies down.
    /// 2. Embers: glowing orange speckles on the ground that cool down over <see cref="EmberSeconds"/>.
    /// 3. Ash: a charred, irregular patch that stays black at first, turns to grey ash and slowly fades
    ///    away, so the meadow is back to its initial state after <see cref="AshSeconds"/>.
    /// Look behind you while riding a blast and you see the burning path you left.
    ///
    /// Nothing in the meadow is changed (terrain, grass and trees are untouched): the marks are drawn
    /// on top of it, all of them in two meshes (one for ash, one for fire and embers), so hundreds of
    /// marks cost two draw calls.
    /// </summary>
    public class BurnTrail : MonoBehaviour
    {
        /// <summary>How long the flames burn on a spot (s).</summary>
        public static float FlameSeconds = 6f;
        /// <summary>How long the embers glow (s).</summary>
        public static float EmberSeconds = 14f;
        /// <summary>After this long the ash has faded and the meadow looks as before (s).</summary>
        public static float AshSeconds = 45f;
        /// <summary>Average height of the trail's flames for a 2.5 m mark (m).</summary>
        public static float FlameHeight = 2.4f;
        /// <summary>
        /// If true the meadow only heals while you are not looking at the spot (the ash never fades in
        /// front of your eyes; turn around and it is slowly gone). Flames and embers burn out either way.
        /// </summary>
        public static bool HealOnlyWhenUnseen = false;
        /// <summary>Most marks at once; the oldest are reused.</summary>
        public static int MaxMarks = 1200;

        const int FlameFrames = 4;   // atlas: 4 flame frames + 1 ember cell
        const int AtlasCells = FlameFrames + 1;

        struct Mark
        {
            public bool alive;
            public Vector3 pos, normal;
            public float size, angle, flame, seed;
            public float age;   // always runs: flames and embers burn out
            public float heal;  // ash fading (may pause while seen, see HealOnlyWhenUnseen)
        }

        static BurnTrail instance;
        static Texture2D ashTexture, fireAtlas;

        Mark[] marks;
        int next;
        Transform head;
        MagicFX fx;
        ElementInfo fireInfo, ashInfo;

        Mesh ashMesh, fireMesh;
        MeshRenderer ashRenderer, fireRenderer;
        readonly List<Vector3> ashV = new List<Vector3>(), fireV = new List<Vector3>();
        readonly List<Vector2> ashUV = new List<Vector2>(), fireUV = new List<Vector2>();
        readonly List<Color> ashC = new List<Color>(), fireC = new List<Color>();
        readonly List<int> ashT = new List<int>(), fireT = new List<int>();

        /// <summary>The scene's burn trail (created on first use).</summary>
        public static BurnTrail Get(MagicFX fx, Transform head)
        {
            if (instance == null)
            {
                var go = new GameObject("Burn Trail");
                instance = go.AddComponent<BurnTrail>();
                instance.Build();
            }
            instance.fx = fx;
            instance.head = head;
            return instance;
        }

        void Build()
        {
            marks = new Mark[Mathf.Max(16, MaxMarks)];
            fireInfo = ElementDatabase.Get(MagicElement.Fire);
            ashInfo = new ElementInfo { DisplayName = "Ash", GlowColor = new Color(0.4f, 0.38f, 0.35f, 0.8f), AdditiveFx = false };

            var ashMat = MagicMaterials.Alpha(AshTexture);
            ashMat.renderQueue -= 10; // under the flames
            var fireMat = MagicMaterials.Additive(FireAtlas);
            ashMesh = MakeMesh("Ash", ashMat, out ashRenderer);
            fireMesh = MakeMesh("Fire", fireMat, out fireRenderer);
        }

        Mesh MakeMesh(string name, Material mat, out MeshRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "ML_Burn" + name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            MagicBuild.NoShadows(go);
            renderer.enabled = false;
            return mesh;
        }

        /// <summary>
        /// Sets the ground on fire at point (normal = the ground's up). size = width of the mark (m).
        /// Spots already burning nearby are not stamped again. delay = seconds until it catches fire.
        /// </summary>
        public bool Scorch(Vector3 point, Vector3 normal, float size, float delay = 0f)
        {
            float minDist = size * 0.45f;
            for (int i = 0; i < marks.Length; i++)
            {
                if (!marks[i].alive || marks[i].age > 1.2f) continue;
                if ((marks[i].pos - point).sqrMagnitude < minDist * minDist) return false;
            }

            marks[next] = new Mark
            {
                alive = true,
                pos = point,
                normal = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.up,
                size = size * Random.Range(0.85f, 1.2f),
                angle = Random.Range(0f, Mathf.PI * 2f),
                flame = FlameHeight * (size / 2.5f) * Random.Range(0.7f, 1.3f),
                seed = Random.Range(0f, 100f),
                age = -delay,   // catches fire after the delay (e.g. when a shockwave arrives)
                heal = -delay,
            };
            next = (next + 1) % marks.Length;
            return true;
        }

        void LateUpdate()
        {
            if (marks == null) return;
            float dt = Time.deltaTime, t = Time.time;
            Transform cam = head != null ? head : (Camera.main != null ? Camera.main.transform : null);
            Vector3 camPos = cam != null ? cam.position : Vector3.zero;
            Vector3 camFwd = cam != null ? cam.forward : Vector3.forward;

            ashV.Clear(); ashUV.Clear(); ashC.Clear(); ashT.Clear();
            fireV.Clear(); fireUV.Clear(); fireC.Clear(); fireT.Clear();

            for (int i = 0; i < marks.Length; i++)
            {
                if (!marks[i].alive) continue;
                ref Mark m = ref marks[i];

                m.age += dt;
                bool seen = false;
                if (HealOnlyWhenUnseen && cam != null)
                {
                    Vector3 to = m.pos - camPos;
                    seen = to.sqrMagnitude < 150f * 150f && Vector3.Dot(to.normalized, camFwd) > 0.45f;
                }
                if (!seen) m.heal += dt;
                if (m.heal >= AshSeconds && m.age >= EmberSeconds) { m.alive = false; continue; }
                if (m.age < 0f) continue; // not burning yet

                // Flat basis on the ground, turned by the mark's own angle so the patches never repeat.
                Vector3 t1 = Vector3.Cross(m.normal, Mathf.Abs(m.normal.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
                Vector3 t2 = Vector3.Cross(m.normal, t1);
                float ca = Mathf.Cos(m.angle), sa = Mathf.Sin(m.angle);
                Vector3 ax = t1 * ca + t2 * sa, az = -t1 * sa + t2 * ca;

                // 3. Ash: spreads a little while burning, black at first, then grey, then fades away.
                float spread = Mathf.Lerp(0.7f, 1f, Mathf.SmoothStep(0f, 1f, m.age / 1.5f));
                float ashAlpha = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AshSeconds * 0.35f, AshSeconds, m.heal)))
                               * Mathf.SmoothStep(0f, 1f, m.age / 0.4f);
                float grey = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(FlameSeconds * 0.5f, EmberSeconds * 1.5f, m.age));
                Quad(ashV, ashUV, ashC, ashT, m.pos + m.normal * 0.05f, ax * (m.size * 0.5f * spread), az * (m.size * 0.5f * spread),
                     0f, 1f, new Color(grey, grey, grey, ashAlpha));

                // 2. Embers: glowing speckles that pulse and cool down.
                if (m.age < EmberSeconds)
                {
                    float cool = Mathf.Pow(1f - m.age / EmberSeconds, 1.5f);
                    float pulse = 0.7f + 0.3f * Mathf.PerlinNoise(t * 2f, m.seed);
                    Quad(fireV, fireUV, fireC, fireT, m.pos + m.normal * 0.08f, ax * (m.size * 0.42f), az * (m.size * 0.42f),
                         FlameFrames / (float)AtlasCells, 1f, new Color(1f, 1f, 1f, cool * pulse * Mathf.SmoothStep(0f, 1f, m.age / 0.5f)));
                    if (Random.value < dt * 0.8f && fx != null)
                        fx.Burst(m.pos + Vector3.up * 0.3f, ashInfo, 2, 0.5f, false, 0.07f); // drifting ash flakes
                }

                // 1. Flames: an upright tongue of fire facing the viewer, growing, flickering, dying down.
                if (m.age < FlameSeconds && cam != null)
                {
                    float env = Mathf.SmoothStep(0f, 1f, m.age / 0.25f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FlameSeconds * 0.4f, FlameSeconds, m.age)));
                    float h = m.flame * env * (0.8f + 0.4f * Mathf.PerlinNoise(t * 6f, m.seed));
                    if (h > 0.05f)
                    {
                        Vector3 baseP = m.pos + m.normal * 0.02f;
                        Vector3 toCam = camPos - baseP; toCam.y = 0f;
                        Vector3 right = toCam.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, toCam.normalized) : Vector3.right;
                        float halfW = m.size * 0.32f * Mathf.Lerp(0.6f, 1f, env);
                        Vector3 sway = right * (Mathf.Sin(t * 3f + m.seed) * 0.12f * h);
                        int frame = ((int)(t * 10f + m.seed * 7f)) % FlameFrames;
                        float u0 = frame / (float)AtlasCells, u1 = (frame + 1) / (float)AtlasCells;
                        if (((int)m.seed & 1) == 1) { float s = u0; u0 = u1; u1 = s; } // mirror half of them

                        int b = fireV.Count;
                        fireV.Add(baseP - right * halfW);
                        fireV.Add(baseP + right * halfW);
                        fireV.Add(baseP + right * halfW + Vector3.up * h + sway);
                        fireV.Add(baseP - right * halfW + Vector3.up * h + sway);
                        fireUV.Add(new Vector2(u0, 0f)); fireUV.Add(new Vector2(u1, 0f));
                        fireUV.Add(new Vector2(u1, 1f)); fireUV.Add(new Vector2(u0, 1f));
                        var c = new Color(1f, 1f, 1f, Mathf.Clamp01(env * 1.2f));
                        fireC.Add(c); fireC.Add(c); fireC.Add(c); fireC.Add(c);
                        fireT.Add(b); fireT.Add(b + 1); fireT.Add(b + 2);
                        fireT.Add(b); fireT.Add(b + 2); fireT.Add(b + 3);

                        if (Random.value < dt * 3f && fx != null)
                            fx.Burst(baseP + Vector3.up * h * 0.7f, fireInfo, 2, 1.2f, false, 0.07f); // sparks
                    }
                }
            }

            Apply(ashMesh, ashRenderer, ashV, ashUV, ashC, ashT);
            Apply(fireMesh, fireRenderer, fireV, fireUV, fireC, fireT);
        }

        static void Quad(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri,
                         Vector3 centre, Vector3 halfX, Vector3 halfZ, float u0, float u1, Color c)
        {
            int b = v.Count;
            v.Add(centre - halfX - halfZ); v.Add(centre + halfX - halfZ);
            v.Add(centre + halfX + halfZ); v.Add(centre - halfX + halfZ);
            uv.Add(new Vector2(u0, 0f)); uv.Add(new Vector2(u1, 0f));
            uv.Add(new Vector2(u1, 1f)); uv.Add(new Vector2(u0, 1f));
            col.Add(c); col.Add(c); col.Add(c); col.Add(c);
            tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);
            tri.Add(b); tri.Add(b + 2); tri.Add(b + 3);
        }

        static void Apply(Mesh mesh, MeshRenderer renderer, List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t)
        {
            mesh.Clear();
            renderer.enabled = v.Count > 0;
            if (v.Count == 0) return;
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
        }

        // ---------------------------------------------------------------- textures

        /// <summary>Charred patch: ragged edge, black char with patches of grey ash.</summary>
        static Texture2D AshTexture
        {
            get
            {
                if (ashTexture != null) return ashTexture;
                const int n = 128;
                ashTexture = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "ML_Ash", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float edge = 0.62f + 0.3f * Mathf.PerlinNoise(Mathf.Cos(ang) * 1.8f + 5f, Mathf.Sin(ang) * 1.8f + 5f)
                                       + 0.08f * Mathf.PerlinNoise(Mathf.Cos(ang) * 6f + 9f, Mathf.Sin(ang) * 6f + 2f);
                    float mask = Mathf.Clamp01((edge - d) / 0.3f);
                    float patches = Mathf.PerlinNoise(dx * 4f + 11f, dy * 4f + 3f);
                    float grain = Mathf.PerlinNoise(dx * 18f + 1f, dy * 18f + 7f);
                    Color charcoal = new Color(0.05f, 0.045f, 0.04f), ash = new Color(0.42f, 0.4f, 0.37f);
                    Color c = Color.Lerp(charcoal, ash, Mathf.Clamp01(patches * patches * 1.6f * (0.6f + 0.4f * grain)));
                    c.a = mask * (0.8f + 0.2f * grain);
                    px[y * n + x] = c;
                }
                ashTexture.SetPixels(px);
                ashTexture.Apply(true);
                return ashTexture;
            }
        }

        /// <summary>
        /// Atlas of 5 cells (64 x 128 each): 4 frames of a cartoon flame (bunches of sharp tongues,
        /// white-yellow inside, orange, red at the edges) and one cell of glowing ember speckles.
        /// </summary>
        static Texture2D FireAtlas
        {
            get
            {
                if (fireAtlas != null) return fireAtlas;
                const int cw = 64, ch = 128;
                fireAtlas = new Texture2D(cw * AtlasCells, ch, TextureFormat.RGBA32, true) { name = "ML_FireAtlas", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[cw * AtlasCells * ch];
                var rnd = new System.Random(1337);
                float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
                Color red = new Color(0.95f, 0.18f, 0.04f), orange = new Color(1f, 0.55f, 0.1f), hot = new Color(1f, 0.95f, 0.7f);

                for (int f = 0; f < FlameFrames; f++)
                {
                    // A bunch of tongues: one tall main tongue and a few smaller ones beside it.
                    const int tongues = 5;
                    var cx = new float[tongues]; var th = new float[tongues]; var tw = new float[tongues]; var sway = new float[tongues];
                    for (int k = 0; k < tongues; k++)
                    {
                        cx[k] = k == 0 ? R(-0.1f, 0.1f) : R(-0.5f, 0.5f);
                        th[k] = k == 0 ? R(0.85f, 0.98f) : R(0.35f, 0.75f);
                        tw[k] = k == 0 ? R(0.5f, 0.65f) : R(0.25f, 0.45f);
                        sway[k] = R(-0.35f, 0.35f);
                    }
                    for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                    {
                        float fx = (x + 0.5f) / cw * 2f - 1f, fy = (y + 0.5f) / ch;
                        float inside = 0f, heat = 0f;
                        for (int k = 0; k < tongues; k++)
                        {
                            if (fy >= th[k]) continue;
                            float s = fy / th[k];
                            float centre = cx[k] * (1f - s * 0.4f) + sway[k] * s * s;
                            float half = tw[k] * Mathf.Pow(1f - s, 0.85f) * (0.75f + 0.25f * Mathf.Sin(s * 9f + k));
                            float dist = Mathf.Abs(fx - centre);
                            if (dist >= half) continue;
                            float a = Mathf.Clamp01((half - dist) / (half * 0.35f));
                            inside = Mathf.Max(inside, a);
                            heat = Mathf.Max(heat, (1f - dist / half) * (1f - s * 0.7f));
                        }
                        inside *= Mathf.SmoothStep(0f, 1f, fy / 0.06f);
                        Color c = heat < 0.45f ? Color.Lerp(red, orange, heat / 0.45f) : Color.Lerp(orange, hot, (heat - 0.45f) / 0.55f);
                        c.a = inside;
                        px[y * cw * AtlasCells + f * cw + x] = c;
                    }
                }

                // Ember cell: glowing speckles and a faint glow, round on a square ground quad.
                const int speckles = 45;
                var ex = new float[speckles]; var ey = new float[speckles]; var er = new float[speckles];
                for (int k = 0; k < speckles; k++)
                {
                    float a = R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(R(0f, 1f)) * 0.42f;
                    ex[k] = 0.5f + Mathf.Cos(a) * r; ey[k] = 0.5f + Mathf.Sin(a) * r; er[k] = R(0.008f, 0.03f);
                }
                for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                {
                    float u = (x + 0.5f) / cw, v = (y + 0.5f) / ch;
                    float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                    float glow = 0.18f * Mathf.Clamp01(1f - d / 0.45f) * (0.6f + 0.4f * Mathf.PerlinNoise(u * 8f, v * 8f));
                    float spot = 0f;
                    for (int k = 0; k < speckles; k++)
                    {
                        float dd = Vector2.Distance(new Vector2(u, v), new Vector2(ex[k], ey[k]));
                        spot = Mathf.Max(spot, Mathf.Clamp01(1f - dd / er[k]));
                    }
                    Color c = Color.Lerp(red, Color.Lerp(orange, hot, spot * 0.5f), spot);
                    c.a = Mathf.Clamp01(glow + spot);
                    px[y * cw * AtlasCells + FlameFrames * cw + x] = c;
                }

                fireAtlas.SetPixels(px);
                fireAtlas.Apply(true);
                return fireAtlas;
            }
        }
    }
}
