using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Earth's meteor landing: digs a crater into the terrain where you hit the ground, and tears the
    /// plants, trees, bushes and rocks around it apart, throwing the pieces outward.
    ///
    /// The terrain gets its own copy of its height data the first time it is dug, so the saved meadow is
    /// never changed: every crater lasts until you stop playing.
    /// </summary>
    public static class MeteorCrater
    {
        /// <summary>Crater depth per metre fallen (0.05 = 5 %: a 70 m fall digs 3.5 m deep).</summary>
        public static float DepthPerHeight = 0.05f;
        /// <summary>Crater radius as a multiple of its depth.</summary>
        public static float RadiusPerDepth = 4f;
        public static float MinRadius = 1f;
        /// <summary>Plants and trees within this many crater radii (+ up to 3 m for big falls) are torn apart and thrown.</summary>
        public static float BlastRadii = 2.4f;
        public static int MaxObjectsPerImpact = 220;
        /// <summary>Pieces lying around at most; the oldest disappear first.</summary>
        public static int MaxPieces = 900;

        static readonly HashSet<TerrainData> ownCopies = new HashSet<TerrainData>();
        static readonly List<Renderer> scenery = new List<Renderer>();
        static Transform sceneryRoot;
        static Transform debrisRoot;
        internal static readonly Queue<GameObject> pieces = new Queue<GameObject>();
        static List<Renderer> tornNow;
        static List<Collider> collidersNow;
        static List<GameObject> debrisNow;

        // ---------------------------------------------------------------- crater

        /// <summary>
        /// Digs a bowl with a raised rim into the terrain under <paramref name="centre"/>. Returns false
        /// (and digs nothing) if there is no terrain there or the centre is well above it (you landed on a
        /// pillar or a rock). <paramref name="floorY"/> is the crater floor's height (else the centre's).
        /// </summary>
        public static bool Dig(Vector3 centre, float depth, float radius, out float floorY)
        {
            floorY = centre.y;
            Terrain t = TerrainAt(centre);
            if (t == null || depth <= 0f) return false;
            if (centre.y - (t.SampleHeight(centre) + t.transform.position.y) > 1.2f) return false;
            OwnCopy(t);
            var data = t.terrainData;
            Vector3 o = t.transform.position, size = data.size;
            float rimOuter = radius * 1.6f, rim = depth * 0.25f;

            int res = data.heightmapResolution;
            RectInt dugHeights = default;
            if (Region(centre, rimOuter, o, size, res, out int x0, out int z0, out int w, out int h))
            {
                float[,] heights = data.GetHeights(x0, z0, w, h);
                for (int zi = 0; zi < h; zi++)
                for (int xi = 0; xi < w; xi++)
                {
                    float x = o.x + (x0 + xi) / (float)(res - 1) * size.x;
                    float z = o.z + (z0 + zi) / (float)(res - 1) * size.z;
                    float dx = x - centre.x, dz = z - centre.z;
                    // A slightly ragged outline.
                    float ragged = 1f + (Mathf.PerlinNoise(x * 0.35f, z * 0.35f) - 0.5f) * 0.25f;
                    float d = Mathf.Sqrt(dx * dx + dz * dz) / ragged;
                    float delta;
                    if (d < radius)
                    {
                        float q = d / radius;
                        delta = -depth * (1f - q * q) + rim * q * q * q * q;   // the bowl, rising into the rim
                    }
                    else if (d < rimOuter) delta = rim * (1f - MagicBuild.Smooth01((d - radius) / (rimOuter - radius)));
                    else continue;
                    heights[zi, xi] = Mathf.Clamp01(heights[zi, xi] + delta / size.y);
                }
                data.SetHeights(x0, z0, heights);
                dugHeights = new RectInt(x0, z0, w, h);
            }

            RectInt painted = PaintRock(data, centre, radius, o, size);
            CraterHealer.Track(t, dugHeights, painted);
            floorY = t.SampleHeight(centre) + o.y;
            return true;
        }

        /// <summary>Paints the crater with the rock layer (if the terrain has one), fading out at the rim.</summary>
        static RectInt PaintRock(TerrainData data, Vector3 centre, float radius, Vector3 o, Vector3 size)
        {
            var layers = data.terrainLayers;
            int rockLayer = -1;
            for (int i = 0; i < layers.Length; i++)
                if (layers[i] != null && layers[i].name.Contains("Rock")) { rockLayer = i; break; }
            if (rockLayer < 0) return default;

            int res = data.alphamapResolution;
            float reach = radius * 1.5f;
            // Alphamaps span the terrain with res samples (not res - 1 like heights).
            int x0 = Mathf.Clamp(Mathf.FloorToInt((centre.x - reach - o.x) / size.x * res), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((centre.x + reach - o.x) / size.x * res), 0, res - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((centre.z - reach - o.z) / size.z * res), 0, res - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((centre.z + reach - o.z) / size.z * res), 0, res - 1);
            int w = x1 - x0 + 1, h = z1 - z0 + 1;
            if (w <= 0 || h <= 0) return default;
            float[,,] a = data.GetAlphamaps(x0, z0, w, h);
            int n = a.GetLength(2);
            for (int zi = 0; zi < h; zi++)
            for (int xi = 0; xi < w; xi++)
            {
                float x = o.x + (x0 + xi + 0.5f) / res * size.x;
                float z = o.z + (z0 + zi + 0.5f) / res * size.z;
                float d = Vector2.Distance(new Vector2(x, z), new Vector2(centre.x, centre.z));
                float k = 1f - MagicBuild.Smooth01((d - radius * 0.8f) / (radius * 0.7f));
                if (k <= 0f) continue;
                for (int l = 0; l < n; l++) a[zi, xi, l] *= 1f - k;
                a[zi, xi, rockLayer] += k;
            }
            data.SetAlphamaps(x0, z0, a);
            return new RectInt(x0, z0, w, h);
        }

        static bool Region(Vector3 c, float reach, Vector3 o, Vector3 size, int res, out int x0, out int z0, out int w, out int h)
        {
            x0 = Mathf.Clamp(Mathf.FloorToInt((c.x - reach - o.x) / size.x * (res - 1)), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((c.x + reach - o.x) / size.x * (res - 1)), 0, res - 1);
            z0 = Mathf.Clamp(Mathf.FloorToInt((c.z - reach - o.z) / size.z * (res - 1)), 0, res - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((c.z + reach - o.z) / size.z * (res - 1)), 0, res - 1);
            w = x1 - x0 + 1;
            h = z1 - z0 + 1;
            return w > 1 && h > 1;
        }

        static Terrain TerrainAt(Vector3 p)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                Vector3 o = t.transform.position, s = t.terrainData.size;
                if (p.x >= o.x && p.x <= o.x + s.x && p.z >= o.z && p.z <= o.z + s.z) return t;
            }
            return null;
        }

        /// <summary>Gives the terrain (and its collider) a copy of its data, so digging never touches the asset.</summary>
        static void OwnCopy(Terrain t)
        {
            if (ownCopies.Contains(t.terrainData)) return;
            var copy = Object.Instantiate(t.terrainData);
            copy.name = t.terrainData.name + " (dug)";
            t.terrainData = copy;
            var col = t.GetComponent<TerrainCollider>();
            if (col != null) col.terrainData = copy;
            ownCopies.Add(copy);
            CraterHealer.Remember(t);
        }

        // ---------------------------------------------------------------- blast

        /// <summary>
        /// Tears apart the meadow's plants, trees, bushes, mushrooms and rocks around the crater: each
        /// one disappears and its parts (stem and blossoms, trunk and crown pieces) fly outward and land
        /// around the crater. Stronger and further near the middle.
        /// </summary>
        public static void Scatter(Vector3 centre, float craterRadius, float power, Collider player)
        {
            float blast = craterRadius * BlastRadii + Mathf.Min(3f, power * 2f);
            var hits = new List<(Renderer r, float d)>();
            foreach (var r in Scenery())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Vector3 c = r.bounds.center;
                float d = new Vector2(c.x - centre.x, c.z - centre.z).magnitude;
                if (d <= blast && Mathf.Abs(c.y - centre.y) < blast) hits.Add((r, d));
            }
            hits.Sort((a, b) => a.d.CompareTo(b.d));
            int count = Mathf.Min(hits.Count, MaxObjectsPerImpact);
            tornNow = new List<Renderer>();
            collidersNow = new List<Collider>();
            debrisNow = new List<GameObject>();
            for (int i = 0; i < count; i++) TearApart(hits[i].r, centre, hits[i].d, blast, power, player);
            if (count > 0)
            {
                ShadowCasters.Refresh();
                CraterHealer.Regrow(tornNow, collidersNow, debrisNow); // all back after CraterHealer.HealSeconds
            }
            tornNow = null; collidersNow = null; debrisNow = null;
        }

        /// <summary>Renderers of the meadow that can be blown apart (not the terrain, water or particles).</summary>
        internal static List<Renderer> Scenery()
        {
            if (sceneryRoot != null) { scenery.RemoveAll(r => r == null); return scenery; }
            scenery.Clear();
            var meadow = GameObject.Find("Meadow");
            if (meadow == null) return scenery;
            sceneryRoot = meadow.transform;
            foreach (Transform group in sceneryRoot)
            {
                if (group.name == "River And Lake" || group.name == "Ambience" || group.GetComponent<Terrain>() != null) continue;
                foreach (var r in group.GetComponentsInChildren<MeshRenderer>(true)) scenery.Add(r);
            }
            return scenery;
        }

        static void TearApart(Renderer r, Vector3 centre, float d, float blast, float power, Collider player)
        {
            Bounds b = r.bounds;
            Material[] mats = r.sharedMaterials;
            r.enabled = false;
            tornNow?.Add(r);
            foreach (var c in r.GetComponents<Collider>())
                if (c.enabled) { c.enabled = false; collidersNow?.Add(c); }

            float k = 1f - d / blast;
            Vector3 away = b.center - centre; away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Random.insideUnitSphere.normalized;
            away.y = 0f;
            Vector3 throwV = (away * Mathf.Lerp(3f, 15f, k) + Vector3.up * Mathf.Lerp(2.5f, 11f, k)) * power;

            float wide = Mathf.Max(b.size.x, b.size.z);
            if (mats.Length > 1)
            {
                // A flower: the stem snaps off and every coloured part flies on its own.
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (i == 0 && b.size.y > 0.25f)
                        Piece(PrimitiveType.Cylinder, mats[i], b.center, new Vector3(0.035f, b.size.y * 0.35f, 0.035f), throwV, player);
                    else
                    {
                        float s = Mathf.Clamp(wide * 0.3f, 0.05f, 0.35f);
                        Piece(PrimitiveType.Sphere, mats[i], b.center + Vector3.Scale(Random.insideUnitSphere, b.extents) * 0.5f, new Vector3(s, s * 0.6f, s), throwV, player);
                    }
                }
            }
            else if (mats.Length == 1 && mats[0] != null)
            {
                Material m = mats[0];
                if (b.size.y > 2f * wide && b.size.y > 1f)
                {
                    // A trunk or stalk: snaps in two.
                    float half = b.size.y * 0.25f;
                    Piece(PrimitiveType.Cylinder, m, b.center - Vector3.up * half, new Vector3(wide, half, wide), throwV * 0.7f, player);
                    Piece(PrimitiveType.Cylinder, m, b.center + Vector3.up * half, new Vector3(wide, half, wide), throwV, player);
                }
                else if (Mathf.Max(wide, b.size.y) > 1.2f)
                {
                    // A crown, a bush or a rock: bursts into chunks.
                    for (int i = 0; i < 3; i++)
                        Piece(PrimitiveType.Sphere, m, b.center + Vector3.Scale(Random.insideUnitSphere, b.extents) * 0.5f, b.size * 0.5f, throwV, player);
                }
                else Piece(PrimitiveType.Sphere, m, b.center, b.size * 0.8f, throwV, player);
            }
        }

        static void Piece(PrimitiveType type, Material mat, Vector3 pos, Vector3 scale, Vector3 velocity, Collider player)
        {
            if (debrisRoot == null) debrisRoot = new GameObject("Crater Debris").transform;
            var go = MagicBuild.Primitive(type, "Debris", debrisRoot, pos, scale, mat);
            go.transform.rotation = Random.rotation;
            go.layer = 2; // Ignore Raycast: not aimed at, not a shadow caster for Darkness
            Collider col = type == PrimitiveType.Cylinder ? go.AddComponent<CapsuleCollider>() : (Collider)go.AddComponent<SphereCollider>();
            if (player != null) Physics.IgnoreCollision(col, player);
            float volume = scale.x * scale.y * scale.z;
            if (volume < 0.05f) go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = Mathf.Clamp(volume * 400f, 0.05f, 300f);
            rb.linearVelocity = velocity + Random.insideUnitSphere * 2.5f;
            rb.angularVelocity = Random.insideUnitSphere * 10f;
            go.AddComponent<CraterDebris>();

            pieces.Enqueue(go);
            debrisNow?.Add(go);
            while (pieces.Count > MaxPieces)
            {
                var old = pieces.Dequeue();
                if (old != null) Object.Destroy(old);
            }
        }
    }

    /// <summary>A piece of a torn-apart plant or tree: flies, lands, then lies still for good (no physics).</summary>
    public class CraterDebris : MonoBehaviour
    {
        float age;

        void Update()
        {
            age += Time.deltaTime;
            var rb = GetComponent<Rigidbody>();
            if (rb == null) { enabled = false; return; }
            if ((age > 4f && rb.IsSleeping()) || age > 15f || transform.position.y < MagicLocomotion.KillHeight)
            {
                if (transform.position.y < MagicLocomotion.KillHeight) { Destroy(gameObject); return; }
                Destroy(rb);
                var col = GetComponent<Collider>();
                if (col != null) Destroy(col);
                enabled = false;
            }
        }
    }
}
