using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Light's chrome meadow: while Light is the active element, every tree, bush, flower, grass clump
    /// and mushroom of the meadow turns to polished chrome (tinted with its own colour), and Light's
    /// prism dash bounces off them like a mirror (see <see cref="Intersect"/>).
    /// Switching to another element gives them their own materials back.
    /// </summary>
    public static class ChromeGarden
    {
        /// <summary>How much of a plant's own colour stays in its chrome (0 = pure silver).</summary>
        public static float Tint = 0.45f;

        static readonly List<Renderer> plants = new List<Renderer>();
        static readonly HashSet<GameObject> plantObjects = new HashSet<GameObject>();
        static readonly Dictionary<Renderer, (Material[] original, int count)> held = new Dictionary<Renderer, (Material[], int)>();
        static readonly Dictionary<Material, Material> chromeOf = new Dictionary<Material, Material>();
        static Vector3[] centres, extents;
        static Transform root;
        static bool applied;

        public static bool IsChrome => applied;

        /// <summary>The plants (trees, bushes, flowers, grass, mushrooms) of the meadow in the scene.</summary>
        static void Gather()
        {
            if (root != null) return;
            plants.Clear();
            plantObjects.Clear();
            var meadow = GameObject.Find("Meadow");
            if (meadow == null) return;
            root = meadow.transform;
            foreach (Transform group in root)
            {
                if (group.name == "River And Lake" || group.name == "Ambience" || group.name == "Rocks"
                    || group.GetComponent<Terrain>() != null) continue;
                foreach (var r in group.GetComponentsInChildren<MeshRenderer>(true))
                {
                    // Boulders on the mountain are rock, not plants.
                    if (r.name == "Rock") continue;
                    plants.Add(r);
                    plantObjects.Add(r.gameObject);
                }
            }
            centres = new Vector3[plants.Count];
            extents = new Vector3[plants.Count];
            for (int i = 0; i < plants.Count; i++)
            {
                Bounds b = plants[i].bounds;
                centres[i] = b.center;
                extents[i] = Vector3.Max(b.extents * 0.9f, Vector3.one * 0.05f);
            }
        }

        /// <summary>Turns the meadow's plants to chrome.</summary>
        public static void Apply()
        {
            Gather();
            if (applied || plants.Count == 0) return;
            foreach (var r in plants) Hold(r);
            applied = true;
        }

        /// <summary>Gives the plants their own materials back (except what a nuclear zone still holds).</summary>
        public static void Restore()
        {
            if (!applied) return;
            foreach (var r in plants) Release(r);
            applied = false;
        }

        /// <summary>
        /// Makes one renderer chrome until every Hold on it is released (the Light element and each
        /// nuclear-light zone hold their own, so leaving Light does not undo a zone, and the other way round).
        /// </summary>
        public static void Hold(Renderer r)
        {
            if (r == null) return;
            if (held.TryGetValue(r, out var h)) { held[r] = (h.original, h.count + 1); return; }
            var mats = r.sharedMaterials;
            var chrome = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++) chrome[i] = Chrome(mats[i]);
            held[r] = (mats, 1);
            r.sharedMaterials = chrome;
        }

        public static void Release(Renderer r)
        {
            if (r == null || !held.TryGetValue(r, out var h)) { if (r == null) PurgeDead(); return; }
            if (h.count > 1) { held[r] = (h.original, h.count - 1); return; }
            held.Remove(r);
            r.sharedMaterials = h.original;
        }

        static void PurgeDead()
        {
            var dead = new List<Renderer>();
            foreach (var k in held.Keys) if (k == null) dead.Add(k);
            foreach (var k in dead) held.Remove(k);
        }

        /// <summary>The chrome version of a material (its own colour as a tint).</summary>
        public static Material Chrome(Material m)
        {
            if (m == null) return null;
            if (chromeOf.TryGetValue(m, out var c) && c != null) return c;
            c = new Material(m) { name = m.name + " (Chrome)" };
            Color own = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            Color tint = Color.Lerp(new Color(0.92f, 0.94f, 0.97f), own, Tint);
            tint.a = own.a;
            MagicMaterials.SetColor(c, tint);
            if (c.HasProperty("_Metallic")) c.SetFloat("_Metallic", 1f);
            if (c.HasProperty("_Smoothness")) c.SetFloat("_Smoothness", 0.93f);
            if (c.HasProperty("_EnvironmentReflections")) c.SetFloat("_EnvironmentReflections", 1f);
            if (c.HasProperty("_SpecularHighlights")) c.SetFloat("_SpecularHighlights", 1f);
            chromeOf[m] = c;
            return c;
        }

        /// <summary>True if this object is one of the chrome plants (for physics hits on tree trunks).</summary>
        public static bool IsPlant(GameObject go)
        {
            Gather();
            return go != null && plantObjects.Contains(go);
        }

        /// <summary>
        /// The nearest chrome plant hit by the ray within maxDistance (each plant as a mirror-ball
        /// ellipsoid filling its bounds). Plants torn apart by Earth are skipped, and so is
        /// <paramref name="skip"/> (the one just bounced off). Returns the plant's index, or -1.
        /// </summary>
        public static int Intersect(Vector3 origin, Vector3 dir, float maxDistance, int skip, out float distance, out Vector3 normal)
        {
            Gather();
            distance = maxDistance;
            normal = Vector3.up;
            int best = -1;
            if (centres == null) return -1;
            for (int i = 0; i < centres.Length; i++)
            {
                if (i == skip) continue;
                var r = plants[i];
                if (r == null || !r.enabled) continue;
                Vector3 e = extents[i];
                Vector3 o = Div(origin - centres[i], e), d = Div(dir, e);
                float a = Vector3.Dot(d, d), b = 2f * Vector3.Dot(o, d), c = Vector3.Dot(o, o) - 1f;
                if (c < 0f) continue;                    // starting inside it
                float disc = b * b - 4f * a * c;
                if (disc < 0f) continue;
                float t = (-b - Mathf.Sqrt(disc)) / (2f * a);
                if (t <= 0.01f || t >= distance) continue;
                distance = t;
                best = i;
            }
            if (best >= 0)
            {
                Vector3 p = origin + dir * distance - centres[best];
                Vector3 e = extents[best];
                normal = new Vector3(p.x / (e.x * e.x), p.y / (e.y * e.y), p.z / (e.z * e.z)).normalized;
            }
            return best;
        }

        /// <summary>Measures the plants again (after Nature made some of them bigger).</summary>
        public static void Invalidate()
        {
            if (centres == null) return;
            for (int i = 0; i < plants.Count && i < centres.Length; i++)
            {
                if (plants[i] == null) continue;
                Bounds b = plants[i].bounds;
                centres[i] = b.center;
                extents[i] = Vector3.Max(b.extents * 0.9f, Vector3.one * 0.05f);
            }
        }

        public static Vector3 CentreOf(int i) => centres != null && i >= 0 && i < centres.Length ? centres[i] : Vector3.zero;

        static Vector3 Div(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
    }
}
