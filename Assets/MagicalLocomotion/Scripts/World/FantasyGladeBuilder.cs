using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// "The Elemental Glade": a dreamy floating island in the pastel sky.
    ///
    ///   Centre .......... the magic circle and the floating Heart of Magic (spawn)
    ///   Eight shrines ... one per element, in the same clockwise order as the wheel, reached by stone paths:
    ///                     Electricity (N) storm spires under a crackling cloud
    ///                     Fire (NE)       glowing lava mound with braziers
    ///                     Light (E)       white henge around a floating sun-orb and a sky beam
    ///                     Earth (SE)      rock arch and floating boulders
    ///                     Nature (S)      giant pastel tree with glowing mushrooms and vines
    ///                     Water (SW)      pond fed by a waterfall from a floating rock
    ///                     Darkness (W)    crystal grove and a crescent-moon arch in purple fog
    ///                     Air (NW)        floating stepping stones inside spinning wind spirals
    ///   Around .......... pastel trees, mushrooms, flowers, ruins, lanterns, fireflies,
    ///                     a bridge to the Portal Isle and more islands in the sky.
    ///
    /// Works both at runtime and in edit mode (the editor menu bakes it into a real scene).
    /// </summary>
    public static class FantasyGladeBuilder
    {
        public static readonly Vector3 SpawnPoint = new Vector3(0f, 0f, -4f);

        const float R = 38f;            // island radius
        const float ShrineDist = 24f;   // distance of the shrines from the centre
        const float BridgeAngle = -22.5f;
        const float WaterLevel = -0.55f;

        static readonly Vector2[] Shrines = new Vector2[ElementDatabase.Count];
        static Transform root;
        static System.Random rng;

        static Material stemMat, darkWood, roseRock, peachRock, cream, cloudGrey, leafGreen;

        // ================================================================== entry

        public static Transform Build()
        {
            WorldKit.InitMaterials();
            rng = new System.Random(42);
            for (int i = 0; i < ElementDatabase.Count; i++) Shrines[i] = Dir(i * 45f) * ShrineDist;

            stemMat = MagicMaterials.Lit(ElementDatabase.Hex(0xF4EEDF), 0.2f);
            darkWood = MagicMaterials.Lit(ElementDatabase.Hex(0xA7806C), 0.1f);
            roseRock = MagicMaterials.Lit(ElementDatabase.Hex(0xC98E92), 0.1f);
            peachRock = MagicMaterials.Lit(ElementDatabase.Hex(0xE0A882), 0.1f);
            cream = MagicMaterials.Lit(ElementDatabase.Hex(0xF7F1E6), 0.3f);
            cloudGrey = MagicMaterials.Lit(ElementDatabase.Hex(0x8F88AC), 0.1f);
            leafGreen = MagicMaterials.Lit(ElementDatabase.Hex(0x8FD3A0), 0.3f);

            root = new GameObject("Elemental Glade").transform;

            BuildTerrain();
            WorldKit.MagicCircle(root, Vector3.zero);
            WorldKit.ControlsSign(root, new Vector3(-3.2f, 1.7f, 1.5f), SpawnPoint + Vector3.up * 1.6f);
            BuildHeart();
            BuildPaths();

            for (int i = 0; i < ElementDatabase.Count; i++)
            {
                var info = ElementDatabase.Get(i);
                var shrine = new GameObject("Shrine of " + info.DisplayName).transform;
                shrine.SetParent(root, false);
                Vector3 c = Ground(Shrines[i]);
                ShrineCommon(shrine, c, info);
                switch (info.Element)
                {
                    case MagicElement.Electricity: Electricity(shrine, c, info); break;
                    case MagicElement.Fire: Fire(shrine, c, info); break;
                    case MagicElement.Light: LightShrine(shrine, c, info); break;
                    case MagicElement.Earth: Earth(shrine, c, info); break;
                    case MagicElement.Nature: Nature(shrine, c, info); break;
                    case MagicElement.Water: Water(shrine, c, info); break;
                    case MagicElement.Darkness: Darkness(shrine, c, info); break;
                    case MagicElement.Air: Air(shrine, c, info); break;
                }
            }

            Scatter();
            BuildSatellites();

            var fireflies = Emitters.Default(ElementDatabase.Hex(0xFFF3A0), ElementDatabase.Hex(0xC8FFB0));
            fireflies.Shape = ParticleSystemShapeType.Box;
            fireflies.BoxSize = new Vector3(70f, 4f, 70f);
            fireflies.Rate = 40f; fireflies.LifeMin = 4f; fireflies.LifeMax = 7f;
            fireflies.SpeedMin = 0.05f; fireflies.SpeedMax = 0.2f; fireflies.SizeMin = 0.05f; fireflies.SizeMax = 0.11f;
            fireflies.Noise = 0.5f;
            Emitters.Create("Fireflies", root, new Vector3(0f, 2f, 0f), fireflies);

            WorldKit.SkyDecor(root, Vector3.zero, 99);
            return root;
        }

        // ================================================================== terrain

        static Vector2 Dir(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a)); // x, z (0 = north, clockwise)
        }

        static float Band(float v, float a, float b) => MagicBuild.Smooth01((v - a) / (b - a));

        /// <summary>Ground height of the main island at (x, z). Everything is placed with this.</summary>
        public static float Height(float x, float z)
        {
            var p = new Vector2(x, z);
            float r = p.magnitude;

            float hills = Mathf.PerlinNoise(x * 0.05f + 31.7f, z * 0.05f + 12.3f) * 3.2f
                        + Mathf.PerlinNoise(x * 0.13f + 5.1f, z * 0.13f + 9.4f) * 0.8f - 0.9f;
            hills = Mathf.Max(0f, hills);

            float mask = Band(r, 10f, 20f);                                       // flat centre
            for (int i = 0; i < Shrines.Length; i++) mask *= Band(Vector2.Distance(p, Shrines[i]), 5.5f, 10f); // flat shrines
            Vector2 bridge = Dir(BridgeAngle);
            if (r > 26f)
            {
                float lateral = Mathf.Abs(bridge.x * p.y - bridge.y * p.x);
                if (Vector2.Dot(p, bridge) > 0f) mask *= Band(lateral, 2.5f, 7f);    // flat bridge head
            }
            float h = hills * mask;

            float dw = Vector2.Distance(p, Shrines[(int)MagicElement.Water]);
            h -= 1.6f * (1f - Band(dw, 3.5f, 8.5f));                              // pond

            if (r > R - 3f) h -= (r - (R - 3f)) * (r - (R - 3f)) * 0.25f;          // rounded rim
            return h;
        }

        static Vector3 Ground(Vector2 xz, float lift = 0f) => new Vector3(xz.x, Height(xz.x, xz.y) + lift, xz.y);
        static Vector3 Ground(float x, float z, float lift = 0f) => new Vector3(x, Height(x, z) + lift, z);

        static void BuildTerrain()
        {
            const int rings = 48, segs = 128;
            var verts = new Vector3[1 + rings * segs + segs];
            verts[0] = Ground(0f, 0f);
            for (int k = 1; k <= rings; k++)
            for (int j = 0; j < segs; j++)
            {
                float rr = R * k / rings;
                float a = j * Mathf.PI * 2f / segs;
                verts[1 + (k - 1) * segs + j] = Ground(Mathf.Sin(a) * rr, Mathf.Cos(a) * rr);
            }
            int skirt = 1 + rings * segs;
            for (int j = 0; j < segs; j++)
            {
                Vector3 e = verts[1 + (rings - 1) * segs + j];
                verts[skirt + j] = new Vector3(e.x * 0.97f, e.y - 3f, e.z * 0.97f);
            }

            var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j < segs; j++)
            {
                int a = 1 + j, b = 1 + (j + 1) % segs;
                tris.Add(0); tris.Add(a); tris.Add(b);
            }
            for (int k = 1; k < rings; k++)
            for (int j = 0; j < segs; j++)
            {
                int a = 1 + (k - 1) * segs + j, b = 1 + (k - 1) * segs + (j + 1) % segs;
                int c = a + segs, d = b + segs;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
            for (int j = 0; j < segs; j++)
            {
                int a = 1 + (rings - 1) * segs + j, b = 1 + (rings - 1) * segs + (j + 1) % segs;
                int c = skirt + j, d = skirt + (j + 1) % segs;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }

            var mesh = new Mesh { name = "ML_GladeTerrain" };
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("Terrain");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var grass = MagicMaterials.Lit(ElementDatabase.Hex(0xCDEFD3), 0.12f);
            if (grass.HasProperty("_Cull")) grass.SetFloat("_Cull", 0f); // render both faces (skirt)
            grass.doubleSidedGI = true;
            go.AddComponent<MeshRenderer>().sharedMaterial = grass;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            // Rocky underside.
            MagicBuild.Primitive(PrimitiveType.Sphere, "Underside", root, new Vector3(0f, -R * 0.42f - 1.5f, 0f), new Vector3(R * 2.02f, R * 0.85f, R * 2.02f), WorldKit.Rock);
            MagicBuild.Primitive(PrimitiveType.Sphere, "Underside Tip", root, new Vector3(4f, -R * 0.85f, -3f), new Vector3(R * 1.1f, R * 0.8f, R * 1.1f), WorldKit.RockDark);
            for (int i = 0; i < 9; i++)
            {
                Vector2 d = Dir(i * 40f + (float)rng.NextDouble() * 20f) * (R * (0.55f + 0.3f * (float)rng.NextDouble()));
                float s = 3f + (float)rng.NextDouble() * 5f;
                MagicBuild.Primitive(PrimitiveType.Sphere, "Hanging Rock", root, new Vector3(d.x, -R * 0.55f - (float)rng.NextDouble() * 8f, d.y),
                    new Vector3(s, s * 1.8f, s), (i % 2 == 0) ? WorldKit.Rock : WorldKit.RockDark);
            }
        }

        // ================================================================== centre

        static void BuildHeart()
        {
            var heart = new GameObject("Heart of Magic").transform;
            heart.SetParent(root, false);
            heart.position = new Vector3(0f, 6.5f, 0f);
            var bob = heart.gameObject.AddComponent<Bobber>();
            bob.Amplitude = 0.3f;
            bob.Speed = 0.6f;

            var core = new GameObject("Core").transform;
            core.SetParent(heart, false);
            core.gameObject.AddComponent<Spinner>().DegreesPerSecond = 25f;
            var mat = MagicMaterials.Glow(ElementDatabase.Hex(0xFBE9FF), 2.2f);
            var gem = MagicBuild.Primitive(PrimitiveType.Cube, "Gem", core, Vector3.zero, new Vector3(1f, 1f, 1f), mat);
            gem.transform.localRotation = Quaternion.Euler(45f, 0f, 35.26f);
            gem.transform.localScale = new Vector3(1f, 1f, 1f) * 1.1f;
            var gem2 = MagicBuild.Primitive(PrimitiveType.Cube, "Gem Inner", core, Vector3.zero, Vector3.one * 0.8f, MagicMaterials.Glow(ElementDatabase.Hex(0xBFE6FF), 2.5f));
            gem2.transform.localRotation = Quaternion.Euler(0f, 45f, 45f);

            var orbit = new GameObject("Element Orbs").transform;
            orbit.SetParent(heart, false);
            var orbiter = orbit.gameObject.AddComponent<Orbiter>();
            orbiter.Radius = 2.4f;
            orbiter.Speed = 20f;
            for (int i = 0; i < ElementDatabase.Count; i++)
            {
                var info = ElementDatabase.Get(i);
                float a = i * Mathf.PI * 2f / ElementDatabase.Count;
                MagicBuild.Primitive(PrimitiveType.Sphere, info.DisplayName + " Orb", orbit, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.4f,
                    Vector3.one * 0.35f, MagicMaterials.Glow(info.GlowColor, 2.2f));
            }
            MagicBuild.NoShadows(heart.gameObject);

            AddLight(heart, heart.position, ElementDatabase.Hex(0xF4D9FF), 12f, 2.5f);
            var sparkle = Emitters.Default(MagicPalette.Lavender, MagicPalette.SkyBlue);
            sparkle.Radius = 2.5f; sparkle.Rate = 25f; sparkle.SizeMin = 0.04f; sparkle.SizeMax = 0.12f;
            Emitters.Create("Heart Sparkles", heart, heart.position, sparkle);
        }

        static void BuildPaths()
        {
            var paths = new GameObject("Paths").transform;
            paths.SetParent(root, false);
            for (int i = 0; i < ElementDatabase.Count; i++)
            {
                Vector2 d = Dir(i * 45f);
                Vector2 side = new Vector2(d.y, -d.x);
                float end = (i == (int)MagicElement.Water) ? ShrineDist - 8.5f : ShrineDist - 4.5f;
                for (float r = 8f; r < end; r += 1.7f)
                {
                    Vector2 p = d * r + side * Mathf.Sin(r * 0.35f + i) * 0.6f;
                    var stone = MagicBuild.Primitive(PrimitiveType.Cylinder, "Path Stone", paths, Ground(p, 0.03f),
                        new Vector3(1.1f, 0.05f, 0.85f) * (0.85f + 0.3f * (float)rng.NextDouble()), WorldKit.Stone);
                    stone.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                }
            }
        }

        // ================================================================== shrines

        static void ShrineCommon(Transform s, Vector3 c, ElementInfo info)
        {
            if (info.Element != MagicElement.Water)
            {
                var glow = MagicBuild.Disc("Ground Glow", s, 4.5f, WithAlpha(info.GlowColor, 0.45f), WithAlpha(info.GlowColor, 0f), MagicMaterials.Additive(), 48);
                glow.transform.position = c + Vector3.up * 0.06f;
                glow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }

            float h = info.Element == MagicElement.Nature ? 4.2f : info.Element == MagicElement.Electricity ? 8f : 5.5f;
            var holder = new GameObject("Emblem").transform;
            holder.SetParent(s, false);
            holder.position = c + Vector3.up * h - new Vector3(c.x, 0f, c.z).normalized * 3.2f;
            holder.rotation = Quaternion.LookRotation(new Vector3(holder.position.x, 0f, holder.position.z));
            var emblem = ElementEmblem.Build(holder, info, 0.7f, 0.1f, MagicMaterials.Alpha(), 0.9f);
            var bob = emblem.AddComponent<Bobber>();
            bob.Amplitude = 0.2f;
            bob.Speed = 0.9f;
            var label = MagicBuild.Text("Name", holder, "Shrine of " + info.DisplayName, 0.03f, MagicPalette.Plum);
            label.transform.localPosition = new Vector3(0f, -1.15f, 0f);

            var l = AddLight(s, c + Vector3.up * 3f, info.GlowColor, 11f, 1.8f);
            l.gameObject.AddComponent<LightPulse>().Base = 1.8f;
        }

        static void Electricity(Transform s, Vector3 c, ElementInfo info)
        {
            var mat = MagicMaterials.Glow(ElementDatabase.Hex(0xFFF0A0), 1.4f);
            var matPale = MagicMaterials.Glow(ElementDatabase.Hex(0xFFFBE0), 1.2f);
            for (int k = 0; k < 7; k++)
            {
                bool centre = k == 0;
                Vector2 off = centre ? Vector2.zero : Dir(k * 60f + 10f) * (2.2f + (float)rng.NextDouble() * 0.6f);
                float h = centre ? 6.5f : 2.5f + (float)rng.NextDouble() * 3f;
                var spire = MagicBuild.Primitive(PrimitiveType.Cube, "Storm Spire", s, Ground(new Vector2(c.x, c.z) + off, h * 0.5f - 0.3f),
                    new Vector3(0.55f, h, 0.55f) * (centre ? 1.3f : 1f), k % 2 == 0 ? mat : matPale, true);
                spire.transform.localRotation = Quaternion.Euler(Rand(-8f, 8f), (float)rng.NextDouble() * 90f, Rand(-8f, 8f));
            }

            Vector3 cloud = c + Vector3.up * 11.5f;
            for (int k = 0; k < 7; k++)
            {
                float sz = 2.5f + (float)rng.NextDouble() * 2.5f;
                var puff = MagicBuild.Primitive(PrimitiveType.Sphere, "Storm Cloud", s, cloud + new Vector3(Rand(-3f, 3f), Rand(-0.5f, 0.8f), Rand(-3f, 3f)),
                    new Vector3(sz * 1.4f, sz * 0.8f, sz), cloudGrey);
                MagicBuild.NoShadows(puff);
            }

            var bolt = MagicBuild.Line("Lightning", s, MagicMaterials.Additive(), 0.18f, ElementDatabase.Hex(0xFFF6B0), true);
            var flash = AddLight(s, c + Vector3.up * 8f, ElementDatabase.Hex(0xFFF2A0), 20f, 0f);
            var flicker = bolt.gameObject.AddComponent<LightningFlicker>();
            flicker.From = cloud + Vector3.down * 1.2f;
            flicker.To = c + Vector3.up * 8.4f;
            flicker.Flash = flash;

            var sparks = Emitters.Default(ElementDatabase.Hex(0xFFF6A0), Color.white);
            sparks.Radius = 2.5f; sparks.Rate = 25f; sparks.Noise = 1.2f; sparks.LifeMin = 0.3f; sparks.LifeMax = 0.8f; sparks.SizeMin = 0.04f; sparks.SizeMax = 0.1f;
            Emitters.Create("Static Sparks", s, c + Vector3.up * 3f, sparks);
        }

        static void Fire(Transform s, Vector3 c, ElementInfo info)
        {
            var mound = MagicBuild.Primitive(PrimitiveType.Sphere, "Ember Mound", s, c + Vector3.down * 0.2f, new Vector3(7f, 2.4f, 7f), roseRock);
            Solid(mound);
            var lava = MagicBuild.Primitive(PrimitiveType.Sphere, "Lava", s, c + Vector3.up * 0.85f, new Vector3(3.4f, 0.6f, 3.4f), MagicMaterials.Glow(ElementDatabase.Hex(0xFF8A4C), 2.6f));
            MagicBuild.NoShadows(lava);

            var embers = Emitters.Default(ElementDatabase.Hex(0xFFB060), ElementDatabase.Hex(0xFFE08A));
            embers.Shape = ParticleSystemShapeType.Circle; embers.Radius = 1.4f; embers.Rate = 35f;
            embers.Velocity = new Vector3(0f, 1.3f, 0f); embers.LifeMin = 2f; embers.LifeMax = 4f; embers.Noise = 0.5f;
            Emitters.Create("Embers", s, c + Vector3.up * 1.2f, embers);

            for (int k = 0; k < 4; k++)
            {
                Vector3 p = Ground(new Vector2(c.x, c.z) + Dir(45f + k * 90f) * 4.6f);
                MagicBuild.Primitive(PrimitiveType.Cylinder, "Brazier", s, p + Vector3.up * 0.6f, new Vector3(0.6f, 0.6f, 0.6f), WorldKit.RockDark, true);
                MagicBuild.Primitive(PrimitiveType.Sphere, "Brazier Bowl", s, p + Vector3.up * 1.25f, new Vector3(0.9f, 0.35f, 0.9f), roseRock);
                var flame = Emitters.Default(ElementDatabase.Hex(0xFF7A45), ElementDatabase.Hex(0xFFD36B));
                flame.Radius = 0.15f; flame.Rate = 30f; flame.LifeMin = 0.4f; flame.LifeMax = 0.9f;
                flame.SpeedMin = 0.4f; flame.SpeedMax = 0.9f; flame.SizeMin = 0.2f; flame.SizeMax = 0.4f;
                flame.Velocity = new Vector3(0f, 0.8f, 0f); flame.Noise = 0.3f;
                Emitters.Create("Flame", s, p + Vector3.up * 1.45f, flame);
            }
            AddLight(s, c + Vector3.up * 2.2f, ElementDatabase.Hex(0xFF9A5A), 12f, 2.5f).gameObject.AddComponent<LightPulse>().Base = 2.5f;
        }

        static void LightShrine(Transform s, Vector3 c, ElementInfo info)
        {
            const int n = 8;
            const float rad = 4.2f;
            for (int k = 0; k < n; k++)
            {
                Vector2 d = Dir(k * 360f / n);
                Vector3 p = Ground(new Vector2(c.x, c.z) + d * rad);
                MagicBuild.Primitive(PrimitiveType.Cube, "Henge Pillar", s, new Vector3(p.x, c.y + 1.7f, p.z), new Vector3(0.7f, 4f, 0.7f), cream, true)
                    .transform.localRotation = Quaternion.Euler(0f, -k * 360f / n, 0f);

                Vector2 d2 = Dir((k + 1) * 360f / n);
                Vector2 mid = (d + d2) * 0.5f * rad;
                float len = Vector2.Distance(d, d2) * rad + 0.7f;
                var lintel = MagicBuild.Primitive(PrimitiveType.Cube, "Henge Lintel", s, new Vector3(c.x + mid.x, c.y + 3.95f, c.z + mid.y), new Vector3(len, 0.45f, 0.85f), cream, true);
                lintel.transform.localRotation = Quaternion.LookRotation(new Vector3(mid.x, 0f, mid.y)) ;
            }

            var orb = MagicBuild.Primitive(PrimitiveType.Sphere, "Sun Orb", s, c + Vector3.up * 2.4f, Vector3.one * 1.4f, MagicMaterials.Glow(ElementDatabase.Hex(0xFFF2C4), 3f));
            MagicBuild.NoShadows(orb);
            var bob = orb.AddComponent<Bobber>();
            bob.Amplitude = 0.25f;
            bob.Speed = 1f;

            var beam = MagicBuild.Line("Sky Beam", s, MagicMaterials.Additive(), 1.8f, new Color(1f, 0.96f, 0.85f, 0.16f), true);
            MagicBuild.SetPoints(beam, new[] { c, c + Vector3.up * 40f });
            var core = MagicBuild.Line("Sky Beam Core", s, MagicMaterials.Additive(), 0.45f, new Color(1f, 0.98f, 0.9f, 0.35f), true);
            MagicBuild.SetPoints(core, new[] { c, c + Vector3.up * 40f });

            var glints = Emitters.Default(ElementDatabase.Hex(0xFFF4C9), Color.white);
            glints.Radius = 3f; glints.Rate = 18f; glints.Velocity = new Vector3(0f, 0.4f, 0f); glints.LifeMin = 2f; glints.LifeMax = 4f;
            glints.SizeMin = 0.04f; glints.SizeMax = 0.1f;
            Emitters.Create("Glints", s, c + Vector3.up * 1.5f, glints);
        }

        static void Earth(Transform s, Vector3 c, ElementInfo info)
        {
            Vector3 toCentre = new Vector3(-c.x, 0f, -c.z).normalized;
            Vector3 t = Vector3.Cross(Vector3.up, toCentre);
            const float rad = 2.8f;
            // Natural arch: two stacked-boulder legs and a curved top.
            for (int k = 0; k <= 12; k++)
            {
                float a = Mathf.PI * k / 12f;
                Vector3 p = c + t * (Mathf.Cos(a) * rad) + Vector3.up * (1.2f + Mathf.Sin(a) * rad);
                float sz = 1.1f + 0.25f * (float)rng.NextDouble();
                var block = MagicBuild.Primitive(PrimitiveType.Cube, "Arch Stone", s, p, new Vector3(sz, sz * 0.9f, 1.3f), k % 2 == 0 ? peachRock : roseRock, true);
                block.transform.rotation = Quaternion.LookRotation(toCentre) * Quaternion.Euler(0f, 0f, Mathf.Rad2Deg * a + Rand(-8f, 8f));
            }
            for (int side = -1; side <= 1; side += 2)
                MagicBuild.Primitive(PrimitiveType.Cube, "Arch Leg", s, c + t * (side * rad) + Vector3.up * 0.4f, new Vector3(1.3f, 1.8f, 1.4f), peachRock, true);

            for (int k = 0; k < 7; k++)
            {
                Vector2 off = Dir((float)rng.NextDouble() * 360f) * (1.5f + (float)rng.NextDouble() * 2.5f);
                float sz = 0.7f + (float)rng.NextDouble() * 1.3f;
                var boulder = MagicBuild.Primitive(PrimitiveType.Sphere, "Floating Boulder", s,
                    new Vector3(c.x + off.x, c.y + 2f + (float)rng.NextDouble() * 4f, c.z + off.y) - toCentre * 2.5f,
                    new Vector3(sz * 1.2f, sz, sz * 1.1f), k % 2 == 0 ? peachRock : WorldKit.Rock);
                var b = boulder.AddComponent<Bobber>();
                b.Amplitude = 0.3f;
                b.Speed = 0.4f + (float)rng.NextDouble() * 0.4f;
                b.Spin = Rand(-15f, 15f);
            }
            WorldKit.Crystal(s, Ground(new Vector2(c.x, c.z) + Dir(100f) * 3.5f), info.GlowColor, 1.3f);
            WorldKit.Crystal(s, Ground(new Vector2(c.x, c.z) + Dir(250f) * 3.8f), info.GlowColor, 1f);

            var dust = Emitters.Default(ElementDatabase.Hex(0xE8C7A8), ElementDatabase.Hex(0xF5E2C8));
            dust.Radius = 3.5f; dust.Rate = 10f; dust.Gravity = 0.01f; dust.LifeMin = 3f; dust.LifeMax = 5f; dust.Additive = false;
            Emitters.Create("Dust", s, c + Vector3.up * 2f, dust);
        }

        static void Nature(Transform s, Vector3 c, ElementInfo info)
        {
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Great Trunk", s, c + Vector3.up * 5f, new Vector3(2.6f, 5f, 2.6f), darkWood, true);
            var upper = MagicBuild.Primitive(PrimitiveType.Cylinder, "Upper Trunk", s, c + Vector3.up * 10.5f, new Vector3(1.8f, 1.6f, 1.8f), darkWood);
            upper.transform.localRotation = Quaternion.Euler(6f, 0f, 4f);
            for (int k = 0; k < 6; k++)
            {
                Vector2 d = Dir(k * 60f + 15f);
                var root2 = MagicBuild.Primitive(PrimitiveType.Cylinder, "Root", s, c + new Vector3(d.x, 0f, d.y) * 1.7f + Vector3.up * 0.5f, new Vector3(0.7f, 1.3f, 0.7f), darkWood);
                root2.transform.rotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)) * Quaternion.Euler(60f, 0f, 0f);
            }

            Material[] canopy =
            {
                MagicMaterials.Lit(ElementDatabase.Hex(0xF6C6DA), 0.2f),
                MagicMaterials.Lit(ElementDatabase.Hex(0xCDEFD8), 0.2f),
                MagicMaterials.Lit(ElementDatabase.Hex(0xE2CCF2), 0.2f),
            };
            var vineMat = MagicMaterials.Alpha();
            for (int k = 0; k < 9; k++)
            {
                Vector2 off = k == 0 ? Vector2.zero : Dir(k * 45f + Rand(-10f, 10f)) * (3.2f + (float)rng.NextDouble() * 1.8f);
                float sz = 4.5f + (float)rng.NextDouble() * 2.5f;
                Vector3 p = new Vector3(c.x + off.x, c.y + 12f + Rand(-1f, 2.5f), c.z + off.y);
                MagicBuild.Primitive(PrimitiveType.Sphere, "Canopy", s, p, new Vector3(sz, sz * 0.75f, sz), canopy[k % canopy.Length]);

                if (k > 0)
                {
                    // Hanging vines from the canopy edge.
                    Vector3 top = p + new Vector3(off.x, 0f, off.y).normalized * sz * 0.35f + Vector3.down * sz * 0.25f;
                    float len = 3f + (float)rng.NextDouble() * 3f;
                    var vine = MagicBuild.Line("Vine", s, vineMat, 0.07f, ElementDatabase.Hex(0x5FAF7A), true);
                    var pts = new Vector3[10];
                    for (int v = 0; v < pts.Length; v++)
                    {
                        float tt = v / (float)(pts.Length - 1);
                        pts[v] = top + Vector3.down * len * tt + new Vector3(Mathf.Sin(tt * 6f + k), 0f, Mathf.Cos(tt * 5f + k)) * 0.15f * tt;
                    }
                    MagicBuild.SetPoints(vine, pts);
                }
            }

            for (int k = 0; k < 12; k++)
            {
                Vector2 off = Dir(k * 30f + Rand(-10f, 10f)) * (3.8f + (float)rng.NextDouble() * 2.5f);
                Mushroom(s, new Vector2(c.x, c.z) + off, 0.8f + (float)rng.NextDouble() * 1.2f);
            }

            var petals = Emitters.Default(ElementDatabase.Hex(0xF8C8DC), ElementDatabase.Hex(0xFFF0F6));
            petals.Shape = ParticleSystemShapeType.Box; petals.BoxSize = new Vector3(11f, 1f, 11f);
            petals.Rate = 14f; petals.LifeMin = 6f; petals.LifeMax = 9f; petals.Gravity = 0.03f; petals.SizeMin = 0.08f; petals.SizeMax = 0.15f;
            petals.Noise = 0.6f; petals.Additive = false;
            Emitters.Create("Falling Petals", s, c + Vector3.up * 11f, petals);
        }

        static void Water(Transform s, Vector3 c, ElementInfo info)
        {
            Vector3 centre = new Vector3(c.x, WaterLevel, c.z);
            var surface = MagicBuild.Disc("Pond Surface", s, 8f, new Color(0.42f, 0.72f, 0.95f, 0.78f), new Color(0.65f, 0.88f, 1f, 0.6f), MagicMaterials.Alpha(), 64);
            surface.transform.position = centre;
            surface.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var shimmer = MagicBuild.Disc("Pond Shimmer", s, 6f, new Color(0.6f, 0.9f, 1f, 0.25f), new Color(0.6f, 0.9f, 1f, 0f), MagicMaterials.Additive(), 48);
            shimmer.transform.position = centre + Vector3.up * 0.02f;
            shimmer.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            for (int k = 0; k < 8; k++)
            {
                Vector2 off = Dir((float)rng.NextDouble() * 360f) * (1.5f + (float)rng.NextDouble() * 3.5f);
                var pad = MagicBuild.Primitive(PrimitiveType.Cylinder, "Lily Pad", s, centre + new Vector3(off.x, 0.02f, off.y), new Vector3(0.9f, 0.015f, 0.9f) * (0.7f + (float)rng.NextDouble() * 0.6f), leafGreen);
                MagicBuild.NoShadows(pad);
                if (k % 3 == 0)
                    MagicBuild.Primitive(PrimitiveType.Sphere, "Lotus", s, centre + new Vector3(off.x, 0.12f, off.y), new Vector3(0.28f, 0.2f, 0.28f), MagicMaterials.Glow(ElementDatabase.Hex(0xF7A8CF), 1f));
            }

            // Waterfall from a floating rock on the outer side of the pond.
            Vector3 outward = new Vector3(c.x, 0f, c.z).normalized;
            Vector3 rockTop = centre + outward * 5.5f + Vector3.up * 10.5f;
            WorldKit.Island(s, "Waterfall Rock", rockTop, 2.6f);
            Vector3 lip = rockTop - outward * 2.4f;
            var fall = MagicBuild.Line("Waterfall", s, MagicMaterials.Alpha(), 1.5f, Color.white, true);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(ElementDatabase.Hex(0xE8F7FF), 0f), new GradientColorKey(ElementDatabase.Hex(0x9AD6FF), 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.55f, 1f) });
            fall.colorGradient = g;
            var pts = new Vector3[8];
            for (int k = 0; k < pts.Length; k++)
            {
                float tt = k / (float)(pts.Length - 1);
                pts[k] = Vector3.Lerp(lip, new Vector3(lip.x, WaterLevel, lip.z) - outward * 0.8f, tt) - outward * Mathf.Sin(tt * Mathf.PI * 0.5f) * 0.6f;
            }
            MagicBuild.SetPoints(fall, pts);
            var sparkle = MagicBuild.Line("Waterfall Sparkle", s, MagicMaterials.Additive(), 0.5f, new Color(0.8f, 0.95f, 1f, 0.35f), true);
            MagicBuild.SetPoints(sparkle, pts);

            var mist = Emitters.Default(new Color(1f, 1f, 1f, 0.6f), new Color(0.8f, 0.93f, 1f, 0.4f));
            mist.Radius = 0.9f; mist.Rate = 25f; mist.SizeMin = 0.4f; mist.SizeMax = 1f; mist.SpeedMin = 0.3f; mist.SpeedMax = 0.9f;
            mist.Additive = false; mist.LifeMin = 1f; mist.LifeMax = 2f;
            Emitters.Create("Waterfall Mist", s, pts[pts.Length - 1] + Vector3.up * 0.2f, mist);

            var droplets = Emitters.Default(ElementDatabase.Hex(0x9FDBFF), Color.white);
            droplets.Radius = 6f; droplets.Shape = ParticleSystemShapeType.Circle; droplets.Rate = 12f; droplets.Velocity = new Vector3(0f, 0.3f, 0f);
            droplets.SizeMin = 0.03f; droplets.SizeMax = 0.08f;
            Emitters.Create("Pond Glimmer", s, centre + Vector3.up * 0.1f, droplets);
        }

        static void Darkness(Transform s, Vector3 c, ElementInfo info)
        {
            var dark = MagicMaterials.Glow(ElementDatabase.Hex(0x4A2358), 0.7f);
            var darkLight = MagicMaterials.Glow(ElementDatabase.Hex(0x7B3F94), 1.1f);
            for (int k = 0; k < 16; k++)
            {
                Vector2 off = Dir((float)rng.NextDouble() * 360f) * (1.2f + (float)rng.NextDouble() * 3.8f);
                float h = 1.4f + (float)rng.NextDouble() * 3.5f;
                var shard = MagicBuild.Primitive(PrimitiveType.Cube, "Shadow Crystal", s, Ground(new Vector2(c.x, c.z) + off, h * 0.35f),
                    new Vector3(0.45f, h, 0.45f), k % 3 == 0 ? darkLight : dark, true);
                shard.transform.rotation = Quaternion.LookRotation(new Vector3(off.x, 0f, off.y)) * Quaternion.Euler(Rand(10f, 35f), 45f, 0f);
            }

            // Crescent-moon arch, like the darkness glyph, facing the centre.
            Vector3 toCentre = new Vector3(-c.x, 0f, -c.z).normalized;
            Vector3 t = Vector3.Cross(Vector3.up, toCentre);
            Vector3 archCentre = c - toCentre * 3.5f + Vector3.up * 3.6f;
            const float rad = 3.1f;
            for (int k = 0; k <= 16; k++)
            {
                float a = (130f + 280f * k / 16f) * Mathf.Deg2Rad;
                Vector3 p = archCentre + t * (Mathf.Sin(a) * rad) + Vector3.up * (Mathf.Cos(a) * rad);
                float thick = 0.35f + 0.5f * Mathf.Sin(k / 16f * Mathf.PI);
                var block = MagicBuild.Primitive(PrimitiveType.Cube, "Crescent", s, p, new Vector3(thick + 0.3f, 0.75f, 0.7f), darkLight, true);
                block.transform.rotation = Quaternion.LookRotation(toCentre) * Quaternion.Euler(0f, 0f, -a * Mathf.Rad2Deg);
            }
            MagicBuild.Primitive(PrimitiveType.Sphere, "Little Moon", s, archCentre + t * 2.1f, Vector3.one * 0.8f, MagicMaterials.Glow(ElementDatabase.Hex(0xE6DDF5), 1.8f));

            var fog = Emitters.Default(new Color(0.16f, 0.05f, 0.22f, 0.35f), new Color(0.32f, 0.12f, 0.42f, 0.25f));
            fog.Shape = ParticleSystemShapeType.Box; fog.BoxSize = new Vector3(11f, 1f, 11f); fog.Rate = 10f;
            fog.LifeMin = 5f; fog.LifeMax = 8f; fog.SpeedMin = 0.05f; fog.SpeedMax = 0.2f; fog.SizeMin = 1.5f; fog.SizeMax = 3f;
            fog.Additive = false; fog.Max = 120;
            Emitters.Create("Shadow Fog", s, c + Vector3.up * 0.6f, fog);
        }

        static void Air(Transform s, Vector3 c, ElementInfo info)
        {
            Vector3 toCentre = new Vector3(-c.x, 0f, -c.z).normalized;
            Vector3 t = Vector3.Cross(Vector3.up, toCentre);
            WorldKit.Island(s, "Sky Step 1", c + t * 2.5f + Vector3.up * 2.2f, 1.6f);
            WorldKit.Island(s, "Sky Step 2", c - toCentre * 2.5f + Vector3.up * 4.4f, 1.4f);
            WorldKit.Island(s, "Sky Step 3", c - t * 2.5f + Vector3.up * 6.6f, 1.3f);
            WorldKit.Crystal(s, c - t * 2.5f + Vector3.up * 6.6f, info.GlowColor, 0.9f);

            var spiral = new GameObject("Wind Spirals").transform;
            spiral.SetParent(s, false);
            spiral.position = c;
            spiral.gameObject.AddComponent<Spinner>().DegreesPerSecond = 50f;
            var add = MagicMaterials.Additive();
            for (int k = 0; k < 3; k++)
            {
                var helix = MagicBuild.Line("Wind " + k, spiral, add, 0.12f, new Color(0.92f, 0.96f, 1f, 0.5f));
                var pts = new Vector3[90];
                for (int v = 0; v < pts.Length; v++)
                {
                    float tt = v / (float)(pts.Length - 1);
                    float a = tt * Mathf.PI * 2f * 3f + k * Mathf.PI * 2f / 3f;
                    float rr = 2.2f + tt * 1.6f;
                    pts[v] = new Vector3(Mathf.Cos(a) * rr, tt * 9f, Mathf.Sin(a) * rr);
                }
                MagicBuild.SetPoints(helix, pts);
            }

            var wind = Emitters.Default(Color.white, ElementDatabase.Hex(0xDDEBFF));
            wind.Radius = 3.5f; wind.Rate = 20f; wind.Noise = 1f; wind.SpeedMin = 0.5f; wind.SpeedMax = 1.5f;
            wind.Velocity = new Vector3(0f, 0.6f, 0f); wind.SizeMin = 0.04f; wind.SizeMax = 0.1f;
            Emitters.Create("Wind Motes", s, c + Vector3.up * 3f, wind);
        }

        // ================================================================== scatter

        static void Scatter()
        {
            var decor = new GameObject("Decor").transform;
            decor.SetParent(root, false);

            Place(decor, 34, 14f, (p) => WorldKit.Tree(decor, Ground(p), 3f + (float)rng.NextDouble() * 3.5f, rng.Next()));
            Place(decor, 22, 12f, (p) =>
            {
                int n = 3 + rng.Next(3);
                for (int k = 0; k < n; k++) Mushroom(decor, p + Dir((float)rng.NextDouble() * 360f) * (float)rng.NextDouble() * 1.2f, 0.5f + (float)rng.NextDouble() * 0.9f);
            });
            Color[] flowers =
            {
                ElementDatabase.Hex(0xF7B9D3), ElementDatabase.Hex(0xFFE7A0), ElementDatabase.Hex(0xFBCDB5),
                ElementDatabase.Hex(0xD9C4F5), ElementDatabase.Hex(0xBFE3FA), ElementDatabase.Hex(0xFFFFFF),
            };
            Place(decor, 140, 9f, (p) =>
            {
                Color col = flowers[rng.Next(flowers.Length)];
                var tuft = MagicBuild.Primitive(PrimitiveType.Sphere, "Flowers", decor, Ground(p, 0.05f),
                    new Vector3(0.5f, 0.28f, 0.5f) * (0.6f + (float)rng.NextDouble() * 0.8f), MagicMaterials.LitShared(col, 0.2f));
                MagicBuild.NoShadows(tuft);
            });
            Place(decor, 10, 14f, (p) => Ruin(decor, p));
            Place(decor, 12, 14f, (p) =>
            {
                float sz = 1f + (float)rng.NextDouble() * 2f;
                var rock = MagicBuild.Primitive(PrimitiveType.Sphere, "Boulder", decor, Ground(p, sz * 0.15f), new Vector3(sz * 1.3f, sz * 0.8f, sz), WorldKit.Rock);
                rock.transform.rotation = Quaternion.Euler(Rand(-10f, 10f), (float)rng.NextDouble() * 360f, 0f);
                Solid(rock);
            });

            // Floating lanterns drifting above the meadow.
            var lanternMat = MagicMaterials.Glow(ElementDatabase.Hex(0xFFCFA3), 2f);
            var capMat = MagicMaterials.Lit(ElementDatabase.Hex(0xB98A74), 0.2f);
            Place(decor, 26, 10f, (p) =>
            {
                var l = new GameObject("Lantern").transform;
                l.SetParent(decor, false);
                l.position = Ground(p, 3f + (float)rng.NextDouble() * 5f);
                MagicBuild.Primitive(PrimitiveType.Cylinder, "Paper", l, Vector3.zero, new Vector3(0.32f, 0.22f, 0.32f), lanternMat);
                MagicBuild.Primitive(PrimitiveType.Cylinder, "Cap", l, Vector3.up * 0.24f, new Vector3(0.36f, 0.03f, 0.36f), capMat);
                MagicBuild.NoShadows(l.gameObject);
                var b = l.gameObject.AddComponent<Bobber>();
                b.Amplitude = 0.4f;
                b.Speed = 0.3f + (float)rng.NextDouble() * 0.4f;
            }, allowPaths: true);
        }

        static void Place(Transform parent, int count, float shrineClearance, System.Action<Vector2> spawn, bool allowPaths = false)
        {
            int placed = 0;
            for (int tries = 0; tries < count * 30 && placed < count; tries++)
            {
                Vector2 p = Dir((float)rng.NextDouble() * 360f) * Mathf.Lerp(11f, R - 4f, Mathf.Sqrt((float)rng.NextDouble()));
                if (!Free(p, shrineClearance, allowPaths)) continue;
                spawn(p);
                placed++;
            }
        }

        static bool Free(Vector2 p, float shrineClearance, bool allowPaths)
        {
            for (int i = 0; i < Shrines.Length; i++)
                if (Vector2.Distance(p, Shrines[i]) < shrineClearance) return false;
            if (!allowPaths)
            {
                float r = p.magnitude;
                for (int i = 0; i < ElementDatabase.Count; i++)
                {
                    Vector2 d = Dir(i * 45f);
                    float along = Vector2.Dot(p, d);
                    float lateral = Mathf.Abs(d.x * p.y - d.y * p.x);
                    if (along > 0f && along < ShrineDist && lateral < 2.6f) return false;
                }
                Vector2 b = Dir(BridgeAngle);
                if (r > 28f && Vector2.Dot(p, b) > 0f && Mathf.Abs(b.x * p.y - b.y * p.x) < 4f) return false;
            }
            return true;
        }

        // ================================================================== props

        static void Mushroom(Transform parent, Vector2 p, float size)
        {
            Color[] caps = { ElementDatabase.Hex(0x7FE3D4), ElementDatabase.Hex(0xF5A3D0), ElementDatabase.Hex(0xC9A8F5), ElementDatabase.Hex(0xFFD58A) };
            Color cap = caps[rng.Next(caps.Length)];
            var m = new GameObject("Glow Mushroom").transform;
            m.SetParent(parent, false);
            m.position = Ground(p);
            m.rotation = Quaternion.Euler(Rand(-8f, 8f), (float)rng.NextDouble() * 360f, Rand(-8f, 8f));
            MagicBuild.Primitive(PrimitiveType.Cylinder, "Stem", m, Vector3.up * 0.35f * size, new Vector3(0.18f, 0.35f, 0.18f) * size, stemMat);
            MagicBuild.Primitive(PrimitiveType.Sphere, "Cap", m, Vector3.up * 0.72f * size, new Vector3(0.85f, 0.38f, 0.85f) * size, MagicMaterials.GlowShared(cap, 1.3f));
            MagicBuild.NoShadows(m.gameObject);
        }

        static void Ruin(Transform parent, Vector2 p)
        {
            float h = 1.2f + (float)rng.NextDouble() * 2.6f;
            Vector3 g = Ground(p);
            var col = MagicBuild.Primitive(PrimitiveType.Cylinder, "Ruined Column", parent, g + Vector3.up * h * 0.5f, new Vector3(0.8f, h * 0.5f, 0.8f), cream, true);
            col.transform.rotation = Quaternion.Euler(Rand(-6f, 6f), (float)rng.NextDouble() * 360f, Rand(-6f, 6f));
            MagicBuild.Primitive(PrimitiveType.Cube, "Column Base", parent, g + Vector3.up * 0.15f, new Vector3(1.2f, 0.3f, 1.2f), cream, true);
            Vector2 off = Dir((float)rng.NextDouble() * 360f) * 1.8f;
            var fallen = MagicBuild.Primitive(PrimitiveType.Cylinder, "Fallen Drum", parent, Ground(p + off, 0.35f), new Vector3(0.75f, 0.45f, 0.75f), cream, true);
            fallen.transform.rotation = Quaternion.Euler(90f, (float)rng.NextDouble() * 360f, 0f);
        }

        static void BuildSatellites()
        {
            var sky = new GameObject("Sky Islands").transform;
            sky.SetParent(root, false);

            // Portal Isle, connected by a rope bridge.
            Vector2 bd = Dir(BridgeAngle);
            const float isleR = 9f, isleDist = 55f;
            var isle = WorldKit.Island(sky, "Portal Isle", new Vector3(bd.x * isleDist, 0f, bd.y * isleDist), isleR);
            isle.rotation = Quaternion.LookRotation(new Vector3(bd.x, 0f, bd.y)); // its -Z (portal front) faces the glade
            MagicPortal.Build(isle, new Vector3(0f, 3.4f, 1.5f));
            var title = MagicBuild.Text("Portal Title", isle, "Sanctum of All Magic Forces", 0.05f, MagicPalette.Plum);
            title.transform.localPosition = new Vector3(0f, 7.3f, 1.5f);
            for (int k = 0; k < 5; k++)
                WorldKit.Tree(isle, isle.TransformPoint(new Vector3(Mathf.Sin(k * 1.3f) * 6f, 0f, 3f + Mathf.Cos(k * 1.3f) * 3f)), 3f + k * 0.4f, 900 + k);
            BuildBridge(sky, Ground(bd * 34.5f), new Vector3(bd.x, 0f, bd.y) * (isleDist - isleR + 0.6f));

            // Waterfall island high in the south-east.
            Vector2 wd = Dir(140f);
            Vector3 wTop = new Vector3(wd.x * 62f, 10f, wd.y * 62f);
            var wIsle = WorldKit.Island(sky, "Waterfall Isle", wTop, 7f);
            WorldKit.Tree(wIsle, wTop + new Vector3(1.5f, 0f, 1f), 4.5f, 77);
            Vector3 lip = wTop - new Vector3(wd.x, 0f, wd.y) * 6.8f;
            var fall = MagicBuild.Line("Sky Waterfall", wIsle, MagicMaterials.Alpha(), 2f, new Color(0.85f, 0.95f, 1f, 0.7f), true);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(ElementDatabase.Hex(0xBFE6FF), 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            fall.colorGradient = g;
            MagicBuild.SetPoints(fall, new[] { lip, lip + Vector3.down * 12f + new Vector3(-wd.x, 0f, -wd.y) * 0.8f, lip + Vector3.down * 45f + new Vector3(-wd.x, 0f, -wd.y) * 1.5f });

            // Crystal island low in the west, and a small tree island high in the east.
            Vector2 cd = Dir(255f);
            var cIsle = WorldKit.Island(sky, "Crystal Isle", new Vector3(cd.x * 58f, -5f, cd.y * 58f), 6f);
            WorldKit.Crystal(cIsle, cIsle.position, ElementDatabase.Get(MagicElement.Darkness).GlowColor, 2.4f);
            WorldKit.Crystal(cIsle, cIsle.position + new Vector3(2.5f, 0f, 1f), ElementDatabase.Get(MagicElement.Light).GlowColor, 1.6f);

            Vector2 ed = Dir(80f);
            var tIsle = WorldKit.Island(sky, "Blossom Isle", new Vector3(ed.x * 60f, 15f, ed.y * 60f), 4.5f);
            WorldKit.Tree(tIsle, tIsle.position, 5f, 31);
        }

        static void BuildBridge(Transform parent, Vector3 from, Vector3 to)
        {
            var b = new GameObject("Rope Bridge").transform;
            b.SetParent(parent, false);
            Vector3 d = to - from;
            Vector3 flat = new Vector3(d.x, 0f, d.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, flat);
            float len = d.magnitude;
            int planks = Mathf.CeilToInt(len / 0.55f);
            for (int k = 0; k < planks; k++)
            {
                float t = (k + 0.5f) / planks;
                float sag = Mathf.Sin(t * Mathf.PI) * 0.35f;
                Vector3 p = Vector3.Lerp(from, to, t) + Vector3.down * (sag + 0.06f);
                var plank = MagicBuild.Primitive(PrimitiveType.Cube, "Plank", b, p, new Vector3(2.4f, 0.12f, 0.45f), WorldKit.Wood, true);
                plank.transform.rotation = Quaternion.LookRotation(d.normalized) * Quaternion.Euler(0f, 0f, Rand(-2f, 2f));
            }
            var ropeMat = MagicMaterials.Alpha();
            for (int s = -1; s <= 1; s += 2)
            {
                var rope = MagicBuild.Line("Rope", b, ropeMat, 0.05f, ElementDatabase.Hex(0x8A6A58), true);
                var pts = new Vector3[16];
                for (int k = 0; k < pts.Length; k++)
                {
                    float t = k / (float)(pts.Length - 1);
                    pts[k] = Vector3.Lerp(from, to, t) + side * s * 1.25f + Vector3.up * (1.05f - Mathf.Sin(t * Mathf.PI) * 0.45f);
                }
                MagicBuild.SetPoints(rope, pts);
                foreach (var end in new[] { from, to })
                    MagicBuild.Primitive(PrimitiveType.Cylinder, "Post", b, end + side * s * 1.25f + Vector3.up * 0.5f, new Vector3(0.15f, 0.6f, 0.15f), WorldKit.Wood, true);
            }
        }

        // ================================================================== helpers

        static Light AddLight(Transform parent, Vector3 pos, Color color, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>Gives a scaled sphere an accurate collider.</summary>
        static void Solid(GameObject go)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        }

        static float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
