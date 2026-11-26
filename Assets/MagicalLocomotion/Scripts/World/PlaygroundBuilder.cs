using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// A basic, open sandbox to move around in: one big floating plateau with a grid floor
    /// (so speed and distance are easy to feel) and a test area for every kind of movement.
    ///
    ///   Centre ........ magic circle with the eight emblems + controls sign (spawn)
    ///   North ......... Runway: 45 m straight lane with distance markers (Water, Fire, Air)
    ///   East .......... Steps & Pillars: stairs, a ledge and pillars of rising height (Earth, jumping)
    ///   South-east .... Gaps: raised platforms with growing gaps (Fire, Electricity, Nature)
    ///   West .......... Shadow Garden: walls and a sealed vault (Darkness)
    ///   North-west .... Spire: a 15 m tower with floating steps and vine pods (Air, Light, Nature)
    /// </summary>
    public static class PlaygroundBuilder
    {
        public static readonly Vector3 SpawnPoint = new Vector3(0f, 0f, -4f);
        const float Half = 60f;

        public static Transform Build()
        {
            WorldKit.InitMaterials();
            var root = new GameObject("Magic Playground").transform;

            BuildGround(root);
            WorldKit.MagicCircle(root, Vector3.zero);
            WorldKit.ControlsSign(root, new Vector3(-3.2f, 1.7f, 1.5f), SpawnPoint + Vector3.up * 1.6f);

            BuildRunway(root);
            BuildStepsAndPillars(root);
            BuildGaps(root);
            BuildShadowGarden(root);
            BuildSpire(root);
            BuildTrees(root);

            WorldKit.SkyDecor(root, Vector3.zero);
            return root;
        }

        // ------------------------------------------------------------------ ground

        static void BuildGround(Transform root)
        {
            var grid = MagicMaterials.Lit(Color.white, 0.1f);
            var tex = WorldKit.GridTexture(ElementDatabase.Hex(0xDFF5E6), ElementDatabase.Hex(0xBFE0CF));
            if (grid.HasProperty("_BaseMap"))
            {
                grid.SetTexture("_BaseMap", tex);
                grid.SetTextureScale("_BaseMap", new Vector2(Half, Half)); // 2 m tiles
            }
            WorldKit.Block(root, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(Half * 2f, 1f, Half * 2f), grid);

            // Rocky underside so the plateau floats in the sky like the islands.
            MagicBuild.Primitive(PrimitiveType.Sphere, "Underside", root, new Vector3(0f, -16f, 0f), new Vector3(Half * 2.3f, 30f, Half * 2.3f), WorldKit.Rock, false);
            MagicBuild.Primitive(PrimitiveType.Sphere, "Underside Tip", root, new Vector3(6f, -32f, -4f), new Vector3(60f, 30f, 60f), WorldKit.RockDark, false);

            // Low border wall (you can still fly over it; falling off respawns you).
            float h = 0.7f;
            WorldKit.Block(root, "Border N", new Vector3(0f, h * 0.5f, Half - 0.3f), new Vector3(Half * 2f, h, 0.6f), WorldKit.Stone);
            WorldKit.Block(root, "Border S", new Vector3(0f, h * 0.5f, -Half + 0.3f), new Vector3(Half * 2f, h, 0.6f), WorldKit.Stone);
            WorldKit.Block(root, "Border E", new Vector3(Half - 0.3f, h * 0.5f, 0f), new Vector3(0.6f, h, Half * 2f), WorldKit.Stone);
            WorldKit.Block(root, "Border W", new Vector3(-Half + 0.3f, h * 0.5f, 0f), new Vector3(0.6f, h, Half * 2f), WorldKit.Stone);
        }

        static void ZoneSign(Transform root, Vector3 pos, string title, string subtitle, Color color)
        {
            var t = new GameObject("Zone " + title).transform;
            t.SetParent(root, false);
            t.position = pos;
            Vector3 away = pos - new Vector3(0f, pos.y, 0f);
            t.rotation = Quaternion.LookRotation(away.sqrMagnitude > 0.01f ? away : Vector3.forward);
            MagicBuild.Primitive(PrimitiveType.Cube, "Board", t, new Vector3(0f, 2.6f, 0.05f), new Vector3(3.4f, 1.1f, 0.08f), MagicMaterials.Lit(MagicPalette.Cream, 0.1f), false);
            MagicBuild.Primitive(PrimitiveType.Cube, "Stripe", t, new Vector3(0f, 3.1f, 0f), new Vector3(3.4f, 0.12f, 0.1f), MagicMaterials.Glow(color, 1f), false);
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Post", t, new Vector3(0f, 1.05f, 0.08f), new Vector3(0.12f, 1.05f, 0.12f), WorldKit.Wood, true);
            var a = MagicBuild.Text("Title", t, title, 0.045f, MagicPalette.Plum);
            a.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            var b = MagicBuild.Text("Subtitle", t, subtitle, 0.018f, new Color(0.3f, 0.25f, 0.35f));
            b.transform.localPosition = new Vector3(0f, 2.35f, 0f);
        }

        // ------------------------------------------------------------------ zones

        static void BuildRunway(Transform root)
        {
            Color water = ElementDatabase.Get(MagicElement.Water).GlowColor;
            ZoneSign(root, new Vector3(5f, 0f, 9f), "RUNWAY", "Water  -  Fire  -  Air", water);
            const float start = 10f, end = 55f;
            WorldKit.Block(root, "Runway", new Vector3(0f, 0.04f, (start + end) * 0.5f), new Vector3(6f, 0.08f, end - start), WorldKit.Stream);
            for (float z = start + 10f; z <= end; z += 10f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var post = MagicBuild.Primitive(PrimitiveType.Cube, "Marker", root, new Vector3(side * 3.6f, 0.6f, z), new Vector3(0.25f, 1.2f, 0.25f), WorldKit.Stone, true);
                    MagicBuild.Primitive(PrimitiveType.Sphere, "Marker Light", post.transform, new Vector3(0f, 0.6f, 0f), new Vector3(1.4f, 0.25f, 1.4f), MagicMaterials.Glow(water, 1.5f), false);
                }
                WorldKit.Label(root, (z - start) + " m", new Vector3(-3.6f, 1.6f, z), Vector3.forward, 0.04f);
            }
            WorldKit.Hoop(root, new Vector3(0f, 2.5f, 35f), 2f, ElementDatabase.Get(MagicElement.Fire).GlowColor);
            WorldKit.Hoop(root, new Vector3(0f, 5f, 48f), 2f, ElementDatabase.Get(MagicElement.Air).GlowColor);
        }

        static void BuildStepsAndPillars(Transform root)
        {
            Color earth = ElementDatabase.Get(MagicElement.Earth).GlowColor;
            ZoneSign(root, new Vector3(9f, 0f, 4f), "STEPS & PILLARS", "Earth  -  jumping  -  Air", earth);

            // Stairs up to a 3 m ledge (12 steps of 25 cm), ramp down the far side.
            for (int i = 0; i < 12; i++)
            {
                float h = (i + 1) * 0.25f;
                WorldKit.Block(root, "Step " + i, new Vector3(10.25f + i * 0.5f, h * 0.5f, 0f), new Vector3(0.5f, h, 4f), WorldKit.Stone);
            }
            WorldKit.Block(root, "Ledge", new Vector3(19f, 1.5f, 0f), new Vector3(6f, 3f, 6f), WorldKit.Stone);
            var ramp = WorldKit.Block(root, "Ramp", new Vector3(19f, 1.5f, -7.2f), new Vector3(4f, 0.4f, 9.2f), WorldKit.Stone);
            ramp.transform.localRotation = Quaternion.Euler(-19f, 0f, 0f);
            WorldKit.Crystal(root, new Vector3(20.5f, 3f, 1.5f), earth, 1f);

            // Pillars of rising height.
            float x = 26f;
            for (int i = 1; i <= 6; i++, x += 4f)
            {
                float h = i;
                MagicBuild.Primitive(PrimitiveType.Cylinder, "Pillar " + h + " m", root, new Vector3(x, h * 0.5f, 0f), new Vector3(2f, h * 0.5f, 2f), i % 2 == 0 ? WorldKit.Rock : WorldKit.RockDark, true);
                WorldKit.Label(root, h + " m", new Vector3(x, h + 0.8f, 0f), Vector3.right, 0.03f);
            }
        }

        static void BuildGaps(Transform root)
        {
            Color fire = ElementDatabase.Get(MagicElement.Fire).GlowColor;
            ZoneSign(root, new Vector3(9f, 0f, -12f), "GAPS", "Fire  -  Electricity  -  Nature", fire);
            const float top = 2.5f;
            var ramp = WorldKit.Block(root, "Gap Ramp", new Vector3(14.3f,top * 0.5f - 0.15f, -20f), new Vector3(8f, 0.4f, 4f), WorldKit.Stone);
            ramp.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);

            float[] gaps = { 3f, 5f, 7f, 9f };
            float x = 20f;
            for (int i = 0; i <= gaps.Length; i++)
            {
                WorldKit.Block(root, "Gap Platform " + i, new Vector3(x, top * 0.5f, -20f), new Vector3(4f, top, 4f), i % 2 == 0 ? WorldKit.Stone : WorldKit.Rock);
                if (i < gaps.Length)
                {
                    float mid = x + 2f + gaps[i] * 0.5f;
                    WorldKit.Label(root, gaps[i] + " m", new Vector3(mid, top + 1.2f, -20f), Vector3.right, 0.03f);
                    WorldKit.AnchorPod(root, new Vector3(mid, top + 6f, -20f));
                    x += 4f + gaps[i];
                }
            }
            WorldKit.Crystal(root, new Vector3(x, top, -20f), fire, 1.2f);
        }

        static void BuildShadowGarden(Transform root)
        {
            Color dark = ElementDatabase.Get(MagicElement.Darkness).GlowColor;
            ZoneSign(root, new Vector3(-9f, 0f, 0f), "SHADOW GARDEN", "Darkness: walk through the walls", dark);

            for (int i = 0; i < 3; i++)
                WorldKit.Block(root, "Shadow Wall " + i, new Vector3(-13f - i * 4f, 2f, 0f), new Vector3(0.8f, 4f, 12f), WorldKit.WallMat);

            // Sealed vault: no door, no window, a roof. Only shadow form gets you to the crystal inside.
            Vector3 c = new Vector3(-30f, 0f, 0f);
            const float s = 5f, h = 3.5f, w = 0.4f;
            WorldKit.Block(root, "Vault N", c + new Vector3(0f, h * 0.5f, s * 0.5f), new Vector3(s, h, w), WorldKit.WallMat);
            WorldKit.Block(root, "Vault S", c + new Vector3(0f, h * 0.5f, -s * 0.5f), new Vector3(s, h, w), WorldKit.WallMat);
            WorldKit.Block(root, "Vault E", c + new Vector3(s * 0.5f, h * 0.5f, 0f), new Vector3(w, h, s), WorldKit.WallMat);
            WorldKit.Block(root, "Vault W", c + new Vector3(-s * 0.5f, h * 0.5f, 0f), new Vector3(w, h, s), WorldKit.WallMat);
            WorldKit.Block(root, "Vault Roof", c + new Vector3(0f, h + w * 0.5f, 0f), new Vector3(s + w, w, s + w), WorldKit.WallMat);
            WorldKit.Crystal(root, c, dark, 1.2f);
            var glow = new GameObject("Vault Light").AddComponent<Light>();
            glow.transform.SetParent(root, false);
            glow.transform.position = c + Vector3.up * 1.5f;
            glow.type = LightType.Point;
            glow.color = ElementDatabase.Hex(0xC07BE0);
            glow.range = 4f;
            glow.intensity = 2f;
        }

        static void BuildSpire(Transform root)
        {
            Color air = ElementDatabase.Get(MagicElement.Air).GlowColor;
            ZoneSign(root, new Vector3(-7f, 0f, 9f), "SPIRE", "Air  -  Light  -  Nature", air);

            Vector3 c = new Vector3(-22f, 0f, 26f);
            const float height = 15f;
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Spire", root, c + Vector3.up * height * 0.5f, new Vector3(5f, height * 0.5f, 5f), WorldKit.RockDark, true);
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Spire Top", root, c + Vector3.up * (height + 0.2f), new Vector3(8f, 0.2f, 8f), WorldKit.Grass, true);
            WorldKit.Crystal(root, c + Vector3.up * (height + 0.4f), ElementDatabase.Get(MagicElement.Light).GlowColor, 1.6f);

            // Floating stepping stones spiralling up around the tower (one full turn, 1.2 m per step).
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * 6.5f, 1.2f + i * 1.2f, Mathf.Sin(a) * 6.5f);
                MagicBuild.Primitive(PrimitiveType.Cylinder, "Floating Step " + i, root, p, new Vector3(2.2f, 0.2f, 2.2f), WorldKit.Stone, true);
            }

            WorldKit.AnchorPod(root, c + new Vector3(7f, 10f, -6f));
            WorldKit.AnchorPod(root, c + new Vector3(-6f, 18f, 4f));
            WorldKit.AnchorPod(root, c + new Vector3(4f, 21f, 6f));
            WorldKit.Hoop(root, c + new Vector3(9f, 7f, -8f), 1.8f, air, 45f);
            WorldKit.Hoop(root, c + new Vector3(0f, 19f, -6f), 1.8f, air);
        }

        static void BuildTrees(Transform root)
        {
            var rng = new System.Random(7);
            int placed = 0;
            for (int tries = 0; tries < 200 && placed < 28; tries++)
            {
                float x = ((float)rng.NextDouble() * 2f - 1f) * (Half - 4f);
                float z = ((float)rng.NextDouble() * 2f - 1f) * (Half - 4f);
                Vector3 p = new Vector3(x, 0f, z);
                if (!IsFree(p)) continue;
                WorldKit.Tree(root, p, 3f + (float)rng.NextDouble() * 3f, rng.Next());
                placed++;
            }
        }

        /// <summary>Keeps trees out of the circle and the test zones.</summary>
        static bool IsFree(Vector3 p)
        {
            if (p.magnitude < 12f) return false;                                   // magic circle
            if (Mathf.Abs(p.x) < 6f && p.z > 6f && p.z < 58f) return false;        // runway
            if (p.x > 6f && p.x < 52f && Mathf.Abs(p.z) < 13f) return false;       // steps & pillars (+ ramp)
            if (p.x > 8f && p.z < -13f && p.z > -27f) return false;                // gaps
            if (p.x < -8f && p.x > -36f && Mathf.Abs(p.z) < 9f) return false;      // shadow garden
            if (Vector3.Distance(p, new Vector3(-22f, 0f, 26f)) < 12f) return false; // spire
            return true;
        }
    }
}
