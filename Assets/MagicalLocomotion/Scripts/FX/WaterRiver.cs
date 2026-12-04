using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// A river left behind by the Water element's river form (see <see cref="TidalGlide"/>).
    ///
    /// While the player flows as a river, <see cref="Extend"/> lays a ribbon of painted water along
    /// the ground behind them. Once they take shape again the river stays in the world, flowing in the
    /// direction it was drawn. With Water selected, stepping into it puts you in its current, which
    /// carries you along it (see <see cref="Find"/>). Other elements just walk over it.
    ///
    /// Look: a flat ribbon that follows the ground, deep teal in the middle, lighter towards the banks,
    /// white foam along both edges and light streaks that flow downstream. Droplets splash up here and
    /// there along it.
    /// </summary>
    public class WaterRiver : MonoBehaviour
    {
        /// <summary>Width of a river (m).</summary>
        public static float Width = 3.2f;
        /// <summary>A new point is added to the river every this many metres.</summary>
        public static float PointSpacing = 0.8f;
        /// <summary>Most points in one river (a longer one is continued by a new river).</summary>
        public static int MaxPoints = 4000;
        /// <summary>Most rivers in the world; when there are more, the oldest dries up.</summary>
        public static int MaxRivers = 16;
        /// <summary>How fast the painted water flows downstream (m/s, visual only).</summary>
        public static float FlowSpeed = 3.5f;
        /// <summary>A step longer than this (m) between two points (e.g. a world wrap) does not join them.</summary>
        public static float MaxStep = 6f;
        /// <summary>A river that ends within this distance (m) of its start is closed into a loop.</summary>
        public static float LoopJoinDistance = 5f;
        /// <summary>Shortest river that can be closed into a loop (m).</summary>
        public static float MinLoopLength = 15f;

        /// <summary>Every river in the world, oldest first.</summary>
        public static readonly List<WaterRiver> All = new List<WaterRiver>();

        const float SurfaceLift = 0.07f;   // above the ground, against z-fighting
        const int Across = 6;              // vertices across the ribbon
        const float TileMetres = 6f;       // texture repeat along the river
        const int ChunkSize = 32;          // points per bounding box for the lookups
        const float DrySeconds = 3f;

        static Texture2D riverTexture;

        readonly List<Vector3> points = new List<Vector3>();   // centreline on the ground, in the drawing order
        readonly List<float> distance = new List<float>();     // distance from the start to each point
        readonly List<Bounds> chunks = new List<Bounds>();
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<Color> cols = new List<Color>();
        readonly List<int> tris = new List<int>();

        Mesh mesh;
        Material material;
        MagicFX fx;
        ElementInfo info;
        bool growing = true;
        bool drying;
        float alpha = 1f;
        bool dirty;
        float sprayTimer;
        float seed;
        float width = Width;
        bool permanent; // part of the world (the meadow's big river): never dries, drawn by the world itself

        public int PointCount => points.Count;
        public bool IsGrowing => growing;
        /// <summary>True if the river was closed into a circle (its last point is its first).</summary>
        public bool IsLoop { get; private set; }
        /// <summary>False once the river is drying up.</summary>
        public bool IsUsable => !drying && !growing && points.Count >= 2;
        public float Length => distance.Count > 0 ? distance[distance.Count - 1] : 0f;
        /// <summary>How wide the water is (m).</summary>
        public float RiverWidth => width;

        /// <summary>Where a position is on a river: see <see cref="Find"/>.</summary>
        public struct Hit
        {
            public WaterRiver River;
            /// <summary>Closest point on the centreline (on the ground).</summary>
            public Vector3 Centre;
            /// <summary>Downstream direction there (horizontal, normalised).</summary>
            public Vector3 Tangent;
            /// <summary>Signed sideways distance from the centreline (+ = right of downstream).</summary>
            public float Lateral;
            /// <summary>Distance from the river's start along it (m).</summary>
            public float Along;
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>Starts a new river at a point on the ground.</summary>
        public static WaterRiver Begin(MagicFX fx, Vector3 groundPoint)
        {
            var go = new GameObject("Water River");
            var r = go.AddComponent<WaterRiver>();
            r.fx = fx;
            r.info = ElementDatabase.Get(MagicElement.Water);
            r.Build();
            r.AddPoint(groundPoint);
            All.Add(r);

            // Too many rivers: the oldest dries up.
            int alive = 0;
            foreach (var other in All) if (!other.drying && !other.permanent) alive++;
            for (int i = 0; alive > MaxRivers && i < All.Count; i++)
                if (!All[i].drying && !All[i].permanent && All[i] != r) { All[i].drying = true; alive--; }
            return r;
        }

        /// <summary>
        /// Makes a lasting river that belongs to the world (the meadow's big river) rideable like a drawn
        /// one. Its water is drawn by the world, so this river has no mesh of its own; it never dries up.
        /// The path is the centreline on the water surface, from source to mouth.
        /// </summary>
        public static WaterRiver Register(IList<Vector3> path, float riverWidth, Transform parent)
        {
            var go = new GameObject("Rideable River");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<WaterRiver>();
            r.permanent = true;
            r.width = riverWidth;
            r.info = ElementDatabase.Get(MagicElement.Water);
            foreach (var p in path) r.AddPoint(p);
            r.growing = false;
            All.Add(r);
            return r;
        }

        void OnDestroy() => All.Remove(this);

        /// <summary>Lengthens the river to a new point on the ground. Returns false if this river cannot take it
        /// (too many points, or too far from the last point): then finish it and begin a new one.
        /// </summary>
        public bool Extend(Vector3 groundPoint)
        {
            if (!growing) return false;
            Vector3 last = points[points.Count - 1];
            float step = Vector3.Distance(Flat(last), Flat(groundPoint));
            if (step > MaxStep || points.Count >= MaxPoints) return false;
            if (step < PointSpacing) return true;
            AddPoint(groundPoint);
            return true;
        }

        /// <summary>Stops the river growing; it stays in the world. A river too short to use is removed.</summary>
        public void Finish()
        {
            if (!growing) return;
            growing = false;
            if (points.Count < 3) { Remove(); return; }

            // Ended near where it started: close the circle, so it can be ridden round and round.
            Vector3 first = points[0], last = points[points.Count - 1];
            if (points.Count >= 8 && Length >= MinLoopLength && Vector3.Distance(Flat(first), Flat(last)) <= LoopJoinDistance
                && Mathf.Abs(first.y - last.y) < 2f)
            {
                AddPoint(first);
                IsLoop = true;
            }
            dirty = true; // fade out the open end
        }

        /// <summary>
        /// Point on the centreline at a distance along the river (clamped to its ends), and the downstream
        /// direction there.
        /// </summary>
        public Vector3 PointAt(float along, out Vector3 tangent)
        {
            int n = points.Count;
            if (n < 2) { tangent = Vector3.forward; return n == 1 ? points[0] : transform.position; }
            along = Mathf.Clamp(along, 0f, Length);
            int i = distance.BinarySearch(along);
            if (i < 0) i = ~i;
            i = Mathf.Clamp(i, 1, n - 1);
            float seg = distance[i] - distance[i - 1];
            float t = seg > 1e-5f ? (along - distance[i - 1]) / seg : 0f;
            Vector3 d = Flat(points[i] - points[i - 1]);
            tangent = d.sqrMagnitude > 1e-6f ? d.normalized : TangentAt(i);
            return Vector3.Lerp(points[i - 1], points[i], t);
        }

        void Build()
        {
            seed = Random.Range(0f, 100f);
            mesh = new Mesh { name = "ML_WaterRiver" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            material = MagicMaterials.Alpha(RiverTexture);
            material.renderQueue -= 20; // under waves, flames and particles
            mr.sharedMaterial = material;
            MagicBuild.NoShadows(gameObject);
        }

        void AddPoint(Vector3 p)
        {
            int i = points.Count;
            points.Add(p);
            distance.Add(i == 0 ? 0f : distance[i - 1] + Vector3.Distance(points[i - 1], p));

            int chunk = i / ChunkSize;
            var b = new Bounds(p, Vector3.zero);
            if (chunk < chunks.Count) { b = chunks[chunk]; b.Encapsulate(p); chunks[chunk] = b; }
            else
            {
                // Each chunk also holds the last point of the previous one, so no segment falls between.
                if (i > 0) b.Encapsulate(points[i - 1]);
                chunks.Add(b);
            }

            // One row of vertices per point. The previous row is laid out again: its direction is only
            // known now that the next point is there.
            for (int c = 0; c < Across; c++) { verts.Add(Vector3.zero); uvs.Add(Vector2.zero); cols.Add(Color.clear); }
            if (i > 0) LayRow(i - 1);
            LayRow(i);

            if (i > 0)
            {
                int a0 = (i - 1) * Across, b0 = i * Across;
                for (int c = 0; c < Across - 1; c++)
                {
                    int a = a0 + c, bb = a0 + c + 1, d = b0 + c, e = b0 + c + 1;
                    tris.Add(a); tris.Add(d); tris.Add(bb);
                    tris.Add(bb); tris.Add(d); tris.Add(e);
                }
            }
            dirty = true;
        }

        /// <summary>Vertices of one row across the river at point i, each edge resting on the ground.</summary>
        void LayRow(int i)
        {
            Vector3 p = points[i];
            Vector3 side = Vector3.Cross(Vector3.up, TangentAt(i));
            for (int c = 0; c < Across; c++)
            {
                float s = c / (float)(Across - 1) - 0.5f;   // -0.5 (left bank) .. 0.5 (right bank)
                Vector3 v = p + side * (s * width);
                v.y = GroundNear(v, p.y) + SurfaceLift;
                int k = i * Across + c;
                verts[k] = v;
                uvs[k] = new Vector2(distance[i] / TileMetres, s + 0.5f);
            }
        }

        Vector3 TangentAt(int i)
        {
            int a = Mathf.Max(0, i - 1), b = Mathf.Min(points.Count - 1, i + 1);
            Vector3 t = Flat(points[b] - points[a]);
            return t.sqrMagnitude > 1e-6f ? t.normalized : Vector3.forward;
        }

        static float GroundNear(Vector3 v, float centreY)
        {
            // Rest on the ground beside the centreline, but ignore anything well above it (a tree, a wall).
            if (Physics.Raycast(new Vector3(v.x, centreY + 1.2f, v.z), Vector3.down, out RaycastHit hit, 4f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return Mathf.Clamp(hit.point.y, centreY - 1.5f, centreY + 0.6f);
            return centreY;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ---------------------------------------------------------------- update

        void LateUpdate()
        {
            if (permanent) return; // drawn by the world
            float t = Time.time;
            if (drying)
            {
                alpha = Mathf.MoveTowards(alpha, 0f, Time.deltaTime / DrySeconds);
                if (alpha <= 0f) { Remove(); return; }
            }
            MagicMaterials.SetColor(material, new Color(1f, 1f, 1f, alpha));
            material.SetTextureOffset("_BaseMap", new Vector2(-(t * FlowSpeed / TileMetres + seed), 0f)); // flows downstream

            if (dirty) Rebuild();
            Splash();
        }

        void Rebuild()
        {
            dirty = false;
            int n = points.Count;
            float length = Length;
            for (int i = 0; i < n; i++)
            {
                // Fade in at the source; fade out at the open end while the river is still being drawn.
                float fromStart = distance[i];
                float toEnd = length - distance[i];
                float ends = IsLoop ? 1f : Mathf.Clamp01(fromStart / 2f) * (growing ? Mathf.Clamp01(toEnd / 1.5f) : Mathf.Clamp01(toEnd / 2.5f) * 0.6f + 0.4f);
                for (int c = 0; c < Across; c++)
                {
                    bool bank = c == 0 || c == Across - 1;
                    bool foam = c == 1 || c == Across - 2;
                    float a = bank ? 0f : foam ? 0.85f : 0.92f;
                    float w = foam ? 1.35f : 1f;  // the foamy strips are brighter
                    cols[i * Across + c] = new Color(w, w, w, a * ends);
                }
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>Droplets splash up at random spots along the river near the camera.</summary>
        void Splash()
        {
            if (fx == null || points.Count < 2 || drying) return;
            sprayTimer -= Time.deltaTime;
            if (sprayTimer > 0f) return;
            sprayTimer = 0.12f;
            var cam = Camera.main;
            if (cam == null) return;
            for (int k = 0; k < 3; k++)
            {
                int i = Random.Range(0, points.Count);
                Vector3 p = points[i];
                if ((p - cam.transform.position).sqrMagnitude > 35f * 35f) continue;
                Vector3 side = Vector3.Cross(Vector3.up, TangentAt(i));
                p += side * (Random.Range(-0.45f, 0.45f) * width) + Vector3.up * 0.12f;
                fx.Burst(p, info, 2, 1.2f, false, 0.07f);
            }
        }

        void Remove()
        {
            All.Remove(this);
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
            Destroy(gameObject);
        }

        // ---------------------------------------------------------------- lookups

        /// <summary>
        /// Finds the river under a position (the player's feet): within the river's width and between
        /// 1 m below and <paramref name="maxAbove"/> metres above its surface. Rivers still being drawn
        /// are skipped. Returns the closest one.
        /// </summary>
        public static bool Find(Vector3 feet, float maxAbove, out Hit hit)
        {
            hit = default;
            float best = float.PositiveInfinity;

            foreach (var r in All)
            {
                if (r.growing || r.drying || r.points.Count < 2) continue;
                float reach = r.width * 0.5f + 0.2f;
                for (int ch = 0; ch < r.chunks.Count; ch++)
                {
                    Bounds b = r.chunks[ch];
                    b.Expand(new Vector3(2f * reach, 4f + 2f * maxAbove, 2f * reach));
                    if (!b.Contains(feet)) continue;

                    int first = Mathf.Max(1, ch * ChunkSize), last = Mathf.Min(r.points.Count - 1, (ch + 1) * ChunkSize - 1);
                    for (int i = first; i <= last; i++)
                    {
                        Vector3 a = r.points[i - 1], e = r.points[i];
                        Vector3 ab = Flat(e - a);
                        float len2 = ab.sqrMagnitude;
                        float t = len2 > 1e-6f ? Mathf.Clamp01(Vector3.Dot(Flat(feet - a), ab) / len2) : 0f;
                        Vector3 c = Vector3.Lerp(a, e, t);
                        Vector3 off = Flat(feet - c);
                        float d = off.magnitude;
                        if (d > reach || d >= best) continue;
                        float above = feet.y - c.y;
                        if (above < -1f || above > maxAbove) continue;

                        best = d;
                        Vector3 tangent = len2 > 1e-6f ? ab / Mathf.Sqrt(len2) : r.TangentAt(i);
                        hit.River = r;
                        hit.Centre = c;
                        hit.Tangent = tangent;
                        hit.Lateral = Vector3.Dot(off, Vector3.Cross(Vector3.up, tangent));
                        hit.Along = Mathf.Lerp(r.distance[i - 1], r.distance[i], t);
                    }
                }
            }
            return hit.River != null;
        }

        // ---------------------------------------------------------------- texture

        /// <summary>
        /// Painted river water (u downstream, tiles; v across, bank to bank): deep teal in the middle,
        /// lighter towards the banks, broken foam along both edges, light streaks flowing downstream.
        /// Everything that varies along u uses whole periods, so it tiles seamlessly.
        /// </summary>
        internal static Texture2D RiverTexture
        {
            get
            {
                if (riverTexture != null) return riverTexture;
                const int w = 128, h = 128, streaks = 26;
                const float Tau = Mathf.PI * 2f;
                var rnd = new System.Random(7);
                float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

                var sv = new float[streaks]; var amp = new float[streaks]; var f = new int[streaks];
                var ph = new float[streaks]; var g = new int[streaks]; var ph2 = new float[streaks];
                var thick = new float[streaks]; var light = new bool[streaks];
                for (int k = 0; k < streaks; k++)
                {
                    sv[k] = R(0.18f, 0.82f);
                    amp[k] = R(0.01f, 0.04f);
                    f[k] = rnd.Next(1, 4);
                    ph[k] = R(0f, Tau);
                    g[k] = rnd.Next(1, 4);
                    ph2[k] = R(0f, Tau);
                    thick[k] = R(0.006f, 0.016f);
                    light[k] = rnd.NextDouble() < 0.75;
                }

                Color deep = new Color(0.1f, 0.34f, 0.52f), mid = new Color(0.24f, 0.6f, 0.76f);
                Color pale = new Color(0.6f, 0.88f, 0.95f), foam = new Color(0.94f, 0.98f, 1f);
                Color streakDark = new Color(0.1f, 0.38f, 0.56f);

                riverTexture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "ML_PaintedRiver", wrapMode = TextureWrapMode.Repeat };
                riverTexture.wrapModeV = TextureWrapMode.Clamp;
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    float centre = 1f - Mathf.Abs(v - 0.5f) * 2f;          // 1 in the middle, 0 at the banks
                    Color c = centre > 0.5f ? Color.Lerp(mid, deep, (centre - 0.5f) / 0.5f) : Color.Lerp(pale, mid, centre / 0.5f);

                    // Streaks flowing downstream, wobbling across, broken into dashes.
                    for (int k = 0; k < streaks; k++)
                    {
                        float line = sv[k] + amp[k] * Mathf.Sin(Tau * f[k] * u + ph[k]);
                        float dv = Mathf.Abs(v - line);
                        if (dv >= thick[k]) continue;
                        float dash = Mathf.Clamp01((Mathf.Sin(Tau * g[k] * u + ph2[k]) - 0.2f) / 0.5f);
                        float a = Mathf.Clamp01((thick[k] - dv) / (thick[k] * 0.5f)) * dash;
                        c = Color.Lerp(c, light[k] ? foam : streakDark, a * (light[k] ? 0.75f : 0.4f));
                    }

                    // Broken foam along both banks.
                    float edge = Mathf.Min(v, 1f - v);
                    float wobble = 0.05f * (0.6f * Mathf.Sin(Tau * 3f * u + v * 9f) + 0.4f * Mathf.Sin(Tau * 7f * u + 1.3f));
                    c = Color.Lerp(c, foam, Mathf.Clamp01((0.2f + wobble - edge) / 0.08f) * 0.9f);

                    c.a = 1f;
                    px[y * w + x] = c;
                }
                riverTexture.SetPixels(px);
                riverTexture.Apply(true);
                return riverTexture;
            }
        }
    }
}
