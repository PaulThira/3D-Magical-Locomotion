using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>Shared building blocks (materials, islands, crystals, pods, hoops, signs, decor) for the environments.</summary>
    public static class WorldKit
    {
        public static Material Grass, Rock, RockDark, Stream, Cloud, WallMat, Pod, Stone, Wood;

        /// <summary>Forces InitMaterials to create fresh materials (editor baking).</summary>
        public static void ResetMaterials()
        {
            Grass = Rock = RockDark = Stream = Cloud = WallMat = Pod = Stone = Wood = null;
        }

        public static void InitMaterials()
        {
            if (Grass != null && Rock != null && Wood != null) return;
            Grass = MagicMaterials.Lit(ElementDatabase.Hex(0xD3F1D9), 0.15f);
            Rock = MagicMaterials.Lit(ElementDatabase.Hex(0xC2B0D4), 0.1f);
            RockDark = MagicMaterials.Lit(ElementDatabase.Hex(0x9E8CB4), 0.1f);
            Stone = MagicMaterials.Lit(ElementDatabase.Hex(0xEDE4F2), 0.2f);
            Wood = MagicMaterials.Lit(ElementDatabase.Hex(0xC9A58C), 0.1f);
            Stream = MagicMaterials.Glow(ElementDatabase.Hex(0x9ED8F5), 0.35f);
            Cloud = MagicMaterials.Glow(new Color(1f, 0.97f, 0.98f), 0.25f);
            WallMat = MagicMaterials.Glow(ElementDatabase.Hex(0x3A1F45), 0.25f);
            Pod = MagicMaterials.Glow(ElementDatabase.Hex(0x8BE07A), 1.2f);
        }

        /// <summary>Solid box (with collider) placed by its centre.</summary>
        public static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Material mat, float yaw = 0f)
        {
            var go = MagicBuild.Primitive(PrimitiveType.Cube, name, parent, center, size, mat, true);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        public static Transform Island(Transform parent, string name, Vector3 top, float radius)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = top;
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Top", t, new Vector3(0f, -0.3f, 0f), new Vector3(radius * 2f, 0.3f, radius * 2f), Grass, true);
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Rim", t, new Vector3(0f, -0.75f, 0f), new Vector3(radius * 2.04f, 0.2f, radius * 2.04f), Rock, false);
            var under = MagicBuild.Primitive(PrimitiveType.Sphere, "Underside", t, new Vector3(0f, -radius * 0.55f - 0.6f, 0f),
                new Vector3(radius * 1.95f, radius * 1.1f, radius * 1.95f), Rock, false);
            under.transform.localRotation = Quaternion.Euler(0f, radius * 37f, 0f);
            var tip = MagicBuild.Primitive(PrimitiveType.Sphere, "Underside Tip", t, new Vector3(radius * 0.1f, -radius * 1.15f - 0.6f, 0f),
                new Vector3(radius * 0.8f, radius * 0.9f, radius * 0.8f), RockDark, false);
            tip.transform.localRotation = Quaternion.Euler(10f, 0f, 5f);
            Tufts(t, radius, name.GetHashCode());
            return t;
        }

        /// <summary>Little pastel flower tufts scattered on a round area.</summary>
        public static void Tufts(Transform t, float radius, int seed, float minR = 0.55f)
        {
            var rng = new System.Random(seed);
            int tufts = Mathf.RoundToInt(radius * 1.5f);
            for (int i = 0; i < tufts; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = radius * (minR + (0.9f - minR) * (float)rng.NextDouble());
                Color c = Color.Lerp(MagicPalette.Pink, MagicPalette.Butter, (float)rng.NextDouble());
                var tuft = MagicBuild.Primitive(PrimitiveType.Sphere, "Tuft", t, new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r),
                    new Vector3(0.5f, 0.3f, 0.5f) * (0.6f + (float)rng.NextDouble() * 0.6f), MagicMaterials.LitShared(c, 0.2f), false);
                MagicBuild.NoShadows(tuft);
            }
        }

        /// <summary>The painted wheel as a glowing circle on the ground, with the eight emblems floating around it.</summary>
        public static void MagicCircle(Transform parent, Vector3 center, float radius = 6.5f)
        {
            var alpha = MagicMaterials.Alpha();
            var add = MagicMaterials.Additive();
            float k = radius / 6.5f;

            var circleRoot = new GameObject("Magic Circle").transform;
            circleRoot.SetParent(parent, false);
            circleRoot.position = center + Vector3.up * 0.03f;
            circleRoot.rotation = Quaternion.Euler(90f, 0f, 0f); // XY drawings now lie on the ground

            var ring = MagicBuild.Line("Ring", circleRoot, add, 0.12f, new Color(0.85f, 0.8f, 1f, 0.8f), false, true);
            MagicBuild.SetPoints(ring, MagicBuild.Circle(radius, 128));
            ring.alignment = LineAlignment.TransformZ;
            var ring2 = MagicBuild.Line("Inner Ring", circleRoot, add, 0.05f, new Color(1f, 0.9f, 0.7f, 0.7f), false, true);
            MagicBuild.SetPoints(ring2, MagicBuild.Circle(2.2f * k, 96));
            ring2.alignment = LineAlignment.TransformZ;

            for (int i = 0; i < ElementDatabase.Count; i++)
            {
                var info = ElementDatabase.Get(i);
                float a = i * 45f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);

                var spoke = MagicBuild.Line("Spoke " + info.DisplayName, circleRoot, add, 0.05f, new Color(info.GlowColor.r, info.GlowColor.g, info.GlowColor.b, 0.6f));
                MagicBuild.SetPoints(spoke, new[] { dir * 2.2f * k, dir * (radius - 0.9f) });
                spoke.alignment = LineAlignment.TransformZ;

                var spot = MagicBuild.Disc("Spot " + info.DisplayName, circleRoot, 1.1f,
                    new Color(info.GlowColor.r, info.GlowColor.g, info.GlowColor.b, 0.55f), new Color(info.GlowColor.r, info.GlowColor.g, info.GlowColor.b, 0f), add, 40, -0.01f);
                spot.transform.localPosition = dir * radius + Vector3.back * 0.01f;

                Vector3 world = center + new Vector3(dir.x, 0f, dir.y) * radius;
                var holder = new GameObject(info.DisplayName + " Pedestal").transform;
                holder.SetParent(parent, false);
                holder.position = world + Vector3.up * 1.7f;
                holder.rotation = Quaternion.LookRotation(holder.position - (center + Vector3.up * 1.7f));
                var emblem = ElementEmblem.Build(holder, info, 0.45f, 0.08f, alpha, 0.8f);
                var bob = emblem.AddComponent<Bobber>();
                bob.Amplitude = 0.12f;
                bob.Speed = 1.2f;

                var label = MagicBuild.Text("Label", holder, info.DisplayName + "\n<size=40>" + info.MovementName + "</size>", 0.02f, MagicPalette.Plum);
                label.richText = true;
                label.transform.localPosition = new Vector3(0f, -0.85f, 0f);

                Crystal(parent, world, info.GlowColor, 0.7f);
            }
        }

        public static void ControlsSign(Transform parent, Vector3 pos, Vector3 viewerEye)
        {
            var sign = new GameObject("Controls Sign").transform;
            sign.SetParent(parent, false);
            sign.position = pos;
            Vector3 look = pos - viewerEye;
            look.y = 0f;
            sign.rotation = Quaternion.LookRotation(look);

            MagicBuild.Primitive(PrimitiveType.Cube, "Board", sign, new Vector3(0f, 0f, 0.03f), new Vector3(2.1f, 1.45f, 0.04f), MagicMaterials.Lit(MagicPalette.Cream, 0.1f), false);
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Post", sign, new Vector3(0f, -1.2f, 0.06f), new Vector3(0.08f, 0.6f, 0.08f), RockDark, false);

            var title = MagicBuild.Text("Title", sign, "MAGICAL LOCOMOTION", 0.02f, MagicPalette.Plum);
            title.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var body = MagicBuild.Text("Body", sign,
                "Quest:  hold LEFT GRIP to open the wheel,\n" +
                "tilt the stick or touch a disc with the staff, release.\n" +
                "X / Y  previous / next element\n" +
                "Left stick move   Right stick turn   A jump\n" +
                "RIGHT TRIGGER  cast your element's movement\n\n" +
                "Desktop:  WASD + mouse, hold TAB for the wheel,\n" +
                "1-8 or Q / E switch, left click cast, Space jump",
                0.0095f, new Color(0.25f, 0.2f, 0.3f));
            body.transform.localPosition = new Vector3(0f, -0.08f, 0f);
        }

        /// <summary>A floating text label facing the given direction (text is readable from -forward).</summary>
        public static TextMesh Label(Transform parent, string text, Vector3 pos, Vector3 facingAwayFromViewer, float size = 0.04f)
        {
            var tm = MagicBuild.Text("Label " + text, parent, text, size, MagicPalette.Plum);
            tm.transform.position = pos;
            tm.transform.rotation = Quaternion.LookRotation(facingAwayFromViewer);
            return tm;
        }

        public static void AnchorPod(Transform parent, Vector3 position)
        {
            var go = MagicBuild.Primitive(PrimitiveType.Sphere, "Anchor Pod", parent, position, Vector3.one * 0.9f, Pod, true);
            var bob = go.AddComponent<Bobber>();
            bob.Amplitude = 0.25f;
            bob.Speed = 0.8f;
            for (int i = 0; i < 3; i++)
            {
                var leaf = MagicBuild.Primitive(PrimitiveType.Sphere, "Leaf", go.transform, Vector3.zero, new Vector3(0.35f, 1.6f, 0.15f), MagicMaterials.LitShared(ElementDatabase.Hex(0x3A9C6B), 0.3f), false);
                leaf.transform.localRotation = Quaternion.Euler(0f, i * 120f, 35f);
                leaf.transform.localPosition = leaf.transform.localRotation * new Vector3(0f, 0.5f, 0f);
            }
        }

        public static void Hoop(Transform parent, Vector3 position, float radius, Color color, float yaw = 0f)
        {
            var t = new GameObject("Hoop").transform;
            t.SetParent(parent, false);
            t.position = position;
            t.rotation = Quaternion.Euler(0f, yaw, 0f);
            var lr = MagicBuild.Line("Ring", t, MagicMaterials.Additive(), 0.1f, new Color(color.r, color.g, color.b, 0.85f), false, true);
            MagicBuild.SetPoints(lr, MagicBuild.Circle(radius, 64));
            lr.alignment = LineAlignment.TransformZ;
            var lr2 = MagicBuild.Line("Glow", t, MagicMaterials.Additive(), 0.35f, new Color(color.r, color.g, color.b, 0.2f), false, true);
            MagicBuild.SetPoints(lr2, MagicBuild.Circle(radius, 64));
            lr2.alignment = LineAlignment.TransformZ;
            var bob = t.gameObject.AddComponent<Bobber>();
            bob.Amplitude = 0.2f;
            bob.Speed = 0.7f;
        }

        public static void Crystal(Transform parent, Vector3 basePos, Color color, float size)
        {
            var t = new GameObject("Crystal").transform;
            t.SetParent(parent, true);
            t.position = basePos;
            var mat = MagicMaterials.Glow(Color.Lerp(color, Color.white, 0.3f), 1.1f);
            for (int i = 0; i < 4; i++)
            {
                float h = size * (i == 0 ? 1f : 0.55f);
                var shard = MagicBuild.Primitive(PrimitiveType.Cube, "Shard", t, Vector3.zero, new Vector3(0.22f, h, 0.22f) * size, mat, false);
                shard.transform.localRotation = i == 0 ? Quaternion.Euler(0f, 45f, 0f) : Quaternion.Euler(25f, i * 120f, 0f);
                shard.transform.localPosition = shard.transform.localRotation * new Vector3(0f, h * size * 0.4f, 0f);
                MagicBuild.NoShadows(shard);
            }
        }

        /// <summary>Pastel tree: trunk plus a cluster of round crowns. Trunk has a collider.</summary>
        public static void Tree(Transform parent, Vector3 pos, float height, int seed)
        {
            var rng = new System.Random(seed);
            var t = new GameObject("Tree").transform;
            t.SetParent(parent, false);
            t.position = pos;
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0f, height * 0.35f, 0f), new Vector3(0.35f, height * 0.35f, 0.35f), Wood, true);
            Color[] crowns = { MagicPalette.Pink, MagicPalette.Lavender, MagicPalette.Mint, MagicPalette.Peach };
            var mat = MagicMaterials.LitShared(Color.Lerp(crowns[rng.Next(crowns.Length)], Color.white, 0.1f), 0.2f);
            for (int i = 0; i < 4; i++)
            {
                float s = height * (0.35f + 0.15f * (float)rng.NextDouble());
                Vector3 o = new Vector3(((float)rng.NextDouble() - 0.5f) * height * 0.35f, height * (0.7f + 0.2f * (float)rng.NextDouble()), ((float)rng.NextDouble() - 0.5f) * height * 0.35f);
                MagicBuild.Primitive(PrimitiveType.Sphere, "Crown", t, o, Vector3.one * s, mat, false);
            }
        }

        public static void SkyDecor(Transform parent, Vector3 center, int seed = 1234)
        {
            var t = new GameObject("Sky Decor").transform;
            t.SetParent(parent, false);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();

            for (int i = 0; i < 36; i++)
            {
                float a = R() * Mathf.PI * 2f;
                float d = 90f + R() * 140f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * d, -30f + R() * 70f, Mathf.Sin(a) * d);
                float s = 2f + R() * 9f;
                var rockGo = MagicBuild.Primitive(PrimitiveType.Sphere, "Far Rock", t, p, new Vector3(s, s * 0.7f, s), R() > 0.5f ? Rock : RockDark, false);
                rockGo.transform.rotation = Quaternion.Euler(R() * 30f, R() * 360f, R() * 30f);
                MagicBuild.Primitive(PrimitiveType.Cylinder, "Far Rock Top", rockGo.transform, new Vector3(0f, 0.42f, 0f), new Vector3(1f, 0.08f, 1f), Grass, false);
                MagicBuild.NoShadows(rockGo);
            }

            for (int i = 0; i < 40; i++)
            {
                Vector3 c = center + new Vector3(-100f + R() * 200f, -18f - R() * 10f, -100f + R() * 200f);
                int puffs = 3 + rng.Next(4);
                for (int k = 0; k < puffs; k++)
                {
                    float s = 5f + R() * 9f;
                    var puff = MagicBuild.Primitive(PrimitiveType.Sphere, "Cloud", t, c + new Vector3((R() - 0.5f) * 14f, R() * 3f, (R() - 0.5f) * 10f),
                        new Vector3(s * 1.6f, s * 0.7f, s), Cloud, false);
                    MagicBuild.NoShadows(puff);
                }
            }
        }

        /// <summary>Tileable grid texture so the user can feel speed and distance on large floors.</summary>
        public static Texture2D GridTexture(Color fill, Color line)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "ML_Grid", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool edge = x < 2 || y < 2;
                bool dot = (x > 30 && x < 34 && y > 30 && y < 34);
                px[y * size + x] = edge ? line : dot ? Color.Lerp(fill, line, 0.5f) : fill;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }
    }
}
