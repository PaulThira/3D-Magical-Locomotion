using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The Earth pillar: a tall, tapering column of ochre rock that bursts out of the ground.
    /// Hand-painted look: a wide, flared foot, deep vertical ridges and cracks, slightly leaning,
    /// with a jagged, broken-off top. Flat shaded so every facet reads as a painted stroke.
    ///
    /// The mesh is generated in code (no model file needed). It is one unit tall (y = 0 is ground
    /// level, about 0.2 of it continues below ground, the top is near y = 1) and about one unit wide
    /// at the foot, so it is scaled to (diameter, height, diameter). Three sub-meshes:
    /// 0 = rock faces, 1 = dark cracks, 2 = broken top.
    /// </summary>
    public static class RockPillar
    {
        public const int VariantCount = 4;

        public static readonly Color RockColor = new Color32(0xC8, 0x90, 0x3F, 0xFF);
        public static readonly Color CrackColor = new Color32(0x7B, 0x4F, 0x24, 0xFF);
        public static readonly Color TopColor = new Color32(0xE6, 0xC0, 0x7C, 0xFF);

        static Mesh[] variants;
        static Material[] materials;

        /// <summary>One of <see cref="VariantCount"/> cached shapes (any index works, it wraps).</summary>
        public static Mesh GetMesh(int variant)
        {
            if (variants == null) variants = new Mesh[VariantCount];
            int i = ((variant % VariantCount) + VariantCount) % VariantCount;
            if (variants[i] == null) variants[i] = BuildMesh(1000 + i * 7919);
            return variants[i];
        }

        /// <summary>Shared materials for the three sub-meshes (rock, crack, top).</summary>
        public static Material[] Materials
        {
            get
            {
                if (materials == null || materials[0] == null)
                    materials = new[]
                    {
                        MagicMaterials.LitShared(RockColor, 0.05f),
                        MagicMaterials.LitShared(CrackColor, 0.02f),
                        MagicMaterials.LitShared(TopColor, 0.05f),
                    };
                return materials;
            }
        }

        /// <summary>Creates a pillar GameObject with its base at <paramref name="parent"/>'s origin.</summary>
        public static GameObject Create(Transform parent, float height, float diameter, int variant, Material[] mats = null)
        {
            var go = new GameObject("Rock Pillar");
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(diameter, height, diameter);
            go.AddComponent<MeshFilter>().sharedMesh = GetMesh(variant);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats ?? Materials;
            return go;
        }

        // ------------------------------------------------------------------ mesh

        /// <summary>Builds one pillar shape. Same seed, same shape.</summary>
        public static Mesh BuildMesh(int seed)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            int ridges = 7 + rng.Next(3);                 // 7..9 big ridges around the column
            int columns = ridges * 2;                     // each ridge = outer edge + inner groove
            float[] levels = { -0.2f, 0f, 0.12f, 0.38f, 0.62f, 0.84f };
            int rings = levels.Length + 1;                // + the broken top ring

            // Per-column shape: angle, how deep the groove is, and whether it is a dark crack.
            var angle = new float[columns];
            var depth = new float[columns];
            var crack = new bool[columns];
            float step = Mathf.PI * 2f / columns;
            float start = R(0f, Mathf.PI * 2f);
            for (int c = 0; c < columns; c++)
            {
                angle[c] = start + c * step + R(-0.22f, 0.22f) * step;
                bool groove = (c & 1) == 1;
                depth[c] = groove ? R(0.68f, 0.86f) : R(0.95f, 1.08f);
                crack[c] = rng.NextDouble() < 0.28;
            }

            Vector2 lean = new Vector2(R(-0.06f, 0.06f), R(-0.06f, 0.06f));
            var ring = new Vector3[rings, columns];
            for (int k = 0; k < rings; k++)
            {
                bool top = k == rings - 1;
                float y = top ? 0f : levels[k];
                for (int c = 0; c < columns; c++)
                {
                    float h = top ? (((c & 1) == 0) ? R(0.9f, 1.02f) : R(0.8f, 0.92f)) : y;
                    float t = Mathf.Clamp01(h);
                    // Taper toward the top, flare out at the foot.
                    float radius = 0.5f * Mathf.Lerp(1f, 0.6f, t);
                    if (h <= 0.001f) radius *= Mathf.Lerp(1.28f, 1.12f, (h + 0.2f) / 0.2f);
                    else if (h < 0.15f) radius *= Mathf.Lerp(1.12f, 1f, h / 0.15f);
                    radius *= depth[c] * R(0.94f, 1.06f);
                    float a = angle[c] + R(-0.04f, 0.04f);
                    ring[k, c] = new Vector3(Mathf.Cos(a) * radius + lean.x * t, h, Mathf.Sin(a) * radius + lean.y * t);
                }
            }

            var verts = new List<Vector3>();
            var subs = new[] { new List<int>(), new List<int>(), new List<int>() };

            void Tri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                // Unity front faces: cross(b - a, c - a) points to the viewer.
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) { var tmp = b; b = c; c = tmp; }
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                subs[sub].Add(i); subs[sub].Add(i + 1); subs[sub].Add(i + 2);
            }

            Vector3 Axis(float y) => new Vector3(lean.x * Mathf.Clamp01(y), y, lean.y * Mathf.Clamp01(y));

            // Sides: one quad per column per level, flat shaded.
            for (int k = 0; k < rings - 1; k++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int n = (c + 1) % columns;
                    Vector3 a = ring[k, c], b = ring[k, n], d = ring[k + 1, c], e = ring[k + 1, n];
                    Vector3 mid = (a + b + d + e) * 0.25f;
                    Vector3 outward = mid - Axis(mid.y);
                    outward.y = 0f;
                    // Cracks run the full height of a column; a few random dark chips higher up.
                    int sub = crack[c] || (k > 1 && rng.NextDouble() < 0.06) ? 1 : 0;
                    Tri(sub, a, b, e, outward);
                    Tri(sub, a, e, d, outward);
                }
            }

            // Broken top: a lumpy fan around a sunken, off-centre middle -> jagged crown.
            int topRing = rings - 1;
            Vector3 centre = Vector3.zero;
            for (int c = 0; c < columns; c++) centre += ring[topRing, c];
            centre /= columns;
            centre += new Vector3(R(-0.05f, 0.05f), R(-0.08f, -0.02f), R(-0.05f, 0.05f));
            for (int c = 0; c < columns; c++)
            {
                int n = (c + 1) % columns;
                Tri(2, ring[topRing, c], ring[topRing, n], centre, Vector3.up);
            }

            var mesh = new Mesh { name = "Rock Pillar " + seed };
            mesh.SetVertices(verts);
            mesh.subMeshCount = 3;
            for (int s = 0; s < 3; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
