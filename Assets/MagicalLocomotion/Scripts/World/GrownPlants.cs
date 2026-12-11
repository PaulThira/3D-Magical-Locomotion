using System.Collections.Generic;
using UnityEngine;
using Species = MagicalLocomotion.PlantKit.Species;

namespace MagicalLocomotion
{
    /// <summary>
    /// Plants grown by the Nature element, and how dense the plant life is around a point.
    ///
    /// A growth is one press of Space: <see cref="Begin"/>, then <see cref="Grow"/> every frame while
    /// held. The longer it is held, the lusher it gets: from grass and little flowers, to zinnias,
    /// salvia and marigolds, to cosmos and sunflowers, to bushes and finally trees; and everything of the
    /// growth keeps getting bigger (up to <see cref="MaxScale"/>). Plants sprout from the ground and
    /// grow smoothly to their size.
    /// </summary>
    public static class GrownPlants
    {
        public static float MaxScale = 1.5f;
        public static int MaxPlants = 500;
        /// <summary>Radius (m) around the player in which plants count towards the density.</summary>
        public static float DensityRadius = 6f;
        /// <summary>Plant cover (weighted plants per m²) for no extra control, and for full control.</summary>
        public static float SparseDensity = 0.25f, LushDensity = 1.5f;

        static Transform root;
        static readonly List<GrowingPlant> all = new List<GrowingPlant>();
        static readonly List<GrowingPlant> current = new List<GrowingPlant>();
        static System.Random rng = new System.Random(77);

        static Transform Root
        {
            get
            {
                if (root == null) root = new GameObject("Grown Plants (Nature)").transform;
                return root;
            }
        }

        /// <summary>Starts a new growth (one press of Space).</summary>
        public static void Begin() => current.Clear();

        /// <summary>How big this growth's plants are after holding for this long.</summary>
        public static float ScaleFor(float held) => Mathf.Min(MaxScale, 0.8f + held * 0.45f);

        /// <summary>
        /// Sprouts a few plants around a point, lusher for a longer hold, and makes the whole growth
        /// bigger. Returns how many sprouted.
        /// </summary>
        public static int Grow(Vector3 groundPoint, Vector3 direction, float held, float spread)
        {
            float scale = ScaleFor(held);
            foreach (var g in current) if (g != null) g.Target = g.BaseScale * scale;

            int count = 1 + Mathf.Min(6, Mathf.FloorToInt(held * 1.2f));
            Vector3 side = Vector3.Cross(Vector3.up, direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.forward);
            int made = 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = groundPoint + side * (((float)rng.NextDouble() - 0.5f) * 2f * spread)
                                         + direction * (((float)rng.NextDouble() - 0.5f) * 1.2f);
                if (!Ground(p, out p)) continue;
                Spawn(Pick(held), p, scale);
                made++;
            }
            return made;
        }

        /// <summary>The kind of plant for a hold of this long: lusher and taller over time.</summary>
        static int Pick(float held)
        {
            double r = rng.NextDouble();
            if (held < 1f) return r < 0.45 ? (int)Species.Grass : r < 0.75 ? (int)Species.Daisy : (int)Species.Chamomile;
            if (held < 2.5f)
                return r < 0.25 ? (int)Species.Zinnia : r < 0.45 ? (int)Species.Ageratum : r < 0.6 ? (int)Species.Marigold
                     : r < 0.75 ? (int)Species.Salvia : r < 0.9 ? (int)Species.Grass : (int)Species.Lupin;
            if (held < 4f)
                return r < 0.25 ? (int)Species.Cosmos : r < 0.45 ? (int)Species.Sunflower : r < 0.65 ? (int)Species.Zinnia
                     : r < 0.8 ? (int)Species.Salvia : r < 0.9 ? Bush : (int)Species.Grass;
            return r < 0.25 ? Tree : r < 0.45 ? Bush : r < 0.6 ? (int)Species.Sunflower : r < 0.75 ? (int)Species.Cosmos
                 : r < 0.88 ? (int)Species.Zinnia : (int)Species.Grass;
        }

        const int Bush = 100, Tree = 101;

        /// <summary>One lush plant (sunflowers, cosmos, bushes, trees ...) at a ground point, sprouting to this size.</summary>
        public static GrowingPlant SpawnLush(Vector3 groundPoint, float scale) => Spawn(Pick(4.5f), groundPoint, scale, false);

        static GrowingPlant Spawn(int kind, Vector3 pos, float scale, bool partOfGrowth = true)
        {
            GameObject go;
            float baseScale = 1f;
            if (kind == Tree)
            {
                WorldKit.Tree(Root, pos, 2.2f + (float)rng.NextDouble() * 1.2f, rng.Next());
                go = Root.GetChild(Root.childCount - 1).gameObject;
                baseScale = 0.6f;
            }
            else if (kind == Bush)
            {
                // A lush mound: ageratum and grass on top of each other, big.
                go = PlantKit.Plant(rng.NextDouble() < 0.5 ? Species.Ageratum : Species.Marigold, Root, pos, rng);
                baseScale = 2.2f;
            }
            else go = PlantKit.Plant((Species)kind, Root, pos, rng);

            var g = go.AddComponent<GrowingPlant>();
            g.Shape = Vector3.one;
            g.BaseScale = go.transform.localScale.x * baseScale;
            g.Target = g.BaseScale * scale;
            g.Current = 0.01f;
            go.transform.localScale = Vector3.one * 0.01f;
            all.Add(g);
            if (partOfGrowth) current.Add(g);
            while (all.Count > MaxPlants)
            {
                if (all[0] != null) Object.Destroy(all[0].gameObject);
                all.RemoveAt(0);
            }
            return g;
        }

        public static bool Ground(Vector3 p, out Vector3 ground)
        {
            ground = p;
            var hits = Physics.RaycastAll(p + Vector3.up * 6f, Vector3.down, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                // Only the ground: not the player, not trees, not water surfaces.
                if (h.collider.GetComponentInParent<MagicLocomotion>() != null) continue;
                if (!(h.collider is TerrainCollider) && h.normal.y < 0.6f) continue;
                if (h.distance < best) { best = h.distance; ground = h.point; }
            }
            return best < float.MaxValue;
        }

        // ---------------------------------------------------------------- vine targets

        /// <summary>Every plant and tree renderer there is: the meadow's (not rocks) and the grown ones.</summary>
        static IEnumerable<Renderer> AllPlantRenderers()
        {
            foreach (var r in MeteorCrater.Scenery())
                if (r != null && r.enabled && r.name != "Rock") yield return r;
            foreach (var g in all)
                if (g != null)
                    foreach (var r in g.Renderers) if (r != null && r.enabled) yield return r;
        }

        static bool IsPlantCollider(Collider c)
            => ChromeGarden.IsPlant(c.gameObject) || c.GetComponentInParent<GrowingPlant>() != null
               || (c.transform.parent != null && (c.transform.parent.name.StartsWith("Tree") || c.transform.parent.name.StartsWith("Pine")));

        /// <summary>
        /// The plant or tree the aim ray points at, within range (forgiving by about 1 degree, so far
        /// plants can be hit), not hidden behind the ground, rocks or walls. The anchor is the middle of
        /// it (a tree's crown). Returns false if there is none: vines only hook to plants and trees.
        /// </summary>
        public static bool FindTarget(Vector3 origin, Vector3 dir, float range, out Vector3 anchor)
        {
            anchor = origin;
            dir.Normalize();
            var candidates = new List<(float t, Vector3 c)>();
            foreach (var r in AllPlantRenderers())
            {
                Bounds b = r.bounds;
                Vector3 c = b.center;
                float t = Vector3.Dot(c - origin, dir);
                if (t <= 0.5f || t > range) continue;
                float off = Vector3.Distance(c, origin + dir * t);
                float allow = b.extents.magnitude + t * 0.018f;
                if (off <= allow) candidates.Add((t, c));
            }
            candidates.Sort((a, b) => a.t.CompareTo(b.t));
            int tested = 0;
            foreach (var (t, c) in candidates)
            {
                if (++tested > 24) break;
                if (Visible(origin, c)) { anchor = c; return true; }
            }
            return false;
        }

        /// <summary>Nothing solid but plants between the two points.</summary>
        static bool Visible(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            foreach (var h in Physics.RaycastAll(from, d / len, Mathf.Max(0f, len - 1f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<MagicLocomotion>() != null) continue;
                if (IsPlantCollider(h.collider)) continue;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Every plant and tree within the radius of a point (horizontally), each made growable: whole
        /// trees and mushrooms grow as one, flowers, grass and bush parts on their own.
        /// </summary>
        public static List<GrowingPlant> PlantsNear(Vector3 centre, float radius)
        {
            var result = new List<GrowingPlant>();
            var seen = new HashSet<Transform>();
            float r2 = radius * radius;
            foreach (var r in AllPlantRenderers())
            {
                Vector3 c = r.bounds.center;
                float dx = c.x - centre.x, dz = c.z - centre.z;
                if (dx * dx + dz * dz > r2 || Mathf.Abs(c.y - centre.y) > radius * 3f) continue;
                Transform unit = r.transform;
                var grown = r.GetComponentInParent<GrowingPlant>();
                if (grown != null) unit = grown.transform;
                else if (unit.parent != null && (unit.parent.name.StartsWith("Tree") || unit.parent.name.StartsWith("Pine") || unit.parent.name.StartsWith("Glow Mushroom")))
                    unit = unit.parent;
                if (!seen.Add(unit)) continue;
                result.Add(GrowingPlant.On(unit.gameObject));
            }
            return result;
        }

        // ---------------------------------------------------------------- density

        /// <summary>
        /// How much plant life is around a point, 0 (bare) to 1 (lush): the meadow's own plants and trees
        /// plus everything grown by Nature, each weighted by its size, per square metre.
        /// </summary>
        public static float Density(Vector3 p)
        {
            float r2 = DensityRadius * DensityRadius, sum = 0f;
            foreach (var r in MeteorCrater.Scenery())
            {
                if (r == null || !r.enabled || r.name == "Rock") continue;
                sum += Weight(r.bounds, p, r2);
            }
            foreach (var g in all)
            {
                if (g == null) continue;
                foreach (var r in g.Renderers) if (r != null) sum += Weight(r.bounds, p, r2);
            }
            float cover = sum / (Mathf.PI * r2);
            return Mathf.InverseLerp(SparseDensity, LushDensity, cover);
        }

        static float Weight(Bounds b, Vector3 p, float r2)
        {
            Vector3 c = b.center;
            float dx = c.x - p.x, dz = c.z - p.z;
            if (dx * dx + dz * dz > r2 || Mathf.Abs(c.y - p.y) > 12f) return 0f;
            return Mathf.Clamp(Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)), 0.2f, 4f);
        }
    }

    /// <summary>
    /// A plant that grows smoothly to a target size: one grown by Nature (sprouting from nothing), or one
    /// of the meadow's own plants made bigger by a hooked vine. Its shape (the proportions of its
    /// original scale) is kept; only the size changes.
    /// </summary>
    public class GrowingPlant : MonoBehaviour
    {
        public float BaseScale = 1f;
        public float Target = 1f;
        /// <summary>Current size (multiplies <see cref="Shape"/>).</summary>
        public float Current = 1f;
        /// <summary>Local scale at size 1.</summary>
        public Vector3 Shape = Vector3.one;
        /// <summary>Size when a vine hooked into its area (the 4x-per-second growth starts from here).</summary>
        [System.NonSerialized] public float HookBase;
        /// <summary>How quickly plants catch up with their target size (lower = slower growth).</summary>
        public static float GrowRate = 1.2f; // (was 2.5: plants now rise about half as fast)
        Renderer[] renderers;

        public Renderer[] Renderers => renderers ??= GetComponentsInChildren<Renderer>();

        /// <summary>Makes an existing object growable from its current size.</summary>
        public static GrowingPlant On(GameObject go)
        {
            var g = go.GetComponent<GrowingPlant>();
            if (g != null) return g;
            g = go.AddComponent<GrowingPlant>();
            g.Shape = go.transform.localScale;
            g.BaseScale = g.Current = g.Target = 1f;
            return g;
        }

        void Update()
        {
            if (Mathf.Abs(Current - Target) < 0.002f) return;
            Current = Mathf.MoveTowards(Current, Target, Mathf.Max(0.4f, Mathf.Abs(Target - Current) * GrowRate) * Time.deltaTime);
            transform.localScale = Shape * Current;
        }
    }
}
