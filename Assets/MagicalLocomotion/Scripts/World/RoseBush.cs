using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Nature's mark while you ride a shape (see ShapeRideSpecial): rose bushes growing along your path.
    /// A dome of dark green leaves covered in full, many-petalled roses, deep pink in the heart and lighter
    /// towards the outer petals (like old English roses), and now and then a cream-white bush.
    ///
    /// Each bush is ONE mesh (leaves and two petal shades as three sub-meshes) taken from a few shared
    /// variants built once, with low-poly balls for petals, so a long trail of them stays cheap on Quest.
    /// Bushes sprout up out of the ground and stay; past <see cref="MaxBushes"/> the oldest wilts away.
    /// </summary>
    public class RoseBush : MonoBehaviour
    {
        public static int MaxBushes = 60;
        public static float WhiteChance = 0.25f;
        const int Variants = 4;

        static readonly List<RoseBush> all = new List<RoseBush>();
        static Mesh[] variants;
        static Mesh petalBall, leafBall;
        static Material leafMat, pinkDeep, pinkLight, whiteDeep, whiteLight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            all.Clear();
            variants = null;
            petalBall = leafBall = null;
            leafMat = pinkDeep = pinkLight = whiteDeep = whiteLight = null;
        }

        float age, size;
        bool wilting;
        float wiltAge;

        /// <summary>A bush standing on <paramref name="groundPoint"/>, about <paramref name="size"/> metres tall.</summary>
        public static RoseBush Create(Vector3 groundPoint, float size)
        {
            EnsureShared();
            var go = new GameObject("Rose Bush");
            go.transform.SetPositionAndRotation(groundPoint, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.AddComponent<MeshFilter>().sharedMesh = variants[Random.Range(0, Variants)];
            var r = go.AddComponent<MeshRenderer>();
            bool white = Random.value < WhiteChance;
            r.sharedMaterials = new[] { leafMat, white ? whiteDeep : pinkDeep, white ? whiteLight : pinkLight };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var b = go.AddComponent<RoseBush>();
            b.size = size;
            go.transform.localScale = Vector3.one * 0.01f;
            all.Add(b);
            // Too many: the oldest still standing wilts away.
            int standing = 0;
            for (int i = all.Count - 1; i >= 0; i--)
                if (all[i] != null && !all[i].wilting && ++standing > MaxBushes) all[i].wilting = true;
            return b;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            // Sprouts out of the ground over 0.8 s, with a little overshoot, like the other grown plants.
            float k = Mathf.Clamp01(age / 0.8f);
            float grow = 1f - (1f - k) * (1f - k) + Mathf.Sin(k * Mathf.PI) * 0.08f;
            if (wilting)
            {
                wiltAge += dt;
                grow *= 1f - MagicBuild.Smooth01(Mathf.Clamp01(wiltAge / 0.8f));
                if (wiltAge >= 0.8f) { Destroy(gameObject); return; }
            }
            transform.localScale = Vector3.one * Mathf.Max(0.01f, size * grow);
        }

        void OnDestroy() => all.Remove(this);

        // ================================================================== the shared bushes (1 m tall)

        static void EnsureShared()
        {
            if (variants != null) return;
            leafMat = MagicMaterials.Lit(new Color(0.16f, 0.36f, 0.14f), 0.25f);
            pinkDeep = MagicMaterials.Lit(new Color(0.88f, 0.3f, 0.5f), 0.3f);
            pinkLight = MagicMaterials.Lit(new Color(0.98f, 0.58f, 0.7f), 0.3f);
            whiteDeep = MagicMaterials.Lit(new Color(0.96f, 0.9f, 0.74f), 0.3f);
            whiteLight = MagicMaterials.Lit(new Color(0.99f, 0.98f, 0.94f), 0.3f);
            petalBall = Ball(6, 4);
            leafBall = Ball(8, 5);
            var rng = new System.Random(1234);
            variants = new Mesh[Variants];
            for (int v = 0; v < Variants; v++) variants[v] = BuildBush(rng, v);
        }

        static float R(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static Mesh BuildBush(System.Random rng, int index)
        {
            var leaves = new List<CombineInstance>();
            var deep = new List<CombineInstance>();
            var light = new List<CombineInstance>();

            // The leafy dome: overlapping dark green clumps, about 1.2 m wide and 1 m tall.
            int clumps = 7 + rng.Next(3);
            for (int i = 0; i < clumps; i++)
            {
                float a = R(rng, 0f, Mathf.PI * 2f), d = R(rng, 0f, 0.38f);
                var p = new Vector3(Mathf.Cos(a) * d, R(rng, 0.3f, 0.62f), Mathf.Sin(a) * d);
                var s = new Vector3(R(rng, 0.45f, 0.7f), R(rng, 0.45f, 0.65f), R(rng, 0.45f, 0.7f));
                leaves.Add(Piece(leafBall, Matrix4x4.TRS(p, Quaternion.Euler(0f, R(rng, 0f, 360f), 0f), s)));
            }
            // Roses all over the dome's surface, facing out (more on top and the sunny side).
            int blooms = 7 + rng.Next(4);
            for (int i = 0; i < blooms; i++)
            {
                float a = R(rng, 0f, Mathf.PI * 2f), up = R(rng, 0.15f, 1.2f);
                var normal = new Vector3(Mathf.Cos(a) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Sin(a) * Mathf.Cos(up)).normalized;
                var centre = new Vector3(0f, 0.5f, 0f) + Vector3.Scale(normal, new Vector3(0.6f, 0.48f, 0.6f));
                float bloomSize = R(rng, 0.8f, 1.25f);
                AddRose(rng, Matrix4x4.TRS(centre, Quaternion.FromToRotation(Vector3.up, normal), Vector3.one * bloomSize), deep, light);
            }

            // One mesh, three sub-meshes: leaves, deep petals, light petals.
            var parts = new List<CombineInstance>();
            foreach (var list in new[] { leaves, deep, light })
            {
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(list.ToArray(), true, true);
                parts.Add(new CombineInstance { mesh = m, transform = Matrix4x4.identity });
            }
            var bush = new Mesh { name = "Rose Bush " + index, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            bush.CombineMeshes(parts.ToArray(), false, false);
            foreach (var p in parts) Object.Destroy(p.mesh);
            bush.RecalculateBounds();
            return bush;
        }

        /// <summary>
        /// One rose in its own space (opening along +Y): a tight deep-pink bud in the middle, then rings of
        /// cupped petals opening wider and paler towards the outside.
        /// </summary>
        static void AddRose(System.Random rng, Matrix4x4 at, List<CombineInstance> deep, List<CombineInstance> light)
        {
            deep.Add(Piece(petalBall, at * Matrix4x4.TRS(new Vector3(0f, 0.035f, 0f), Quaternion.identity, new Vector3(0.07f, 0.06f, 0.07f))));
            // (count, distance out, lift, tilt up, size, deep?)
            var rings = new[]
            {
                (4, 0.035f, 0.035f, 65f, 0.065f, true),
                (6, 0.06f, 0.025f, 45f, 0.085f, true),
                (8, 0.085f, 0.012f, 22f, 0.1f, false),
            };
            float turn = R(rng, 0f, 360f);
            foreach (var (count, dist, lift, tilt, sz, isDeep) in rings)
            {
                for (int i = 0; i < count; i++)
                {
                    float yaw = turn + i * 360f / count;
                    var rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-tilt, 0f, 0f);
                    var pos = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, lift, dist);
                    var m = at * Matrix4x4.TRS(pos, rot, new Vector3(sz * 0.9f, sz * 0.35f, sz));
                    (isDeep ? deep : light).Add(Piece(petalBall, m));
                }
                turn += 360f / count * 0.5f; // each ring sits between the petals of the last
            }
        }

        static CombineInstance Piece(Mesh mesh, Matrix4x4 m) => new CombineInstance { mesh = mesh, transform = m };

        /// <summary>A low-poly ball of unit diameter (like Unity's sphere primitive, with far fewer vertices).</summary>
        static Mesh Ball(int around, int rings)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                for (int a = 0; a <= around; a++)
                {
                    float th = Mathf.PI * 2f * a / around;
                    var d = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    v.Add(d * 0.5f);
                    n.Add(d);
                }
            }
            int row = around + 1;
            for (int r = 0; r < rings; r++)
            for (int a = 0; a < around; a++)
            {
                int i0 = r * row + a, i1 = i0 + 1, j0 = i0 + row, j1 = j0 + 1;
                // Outward-facing (clockwise seen from outside).
                t.Add(i0); t.Add(i1); t.Add(j0);
                t.Add(i1); t.Add(j1); t.Add(j0);
            }
            var m = new Mesh { name = "Rose Ball" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
