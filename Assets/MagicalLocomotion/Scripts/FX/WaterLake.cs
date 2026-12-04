using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// A lake made by the Water element when the wave and the river form are used together (see
    /// <see cref="TidalGlide"/>). It stays in the world. With Water selected, step (or glide, or ride a wave)
    /// into it and you come out on the opposite shore, straight across from where you went in, still
    /// moving the same way.
    ///
    /// Look: a round pool of the same painted water as the rivers, foamy at the shore and deep teal in
    /// the middle, slowly swirling like a whirlpool, with droplets rising from the centre.
    /// </summary>
    public class WaterLake : MonoBehaviour
    {
        /// <summary>Most lakes in the world; when there are more, the oldest dries up.</summary>
        public static int MaxLakes = 8;
        /// <summary>You come out this far (m) beyond the opposite shore.</summary>
        public static float ExitMargin = 1.5f;
        /// <summary>How fast the water swirls round (turns per second, visual only).</summary>
        public static float SwirlSpeed = 0.04f;

        /// <summary>Every lake in the world, oldest first.</summary>
        public static readonly List<WaterLake> All = new List<WaterLake>();

        const int Rings = 14, Segments = 72;
        const float SurfaceLift = 0.08f;
        const float FillSeconds = 0.8f, DrySeconds = 3f;

        Mesh mesh;
        Material material;
        MagicFX fx;
        ElementInfo info;
        float alpha;
        bool drying;
        float sprayTimer;
        float seed;

        /// <summary>Centre of the lake, on the ground.</summary>
        public Vector3 Centre { get; private set; }
        public float Radius { get; private set; }
        public bool IsUsable => !drying && alpha > 0.5f;

        public static WaterLake Create(MagicFX fx, Vector3 centre, float radius)
        {
            var go = new GameObject("Water Lake");
            var lake = go.AddComponent<WaterLake>();
            lake.fx = fx;
            lake.info = ElementDatabase.Get(MagicElement.Water);
            lake.Centre = centre;
            lake.Radius = radius;
            lake.Build();
            All.Add(lake);

            int alive = 0;
            foreach (var l in All) if (!l.drying) alive++;
            for (int i = 0; alive > MaxLakes && i < All.Count; i++)
                if (!All[i].drying && All[i] != lake) { All[i].drying = true; alive--; }
            return lake;
        }

        void Build()
        {
            seed = Random.Range(0f, 1f);
            transform.position = Centre;
            mesh = new Mesh { name = "ML_WaterLake" };
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            material = MagicMaterials.Alpha(WaterRiver.RiverTexture);
            material.renderQueue -= 25; // under rivers, waves and particles
            mr.sharedMaterial = material;
            MagicBuild.NoShadows(gameObject);

            // Polar grid: u goes round (a whole number of tiles, so it joins up), v from the shore
            // (0 = foam) to the middle (0.5 = deep water), matching the river texture.
            int tiles = Mathf.Max(2, Mathf.RoundToInt(2f * Mathf.PI * Radius / 6f));
            int cols1 = Segments + 1;
            var verts = new Vector3[(Rings + 1) * cols1];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            for (int r = 0; r <= Rings; r++)
            {
                float f = r / (float)Rings;            // 0 middle .. 1 shore
                float rad = Radius * f;
                for (int s = 0; s <= Segments; s++)
                {
                    float a = s / (float)Segments * Mathf.PI * 2f;
                    Vector3 local = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                    Vector3 world = Centre + local;
                    local.y = GroundNear(world, Centre.y) - Centre.y + SurfaceLift;
                    int i = r * cols1 + s;
                    verts[i] = local;
                    uvs[i] = new Vector2(s / (float)Segments * tiles, 0.5f - 0.5f * f);
                    float al = r == Rings ? 0f : r == Rings - 1 ? 0.85f : 0.93f;
                    float w = r == Rings - 1 ? 1.35f : 1f;
                    cols[i] = new Color(w, w, w, al);
                }
            }
            var tris = new int[Rings * Segments * 6];
            int t = 0;
            for (int r = 0; r < Rings; r++)
            for (int s = 0; s < Segments; s++)
            {
                int a = r * cols1 + s, b = a + 1, d = a + cols1, e = d + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = d;
                tris[t++] = b; tris[t++] = e; tris[t++] = d;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        static float GroundNear(Vector3 p, float centreY)
        {
            if (Physics.Raycast(new Vector3(p.x, centreY + 2f, p.z), Vector3.down, out RaycastHit hit, 6f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return Mathf.Clamp(hit.point.y, centreY - 2f, centreY + 1f);
            return centreY;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            alpha = Mathf.MoveTowards(alpha, drying ? 0f : 1f, dt / (drying ? DrySeconds : FillSeconds));
            if (drying && alpha <= 0f) { Remove(); return; }

            // Fills up from the middle, then swirls slowly.
            float fill = MagicBuild.Smooth01(Mathf.Clamp01(alpha * 1.2f));
            transform.localScale = new Vector3(Mathf.Max(0.01f, fill), 1f, Mathf.Max(0.01f, fill));
            MagicMaterials.SetColor(material, new Color(1f, 1f, 1f, alpha));
            material.SetTextureOffset("_BaseMap", new Vector2(Time.time * SwirlSpeed * Mathf.Max(2, Mathf.RoundToInt(2f * Mathf.PI * Radius / 6f)) + seed, 0f));

            sprayTimer -= dt;
            if (fx != null && !drying && sprayTimer <= 0f)
            {
                sprayTimer = 0.08f;
                var cam = Camera.main;
                if (cam != null && (cam.transform.position - Centre).sqrMagnitude < (Radius + 40f) * (Radius + 40f))
                {
                    // Droplets spiralling up from the middle, ripples at the shore.
                    float a = Time.time * 2.5f;
                    Vector3 swirl = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Radius * 0.15f);
                    fx.Burst(Centre + swirl + Vector3.up * 0.2f, info, 3, 1.5f, false, 0.1f);
                    Vector2 rim = Random.insideUnitCircle.normalized * Radius * 0.92f;
                    fx.Burst(Centre + new Vector3(rim.x, 0.15f, rim.y), info, 2, 1f, true, 0.08f);
                }
            }
        }

        void Remove()
        {
            All.Remove(this);
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
            Destroy(gameObject);
        }

        /// <summary>True if the feet are in this lake (inside its shore, near its surface).</summary>
        public bool Contains(Vector3 feet)
        {
            Vector3 d = feet - Centre;
            float above = d.y;
            d.y = 0f;
            return d.sqrMagnitude < (Radius - 0.3f) * (Radius - 0.3f) && above > -2f && above < 3f;
        }

        /// <summary>The usable lake the feet are in, or null.</summary>
        public static WaterLake Find(Vector3 feet)
        {
            foreach (var l in All)
                if (l.IsUsable && l.Contains(feet)) return l;
            return null;
        }

        /// <summary>
        /// Where you come out when you go in at <paramref name="feet"/>: on the opposite shore, straight
        /// across through the middle (the ground there, or the lake's height if there is none).
        /// <paramref name="fallbackDir"/> is used when you are right in the middle.
        /// </summary>
        public Vector3 OppositeShore(Vector3 feet, Vector3 fallbackDir)
        {
            Vector3 d = feet - Centre;
            d.y = 0f;
            if (d.sqrMagnitude < 0.25f) d = -fallbackDir;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) d = Vector3.back;
            d.Normalize();
            Vector3 exit = Centre - d * (Radius + ExitMargin);
            if (Physics.Raycast(exit + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                exit.y = hit.point.y;
            else
                exit.y = Centre.y;
            return exit + Vector3.up * 0.05f;
        }
    }
}
