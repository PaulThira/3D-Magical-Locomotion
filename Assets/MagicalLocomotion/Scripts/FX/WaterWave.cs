using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The Water element's rideable wave: a curling breaker that travels with the rider and, once
    /// released, rolls on by itself to the edge of the world.
    ///
    /// Shape: a gentle back slope rising to a rounded crest, a foamy lip that curls forward and down,
    /// and a hollow front face under it. Across its width it tapers off at both ends, the ends trail
    /// behind the middle (a crescent), and ripples run along it.
    ///
    /// Look (stylised, painted water): icy turquoise that is pale near the crest and deep teal at the
    /// base, white flowing streaks that sweep up the face in curves, a pattern of fish-scale ripples
    /// near the foot, white foam on the lip, along the foot and on the tapering ends. The texture
    /// slides slowly along the wave as if the water peels sideways. Spray flies off the lip.
    ///
    /// Two ways to drive it:
    /// - <see cref="Ride"/> every frame while someone rides it (it sits under the rider's feet);
    /// - <see cref="Release"/>: it keeps rolling straight on, growing and surging, until it reaches the
    ///   edge of the world (<see cref="WorldWrap"/>), where it sinks away and is removed.
    /// </summary>
    public class WaterWave : MonoBehaviour
    {
        // Cross-section of the wave (z forward, y up), in units of its height. Crest at z = 0.1.
        static readonly Vector2[] Profile =
        {
            new Vector2(-2.4f, -0.15f), new Vector2(-1.8f, 0.12f), new Vector2(-1.3f, 0.36f), new Vector2(-0.85f, 0.63f),
            new Vector2(-0.45f, 0.86f), new Vector2(-0.15f, 0.97f), new Vector2(0.1f, 1f), new Vector2(0.35f, 0.95f),
            new Vector2(0.55f, 0.83f), new Vector2(0.67f, 0.65f), new Vector2(0.63f, 0.49f), new Vector2(0.48f, 0.45f),
            new Vector2(0.44f, 0.3f), new Vector2(0.55f, 0.14f), new Vector2(0.75f, 0.02f), new Vector2(1.0f, -0.15f),
        };
        const int LipFirst = 6, LipLast = 11;   // profile rows that get foam
        const int Columns = 40;
        const float TextureTileMetres = 7f;

        /// <summary>Where the rider stands, as (z, height) in units of the wave height: on the back, just below the crest.</summary>
        public static readonly Vector2 RiderSpot = new Vector2(-0.3f, 0.9f);

        /// <summary>Most released waves rolling at once; the oldest sinks away when there are more.</summary>
        public static int MaxFreeWaves = 6;
        /// <summary>A released wave with no world edge (no WorldWrap in the scene) sinks after this distance (m).</summary>
        public static float MaxFreeDistance = 600f;
        /// <summary>Seconds a wave takes to sink away at the world edge.</summary>
        public static float SinkSeconds = 1.5f;

        static readonly List<WaterWave> freeWaves = new List<WaterWave>();
        static Texture2D waterTexture;
        static WorldWrap world;

        Mesh mesh;
        Vector3[] verts;
        Vector2[] uvs;
        Color[] cols;
        float seed;
        float sprayTimer;
        MagicFX fx;
        ElementInfo info;

        // State.
        Vector3 anchor;        // ground point below the rider spot
        Vector3 heading = Vector3.forward;
        float height, left, right, rise;
        float alpha;           // fade in / sink away
        bool ridden, free, sinking;
        float freeTime, travelled;
        Terrain terrain;

        public bool IsFree => free;

        public static WaterWave Create(MagicFX fx)
        {
            var go = new GameObject("Water Wave");
            var w = go.AddComponent<WaterWave>();
            w.fx = fx;
            w.info = ElementDatabase.Get(MagicElement.Water);
            w.Build();
            return w;
        }

        void Build()
        {
            seed = Random.Range(0f, 100f);
            mesh = new Mesh { name = "ML_WaterWave" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MagicMaterials.Alpha(WaterTexture);
            MagicBuild.NoShadows(gameObject);

            int rows = Profile.Length, cols1 = Columns + 1;
            verts = new Vector3[rows * cols1];
            uvs = new Vector2[verts.Length];
            cols = new Color[verts.Length];
            var tris = new int[(rows - 1) * Columns * 6];
            int t = 0;
            for (int r = 0; r < rows - 1; r++)
            for (int c = 0; c < Columns; c++)
            {
                int a = r * cols1 + c, b = a + 1, d = a + cols1, e = d + 1;
                tris[t++] = a; tris[t++] = d; tris[t++] = b;
                tris[t++] = b; tris[t++] = d; tris[t++] = e;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
        }

        // ---------------------------------------------------------------- driving

        /// <summary>
        /// Ridden this frame: sits under the rider's feet. groundY = ground below the rider; heading =
        /// travel direction; height (m); left / right = width on each side of the rider (m); rise 0..1.
        /// </summary>
        public void Ride(Vector3 riderFeet, float groundY, Vector3 heading, float height, float left, float right, float rise)
        {
            ridden = true;
            anchor = new Vector3(riderFeet.x, groundY, riderFeet.z);
            SetHeading(heading);
            this.height = height; this.left = left; this.right = right; this.rise = rise;
        }

        /// <summary>
        /// Lets the wave go: it keeps rolling along its heading on its own, slowly growing and surging,
        /// until it reaches the edge of the world, then sinks away and is removed.
        /// </summary>
        public void Release()
        {
            if (free) return;
            free = true;
            ridden = false;
            rise = Mathf.Max(rise, 0.3f);
            freeWaves.Add(this);
            // Too many rolling: the oldest one sinks.
            for (int i = 0; freeWaves.Count - CountSinking() > MaxFreeWaves && i < freeWaves.Count; i++)
                if (!freeWaves[i].sinking) freeWaves[i].sinking = true;
        }

        /// <summary>Sinks the wave away now (e.g. riding was cancelled before it rose).</summary>
        public void Sink()
        {
            sinking = true;
            if (!free) { free = true; freeWaves.Add(this); }
        }

        static int CountSinking()
        {
            int n = 0;
            foreach (var w in freeWaves) if (w.sinking) n++;
            return n;
        }

        void SetHeading(Vector3 h)
        {
            h.y = 0f;
            if (h.sqrMagnitude > 1e-4f) heading = h.normalized;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            alpha = Mathf.MoveTowards(alpha, sinking ? 0f : 1f, dt / (sinking ? SinkSeconds : 0.3f));

            if (free && !sinking) RollOn(dt);
            if (sinking && alpha <= 0f) { freeWaves.Remove(this); Destroy(gameObject); return; }

            if (!ridden && !free) return; // not driven this frame
            Render();
            ridden = false;
        }

        /// <summary>Released: roll on, grow, surge, follow the ground, stop at the world edge.</summary>
        void RollOn(float dt)
        {
            freeTime += dt;
            height = Mathf.Min(height + TidalGlide.HeightGrowthPerSecond * dt, TidalGlide.MaxHeight);
            left = Mathf.Min(left + TidalGlide.WidthGrowthPerSecond * dt, TidalGlide.MaxSideWidth);
            right = Mathf.Min(right + TidalGlide.WidthGrowthPerSecond * dt, TidalGlide.MaxSideWidth);
            rise = Mathf.MoveTowards(rise, 1f, dt);

            float speed = TidalGlide.SpeedFor(height, left + right) * TidalGlide.Surge(freeTime + seed);
            Vector3 step = heading * speed * dt;
            anchor += step;
            travelled += step.magnitude;
            anchor.y = Mathf.Lerp(anchor.y, GroundAt(anchor), MagicBuild.ExpLerp(4f, dt));

            if (OutsideWorld(anchor)) sinking = true;
        }

        bool OutsideWorld(Vector3 p)
        {
            if (world == null) world = FindFirstObjectByType<WorldWrap>();
            if (world == null) return travelled > MaxFreeDistance;
            float half = world.size * 0.5f;
            return Mathf.Abs(p.x - world.centre.x) > half || Mathf.Abs(p.z - world.centre.z) > half;
        }

        float GroundAt(Vector3 p)
        {
            if (terrain == null) terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                Vector3 o = terrain.transform.position, s = terrain.terrainData.size;
                if (p.x >= o.x && p.x <= o.x + s.x && p.z >= o.z && p.z <= o.z + s.z)
                    return terrain.SampleHeight(p) + o.y;
            }
            return Physics.Raycast(p + Vector3.up * 100f, Vector3.down, out RaycastHit hit, 300f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point.y : p.y;
        }

        // ---------------------------------------------------------------- mesh

        void Render()
        {
            float t = Time.time;
            float sinkDrop = sinking ? 1f - alpha : 0f;                    // sinks into the ground at the edge
            float h = Mathf.Max(0.05f, height * rise * (1f - sinkDrop * 0.8f));
            if (free) h *= 1f + TidalGlide.FluctuationAmount * 0.5f * Mathf.Sin((freeTime + seed) * 0.9f);

            Vector3 origin = anchor - heading * (RiderSpot.x * h);
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(heading, Vector3.up));

            int rows = Profile.Length, cols1 = Columns + 1;
            float total = left + right;
            float slide = t * 0.12f + seed;                                // texture peels along the wave
            for (int c = 0; c <= Columns; c++)
            {
                float x = -left + total * c / Columns;
                float toEnd = Mathf.Min(x + left, right - x);
                float taper = 0.12f + 0.88f * Mathf.SmoothStep(0f, 1f, toEnd / Mathf.Max(0.5f, Mathf.Min(4f, total * 0.3f)));
                float ripple = 1f + 0.06f * Mathf.Sin(x * 0.6f - t * 2.2f + seed) + 0.03f * Mathf.Sin(x * 1.7f + t * 3.1f);
                float colH = h * taper * ripple;
                float lag = (1f - taper) * 0.6f * h;  // ends trail behind: a crescent
                for (int r = 0; r < rows; r++)
                {
                    Vector2 p = Profile[r];
                    float z = p.x * Mathf.Lerp(h, colH, 0.5f);
                    if (r > LipFirst) z = Mathf.Lerp(Profile[LipFirst].x * colH, z, taper); // the curl relaxes at the ends
                    int i = r * cols1 + c;
                    verts[i] = new Vector3(x, p.y * colH, z - lag);
                    // u along the wave, v from the foot (0) up to the lip (1).
                    uvs[i] = new Vector2(x / TextureTileMetres + slide, Mathf.Clamp(p.y, 0.02f, 0.98f));
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var normals = mesh.normals;

            // Vertex colours: soft light from above, foam on the lip, along the foot and on the ends.
            Vector3 lightDir = transform.InverseTransformDirection(new Vector3(0.3f, 0.85f, -0.35f).normalized);
            for (int r = 0; r < rows; r++)
            {
                bool lip = r >= LipFirst && r <= LipLast;
                bool foot = r <= 1 || r >= rows - 2;
                float rowAlpha = r == 0 || r == rows - 1 ? 0.35f : 0.95f;
                for (int c = 0; c <= Columns; c++)
                {
                    int i = r * cols1 + c;
                    float x = -left + total * c / Columns;
                    float endFoam = 1f - Mathf.Clamp01(Mathf.Min(x + left, right - x) / 1.2f);
                    float foam = 0f;
                    if (lip) foam = Mathf.Clamp01(0.25f + 0.6f * Mathf.PerlinNoise(c * 0.35f + t * 1.5f + seed, r * 0.6f - t * 0.8f));
                    if (foot) foam = Mathf.Max(foam, 0.55f + 0.3f * Mathf.PerlinNoise(c * 0.5f - t, seed));
                    foam = Mathf.Max(foam, endFoam * 0.8f);

                    float light = 0.78f + 0.32f * Mathf.Max(0f, Vector3.Dot(normals[i], lightDir));
                    Color col = Color.Lerp(new Color(light, light, light), new Color(1.6f, 1.7f, 1.75f), foam); // foam whitens the texture
                    col.a = rowAlpha * alpha;
                    cols[i] = col;
                }
            }
            mesh.colors = cols;

            // Spray off the lip and foam at the foot.
            sprayTimer -= Time.deltaTime;
            if (sprayTimer <= 0f && fx != null && rise > 0.3f && !sinking)
            {
                sprayTimer = free ? 0.06f : 0.03f;
                int c = Random.Range(0, cols1);
                const int lipTip = LipFirst + 3;
                fx.Burst(transform.TransformPoint(verts[lipTip * cols1 + c]), info, 2, 1.5f + h * 0.15f, false, 0.08f + h * 0.01f);
                fx.Burst(transform.TransformPoint(verts[(rows - 2) * cols1 + c]), info, 2, 1f, true, 0.12f);
            }
        }

        // ---------------------------------------------------------------- texture

        /// <summary>
        /// Painted water (u along the wave, tiles; v from the foot to the lip): deep teal at the foot
        /// with rows of fish-scale ripples, turquoise up the face with white and dark flowing streaks
        /// that curve upward, pale icy blue and foam near the lip.
        /// </summary>
        static Texture2D WaterTexture
        {
            get
            {
                if (waterTexture != null) return waterTexture;
                const int w = 256, h = 256, streaks = 70;
                var rnd = new System.Random(2024);
                float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

                var su = new float[streaks]; var v0 = new float[streaks]; var v1 = new float[streaks];
                var amp = new float[streaks]; var freq = new float[streaks]; var ph = new float[streaks];
                var slant = new float[streaks]; var thick = new float[streaks]; var light = new bool[streaks];
                for (int k = 0; k < streaks; k++)
                {
                    su[k] = R(0f, 1f);
                    v0[k] = R(0.2f, 0.85f);
                    v1[k] = Mathf.Min(0.99f, v0[k] + R(0.12f, 0.45f));
                    amp[k] = R(0.005f, 0.03f);
                    freq[k] = R(6f, 14f);
                    ph[k] = R(0f, 6.3f);
                    slant[k] = R(-0.12f, 0.12f);
                    thick[k] = R(0.0035f, 0.01f);
                    light[k] = rnd.NextDouble() < 0.7;
                }

                Color deep = new Color(0.1f, 0.33f, 0.5f), mid = new Color(0.22f, 0.6f, 0.75f);
                Color pale = new Color(0.62f, 0.9f, 0.95f), foam = new Color(0.93f, 0.98f, 1f);
                Color scaleLine = new Color(0.45f, 0.78f, 0.88f), streakDark = new Color(0.12f, 0.42f, 0.6f);

                waterTexture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "ML_PaintedWater", wrapMode = TextureWrapMode.Repeat };
                waterTexture.wrapModeV = TextureWrapMode.Clamp;
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;

                    // Base gradient, foot to lip.
                    Color c = v < 0.45f ? Color.Lerp(deep, mid, v / 0.45f)
                            : v < 0.85f ? Color.Lerp(mid, pale, (v - 0.45f) / 0.4f)
                            : Color.Lerp(pale, foam, (v - 0.85f) / 0.15f);

                    // Fish-scale ripples near the foot: offset rows of arcs.
                    float scaleAmt = 1f - Mathf.SmoothStep(0f, 1f, (v - 0.25f) / 0.15f);
                    if (scaleAmt > 0f)
                    {
                        float rowF = v * 22f;
                        int row = Mathf.FloorToInt(rowF);
                        float cu = u * 14f + (row % 2) * 0.5f;
                        float fx = cu - Mathf.Floor(cu) - 0.5f, fy = rowF - row;
                        float d = Mathf.Sqrt(fx * fx + fy * fy * 0.8f);
                        float arc = Mathf.Clamp01(1f - Mathf.Abs(d - 0.48f) / 0.07f) * (fy > 0.05f ? 1f : 0f);
                        c = Color.Lerp(c, scaleLine, arc * 0.7f * scaleAmt);
                        c = Color.Lerp(c, deep, Mathf.Clamp01(0.5f - d) * 0.25f * scaleAmt); // darker inside each scale
                    }

                    // Flowing streaks sweeping up the face in curves.
                    for (int k = 0; k < streaks; k++)
                    {
                        if (v < v0[k] || v > v1[k]) continue;
                        float s = (v - v0[k]) / (v1[k] - v0[k]);                   // 0..1 along the streak
                        float centre = su[k] + amp[k] * Mathf.Sin(v * freq[k] + ph[k]) + slant[k] * s * s;
                        float du = Mathf.Abs(u - centre); du = Mathf.Min(du, 1f - du); // wraps around
                        float half = thick[k] * Mathf.Sin(s * Mathf.PI);           // tapered at both ends
                        if (du >= half) continue;
                        float a = Mathf.Clamp01((half - du) / (half * 0.5f));
                        c = Color.Lerp(c, light[k] ? foam : streakDark, a * (light[k] ? 0.85f : 0.45f));
                    }

                    // Broken foam near the lip.
                    if (v > 0.8f)
                    {
                        float n = Mathf.PerlinNoise(u * 24f, v * 10f);
                        c = Color.Lerp(c, foam, Mathf.Clamp01((v - 0.8f) / 0.2f) * Mathf.Clamp01(n * 1.4f));
                    }
                    c.a = 1f;
                    px[y * w + x] = c;
                }
                waterTexture.SetPixels(px);
                waterTexture.Apply(true);
                return waterTexture;
            }
        }
    }
}
