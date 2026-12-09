using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Cottage-garden flowers for the meadow, in the spirit of a summer flower field: sunflowers,
    /// zinnias, blue ageratum (floss flower), white chamomile, marigolds, pink cosmos, purple salvia
    /// spikes, ornamental grass, plus the original daisies, tulips and lupins.
    ///
    /// Each plant is one object with one mesh (one sub-mesh per colour) built from low-poly pieces.
    /// A few variants of every species are built once and shared by all plants of that kind, so a
    /// meadow of thousands of flowers stays light (important on the Quest).
    /// </summary>
    public static class PlantKit
    {
        public enum Species { Sunflower, Zinnia, Ageratum, Chamomile, Marigold, Cosmos, Salvia, Grass, Daisy, Tulip, Lupin }

        public const int VariantsPerSpecies = 4;

        static readonly Dictionary<(Species, int), (Mesh mesh, Material[] mats)> cache = new Dictionary<(Species, int), (Mesh, Material[])>();
        static Mesh lowSphere, lowCylinder, petal;

        /// <summary>Forgets the built plants (the editor calls this before building a new meadow).</summary>
        public static void Reset()
        {
            cache.Clear();
            lowSphere = lowCylinder = petal = null;
        }

        /// <summary>Places one plant of a species on the ground at pos, turned and sized a little at random.</summary>
        public static GameObject Plant(Species s, Transform parent, Vector3 pos, System.Random rng)
        {
            int v = rng.Next(VariantsPerSpecies);
            var (mesh, mats) = Get(s, v);
            var go = new GameObject(s.ToString());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            float tilt = s == Species.Grass ? 4f : 8f;
            go.transform.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * tilt, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * tilt);
            go.transform.localScale = Vector3.one * (0.85f + (float)rng.NextDouble() * 0.3f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            // Only the tall ones cast shadows (cheaper, and small flowers barely show one).
            bool tall = s == Species.Sunflower || s == Species.Cosmos;
            r.shadowCastingMode = tall ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ---------------------------------------------------------------- building

        /// <summary>Collects low-poly pieces per material and merges them into one mesh.</summary>
        class Builder
        {
            readonly List<Material> mats = new List<Material>();
            readonly List<List<CombineInstance>> parts = new List<List<CombineInstance>>();

            public void Add(Mesh m, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
            {
                int i = mats.IndexOf(mat);
                if (i < 0) { mats.Add(mat); parts.Add(new List<CombineInstance>()); i = mats.Count - 1; }
                parts[i].Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(pos, rot, scale) });
            }

            /// <summary>A flat, pointed piece: petals, leaves, seed plumes (6 vertices).</summary>
            public void Petal(Material mat, Vector3 pos, Vector3 size, Quaternion rot)
                => Add(PetalMesh, mat, pos, rot, size);

            // Note: Quaternion's == compares by dot product, so `rot == default` is false for the
            // zero quaternion; check the components instead.
            public void Sphere(Material mat, Vector3 pos, Vector3 size, Quaternion rot = default)
                => Add(LowSphere, mat, pos, rot.x == 0f && rot.y == 0f && rot.z == 0f && rot.w == 0f ? Quaternion.identity : rot, size);

            /// <summary>A stalk from a to b.</summary>
            public void Stalk(Material mat, Vector3 a, Vector3 b, float thickness)
            {
                Vector3 d = b - a;
                if (d.sqrMagnitude < 1e-6f) return;
                Add(LowCylinder, mat, (a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d), new Vector3(thickness, d.magnitude * 0.5f, thickness));
            }

            public (Mesh, Material[]) Build(string name)
            {
                var sub = new Mesh[mats.Count];
                for (int i = 0; i < mats.Count; i++)
                {
                    sub[i] = new Mesh();
                    sub[i].CombineMeshes(parts[i].ToArray(), true, true);
                }
                var all = new CombineInstance[mats.Count];
                for (int i = 0; i < mats.Count; i++) all[i] = new CombineInstance { mesh = sub[i], transform = Matrix4x4.identity };
                var mesh = new Mesh { name = name };
                mesh.CombineMeshes(all, false, false);
                mesh.RecalculateBounds();
                foreach (var m in sub) Object.DestroyImmediate(m);
                return (mesh, mats.ToArray());
            }
        }

        static (Mesh, Material[]) Get(Species s, int variant)
        {
            if (cache.TryGetValue((s, variant), out var hit) && hit.mesh != null) return hit;
            var rng = new System.Random((int)s * 977 + variant * 131 + 7);
            var b = new Builder();
            switch (s)
            {
                case Species.Sunflower: Sunflower(b, rng); break;
                case Species.Zinnia: Zinnia(b, rng, variant); break;
                case Species.Ageratum: Ageratum(b, rng, variant); break;
                case Species.Chamomile: Chamomile(b, rng); break;
                case Species.Marigold: Marigold(b, rng, variant); break;
                case Species.Cosmos: Cosmos(b, rng, variant); break;
                case Species.Salvia: Salvia(b, rng, variant); break;
                case Species.Grass: Grass(b, rng, variant); break;
                case Species.Daisy: Daisy(b, rng, variant); break;
                case Species.Tulip: Tulip(b, rng, variant); break;
                case Species.Lupin: Lupin(b, rng, variant); break;
            }
            var built = b.Build("ML_" + s + variant);
            cache[(s, variant)] = built;
            return built;
        }

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static Material M(int hex, float smooth = 0.25f) => MagicMaterials.LitShared(ElementDatabase.Hex(hex), smooth);

        static Material Stem => M(0x5FA865, 0.15f);
        static Material Leaf => M(0x6DB86E, 0.2f);
        static Material LeafDark => M(0x4E9A5A, 0.2f);

        /// <summary>A leaf on the stem at height h, pointing out at angle a (degrees).</summary>
        static void LeafAt(Builder b, Material m, float h, float a, float size, float droop = 25f)
        {
            Quaternion rot = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(droop, 0f, 0f);
            Vector3 pos = new Vector3(0f, h, 0f) + rot * new Vector3(0f, 0f, size * 0.45f);
            b.Petal(m, pos, new Vector3(size * 0.45f, size * 0.06f, size), rot);
        }

        /// <summary>A ring of petals around centre, facing along up.</summary>
        static void PetalRing(Builder b, Material m, Vector3 centre, Quaternion face, int count, float length, float width, float lift = 0f, float cup = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                Quaternion around = face * Quaternion.Euler(0f, i * 360f / count, 0f) * Quaternion.Euler(-cup, 0f, 0f);
                Vector3 pos = centre + around * new Vector3(0f, lift, length * 0.5f);
                b.Petal(m, pos, new Vector3(width, width * 0.18f, length), around);
            }
        }

        // ---------------------------------------------------------------- species

        static void Sunflower(Builder b, System.Random r)
        {
            float h = R(r, 1.3f, 1.9f);
            Vector3 top = new Vector3(R(r, -0.06f, 0.06f), h, R(r, -0.06f, 0.06f));
            b.Stalk(Stem, Vector3.zero, top, 0.05f);
            for (int i = 0; i < 4; i++) LeafAt(b, i % 2 == 0 ? Leaf : LeafDark, h * (0.25f + i * 0.17f), i * 137f + R(r, -20f, 20f), R(r, 0.28f, 0.38f));
            // The head nods to one side, facing out and a little up.
            Quaternion face = Quaternion.Euler(R(r, 55f, 75f), R(r, 0f, 360f), 0f);
            Vector3 c = top + face * new Vector3(0f, 0.04f, 0f);
            PetalRing(b, M(0xF6C431, 0.3f), c, face, 16, 0.17f, 0.065f);
            PetalRing(b, M(0xF2B01E, 0.3f), c + face * new Vector3(0f, 0.01f, 0f), face * Quaternion.Euler(0f, 11f, 0f), 12, 0.14f, 0.06f);
            b.Sphere(M(0x5A3A1E, 0.1f), c + face * new Vector3(0f, 0.025f, 0f), new Vector3(0.2f, 0.06f, 0.2f), face);
            b.Sphere(M(0x7A5224, 0.1f), c + face * new Vector3(0f, 0.04f, 0f), new Vector3(0.12f, 0.04f, 0.12f), face);
        }

        static readonly int[] ZinniaColours = { 0xE8432E, 0xF26A2E, 0xE94F7A, 0xF29A3A };

        static void Zinnia(Builder b, System.Random r, int v)
        {
            var petal = M(ZinniaColours[v % ZinniaColours.Length], 0.3f);
            int heads = 2 + r.Next(2);
            for (int k = 0; k < heads; k++)
            {
                float h = R(r, 0.45f, 0.7f);
                Vector3 top = new Vector3(R(r, -0.12f, 0.12f), h, R(r, -0.12f, 0.12f));
                b.Stalk(Stem, new Vector3(top.x * 0.2f, 0f, top.z * 0.2f), top, 0.025f);
                Quaternion face = Quaternion.Euler(R(r, -15f, 15f), R(r, 0f, 360f), 0f);
                PetalRing(b, petal, top, face, 10, 0.07f, 0.04f);
                PetalRing(b, petal, top + Vector3.up * 0.015f, face * Quaternion.Euler(0f, 18f, 0f), 8, 0.05f, 0.035f, 0f, 20f);
                b.Sphere(M(0xF2C94C, 0.3f), top + Vector3.up * 0.03f, new Vector3(0.035f, 0.025f, 0.035f));
            }
            for (int i = 0; i < 3; i++) LeafAt(b, Leaf, R(r, 0.12f, 0.3f), i * 120f, 0.16f);
        }

        static readonly int[] AgeratumColours = { 0x7C86E0, 0x9A8BE6, 0x6F7FD8, 0xA79CEB };

        static void Ageratum(Builder b, System.Random r, int v)
        {
            // A low green mound covered in fuzzy blue-violet puffs.
            b.Sphere(LeafDark, new Vector3(0f, 0.12f, 0f), new Vector3(0.45f, 0.24f, 0.45f));
            var puff = M(AgeratumColours[v % AgeratumColours.Length], 0.1f);
            var puff2 = M(0xB7BDF2, 0.1f);
            for (int i = 0; i < 16; i++)
            {
                float a = R(r, 0f, Mathf.PI * 2f), d = Mathf.Sqrt(R(r, 0f, 1f)) * 0.2f;
                Vector3 p = new Vector3(Mathf.Cos(a) * d, 0.22f + (0.2f - d) * 0.5f + R(r, 0f, 0.05f), Mathf.Sin(a) * d);
                float s = R(r, 0.06f, 0.09f);
                b.Sphere(i % 5 == 0 ? puff2 : puff, p, new Vector3(s, s * 0.8f, s));
            }
        }

        static void Chamomile(Builder b, System.Random r)
        {
            // Many thin wiry stems with small white daisy heads: a white haze in the bed.
            var white = M(0xFAFAF4, 0.3f);
            var yellow = M(0xF5C842, 0.3f);
            b.Sphere(Leaf, new Vector3(0f, 0.08f, 0f), new Vector3(0.3f, 0.14f, 0.3f));
            for (int i = 0; i < 9; i++)
            {
                float a = R(r, 0f, 360f);
                Vector3 top = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, R(r, 0.03f, 0.18f)) + Vector3.up * R(r, 0.35f, 0.55f);
                b.Stalk(Stem, new Vector3(top.x * 0.2f, 0.05f, top.z * 0.2f), top, 0.012f);
                Quaternion face = Quaternion.Euler(R(r, -20f, 20f), a, 0f);
                PetalRing(b, white, top, face, 7, 0.035f, 0.022f);
                b.Sphere(yellow, top + Vector3.up * 0.008f, new Vector3(0.022f, 0.016f, 0.022f));
            }
        }

        static readonly int[] MarigoldColours = { 0xF7B524, 0xF59A1F, 0xF8CF3A, 0xF08A24 };

        static void Marigold(Builder b, System.Random r, int v)
        {
            var bloom = M(MarigoldColours[v % MarigoldColours.Length], 0.25f);
            var bloom2 = M(0xF9D66A, 0.25f);
            b.Sphere(LeafDark, new Vector3(0f, 0.1f, 0f), new Vector3(0.35f, 0.2f, 0.35f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f + R(r, -20f, 20f);
                Vector3 p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, i == 0 ? 0f : R(r, 0.07f, 0.14f)) + Vector3.up * R(r, 0.2f, 0.3f);
                b.Sphere(bloom, p, new Vector3(0.11f, 0.08f, 0.11f));
                b.Sphere(bloom2, p + Vector3.up * 0.03f, new Vector3(0.07f, 0.05f, 0.07f));
            }
        }

        static readonly int[] CosmosColours = { 0xF4A6C8, 0xE46FA8, 0xFAD1E3, 0xD9529A };

        static void Cosmos(Builder b, System.Random r, int v)
        {
            var petal = M(CosmosColours[v % CosmosColours.Length], 0.3f);
            for (int k = 0; k < 3; k++)
            {
                Vector3 top = new Vector3(R(r, -0.15f, 0.15f), R(r, 0.7f, 1.05f), R(r, -0.15f, 0.15f));
                b.Stalk(Stem, new Vector3(top.x * 0.15f, 0f, top.z * 0.15f), top, 0.015f);
                Quaternion face = Quaternion.Euler(R(r, 10f, 35f), R(r, 0f, 360f), 0f);
                PetalRing(b, petal, top, face, 8, 0.07f, 0.045f);
                b.Sphere(M(0xF5C842, 0.3f), top + face * new Vector3(0f, 0.012f, 0f), new Vector3(0.03f, 0.02f, 0.03f), face);
            }
            for (int i = 0; i < 4; i++) LeafAt(b, Leaf, R(r, 0.1f, 0.5f), i * 90f + R(r, 0f, 40f), 0.12f, 45f);
        }

        static readonly int[] SalviaColours = { 0x7B5BC9, 0x8E63D6, 0x6A4FB8, 0xA77BDC };

        static void Salvia(Builder b, System.Random r, int v)
        {
            var spike = M(SalviaColours[v % SalviaColours.Length], 0.2f);
            b.Sphere(Leaf, new Vector3(0f, 0.1f, 0f), new Vector3(0.28f, 0.18f, 0.28f));
            for (int k = 0; k < 4; k++)
            {
                Vector3 baseP = new Vector3(R(r, -0.08f, 0.08f), 0.15f, R(r, -0.08f, 0.08f));
                float h = R(r, 0.35f, 0.5f);
                b.Stalk(Stem, baseP, baseP + Vector3.up * h, 0.012f);
                for (int i = 0; i < 6; i++)
                {
                    float s = 0.05f - i * 0.005f;
                    b.Sphere(spike, baseP + Vector3.up * (h * 0.45f + i * 0.045f), new Vector3(s, s * 1.3f, s));
                }
            }
        }

        static void Grass(Builder b, System.Random r, int v)
        {
            // Ornamental grass: a fountain of thin blades, some with feathery seed heads.
            var blade = v % 2 == 0 ? M(0x8DBF6A, 0.15f) : M(0xA9C27A, 0.15f);
            var plume = M(0xE6D9B0, 0.1f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f + R(r, -10f, 10f);
                float lean = R(r, 10f, 35f), h = R(r, 0.5f, 0.9f);
                Vector3 tip = Quaternion.Euler(0f, a, 0f) * (Quaternion.Euler(lean, 0f, 0f) * new Vector3(0f, h, 0f));
                b.Stalk(blade, Vector3.zero, tip, 0.012f);
                if (i % 3 == 0) b.Petal(plume, tip, new Vector3(0.03f, 0.14f, 0.03f), Quaternion.FromToRotation(Vector3.up, tip));
            }
        }

        static readonly int[] DaisyColours = { 0xFFFFFF, 0xF7A8C8, 0xC9B3F5, 0xFFB9A0 };

        static void Daisy(Builder b, System.Random r, int v)
        {
            float h = R(r, 0.3f, 0.5f);
            b.Stalk(Stem, Vector3.zero, Vector3.up * h, 0.02f);
            PetalRing(b, M(DaisyColours[v % DaisyColours.Length], 0.35f), Vector3.up * h, Quaternion.identity, 10, 0.1f, 0.045f);
            b.Sphere(M(0xFFD45C, 0.3f), Vector3.up * (h + 0.015f), new Vector3(0.06f, 0.04f, 0.06f));
            LeafAt(b, Leaf, 0.08f, 0f, 0.12f, 60f);
            LeafAt(b, Leaf, 0.08f, 180f, 0.12f, 60f);
        }

        static readonly int[] TulipColours = { 0xF7A8C8, 0xFFE08A, 0xE8432E, 0xFFB9A0 };

        static void Tulip(Builder b, System.Random r, int v)
        {
            float h = R(r, 0.35f, 0.5f);
            b.Stalk(Stem, Vector3.zero, Vector3.up * h, 0.02f);
            b.Sphere(M(TulipColours[v % TulipColours.Length], 0.35f), Vector3.up * (h + 0.06f), new Vector3(0.12f, 0.18f, 0.12f));
            LeafAt(b, Leaf, 0.12f, R(r, 0f, 360f), 0.2f, 15f);
        }

        static readonly int[] LupinColours = { 0xC9B3F5, 0xA9D8FA, 0xF7A8C8, 0x9A8BE6 };

        static void Lupin(Builder b, System.Random r, int v)
        {
            var bloom = M(LupinColours[v % LupinColours.Length], 0.3f);
            float h = R(r, 0.4f, 0.6f);
            b.Stalk(Stem, Vector3.zero, Vector3.up * h, 0.02f);
            for (int k = 0; k < 6; k++) b.Sphere(bloom, Vector3.up * (h + k * 0.06f), Vector3.one * (0.11f - k * 0.013f));
            for (int i = 0; i < 4; i++) LeafAt(b, Leaf, 0.1f, i * 90f, 0.12f, 50f);
        }

        // ---------------------------------------------------------------- low-poly pieces

        /// <summary>Unit-diameter sphere with few vertices (Unity's own has 515).</summary>
        static Mesh LowSphere
        {
            get
            {
                if (lowSphere != null) return lowSphere;
                const int lon = 7, lat = 4;
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var t = new List<int>();
                for (int y = 0; y <= lat; y++)
                {
                    float a = Mathf.PI * y / lat;
                    for (int x = 0; x <= lon; x++)
                    {
                        float b = Mathf.PI * 2f * x / lon;
                        Vector3 p = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                        v.Add(p * 0.5f);
                        n.Add(p);
                    }
                }
                for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int i = y * (lon + 1) + x, j = i + lon + 1;
                    t.Add(i); t.Add(i + 1); t.Add(j);
                    t.Add(i + 1); t.Add(j + 1); t.Add(j);
                }
                lowSphere = new Mesh { name = "ML_LowSphere" };
                lowSphere.SetVertices(v);
                lowSphere.SetNormals(n);
                lowSphere.SetTriangles(t, 0);
                return lowSphere;
            }
        }

        /// <summary>Unit diamond (octahedron): 6 vertices. Squashed, it makes a pointed petal or leaf.</summary>
        static Mesh PetalMesh
        {
            get
            {
                if (petal != null) return petal;
                var v = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                var n = new Vector3[6];
                for (int i = 0; i < 6; i++) { n[i] = v[i]; v[i] *= 0.5f; }
                // Tops and bottoms are both wanted: petals are seen from above and below.
                int[] t =
                {
                    2, 4, 0,  2, 0, 5,  2, 5, 1,  2, 1, 4,
                    3, 0, 4,  3, 5, 0,  3, 1, 5,  3, 4, 1,
                };
                petal = new Mesh { name = "ML_Petal", vertices = v, normals = n, triangles = t };
                return petal;
            }
        }

        /// <summary>Six-sided cylinder, 1 wide and 2 tall (like Unity's), without caps.</summary>
        static Mesh LowCylinder
        {
            get
            {
                if (lowCylinder != null) return lowCylinder;
                const int sides = 6;
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var t = new List<int>();
                for (int i = 0; i <= sides; i++)
                {
                    float a = Mathf.PI * 2f * i / sides;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(d * 0.5f + Vector3.down); n.Add(d);
                    v.Add(d * 0.5f + Vector3.up); n.Add(d);
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = i * 2;
                    t.Add(a); t.Add(a + 1); t.Add(a + 2);
                    t.Add(a + 1); t.Add(a + 3); t.Add(a + 2);
                }
                lowCylinder = new Mesh { name = "ML_LowCylinder" };
                lowCylinder.SetVertices(v);
                lowCylinder.SetNormals(n);
                lowCylinder.SetTriangles(t, 0);
                return lowCylinder;
            }
        }
    }
}
