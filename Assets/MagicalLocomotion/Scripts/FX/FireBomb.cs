using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The Fire bomb: a huge explosion centred on the player.
    ///
    /// - A white-hot flash and a billowing fireball of glowing puffs (white, yellow, orange, red) that
    ///   bursts outward and up into a mushroom, then rolls into dark smoke that rises and drifts away.
    /// - A shockwave: a ring of fire racing along the ground (it follows the hills) out to
    ///   <see cref="Radius"/>, with a dust ring behind it.
    /// - Everything the shockwave passes catches fire: a burned crater in the middle and fires scattered
    ///   across the whole area, lighting up as the wave reaches them (they burn down to ash and heal
    ///   like the blast's trail, see <see cref="BurnTrail"/>).
    /// - Loose physics objects in range are thrown away from the centre.
    ///
    /// Size: by default the blast covers 50% of the meadow's area (a circle with half the area of one
    /// meadow tile, radius = Size x sqrt(0.5 / pi), about 0.4 x the meadow's side).
    /// </summary>
    public class FireBomb : MonoBehaviour
    {
        /// <summary>Share of the meadow's area the explosion covers (0.5 = 50%).</summary>
        public static float AreaShare = 0.5f;
        /// <summary>If true the area is the whole tiled world instead of one meadow tile.</summary>
        public static bool UseWholeWorld = false;
        /// <summary>Set above 0 to use a fixed radius in metres instead.</summary>
        public static float RadiusOverride = 0f;
        /// <summary>Seconds the shockwave needs to reach the edge.</summary>
        public static float ShockSeconds = 3.5f;
        /// <summary>Size of the fireball (1 = default).</summary>
        public static float FireballScale = 1f;

        /// <summary>Explosion radius in metres.</summary>
        public static float Radius
        {
            get
            {
                if (RadiusOverride > 0f) return RadiusOverride;
                float side = UseWholeWorld ? MeadowBuilder.WorldSize : MeadowBuilder.Size;
                return side * Mathf.Sqrt(AreaShare / Mathf.PI); // circle area = AreaShare x side^2
            }
        }

        struct Puff
        {
            public Vector3 pos, vel;
            public float size, grow, age, life, drag, delay, spin;
        }

        const int RingPoints = 160;

        readonly List<Puff> fire = new List<Puff>(), smoke = new List<Puff>();
        readonly List<Vector3> fv = new List<Vector3>(), sv = new List<Vector3>();
        readonly List<Vector2> fuv = new List<Vector2>(), suv = new List<Vector2>();
        readonly List<Color> fc = new List<Color>(), sc = new List<Color>();
        readonly List<int> ft = new List<int>(), st = new List<int>();
        readonly Vector3[] ringPts = new Vector3[RingPoints];

        Mesh fireMesh, smokeMesh;
        LineRenderer shockRing, dustRing;
        Light flashLight;
        Transform head;
        Vector3 centre;
        float radius, time, flameSize = 1f;

        /// <summary>
        /// Sets off a fire bomb at centre (the player's feet). ignore = the player's root.
        /// flameScale = size of the fireball and smoke (1 = normal; a longer charge makes it bigger).
        /// The blast radius does not change with it.
        /// </summary>
        public static FireBomb Explode(Vector3 centre, MagicFX fx, Transform head, Transform ignore, float flameScale = 1f)
        {
            var go = new GameObject("Fire Bomb");
            go.transform.position = centre;
            var b = go.AddComponent<FireBomb>();
            b.Init(centre, fx, head, ignore, flameScale);
            return b;
        }

        void Init(Vector3 c, MagicFX fx, Transform h, Transform ignore, float flameScale)
        {
            centre = c;
            head = h;
            radius = Radius;

            fireMesh = MakeMesh("Fireball", MagicMaterials.Additive(MagicMaterials.SoftDot));
            var smokeMat = MagicMaterials.Alpha(MagicMaterials.SoftDot);
            smokeMat.renderQueue -= 5;
            smokeMesh = MakeMesh("Smoke", smokeMat);

            float s = FireballScale * Mathf.Max(0.1f, flameScale);
            flameSize = s;
            // Fireball: puffs bursting outward (more upward than down).
            for (int i = 0; i < 80; i++)
            {
                Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + 0.1f; d.Normalize();
                fire.Add(new Puff
                {
                    pos = centre + d * Random.Range(0f, 2f) * s,
                    vel = d * Random.Range(12f, 30f) * s,
                    size = Random.Range(3f, 6f) * s, grow = Random.Range(6f, 10f) * s,
                    life = Random.Range(1.2f, 2.4f), drag = 2.2f, delay = Random.Range(0f, 0.12f), spin = Random.value,
                });
            }
            // Mushroom stem and cap: puffs shooting straight up and spreading at the top.
            for (int i = 0; i < 35; i++)
            {
                Vector3 side = Random.insideUnitSphere; side.y = 0f;
                fire.Add(new Puff
                {
                    pos = centre + side * 3f * s,
                    vel = (Vector3.up * Random.Range(18f, 34f) + side * Random.Range(4f, 10f)) * s,
                    size = Random.Range(4f, 7f) * s, grow = Random.Range(5f, 9f) * s,
                    life = Random.Range(1.6f, 2.8f), drag = 1.2f, delay = Random.Range(0.05f, 0.35f), spin = Random.value,
                });
            }
            // Dark smoke rolling up after the fire.
            for (int i = 0; i < 60; i++)
            {
                Vector3 side = Random.insideUnitSphere; side.y = 0f;
                smoke.Add(new Puff
                {
                    pos = centre + side * Random.Range(2f, 14f) * s + Vector3.up * Random.Range(2f, 25f) * s,
                    vel = (Vector3.up * Random.Range(4f, 10f) + side * Random.Range(1f, 4f)) * s,
                    size = Random.Range(8f, 14f) * s, grow = Random.Range(3f, 6f) * s,
                    life = Random.Range(5f, 9f), drag = 0.4f, delay = Random.Range(0.4f, 1.4f), spin = Random.value,
                });
            }

            // Shockwave: a fiery ring along the ground and a dust ring just behind it.
            shockRing = MagicBuild.Line("Shockwave", transform, MagicMaterials.Additive(MagicMaterials.SoftDot), 8f, new Color(1f, 0.6f, 0.2f, 1f), worldSpace: true, loop: true);
            shockRing.positionCount = RingPoints;
            shockRing.textureMode = LineTextureMode.Stretch;
            dustRing = MagicBuild.Line("Dust Ring", transform, MagicMaterials.Alpha(MagicMaterials.SoftDot), 16f, new Color(0.45f, 0.35f, 0.25f, 0.5f), worldSpace: true, loop: true);
            dustRing.positionCount = RingPoints;
            dustRing.alignment = LineAlignment.TransformZ;
            dustRing.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lies flat on the ground

            var lightGo = new GameObject("Explosion Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.position = centre + Vector3.up * 10f;
            flashLight = lightGo.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.6f, 0.25f);
            flashLight.range = Mathf.Clamp(radius * 0.5f, 60f, 400f);
            flashLight.intensity = 20f * Mathf.Sqrt(Mathf.Max(0.1f, flameScale));
            flashLight.shadows = LightShadows.None;

            if (fx != null)
            {
                var fireInfo = ElementDatabase.Get(MagicElement.Fire);
                fx.Flash(new Color(1f, 0.85f, 0.6f), 0.9f);
                fx.Burst(centre + Vector3.up, fireInfo, 300, 25f * s, false, 0.35f * s);
                fx.Burst(centre + Vector3.up * 0.3f, fireInfo, 200, 35f, true, 0.3f);
            }

            ScorchArea(fx, ignore);
            PushObjects();
        }

        Mesh MakeMesh(string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = Vector3.zero; // vertices are in world space
            var mesh = new Mesh { name = "ML_Bomb" + name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            MagicBuild.NoShadows(go);
            return mesh;
        }

        /// <summary>A burned crater in the middle, and fires scattered across the area as the wave passes.</summary>
        void ScorchArea(MagicFX fx, Transform ignore)
        {
            var trail = BurnTrail.Get(fx, head);
            float shockSpeed = radius / ShockSeconds;
            float crater = Mathf.Min(40f, radius * 0.3f);

            for (int i = 0; i < 110; i++) ScorchAt(trail, Random.insideUnitCircle * crater, Random.Range(6f, 9f), shockSpeed, ignore);
            for (int i = 0; i < 260; i++)
            {
                // More fires near the middle, fewer toward the edge.
                Vector2 dir = Random.insideUnitCircle.normalized;
                float r = Mathf.Lerp(crater, radius, Mathf.Pow(Random.value, 1.4f));
                ScorchAt(trail, dir * r, Random.Range(7f, 12f), shockSpeed, ignore);
            }
        }

        void ScorchAt(BurnTrail trail, Vector2 offset, float size, float shockSpeed, Transform ignore)
        {
            Vector3 p = centre + new Vector3(offset.x, 0f, offset.y);
            if (!Physics.Raycast(p + Vector3.up * 300f, Vector3.down, out RaycastHit hit, 800f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if (hit.normal.y < 0.45f || (ignore != null && hit.collider.transform.IsChildOf(ignore))) return;
            trail.Scorch(hit.point, hit.normal, size, offset.magnitude / shockSpeed);
        }

        void PushObjects()
        {
            foreach (var col in Physics.OverlapSphere(centre, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var rb = col.attachedRigidbody;
                if (rb == null || rb.isKinematic) continue;
                float falloff = 1f - Mathf.Clamp01(Vector3.Distance(rb.position, centre) / radius);
                rb.AddExplosionForce(40f * falloff, centre, radius, 2f, ForceMode.VelocityChange);
            }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            time += dt;

            Transform cam = head != null ? head : (Camera.main != null ? Camera.main.transform : null);
            Vector3 right = cam != null ? cam.right : Vector3.right, up = cam != null ? cam.up : Vector3.up;

            UpdatePuffs(fire, dt, fv, fuv, fc, ft, right, up, true);
            UpdatePuffs(smoke, dt, sv, suv, sc, st, right, up, false);
            Apply(fireMesh, fv, fuv, fc, ft);
            Apply(smokeMesh, sv, suv, sc, st);

            UpdateRings();
            flashLight.intensity = 20f * Mathf.Sqrt(flameSize) * Mathf.Pow(Mathf.Clamp01(1f - time / 2f), 2f);

            if (time > 12f) Destroy(gameObject);
        }

        void UpdatePuffs(List<Puff> puffs, float dt, List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t,
                         Vector3 right, Vector3 up, bool isFire)
        {
            v.Clear(); uv.Clear(); c.Clear(); t.Clear();
            for (int i = 0; i < puffs.Count; i++)
            {
                Puff p = puffs[i];
                if (p.delay > 0f) { p.delay -= dt; puffs[i] = p; continue; }
                p.age += dt;
                if (p.age >= p.life) { puffs[i] = p; continue; }
                p.vel *= Mathf.Exp(-p.drag * dt);
                if (isFire) p.vel += Vector3.up * 3f * dt;  // hot air rises
                p.pos += p.vel * dt;
                p.size += p.grow * dt * (1f - p.age / p.life);
                puffs[i] = p;

                float k = p.age / p.life;
                Color col;
                if (isFire)
                {
                    // white -> yellow -> orange -> red -> gone
                    col = k < 0.15f ? Color.Lerp(new Color(1f, 1f, 0.9f), new Color(1f, 0.85f, 0.35f), k / 0.15f)
                        : k < 0.45f ? Color.Lerp(new Color(1f, 0.85f, 0.35f), new Color(1f, 0.45f, 0.08f), (k - 0.15f) / 0.3f)
                        : Color.Lerp(new Color(1f, 0.45f, 0.08f), new Color(0.7f, 0.1f, 0.03f), (k - 0.45f) / 0.55f);
                    col.a = Mathf.Clamp01(Mathf.Min(p.age / 0.08f, 1f) * (1f - k * k)) * 0.85f;
                }
                else
                {
                    float g = Mathf.Lerp(0.12f, 0.3f, k);
                    col = new Color(g, g * 0.95f, g * 0.9f, 0.55f * Mathf.Min(p.age / 0.6f, 1f) * (1f - k));
                }

                // Camera-facing quad, turned a little per puff so the blobs don't line up.
                float ang = p.spin * Mathf.PI * 2f + p.age * 0.5f;
                Vector3 r = (right * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * (p.size * 0.5f);
                Vector3 u = (-right * Mathf.Sin(ang) + up * Mathf.Cos(ang)) * (p.size * 0.5f);
                int b = v.Count;
                v.Add(p.pos - r - u); v.Add(p.pos + r - u); v.Add(p.pos + r + u); v.Add(p.pos - r + u);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                c.Add(col); c.Add(col); c.Add(col); c.Add(col);
                t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
            }
        }

        static void Apply(Mesh mesh, List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t)
        {
            mesh.Clear();
            if (v.Count == 0) return;
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
        }

        void UpdateRings()
        {
            float k = Mathf.Clamp01(time / ShockSeconds);
            bool on = k < 1f;
            shockRing.enabled = dustRing.enabled = on;
            if (!on) return;

            // Fast at first, slowing toward the edge.
            float r = radius * (1f - (1f - k) * (1f - k) * 0.85f) * Mathf.Min(1f, time / 0.05f);
            float rDust = Mathf.Max(0.5f, r * 0.92f);
            var terrain = Terrain.activeTerrain;

            for (int i = 0; i < RingPoints; i++)
            {
                float a = i / (float)RingPoints * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ringPts[i] = OnGround(centre + dir * r, terrain) + Vector3.up * 1.5f;
            }
            shockRing.SetPositions(ringPts);
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i / (float)RingPoints * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ringPts[i] = OnGround(centre + dir * rDust, terrain) + Vector3.up * 0.4f;
            }
            dustRing.SetPositions(ringPts);

            float fade = 1f - k;
            shockRing.widthMultiplier = Mathf.Lerp(4f, 14f, k);
            dustRing.widthMultiplier = Mathf.Lerp(6f, 30f, k);
            MagicBuild.SetLineColor(shockRing, new Color(1f, 0.6f, 0.2f, fade));
            MagicBuild.SetLineColor(dustRing, new Color(0.45f, 0.35f, 0.25f, 0.5f * fade));
        }

        Vector3 OnGround(Vector3 p, Terrain terrain)
        {
            if (terrain == null) { p.y = centre.y; return p; }
            Vector3 o = terrain.transform.position, s = terrain.terrainData.size;
            Vector3 q = new Vector3(Mathf.Clamp(p.x, o.x, o.x + s.x), 0f, Mathf.Clamp(p.z, o.z, o.z + s.z));
            p.y = terrain.SampleHeight(q) + o.y;
            return p;
        }
    }
}
