using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// A flowery meadow in a valley of rolling hills, built on a real Unity Terrain (so the hills can
    /// be sculpted further with the terrain tools), with flower patches, grass tufts, trees, bushes,
    /// rocks, a few glowing mushrooms, butterflies and fireflies.
    ///
    /// The world is <see cref="Tiles"/> x <see cref="Tiles"/> meadow tiles of <see cref="Size"/> metres:
    /// the original meadow in the centre, and around it copies of its trees, flowers, grass, bushes,
    /// rocks and mushrooms (each copy turned by a multiple of 90 degrees so it does not look repeated),
    /// set onto the hills of one big terrain. 3 x 3 tiles = 360 m across, about 9-10 times the area.
    /// </summary>
    public static class MeadowBuilder
    {
        /// <summary>Size of one meadow tile (the original meadow).</summary>
        public const float Size = 1200f;
        /// <summary>Tiles per side (odd, so the original meadow stays in the centre). 1 = original size.</summary>
        public const int Tiles = 30;
        /// <summary>Side length of the whole terrain.</summary>
        public const float WorldSize = Size * Tiles;
        public const float MaxHeight = 16f;
        const float Base = 1f; // terrain sits 1 m below zero so the meadow can dip a little
        public static readonly Vector3 SpawnPoint = new Vector3(0f, 0f, -6f);

        static System.Random rng;
        static Terrain terrain;

        public static Transform Build()
        {
            rng = new System.Random(2024);
            var root = new GameObject("Meadow").transform;

            terrain = BuildTerrain(root);

            // Walking or flying off an edge brings you back in on the opposite side.
            var wrap = root.gameObject.AddComponent<WorldWrap>();
            wrap.size = WorldSize;
            wrap.terrain = terrain;

            var flowers = Group(root, "Flowers");
            for (int i = 0; i < 34; i++) FlowerPatch(flowers, RandomPoint(4f, 46f), 6 + rng.Next(8));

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
            for (int i = 0; i < 16; i++)
            {
                float s = 0.7f + R() * 1.8f;
                var rock = MagicBuild.Primitive(PrimitiveType.Sphere, "Rock", rocks, OnGround(RandomPoint(8f, 52f), s * 0.15f), new Vector3(s * 1.3f, s * 0.75f, s), i % 2 == 0 ? Rock() : RockDark());
                rock.transform.rotation = Quaternion.Euler(R() * 20f - 10f, R() * 360f, 0f);
                rock.AddComponent<MeshCollider>().sharedMesh = rock.GetComponent<MeshFilter>().sharedMesh;
            }

            var shrooms = Group(root, "Glowing Mushrooms");
            for (int i = 0; i < 12; i++)
            {
                Vector2 c = RandomPoint(14f, 40f);
                int n = 3 + rng.Next(4);
                for (int k = 0; k < n; k++) Mushroom(shrooms, c + new Vector2(R() - 0.5f, R() - 0.5f) * 2f, 0.4f + R() * 0.7f);
            }

            // Copy the vegetation of the original meadow onto the surrounding tiles.
            CopyToTiles(new[] { flowers, grass, trees, bushes, rocks, shrooms });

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
                        // Flower patches hold many flowers: put each one on the ground separately.
                        for (int k = 0; k < copy.childCount && k < original.childCount; k++)
                            if (original.name == "Flower Patch") SettleOnGround(copy.GetChild(k), original.GetChild(k).position);
                    }
                }
            }
        }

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

        // ------------------------------------------------------------------ terrain

        static float Band(float v, float a, float b) => MagicBuild.Smooth01((v - a) / (b - a));

        /// <summary>Height in metres above y = 0 at world (x, z), before it is written to the terrain.</summary>
        static float HeightMetres(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float roll = (Mathf.PerlinNoise(x * 0.06f + 50f, z * 0.06f + 50f) - 0.5f) * 0.9f * Band(r, 5f, 14f);
            float hills = (Mathf.PerlinNoise(x * 0.035f + 10f, z * 0.035f + 20f) * 0.6f
                         + Mathf.PerlinNoise(x * 0.09f + 3f, z * 0.09f + 7f) * 0.3f
                         + Mathf.PerlinNoise(x * 0.2f, z * 0.2f) * 0.1f) * 11f * Band(r, 14f, 48f);
            float rim = Band(r, 42f, 62f) * 3f;
            return roll + hills + rim;
        }

        static Terrain BuildTerrain(Transform root)
        {
            // Same detail per metre as the original 120 m meadow (257 samples), 2^n + 1 as Unity needs.
            int res = Mathf.NextPowerOfTwo(Mathf.CeilToInt(256 * Tiles)) + 1;
            var data = new TerrainData { name = "ML_MeadowTerrain", heightmapResolution = res };
            res = data.heightmapResolution; // Unity clamps it (max 4097)
            data.size = new Vector3(WorldSize, MaxHeight, WorldSize);

            var heights = new float[res, res];
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float x = xi / (float)(res - 1) * WorldSize - WorldSize * 0.5f;
                float z = zi / (float)(res - 1) * WorldSize - WorldSize * 0.5f;
                heights[zi, xi] = Mathf.Clamp01((Base + HeightMetres(x, z)) / MaxHeight);
            }
            data.SetHeights(0, 0, heights);

            // Two paint layers: light flowery meadow in the valley, lusher green on the hills.
            var meadow = new TerrainLayer { name = "ML_MeadowLayer", diffuseTexture = GrassTexture(ElementDatabase.Hex(0xD4F0CF), 11), tileSize = new Vector2(6f, 6f) };
            var hill = new TerrainLayer { name = "ML_HillLayer", diffuseTexture = GrassTexture(ElementDatabase.Hex(0xAEDDB3), 23), tileSize = new Vector2(8f, 8f) };
            data.terrainLayers = new[] { meadow, hill };
            int aRes = Mathf.NextPowerOfTwo(128 * Tiles);
            data.alphamapResolution = aRes;
            aRes = data.alphamapResolution;
            var alpha = new float[aRes, aRes, 2];
            for (int zi = 0; zi < aRes; zi++)
            for (int xi = 0; xi < aRes; xi++)
            {
                float x = xi / (float)(aRes - 1) * WorldSize - WorldSize * 0.5f;
                float z = zi / (float)(aRes - 1) * WorldSize - WorldSize * 0.5f;
                // Every tile gets the same light meadow in its middle and greener hills around it.
                float lx = Mathf.Repeat(x + Size * 0.5f, Size) - Size * 0.5f;
                float lz = Mathf.Repeat(z + Size * 0.5f, Size) - Size * 0.5f;
                float r = Mathf.Sqrt(lx * lx + lz * lz) + (Mathf.PerlinNoise(x * 0.1f, z * 0.1f) - 0.5f) * 10f;
                float w = Band(r, 14f, 30f);
                alpha[zi, xi, 0] = 1f - w;
                alpha[zi, xi, 1] = w;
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

        static Texture2D GrassTexture(Color baseColor, int seed)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "ML_Grass" + seed, wrapMode = TextureWrapMode.Repeat };
            var r = new System.Random(seed);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Tileable soft noise plus tiny speckles.
                float n = Mathf.PerlinNoise(Mathf.Sin(x / (float)size * Mathf.PI * 2f) * 2f + seed, Mathf.Sin(y / (float)size * Mathf.PI * 2f) * 2f + seed);
                float v = 0.92f + n * 0.12f + ((float)r.NextDouble() - 0.5f) * 0.05f;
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

        // ------------------------------------------------------------------ props

        static void FlowerPatch(Transform parent, Vector2 centre, int count)
        {
            var patch = new GameObject("Flower Patch").transform;
            patch.SetParent(parent, false);
            patch.position = OnGround(centre);
            Color[] petals =
            {
                ElementDatabase.Hex(0xF7A8C8), ElementDatabase.Hex(0xFFE08A), ElementDatabase.Hex(0xC9B3F5),
                ElementDatabase.Hex(0xA9D8FA), ElementDatabase.Hex(0xFFFFFF), ElementDatabase.Hex(0xFFB9A0),
            };
            Color main = petals[rng.Next(petals.Length)];
            var stem = MagicMaterials.LitShared(ElementDatabase.Hex(0x6FBF7E), 0.2f);
            var yellow = MagicMaterials.LitShared(ElementDatabase.Hex(0xFFD45C), 0.3f);
            for (int i = 0; i < count; i++)
            {
                Vector2 off = new Vector2(R() - 0.5f, R() - 0.5f) * 4.5f;
                Vector3 g = OnGround(centre + off);
                Color c = rng.NextDouble() < 0.75 ? main : petals[rng.Next(petals.Length)];
                var mat = MagicMaterials.LitShared(c, 0.35f);
                var f = new GameObject("Flower").transform;
                f.SetParent(patch, true);
                f.position = g;
                f.rotation = Quaternion.Euler(R() * 12f - 6f, R() * 360f, R() * 12f - 6f);
                float h = 0.3f + R() * 0.35f;
                MagicBuild.Primitive(PrimitiveType.Cylinder, "Stem", f, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.035f, h * 0.5f, 0.035f), stem);

                int kind = rng.Next(3);
                if (kind == 0) // daisy: flat petals with a yellow heart
                {
                    MagicBuild.Primitive(PrimitiveType.Cylinder, "Petals", f, new Vector3(0f, h, 0f), new Vector3(0.24f, 0.012f, 0.24f), mat);
                    MagicBuild.Primitive(PrimitiveType.Sphere, "Heart", f, new Vector3(0f, h + 0.02f, 0f), new Vector3(0.09f, 0.05f, 0.09f), yellow);
                }
                else if (kind == 1) // tulip
                {
                    MagicBuild.Primitive(PrimitiveType.Sphere, "Bloom", f, new Vector3(0f, h + 0.06f, 0f), new Vector3(0.14f, 0.2f, 0.14f), mat);
                }
                else // lupin: a little tower of blossoms
                {
                    for (int k = 0; k < 3; k++)
                        MagicBuild.Primitive(PrimitiveType.Sphere, "Blossom", f, new Vector3(0f, h + k * 0.09f, 0f), Vector3.one * (0.13f - k * 0.025f), mat);
                }
                MagicBuild.NoShadows(f.gameObject);
            }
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
