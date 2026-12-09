using UnityEngine;
using UnityEngine.Rendering;

namespace MagicalLocomotion
{
    /// <summary>Small helpers for building the procedural scene.</summary>
    public static class MagicBuild
    {
        static Font font;

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos,
            Vector3 localScale, Material material, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<MeshRenderer>();
            if (material != null) r.sharedMaterial = material;
            if (!keepCollider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) SafeDestroy(c);
            }
            else if (type == PrimitiveType.Cylinder)
            {
                // The default capsule collider would give flat platforms a rounded top.
                var c = go.GetComponent<Collider>();
                if (c != null) SafeDestroy(c);
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            }
            return go;
        }

        /// <summary>Destroy that also works when building a scene in edit mode.</summary>
        public static void SafeDestroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        public static LineRenderer Line(string name, Transform parent, Material material, float width, Color color,
            bool worldSpace = false, bool loop = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = material;
            lr.useWorldSpace = worldSpace;
            lr.loop = loop;
            lr.widthMultiplier = width;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.textureMode = LineTextureMode.Stretch;
            SetLineColor(lr, color);
            lr.positionCount = 0;
            return lr;
        }

        public static void SetLineColor(LineRenderer lr, Color c)
        {
            lr.startColor = c;
            lr.endColor = c;
        }

        public static void SetPoints(LineRenderer lr, Vector3[] points)
        {
            lr.positionCount = points.Length;
            lr.SetPositions(points);
        }

        /// <summary>Circle in the local XY plane.</summary>
        public static Vector3[] Circle(float radius, int segments, float z = 0f, float startDeg = 0f, float arcDeg = 360f)
        {
            bool closed = Mathf.Approximately(arcDeg, 360f);
            int count = closed ? segments : segments + 1;
            var pts = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float a = (startDeg + arcDeg * i / segments) * Mathf.Deg2Rad;
                pts[i] = new Vector3(Mathf.Sin(a) * radius, Mathf.Cos(a) * radius, z);
            }
            return pts;
        }

        /// <summary>Circle in the XZ plane (for things lying on the ground).</summary>
        public static Vector3[] GroundCircle(float radius, int segments, float y = 0f)
        {
            var pts = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                pts[i] = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
            }
            return pts;
        }

        public static TextMesh Text(string name, Transform parent, string text, float characterSize, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, int fontSize = 64)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = text;
            tm.fontSize = fontSize;
            tm.characterSize = characterSize;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = font.material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return tm;
        }

        public static void NoShadows(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        /// <summary>UV sphere with inward facing triangles (used for the head overlay).</summary>
        public static Mesh InvertedSphere(int lon = 24, int lat = 16)
        {
            var mesh = new Mesh { name = "ML_InvertedSphere" };
            var verts = new Vector3[(lon + 1) * (lat + 1)];
            for (int y = 0; y <= lat; y++)
            for (int x = 0; x <= lon; x++)
            {
                float u = (float)x / lon * Mathf.PI * 2f;
                float v = (float)y / lat * Mathf.PI;
                verts[y * (lon + 1) + x] = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)) * 0.5f;
            }
            var tris = new int[lon * lat * 6];
            int t = 0;
            for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int a = y * (lon + 1) + x, b = a + 1, c = a + lon + 1, d = c + 1;
                // wound so the inside is visible
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = b; tris[t++] = d; tris[t++] = c;
            }
            var colors = new Color[verts.Length];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.colors = colors;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Flat disc in the local XY plane (facing -Z) with a radial vertex colour gradient.
        /// Use with the Alpha/Additive materials for backplates and soft glows.
        /// </summary>
        public static GameObject Disc(string name, Transform parent, float radius, Color inner, Color outer,
            Material material, int segments = 48, float z = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, 0, z);
            var mesh = new Mesh { name = name };
            var verts = new Vector3[segments + 1];
            var cols = new Color[segments + 1];
            verts[0] = Vector3.zero;
            cols[0] = inner;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                verts[i + 1] = new Vector3(Mathf.Sin(a) * radius, Mathf.Cos(a) * radius, 0f);
                cols[i + 1] = outer;
            }
            var tris = new int[segments * 3];
            for (int i = 0; i < segments; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = (i + 1) % segments + 1;
            }
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        static readonly System.Collections.Generic.List<Color> discColors = new System.Collections.Generic.List<Color>();

        /// <summary>Recolours a disc (centre and rim) without allocating.</summary>
        public static void SetDiscColors(GameObject disc, Color inner, Color outer)
        {
            var mesh = disc.GetComponent<MeshFilter>().sharedMesh;
            discColors.Clear();
            int n = mesh.vertexCount;
            if (n > 0) discColors.Add(inner);
            for (int i = 1; i < n; i++) discColors.Add(outer);
            mesh.SetColors(discColors);
        }

        public static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static float ExpLerp(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);
    }
}
