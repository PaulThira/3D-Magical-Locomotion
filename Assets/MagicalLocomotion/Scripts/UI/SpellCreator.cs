using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MagicalLocomotion
{
    /// <summary>
    /// The Spell Creator: a full-view control panel (laid out like a character creator, in our own pastel
    /// style) that opens anywhere with Shift + Space (B + A on Quest) or the magic wheel's centre. The
    /// world behind it stops while it is open.
    ///
    ///   Top bar:   tabs ELEMENTS / PATH / LOOK / STATS.
    ///   Left:      the spell card (BASIC and ADVANCED element slots, name, moves) and the spell book.
    ///   Centre:    the sketch stage. PATH shows a small you on a map grid: the 3D line you draw there is
    ///              the path the special move flies you along. LOOK shows a big you on a podium: the lines
    ///              you draw around it glow around you while you cast.
    ///   Right:     the tab's tools: the element wheel, the sketch tools, or the movement components.
    ///   Bottom:    controls, Random, Close, Bind.
    ///
    /// Sketching works like a 3D sketching app: strokes are drawn on a plane facing you through the stage;
    /// turn the stage (right-drag / arrows, left stick) and move the plane nearer or farther (scroll, right
    /// stick) to draw in any direction. Tools: draw, erase, undo / redo, clear, mirror (LOOK), and three
    /// stroke profiles (round, flat, ribbon).
    ///
    /// Desktop: the mouse cursor is free while the panel is open. Quest: point with the right controller.
    /// </summary>
    public class SpellCreator : MonoBehaviour
    {
        const float DesktopDistance = 1.75f;
        const float XRDistance = 2.0f;
        const float LookViewScale = 0.62f;
        const float WheelRadius = 0.25f;
        const float WheelEmblem = 0.055f;
        const float HexRadius = 0.12f;
        const float MaxDepth = 0.45f;
        const int MaxStrokes = 80;
        const int MaxPoints = 400;

        static readonly Rect StageRect = new Rect(-0.8f, -0.68f, 1.4f, 1.36f);
        static readonly Vector3 StagePivot = new Vector3(-0.1f, -0.04f, -0.25f);
        static readonly Vector3 WheelCentre = new Vector3(1.09f, 0.16f, -0.02f);
        static readonly Vector2[] HexPos = { new Vector2(-1.38f, 0.36f), new Vector2(-1.02f, 0.36f) };
        static readonly Vector2 DefaultPathOrbit = new Vector2(0f, -60f);   // (yaw, pitch): a map seen from above
        static readonly Vector2 DefaultLookOrbit = new Vector2(180f, -10f); // facing you

        enum Tab { Elements, Path, Look, Stats }
        enum Tool { Draw, Erase }

        public bool IsOpen { get; private set; }

        /// <summary>Raised after a spell was bound.</summary>
        public event Action<CustomSpell> Bound;

        MagicLocomotion player;
        Transform root, stage, pathView, lookView, planeMarker, brushTip, cursorDot;
        GameObject elementsGroup, sketchGroup, statsGroup, mirrorMarker;
        Material alpha, additive;

        readonly MagicElement?[] slots = new MagicElement?[2];
        int activeSlot;
        Tab tab;
        Tool tool;
        int profile;
        bool mirror = true;
        float depth;
        Vector2 pathOrbit = DefaultPathOrbit, lookOrbit = DefaultLookOrbit;

        SpellSketch sketch = new SpellSketch();
        readonly List<string> undo = new List<string>(), redo = new List<string>();
        readonly List<GameObject> strokeLines = new List<GameObject>();
        SketchStroke liveStroke, liveMirror;
        LineRenderer liveLine, liveMirrorLine;
        Vector3 liveOffset;

        // Pointer.
        bool pointerValid;
        Vector2 pointer;
        Ray pointerRay;
        bool primaryPrev;
        int openFrame = -1;
        bool brushInStage;
        Vector3 brushWorld;

        // Widgets.
        class Widget
        {
            public Vector2 Pos, Size;
            public GameObject Go;
            public Mesh Mesh;
            public TextMesh Label;
            public Color Base;
            public Func<bool> Visible, On;
            public Action Click;
            public float Hover;
            public bool Contains(Vector2 p) => Mathf.Abs(p.x - Pos.x) <= Size.x * 0.5f && Mathf.Abs(p.y - Pos.y) <= Size.y * 0.5f;
        }
        readonly List<Widget> widgets = new List<Widget>();
        readonly Widget[] bookRows = new Widget[SpellBook.Capacity];
        Widget hoveredWidget, bindButton;

        // Element wheel and slots.
        Transform[] wheelDiscs;
        GameObject[] wheelHalos;
        float[] hoverAmount;
        int hoveredElement = -1;
        GameObject[] hexFills;
        LineRenderer[] hexOutlines;
        Transform[] hexContent;
        TextMesh[] hexLabels;

        TextMesh spellName, recipe, moves, stageTitle, pickTitle, hoverName, hoverHint, sketchTitle, sketchHelp,
            statsBody, howBody, hint, status, depthLabel;
        float statusTimer;

        static SpellCreator instance;

        public static SpellCreator Get()
        {
            if (instance != null) return instance;
            var go = new GameObject("Spell Creator");
            instance = go.AddComponent<SpellCreator>();
            instance.Build();
            instance.root.gameObject.SetActive(false);
            return instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        // ================================================================== build

        void Build()
        {
            root = new GameObject("Panel").transform;
            root.SetParent(transform, false);
            alpha = MagicMaterials.Alpha();
            additive = MagicMaterials.Additive();
            Color ink = MagicPalette.Plum;
            Color soft = new Color(0.35f, 0.27f, 0.42f);
            Color barColor = Color.Lerp(MagicPalette.Plum, MagicPalette.Lavender, 0.5f);

            // Backdrop: the panel fills the view, the world stays behind it.
            Card("Backdrop", Vector2.zero, new Vector2(9f, 6f), 0f, Color.Lerp(MagicPalette.SkyBlue, MagicPalette.Lavender, 0.55f), 0.6f);
            var glow = MagicBuild.Disc("Stage Glow", root, 0.8f, new Color(1f, 1f, 1f, 0.55f), new Color(1f, 1f, 1f, 0f), alpha, 64, 0.3f);
            glow.transform.localPosition = new Vector3(StagePivot.x, StagePivot.y, 0.3f);

            // Top bar with the tabs.
            Card("Top Bar", new Vector2(0f, 0.79f), new Vector2(3.14f, 0.18f), 0.06f, barColor, 0f);
            Text("Title", new Vector2(-1.22f, 0.79f), "SPELL CREATOR", 0.016f, Color.white).fontStyle = FontStyle.Bold;
            string[] tabNames = { "ELEMENTS", "PATH", "LOOK", "STATS" };
            for (int i = 0; i < 4; i++)
            {
                var t = (Tab)i;
                Btn(tabNames[i], new Vector2(-0.36f + i * 0.44f, 0.79f), new Vector2(0.4f, 0.11f), MagicPalette.Lavender,
                    () => SetTab(t), null, () => tab == t, 0.0075f);
            }

            // Left: the spell card and the spell book.
            Card("Spell Card", new Vector2(-1.2f, -0.03f), new Vector2(0.74f, 1.3f), 0.06f, Color.Lerp(MagicPalette.Lavender, MagicPalette.SkyBlue, 0.35f), 0f);
            Text("Card Title", new Vector2(-1.2f, 0.56f), "YOUR SPELL", 0.0085f, ink).fontStyle = FontStyle.Bold;
            hexFills = new GameObject[2];
            hexOutlines = new LineRenderer[2];
            hexContent = new Transform[2];
            hexLabels = new TextMesh[2];
            for (int i = 0; i < 2; i++)
            {
                var h = new GameObject(i == 0 ? "Hex Basic" : "Hex Advanced").transform;
                h.SetParent(root, false);
                h.localPosition = new Vector3(HexPos[i].x, HexPos[i].y, -0.02f);
                hexFills[i] = MagicBuild.Disc("Fill", h, HexRadius, Color.white, Color.white, alpha, 6, 0f);
                hexOutlines[i] = MagicBuild.Line("Outline", h, alpha, 0.012f, MagicPalette.Silver, false, true);
                MagicBuild.SetPoints(hexOutlines[i], MagicBuild.Circle(HexRadius * 1.05f, 6, -0.003f));
                hexContent[i] = new GameObject("Content").transform;
                hexContent[i].SetParent(h, false);
                hexContent[i].localPosition = new Vector3(0f, 0f, -0.006f);
                hexLabels[i] = Text("Hex Label", HexPos[i] + new Vector2(0f, -0.18f), "", 0.0055f, ink);
            }
            Text("Plus", (HexPos[0] + HexPos[1]) * 0.5f, "+", 0.016f, ink);
            spellName = Text("Spell Name", new Vector2(-1.2f, 0.07f), "", 0.0125f, ink);
            spellName.fontStyle = FontStyle.Bold;
            recipe = Text("Recipe", new Vector2(-1.2f, 0.0f), "", 0.0062f, soft);
            moves = Text("Moves", new Vector2(-1.2f, -0.06f), "", 0.0046f, soft);
            Text("Book Title", new Vector2(-1.2f, -0.15f), "SPELL BOOK", 0.0072f, ink).fontStyle = FontStyle.Bold;
            for (int i = 0; i < SpellBook.Capacity; i++)
            {
                int index = i;
                bookRows[i] = Btn("", new Vector2(-1.2f, -0.215f - i * 0.057f), new Vector2(0.66f, 0.05f), MagicPalette.Mist,
                    () => LoadSpell(index), () => SpellBook.Get(index) != null, null, 0.0052f);
            }

            // Right: one card, three contents.
            Card("Tool Card", new Vector2(1.09f, -0.03f), new Vector2(0.94f, 1.3f), 0.06f, MagicPalette.Cream, 0f);

            elementsGroup = Group("Elements");
            pickTitle = Text("Pick Title", new Vector2(1.09f, 0.56f), "", 0.0075f, ink, elementsGroup.transform);
            pickTitle.fontStyle = FontStyle.Bold;
            var ring = MagicBuild.Line("Wheel Ring", elementsGroup.transform, alpha, 0.008f, MagicPalette.Silver, false, true);
            MagicBuild.SetPoints(ring, MagicBuild.Circle(WheelRadius, 96, -0.016f));
            ring.transform.localPosition = new Vector3(WheelCentre.x, WheelCentre.y, 0f);
            wheelDiscs = new Transform[ElementDatabase.Count];
            wheelHalos = new GameObject[ElementDatabase.Count];
            hoverAmount = new float[ElementDatabase.Count];
            for (int i = 0; i < ElementDatabase.Count; i++)
            {
                var info = ElementDatabase.Get(i);
                var d = new GameObject(info.DisplayName).transform;
                d.SetParent(elementsGroup.transform, false);
                d.localPosition = WheelCentre + DirFor(i) * WheelRadius;
                wheelHalos[i] = MagicBuild.Disc("Halo", d, WheelEmblem * 1.8f, Color.clear, Color.clear, additive, 32, 0.004f);
                ElementEmblem.Build(d, info, WheelEmblem, 0.01f, alpha, 0.5f);
                wheelDiscs[i] = d;
            }
            hoverName = Text("Hover Name", new Vector2(WheelCentre.x, WheelCentre.y + 0.01f), "", 0.0085f, ink, elementsGroup.transform);
            hoverHint = Text("Hover Hint", new Vector2(1.09f, -0.24f), "", 0.0052f, soft, elementsGroup.transform);
            Text("Pick Help", new Vector2(1.09f, -0.5f), "Click an element to put it in the\nselected slot. Click a slot to select it.\n\nThen draw its PATH and LOOK.", 0.005f, soft, elementsGroup.transform);

            sketchGroup = Group("Sketch");
            sketchTitle = Text("Sketch Title", new Vector2(1.09f, 0.56f), "", 0.0075f, ink, sketchGroup.transform);
            sketchTitle.fontStyle = FontStyle.Bold;
            Func<bool> sketching = () => tab == Tab.Path || tab == Tab.Look;
            Btn("Draw", new Vector2(0.86f, 0.43f), new Vector2(0.42f, 0.1f), MagicPalette.Mint, () => tool = Tool.Draw, sketching, () => tool == Tool.Draw);
            Btn("Erase", new Vector2(1.32f, 0.43f), new Vector2(0.42f, 0.1f), MagicPalette.Pink, () => tool = Tool.Erase, sketching, () => tool == Tool.Erase);
            Btn("Undo", new Vector2(0.86f, 0.3f), new Vector2(0.42f, 0.1f), MagicPalette.SkyBlue, Undo, sketching);
            Btn("Redo", new Vector2(1.32f, 0.3f), new Vector2(0.42f, 0.1f), MagicPalette.SkyBlue, Redo, sketching);
            Btn("Clear", new Vector2(0.86f, 0.17f), new Vector2(0.42f, 0.1f), MagicPalette.Peach, ClearLayer, sketching);
            Btn("Reset view", new Vector2(1.32f, 0.17f), new Vector2(0.42f, 0.1f), MagicPalette.Butter, ResetView, sketching);
            Btn("Mirror", new Vector2(1.09f, 0.04f), new Vector2(0.88f, 0.1f), MagicPalette.Lavender, () => mirror = !mirror,
                () => tab == Tab.Look, () => mirror);
            Text("Profile Title", new Vector2(1.09f, -0.07f), "STROKE", 0.0062f, ink, sketchGroup.transform).fontStyle = FontStyle.Bold;
            for (int i = 0; i < 3; i++)
            {
                int p = i;
                Btn(SpellSketch.ProfileNames[i], new Vector2(0.79f + i * 0.3f, -0.15f), new Vector2(0.28f, 0.09f), MagicPalette.Mist,
                    () => profile = p, sketching, () => profile == p, 0.006f);
            }
            sketchHelp = Text("Sketch Help", new Vector2(0.68f, -0.24f), "", 0.0048f, soft, sketchGroup.transform, TextAnchor.UpperLeft);
            sketchHelp.alignment = TextAlignment.Left;

            statsGroup = Group("Stats");
            Text("Stats Title", new Vector2(1.09f, 0.56f), "MOVEMENT COMPONENTS", 0.0075f, ink, statsGroup.transform).fontStyle = FontStyle.Bold;
            statsBody = Text("Stats", new Vector2(0.68f, 0.49f), "", 0.0058f, ink, statsGroup.transform, TextAnchor.UpperLeft);
            statsBody.alignment = TextAlignment.Left;
            howBody = Text("How", new Vector2(0.68f, -0.08f), "", 0.0042f, soft, statsGroup.transform, TextAnchor.UpperLeft);
            howBody.alignment = TextAlignment.Left;

            // Centre: the sketch stage.
            stageTitle = Text("Stage Title", new Vector2(StagePivot.x, 0.6f), "", 0.0062f, ink);
            depthLabel = Text("Depth", new Vector2(StagePivot.x, -0.63f), "", 0.0045f, soft);
            status = Text("Status", new Vector2(StagePivot.x, -0.55f), "", 0.0062f, ink);
            BuildStage();

            // Bottom bar.
            Card("Bottom Bar", new Vector2(0f, -0.79f), new Vector2(3.14f, 0.14f), 0.05f, new Color(1f, 1f, 1f, 0.7f), 0f);
            hint = Text("Hint", new Vector2(-1.52f, -0.79f), "", 0.0045f, soft, null, TextAnchor.MiddleLeft);
            hint.alignment = TextAlignment.Left;
            Btn("Random", new Vector2(0.66f, -0.79f), new Vector2(0.3f, 0.095f), MagicPalette.SkyBlue, Randomize);
            Btn("Close", new Vector2(1.0f, -0.79f), new Vector2(0.3f, 0.095f), MagicPalette.Pink, Close);
            bindButton = Btn("BIND SPELL", new Vector2(1.38f, -0.79f), new Vector2(0.38f, 0.11f), MagicPalette.Mint, Bind, null, null, 0.0075f);

            cursorDot = MagicBuild.Disc("Cursor", root, 0.012f, Color.white, new Color(1f, 0.9f, 0.6f, 0.6f), alpha, 20, 0f).transform;
        }

        void BuildStage()
        {
            stage = new GameObject("Stage").transform;
            stage.SetParent(root, false);
            stage.localPosition = StagePivot;

            // PATH view: you, small, on a map grid (1.2 wide = 36 m, a square = 9 m).
            pathView = new GameObject("Path View").transform;
            pathView.SetParent(stage, false);
            var grid = new Color(MagicPalette.Plum.r, MagicPalette.Plum.g, MagicPalette.Plum.b, 0.25f);
            for (int i = 0; i <= 4; i++)
            {
                float v = -0.6f + i * 0.3f;
                MagicBuild.SetPoints(MagicBuild.Line("Grid X", pathView, alpha, 0.003f, grid), new[] { new Vector3(-0.6f, 0f, v), new Vector3(0.6f, 0f, v) });
                MagicBuild.SetPoints(MagicBuild.Line("Grid Z", pathView, alpha, 0.003f, grid), new[] { new Vector3(v, 0f, -0.6f), new Vector3(v, 0f, 0.6f) });
            }
            var token = MagicBuild.Primitive(PrimitiveType.Capsule, "You", pathView, new Vector3(0f, 0.03f, 0f), new Vector3(0.035f, 0.03f, 0.035f), MagicMaterials.Lit(MagicPalette.Gold), false);
            MagicBuild.NoShadows(token);
            MagicBuild.SetPoints(MagicBuild.Line("Facing", pathView, alpha, 0.008f, MagicPalette.Gold), new[] { new Vector3(0f, 0.005f, 0.03f), new Vector3(0f, 0.005f, 0.16f) });
            MagicBuild.SetPoints(MagicBuild.Line("Arrow L", pathView, alpha, 0.008f, MagicPalette.Gold), new[] { new Vector3(-0.03f, 0.005f, 0.13f), new Vector3(0f, 0.005f, 0.16f) });
            MagicBuild.SetPoints(MagicBuild.Line("Arrow R", pathView, alpha, 0.008f, MagicPalette.Gold), new[] { new Vector3(0.03f, 0.005f, 0.13f), new Vector3(0f, 0.005f, 0.16f) });

            // LOOK view: you, big, on a podium (1 = your height).
            lookView = new GameObject("Look View").transform;
            lookView.SetParent(stage, false);
            lookView.localScale = Vector3.one * LookViewScale;
            var figureMat = MagicMaterials.Lit(MagicPalette.Mist);
            Part(PrimitiveType.Cylinder, "Podium", new Vector3(0f, -0.02f, 0f), new Vector3(0.9f, 0.02f, 0.9f), MagicMaterials.Lit(MagicPalette.Cream));
            Part(PrimitiveType.Capsule, "Body", new Vector3(0f, 0.42f, 0f), new Vector3(0.26f, 0.3f, 0.2f), figureMat);
            Part(PrimitiveType.Sphere, "Head", new Vector3(0f, 0.84f, 0f), Vector3.one * 0.2f, figureMat);
            Part(PrimitiveType.Sphere, "Facing", new Vector3(0f, 0.84f, 0.1f), Vector3.one * 0.05f, MagicMaterials.Lit(MagicPalette.Gold));
            var m = MagicBuild.Line("Mirror Plane", lookView, alpha, 0.004f, new Color(1f, 0.85f, 0.5f, 0.5f), false, true);
            MagicBuild.SetPoints(m, new[] { new Vector3(0f, 0f, -0.55f), new Vector3(0f, 1.15f, -0.55f), new Vector3(0f, 1.15f, 0.55f), new Vector3(0f, 0f, 0.55f) });
            mirrorMarker = m.gameObject;

            // The drawing plane (faces you, through the stage) and the brush tip on it.
            planeMarker = new GameObject("Draw Plane").transform;
            planeMarker.SetParent(root, false);
            var frame = MagicBuild.Line("Frame", planeMarker, alpha, 0.004f, new Color(1f, 1f, 1f, 0.6f), false, true);
            MagicBuild.SetPoints(frame, new[] { new Vector3(-0.6f, -0.6f), new Vector3(-0.6f, 0.6f), new Vector3(0.6f, 0.6f), new Vector3(0.6f, -0.6f) });
            brushTip = MagicBuild.Disc("Brush", root, 0.014f, Color.white, new Color(1f, 1f, 1f, 0.2f), alpha, 20, 0f).transform;
        }

        void Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = MagicBuild.Primitive(type, name, lookView, pos, scale, mat, false);
            MagicBuild.NoShadows(go);
        }

        GameObject Group(string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            return g;
        }

        GameObject Card(string name, Vector2 centre, Vector2 size, float radius, Color color, float z, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : root, false);
            go.transform.localPosition = new Vector3(centre.x, centre.y, z);
            go.AddComponent<MeshFilter>().sharedMesh = RoundRect(size.x, size.y, radius, color);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = alpha;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>A flat rounded rectangle facing -Z (the viewer), one vertex colour.</summary>
        static Mesh RoundRect(float w, float h, float r, Color c, int seg = 6)
        {
            r = Mathf.Clamp(r, 0.0001f, Mathf.Min(w, h) * 0.5f);
            var verts = new List<Vector3> { Vector3.zero };
            Vector2[] centres = { new Vector2(w / 2 - r, h / 2 - r), new Vector2(w / 2 - r, -h / 2 + r), new Vector2(-w / 2 + r, -h / 2 + r), new Vector2(-w / 2 + r, h / 2 - r) };
            for (int k = 0; k < 4; k++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (k * 90f + 90f * i / seg) * Mathf.Deg2Rad;
                    verts.Add(new Vector3(centres[k].x + Mathf.Sin(a) * r, centres[k].y + Mathf.Cos(a) * r, 0f));
                }
            int n = verts.Count - 1;
            var tris = new int[n * 3];
            for (int i = 0; i < n; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = (i + 1) % n + 1;
            }
            var cols = new Color[verts.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = c;
            var mesh = new Mesh { name = "Round Rect" };
            mesh.SetVertices(verts);
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Paint(Mesh mesh, Color c)
        {
            var cols = mesh.colors;
            for (int i = 0; i < cols.Length; i++) cols[i] = c;
            mesh.colors = cols;
        }

        TextMesh Text(string name, Vector2 pos, string text, float size, Color color, Transform parent = null, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var t = MagicBuild.Text(name, parent != null ? parent : root, text, size, color, anchor);
            t.transform.localPosition = new Vector3(pos.x, pos.y, -0.025f);
            return t;
        }

        Widget Btn(string label, Vector2 pos, Vector2 size, Color color, Action click, Func<bool> visible = null, Func<bool> on = null, float textSize = 0.0068f)
        {
            var go = Card(label + " Button", pos, size, Mathf.Min(size.x, size.y) * 0.5f, color, -0.012f);
            var t = MagicBuild.Text("Label", go.transform, label, textSize, MagicPalette.Plum);
            t.transform.localPosition = new Vector3(0f, 0f, -0.006f);
            var w = new Widget
            {
                Pos = pos, Size = size, Go = go, Mesh = go.GetComponent<MeshFilter>().sharedMesh, Label = t,
                Base = color, Visible = visible, On = on, Click = click,
            };
            widgets.Add(w);
            return w;
        }

        /// <summary>Clockwise from the top, like the magic wheel.</summary>
        static Vector3 DirFor(int i)
        {
            float a = i * 45f * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
        }

        // ================================================================== open / close

        /// <summary>Opens the panel in front of <paramref name="who"/>. False if they cannot stop right now (e.g. inside a wall as a shadow).</summary>
        public bool Open(MagicLocomotion who)
        {
            if (IsOpen) return true;
            if (!who.CanFreeze) return false;
            player = who;
            IsOpen = true;
            openFrame = Time.frameCount;
            player.SetFrozen(true);

            var spell = player.ActiveSpell;
            slots[0] = spell != null ? spell.A : (MagicElement?)null;
            slots[1] = spell != null ? spell.B : (MagicElement?)null;
            activeSlot = slots[0] == null ? 0 : 1;
            sketch = spell?.Sketch?.Clone() ?? new SpellSketch();
            undo.Clear();
            redo.Clear();
            depth = 0f;
            hoveredElement = -1;
            SetTab(Tab.Elements);

            bool xr = player.Input.XRActive;
            if (!xr)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            Transform head = player.Rig.Head;
            Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            float dist = xr ? XRDistance : DesktopDistance;
            transform.SetPositionAndRotation(head.position + fwd * dist + Vector3.down * 0.03f, Quaternion.LookRotation(fwd));
            root.gameObject.SetActive(true);
            root.localScale = Vector3.one * 0.01f;
            RebuildLines();
            RefreshAll();
            player.Input.Haptic(true, 0.4f, 0.08f);
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            CancelStroke();
            IsOpen = false;
            root.gameObject.SetActive(false);
            if (!player.Input.XRActive)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            player.SetFrozen(false);
        }

        void SetTab(Tab t)
        {
            CancelStroke();
            tab = t;
            elementsGroup.SetActive(t == Tab.Elements);
            sketchGroup.SetActive(t == Tab.Path || t == Tab.Look);
            statsGroup.SetActive(t == Tab.Stats);
            pathView.gameObject.SetActive(t == Tab.Path);
            lookView.gameObject.SetActive(t != Tab.Path);
            if (player != null) player.Input.Haptic(true, 0.25f, 0.04f);
            RefreshAll();
        }

        // ================================================================== update

        void Update()
        {
            if (!IsOpen) return;
            float dt = Time.deltaTime;
            var input = player.Input;
            root.localScale = Vector3.one * Mathf.MoveTowards(root.localScale.x, 1f, dt * 6f);
            bool primary = Primary();
            if (Time.frameCount == openFrame) { primaryPrev = primary; return; }
            bool pressed = primary && !primaryPrev;
            primaryPrev = primary;

            if (input.BackPressed) { Close(); return; }
            if (input.JumpPressed) { Bind(); return; }
            if (input.Cycle != 0) SetTab((Tab)(((int)tab + (input.Cycle > 0 ? 1 : 3)) % 4));
            if (DesktopKeys()) return; // X closed the panel

            UpdateOrbitAndDepth(dt);
            UpdatePointer();

            // What the pointer is over.
            Widget over = null;
            if (pointerValid)
                foreach (var w in widgets)
                    if (w.Go.activeSelf && w.Contains(pointer)) { over = w; break; }
            if (over != hoveredWidget && over != null) input.Haptic(true, 0.12f, 0.02f);
            hoveredWidget = over;

            int el = -1;
            if (tab == Tab.Elements && pointerValid && over == null)
                for (int i = 0; i < wheelDiscs.Length; i++)
                    if (((Vector2)(WheelCentre + DirFor(i) * WheelRadius) - pointer).magnitude < WheelEmblem * 1.5f) { el = i; break; }
            if (el != hoveredElement)
            {
                hoveredElement = el;
                if (el >= 0) input.Haptic(true, 0.2f, 0.03f);
                RefreshHover();
            }

            if (pressed && liveStroke == null)
            {
                int hex = HexUnderPointer();
                if (over != null) over.Click?.Invoke();
                else if (hex >= 0) { activeSlot = hex; if (tab != Tab.Elements) SetTab(Tab.Elements); RefreshAll(); }
                else if (hoveredElement >= 0) Pick((MagicElement)hoveredElement);
                else if ((tab == Tab.Path || tab == Tab.Look) && brushInStage)
                {
                    if (tool == Tool.Draw) BeginStroke();
                    else EraseAt();
                }
            }
            if (liveStroke != null)
            {
                if (primary) ContinueStroke();
                else FinishStroke();
            }

            Animate(dt);
        }

        bool Primary()
        {
            var input = player.Input;
            if (input.XRActive) return input.CastHeld;
            return Mouse.current != null && Mouse.current.leftButton.isPressed;
        }

        /// <summary>Desktop shortcuts. True if X closed the panel.</summary>
        bool DesktopKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || player.Input.XRActive) return false;
            if (kb.xKey.wasPressedThisFrame) { Close(); return true; } // X: leave the creator from any tab, even mid-stroke
            if (kb.zKey.wasPressedThisFrame) Undo();
            if (kb.yKey.wasPressedThisFrame) Redo();
            if (kb.mKey.wasPressedThisFrame) mirror = !mirror;
            if (kb.deleteKey.wasPressedThisFrame) ClearLayer();
            if (kb.digit1Key.wasPressedThisFrame) SetTab(Tab.Elements);
            if (kb.digit2Key.wasPressedThisFrame) SetTab(Tab.Path);
            if (kb.digit3Key.wasPressedThisFrame) SetTab(Tab.Look);
            if (kb.digit4Key.wasPressedThisFrame) SetTab(Tab.Stats);
            return false;
        }

        /// <summary>Turn the stage (right-drag / arrows, left stick) and move the drawing plane (scroll, right stick).</summary>
        void UpdateOrbitAndDepth(float dt)
        {
            var input = player.Input;
            Vector2 turn = Vector2.zero;
            float push = 0f;
            if (input.XRActive)
            {
                turn = input.UiPointer * 110f * dt;
                push = input.RawRightStick.y * 0.5f * dt;
            }
            else
            {
                var mouse = Mouse.current;
                var kb = Keyboard.current;
                if (mouse != null)
                {
                    if (mouse.rightButton.isPressed) turn += mouse.delta.ReadValue() * 0.3f;
                    push = mouse.scroll.ReadValue().y / 120f * 0.04f;
                }
                if (kb != null)
                {
                    float x = (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f);
                    float y = (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
                    turn += new Vector2(x, y) * 90f * dt;
                }
            }
            if (tab == Tab.Path) pathOrbit = Orbit(pathOrbit, turn);
            else lookOrbit = Orbit(lookOrbit, turn);
            depth = Mathf.Clamp(depth + push, -MaxDepth, MaxDepth);

            Vector2 o = tab == Tab.Path ? pathOrbit : lookOrbit;
            stage.localRotation = Quaternion.AngleAxis(o.y, Vector3.right) * Quaternion.AngleAxis(o.x, Vector3.up);
            lookView.localPosition = new Vector3(0f, -0.5f * LookViewScale, 0f);
        }

        static Vector2 Orbit(Vector2 o, Vector2 turn) => new Vector2(o.x - turn.x, Mathf.Clamp(o.y + turn.y, -89f, 45f));

        void UpdatePointer()
        {
            var input = player.Input;
            Ray ray;
            if (input.XRActive) ray = new Ray(player.Rig.RightAim.position, player.Rig.RightAim.forward);
            else if (Mouse.current != null && player.Rig.Camera != null) ray = player.Rig.Camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            else { pointerValid = false; brushInStage = false; return; }
            pointerRay = ray;

            Vector3 o = root.InverseTransformPoint(ray.origin);
            Vector3 d = root.InverseTransformVector(ray.direction);
            pointerValid = HitZ(o, d, 0f, out Vector3 onPanel);
            pointer = new Vector2(onPanel.x, onPanel.y);

            // The drawing plane: through the stage, facing you, nearer or farther by the depth.
            float planeZ = StagePivot.z - depth;
            brushInStage = (tab == Tab.Path || tab == Tab.Look) && HitZ(o, d, planeZ, out Vector3 onPlane)
                && StageRect.Contains(new Vector2(onPlane.x, onPlane.y)) && hoveredWidget == null;
            if (brushInStage)
            {
                HitZ(o, d, planeZ, out Vector3 p);
                brushWorld = root.TransformPoint(p);
                brushTip.localPosition = p + Vector3.back * 0.002f;
            }
        }

        static bool HitZ(Vector3 o, Vector3 d, float z, out Vector3 hit)
        {
            hit = default;
            if (Mathf.Abs(d.z) < 1e-5f) return false;
            float t = (z - o.z) / d.z;
            if (t < 0f) return false;
            hit = o + d * t;
            return true;
        }

        int HexUnderPointer()
        {
            if (!pointerValid) return -1;
            for (int i = 0; i < 2; i++)
                if ((HexPos[i] - pointer).magnitude < HexRadius) return i;
            return -1;
        }

        // ================================================================== elements

        void Pick(MagicElement e)
        {
            int other = 1 - activeSlot;
            if (slots[other] == e) slots[other] = slots[activeSlot]; // picking the other slot's element swaps them
            slots[activeSlot] = e;
            player.Fx.Burst(wheelDiscs[(int)e].position, ElementDatabase.Get(e), 30, 1.2f, size: 0.03f);
            player.Input.Haptic(true, 0.45f, 0.06f);
            if (slots[other] == null) activeSlot = other;
            RebuildLines(); // stroke colours follow the elements
            RefreshAll();
        }

        void Randomize()
        {
            int a = UnityEngine.Random.Range(0, ElementDatabase.Count);
            int b = (a + UnityEngine.Random.Range(1, ElementDatabase.Count)) % ElementDatabase.Count;
            slots[0] = (MagicElement)a;
            slots[1] = (MagicElement)b;
            activeSlot = 0;
            player.Input.Haptic(true, 0.35f, 0.05f);
            RebuildLines();
            RefreshAll();
        }

        void LoadSpell(int index)
        {
            var spell = SpellBook.Get(index);
            if (spell == null) return;
            slots[0] = spell.A;
            slots[1] = spell.B;
            activeSlot = 1;
            sketch = spell.Sketch?.Clone() ?? new SpellSketch();
            undo.Clear();
            redo.Clear();
            player.Input.Haptic(true, 0.35f, 0.05f);
            ShowStatus("Loaded " + spell.Name);
            RebuildLines();
            RefreshAll();
        }

        void Bind()
        {
            if (slots[0] == null || slots[1] == null)
            {
                ShowStatus("Pick two elements first");
                if (tab != Tab.Elements) SetTab(Tab.Elements);
                player.Input.Haptic(true, 0.6f, 0.12f);
                return;
            }
            CancelStroke();
            SketchStore.Set(slots[0].Value, slots[1].Value, sketch);
            var spell = SpellBook.Add(new CustomSpell(slots[0].Value, slots[1].Value));
            Vector3 at = stage.position;
            Close();
            player.EquipSpell(spell);
            var info = spell.BuildInfo();
            player.Fx.Burst(at, info, 160, 4f, ring: true, size: 0.1f);
            player.Fx.Flash(spell.GlowColor, 0.6f);
            player.Input.Haptic(true, 0.9f, 0.3f);
            player.Input.Haptic(false, 0.9f, 0.3f);
            Bound?.Invoke(spell);
        }

        void ShowStatus(string text)
        {
            status.text = text;
            statusTimer = 2.5f;
        }

        // ================================================================== sketching

        Transform ActiveView => tab == Tab.Path ? pathView : lookView;
        bool ActiveIsPath => tab == Tab.Path;

        void BeginStroke()
        {
            if (sketch.Strokes.Count >= MaxStrokes) { ShowStatus("That's a lot of lines - erase some first"); return; }
            Snapshot();
            Vector3 local = ActiveView.InverseTransformPoint(brushWorld);
            liveStroke = new SketchStroke { Path = ActiveIsPath, Profile = profile };
            // A path is one line: each stroke continues from the end of the last one.
            liveOffset = ActiveIsPath ? sketch.PathEnd() - local : Vector3.zero;
            liveStroke.Points.Add(local + liveOffset);
            liveLine = NewLine(liveStroke, ActiveView);
            if (!ActiveIsPath && mirror)
            {
                liveMirror = new SketchStroke { Path = false, Profile = profile };
                liveMirror.Points.Add(Mirror(local));
                liveMirrorLine = NewLine(liveMirror, ActiveView);
            }
            player.Input.Haptic(true, 0.2f, 0.03f);
        }

        void ContinueStroke()
        {
            if (!brushInStage || liveStroke.Points.Count >= MaxPoints) return;
            Vector3 local = ActiveView.InverseTransformPoint(brushWorld) + liveOffset;
            float step = 0.008f / ActiveView.lossyScale.x * root.lossyScale.x;
            if ((local - liveStroke.Points[liveStroke.Points.Count - 1]).magnitude < step) return;
            liveStroke.Points.Add(local);
            SetLinePoints(liveLine, liveStroke);
            if (liveMirror != null)
            {
                liveMirror.Points.Add(Mirror(local));
                SetLinePoints(liveMirrorLine, liveMirror);
            }
            if (Time.frameCount % 3 == 0) player.Input.Haptic(true, 0.05f, 0.02f);
        }

        void FinishStroke()
        {
            if (liveStroke.Points.Count >= 2)
            {
                sketch.Strokes.Add(liveStroke);
                if (liveMirror != null) sketch.Strokes.Add(liveMirror);
            }
            else if (undo.Count > 0) undo.RemoveAt(undo.Count - 1); // nothing was drawn
            DropLive();
            RebuildLines();
            RefreshAll();
        }

        void CancelStroke()
        {
            if (liveStroke == null) return;
            if (undo.Count > 0) undo.RemoveAt(undo.Count - 1);
            DropLive();
        }

        void DropLive()
        {
            if (liveLine != null) Destroy(liveLine.gameObject);
            if (liveMirrorLine != null) Destroy(liveMirrorLine.gameObject);
            liveStroke = liveMirror = null;
            liveLine = liveMirrorLine = null;
        }

        static Vector3 Mirror(Vector3 p) => new Vector3(-p.x, p.y, p.z);

        void EraseAt()
        {
            int best = -1;
            float bestDist = 0.035f * root.lossyScale.x;
            for (int i = 0; i < sketch.Strokes.Count; i++)
            {
                var s = sketch.Strokes[i];
                if (s.Path != ActiveIsPath) continue;
                foreach (var p in s.Points)
                {
                    Vector3 w = ActiveView.TransformPoint(p);
                    float d = Vector3.Cross(pointerRay.direction, w - pointerRay.origin).magnitude;
                    if (d < bestDist) { bestDist = d; best = i; }
                }
            }
            if (best < 0) { ShowStatus("Point at a line to erase it"); return; }
            Snapshot();
            sketch.Strokes.RemoveAt(best);
            player.Input.Haptic(true, 0.4f, 0.05f);
            RebuildLines();
            RefreshAll();
        }

        void ClearLayer()
        {
            if (tab != Tab.Path && tab != Tab.Look) return;
            if (!sketch.Strokes.Exists(s => s.Path == ActiveIsPath)) return;
            Snapshot();
            sketch.Strokes.RemoveAll(s => s.Path == ActiveIsPath);
            ShowStatus(ActiveIsPath ? "Path cleared" : "Look cleared");
            RebuildLines();
            RefreshAll();
        }

        void ResetView()
        {
            if (tab == Tab.Path) pathOrbit = DefaultPathOrbit;
            else lookOrbit = DefaultLookOrbit;
            depth = 0f;
        }

        void Snapshot()
        {
            undo.Add(JsonUtility.ToJson(sketch));
            if (undo.Count > 40) undo.RemoveAt(0);
            redo.Clear();
        }

        void Undo()
        {
            if (liveStroke != null || undo.Count == 0) { ShowStatus("Nothing to undo"); return; }
            redo.Add(JsonUtility.ToJson(sketch));
            sketch = JsonUtility.FromJson<SpellSketch>(undo[undo.Count - 1]);
            undo.RemoveAt(undo.Count - 1);
            RebuildLines();
            RefreshAll();
        }

        void Redo()
        {
            if (liveStroke != null || redo.Count == 0) { ShowStatus("Nothing to redo"); return; }
            undo.Add(JsonUtility.ToJson(sketch));
            sketch = JsonUtility.FromJson<SpellSketch>(redo[redo.Count - 1]);
            redo.RemoveAt(redo.Count - 1);
            RebuildLines();
            RefreshAll();
        }

        void RebuildLines()
        {
            foreach (var go in strokeLines) if (go != null) Destroy(go);
            strokeLines.Clear();
            foreach (var s in sketch.Strokes)
            {
                if (s.Points.Count < 2) continue;
                strokeLines.Add(NewLine(s, s.Path ? pathView : lookView).gameObject);
            }
        }

        LineRenderer NewLine(SketchStroke s, Transform view)
        {
            var lr = MagicBuild.Line(s.Path ? "Path Stroke" : "Look Stroke", view, alpha, 0.02f, Color.white);
            SpellSketch.Style(lr, s.Profile, s.Path ? 0.016f : 0.018f);
            lr.colorGradient = StrokeGradient(s.Path);
            SetLinePoints(lr, s);
            return lr;
        }

        static void SetLinePoints(LineRenderer lr, SketchStroke s) => MagicBuild.SetPoints(lr, s.Points.ToArray());

        /// <summary>Path lines run from the first element's colour to the second's; look lines wear the second's.</summary>
        Gradient StrokeGradient(bool path)
        {
            Color a = slots[0] != null ? ElementDatabase.Get(slots[0].Value).GlowColor : MagicPalette.Plum;
            Color b = slots[1] != null ? ElementDatabase.Get(slots[1].Value).GlowColor : Color.Lerp(MagicPalette.Plum, MagicPalette.Lavender, 0.4f);
            a = Color.Lerp(a, MagicPalette.Plum, 0.25f);
            b = Color.Lerp(b, MagicPalette.Plum, 0.25f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(path ? a : b, 0f), new GradientColorKey(b, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        // ================================================================== texts

        void RefreshAll()
        {
            RefreshSlots();
            RefreshHover();
            RefreshTexts();
            RefreshBook();
        }

        void RefreshSlots()
        {
            for (int i = 0; i < 2; i++)
            {
                for (int k = hexContent[i].childCount - 1; k >= 0; k--) Destroy(hexContent[i].GetChild(k).gameObject);
                if (slots[i] is MagicElement e)
                {
                    var info = ElementDatabase.Get(e);
                    MagicBuild.SetDiscColors(hexFills[i], Color.Lerp(info.Color, Color.white, 0.35f), info.Color);
                    ElementEmblem.Build(hexContent[i], info, HexRadius * 0.6f, 0.01f, alpha, 0.6f);
                    hexLabels[i].text = (i == 0 ? "BASIC" : "ADVANCED") + "\n" + (i == 0 ? ElementMoves.Basic(e) : ElementMoves.Advanced(e));
                }
                else
                {
                    MagicBuild.SetDiscColors(hexFills[i], new Color(0.95f, 0.95f, 1f, 0.9f), new Color(0.8f, 0.8f, 0.9f, 0.9f));
                    var q = MagicBuild.Text("?", hexContent[i], "?", 0.025f, MagicPalette.Plum);
                    q.fontStyle = FontStyle.Bold;
                    hexLabels[i].text = i == 0 ? "BASIC" : "ADVANCED";
                }
            }
        }

        void RefreshHover()
        {
            pickTitle.text = activeSlot == 0 ? "PICK THE BASIC ELEMENT" : "PICK THE ADVANCED ELEMENT";
            if (hoveredElement < 0)
            {
                hoverName.text = "";
                hoverHint.text = "";
                return;
            }
            var e = (MagicElement)hoveredElement;
            var info = ElementDatabase.Get(e);
            hoverName.text = info.DisplayName;
            hoverHint.text = (activeSlot == 0 ? "basic: " + ElementMoves.Basic(e) : "advanced: " + ElementMoves.Advanced(e))
                + "\n" + (info.IsLight ? "light: gives POWER" : "heavy: gives CONTROL");
        }

        void RefreshTexts()
        {
            CustomSpell spell = slots[0] != null && slots[1] != null ? new CustomSpell(slots[0].Value, slots[1].Value) : null;
            if (spell != null)
            {
                spellName.text = spell.Name.ToUpperInvariant();
                spellName.color = Color.Lerp(spell.Color, MagicPalette.Plum, 0.55f);
                recipe.text = spell.Recipe;
                moves.text = Wrap(ElementMoves.Basic(spell.A) + " + " + ElementMoves.Advanced(spell.B), 40);
                statsBody.text = spell.StatsText();
                howBody.text = Wrap("BASIC  " + ElementMoves.Basic(spell.A) + ": " + ElementMoves.BasicHow(spell.A), 58)
                    + "\n\n" + Wrap("ADVANCED  " + ElementMoves.Advanced(spell.B) + ": " + ElementMoves.AdvancedHow(spell.B), 58)
                    + "\n\n" + Wrap(SpecialLine(spell), 58);
            }
            else
            {
                spellName.text = "NEW SPELL";
                spellName.color = MagicPalette.Plum;
                recipe.text = (slots[0] != null ? ElementDatabase.Get(slots[0].Value).DisplayName : "?") + "  +  "
                    + (slots[1] != null ? ElementDatabase.Get(slots[1].Value).DisplayName : "?");
                moves.text = "Pick two elements";
                statsBody.text = "Light elements (Air, Fire, Light, Electricity)\ngive POWER: speed, acceleration, air control\n\n"
                    + "Heavy elements (Earth, Water, Nature, Darkness)\ngive CONTROL: steadiness, friction, gravity\n\nGravity: both multiplied.";
                howBody.text = "";
            }

            int pathStrokes = sketch.Strokes.FindAll(s => s.Path).Count;
            int lookStrokes = sketch.Strokes.Count - pathStrokes;
            switch (tab)
            {
                case Tab.Elements:
                case Tab.Stats:
                    stageTitle.text = sketch.HasLook ? "Your spell's look" : "Draw a look and a path in the LOOK and PATH tabs";
                    break;
                case Tab.Path:
                    stageTitle.text = "PATH  -  the line your special move flies you along  (a square = 9 m)";
                    break;
                case Tab.Look:
                    stageTitle.text = "LOOK  -  the shape that glows around you while you cast";
                    break;
            }
            sketchTitle.text = tab == Tab.Path ? "PATH TOOLS  (" + pathStrokes + " strokes)" : "LOOK TOOLS  (" + lookStrokes + " strokes)";
            sketchHelp.text = tab == Tab.Path
                ? "Draw on the plane through the stage. Each\nstroke continues the path from its end, and\nit always starts at you (the gold arrow is\nwhere you face).\n\nTurn the stage to draw up, down and around.\nSHIFT + TAB + SPACE flies it, then the\nsecond element's advanced move finishes."
                : "Draw around the figure: the lines glow\naround you whenever you cast, in the\nsecond element's colour.\n\nMirror copies each line to the other side.\nTurn the stage to draw from every angle.";
            hint.text = player != null && player.Input.XRActive
                ? "Trigger: pick / draw     Left stick: turn the stage     Right stick: draw plane nearer / farther     X / Y: tabs     A: bind     B: close"
                : "Click: pick / draw     Right-drag or arrows: turn the stage     Scroll: draw plane nearer / farther     Z / Y: undo / redo     M: mirror     1-4 or Q / E: tabs     Space: bind     X or Esc: close";
        }

        static string SpecialLine(CustomSpell spell)
        {
            var sk = spell.Sketch;
            return "SPECIAL (Shift + Tab + Space): " + (sk != null && sk.HasPath
                ? "your drawn path, then " + ElementMoves.Advanced(spell.B)
                : ElementMoves.Advanced(spell.A) + " into " + ElementMoves.Advanced(spell.B)) + ", both elements' stats added";
        }

        void RefreshBook()
        {
            for (int i = 0; i < bookRows.Length; i++)
            {
                var s = SpellBook.Get(i);
                if (s == null) continue;
                var sk = s.Sketch;
                bookRows[i].Label.text = s.Name + "   " + s.Recipe + (sk != null && sk.HasPath ? "   ~path" : "") + (sk != null && sk.HasLook ? "   *look" : "");
                bookRows[i].Base = Color.Lerp(s.Color, Color.white, 0.55f);
            }
        }

        static string Wrap(string text, int width)
        {
            var sb = new System.Text.StringBuilder();
            int line = 0;
            foreach (string word in text.Split(' '))
            {
                if (line + word.Length > width && line > 0) { sb.Append('\n'); line = 0; }
                else if (line > 0) { sb.Append(' '); line++; }
                sb.Append(word);
                line += word.Length;
            }
            return sb.ToString();
        }

        // ================================================================== animate

        void Animate(float dt)
        {
            float t = Time.time;
            foreach (var w in widgets)
            {
                bool show = w.Visible == null || w.Visible();
                if (w.Go.activeSelf != show) w.Go.SetActive(show);
                if (!show) continue;
                w.Hover = Mathf.MoveTowards(w.Hover, w == hoveredWidget ? 1f : 0f, dt * 8f);
                Color c = w.Base;
                if (w.On != null && w.On()) c = Color.Lerp(c, MagicPalette.Gold, 0.6f);
                c = Color.Lerp(c, Color.white, 0.4f * w.Hover);
                Paint(w.Mesh, c);
                w.Go.transform.localScale = Vector3.one * (1f + 0.04f * w.Hover);
            }
            bool ready = slots[0] != null && slots[1] != null;
            bindButton.Go.transform.localScale = Vector3.one * (ready ? 1.04f + 0.04f * Mathf.Sin(t * 4f) : 1f);

            if (elementsGroup.activeSelf)
                for (int i = 0; i < wheelDiscs.Length; i++)
                {
                    bool inSlot = slots[0] == (MagicElement)i || slots[1] == (MagicElement)i;
                    hoverAmount[i] = Mathf.MoveTowards(hoverAmount[i], i == hoveredElement ? 1f : 0f, dt * 8f);
                    float h = MagicBuild.Smooth01(hoverAmount[i]);
                    wheelDiscs[i].localPosition = WheelCentre + DirFor(i) * WheelRadius * (1f + 0.08f * h) + Vector3.back * 0.02f * h;
                    wheelDiscs[i].localScale = Vector3.one * (1f + 0.35f * h);
                    Color g = ElementDatabase.Get(i).GlowColor;
                    MagicBuild.SetDiscColors(wheelHalos[i], new Color(g.r, g.g, g.b, 0.85f * h + (inSlot ? 0.35f : 0f)), new Color(g.r, g.g, g.b, 0f));
                }

            for (int i = 0; i < 2; i++)
            {
                bool sel = i == activeSlot;
                float pulse = sel ? 0.7f + 0.3f * Mathf.Sin(t * 5f) : 0.6f;
                MagicBuild.SetLineColor(hexOutlines[i], sel ? new Color(MagicPalette.Gold.r, MagicPalette.Gold.g, MagicPalette.Gold.b, pulse) : new Color(1f, 1f, 1f, pulse));
                hexOutlines[i].widthMultiplier = sel ? 0.018f : 0.01f;
            }

            bool sketchTab = tab == Tab.Path || tab == Tab.Look;
            planeMarker.gameObject.SetActive(sketchTab);
            planeMarker.localPosition = new Vector3(StagePivot.x, StagePivot.y, StagePivot.z - depth);
            brushTip.gameObject.SetActive(sketchTab && brushInStage);
            brushTip.localScale = Vector3.one * (liveStroke != null ? 1.4f : 1f);
            MagicBuild.SetDiscColors(brushTip.gameObject, tool == Tool.Erase ? MagicPalette.Pink : Color.white, new Color(1f, 1f, 1f, 0.2f));
            mirrorMarker.SetActive(tab == Tab.Look && mirror);
            depthLabel.text = sketchTab ? "draw plane: " + (depth >= 0f ? "+" : "") + Mathf.RoundToInt(depth * 100f) + " cm  " + (depth > 0f ? "(nearer)" : depth < 0f ? "(farther)" : "(centre)") : "";

            // Turn the figure slowly while nobody is sketching (like a model on a turntable).
            if (!sketchTab) lookOrbit.x += dt * 12f;

            bool xr = player.Input.XRActive;
            cursorDot.gameObject.SetActive(xr && pointerValid && !brushInStage);
            if (pointerValid) cursorDot.localPosition = new Vector3(pointer.x, pointer.y, -0.03f);

            if (statusTimer > 0f)
            {
                statusTimer -= dt;
                if (statusTimer <= 0f) status.text = "";
            }
        }
    }
}
