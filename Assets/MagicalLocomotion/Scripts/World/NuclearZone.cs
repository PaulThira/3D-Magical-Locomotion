using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Light's nuclear light: a circle of the world turned to pure mirror chrome. The ground is covered by
    /// a chrome skin that follows the terrain, and every tree, plant and rock in the circle turns chrome.
    /// The chrome sweeps out from the centre in a moment, lasts <see cref="LifeSeconds"/> (the same
    /// 3 minutes the land takes to heal from a crater) and then recedes.
    /// From inside it, Light can teleport you to its edge in any direction (see RadiantBeam).
    /// </summary>
    public class NuclearZone : MonoBehaviour
    {
        public static float LifeSeconds = 180f;
        public static int MaxZones = 4;
        const float SpreadSeconds = 0.7f;
        const float RecedeSeconds = 2.5f;
        const int Rings = 36, Segments = 96;

        public static readonly List<NuclearZone> All = new List<NuclearZone>();
        static Material skinMaterial;

        public Vector3 Centre { get; private set; }
        public float Radius { get; private set; }

        Mesh mesh;
        int[] trianglesByRing;          // triangles ordered from the centre out
        readonly List<(Renderer r, float d)> chromed = new List<(Renderer, float)>();
        int chromedCount;
        float age;
        LineRenderer shock;

        public static NuclearZone Create(Vector3 groundCentre, float radius)
        {
            var go = new GameObject("Nuclear Light Zone");
            var z = go.AddComponent<NuclearZone>();
            z.Centre = groundCentre;
            z.Radius = radius;
            z.Build();
            All.Add(z);
            while (All.Count > MaxZones) All[0].Remove();
            return z;
        }

        /// <summary>True if the point is inside the zone (on the ground circle, any height).</summary>
        public bool Contains(Vector3 p)
        {
            float dx = p.x - Centre.x, dz = p.z - Centre.z;
            return dx * dx + dz * dz <= Radius * Radius;
        }

        /// <summary>The point on the ground at the zone's edge in a direction, a little inside it.</summary>
        public Vector3 EdgeToward(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f) direction = Vector3.forward;
            Vector3 p = Centre + direction.normalized * Mathf.Max(0.5f, Radius - 1.2f);
            p.y = GroundY(p, Centre.y);
            return p;
        }

        /// <summary>The newest zone that contains the point, or null.</summary>
        public static NuclearZone At(Vector3 p)
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i] != null && All[i].age < LifeSeconds && All[i].Contains(p)) return All[i];
            return null;
        }

        void Build()
        {
            // The ground skin: rings around the centre, each vertex set onto the ground.
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            for (int ring = 0; ring <= Rings; ring++)
            for (int s = 0; s <= Segments; s++)
            {
                float f = ring / (float)Rings;
                float a = s / (float)Segments * Mathf.PI * 2f;
                Vector3 p = Centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Radius * f);
                p.y = GroundY(p, Centre.y) + 0.04f;
                verts.Add(p - Centre);
                normals.Add(Vector3.up);
            }
            var tris = new List<int>();
            for (int ring = 0; ring < Rings; ring++)
            for (int s = 0; s < Segments; s++)
            {
                int a = ring * (Segments + 1) + s, b = a + Segments + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
            trianglesByRing = tris.ToArray();
            mesh = new Mesh { name = "ML_NuclearChrome" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(new int[0], 0);
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(Radius * 2f, 400f, Radius * 2f));
            transform.position = Centre;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = SkinMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Normals from the real shape once (the reveal only changes which triangles show).
            var full = new Mesh();
            full.SetVertices(verts);
            full.SetTriangles(trianglesByRing, 0);
            full.RecalculateNormals();
            mesh.SetNormals(full.normals);
            Destroy(full);

            // Everything of the meadow standing in the circle turns chrome, nearest first.
            foreach (var r in MeteorCrater.Scenery())
            {
                if (r == null) continue;
                Vector3 c = r.bounds.center;
                float d = new Vector2(c.x - Centre.x, c.z - Centre.z).magnitude;
                if (d <= Radius) chromed.Add((r, d));
            }
            chromed.Sort((x, y) => x.d.CompareTo(y.d));

            // A ring of light racing out to the edge.
            shock = MagicBuild.Line("Nuclear Shockwave", transform, MagicMaterials.Additive(), 0.6f, Color.white, worldSpace: true);
            shock.loop = true;
        }

        static Material SkinMaterial
        {
            get
            {
                if (skinMaterial != null) return skinMaterial;
                skinMaterial = MagicMaterials.Lit(new Color(0.9f, 0.92f, 0.95f), 0.97f);
                skinMaterial.name = "ML_PureChrome";
                if (skinMaterial.HasProperty("_Metallic")) skinMaterial.SetFloat("_Metallic", 1f);
                if (skinMaterial.HasProperty("_EnvironmentReflections")) skinMaterial.SetFloat("_EnvironmentReflections", 1f);
                return skinMaterial;
            }
        }

        static float GroundY(Vector3 p, float fallback)
        {
            var t = Terrain.activeTerrain;
            if (t != null)
            {
                Vector3 o = t.transform.position, s = t.terrainData.size;
                if (p.x >= o.x && p.x <= o.x + s.x && p.z >= o.z && p.z <= o.z + s.z) return t.SampleHeight(p) + o.y;
            }
            if (Physics.Raycast(new Vector3(p.x, fallback + 200f, p.z), Vector3.down, out RaycastHit hit, 600f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return fallback;
        }

        void Update()
        {
            age += Time.deltaTime;
            float reach;
            if (age < SpreadSeconds) reach = MagicBuild.Smooth01(age / SpreadSeconds);
            else if (age < LifeSeconds) reach = 1f;
            else reach = 1f - Mathf.Clamp01((age - LifeSeconds) / RecedeSeconds);

            ShowRings(reach);
            ChromeUpTo(reach * Radius);

            // The shockwave ring while it spreads.
            float wave = Mathf.Clamp01(age / (SpreadSeconds * 1.3f));
            if (wave < 1f)
            {
                shock.enabled = true;
                var pts = new Vector3[48];
                for (int i = 0; i < pts.Length; i++)
                {
                    float a = i / (float)pts.Length * Mathf.PI * 2f;
                    Vector3 p = Centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Radius * wave);
                    p.y = GroundY(p, Centre.y) + 0.6f;
                    pts[i] = p;
                }
                MagicBuild.SetPoints(shock, pts);
                shock.widthMultiplier = Mathf.Lerp(1.5f, 0.2f, wave) * Mathf.Max(1f, Radius / 30f);
                MagicMaterials.SetColor(shock.sharedMaterial, new Color(1f, 1f, 1f, 1f - wave));
            }
            else if (shock.enabled) shock.enabled = false;

            if (age >= LifeSeconds + RecedeSeconds) Remove();
        }

        int shownRings = -1;

        void ShowRings(float reach)
        {
            int rings = Mathf.Clamp(Mathf.CeilToInt(reach * Rings), 0, Rings);
            if (rings == shownRings) return;
            shownRings = rings;
            int count = rings * Segments * 6;
            var sub = new int[count];
            System.Array.Copy(trianglesByRing, sub, count);
            mesh.SetTriangles(sub, 0, false);
        }

        void ChromeUpTo(float distance)
        {
            // Spreading: hold more; receding: release from the edge inwards.
            while (chromedCount < chromed.Count && chromed[chromedCount].d <= distance)
                ChromeGarden.Hold(chromed[chromedCount++].r);
            while (chromedCount > 0 && chromed[chromedCount - 1].d > distance)
                ChromeGarden.Release(chromed[--chromedCount].r);
        }

        void Remove()
        {
            All.Remove(this);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            All.Remove(this);
            while (chromedCount > 0) ChromeGarden.Release(chromed[--chromedCount].r);
            if (mesh != null) Destroy(mesh);
            if (shock != null && shock.sharedMaterial != null) Destroy(shock.sharedMaterial);
        }
    }
}
