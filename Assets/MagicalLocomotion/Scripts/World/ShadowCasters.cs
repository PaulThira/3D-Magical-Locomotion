using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The objects in the world that cast a shadow you can step into as Darkness (trees, rocks,
    /// bushes, pillars, ruins ...), and where their shadows lie for the current sun.
    ///
    /// Found once, the first time they are needed: every mesh that casts shadows, grouped into whole
    /// objects (a tree's trunk and crowns are one tree; bush spheres next to each other are one bush).
    /// Anything too low (flowers, grass), too big (islands, the terrain) or part of the player is left out.
    /// </summary>
    public static class ShadowCasters
    {
        /// <summary>Objects lower than this (m) cast no usable shadow.</summary>
        public static float MinHeight = 0.9f;
        /// <summary>Objects wider than this (m) are scenery (islands, walls of the world), not casters.</summary>
        public static float MaxWidth = 14f;
        /// <summary>Longest shadow (m), for a sun near the horizon.</summary>
        public static float MaxShadowLength = 22f;

        public class Caster
        {
            public int Id;
            public Bounds Bounds;
            public Transform Root;          // destroyed (e.g. smashed by Earth) = gone
            public Vector3 Base => new Vector3(Bounds.center.x, Bounds.min.y, Bounds.center.z);
            public float Height => Bounds.size.y;
            public float Radius => Mathf.Max(Bounds.extents.x, Bounds.extents.z);
            public bool Alive => Root != null;
        }

        static List<Caster> casters;
        static readonly Dictionary<long, List<Caster>> grid = new Dictionary<long, List<Caster>>();
        const float Cell = 20f;

        /// <summary>Forgets the casters (call after the world changed a lot).</summary>
        public static void Refresh() => casters = null;

        static void EnsureFound()
        {
            if (casters != null) return;
            casters = new List<Caster>();
            grid.Clear();

            var player = Object.FindFirstObjectByType<MagicLocomotion>();
            var boundsOf = new Dictionary<Transform, Bounds>();
            var renderers = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) renderers.Add(r);
            foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) renderers.Add(r);

            // Bounds of every object, built up from its meshes.
            var usable = new List<Renderer>();
            foreach (var r in renderers)
            {
                if (!r.enabled || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) continue;
                if (player != null && r.transform.IsChildOf(player.transform)) continue;
                if (r.gameObject.layer == 2) continue; // Ignore Raycast: the rig and its parts
                if (r.GetComponentInParent<MagicWheel>() != null || r.GetComponentInParent<MagicStaff>() != null
                    || r.GetComponentInParent<MagicFX>() != null || r.GetComponentInParent<ElementHud>() != null
                    || r.GetComponentInParent<SunCycle>() != null) continue; // things that move with the player
                usable.Add(r);
                for (Transform t = r.transform; t != null; t = t.parent)
                {
                    if (boundsOf.TryGetValue(t, out Bounds b)) { b.Encapsulate(r.bounds); boundsOf[t] = b; }
                    else boundsOf[t] = r.bounds;
                }
            }

            // Each mesh belongs to the largest object above it that is still a single thing.
            var roots = new HashSet<Transform>();
            foreach (var r in usable)
            {
                Transform best = null;
                for (Transform t = r.transform; t != null; t = t.parent)
                {
                    Bounds b = boundsOf[t];
                    if (Mathf.Max(b.size.x, b.size.z) > MaxWidth) break;
                    best = t;
                }
                if (best != null) roots.Add(best);
            }

            // Merge pieces standing right next to each other (bush spheres, rock clusters).
            var pending = new List<Caster>();
            foreach (var root in roots) pending.Add(new Caster { Root = root, Bounds = boundsOf[root] });
            pending.Sort((a, b) => b.Bounds.size.y.CompareTo(a.Bounds.size.y)); // tallest first absorb the rest
            var merged = new List<Caster>();
            var mergeGrid = new Dictionary<long, List<Caster>>();
            foreach (var c in pending)
            {
                Caster into = null;
                Vector3 p = c.Bounds.center;
                foreach (var other in Nearby(mergeGrid, p))
                {
                    Vector2 d = new Vector2(other.Bounds.center.x - p.x, other.Bounds.center.z - p.z);
                    if (d.magnitude < 1.2f + 0.5f * Mathf.Min(other.Radius, c.Radius)) { into = other; break; }
                }
                if (into != null)
                {
                    Bounds b = into.Bounds; b.Encapsulate(c.Bounds);
                    if (Mathf.Max(b.size.x, b.size.z) <= MaxWidth) { into.Bounds = b; continue; }
                }
                merged.Add(c);
                AddToGrid(mergeGrid, c);
            }

            foreach (var c in merged)
            {
                if (c.Height < MinHeight) continue;
                c.Id = casters.Count;
                casters.Add(c);
                AddToGrid(grid, c);
            }
        }

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        static void AddToGrid(Dictionary<long, List<Caster>> g, Caster c)
        {
            long k = Key(Mathf.FloorToInt(c.Bounds.center.x / Cell), Mathf.FloorToInt(c.Bounds.center.z / Cell));
            if (!g.TryGetValue(k, out var list)) g[k] = list = new List<Caster>();
            list.Add(c);
        }

        static IEnumerable<Caster> Nearby(Dictionary<long, List<Caster>> g, Vector3 p, int ring = 1)
        {
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            for (int x = cx - ring; x <= cx + ring; x++)
            for (int z = cz - ring; z <= cz + ring; z++)
                if (g.TryGetValue(Key(x, z), out var list))
                    foreach (var c in list) yield return c;
        }

        // ---------------------------------------------------------------- shadows

        /// <summary>Horizontal direction shadows point in (away from the sun), normalised.</summary>
        public static Vector3 ShadowDirection()
        {
            Vector3 s = SunCycle.SunDirection;
            Vector3 d = new Vector3(-s.x, 0f, -s.z);
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }

        /// <summary>Length of the shadow of something this tall (m) for the current sun.</summary>
        public static float ShadowLength(float height)
        {
            float el = Mathf.Max(3f, SunCycle.Elevation) * Mathf.Deg2Rad;
            return Mathf.Min(height / Mathf.Tan(el), MaxShadowLength);
        }

        /// <summary>The middle of a caster's shadow, on the ground.</summary>
        public static Vector3 ShadowSpot(Caster c)
        {
            float along = Mathf.Max(c.Radius + 0.7f, ShadowLength(c.Height) * 0.5f);
            Vector3 p = c.Base + ShadowDirection() * along;
            p.y = GroundY(p, c.Base.y);
            return p;
        }

        /// <summary>The middle of the shadow of someone this tall standing at feet.</summary>
        public static Vector3 OwnShadowSpot(Vector3 feet, float height)
        {
            Vector3 p = feet + ShadowDirection() * Mathf.Max(0.5f, ShadowLength(height) * 0.5f);
            p.y = GroundY(p, feet.y);
            return p;
        }

        /// <summary>
        /// Where the shadow of a point in the air falls: along the sunlight onto the ground below it
        /// (as far as <see cref="MaxShadowLength"/>). <paramref name="groundRef"/> = a nearby ground height.
        /// </summary>
        public static Vector3 ProjectToGround(Vector3 p, float groundRef)
        {
            float g = GroundY(p, groundRef);
            float h = Mathf.Max(0f, p.y - g);
            Vector3 q = p + ShadowDirection() * ShadowLength(h);
            q.y = GroundY(q, g);
            return q;
        }

        /// <summary>How much a round thing's shadow is stretched along the shadow direction (1 at noon overhead).</summary>
        public static float Stretch()
        {
            float el = Mathf.Max(3f, SunCycle.Elevation) * Mathf.Deg2Rad;
            return Mathf.Min(1f / Mathf.Sin(el), 5f);
        }

        /// <summary>Ground height under p (terrain or colliders), near the reference height.</summary>
        public static float GroundY(Vector3 p, float near)
        {
            var t = Terrain.activeTerrain;
            if (t != null)
            {
                Vector3 o = t.transform.position, s = t.terrainData.size;
                if (p.x >= o.x && p.x <= o.x + s.x && p.z >= o.z && p.z <= o.z + s.z)
                    return t.SampleHeight(p) + o.y;
            }
            if (Physics.Raycast(new Vector3(p.x, near + 2f, p.z), Vector3.down, out RaycastHit hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return near;
        }

        /// <summary>
        /// The <paramref name="count"/> casters whose shadows are closest to <paramref name="from"/>, within
        /// <paramref name="maxDistance"/> metres, leaving out <paramref name="except"/>. Closest first.
        /// </summary>
        public static List<Caster> Nearest(Vector3 from, int count, float maxDistance, Caster except, List<Caster> result)
        {
            EnsureFound();
            result.Clear();
            int ring = Mathf.CeilToInt((maxDistance + MaxShadowLength) / Cell);
            var dist = new List<float>();
            foreach (var c in Nearby(grid, from, ring))
            {
                if (c == except || !c.Alive) continue;
                Vector3 spot = ShadowSpot(c);
                float d = new Vector2(spot.x - from.x, spot.z - from.z).magnitude;
                if (d > maxDistance || d < 1.2f) continue;
                int i = dist.Count;
                while (i > 0 && dist[i - 1] > d) i--;
                if (i >= count) continue;
                dist.Insert(i, d);
                result.Insert(i, c);
                if (result.Count > count) { result.RemoveAt(count); dist.RemoveAt(count); }
            }
            return result;
        }
    }
}
