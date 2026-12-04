using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Electricity's thunderstorm. While Electricity is the active element the sky darkens, a deck of
    /// heavy storm clouds rolls in at <see cref="CloudBase"/> (above the mountain), rain pours down and
    /// lightning strikes the land every few seconds, mostly into trees and water.
    /// It fades in and out over <see cref="FadeSeconds"/>. The clouds drift with the wind and wrap around
    /// the player, so the deck never runs out wherever you fly in it.
    /// </summary>
    public class Storm : MonoBehaviour
    {
        public static Storm Instance { get; private set; }
        public static float Amount => Instance != null ? Instance.amount : 0f;

        /// <summary>Bottom of the cloud deck (m), above the mountain's peak.</summary>
        public static float CloudBase = 125f;
        public static float FadeSeconds = 3f;
        /// <summary>Seconds between lightning strikes in a full storm.</summary>
        public static float StrikeEveryMin = 2.5f, StrikeEveryMax = 7f;
        /// <summary>Set while the player travels in the clouds: the fog opens up so the land below shows.</summary>
        public static bool InClouds;
        /// <summary>A bolt hit the ground here (for thunder rumble).</summary>
        public static event System.Action<Vector3> Struck;

        const float DeckRadius = 380f;
        const int Clouds = 34;
        static readonly Vector3 Wind = new Vector3(3f, 0f, 1.5f);

        float amount, target;
        Transform follow;
        readonly List<Transform> clouds = new List<Transform>();
        Material[] cloudMats;
        static readonly Color[] CloudColors = { new Color(0.2f, 0.21f, 0.25f), new Color(0.28f, 0.29f, 0.34f), new Color(0.37f, 0.38f, 0.43f) };
        ParticleSystem rain;
        float rainRate = -1f;
        Light strikeLight;
        float nextStrike = 1.5f;
        float cloudView;
        bool fogSaved;
        float fogStart, fogEnd;

        class Bolt
        {
            public LineRenderer Main, Core, Branch1, Branch2;
            public float Age = 99f, Width = 1f;
            public Vector3 From, To;
        }
        readonly List<Bolt> bolts = new List<Bolt>();

        /// <summary>Brings the storm in (on) or lets it clear (off). <paramref name="player"/> is followed by the clouds and rain.</summary>
        public static void Set(bool on, Transform player)
        {
            if (Instance == null)
            {
                if (!on) return;
                new GameObject("Storm (Electricity)").AddComponent<Storm>();
            }
            if (player != null) Instance.follow = player;
            Instance.target = on ? 1f : 0f;
            if (on && !Instance.gameObject.activeSelf) Instance.gameObject.SetActive(true);
        }

        /// <summary>A lightning bolt from one point to another (width 1 = a normal storm bolt).</summary>
        public static void Lightning(Vector3 from, Vector3 to, float width = 1f)
        {
            if (Instance == null) return;
            Instance.Fire(from, to, width);
        }

        /// <summary>Lights the land up for a moment, like a bolt close by.</summary>
        public static void Flash(float strength)
        {
            SunCycle.StormFlash = Mathf.Max(SunCycle.StormFlash, Mathf.Clamp01(strength));
            if (Instance != null && Instance.strikeLight != null && Instance.follow != null)
            {
                Instance.strikeLight.transform.position = Instance.follow.position + Vector3.up * 30f;
                Instance.strikeLight.intensity = Mathf.Max(Instance.strikeLight.intensity, 6f * strength);
            }
        }

        void Awake()
        {
            Instance = this;
            BuildClouds();
            BuildRain();
            var lg = new GameObject("Lightning Light");
            lg.transform.SetParent(transform, false);
            strikeLight = lg.AddComponent<Light>();
            strikeLight.type = LightType.Point;
            strikeLight.range = 260f;
            strikeLight.color = new Color(0.8f, 0.85f, 1f);
            strikeLight.intensity = 0f;
            strikeLight.shadows = LightShadows.None;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            RestoreFog();
            SunCycle.StormAmount = 0f;
            if (cloudMats != null) foreach (var m in cloudMats) if (m != null) Destroy(m);
        }

        void BuildClouds()
        {
            cloudMats = new Material[CloudColors.Length];
            for (int i = 0; i < cloudMats.Length; i++) cloudMats[i] = MagicMaterials.Alpha();
            Vector3 c = follow != null ? follow.position : Vector3.zero;
            for (int i = 0; i < Clouds; i++)
            {
                var cloud = new GameObject("Storm Cloud").transform;
                cloud.SetParent(transform, false);
                cloud.position = new Vector3(c.x + Random.Range(-DeckRadius, DeckRadius), CloudBase + Random.Range(6f, 12f), c.z + Random.Range(-DeckRadius, DeckRadius));
                // A cloud is a cluster of flattened puffs.
                int puffs = Random.Range(3, 6);
                float size = Random.Range(28f, 60f);
                for (int p = 0; p < puffs; p++)
                {
                    float s = size * Random.Range(0.55f, 1f);
                    Vector3 off = new Vector3(Random.Range(-0.6f, 0.6f) * size, Random.Range(-0.1f, 0.25f) * size * 0.3f, Random.Range(-0.5f, 0.5f) * size);
                    var puff = MagicBuild.Primitive(PrimitiveType.Sphere, "Puff", cloud, off, new Vector3(s * 1.4f, s * 0.38f, s), cloudMats[Random.Range(0, cloudMats.Length)], false);
                    var r = puff.GetComponent<MeshRenderer>();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                clouds.Add(cloud);
            }
        }

        void BuildRain()
        {
            var s = Emitters.Default(new Color(0.7f, 0.75f, 0.85f, 0.55f), new Color(0.55f, 0.6f, 0.72f, 0.4f));
            s.Shape = ParticleSystemShapeType.Box;
            s.BoxSize = new Vector3(70f, 1f, 70f);
            s.Rate = 0f;
            s.LifeMin = 1.2f; s.LifeMax = 1.7f;
            s.SpeedMin = 0f; s.SpeedMax = 0f;
            s.SizeMin = 0.025f; s.SizeMax = 0.045f;
            s.Velocity = new Vector3(Wind.x * 0.6f, -28f, Wind.z * 0.6f);
            s.Noise = 0f;
            s.Additive = false;
            s.Max = 2500;
            rain = Emitters.Create("Storm Rain", transform, Vector3.zero, s);
            var r = rain.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 1f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            amount = Mathf.MoveTowards(amount, target, dt / Mathf.Max(0.1f, FadeSeconds));
            SunCycle.StormAmount = MagicBuild.Smooth01(amount);
            SunCycle.StormFlash = Mathf.MoveTowards(SunCycle.StormFlash, 0f, dt * 3.5f);
            strikeLight.intensity = Mathf.MoveTowards(strikeLight.intensity, 0f, dt * 30f);

            Vector3 centre = follow != null ? follow.position : Vector3.zero;
            MoveClouds(centre, dt);
            UpdateRain(centre);
            UpdateFog(dt);
            UpdateBolts(dt);

            if (amount > 0.6f)
            {
                nextStrike -= dt;
                if (nextStrike <= 0f)
                {
                    nextStrike = Random.Range(StrikeEveryMin, StrikeEveryMax);
                    RandomStrike(centre);
                }
            }

            if (amount <= 0f && target <= 0f)
            {
                RestoreFog();
                SunCycle.StormAmount = 0f;
                foreach (var b in bolts) Show(b, false);
                gameObject.SetActive(false);
            }
        }

        void MoveClouds(Vector3 centre, float dt)
        {
            float a = MagicBuild.Smooth01(amount);
            for (int i = 0; i < cloudMats.Length; i++)
            {
                Color c = CloudColors[i];
                c.a = 0.92f * a;
                MagicMaterials.SetColor(cloudMats[i], c);
            }
            foreach (var cloud in clouds)
            {
                Vector3 p = cloud.position + Wind * dt;
                // Wrap around the player so the deck goes on forever.
                if (p.x - centre.x > DeckRadius) p.x -= 2f * DeckRadius;
                else if (p.x - centre.x < -DeckRadius) p.x += 2f * DeckRadius;
                if (p.z - centre.z > DeckRadius) p.z -= 2f * DeckRadius;
                else if (p.z - centre.z < -DeckRadius) p.z += 2f * DeckRadius;
                cloud.position = p;
            }
        }

        void UpdateRain(Vector3 centre)
        {
            // From just above your head on the ground, from under the clouds when you are up in them.
            float y = Mathf.Min(centre.y + 22f, CloudBase - 1f);
            rain.transform.position = new Vector3(centre.x, y, centre.z);
            float rate = Mathf.Round(1300f * MagicBuild.Smooth01(amount) / 50f) * 50f;
            if (rate != rainRate)
            {
                rainRate = rate;
                var e = rain.emission;
                e.rateOverTime = rate;
            }
        }

        void UpdateFog(float dt)
        {
            if (!fogSaved)
            {
                fogSaved = true;
                fogStart = RenderSettings.fogStartDistance;
                fogEnd = RenderSettings.fogEndDistance;
            }
            cloudView = Mathf.MoveTowards(cloudView, InClouds ? 1f : 0f, dt * 1.5f);
            float a = MagicBuild.Smooth01(amount), v = MagicBuild.Smooth01(cloudView);
            // Thick rain fog on the ground; from the clouds you look far down through it.
            float start = Mathf.Lerp(Mathf.Lerp(fogStart, 35f, a), 160f, v);
            float end = Mathf.Lerp(Mathf.Lerp(fogEnd, 200f, a), 1100f, v);
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = end;
        }

        void RestoreFog()
        {
            if (!fogSaved) return;
            fogSaved = false;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
        }

        /// <summary>A strike somewhere around you, usually into the nearest tree or water.</summary>
        void RandomStrike(Vector3 centre)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), d = Random.Range(40f, 230f);
            Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
            p.y = StormTargets.GroundY(p, centre.y);
            Vector3 hit = p;
            if (Random.value < 0.7f && StormTargets.Find(p, 90f, out var t)) hit = t.Hit;
            Vector3 top = new Vector3(hit.x + Random.Range(-25f, 25f), CloudBase + 4f, hit.z + Random.Range(-25f, 25f));
            Fire(top, hit, Random.Range(0.8f, 1.5f));
            float near = Mathf.Clamp01(1f - Vector3.Distance(centre, hit) / 260f);
            SunCycle.StormFlash = Mathf.Max(SunCycle.StormFlash, 0.35f + 0.65f * near);
            strikeLight.transform.position = hit + Vector3.up * 25f;
            strikeLight.intensity = 3f + 5f * near;
        }

        void Fire(Vector3 from, Vector3 to, float width)
        {
            Bolt b = null;
            foreach (var x in bolts) if (x.Age > 0.5f) { b = x; break; }
            if (b == null)
            {
                if (bolts.Count >= 6) b = bolts[0];
                else
                {
                    b = new Bolt
                    {
                        Main = MakeLine("Lightning", 1f),
                        Core = MakeLine("Lightning Core", 0.35f),
                        Branch1 = MakeLine("Lightning Branch", 0.45f),
                        Branch2 = MakeLine("Lightning Branch", 0.4f),
                    };
                    bolts.Add(b);
                }
            }
            b.From = from; b.To = to; b.Width = width; b.Age = 0f;
            Shape(b);
            Show(b, true);
            Struck?.Invoke(to);
        }

        LineRenderer MakeLine(string name, float width)
        {
            var lr = MagicBuild.Line(name, transform, MagicMaterials.Additive(), width, Color.white, worldSpace: true);
            lr.numCapVertices = 2;
            lr.gameObject.SetActive(false);
            return lr;
        }

        static void Show(Bolt b, bool on)
        {
            b.Main.gameObject.SetActive(on);
            b.Core.gameObject.SetActive(on);
            b.Branch1.gameObject.SetActive(on);
            b.Branch2.gameObject.SetActive(on);
        }

        void Shape(Bolt b)
        {
            var main = Jagged(b.From, b.To, 0.13f, 5);
            MagicBuild.SetPoints(b.Main, main);
            MagicBuild.SetPoints(b.Core, main);
            Branch(b.Branch1, main, b.From, b.To);
            Branch(b.Branch2, main, b.From, b.To);
        }

        static void Branch(LineRenderer lr, Vector3[] main, Vector3 from, Vector3 to)
        {
            Vector3 start = main[Random.Range(main.Length / 5, main.Length * 3 / 5)];
            Vector3 dir = (to - from);
            float len = dir.magnitude * Random.Range(0.18f, 0.32f);
            Vector3 side = Vector3.Cross(dir, Random.onUnitSphere).normalized;
            Vector3 end = start + (dir.normalized * 0.7f + side * 0.7f).normalized * len;
            MagicBuild.SetPoints(lr, Jagged(start, end, 0.15f, 4));
        }

        /// <summary>Midpoint displacement: a bolt's zig-zag (2^levels + 1 points).</summary>
        static Vector3[] Jagged(Vector3 a, Vector3 b, float rough, int levels)
        {
            int n = (1 << levels) + 1;
            var pts = new Vector3[n];
            pts[0] = a; pts[n - 1] = b;
            float amp = Vector3.Distance(a, b) * rough;
            for (int step = n - 1; step > 1; step /= 2)
            {
                for (int i = 0; i + step < n; i += step)
                {
                    Vector3 m = (pts[i] + pts[i + step]) * 0.5f;
                    Vector3 r = Random.insideUnitSphere;
                    r.y *= 0.3f;
                    pts[i + step / 2] = m + r * amp;
                }
                amp *= 0.5f;
            }
            return pts;
        }

        void UpdateBolts(float dt)
        {
            foreach (var b in bolts)
            {
                if (b.Age > 0.5f) continue;
                b.Age += dt;
                if (b.Age > 0.5f) { Show(b, false); continue; }
                // Bright, then a flicker or two (re-striking the same channel), then gone.
                float bright = b.Age < 0.07f ? 1f : b.Age < 0.3f ? (Random.value < 0.35f ? 1f : 0.35f) : 1f - (b.Age - 0.3f) / 0.2f;
                if (b.Age > 0.07f && b.Age < 0.25f && Random.value < 0.15f) Shape(b);
                Color glow = new Color(0.65f, 0.75f, 1f) * bright;
                MagicMaterials.SetColor(b.Main.sharedMaterial, glow);
                MagicMaterials.SetColor(b.Core.sharedMaterial, Color.white * bright);
                MagicMaterials.SetColor(b.Branch1.sharedMaterial, glow * 0.8f);
                MagicMaterials.SetColor(b.Branch2.sharedMaterial, glow * 0.7f);
                b.Main.widthMultiplier = 1.1f * b.Width;
                b.Core.widthMultiplier = 0.35f * b.Width;
                b.Branch1.widthMultiplier = 0.45f * b.Width;
                b.Branch2.widthMultiplier = 0.4f * b.Width;
            }
        }
    }

    /// <summary>Where lightning goes: the nearest tree or water to a point.</summary>
    public static class StormTargets
    {
        public struct Target
        {
            /// <summary>Where the bolt hits: a tree's top, or the water's surface.</summary>
            public Vector3 Hit;
            /// <summary>Where someone riding the bolt lands (feet): beside the trunk, or on the bank.</summary>
            public Vector3 Landing;
            public bool Water;
        }

        static readonly Collider[] buffer = new Collider[4096];
        static Renderer meadowLake;
        static bool lookedForLake;

        /// <summary>The nearest tree or water (horizontally) within maxDistance of a point on the ground.</summary>
        public static bool Find(Vector3 near, float maxDistance, out Target target)
        {
            target = default;
            float best = maxDistance;
            bool found = false;
            if (NearestTree(near, maxDistance, out var tree, out float dt) && dt < best) { best = dt; target = tree; found = true; }
            if (NearestWater(near, best, out var water, out float dw) && dw < best) { best = dw; target = water; found = true; }
            return found;
        }

        static bool NearestTree(Vector3 near, float maxDistance, out Target target, out float distance)
        {
            target = default;
            distance = float.MaxValue;
            Collider bestTrunk = null;
            // Look close first: most of the time there is a tree near.
            foreach (float r in new[] { 50f, 140f, maxDistance })
            {
                if (r > maxDistance && r != maxDistance) continue;
                int n = Physics.OverlapSphereNonAlloc(near, r, buffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = buffer[i];
                    if (c.name != "Trunk" || c.transform.parent == null) continue;
                    string p = c.transform.parent.name;
                    if (!p.StartsWith("Tree") && !p.StartsWith("Pine")) continue;
                    float d = FlatDistance(near, c.transform.parent.position);
                    if (d < distance) { distance = d; bestTrunk = c; }
                }
                if (bestTrunk != null || r >= maxDistance) break;
            }
            if (bestTrunk == null || distance > maxDistance) return false;

            Transform tree = bestTrunk.transform.parent;
            float top = bestTrunk.bounds.max.y;
            foreach (var r in tree.GetComponentsInChildren<Renderer>()) if (r.enabled) top = Mathf.Max(top, r.bounds.max.y);
            Vector3 basePos = tree.position;
            Vector3 away = near - basePos; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            Vector3 land = basePos + away.normalized * (bestTrunk.bounds.extents.x + 1.6f);
            land.y = GroundY(land, basePos.y);
            target = new Target { Hit = new Vector3(basePos.x, top, basePos.z), Landing = land, Water = false };
            return true;
        }

        static bool NearestWater(Vector3 near, float maxDistance, out Target target, out float distance)
        {
            target = default;
            distance = maxDistance;
            bool found = false;

            // Rivers: the meadow's big river and any Water has drawn.
            foreach (var river in WaterRiver.All)
            {
                if (river == null || !river.IsUsable) continue;
                float len = river.Length;
                float bestAlong = -1f, bestD = distance;
                for (float s = 0f; s <= len; s += 3f)
                {
                    float d = FlatDistance(near, river.PointAt(s, out _));
                    if (d < bestD) { bestD = d; bestAlong = s; }
                }
                if (bestAlong < 0f) continue;
                Vector3 p = river.PointAt(bestAlong, out Vector3 tangent);
                Vector3 side = Vector3.Cross(Vector3.up, tangent); side.y = 0f;
                side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
                if (Vector3.Dot(side, near - p) < 0f) side = -side;
                Vector3 land = p + side * (river.RiverWidth * 0.5f + 1.8f);
                land.y = GroundY(land, p.y);
                distance = bestD;
                target = new Target { Hit = p, Landing = land, Water = true };
                found = true;
            }

            // Lakes Water has made.
            foreach (var lake in WaterLake.All)
            {
                if (lake == null || !lake.IsUsable) continue;
                if (LakeTarget(near, lake.Centre, lake.Radius * 0.7f, lake.Radius + 1.8f, distance, ref target, ref distance)) found = true;
            }

            // The meadow's lake.
            if (!lookedForLake)
            {
                lookedForLake = true;
                var go = GameObject.Find("Lake Water");
                if (go != null) meadowLake = go.GetComponent<Renderer>();
            }
            if (meadowLake != null)
            {
                Vector3 c = new Vector3(MeadowBuilder.LakeCentre.x, meadowLake.bounds.center.y, MeadowBuilder.LakeCentre.y);
                if (LakeTarget(near, c, MeadowBuilder.LakeRadius * 0.65f, MeadowBuilder.LakeRadius * 1.25f + 1.5f, distance, ref target, ref distance)) found = true;
            }
            return found;
        }

        static bool LakeTarget(Vector3 near, Vector3 centre, float hitRadius, float shoreRadius, float maxDistance, ref Target target, ref float distance)
        {
            Vector3 dir = near - centre; dir.y = 0f;
            float fromCentre = dir.magnitude;
            dir = fromCentre > 0.01f ? dir / fromCentre : Vector3.forward;
            Vector3 hit = centre + dir * Mathf.Min(fromCentre, hitRadius);
            float d = FlatDistance(near, hit);
            if (d >= maxDistance) return false;
            Vector3 land = centre + dir * shoreRadius;
            land.y = GroundY(land, centre.y);
            target = new Target { Hit = hit, Landing = land, Water = true };
            distance = d;
            return true;
        }

        /// <summary>The ground's height under a point (terrain, else whatever is below).</summary>
        public static float GroundY(Vector3 p, float fallback)
        {
            var t = Terrain.activeTerrain;
            if (t != null)
            {
                Vector3 o = t.transform.position, s = t.terrainData.size;
                if (p.x >= o.x && p.x <= o.x + s.x && p.z >= o.z && p.z <= o.z + s.z) return t.SampleHeight(p) + o.y;
            }
            if (Physics.Raycast(new Vector3(p.x, fallback + 300f, p.z), Vector3.down, out RaycastHit hit, 800f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return fallback;
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
