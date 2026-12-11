using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Builds meshes for a spell's BLAST shape (<see cref="BlastPiece"/>): low-poly primitives (sphere, cube,
    /// cylinder, cone, torus, each 1 m across), tubes along a drawn line, and surfaces stretched between two
    /// drawn rails (two-sided).
    /// </summary>
    /// <summary>
    /// A custom spell's element colours as a gradient (first element to last, 2, 4 or 6 of them), for the shapes
    /// you ride: a vertical texture for solid shapes, a line gradient for the glowing cages.
    /// </summary>
    public static class SpellColours
    {
        public static Color[] Of(CustomSpell spell)
        {
            var list = new List<Color> { ElementDatabase.Get(spell.A).Color, ElementDatabase.Get(spell.B).Color };
            if (spell.C != null) list.Add(ElementDatabase.Get(spell.C.Value).Color);
            if (spell.D != null) list.Add(ElementDatabase.Get(spell.D.Value).Color);
            if (spell.E != null) list.Add(ElementDatabase.Get(spell.E.Value).Color);
            if (spell.F != null) list.Add(ElementDatabase.Get(spell.F.Value).Color);
            return list.ToArray();
        }

        /// <summary>The colour at t (0..1) along the elements, blending smoothly from one to the next.</summary>
        public static Color At(Color[] colours, float t)
        {
            if (colours.Length == 1) return colours[0];
            float x = Mathf.Clamp01(t) * (colours.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(x), colours.Length - 2);
            return Color.Lerp(colours[i], colours[i + 1], MagicBuild.Smooth01(x - i));
        }

        /// <summary>A line gradient through the element colours (Unity allows up to 8 keys).</summary>
        public static Gradient LineGradient(Color[] colours, float alpha = 1f)
        {
            int n = Mathf.Clamp(colours.Length, 1, 8);
            var keys = new GradientColorKey[n];
            for (int i = 0; i < n; i++) keys[i] = new GradientColorKey(colours[i], n == 1 ? 0f : i / (float)(n - 1));
            var g = new Gradient();
            g.SetKeys(keys, new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha, 1f) });
            return g;
        }

        /// <summary>
        /// A vertical gradient texture: the first element at the bottom (v = 0), the last at the top. Pass the
        /// previous one as <paramref name="reuse"/> to repaint it instead of making a new one.
        /// </summary>
        public static Texture2D Texture(Color[] colours, Texture2D reuse = null)
        {
            const int h = 64;
            var tex = reuse != null ? reuse : new Texture2D(2, h, TextureFormat.RGBA32, false)
            {
                name = "ML_SpellGradient",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[2 * h];
            for (int y = 0; y < h; y++) px[y * 2] = px[y * 2 + 1] = At(colours, y / (float)(h - 1));
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Colours a lit material by a gradient texture (its base colour stays as the tint / alpha).</summary>
        public static void UseGradient(Material m, Texture gradient)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", gradient);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", gradient);
        }
    }

    public static class BlastMesh
    {
        static readonly Dictionary<int, Mesh> primitives = new Dictionary<int, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => primitives.Clear();

        /// <summary>
        /// Where the rider stands on a built shape (mesh space): on its top surface above the figure (x = z = 0)
        /// if the shape is under the figure, otherwise on top of the shape's middle. So you always ride on
        /// top of it, wherever around the figure it was built.
        /// </summary>
        public static Vector3 RiderSpot(Mesh mesh)
        {
            if (mesh == null || mesh.vertexCount == 0) return Vector3.zero;
            var b = mesh.bounds;
            var verts = mesh.vertices;
            var tris = mesh.triangles;
            if (TopAt(verts, tris, 0f, 0f, out float y)) return new Vector3(0f, y, 0f);
            if (TopAt(verts, tris, b.center.x, b.center.z, out y)) return new Vector3(b.center.x, y, b.center.z);
            // A ring or a gap in the middle: the highest point of the shape.
            Vector3 top = verts[0];
            foreach (var v in verts) if (v.y > top.y) top = v;
            return top;
        }

        /// <summary>The highest point where a vertical line at (x, z) meets the mesh.</summary>
        static bool TopAt(Vector3[] v, int[] t, float x, float z, out float top)
        {
            top = float.NegativeInfinity;
            var p = new Vector2(x, z);
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                // Barycentric coordinates of (x, z) in the triangle seen from above.
                Vector2 a2 = new Vector2(a.x, a.z), e1 = new Vector2(b.x, b.z) - a2, e2 = new Vector2(c.x, c.z) - a2, d = p - a2;
                float den = e1.x * e2.y - e1.y * e2.x;
                if (Mathf.Abs(den) < 1e-9f) continue;
                float u = (d.x * e2.y - d.y * e2.x) / den;
                float w = (e1.x * d.y - e1.y * d.x) / den;
                if (u < 0f || w < 0f || u + w > 1f) continue;
                float y = a.y + u * (b.y - a.y) + w * (c.y - a.y);
                if (y > top) top = y;
            }
            return !float.IsNegativeInfinity(top);
        }

        /// <summary>
        /// The piece's own mesh, around its pivot (not yet moved, turned or scaled). Primitives are shared:
        /// <paramref name="owned"/> says whether the caller must destroy the mesh.
        /// </summary>
        public static Mesh PieceMesh(BlastPiece p, out bool owned)
        {
            owned = false;
            if (p.Kind < BlastPiece.Tube)
            {
                if (!primitives.TryGetValue(p.Kind, out var m) || m == null) primitives[p.Kind] = m = Primitive(p.Kind);
                return m;
            }
            owned = true;
            return p.Kind == BlastPiece.Tube ? TubeMesh(p.Points, p.Radius) : SurfaceMesh(p.Points, p.Points2);
        }

        /// <summary>All pieces merged into one mesh (metres around your feet, +Z forward).</summary>
        public static Mesh Build(List<BlastPiece> pieces)
        {
            var parts = new List<CombineInstance>();
            var temp = new List<Mesh>();
            foreach (var p in pieces)
            {
                var m = PieceMesh(p, out bool owned);
                if (m == null || m.vertexCount == 0) { if (owned && m != null) Object.Destroy(m); continue; }
                if (owned) temp.Add(m);
                parts.Add(new CombineInstance { mesh = m, transform = p.Matrix });
            }
            var mesh = new Mesh { name = "Blast Shape", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            if (parts.Count > 0) mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            // UVs by height (v = 0 at the bottom, 1 at the top), for the element-colour gradient.
            var b = mesh.bounds;
            var verts = mesh.vertices;
            var uvs = new Vector2[verts.Length];
            float span = Mathf.Max(0.001f, b.size.y);
            for (int i = 0; i < verts.Length; i++) uvs[i] = new Vector2(0.5f, (verts[i].y - b.min.y) / span);
            mesh.uv = uvs;
            foreach (var m in temp) Object.Destroy(m);
            return mesh;
        }

        // ------------------------------------------------------------------ primitives

        static Mesh Primitive(int kind)
        {
            const int seg = 14;
            var prof = new List<Vector2>();
            switch (kind)
            {
                case BlastPiece.Sphere:
                    for (int i = 0; i <= 8; i++)
                    {
                        float t = i / 8f * Mathf.PI;
                        prof.Add(new Vector2(0.5f * Mathf.Sin(t), -0.5f * Mathf.Cos(t)));
                    }
                    return Lathe("Blast Sphere", prof, seg);
                case BlastPiece.Cube:
                    return Cube();
                case BlastPiece.Cylinder:
                    // Repeated points give hard rims.
                    prof.AddRange(new[] { new Vector2(0f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, -0.5f),
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f) });
                    return Lathe("Blast Cylinder", prof, seg);
                case BlastPiece.Cone:
                    prof.AddRange(new[] { new Vector2(0f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0f, 0.5f) });
                    return Lathe("Blast Cone", prof, seg);
                default: // torus: a ring 1 m across, 0.3 m thick
                    for (int i = 0; i <= 10; i++)
                    {
                        float t = -Mathf.PI + i / 10f * Mathf.PI * 2f;
                        prof.Add(new Vector2(0.35f + 0.15f * Mathf.Cos(t), 0.15f * Mathf.Sin(t)));
                    }
                    return Lathe("Blast Torus", prof, seg + 4);
            }
        }

        /// <summary>Turns a profile (radius, height), listed from the bottom up, around the Y axis.</summary>
        static Mesh Lathe(string name, List<Vector2> profile, int seg)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            int cols = seg + 1;
            foreach (var p in profile)
                for (int j = 0; j <= seg; j++)
                {
                    float a = j * Mathf.PI * 2f / seg;
                    verts.Add(new Vector3(p.x * Mathf.Cos(a), p.y, p.x * Mathf.Sin(a)));
                }
            for (int i = 0; i < profile.Count - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int bl = i * cols + j, br = bl + 1, tl = bl + cols, tr = tl + 1;
                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            return Finish(name, verts, tris);
        }

        static Mesh Cube()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var n in normals)
            {
                // Two axes across the face, so that (u, v, n) is left-handed: clockwise seen from outside.
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(n, u);
                int b = verts.Count;
                verts.Add((n - u - v) * 0.5f);
                verts.Add((n - u + v) * 0.5f);
                verts.Add((n + u + v) * 0.5f);
                verts.Add((n + u - v) * 0.5f);
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            var mesh = Finish("Blast Cube", verts, tris);
            FixWinding(mesh);
            return mesh;
        }

        // ------------------------------------------------------------------ drawn pieces

        /// <summary>A round tube along the line (8 sides, open ends).</summary>
        static Mesh TubeMesh(List<Vector3> line, float radius)
        {
            var pts = Clean(line);
            if (pts.Count < 2) return null;
            const int sides = 8;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3 n = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 t = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                if (i == 0)
                {
                    n = Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                }
                else
                {
                    n = Vector3.ProjectOnPlane(n, t); // carry the ring's orientation along (no twisting)
                    if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(t, Vector3.up);
                    n.Normalize();
                }
                Vector3 b = Vector3.Cross(n, t);
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    verts.Add(pts[i] + (n * Mathf.Cos(a) + b * Mathf.Sin(a)) * radius);
                }
            }
            int cols = sides + 1;
            for (int i = 0; i < pts.Count - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int bl = i * cols + j, br = bl + 1, tl = bl + cols, tr = tl + 1;
                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            var mesh = Finish("Blast Tube", verts, tris);
            FixWinding(mesh, pts);
            return mesh;
        }

        /// <summary>A two-sided sheet between two rails (resampled to the same number of points).</summary>
        static Mesh SurfaceMesh(List<Vector3> railA, List<Vector3> railB)
        {
            const int along = 14, across = 5;
            var a = Resample(Clean(railA), along);
            var b = Resample(Clean(railB), along);
            if (a == null || b == null) return null;
            // Drawn the other way round: flip the second rail so the sheet does not twist.
            if ((a[0] - b[0]).sqrMagnitude + (a[along - 1] - b[along - 1]).sqrMagnitude
                > (a[0] - b[along - 1]).sqrMagnitude + (a[along - 1] - b[0]).sqrMagnitude) b.Reverse();

            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int start = verts.Count;
                for (int i = 0; i < along; i++)
                    for (int k = 0; k <= across; k++)
                        verts.Add(Vector3.Lerp(a[i], b[i], k / (float)across));
                for (int i = 0; i < along - 1; i++)
                    for (int k = 0; k < across; k++)
                    {
                        int p0 = start + i * (across + 1) + k, p1 = p0 + 1, p2 = p0 + across + 1, p3 = p2 + 1;
                        if (side == 0) { tris.Add(p0); tris.Add(p2); tris.Add(p3); tris.Add(p0); tris.Add(p3); tris.Add(p1); }
                        else { tris.Add(p0); tris.Add(p3); tris.Add(p2); tris.Add(p0); tris.Add(p1); tris.Add(p3); }
                    }
            }
            return Finish("Blast Surface", verts, tris);
        }

        static List<Vector3> Clean(List<Vector3> pts)
        {
            var o = new List<Vector3>();
            if (pts == null) return o;
            foreach (var p in pts)
                if (o.Count == 0 || (o[o.Count - 1] - p).sqrMagnitude > 1e-6f) o.Add(p);
            return o;
        }

        static List<Vector3> Resample(List<Vector3> pts, int count)
        {
            if (pts.Count < 2) return null;
            var dist = new List<float> { 0f };
            for (int i = 1; i < pts.Count; i++) dist.Add(dist[i - 1] + (pts[i] - pts[i - 1]).magnitude);
            float total = dist[dist.Count - 1];
            var o = new List<Vector3>();
            int s = 1;
            for (int k = 0; k < count; k++)
            {
                float d = total * k / (count - 1);
                while (s < pts.Count - 1 && dist[s] < d) s++;
                float seg = Mathf.Max(1e-5f, dist[s] - dist[s - 1]);
                o.Add(Vector3.Lerp(pts[s - 1], pts[s], Mathf.Clamp01((d - dist[s - 1]) / seg)));
            }
            return o;
        }

        static Mesh Finish(string name, List<Vector3> verts, List<int> tris)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Makes the faces point outward: flips all triangles if most of them face the middle (the cube's
        /// centre, or the tube's line).
        /// </summary>
        static void FixWinding(Mesh mesh, List<Vector3> line = null)
        {
            var v = mesh.vertices;
            var t = mesh.triangles;
            int inward = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                Vector3 n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Vector3 mid = Vector3.zero;
                if (line != null)
                {
                    float best = float.MaxValue;
                    foreach (var p in line) { float d = (p - c).sqrMagnitude; if (d < best) { best = d; mid = p; } }
                }
                if (Vector3.Dot(n, c - mid) < 0f) inward++;
            }
            if (inward * 2 <= t.Length / 3) return;
            for (int i = 0; i < t.Length; i += 3) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
            mesh.triangles = t;
            mesh.RecalculateNormals();
        }
    }

    /// <summary>
    /// A ridden BLAST shape in the world. While ridden it sits under your feet, facing where you ride; let go
    /// and it rushes on by itself for a moment, then shrinks away.
    /// </summary>
    public class BlastShape : MonoBehaviour
    {
        const int MaxFree = 4;      // shapes still rolling on / fading at once (older ones go at once)
        const float RollSeconds = 2.5f, ShrinkSeconds = 0.8f;
        static readonly List<BlastShape> free = new List<BlastShape>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => free.Clear();

        Material mat;
        bool released;
        Vector3 velocity;
        float age, scale, hold = RollSeconds;

        /// <summary>A shape object; with a <paramref name="gradient"/> texture it is coloured bottom to top by it.</summary>
        public static BlastShape Create(Mesh mesh, Color color, Texture gradient = null)
        {
            var go = new GameObject("Blast Shape");
            var s = go.AddComponent<BlastShape>();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            s.mat = MagicMaterials.Lit(gradient != null ? Color.white : color, 0.6f);
            if (gradient != null) SpellColours.UseGradient(s.mat, gradient);
            r.sharedMaterial = s.mat;
            // No real-time shadow: a big shape doubles its cost in the shadow pass (worst on Quest).
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = Vector3.zero;
            return s;
        }

        /// <summary>Under the rider: <paramref name="origin"/> is where the shape's origin goes (see BlastRide).</summary>
        public void Ride(Vector3 origin, Vector3 heading, float size)
        {
            scale = size;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(heading, Vector3.up));
            transform.localScale = Vector3.one * size;
        }

        /// <summary>You let go: the shape rushes on by itself for <paramref name="holdSeconds"/>, then shrinks away.</summary>
        public void Release(Vector3 v, float holdSeconds = RollSeconds)
        {
            released = true;
            hold = holdSeconds;
            velocity = new Vector3(v.x, 0f, v.z);
            age = 0f;
            free.Add(this);
            while (free.Count > MaxFree)
            {
                if (free[0] != null) Destroy(free[0].gameObject);
                free.RemoveAt(0);
            }
        }

        void Update()
        {
            if (!released) return;
            float dt = Time.deltaTime;
            age += dt;
            transform.position += velocity * dt;
            velocity *= Mathf.Exp(-0.6f * dt);
            if (age > hold)
            {
                float k = 1f - Mathf.Clamp01((age - hold) / ShrinkSeconds);
                transform.localScale = Vector3.one * scale * MagicBuild.Smooth01(k);
                if (k <= 0f) Destroy(gameObject);
            }
        }

        void OnDestroy()
        {
            free.Remove(this);
            if (mat != null) Destroy(mat);
        }
    }
}
