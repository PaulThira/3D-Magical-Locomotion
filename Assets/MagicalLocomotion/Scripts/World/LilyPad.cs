using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Nature's platform in the air (the shape ride's finisher, see ShapeRideSpecial): a giant water-lily pad,
    /// like a Victoria amazonica. A flat round leaf, bright green with veins running out from the middle and
    /// rings of cross-veins, its edge turned up into a rim that is green inside and red-orange outside, split
    /// by a notch on one side. Some carry a white lily flower near the rim.
    /// It unfurls in a moment, stays solid for <see cref="LifeSeconds"/>, then shrinks and sinks away.
    /// At most <see cref="MaxPads"/> at once (the oldest goes first).
    /// </summary>
    public class LilyPad : MonoBehaviour
    {
        public static float LifeSeconds = 6f;
        public static int MaxPads = 2;
        public static float FlowerChance = 0.4f;

        const int Segments = 48;
        const float RimHeight = 0.11f;   // as a share of the radius
        const float NotchHalfAngle = 7f; // degrees either side of the notch

        static readonly List<LilyPad> all = new List<LilyPad>();
        static Mesh padMesh, colliderMesh;
        static Material leafMat, rimMat, petalMat, heartMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            all.Clear();
            padMesh = colliderMesh = null;
            leafMat = rimMat = petalMat = heartMat = null;
        }

        float age, radius;
        Vector3 top;

        /// <summary>A pad of <paramref name="radius"/> metres whose leaf surface is at <paramref name="topCentre"/>.</summary>
        public static LilyPad Create(Vector3 topCentre, float radius)
        {
            EnsureShared();
            var go = new GameObject("Lily Pad");
            go.transform.SetPositionAndRotation(topCentre, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.AddComponent<MeshFilter>().sharedMesh = padMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { leafMat, rimMat };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = colliderMesh;
            col.convex = true;

            if (Random.value < FlowerChance) AddFlower(go.transform);

            var p = go.AddComponent<LilyPad>();
            p.radius = radius;
            p.top = topCentre;
            go.transform.localScale = new Vector3(radius * 0.25f, radius, radius * 0.25f);
            all.Add(p);
            while (all.Count > MaxPads)
            {
                if (all[0] != null) Destroy(all[0].gameObject);
                all.RemoveAt(0);
            }
            return p;
        }

        void Update()
        {
            age += Time.deltaTime;
            // Unfurls from a small curl in 0.35 s; at the end shrinks over 0.6 s while sinking a little.
            float grow = MagicBuild.Smooth01(Mathf.Clamp01(age / 0.35f));
            float fade = 1f - Mathf.Clamp01((age - LifeSeconds) / 0.6f);
            float s = radius * Mathf.Lerp(0.25f, 1f, grow) * MagicBuild.Smooth01(fade);
            transform.localScale = new Vector3(Mathf.Max(0.01f, s), radius, Mathf.Max(0.01f, s));
            transform.position = top + Vector3.down * (1f - fade) * 0.4f;
            if (fade <= 0f) Destroy(gameObject);
        }

        void OnDestroy() => all.Remove(this);

        // ================================================================== the shared pad (unit radius)

        static void EnsureShared()
        {
            if (padMesh != null) return;
            var tex = LeafTexture();
            leafMat = MagicMaterials.Lit(Color.white, 0.35f);
            SpellColours.UseGradient(leafMat, tex);   // (sets the base map)
            rimMat = MagicMaterials.Lit(new Color(0.72f, 0.27f, 0.14f), 0.3f);
            petalMat = MagicMaterials.Lit(new Color(0.98f, 0.96f, 0.9f), 0.4f);
            heartMat = MagicMaterials.Lit(new Color(0.98f, 0.82f, 0.3f), 0.3f);
            padMesh = BuildPad();
            colliderMesh = BuildCollider();
        }

        /// <summary>How high the rim stands at this angle (0 in the notch, a little wavy elsewhere).</summary>
        static float RimAt(float deg)
        {
            float off = Mathf.Abs(Mathf.DeltaAngle(deg, 0f));
            float notch = Mathf.Clamp01((off - NotchHalfAngle * 0.4f) / NotchHalfAngle);
            float wave = 1f + 0.12f * Mathf.Sin(deg * Mathf.Deg2Rad * 9f);
            return RimHeight * wave * MagicBuild.Smooth01(notch);
        }

        static Mesh BuildPad()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var leaf = new List<int>();
            var rim = new List<int>();

            Vector2 UvAt(float x, float z) => new Vector2(0.5f + x * 0.5f, 0.5f + z * 0.5f);

            // Adds a quad (a, b, c, d in order round it), turned to face roughly along `facing`.
            void Quad(List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 facing)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                // Unity's front faces wind clockwise as seen from the front, where Cross(b - a, c - a) points.
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f;
                if (flip) { tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); tris.Add(i); tris.Add(i + 3); tris.Add(i + 2); }
                else { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
            }

            const float flare = 0.05f, under = -0.035f;
            for (int s = 0; s < Segments; s++)
            {
                float d0 = s * 360f / Segments, d1 = (s + 1) * 360f / Segments;
                Vector3 r0 = new Vector3(Mathf.Sin(d0 * Mathf.Deg2Rad), 0f, Mathf.Cos(d0 * Mathf.Deg2Rad));
                Vector3 r1 = new Vector3(Mathf.Sin(d1 * Mathf.Deg2Rad), 0f, Mathf.Cos(d1 * Mathf.Deg2Rad));
                float h0 = RimAt(d0), h1 = RimAt(d1);
                Vector3 mid0 = Vector3.zero; // the centre

                // The leaf: a fan from the middle (as thin quads so all faces are quads).
                Quad(leaf, mid0, r0, r1, mid0, UvAt(0f, 0f), UvAt(r0.x, r0.z), UvAt(r1.x, r1.z), UvAt(0f, 0f), Vector3.up);

                // Inner rim wall: from the leaf's edge up and slightly out, green like the leaf's edge.
                Vector3 i0 = r0 * (1f + flare) + Vector3.up * h0, i1 = r1 * (1f + flare) + Vector3.up * h1;
                Quad(leaf, r0, i0, i1, r1, UvAt(r0.x * 0.98f, r0.z * 0.98f), UvAt(r0.x, r0.z), UvAt(r1.x, r1.z), UvAt(r1.x * 0.98f, r1.z * 0.98f), -r0 + Vector3.up * 0.3f);

                // Outer rim wall, red-orange: from the rim's top down to under the leaf.
                Vector3 o0 = r0 * (1f + flare * 1.3f) + Vector3.up * h0, o1 = r1 * (1f + flare * 1.3f) + Vector3.up * h1;
                Vector3 b0 = r0 * 1.01f + Vector3.up * under, b1 = r1 * 1.01f + Vector3.up * under;
                Quad(rim, o0, b0, b1, o1, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, r0);
                // The lip joining inner and outer walls.
                Quad(rim, i0, o0, o1, i1, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector3.up);
                // Underneath.
                Quad(rim, Vector3.up * under, b1, b0, Vector3.up * under, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector3.down);
            }

            var m = new Mesh { name = "Lily Pad" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.subMeshCount = 2;
            m.SetTriangles(leaf, 0);
            m.SetTriangles(rim, 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A flat 16-sided slab for standing on (a convex mesh: round, unlike a box).</summary>
        static Mesh BuildCollider()
        {
            const int n = 16;
            var v = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 1.02f;
                v.Add(d + Vector3.up * 0.01f);
                v.Add(d + Vector3.down * 0.06f);
            }
            var t = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int a = i * 2, b = ((i + 1) % n) * 2;
                t.Add(a); t.Add(b); t.Add(b + 1);
                t.Add(a); t.Add(b + 1); t.Add(a + 1);
            }
            for (int i = 1; i < n - 1; i++)
            {
                t.Add(0); t.Add(i * 2 + 2); t.Add(i * 2);          // top
                t.Add(1); t.Add(i * 2 + 1); t.Add(i * 2 + 3);      // bottom
            }
            var m = new Mesh { name = "Lily Pad Collider" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The leaf's look: bright green, veins running out from the middle, rings of cross-veins, a darker edge.</summary>
        static Texture2D LeafTexture()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "ML_LilyPad", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            Color light = new Color(0.58f, 0.78f, 0.24f), deep = new Color(0.36f, 0.6f, 0.14f), vein = new Color(0.72f, 0.86f, 0.42f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Atan2(v, u);
                float noise = Mathf.PerlinNoise(u * 4f + 7f, v * 4f + 3f);
                Color c = Color.Lerp(light, deep, 0.25f + 0.45f * noise + 0.25f * r);
                // Main veins: 28 spokes, a little wavy, fading in from the middle.
                float spokes = Mathf.Abs(Mathf.Repeat(a / (Mathf.PI * 2f) * 28f + Mathf.Sin(r * 9f) * 0.08f, 1f) - 0.5f) * 2f;
                float spoke = Mathf.Clamp01(1f - spokes * 7f) * Mathf.Clamp01(r * 6f);
                // Cross-veins: rings between the spokes.
                float rings = Mathf.Abs(Mathf.Repeat(r * 14f, 1f) - 0.5f) * 2f;
                float ring = Mathf.Clamp01(1f - rings * 9f) * 0.5f * Mathf.Clamp01(r * 4f);
                c = Color.Lerp(c, vein, Mathf.Max(spoke, ring));
                // A darker band just inside the rim.
                c = Color.Lerp(c, deep * 0.85f, Mathf.Clamp01((r - 0.88f) * 8f));
                px[y * n + x] = new Color(c.r, c.g, c.b, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>A white water lily sitting on the pad near the rim: two rings of petals round a golden heart.</summary>
        static void AddFlower(Transform pad)
        {
            var f = new GameObject("Lily Flower").transform;
            f.SetParent(pad, false);
            float a = Random.Range(40f, 320f) * Mathf.Deg2Rad; // not in the notch
            f.localPosition = new Vector3(Mathf.Sin(a), 0.02f, Mathf.Cos(a)) * 0.68f;
            for (int ring = 0; ring < 2; ring++)
            {
                int count = ring == 0 ? 8 : 6;
                float tilt = ring == 0 ? 25f : 55f, len = ring == 0 ? 0.11f : 0.08f;
                for (int i = 0; i < count; i++)
                {
                    var petal = MagicBuild.Primitive(PrimitiveType.Sphere, "Petal", f, Vector3.zero, new Vector3(0.045f, 0.018f, len), petalMat, false);
                    petal.transform.localRotation = Quaternion.Euler(0f, i * 360f / count + ring * 30f, 0f) * Quaternion.Euler(-tilt, 0f, 0f);
                    petal.transform.localPosition = petal.transform.localRotation * new Vector3(0f, 0f, len * 0.45f) + Vector3.up * (0.01f + ring * 0.015f);
                    MagicBuild.NoShadows(petal);
                }
            }
            var heart = MagicBuild.Primitive(PrimitiveType.Sphere, "Heart", f, Vector3.up * 0.03f, new Vector3(0.05f, 0.03f, 0.05f), heartMat, false);
            MagicBuild.NoShadows(heart);
        }
    }
}
