using System.Collections.Generic;
using UnityEngine;
using Species = MagicalLocomotion.PlantKit.Species;

namespace MagicalLocomotion
{
    /// <summary>
    /// A flowery meadow in a valley of rolling hills, built on a real Unity Terrain (so the hills can
    /// be sculpted further with the terrain tools): a snow-capped mountain to the north-east, a big river
    /// that springs from its flank, winds past the meadow and runs into a lake in the south-west, a
    /// cottage flower garden in front of the spawn point, drifts of wildflowers (sunflowers, zinnias,
    /// blue ageratum, chamomile, marigolds, cosmos, salvia, ornamental grass, daisies, tulips, lupins),
    /// grass tufts, trees, bushes, rocks, a few glowing mushrooms, butterflies and fireflies.
    ///
    /// The world is <see cref="Tiles"/> x <see cref="Tiles"/> meadow tiles of <see cref="Size"/> metres:
    /// the original meadow in the centre, and around it copies of its trees, flowers, grass, bushes,
    /// rocks and mushrooms (each copy turned by a multiple of 90 degrees so it does not look repeated),
    /// set onto the hills of one big terrain. 3 x 3 tiles = 360 m across. Nothing grows in the water,
    /// and trees and flowers keep below the mountain's bare rock and snow.
    /// </summary>
    public static class MeadowBuilder
    {
        /// <summary>Size of one meadow tile (the original meadow).</summary>
        public const float Size = 120f;
        /// <summary>Tiles per side (odd, so the original meadow stays in the centre). 1 = original size.</summary>
        public const int Tiles = 3;
        /// <summary>Side length of the whole terrain.</summary>
        public const float WorldSize = Size * Tiles;
        public const float MaxHeight = 110f;
        const float Base = 4f; // terrain sits 4 m below zero so the river bed and the lake can dip below the meadow
        public static readonly Vector3 SpawnPoint = new Vector3(0f, 0f, -6f);

        // The mountain: a main peak with a lower shoulder beside it.
        static readonly Vector2 PeakCentre = new Vector2(45f, 108f);
        const float PeakRadius = 72f, PeakHeight = 70f;
        static readonly Vector2 ShoulderCentre = new Vector2(102f, 80f);
        const float ShoulderRadius = 45f, ShoulderHeight = 36f;
        /// <summary>Trees and flowers stop here (m above zero); above it are rock and snow.</summary>
        const float TreeLine = 40f;

        // The river: springs on the mountain's flank, passes north of the meadow, ends in the lake.
        static readonly Vector2[] RiverCourse =
        {
            new Vector2(42f, 62f), new Vector2(30f, 47f), new Vector2(12f, 38f), new Vector2(-14f, 33f),
            new Vector2(-38f, 22f), new Vector2(-58f, 0f), new Vector2(-74f, -28f), new Vector2(-92f, -60f),
            new Vector2(-104f, -82f),
        };
        const float RiverHalfWidth = 4.5f;
        const float RiverDepth = 0.9f;  // shallow enough to wade, and to step onto with Water
        public static readonly Vector2 LakeCentre = new Vector2(-112f, -98f);
        public const float LakeRadius = 22f;
        const float LakeDepth = 2.6f;
        const float MaxBank = 22f;      // widest river bank, where it cuts through a hill

        static System.Random rng;
        static Terrain terrain;
        static List<Vector3> riverPath;  // centreline on the water surface, about every 2 m
        static float lakeLevel;
        static float[] waterEdge;        // per heightmap sample: metres outside the water's edge (< 0 = in the water)
        static int heightRes;

        public static Transform Build()
        {
            rng = new System.Random(2024);
            PlantKit.Reset();
            var root = new GameObject("Meadow").transform;

            PlanRiver();
            terrain = BuildTerrain(root);

            // Walking or flying off an edge brings you back in on the opposite side.
            var wrap = root.gameObject.AddComponent<WorldWrap>();
            wrap.size = WorldSize;
            wrap.terrain = terrain;

            var flowers = Group(root, "Flowers");
            for (int i = 0; i < 26; i++) FlowerPatch(flowers, RandomPoint(4f, 46f), 6 + rng.Next(8));

            var drifts = Group(root, "Wildflower Drifts");
            for (int i = 0; i < 26; i++) Drift(drifts, RandomPoint(5f, 50f));

            var grass = Group(root, "Grass Tufts");
            Material[] greens =
            {
                MagicMaterials.LitShared(ElementDatabase.Hex(0x9ED9A6), 0.15f),
                MagicMaterials.LitShared(ElementDatabase.Hex(0xB6E5B0), 0.15f),
                MagicMaterials.LitShared(ElementDatabase.Hex(0x86CC9A), 0.15f),
            };
            for (int i = 0; i < 160; i++)
            {
                Vector3 p = OnGround(RandomPoint(2f, 55f));
                float s = 0.35f + R() * 0.5f;
                var tuft = MagicBuild.Primitive(PrimitiveType.Sphere, "Grass Tuft", grass, p, new Vector3(s * 1.4f, s * 0.45f, s), greens[rng.Next(greens.Length)]);
                tuft.transform.rotation = Quaternion.Euler(0f, R() * 360f, 0f);
                MagicBuild.NoShadows(tuft);
            }

            var trees = Group(root, "Trees");
            for (int i = 0; i < 46; i++)
            {
                Vector2 p = RandomPoint(17f, 56f);
                if (rng.NextDouble() < 0.45) Pine(trees, OnGround(p), 4f + R() * 4f);
                else WorldKit.Tree(trees, OnGround(p), 3.5f + R() * 3f, rng.Next());
            }
            // A few lone trees in the meadow.
            WorldKit.Tree(trees, OnGround(new Vector2(9f, 6f)), 5.5f, 11);
            WorldKit.Tree(trees, OnGround(new Vector2(-11f, 9f)), 4.5f, 12);
            Pine(trees, OnGround(new Vector2(-6f, -13f)), 6f);

            var bushes = Group(root, "Bushes");
            Material[] bushMats =
            {
                MagicMaterials.LitShared(ElementDatabase.Hex(0x8FD3A0), 0.2f),
                MagicMaterials.LitShared(ElementDatabase.Hex(0xF2C4DA), 0.2f),
                MagicMaterials.LitShared(ElementDatabase.Hex(0xD9C8F2), 0.2f),
            };
            for (int i = 0; i < 22; i++)
            {
                Vector3 c = OnGround(RandomPoint(10f, 50f));
                var mat = bushMats[rng.Next(bushMats.Length)];
                for (int k = 0; k < 3; k++)
                {
                    float s = 0.8f + R() * 0.7f;
                    MagicBuild.Primitive(PrimitiveType.Sphere, "Bush", bushes, c + new Vector3(R() - 0.5f, s * 0.3f, R() - 0.5f) * 1.2f, new Vector3(s * 1.2f, s, s * 1.2f), mat);
                }
            }

            var rocks = Group(root, "Rocks");
            for (int i = 0; i < 16; i++) Boulder(rocks, RandomPoint(8f, 52f), 0.7f + R() * 1.8f, i);

            var shrooms = Group(root, "Glowing Mushrooms");
            for (int i = 0; i < 12; i++)
            {
                Vector2 c = RandomPoint(14f, 40f);
                int n = 3 + rng.Next(4);
                for (int k = 0; k < n; k++) Mushroom(shrooms, c + new Vector2(R() - 0.5f, R() - 0.5f) * 2f, 0.4f + R() * 0.7f);
            }

            // Copy the vegetation of the original meadow onto the surrounding tiles.
            CopyToTiles(new[] { flowers, drifts, grass, trees, bushes, rocks, shrooms });

            // One of a kind: not copied.
            var garden = Group(root, "Flower Garden");
            Garden(garden);
            var water = Group(root, "River And Lake");
            BuildWater(water);
            var bank = Group(root, "Riverbank");
            Riverbank(bank);
            var woods = Group(root, "Mountain Woods");
            MountainWoods(woods);

            // Nothing in the water; trees and flowers not on the bare rock and snow.
            Tidy(new[] { flowers, drifts, grass, trees, bushes, shrooms, garden, bank }, plants: true);
            Tidy(new[] { rocks, woods }, plants: false);
            foreach (var g in new[] { flowers, drifts, bank }) foreach (Transform patch in g) CullWhenSmall(patch.gameObject, 0.02f);
            CullWhenSmall(garden.gameObject, 0.01f);

            var air = Group(root, "Ambience");
            float spread = Tiles; // particles cover the whole world, at the same density
            var butterflies = Emitters.Default(ElementDatabase.Hex(0xF7B9D3), ElementDatabase.Hex(0xBFE3FA));
            butterflies.Shape = ParticleSystemShapeType.Box; butterflies.BoxSize = new Vector3(50f * spread, 1.5f, 50f * spread);
            butterflies.Rate = 12f * spread * spread; butterflies.LifeMin = 6f; butterflies.LifeMax = 10f; butterflies.SizeMin = 0.1f; butterflies.SizeMax = 0.18f;
            butterflies.SpeedMin = 0.2f; butterflies.SpeedMax = 0.6f; butterflies.Noise = 1f; butterflies.Additive = false; butterflies.Max = (int)(120 * spread * spread);
            Emitters.Create("Butterflies", air, new Vector3(0f, 1.2f, 0f), butterflies);
            var fireflies = Emitters.Default(ElementDatabase.Hex(0xFFF3A0), ElementDatabase.Hex(0xC8FFB0));
            fireflies.Shape = ParticleSystemShapeType.Box; fireflies.BoxSize = new Vector3(80f * spread, 4f, 80f * spread);
            fireflies.Rate = 35f * spread * spread; fireflies.LifeMin = 4f; fireflies.LifeMax = 7f; fireflies.SizeMin = 0.05f; fireflies.SizeMax = 0.1f;
            fireflies.SpeedMin = 0.05f; fireflies.SpeedMax = 0.2f; fireflies.Noise = 0.5f;
            Emitters.Create("Fireflies", air, new Vector3(0f, 2f, 0f), fireflies);

            waterEdge = null;
            return root;
        }

        // ------------------------------------------------------------------ tiling

        /// <summary>
        /// Copies every group's contents onto each surrounding tile: moved by the tile offset, turned by
        /// 0 / 90 / 180 / 270 degrees around the tile centre, and set back onto the ground there with the
        /// same height above the ground it had in the original meadow.
        /// </summary>
        static void CopyToTiles(Transform[] groups)
        {
            int half = Tiles / 2;
            for (int tz = -half; tz <= half; tz++)
            for (int tx = -half; tx <= half; tx++)
            {
                if (tx == 0 && tz == 0) continue; // the original meadow
                Vector3 offset = new Vector3(tx * Size, 0f, tz * Size);
                Quaternion turn = Quaternion.Euler(0f, 90f * rng.Next(4), 0f);

                foreach (var group in groups)
                {
                    // Snapshot first: the copies are added to the same group.
                    var originals = new Transform[group.childCount];
                    for (int i = 0; i < originals.Length; i++) originals[i] = group.GetChild(i);

                    foreach (var original in originals)
                    {
                        if (original.name.EndsWith(")")) continue; // skip copies made for earlier tiles
                        var copy = Object.Instantiate(original.gameObject, group).transform;
                        copy.name = original.name + " (" + tx + "," + tz + ")";
                        Place(copy, original, turn, offset);
                        // Flower patches and drifts hold many plants: put each one on the ground separately.
                        if (HoldsPlants(original))
                            for (int k = 0; k < copy.childCount && k < original.childCount; k++)
                                SettleOnGround(copy.GetChild(k), original.GetChild(k).position);
                    }
                }
            }
        }

        static bool HoldsPlants(Transform t) => t.name.StartsWith("Flower Patch") || t.name.StartsWith("Drift ");

        /// <summary>Moves a copy to the tile and keeps the original's height above the ground.</summary>
        static void Place(Transform copy, Transform original, Quaternion turn, Vector3 offset)
        {
            Vector3 p = turn * original.position + offset;
            copy.SetPositionAndRotation(p, turn * original.rotation);
            SettleOnGround(copy, original.position);
        }

        static void SettleOnGround(Transform t, Vector3 originalPosition)
        {
            float lift = originalPosition.y - GroundY(originalPosition);
            Vector3 p = t.position;
            p.y = GroundY(p) + lift;
            t.position = p;
        }

        static float GroundY(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

        /// <summary>Removes whatever stands in the water and, for plants, on the bare mountain top.</summary>
        static void Tidy(Transform[] groups, bool plants)
        {
            var doomed = new List<GameObject>();
            foreach (var group in groups)
            foreach (Transform item in group)
            {
                if (HoldsPlants(item) || item.name == "Riverbank Clump")
                {
                    int left = item.childCount;
                    foreach (Transform plant in item)
                        if (Unfit(plant.position, 0.6f, plants)) { doomed.Add(plant.gameObject); left--; }
                    if (left == 0) doomed.Add(item.gameObject);
                }
                else
                {
                    bool tree = group.name == "Trees" || group.name == "Mountain Woods";
                    if (Unfit(item.position, tree ? 3f : 1f, plants)) doomed.Add(item.gameObject);
                }
            }
            foreach (var go in doomed)
                if (go != null)
                {
                    if (Application.isPlaying) Object.Destroy(go);
                    else Object.DestroyImmediate(go);
                }
        }

        static bool Unfit(Vector3 p, float waterMargin, bool plant)
        {
            if (WaterEdgeAt(p) < waterMargin) return true;
            if (!plant) return false;
            return GroundY(p) > TreeLine || Steepness(p) > 33f;
        }

        static float Steepness(Vector3 p)
        {
            Vector3 o = terrain.transform.position;
            return terrain.terrainData.GetSteepness((p.x - o.x) / WorldSize, (p.z - o.z) / WorldSize);
        }

        /// <summary>Metres from the water's edge (negative in the water); large far from any water.</summary>
        static float WaterEdgeAt(Vector3 p)
        {
            if (waterEdge == null) return float.MaxValue;
            int xi = Mathf.Clamp(Mathf.RoundToInt((p.x + WorldSize * 0.5f) / WorldSize * (heightRes - 1)), 0, heightRes - 1);
            int zi = Mathf.Clamp(Mathf.RoundToInt((p.z + WorldSize * 0.5f) / WorldSize * (heightRes - 1)), 0, heightRes - 1);
            return waterEdge[zi * heightRes + xi];
        }

        /// <summary>Hides a clump of plants once it is too small on screen to notice (cheap on the Quest).</summary>
        static void CullWhenSmall(GameObject go, float screenHeight)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(screenHeight, renderers) });
            lod.RecalculateBounds();
        }

        // ------------------------------------------------------------------ terrain

        static float Band(float v, float a, float b) => MagicBuild.Smooth01((v - a) / (b - a));

        /// <summary>Natural height in metres above y = 0 at world (x, z), before the river is carved in.</summary>
        static float HeightMetres(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float roll = (Mathf.PerlinNoise(x * 0.06f + 50f, z * 0.06f + 50f) - 0.5f) * 0.9f * Band(r, 5f, 14f);
            float hills = (Mathf.PerlinNoise(x * 0.035f + 10f, z * 0.035f + 20f) * 0.6f
                         + Mathf.PerlinNoise(x * 0.09f + 3f, z * 0.09f + 7f) * 0.3f
                         + Mathf.PerlinNoise(x * 0.2f, z * 0.2f) * 0.1f) * 11f * Band(r, 14f, 48f);
            float rim = Band(r, 42f, 62f) * 3f;
            return roll + hills + rim + Mountain(x, z);
        }

        static float Mountain(float x, float z)
        {
            float a = Peak(x, z, PeakCentre, PeakRadius, PeakHeight, 0f);
            float b = Peak(x, z, ShoulderCentre, ShoulderRadius, ShoulderHeight, 40f);
            return Mathf.Max(a, b) + 0.25f * Mathf.Min(a, b); // a saddle between the two
        }

        /// <summary>One peak: concave slopes, an uneven outline, ridges and rough rock.</summary>
        static float Peak(float x, float z, Vector2 c, float radius, float height, float seed)
        {
            float dx = x - c.x, dz = z - c.y;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            float ang = Mathf.Atan2(dz, dx);
            float outline = 1f + (Mathf.PerlinNoise(Mathf.Cos(ang) * 1.6f + 5f + seed, Mathf.Sin(ang) * 1.6f + 7f) - 0.5f) * 0.55f;
            float t = 1f - dist / (radius * outline);
            if (t <= 0f) return 0f;
            float shape = Mathf.Pow(MagicBuild.Smooth01(t), 1.35f);
            float ridges = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.045f + 90f + seed, z * 0.045f + 40f) * 2f - 1f);
            float rough = Mathf.PerlinNoise(x * 0.13f + 11f + seed, z * 0.13f + 3f) - 0.5f;
            return height * shape * (0.8f + 0.32f * ridges) + rough * 5f * t;
        }

        /// <summary>Smooths the river course and sets its water level: always running downhill.</summary>
        static void PlanRiver()
        {
            var flat = new List<Vector2>();
            int n = RiverCourse.Length;
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 p0 = RiverCourse[Mathf.Max(i - 1, 0)], p1 = RiverCourse[i], p2 = RiverCourse[i + 1], p3 = RiverCourse[Mathf.Min(i + 2, n - 1)];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(p1, p2) / 2f));
                for (int s = 0; s < steps; s++) flat.Add(CatmullRom(p0, p1, p2, p3, s / (float)steps));
            }
            flat.Add(RiverCourse[n - 1]);

            riverPath = new List<Vector3>(flat.Count);
            float level = float.MaxValue;
            foreach (var p in flat)
            {
                float ground = HeightMetres(p.x, p.y) - 0.5f;
                level = riverPath.Count == 0 ? ground : Mathf.Min(level - 0.01f, ground);
                riverPath.Add(new Vector3(p.x, level, p.y));
            }
            lakeLevel = level;
        }

        static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        /// <summary>The lake's shore radius in a direction (not a perfect circle).</summary>
        static float LakeRim(float angle)
            => LakeRadius * (1f + (Mathf.PerlinNoise(Mathf.Cos(angle) * 1.2f + 3f, Mathf.Sin(angle) * 1.2f + 9f) - 0.5f) * 0.4f);

        static Terrain BuildTerrain(Transform root)
        {
            // Same detail per metre as the original 120 m meadow (257 samples), 2^n + 1 as Unity needs.
            int res = Mathf.NextPowerOfTwo(Mathf.CeilToInt(256 * Tiles)) + 1;
            var data = new TerrainData { name = "ML_MeadowTerrain", heightmapResolution = res };
            res = data.heightmapResolution; // Unity clamps it (max 4097)
            data.size = new Vector3(WorldSize, MaxHeight, WorldSize);
            heightRes = res;

            float cell = WorldSize / (res - 1);
            int count = res * res;
            var natural = new float[count];
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
                natural[zi * res + xi] = HeightMetres(xi * cell - WorldSize * 0.5f, zi * cell - WorldSize * 0.5f);

            // For every sample near the water: how far outside the water's edge it is, the water level
            // there, and how deep the bed is below it.
            waterEdge = new float[count];
            var level = new float[count];
            var dip = new float[count];
            for (int k = 0; k < count; k++) waterEdge[k] = float.MaxValue;

            for (int i = 1; i < riverPath.Count; i++)
            {
                Vector3 a = riverPath[i - 1], b = riverPath[i];
                Vector2 a2 = new Vector2(a.x, a.z), ab = new Vector2(b.x - a.x, b.z - a.z);
                float len2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
                ForSamplesNear(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z), RiverHalfWidth + MaxBank, cell, res, (k, p) =>
                {
                    float t = Mathf.Clamp01(Vector2.Dot(p - a2, ab) / len2);
                    float d = Vector2.Distance(p, a2 + ab * t);
                    float e = d - RiverHalfWidth;
                    if (e >= waterEdge[k]) return;
                    waterEdge[k] = e;
                    level[k] = Mathf.Lerp(a.y, b.y, t);
                    float q = 1f - (d / RiverHalfWidth) * (d / RiverHalfWidth);
                    dip[k] = e < 0f ? (RiverDepth + 0.3f) * q : 0f;
                });
            }
            float lakeReach = LakeRadius * 1.25f;
            ForSamplesNear(LakeCentre.x, LakeCentre.y, LakeCentre.x, LakeCentre.y, lakeReach + MaxBank, cell, res, (k, p) =>
            {
                Vector2 off = p - LakeCentre;
                float d = off.magnitude;
                float rim = LakeRim(Mathf.Atan2(off.y, off.x));
                float e = d - rim;
                if (e >= waterEdge[k]) return;
                waterEdge[k] = e;
                level[k] = lakeLevel;
                float q = 1f - (d / rim) * (d / rim);
                dip[k] = e < 0f ? (LakeDepth + 0.3f) * Mathf.Sqrt(Mathf.Max(q, 0f)) : 0f;
            });

            var heights = new float[res, res];
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                int k = zi * res + xi;
                float h = natural[k], e = waterEdge[k];
                if (e < 0f)
                    h = level[k] + 0.3f - dip[k];      // the bed, rising to just above the water at the edge
                else if (e < MaxBank)
                {
                    // The bank: wider where the river cuts through high ground, a low levee where the
                    // ground is lower than the water.
                    float bank = Mathf.Clamp(5f + 1.2f * (h - level[k]), 5f, MaxBank);
                    if (e < bank) h = Mathf.Lerp(level[k] + 0.3f, h, MagicBuild.Smooth01(e / bank));
                }
                heights[zi, xi] = Mathf.Clamp01((Base + h) / MaxHeight);
            }
            data.SetHeights(0, 0, heights);

            // Paint: light flowery meadow in the valleys, lusher green on the hills, grey rock on steep
            // slopes, high ground and the river bed, snow on the peaks.
            var meadow = new TerrainLayer { name = "ML_MeadowLayer", diffuseTexture = GroundTexture(ElementDatabase.Hex(0xD4F0CF), 11), tileSize = new Vector2(6f, 6f) };
            var hill = new TerrainLayer { name = "ML_HillLayer", diffuseTexture = GroundTexture(ElementDatabase.Hex(0xAEDDB3), 23), tileSize = new Vector2(8f, 8f) };
            var rock = new TerrainLayer { name = "ML_RockLayer", diffuseTexture = GroundTexture(ElementDatabase.Hex(0xB4ADB5), 37, 0.35f), tileSize = new Vector2(10f, 10f) };
            var snow = new TerrainLayer { name = "ML_SnowLayer", diffuseTexture = GroundTexture(ElementDatabase.Hex(0xF5F8FC), 41, 0.08f), tileSize = new Vector2(12f, 12f) };
            data.terrainLayers = new[] { meadow, hill, rock, snow }; // 4 layers: one pass in URP
            int aRes = Mathf.NextPowerOfTwo(128 * Tiles);
            data.alphamapResolution = aRes;
            aRes = data.alphamapResolution;
            var alpha = new float[aRes, aRes, 4];
            for (int zi = 0; zi < aRes; zi++)
            for (int xi = 0; xi < aRes; xi++)
            {
                float u = xi / (float)(aRes - 1), v = zi / (float)(aRes - 1);
                float x = u * WorldSize - WorldSize * 0.5f;
                float z = v * WorldSize - WorldSize * 0.5f;
                // Every tile gets the same light meadow in its middle and greener hills around it.
                float lx = Mathf.Repeat(x + Size * 0.5f, Size) - Size * 0.5f;
                float lz = Mathf.Repeat(z + Size * 0.5f, Size) - Size * 0.5f;
                float r = Mathf.Sqrt(lx * lx + lz * lz) + (Mathf.PerlinNoise(x * 0.1f, z * 0.1f) - 0.5f) * 10f;
                float w = Band(r, 14f, 30f);

                float h = data.GetInterpolatedHeight(u, v) - Base;
                float steep = data.GetSteepness(u, v);
                float jitter = (Mathf.PerlinNoise(x * 0.08f + 70f, z * 0.08f + 20f) - 0.5f) * 8f;
                float stone = Mathf.Max(Band(steep, 28f, 40f), Band(h + jitter, TreeLine - 6f, TreeLine + 8f));
                stone = Mathf.Max(stone, 1f - Band(WaterEdgeAt(new Vector3(x, 0f, z)), 0.3f, 2f)); // pebbly bed
                float white = Band(h + jitter, 56f, 64f) * (1f - Band(steep, 42f, 56f));

                float green = (1f - stone) * (1f - white);
                alpha[zi, xi, 0] = (1f - w) * green;
                alpha[zi, xi, 1] = w * green;
                alpha[zi, xi, 2] = stone * (1f - white);
                alpha[zi, xi, 3] = white;
            }
            data.SetAlphamaps(0, 0, alpha);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Hills (Terrain)";
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(-WorldSize * 0.5f, -Base, -WorldSize * 0.5f);
            var t = go.GetComponent<Terrain>();
            t.heightmapPixelError = 4f;
            t.basemapDistance = 200f * Tiles;
            t.drawInstanced = true;
            return t;
        }

        /// <summary>Calls visit(index, xz) for every heightmap sample within reach of a box.</summary>
        static void ForSamplesNear(float minX, float minZ, float maxX, float maxZ, float reach, float cell, int res, System.Action<int, Vector2> visit)
        {
            float half = WorldSize * 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((minX - reach + half) / cell), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((maxX + reach + half) / cell), 0, res - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((minZ - reach + half) / cell), 0, res - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((maxZ + reach + half) / cell), 0, res - 1);
            for (int zi = z0; zi <= z1; zi++)
            for (int xi = x0; xi <= x1; xi++)
                visit(zi * res + xi, new Vector2(xi * cell - half, zi * cell - half));
        }

        static Texture2D GroundTexture(Color baseColor, int seed, float grain = 0.12f)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "ML_Ground" + seed, wrapMode = TextureWrapMode.Repeat };
            var r = new System.Random(seed);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Tileable soft noise plus tiny speckles.
                float n = Mathf.PerlinNoise(Mathf.Sin(x / (float)size * Mathf.PI * 2f) * 2f + seed, Mathf.Sin(y / (float)size * Mathf.PI * 2f) * 2f + seed);
                float v = 1f - grain * 0.6f + n * grain + ((float)r.NextDouble() - 0.5f) * grain * 0.45f;
                px[y * size + x] = new Color(baseColor.r * v, baseColor.g * v, baseColor.b * v, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>World position on the terrain surface.</summary>
        static Vector3 OnGround(Vector2 xz, float lift = 0f)
        {
            var p = new Vector3(xz.x, 0f, xz.y);
            p.y = terrain.SampleHeight(p) + terrain.transform.position.y + lift;
            return p;
        }

        // ------------------------------------------------------------------ water

        /// <summary>The river ribbon and the lake, flowing, plus what makes the river rideable with Water.</summary>
        static void BuildWater(Transform parent)
        {
            var mat = MagicMaterials.Alpha(WaterRiver.RiverTexture);
            mat.name = "ML_MeadowWater";
            mat.renderQueue -= 20; // under waves, flames and particles

            // River: rows across the water every path point, a little wider than the channel so the
            // edges tuck into the banks.
            const int across = 7;
            const float tile = 14f; // metres per texture repeat downstream
            float width = RiverHalfWidth * 2f + 1.2f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            float along = 0f;
            for (int i = 0; i < riverPath.Count; i++)
            {
                if (i > 0) along += Vector3.Distance(riverPath[i - 1], riverPath[i]);
                Vector3 a = riverPath[Mathf.Max(i - 1, 0)], b = riverPath[Mathf.Min(i + 1, riverPath.Count - 1)];
                Vector3 dir = b - a; dir.y = 0f;
                Vector3 side = Vector3.Cross(Vector3.up, dir.normalized);
                float fadeIn = Mathf.Clamp01(along / 4f);
                for (int c = 0; c < across; c++)
                {
                    float s = c / (float)(across - 1) - 0.5f;
                    verts.Add(riverPath[i] + side * (s * width) + Vector3.up * 0.06f);
                    uvs.Add(new Vector2(along / tile, s + 0.5f));
                    bool edge = c == 0 || c == across - 1, foam = c == 1 || c == across - 2;
                    float w = foam ? 1.3f : 1f;
                    cols.Add(new Color(w, w, w, (edge ? 0f : foam ? 0.85f : 0.92f) * fadeIn));
                }
                if (i > 0)
                {
                    int r0 = (i - 1) * across, r1 = i * across;
                    for (int c = 0; c < across - 1; c++)
                    {
                        tris.Add(r0 + c); tris.Add(r1 + c); tris.Add(r0 + c + 1);
                        tris.Add(r0 + c + 1); tris.Add(r1 + c); tris.Add(r1 + c + 1);
                    }
                }
            }
            var river = WaterSurface(parent, "River Water", verts, uvs, cols, tris, mat);
            river.AddComponent<WaterFlow>().scroll = new Vector2(-2.6f / tile, 0f);
            var ride = parent.gameObject.AddComponent<MeadowRiver>();
            ride.path = riverPath.ToArray();
            ride.width = RiverHalfWidth * 2f;

            // Lake: rings around the centre; the texture turns slowly round it.
            verts.Clear(); uvs.Clear(); cols.Clear(); tris.Clear();
            const int rings = 8, segments = 56;
            for (int ring = 0; ring <= rings; ring++)
            for (int sgm = 0; sgm <= segments; sgm++)
            {
                float ang = sgm / (float)segments * Mathf.PI * 2f;
                float f = ring / (float)rings;
                float rad = (LakeRim(ang) + 1f) * f;
                verts.Add(new Vector3(LakeCentre.x + Mathf.Cos(ang) * rad, lakeLevel + 0.06f, LakeCentre.y + Mathf.Sin(ang) * rad));
                uvs.Add(new Vector2(sgm / (float)segments * 8f, 0.5f + 0.5f * f));
                float a = ring == rings ? 0f : ring == rings - 1 ? 0.85f : 0.9f;
                float w = ring == rings - 1 ? 1.3f : 1f;
                cols.Add(new Color(w, w, w, a));
            }
            for (int ring = 0; ring < rings; ring++)
            for (int sgm = 0; sgm < segments; sgm++)
            {
                int a = ring * (segments + 1) + sgm, b = a + segments + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
            var lake = WaterSurface(parent, "Lake Water", verts, uvs, cols, tris, mat);
            lake.AddComponent<WaterFlow>().scroll = new Vector2(0.04f, 0f);
        }

        static GameObject WaterSurface(Transform parent, string name, List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris, Material mat)
        {
            var mesh = new Mesh { name = "ML_" + name.Replace(" ", "") };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            MagicBuild.NoShadows(go);
            return go;
        }

        // ------------------------------------------------------------------ plants

        static readonly (Species species, float weight)[] DriftMix =
        {
            (Species.Sunflower, 1f), (Species.Zinnia, 2f), (Species.Ageratum, 2f), (Species.Chamomile, 2f),
            (Species.Marigold, 1.5f), (Species.Cosmos, 1.5f), (Species.Salvia, 1.5f), (Species.Grass, 1.5f),
            (Species.Daisy, 1f), (Species.Tulip, 0.7f), (Species.Lupin, 1f),
        };

        static Species PickDriftSpecies()
        {
            float total = 0f;
            foreach (var m in DriftMix) total += m.weight;
            float roll = R() * total;
            foreach (var m in DriftMix) { roll -= m.weight; if (roll <= 0f) return m.species; }
            return Species.Daisy;
        }

        /// <summary>A drift of one kind of flower (a few companions mixed in), like a planted bed.</summary>
        static void Drift(Transform parent, Vector2 centre)
        {
            Species main = PickDriftSpecies();
            var drift = new GameObject("Drift " + main).transform;
            drift.SetParent(parent, false);
            drift.position = OnGround(centre);
            int n = main == Species.Sunflower ? 6 + rng.Next(8) : 10 + rng.Next(14);
            float rx = 1.6f + R() * 2.4f, rz = 1.4f + R() * 1.8f, turn = R() * Mathf.PI;
            for (int i = 0; i < n; i++)
            {
                float a = R() * Mathf.PI * 2f, d = Mathf.Sqrt(R());
                Vector2 off = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * rz) * d;
                off = new Vector2(off.x * Mathf.Cos(turn) - off.y * Mathf.Sin(turn), off.x * Mathf.Sin(turn) + off.y * Mathf.Cos(turn));
                Species s = R() < 0.82f ? main : (R() < 0.5f ? Species.Grass : Species.Chamomile);
                PlantKit.Plant(s, drift, OnGround(centre + off), rng);
            }
        }

        /// <summary>
        /// A cottage flower bed in front of the spawn point, like a summer garden: tall sunflowers and
        /// cosmos at the back, zinnias, marigolds and salvia in the middle, blue ageratum, white
        /// chamomile and daisies at the front, ornamental grass between them.
        /// </summary>
        static void Garden(Transform parent)
        {
            const float step = 0.65f;
            for (float z = 2f; z <= 10.5f; z += step)
            for (float x = -8f; x <= 8f; x += step)
            {
                Vector2 p = new Vector2(x + (R() - 0.5f) * 0.5f, z + (R() - 0.5f) * 0.5f);
                // 0 at the front edge, 1 at the back, with wavy borders between the rows.
                float back = (z - 2f) / 8.5f + (Mathf.PerlinNoise(x * 0.35f, 3.1f) - 0.5f) * 0.45f;
                float roll = R();
                Species s;
                if (back > 0.78f) s = roll < 0.5f ? Species.Sunflower : roll < 0.8f ? Species.Cosmos : Species.Grass;
                else if (back > 0.45f) s = roll < 0.42f ? Species.Zinnia : roll < 0.62f ? Species.Marigold : roll < 0.82f ? Species.Salvia : roll < 0.92f ? Species.Cosmos : Species.Grass;
                else if (back > 0.18f) s = roll < 0.35f ? Species.Zinnia : roll < 0.6f ? Species.Chamomile : roll < 0.85f ? Species.Ageratum : Species.Marigold;
                else s = roll < 0.5f ? Species.Ageratum : roll < 0.8f ? Species.Chamomile : Species.Daisy;
                if (s == Species.Sunflower && R() < 0.35f) continue; // big plants: a little more room
                PlantKit.Plant(s, parent, OnGround(p), rng);
            }
        }

        /// <summary>Grasses and flowers along both banks of the river.</summary>
        static void Riverbank(Transform parent)
        {
            Transform clump = null;
            for (int i = 0; i < riverPath.Count; i += 2)
            {
                // A new clump object every ~16 m, so far stretches can be hidden separately.
                if (i % 16 == 0)
                {
                    clump = new GameObject("Riverbank Clump").transform;
                    clump.SetParent(parent, false);
                    clump.position = riverPath[i];
                }
                Vector3 a = riverPath[Mathf.Max(i - 1, 0)], b = riverPath[Mathf.Min(i + 1, riverPath.Count - 1)];
                Vector3 dir = b - a; dir.y = 0f;
                Vector3 side = Vector3.Cross(Vector3.up, dir.normalized);
                for (int k = 0; k < 2; k++)
                {
                    if (R() < 0.25f) continue;
                    float sign = k == 0 ? -1f : 1f;
                    Vector3 p = riverPath[i] + side * sign * (RiverHalfWidth + 1.2f + R() * 3f) + dir.normalized * (R() - 0.5f) * 2f;
                    p = OnGround(new Vector2(p.x, p.z));
                    float edge = WaterEdgeAt(p);
                    if (edge < 0.8f || edge > 6f || Steepness(p) > 30f) continue;
                    float roll = R();
                    Species s = roll < 0.55f ? Species.Grass : roll < 0.72f ? Species.Salvia : roll < 0.86f ? Species.Cosmos : Species.Ageratum;
                    PlantKit.Plant(s, clump, p, rng);
                }
            }
        }

        /// <summary>Pines on the mountain's lower slopes and boulders all over it.</summary>
        static void MountainWoods(Transform parent)
        {
            int planted = 0;
            for (int tries = 0; tries < 400 && planted < 70; tries++)
            {
                Vector2 c = R() < 0.65f ? PeakCentre : ShoulderCentre;
                float radius = c == PeakCentre ? PeakRadius : ShoulderRadius;
                float a = R() * Mathf.PI * 2f, d = Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(R())) * radius;
                Vector3 p = OnGround(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d);
                if (Mathf.Abs(p.x) > WorldSize * 0.5f - 2f || Mathf.Abs(p.z) > WorldSize * 0.5f - 2f) continue;
                if (p.y < 6f || p.y > TreeLine - 4f || Steepness(p) > 30f || WaterEdgeAt(p) < 4f) continue;
                // Smaller and darker higher up.
                float up = Mathf.InverseLerp(6f, TreeLine, p.y);
                Pine(parent, p, Mathf.Lerp(7.5f, 3.5f, up) * (0.8f + R() * 0.4f));
                planted++;
            }
            for (int i = 0; i < 24; i++)
            {
                Vector2 c = i % 3 == 0 ? ShoulderCentre : PeakCentre;
                float a = R() * Mathf.PI * 2f, d = Mathf.Sqrt(R()) * (c == PeakCentre ? PeakRadius : ShoulderRadius) * 0.9f;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (Mathf.Abs(p.x) > WorldSize * 0.5f - 3f || Mathf.Abs(p.y) > WorldSize * 0.5f - 3f) continue;
                Boulder(parent, p, 1.5f + R() * 3f, i);
            }
        }

        // ------------------------------------------------------------------ props

        static void FlowerPatch(Transform parent, Vector2 centre, int count)
        {
            var patch = new GameObject("Flower Patch").transform;
            patch.SetParent(parent, false);
            patch.position = OnGround(centre);
            // Mostly one kind per patch, like flowers that seeded themselves.
            Species[] kinds = { Species.Daisy, Species.Tulip, Species.Lupin };
            Species main = kinds[rng.Next(kinds.Length)];
            for (int i = 0; i < count; i++)
            {
                Vector2 off = new Vector2(R() - 0.5f, R() - 0.5f) * 4.5f;
                Species s = rng.NextDouble() < 0.75 ? main : kinds[rng.Next(kinds.Length)];
                PlantKit.Plant(s, patch, OnGround(centre + off), rng);
            }
        }

        static void Boulder(Transform parent, Vector2 xz, float s, int i)
        {
            var rock = MagicBuild.Primitive(PrimitiveType.Sphere, "Rock", parent, OnGround(xz, s * 0.15f), new Vector3(s * 1.3f, s * 0.75f, s), i % 2 == 0 ? Rock() : RockDark());
            rock.transform.rotation = Quaternion.Euler(R() * 20f - 10f, R() * 360f, 0f);
            rock.AddComponent<MeshCollider>().sharedMesh = rock.GetComponent<MeshFilter>().sharedMesh;
        }

        static void Pine(Transform parent, Vector3 pos, float height)
        {
            var t = new GameObject("Pine").transform;
            t.SetParent(parent, false);
            t.position = pos;
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0f, height * 0.2f, 0f), new Vector3(0.3f, height * 0.2f, 0.3f), Wood(), true);
            Color[] tones = { ElementDatabase.Hex(0x7FC4A0), ElementDatabase.Hex(0x93CFB8), ElementDatabase.Hex(0xA8C9E8) };
            var mat = MagicMaterials.LitShared(tones[rng.Next(tones.Length)], 0.2f);
            for (int k = 0; k < 4; k++)
            {
                float s = height * (0.55f - k * 0.11f);
                MagicBuild.Primitive(PrimitiveType.Sphere, "Needles", t, new Vector3(0f, height * (0.35f + k * 0.17f), 0f), new Vector3(s, s * 0.6f, s), mat);
            }
        }

        static void Mushroom(Transform parent, Vector2 p, float size)
        {
            Color[] caps = { ElementDatabase.Hex(0x7FE3D4), ElementDatabase.Hex(0xF5A3D0), ElementDatabase.Hex(0xC9A8F5) };
            var m = new GameObject("Glow Mushroom").transform;
            m.SetParent(parent, false);
            m.position = OnGround(p);
            m.rotation = Quaternion.Euler(R() * 14f - 7f, R() * 360f, R() * 14f - 7f);
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Stem", m, Vector3.up * 0.35f * size, new Vector3(0.18f, 0.35f, 0.18f) * size, MagicMaterials.LitShared(ElementDatabase.Hex(0xF4EEDF), 0.2f));
            MagicBuild.Primitive(PrimitiveType.Sphere, "Cap", m, Vector3.up * 0.72f * size, new Vector3(0.85f, 0.38f, 0.85f) * size, MagicMaterials.GlowShared(caps[rng.Next(caps.Length)], 1.3f));
            MagicBuild.NoShadows(m.gameObject);
        }

        // ------------------------------------------------------------------ helpers

        static Transform Group(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        static Vector2 RandomPoint(float minR, float maxR)
        {
            float a = R() * Mathf.PI * 2f;
            float r = Mathf.Lerp(minR, maxR, Mathf.Sqrt(R()));
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        static float R() => (float)rng.NextDouble();
        static Material Rock() { WorldKit.InitMaterials(); return WorldKit.Rock; }
        static Material RockDark() { WorldKit.InitMaterials(); return WorldKit.RockDark; }
        static Material Wood() { WorldKit.InitMaterials(); return WorldKit.Wood; }
    }
}
