using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The Fire element's flame jet: a big cone of fire from the staff tip toward a destination.
    ///
    /// Look (modelled on a classic animated fire blast): narrow and white-hot at the staff, widening into
    /// a huge cone of sharp, jagged flame tongues - yellow inside, orange and red at the edges - that
    /// stream outward. It is built from:
    /// - three view-facing ribbons (red outer flame, orange body, white-yellow core) with a jagged
    ///   tongue texture, each scrolling at a different speed so the tongues slide over each other;
    /// - a flame "sheath": a cone-shaped tube around the jet with ragged, licking edges, so the jet has
    ///   volume from any angle (also when seen from behind, riding it);
    /// - two pale air rings that swirl around the jet and travel along it;
    /// - embers, a warm light, and a splash of fire where it hits something.
    /// The path snakes toward its end in soft curves (two slow waves at right angles, travelling along
    /// the jet), pinned at the staff and at the destination so it always arrives where it is aimed.
    ///
    /// Everything is generated in code. Call <see cref="Show"/> every frame while blasting; it fades
    /// out by itself when not shown.
    /// </summary>
    public class FireBlast : MonoBehaviour
    {
        const int Points = 40;
        const int Radial = 12;
        const int RingPoints = 26;

        /// <summary>Overall size of the flames (1 = default, 2 = twice as wide).</summary>
        public static float Size = 1f;
        /// <summary>Width of the cone's far end for a short blast (m).</summary>
        public static float StartWidth = 1.8f;
        /// <summary>The far end gets this much wider per metre of flame length.</summary>
        public static float Spread = 0.3f;
        /// <summary>Widest the cone gets (m).</summary>
        public static float MaxWidth = 10f;
        /// <summary>How far the path swings to the side, as a fraction of its length (capped below).</summary>
        public static float WobbleAmount = 0.07f;
        /// <summary>Largest sideways swing in metres.</summary>
        public static float MaxWobble = 1.8f;

        static Texture2D tongueTexture;

        LineRenderer outer, body, core;
        LineRenderer[] rings;
        Material outerMat, bodyMat, coreMat, sheathMat;
        AnimationCurve outerCurve, sheathCurve;
        Gradient sheathColors;
        Mesh sheathMesh;
        MeshRenderer sheathRenderer;
        Vector3[] sheathVerts;
        Vector2[] sheathUVs;
        Color[] sheathCols;
        Light glow;

        readonly Vector3[] path = new Vector3[Points];
        readonly Vector3[] ringPts = new Vector3[RingPoints];
        Vector3 frameUp;
        float visible;
        bool wanted;
        float seed;
        float emberTimer;
        ElementInfo info;
        MagicFX fx;

        // ---------------------------------------------------------------- results of the last Show

        /// <summary>Flame length this frame (m), after stopping at a surface.</summary>
        public float Length { get; private set; }
        /// <summary>Width of the cone's far end this frame (m).</summary>
        public float EndWidth { get; private set; }
        /// <summary>True if the flame ran into something this frame (see <see cref="Hit"/>).</summary>
        public bool HitSurface { get; private set; }
        public RaycastHit Hit { get; private set; }

        /// <summary>Point on the (wobbly) flame path, u = 0 at the staff, 1 at the end.</summary>
        public Vector3 PointAt(float u)
        {
            float f = Mathf.Clamp01(u) * (Points - 1);
            int i = Mathf.Min((int)f, Points - 2);
            return Vector3.Lerp(path[i], path[i + 1], f - i);
        }

        /// <summary>Radius of the flame at u (m).</summary>
        public float RadiusAt(float u) => EndWidth * 0.5f * outerCurve.Evaluate(Mathf.Clamp01(u));

        // ---------------------------------------------------------------- building

        public static FireBlast Create(MagicFX fx)
        {
            var go = new GameObject("Fire Blast");
            var b = go.AddComponent<FireBlast>();
            b.fx = fx;
            b.info = ElementDatabase.Get(MagicElement.Fire);
            b.Build();
            return b;
        }

        void Build()
        {
            seed = Random.Range(0f, 100f);
            outerMat = MagicMaterials.Additive(TongueTexture);
            bodyMat = MagicMaterials.Additive(TongueTexture);
            coreMat = MagicMaterials.Additive(MagicMaterials.SoftDot);
            sheathMat = MagicMaterials.Additive(TongueTexture);

            // Width curves: a cone, narrow at the staff and widest near the end.
            outerCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.12f, 0.2f), new Keyframe(0.55f, 0.7f), new Keyframe(0.9f, 1f), new Keyframe(1f, 0.85f));
            sheathCurve = new AnimationCurve(new Keyframe(0f, 0.03f), new Keyframe(0.15f, 0.18f), new Keyframe(0.6f, 0.62f), new Keyframe(0.92f, 0.85f), new Keyframe(1f, 0.7f));

            outer = Layer("Outer Flame", outerMat, outerCurve,
                Grad(new Color(1f, 0.6f, 0.2f), new Color(1f, 0.32f, 0.06f), new Color(0.85f, 0.1f, 0.04f), 0.75f));
            body = Layer("Flame Body", bodyMat,
                new AnimationCurve(new Keyframe(0f, 0.06f), new Keyframe(0.2f, 0.25f), new Keyframe(0.65f, 0.65f), new Keyframe(1f, 0.5f)),
                Grad(new Color(1f, 0.92f, 0.55f), new Color(1f, 0.62f, 0.15f), new Color(1f, 0.35f, 0.05f), 0.9f));
            core = Layer("Flame Core", coreMat,
                new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.3f, 0.3f), new Keyframe(0.8f, 0.32f), new Keyframe(1f, 0f)),
                Grad(Color.white, new Color(1f, 0.97f, 0.75f), new Color(1f, 0.8f, 0.4f), 1f));

            sheathColors = Grad(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.55f, 0.12f), new Color(0.9f, 0.15f, 0.05f), 0.55f);
            BuildSheath();

            // Air rings swirling around the jet.
            var ringMat = MagicMaterials.Alpha();
            rings = new LineRenderer[2];
            for (int k = 0; k < rings.Length; k++)
            {
                rings[k] = MagicBuild.Line("Air Ring " + k, transform, ringMat, 0.08f, new Color(1f, 0.95f, 0.9f, 0f), worldSpace: true);
                rings[k].positionCount = RingPoints;
                rings[k].widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, 1f), new Keyframe(0.8f, 0.7f), new Keyframe(1f, 0f));
            }

            var lightGo = new GameObject("Flame Light");
            lightGo.transform.SetParent(transform, false);
            glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.55f, 0.2f);
            glow.range = 10f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;

            SetActive(false);
        }

        LineRenderer Layer(string name, Material mat, AnimationCurve width, Gradient colors)
        {
            var lr = MagicBuild.Line(name, transform, mat, 1f, Color.white, worldSpace: true);
            lr.widthCurve = width;
            lr.colorGradient = colors;
            lr.textureMode = LineTextureMode.Tile;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 3;
            lr.alignment = LineAlignment.View;
            lr.positionCount = Points;
            return lr;
        }

        void BuildSheath()
        {
            var go = new GameObject("Flame Sheath");
            go.transform.SetParent(transform, false);
            sheathMesh = new Mesh { name = "ML_FlameSheath" };
            sheathMesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = sheathMesh;
            sheathRenderer = go.AddComponent<MeshRenderer>();
            sheathRenderer.sharedMaterial = sheathMat;
            MagicBuild.NoShadows(go);

            int cols = Radial + 1;
            sheathVerts = new Vector3[cols * Points];
            sheathUVs = new Vector2[cols * Points];
            sheathCols = new Color[cols * Points];
            var tris = new int[(Points - 1) * Radial * 6];
            int t = 0;
            for (int i = 0; i < Points - 1; i++)
            for (int j = 0; j < Radial; j++)
            {
                int a = i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
            sheathMesh.vertices = sheathVerts;
            sheathMesh.uv = sheathUVs;
            sheathMesh.colors = sheathCols;
            sheathMesh.triangles = tris;
        }

        static Gradient Grad(Color start, Color mid, Color end, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(start, 0f), new GradientColorKey(mid, 0.45f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(alpha * 0.8f, 0f), new GradientAlphaKey(alpha, 0.25f), new GradientAlphaKey(alpha * 0.85f, 0.8f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>
        /// Sharp flame tongues: many pointed streaks of different lengths and thickness, thick at their
        /// base and pointed toward the end of the jet, over a soft glowing band. Tiles along the jet.
        /// </summary>
        static Texture2D TongueTexture
        {
            get
            {
                if (tongueTexture != null) return tongueTexture;
                const int w = 256, h = 64, count = 26;
                var rnd = new System.Random(4711);
                float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
                var cu = new float[count]; var cv = new float[count]; var len = new float[count];
                var thick = new float[count]; var power = new float[count]; var bend = new float[count];
                for (int k = 0; k < count; k++)
                {
                    cv[k] = R(-0.8f, 0.8f);
                    cu[k] = R(0f, 1f);
                    len[k] = R(0.2f, 0.65f);
                    thick[k] = R(0.07f, 0.2f) * (1f - Mathf.Abs(cv[k]) * 0.45f);
                    power[k] = R(0.55f, 1f);
                    bend[k] = R(-0.12f, 0.12f);
                }

                tongueTexture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "ML_FlameTongues", wrapMode = TextureWrapMode.Repeat };
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float v = (y + 0.5f) / h * 2f - 1f;
                    float keep = 1f;
                    for (int k = 0; k < count; k++)
                    {
                        float du = u - cu[k]; du -= Mathf.Floor(du);       // 0..1, wraps around
                        if (du > len[k]) continue;
                        float s = du / len[k];                               // 0 at the base, 1 at the tip
                        float half = thick[k] * Mathf.Pow(1f - s, 0.75f) * Mathf.SmoothStep(0f, 1f, s / 0.08f);
                        if (half <= 0.001f) continue;
                        float centre = cv[k] + bend[k] * s * s;
                        float dv = Mathf.Abs(v - centre);
                        float a = power[k] * Mathf.Clamp01((half - dv) / (half * 0.45f));
                        keep *= 1f - a;
                    }
                    float tongues = 1f - keep;
                    float band = 0.3f * Mathf.Exp(-v * v * 4f);
                    float edge = Mathf.Clamp01((1f - Mathf.Abs(v)) * 4f);
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((tongues + band) * edge));
                }
                tongueTexture.SetPixels(px);
                tongueTexture.Apply(true);
                return tongueTexture;
            }
        }

        // ---------------------------------------------------------------- per frame

        /// <summary>Keeps the blast on this frame: from origin along dir, up to length (or the first surface).</summary>
        /// <returns>The destination point where the flame ends.</returns>
        public Vector3 Show(Vector3 origin, Vector3 dir, float length)
        {
            wanted = true;
            if (!outer.gameObject.activeSelf) SetActive(true);
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;

            // The flame stops at the first surface it hits.
            HitSurface = Physics.Raycast(origin, dir, out RaycastHit hit, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Hit = hit;
            float len = HitSurface ? hit.distance : length;
            Length = len;
            Vector3 end = origin + dir * len;

            // Two directions at right angles to the jet for the curvy wobble.
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(dir, Vector3.right);
            side.Normalize();
            frameUp = Vector3.Cross(side, dir);

            float t = Time.time;
            float amp = Mathf.Min(len * WobbleAmount, MaxWobble) * Size;
            for (int i = 0; i < Points; i++)
            {
                float u = i / (float)(Points - 1);
                float envelope = Mathf.Sin(u * Mathf.PI) * Mathf.Lerp(0.6f, 1f, u); // pinned at both ends
                float wx = Mathf.Sin(u * 2.3f * Mathf.PI - t * 5.5f + seed)
                         + 0.35f * (Mathf.PerlinNoise(u * 3f + t * 1.7f, seed) - 0.5f) * 2f;
                float wy = Mathf.Sin(u * 1.7f * Mathf.PI - t * 4.1f + seed * 1.3f)
                         + 0.35f * (Mathf.PerlinNoise(seed, u * 3f + t * 1.9f) - 0.5f) * 2f;
                path[i] = Vector3.Lerp(origin, end, u) + (side * wx + frameUp * wy * 0.7f) * (amp * envelope);
            }
            outer.SetPositions(path);
            body.SetPositions(path);
            core.SetPositions(path);

            // Size: the cone's far end widens with the flame's length. Flicker it.
            float flicker = 0.9f + 0.2f * Mathf.PerlinNoise(t * 9f, seed);
            EndWidth = Mathf.Min(StartWidth + len * Spread, MaxWidth) * Size;
            float w = EndWidth * flicker * visible;
            outer.widthMultiplier = w;
            body.widthMultiplier = w * 0.85f;
            core.widthMultiplier = w * 0.6f;

            // Tongues stream outward along the jet, each layer at its own speed.
            ScrollAndTile(outerMat, len, 2.2f, t, 0f);
            ScrollAndTile(bodyMat, len, 3.4f, t, 0.37f);

            UpdateSheath(len, w, t);
            UpdateRings(t, w);

            glow.transform.position = PointAt(0.6f);
            glow.range = Mathf.Clamp(len * 0.8f, 6f, 25f);
            glow.intensity = 4f * visible * flicker;

            // Embers flying off the jet, and a splash of fire where it hits.
            emberTimer -= Time.deltaTime;
            if (emberTimer <= 0f && fx != null)
            {
                emberTimer = 0.025f;
                float u = Random.Range(0.3f, 1f);
                fx.Burst(PointAt(u) + Random.insideUnitSphere * RadiusAt(u) * 0.6f, info, 3, 1.8f, false, 0.09f);
                if (HitSurface) fx.Burst(hit.point + hit.normal * 0.15f, info, 6, 3.5f, false, 0.14f);
            }
            return end;
        }

        void UpdateSheath(float len, float width, float t)
        {
            int cols = Radial + 1;
            for (int i = 0; i < Points; i++)
            {
                float u = i / (float)(Points - 1);
                Vector3 tangent = path[Mathf.Min(i + 1, Points - 1)] - path[Mathf.Max(i - 1, 0)];
                tangent.Normalize();
                Vector3 n1 = Vector3.Cross(tangent, frameUp);
                if (n1.sqrMagnitude < 1e-4f) n1 = Vector3.Cross(tangent, Vector3.right);
                n1.Normalize();
                Vector3 n2 = Vector3.Cross(tangent, n1);

                float radius = width * 0.5f * sheathCurve.Evaluate(u);
                Color c = sheathColors.Evaluate(u);
                c.a *= visible;
                for (int j = 0; j <= Radial; j++)
                {
                    float ang = j / (float)Radial * Mathf.PI * 2f;
                    // Ragged, licking edge: the radius ripples around and along the jet.
                    float lick = 1f + 0.2f * Mathf.Sin(ang * 3f + u * 11f - t * 13f + seed)
                                    + 0.12f * Mathf.Sin(ang * 5f - u * 17f - t * 19f);
                    int idx = i * cols + j;
                    sheathVerts[idx] = path[i] + (n1 * Mathf.Cos(ang) + n2 * Mathf.Sin(ang)) * (radius * lick);
                    sheathUVs[idx] = new Vector2(u * Mathf.Max(1f, len / 4f) - t * 1.6f, j / (float)Radial * 2f);
                    sheathCols[idx] = c;
                }
            }
            sheathMesh.vertices = sheathVerts;
            sheathMesh.uv = sheathUVs;
            sheathMesh.colors = sheathCols;
            sheathMesh.RecalculateBounds();
        }

        void UpdateRings(float t, float width)
        {
            for (int k = 0; k < rings.Length; k++)
            {
                // Each ring rides out along the jet, fading in and out, swirling as it goes.
                float p = Mathf.Repeat(t * 0.8f + k * 0.5f, 1f);
                float u = Mathf.Lerp(0.2f, 0.85f, p);
                Vector3 centre = PointAt(u);
                Vector3 tangent = (PointAt(u + 0.02f) - PointAt(u - 0.02f)).normalized;
                Vector3 n1 = Vector3.Cross(tangent, frameUp);
                if (n1.sqrMagnitude < 1e-4f) n1 = Vector3.Cross(tangent, Vector3.right);
                n1.Normalize();
                Vector3 n2 = Vector3.Cross(tangent, n1);
                float r = RadiusAt(u) * 1.2f + 0.2f;
                float spin = t * 4f + k * Mathf.PI;
                for (int i = 0; i < RingPoints; i++)
                {
                    float s = i / (float)(RingPoints - 1);
                    float ang = spin + s * Mathf.PI * 1.65f;                 // an open swirl, not a closed ring
                    float rr = r * Mathf.Lerp(0.9f, 1.2f, s);
                    ringPts[i] = centre + (n1 * Mathf.Cos(ang) + n2 * Mathf.Sin(ang)) * rr + tangent * (s - 0.5f) * r * 0.5f;
                }
                rings[k].SetPositions(ringPts);
                rings[k].widthMultiplier = Mathf.Max(0.05f, width * 0.03f);
                MagicBuild.SetLineColor(rings[k], new Color(1f, 0.95f, 0.88f, 0.45f * Mathf.Sin(p * Mathf.PI) * visible));
            }
        }

        static void ScrollAndTile(Material m, float len, float speed, float t, float offsetV)
        {
            var scale = new Vector2(Mathf.Max(1f, len / 5f), 1f);
            var offset = new Vector2(-t * speed, offsetV);
            if (m.HasProperty("_BaseMap")) { m.SetTextureScale("_BaseMap", scale); m.SetTextureOffset("_BaseMap", offset); }
            else { m.mainTextureScale = scale; m.mainTextureOffset = offset; }
        }

        /// <summary>Lets the blast fade out (it disappears on its own).</summary>
        public void Hide() => wanted = false;

        void LateUpdate()
        {
            visible = Mathf.MoveTowards(visible, wanted ? 1f : 0f, Time.deltaTime / (wanted ? 0.08f : 0.2f));
            if (!wanted)
            {
                // Fading out: the flame thins and dims in place.
                outer.widthMultiplier *= 0.85f; body.widthMultiplier *= 0.85f; core.widthMultiplier *= 0.85f;
                glow.intensity *= 0.8f;
                for (int i = 0; i < sheathCols.Length; i++) sheathCols[i].a *= 0.8f;
                sheathMesh.colors = sheathCols;
                foreach (var r in rings) MagicBuild.SetLineColor(r, Color.clear);
                if (visible <= 0f && outer.gameObject.activeSelf) SetActive(false);
            }
            wanted = false; // must be shown again next frame
        }

        void SetActive(bool on)
        {
            outer.gameObject.SetActive(on);
            body.gameObject.SetActive(on);
            core.gameObject.SetActive(on);
            sheathRenderer.gameObject.SetActive(on);
            foreach (var r in rings) r.gameObject.SetActive(on);
            glow.enabled = on;
        }
    }
}
