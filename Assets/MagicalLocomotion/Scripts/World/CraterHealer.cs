using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The land repairs itself after Earth's craters: over <see cref="HealSeconds"/> (3 minutes) each
    /// crater slowly fills back in, rim and all, and its rock paint turns back into meadow. The torn-apart
    /// plants and trees grow back one by one towards the end, while their scattered pieces shrink away.
    ///
    /// Craters that overlap are healed as one area, counted from the newest crater.
    /// Created on demand by <see cref="MeteorCrater"/>.
    /// </summary>
    public class CraterHealer : MonoBehaviour
    {
        /// <summary>Seconds until the ground, the paint and the plants are back as they were.</summary>
        public static float HealSeconds = 180f;
        /// <summary>The plants grow back during this last part of the healing (seconds).</summary>
        public static float RegrowSeconds = 40f;
        const float HeightStep = 0.2f;  // seconds between terrain height updates
        const float PaintStep = 1f;     // seconds between paint updates (they are costlier)

        class Area
        {
            public Terrain terrain;
            public RectInt heights, paint;           // heightmap / alphamap samples
            public float[,] dugHeights;              // as the crater left them
            public float[,,] dugPaint;
            public float age;
        }

        class Regrowth
        {
            public float age;
            public List<Renderer> plants;
            public List<Collider> colliders;
            public List<GameObject> debris;
            public List<Vector3> debrisScale;
            public int regrown;
        }

        static CraterHealer instance;
        readonly Dictionary<TerrainData, (float[,] heights, float[,,] paint)> pristine = new Dictionary<TerrainData, (float[,], float[,,])>();
        readonly List<Area> areas = new List<Area>();
        readonly List<Regrowth> regrowths = new List<Regrowth>();
        float heightTimer, paintTimer;

        static CraterHealer Instance
        {
            get
            {
                if (instance == null) instance = new GameObject("Crater Healer").AddComponent<CraterHealer>();
                return instance;
            }
        }

        /// <summary>Keeps the terrain's untouched heights and paint, the state everything heals back to.</summary>
        public static void Remember(Terrain t)
        {
            var d = t.terrainData;
            if (Instance.pristine.ContainsKey(d)) return;
            Instance.pristine[d] = (d.GetHeights(0, 0, d.heightmapResolution, d.heightmapResolution),
                                    d.GetAlphamaps(0, 0, d.alphamapResolution, d.alphamapResolution));
        }

        /// <summary>A crater was just dug in these heightmap / alphamap areas: heal them from now on.</summary>
        public static void Track(Terrain t, RectInt heights, RectInt paint)
        {
            if (heights.width <= 0 && paint.width <= 0) return;
            var me = Instance;
            // Merge with craters it overlaps: they heal together from the new state.
            for (int i = me.areas.Count - 1; i >= 0; i--)
            {
                var a = me.areas[i];
                if (a.terrain != t) continue;
                if (Overlaps(a.heights, heights) || Overlaps(a.paint, paint))
                {
                    heights = Union(heights, a.heights);
                    paint = Union(paint, a.paint);
                    me.areas.RemoveAt(i);
                }
            }
            var d = t.terrainData;
            var area = new Area { terrain = t, heights = heights, paint = paint };
            if (heights.width > 0) area.dugHeights = d.GetHeights(heights.x, heights.y, heights.width, heights.height);
            if (paint.width > 0) area.dugPaint = d.GetAlphamaps(paint.x, paint.y, paint.width, paint.height);
            me.areas.Add(area);
        }

        /// <summary>Plants torn apart and their pieces: the pieces shrink away and the plants grow back.</summary>
        public static void Regrow(List<Renderer> plants, List<Collider> colliders, List<GameObject> debris)
        {
            var r = new Regrowth { plants = plants, colliders = colliders, debris = debris, debrisScale = new List<Vector3>() };
            // Grow back in a random order, not in rings.
            for (int i = plants.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (plants[i], plants[j]) = (plants[j], plants[i]);
            }
            foreach (var go in debris) r.debrisScale.Add(go != null ? go.transform.localScale : Vector3.one);
            Instance.regrowths.Add(r);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            heightTimer += dt;
            paintTimer += dt;
            bool doHeights = heightTimer >= HeightStep, doPaint = paintTimer >= PaintStep;

            for (int i = areas.Count - 1; i >= 0; i--)
            {
                var a = areas[i];
                a.age += dt;
                if (a.terrain == null || !pristine.TryGetValue(a.terrain.terrainData, out var clean)) { areas.RemoveAt(i); continue; }
                bool done = a.age >= HealSeconds;
                float t = MagicBuild.Smooth01(a.age / HealSeconds);
                if ((doHeights || done) && a.dugHeights != null) HealHeights(a, clean.heights, t);
                if ((doPaint || done) && a.dugPaint != null) HealPaint(a, clean.paint, t);
                if (done) areas.RemoveAt(i);
            }
            if (doHeights) heightTimer = 0f;
            if (doPaint) paintTimer = 0f;

            for (int i = regrowths.Count - 1; i >= 0; i--)
                if (RegrowTick(regrowths[i], dt)) regrowths.RemoveAt(i);
        }

        static void HealHeights(Area a, float[,] clean, float t)
        {
            RectInt r = a.heights;
            var h = new float[r.height, r.width];
            for (int z = 0; z < r.height; z++)
            for (int x = 0; x < r.width; x++)
                h[z, x] = Mathf.Lerp(a.dugHeights[z, x], clean[r.y + z, r.x + x], t);
            a.terrain.terrainData.SetHeights(r.x, r.y, h);
        }

        static void HealPaint(Area a, float[,,] clean, float t)
        {
            RectInt r = a.paint;
            int layers = Mathf.Min(a.dugPaint.GetLength(2), clean.GetLength(2));
            var p = new float[r.height, r.width, a.dugPaint.GetLength(2)];
            for (int z = 0; z < r.height; z++)
            for (int x = 0; x < r.width; x++)
            for (int l = 0; l < layers; l++)
                p[z, x, l] = Mathf.Lerp(a.dugPaint[z, x, l], clean[r.y + z, r.x + x, l], t);
            a.terrain.terrainData.SetAlphamaps(r.x, r.y, p);
        }

        /// <summary>Returns true when everything of this blast is back.</summary>
        static bool RegrowTick(Regrowth g, float dt)
        {
            g.age += dt;
            float start = HealSeconds - RegrowSeconds;
            if (g.age < start) return false;
            float f = Mathf.Clamp01((g.age - start) / RegrowSeconds);

            // The pieces shrink away while the plants come back.
            for (int i = 0; i < g.debris.Count; i++)
                if (g.debris[i] != null) g.debris[i].transform.localScale = g.debrisScale[i] * (1f - f);

            int target = Mathf.CeilToInt(f * g.plants.Count);
            bool any = false;
            for (; g.regrown < target; g.regrown++)
            {
                var r = g.plants[g.regrown];
                if (r != null) { r.enabled = true; any = true; }
            }
            if (any) ShadowCasters.Refresh();
            if (f < 1f) return false;

            foreach (var c in g.colliders) if (c != null) c.enabled = true;
            foreach (var go in g.debris) if (go != null) Destroy(go);
            return true;
        }

        static bool Overlaps(RectInt a, RectInt b) => a.width > 0 && b.width > 0 && a.Overlaps(b);

        static RectInt Union(RectInt a, RectInt b)
        {
            if (a.width <= 0) return b;
            if (b.width <= 0) return a;
            int x0 = Mathf.Min(a.xMin, b.xMin), z0 = Mathf.Min(a.yMin, b.yMin);
            int x1 = Mathf.Max(a.xMax, b.xMax), z1 = Mathf.Max(a.yMax, b.yMax);
            return new RectInt(x0, z0, x1 - x0, z1 - z0);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
