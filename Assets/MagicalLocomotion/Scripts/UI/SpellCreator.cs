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
    ///   Top bar:   tabs ELEMENTS / PATH / LOOK / BLAST / STATS (BLAST: a 3D shape editor, see SpellCreator.Blast.cs).
    ///   Left:      the spell card (BASIC and ADVANCED element slots, and below them SPECIAL 1 and 2 to merge a
    ///              second combo into a four-element spell; name, moves) and the spell book.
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
    public partial class SpellCreator : MonoBehaviour
    {
        const float DesktopDistance = 1.75f;
        /// <summary>The panel's extent (top bar to the BIND button, both side edges) and its middle, in panel units.</summary>
        static readonly Vector2 PanelHalfSize = new Vector2(1.62f, 0.9f);
        static readonly Vector2 PanelCentre = new Vector2(0f, 0.03f);

        /// <summary>Desktop: far enough that the whole panel fits the camera's view, whatever the window's shape.</summary>
        float FitDistance(Camera cam)
        {
            if (cam == null) return DesktopDistance;
            float v = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float h = v * Mathf.Max(0.2f, cam.aspect);
            return Mathf.Max(DesktopDistance, Mathf.Max(PanelHalfSize.x / h, PanelHalfSize.y / v) * 1.06f);
        }

        // World objects between you and the panel (a tree crown, a bush) are hidden while it is open.
        readonly List<Renderer> hiddenWorld = new List<Renderer>();

        void HideWorldInTheWay(Vector3 eye, float dist)
        {
            ShowHiddenWorld();
            // A box from just in front of the eye to just behind the panel, as wide and tall as the panel.
            Vector3 centre = transform.TransformPoint(new Vector3(PanelCentre.x, PanelCentre.y, -dist * 0.5f + 0.4f));
            Vector3 half = new Vector3(PanelHalfSize.x + 0.3f, PanelHalfSize.y + 0.3f, dist * 0.5f + 0.4f);
            Quaternion inv = Quaternion.Inverse(transform.rotation);
            var me = transform;
            var playerRoot = player.transform;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                Transform t = r.transform;
                if (t.IsChildOf(me) || t.IsChildOf(playerRoot)) continue;
                Bounds b = r.bounds;
                if (b.size.sqrMagnitude > 90000f) continue; // the sky, a terrain-sized mesh
                // The bounds' centre in the panel's frame, against the box grown by the bounds' radius.
                Vector3 p = inv * (b.center - centre);
                float rad = b.extents.magnitude;
                if (Mathf.Abs(p.x) > half.x + rad || Mathf.Abs(p.y) > half.y + rad || Mathf.Abs(p.z) > half.z + rad) continue;
                r.enabled = false;
                hiddenWorld.Add(r);
            }
        }

        void ShowHiddenWorld()
        {
            foreach (var r in hiddenWorld) if (r != null) r.enabled = true;
            hiddenWorld.Clear();
        }
        const float XRDistance = 2.0f;
        const float LookViewScale = 0.62f;
        const float WheelRadius = 0.25f;
        const float WheelEmblem = 0.055f;
        const float HexRadius = 0.06f;
        const float MaxDepth = 0.45f;
        const int MaxStrokes = 80;
        const int MaxPoints = 400;

        static readonly Rect StageRect = new Rect(-0.8f, -0.68f, 1.4f, 1.36f);
        static readonly Vector3 StagePivot = new Vector3(-0.1f, -0.04f, -0.25f);
        static readonly Vector3 WheelCentre = new Vector3(1.09f, 0.16f, -0.02f);
        // Three rows of two: the combo (1 + 2), the merged second combo (3 + 4), and slots 5 + 6 (locked, still to come).
        static readonly Vector2[] HexPos =
        {
            new Vector2(-1.38f, 0.465f), new Vector2(-1.02f, 0.465f),
            new Vector2(-1.38f, 0.285f), new Vector2(-1.02f, 0.285f),
            new Vector2(-1.38f, 0.105f), new Vector2(-1.02f, 0.105f),
        };
        static readonly Vector2 DefaultPathOrbit = new Vector2(0f, -60f);   // (yaw, pitch): a map seen from above
        static readonly Vector2 DefaultLookOrbit = new Vector2(180f, -10f); // facing you

        enum Tab { Elements, Path, Look, Shape, Blast, Stats }
        const int TabCount = 6;
        enum Tool { Draw, Erase }

        public bool IsOpen { get; private set; }

        /// <summary>Raised after a spell was bound.</summary>
        public event Action<CustomSpell> Bound;

        MagicLocomotion player;
        Transform root, stage, pathView, lookView, planeMarker, brushTip, cursorDot;
        GameObject elementsGroup, sketchGroup, statsGroup, mirrorMarker;
        Material alpha, additive;

        readonly MagicElement?[] slots = new MagicElement?[6];
        int activeSlot;
        Tab tab;
        Tool tool;
        int profile;
        bool mirror = true;
        float depth;
        // PATH: you draw on a level plane over the map; its height (in path units) is the flight height.
        float pathHeight;
        const float MaxPathHeight = 0.6f;
        GameObject pathGroup;
        LineRenderer heightFrame, heightStalk;
        Widget scaleTrack;
        Transform scaleKnob;
        TextMesh scaleLabel;
        const float ScaleTrackX = 1.09f, ScaleTrackY = 0.015f, ScaleTrackW = 0.5f;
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
            public Color Painted = new Color(-1f, -1f, -1f, -1f); // last colour written to the mesh (repaint only on change)
            public float Scaled = -1f;
            public bool Contains(Vector2 p) => Mathf.Abs(p.x - Pos.x) <= Size.x * 0.5f && Mathf.Abs(p.y - Pos.y) <= Size.y * 0.5f;
        }
        readonly List<Widget> widgets = new List<Widget>();

        // The SHAPE tab: the 3D shapes card at the top of the right column, the list of rides under it.
        const float ShapeCardY = 0.39f;
        TextMesh shapeList;
        readonly Widget[] bookRows = new Widget[SpellBook.Capacity];
        Widget hoveredWidget, bindButton;

        // Element wheel and slots.
        Transform[] wheelDiscs;
        GameObject[] wheelHalos;
        float[] hoverAmount;
        Color[] haloPainted;        // last colours written to the wheel halos
        Tool brushPainted = (Tool)(-1);
        int depthShown = int.MinValue;
        int hoveredElement = -1;
        bool slotFlickLatched;
        int cursorElement = (int)MagicElement.Water; // the X / Y highlight on the ELEMENTS tab (Quest)
        GameObject[] hexFills;
        LineRenderer[] hexOutlines;
        Transform[] hexContent;
        TextMesh[] hexLabels;

        TextMesh[] comboNames;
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
            string[] tabNames = { "ELEMENTS", "PATH", "LOOK", "SHAPE", "BLAST", "STATS" };
            for (int i = 0; i < TabCount; i++)
            {
                var t = (Tab)i;
                Btn(tabNames[i], new Vector2(-0.5f + i * 0.37f, 0.79f), new Vector2(0.34f, 0.11f), MagicPalette.Lavender,
                    () => SetTab(t), null, () => tab == t, 0.0075f);
            }

            // Left: the spell card and the spell book.
            Card("Spell Card", new Vector2(-1.2f, -0.03f), new Vector2(0.74f, 1.3f), 0.06f, Color.Lerp(MagicPalette.Lavender, MagicPalette.SkyBlue, 0.35f), 0f);
            Text("Card Title", new Vector2(-1.2f, 0.56f), "YOUR SPELL", 0.0085f, ink).fontStyle = FontStyle.Bold;
            hexFills = new GameObject[HexPos.Length];
            hexOutlines = new LineRenderer[HexPos.Length];
            hexContent = new Transform[HexPos.Length];
            hexLabels = new TextMesh[HexPos.Length];
            string[] hexNames = { "Hex Basic", "Hex Advanced", "Hex Special 1", "Hex Special 2", "Hex Slot 5", "Hex Slot 6" };
            for (int i = 0; i < HexPos.Length; i++)
            {
                var h = new GameObject(hexNames[i]).transform;
                h.SetParent(root, false);
                h.localPosition = new Vector3(HexPos[i].x, HexPos[i].y, -0.02f);
                hexFills[i] = MagicBuild.Disc("Fill", h, HexRadius, Color.white, Color.white, alpha, 6, 0f);
                hexOutlines[i] = MagicBuild.Line("Outline", h, alpha, 0.012f, MagicPalette.Silver, false, true);
                MagicBuild.SetPoints(hexOutlines[i], MagicBuild.Circle(HexRadius * 1.05f, 6, -0.003f));
                hexContent[i] = new GameObject("Content").transform;
                hexContent[i].SetParent(h, false);
                hexContent[i].localPosition = new Vector3(0f, 0f, -0.006f);
                hexLabels[i] = Text("Hex Label", HexPos[i] + new Vector2(0f, -0.088f), "", 0.004f, ink);
            }
            Text("Plus", (HexPos[0] + HexPos[1]) * 0.5f, "+", 0.013f, ink);
            Text("Plus Merge", (HexPos[2] + HexPos[3]) * 0.5f, "+", 0.013f, ink);
            Text("Plus Slots 5 6", (HexPos[4] + HexPos[5]) * 0.5f, "+", 0.013f, ink);
            comboNames = new TextMesh[3];
            comboNames[0] = Text("Combo 1", new Vector2(-1.2f, 0.42f), "", 0.0045f, soft);
            comboNames[1] = Text("Combo 2", new Vector2(-1.2f, 0.24f), "", 0.0045f, soft);
            comboNames[2] = Text("Combo 3", new Vector2(-1.2f, 0.06f), "", 0.0045f, soft);
            spellName = Text("Spell Name", new Vector2(-1.2f, -0.075f), "", 0.0105f, ink);
            spellName.fontStyle = FontStyle.Bold;
            recipe = Text("Recipe", new Vector2(-1.2f, -0.12f), "", 0.0048f, soft);
            moves = Text("Moves", new Vector2(-1.2f, -0.16f), "", 0.0042f, soft);
            Text("Book Title", new Vector2(-1.2f, -0.205f), "SPELL BOOK", 0.0068f, ink).fontStyle = FontStyle.Bold;
            for (int i = 0; i < SpellBook.Capacity; i++)
            {
                int index = i;
                bookRows[i] = Btn("", new Vector2(-1.2f, -0.25f - i * 0.048f), new Vector2(0.66f, 0.044f), MagicPalette.Mist,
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
            Text("Pick Help", new Vector2(1.09f, -0.47f), "Click an element to put it in the\nselected slot. Click a slot to select it.\nQuest: X / Y move the highlight, left\ngrip picks it and goes on to the next slot\n(1, 2, then 3 to 6 to merge); right stick = slot.\n\nBind after 2 elements, after 4 for a four-\nelement spell, or after 6 for a six-element one.", 0.0047f, soft, elementsGroup.transform);
            Btn("Unmerge", new Vector2(1.09f, -0.625f), new Vector2(0.5f, 0.07f), MagicPalette.Peach, Unmerge,
                () => tab == Tab.Elements && Merging, null, 0.006f);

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

            // PATH only: how much of the map the grid covers, from the whole map down to an 18 m patch.
            pathGroup = Group("Path Tools");
            scaleLabel = Text("Scale Label", new Vector2(ScaleTrackX, 0.075f), "", 0.0056f, ink, pathGroup.transform);
            scaleLabel.fontStyle = FontStyle.Bold;
            Func<bool> onPath = () => tab == Tab.Path;
            Btn("-", new Vector2(ScaleTrackX - ScaleTrackW * 0.5f - 0.07f, ScaleTrackY), new Vector2(0.09f, 0.07f), MagicPalette.Butter, () => StepPathScale(-1), onPath, null, 0.009f);
            Btn("+", new Vector2(ScaleTrackX + ScaleTrackW * 0.5f + 0.07f, ScaleTrackY), new Vector2(0.09f, 0.07f), MagicPalette.Butter, () => StepPathScale(1), onPath, null, 0.009f);
            scaleTrack = Btn("", new Vector2(ScaleTrackX, ScaleTrackY), new Vector2(ScaleTrackW, 0.04f), MagicPalette.Mist, PathScaleFromPointer, onPath);
            scaleKnob = Card("Scale Knob", new Vector2(ScaleTrackX, ScaleTrackY), new Vector2(0.05f, 0.07f), 0.025f, MagicPalette.Gold, -0.03f, pathGroup.transform).transform;
            pathGroup.SetActive(false);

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
            BuildBlastView();
            BuildBlastTools();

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

            // PATH view: you, small, in the middle of a map grid that is the whole map (1.2 wide = 360 m, a square = 90 m).
            pathView = new GameObject("Path View").transform;
            pathView.SetParent(stage, false);
            var grid = new Color(MagicPalette.Plum.r, MagicPalette.Plum.g, MagicPalette.Plum.b, 0.25f);
            for (int i = 0; i <= 4; i++)
            {
                float v = -0.6f + i * 0.3f;
                MagicBuild.SetPoints(MagicBuild.Line("Grid X", pathView, alpha, 0.003f, grid), new[] { new Vector3(-0.6f, 0f, v), new Vector3(0.6f, 0f, v) });
                MagicBuild.SetPoints(MagicBuild.Line("Grid Z", pathView, alpha, 0.003f, grid), new[] { new Vector3(v, 0f, -0.6f), new Vector3(v, 0f, 0.6f) });
            }
            // The drawing height: a frame over the map at that height, and a stalk from the brush down to the map.
            var heightColour = new Color(MagicPalette.Gold.r, MagicPalette.Gold.g, MagicPalette.Gold.b, 0.6f);
            heightFrame = MagicBuild.Line("Height Frame", pathView, alpha, 0.004f, heightColour);
            heightStalk = MagicBuild.Line("Height Stalk", pathView, alpha, 0.003f, heightColour);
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

        static readonly List<Color> paintBuffer = new List<Color>();

        /// <summary>One colour for a whole mesh, without allocating.</summary>
        static void Paint(Mesh mesh, Color c)
        {
            paintBuffer.Clear();
            for (int i = 0, n = mesh.vertexCount; i < n; i++) paintBuffer.Add(c);
            mesh.SetColors(paintBuffer);
        }

        /// <summary>True when the slots make a complete spell (like CurrentSpell() != null, without building one).</summary>
        bool SpellReady => slots[0] != null && slots[1] != null && (!Merging || (slots[2] != null && slots[3] != null))
            && (!SixMerging || (slots[4] != null && slots[5] != null));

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
            slots[2] = spell?.C;
            slots[3] = spell?.D;
            slots[4] = spell?.E;
            slots[5] = spell?.F;
            activeSlot = slots[0] == null ? 0 : 1;
            sketch = spell?.Sketch?.Clone() ?? new SpellSketch();
            undo.Clear();
            redo.Clear();
            depth = 0f;
            hoveredElement = -1;
            cursorElement = (int)MagicElement.Water;
            SetTab(Tab.Elements);

            bool xr = player.Input.XRActive;
            if (!xr)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (!xr) player.Rig.LevelView(); // the panel is level: look straight at it
            Transform head = player.Rig.Head;
            Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            float dist = xr ? XRDistance : FitDistance(player.Rig.Camera);
            // The panel's middle (PanelCentre) at eye height.
            transform.SetPositionAndRotation(head.position + fwd * dist - Vector3.up * PanelCentre.y, Quaternion.LookRotation(fwd));
            HideWorldInTheWay(head.position, dist);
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
            CancelBlastLine();
            IsOpen = false;
            root.gameObject.SetActive(false);
            ShowHiddenWorld();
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
            if (t != tab) { CancelBlastLine(); if (tab == Tab.Blast) RebuildBlast(); }
            tab = t;
            elementsGroup.SetActive(t == Tab.Elements);
            sketchGroup.SetActive(t == Tab.Path || t == Tab.Look);
            statsGroup.SetActive(t == Tab.Stats);
            pathGroup.SetActive(t == Tab.Path);
            pathView.gameObject.SetActive(t == Tab.Path);
            lookView.gameObject.SetActive(t != Tab.Path && t != Tab.Blast);
            blastView.gameObject.SetActive(t == Tab.Blast);
            blastGroup.SetActive(t == Tab.Blast);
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
            // Quest, ELEMENTS tab: X / Y move the highlight round the element wheel (X clockwise, Y counter-
            // clockwise, starting at Water); elsewhere they change the tab.
            bool xrElements = input.XRActive && tab == Tab.Elements;
            if (input.Cycle != 0)
            {
                if (xrElements)
                {
                    cursorElement = (cursorElement + (input.Cycle < 0 ? 1 : 7)) % 8;
                    input.Haptic(false, 0.25f, 0.03f);
                }
                else SetTab((Tab)(((int)tab + (input.Cycle > 0 ? 1 : TabCount - 1)) % TabCount));
            }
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
            // Quest, ELEMENTS tab, no pointing needed: the highlight (X / Y, or tilt the left stick toward an
            // element) shows what the LEFT GRIP puts in the slot, moving on to the next slot; flick the right
            // stick left / right to change the slot. Pointing at a disc lights that one instead.
            bool stickPick = false;
            if (xrElements)
            {
                Vector2 s = input.UiPointer;
                if (s.magnitude > 0.5f)
                {
                    float a = Mathf.Atan2(s.x, s.y) * Mathf.Rad2Deg; // clockwise from the top, like DirFor
                    cursorElement = el = Mathf.RoundToInt(Mathf.Repeat(a, 360f) / 45f) % 8;
                    stickPick = true;
                }
                if (el < 0) el = cursorElement;
                float rx = input.RawRightStick.x;
                if (!slotFlickLatched && Mathf.Abs(rx) > 0.7f)
                {
                    slotFlickLatched = true;
                    activeSlot = (activeSlot + (rx > 0f ? 1 : 5)) % 6;
                    input.Haptic(true, 0.3f, 0.04f);
                    RefreshAll();
                }
                else if (Mathf.Abs(rx) < 0.3f) slotFlickLatched = false;
            }
            if (el != hoveredElement)
            {
                hoveredElement = el;
                if (el >= 0) input.Haptic(true, 0.2f, 0.03f);
                RefreshHover();
            }
            if (xrElements && input.LeftGripPressed && hoveredElement >= 0) Pick((MagicElement)hoveredElement);
            // SHAPE on Quest: the left grip steps through the 3D shapes (None, Sphere ... Cube), no pointing needed.
            if (input.XRActive && tab == Tab.Shape && input.LeftGripPressed)
                SetVehicle(((sketch.HasVehicle ? sketch.Vehicle : 0) + 1) % SpellSketch.VehicleLabels.Length);

            if (pressed && liveStroke == null && blastLive == null && !dragging)
            {
                int hex = HexUnderPointer();
                if (stickPick) Pick((MagicElement)hoveredElement); // the stick's choice wins over wherever the controller points
                else if (over != null) over.Click?.Invoke();
                else if (hex >= 0) { activeSlot = hex; if (tab != Tab.Elements) SetTab(Tab.Elements); RefreshAll(); }
                else if (hoveredElement >= 0) Pick((MagicElement)hoveredElement);
                else if ((tab == Tab.Path || tab == Tab.Look) && brushInStage)
                {
                    if (tool == Tool.Draw) BeginStroke();
                    else EraseAt();
                }
                else if (tab == Tab.Blast && brushInStage) BlastPress();
            }
            // Dragging along the map-scale slider.
            if (tab == Tab.Path && primary && liveStroke == null && pointerValid && scaleTrack.Contains(pointer)) PathScaleFromPointer();
            if (liveStroke != null)
            {
                if (primary) ContinueStroke();
                else FinishStroke();
            }
            if (tab == Tab.Blast) BlastHeld(primary);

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
            if (kb.deleteKey.wasPressedThisFrame) { if (tab == Tab.Blast) DeleteSelected(); else ClearLayer(); }
            if (kb.digit1Key.wasPressedThisFrame) SetTab(Tab.Elements);
            if (kb.digit2Key.wasPressedThisFrame) SetTab(Tab.Path);
            if (kb.digit3Key.wasPressedThisFrame) SetTab(Tab.Look);
            if (kb.digit4Key.wasPressedThisFrame) SetTab(Tab.Shape);
            if (kb.digit5Key.wasPressedThisFrame) SetTab(Tab.Blast);
            if (kb.digit6Key.wasPressedThisFrame) SetTab(Tab.Stats);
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
                if (tab != Tab.Elements) turn = input.UiPointer * 110f * dt; // on ELEMENTS the sticks pick elements and slots
                if (tab != Tab.Elements) push = input.RawRightStick.y * 0.5f * dt;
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
            else if (tab == Tab.Blast) blastOrbit = Orbit(blastOrbit, turn);
            else lookOrbit = Orbit(lookOrbit, turn);
            // On PATH the scroll wheel / right stick raises and lowers the drawing height (even mid-stroke: draw a climb);
            // elsewhere it moves the drawing plane nearer or farther.
            if (tab == Tab.Path) pathHeight = Mathf.Clamp(pathHeight + push * 1.2f, 0f, MaxPathHeight);
            else depth = Mathf.Clamp(depth + push, -MaxDepth, MaxDepth);

            Vector2 o = tab == Tab.Path ? pathOrbit : tab == Tab.Blast ? blastOrbit : lookOrbit;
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

            if (tab == Tab.Path) { PathPointer(ray); return; }

            // The drawing plane: through the stage, facing you, nearer or farther by the depth.
            float planeZ = StagePivot.z - depth;
            brushInStage = (tab == Tab.Path || tab == Tab.Look || tab == Tab.Blast) && HitZ(o, d, planeZ, out Vector3 onPlane)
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
            for (int i = 0; i < HexPos.Length; i++)
                if ((HexPos[i] - pointer).magnitude < HexRadius * 1.1f) return i;
            return -1;
        }

        // ================================================================== elements

        /// <summary>Four elements or more: slots 3 to 6 have something in them.</summary>
        bool Merging => slots[2] != null || slots[3] != null || SixMerging;
        /// <summary>Six elements: slots 5 and 6 have something in them.</summary>
        bool SixMerging => slots[4] != null || slots[5] != null;

        /// <summary>The spell the slots make, or null while a slot it needs is empty.</summary>
        CustomSpell CurrentSpell()
        {
            if (slots[0] == null || slots[1] == null) return null;
            if (!Merging) return new CustomSpell(slots[0].Value, slots[1].Value);
            if (slots[2] == null || slots[3] == null) return null;
            if (!SixMerging) return new CustomSpell(slots[0].Value, slots[1].Value, slots[2].Value, slots[3].Value);
            if (slots[4] == null || slots[5] == null) return null;
            return new CustomSpell(slots[0].Value, slots[1].Value, slots[2].Value, slots[3].Value, slots[4].Value, slots[5].Value);
        }

        /// <summary>The slots whose elements the special uses (the lower pair once merging).</summary>
        int SpecialFirstSlot => SixMerging ? 4 : Merging ? 2 : 0;
        int SpecialSecondSlot => SixMerging ? 5 : Merging ? 3 : 1;

        void Pick(MagicElement e)
        {
            // An element is in one slot at most: picking one that is already in another slot swaps them.
            for (int i = 0; i < slots.Length; i++)
                if (i != activeSlot && slots[i] == e) slots[i] = slots[activeSlot];
            slots[activeSlot] = e;
            player.Fx.Burst(wheelDiscs[(int)e].position, ElementDatabase.Get(e), 30, 1.2f, size: 0.03f);
            player.Input.Haptic(true, 0.45f, 0.06f);
            // On to the next slot: 1 -> 2 -> 3 -> ... -> 6 (bind after two, four or six). A slot whose partner in
            // its pair (3 and 4, 5 and 6) is still empty goes there first.
            if (slots[0] == null) activeSlot = 0;
            else if (slots[1] == null) activeSlot = 1;
            else if (activeSlot >= 2 && slots[activeSlot ^ 1] == null) activeSlot ^= 1;
            else if (activeSlot < slots.Length - 1) activeSlot++;
            if (SpellReady && !sketch.HasVehicle) ShowStatus("Spell ready: pick a 3D shape to ride on the SHAPE tab, or bind");
            RebuildLines(); // stroke colours follow the elements
            RefreshAll();
        }

        void Unmerge()
        {
            // One step back: six elements to four, four to two.
            bool six = SixMerging;
            if (six) slots[4] = slots[5] = null;
            else slots[2] = slots[3] = null;
            int last = six ? 3 : 1;
            if (activeSlot > last) activeSlot = last;
            player.Input.Haptic(true, 0.35f, 0.05f);
            ShowStatus(six ? "Back to a four-element spell" : "Back to a two-element spell");
            RebuildLines();
            RefreshAll();
        }

        /// <summary>Random elements: two, or four / six when merging.</summary>
        void Randomize()
        {
            int n = SixMerging ? 6 : Merging ? 4 : 2;
            var pool = new List<int>();
            for (int i = 0; i < ElementDatabase.Count; i++) pool.Add(i);
            for (int i = 0; i < n; i++)
            {
                int k = UnityEngine.Random.Range(0, pool.Count);
                slots[i] = (MagicElement)pool[k];
                pool.RemoveAt(k);
            }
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
            slots[2] = spell.C;
            slots[3] = spell.D;
            slots[4] = spell.E;
            slots[5] = spell.F;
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
            var made = CurrentSpell();
            if (made == null)
            {
                bool half = slots[0] != null && slots[1] != null;
                int empty = 0;
                while (empty < slots.Length && slots[empty] != null) empty++;
                ShowStatus(half ? "Fill slot " + (empty + 1) + " for the merge, or Unmerge" : "Pick two elements first");
                if (half) activeSlot = empty;
                if (tab != Tab.Elements) SetTab(Tab.Elements);
                else RefreshAll();
                player.Input.Haptic(true, 0.6f, 0.12f);
                return;
            }
            CancelStroke();
            SketchStore.Set(made.SketchKey, sketch);
            var spell = SpellBook.Add(made);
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

        /// <summary>
        /// PATH is drawn in 3D: the brush moves on a level plane over the map at the drawing height (scroll / right
        /// stick), so a stroke goes anywhere on the map and climbs or dives as you change the height while drawing.
        /// </summary>
        void PathPointer(Ray ray)
        {
            brushInStage = false;
            var plane = new Plane(pathView.up, pathView.TransformPoint(new Vector3(0f, pathHeight, 0f)));
            Vector3 l = Vector3.zero;
            if (hoveredWidget == null && plane.Raycast(ray, out float enter))
            {
                Vector3 w = ray.GetPoint(enter);
                l = pathView.InverseTransformPoint(w);
                if (Mathf.Abs(l.x) <= 0.62f && Mathf.Abs(l.z) <= 0.62f)
                {
                    brushInStage = true;
                    brushWorld = w;
                    brushTip.localPosition = root.InverseTransformPoint(w);
                }
            }
            // The frame shows the height over the whole map; the stalk drops from the brush to the map.
            float y = pathHeight;
            MagicBuild.SetPoints(heightFrame, new[] { new Vector3(-0.6f, y, -0.6f), new Vector3(0.6f, y, -0.6f), new Vector3(0.6f, y, 0.6f), new Vector3(-0.6f, y, 0.6f), new Vector3(-0.6f, y, -0.6f) });
            heightFrame.enabled = y > 0.005f;
            heightStalk.enabled = brushInStage && y > 0.005f;
            if (heightStalk.enabled) MagicBuild.SetPoints(heightStalk, new[] { new Vector3(l.x, 0f, l.z), new Vector3(l.x, y, l.z) });
        }

        /// <summary>The slider's position (0 = the smallest patch, 1 = the whole map), on a log scale.</summary>
        static float ScaleToSlider(float s) => Mathf.Log(Mathf.Clamp(s, SpellSketch.MinPathScale, 1f)) / Mathf.Log(SpellSketch.MinPathScale) * -1f + 1f;
        static float SliderToScale(float t) => Mathf.Pow(SpellSketch.MinPathScale, 1f - Mathf.Clamp01(t));

        void PathScaleFromPointer()
        {
            float t = (pointer.x - (ScaleTrackX - ScaleTrackW * 0.5f)) / ScaleTrackW;
            SetPathScale(SliderToScale(t));
        }

        void StepPathScale(int dir) => SetPathScale(SliderToScale(ScaleToSlider(sketch.PathScale) + dir * 0.1f));

        void SetPathScale(float s)
        {
            s = Mathf.Clamp(s, SpellSketch.MinPathScale, 1f);
            if (Mathf.Abs(s - sketch.PathScale) < 0.0005f) return;
            sketch.PathScale = s;
            if (Time.frameCount % 4 == 0) player.Input.Haptic(true, 0.08f, 0.02f);
            RefreshTexts();
        }

        /// <summary>The knob and the label: "MAP SCALE  whole map (360 m)" or "MAP SCALE  72 m across".</summary>
        void RefreshPathScale()
        {
            if (scaleKnob == null) return;
            float t = ScaleToSlider(sketch.PathScale);
            scaleKnob.localPosition = new Vector3(ScaleTrackX - ScaleTrackW * 0.5f + t * ScaleTrackW, ScaleTrackY, scaleKnob.localPosition.z);
            float across = sketch.PathMetres * 1.2f;
            scaleLabel.text = "MAP SCALE   " + (sketch.PathScale > 0.995f ? "whole map (" + across.ToString("0") + " m)" : across.ToString("0") + " m across");
        }

        void BeginStroke()
        {
            // A path continues from its end, at the end's height: the drawing height jumps there.
            if (ActiveIsPath) { pathHeight = Mathf.Clamp(sketch.PathEnd().y, 0f, MaxPathHeight); PathPointer(pointerRay); if (!brushInStage) return; }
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
            if (liveStroke != null || blastLive != null || dragging || undo.Count == 0) { ShowStatus("Nothing to undo"); return; }
            redo.Add(JsonUtility.ToJson(sketch));
            sketch = JsonUtility.FromJson<SpellSketch>(undo[undo.Count - 1]);
            undo.RemoveAt(undo.Count - 1);
            RebuildLines();
            RefreshAll();
        }

        void Redo()
        {
            if (liveStroke != null || blastLive != null || dragging || redo.Count == 0) { ShowStatus("Nothing to redo"); return; }
            undo.Add(JsonUtility.ToJson(sketch));
            sketch = JsonUtility.FromJson<SpellSketch>(redo[redo.Count - 1]);
            redo.RemoveAt(redo.Count - 1);
            RebuildLines();
            RefreshAll();
        }

        void RebuildLines()
        {
            if (sketch.Blast == null) sketch.Blast = new List<BlastPiece>(); // sketches saved before the BLAST tab
            foreach (var go in strokeLines) if (go != null) Destroy(go);
            strokeLines.Clear();
            foreach (var s in sketch.Strokes)
            {
                if (s.Points.Count < 2) continue;
                strokeLines.Add(NewLine(s, s.Path ? pathView : lookView).gameObject);
            }
            RebuildBlast(); // and the blast pieces (their colour follows the first element)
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

        /// <summary>
        /// Path lines run from the special's first element's colour to its second's; look lines wear the second's
        /// (the special's elements: the first combo, or the merged one once merging).
        /// </summary>
        Gradient StrokeGradient(bool path)
        {
            var first = slots[SpecialFirstSlot];
            var second = slots[SpecialSecondSlot];
            Color a = first != null ? ElementDatabase.Get(first.Value).GlowColor : MagicPalette.Plum;
            Color b = second != null ? ElementDatabase.Get(second.Value).GlowColor : Color.Lerp(MagicPalette.Plum, MagicPalette.Lavender, 0.4f);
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
            RefreshBlastTexts();
        }

        void RefreshSlots()
        {
            string[] roles = { "BASIC", "ADVANCED", "SPECIAL 1", "SPECIAL 2", "SPECIAL 3", "SPECIAL 4" };
            for (int i = 0; i < slots.Length; i++)
            {
                for (int k = hexContent[i].childCount - 1; k >= 0; k--) Destroy(hexContent[i].GetChild(k).gameObject);
                if (slots[i] is MagicElement e)
                {
                    var info = ElementDatabase.Get(e);
                    MagicBuild.SetDiscColors(hexFills[i], Color.Lerp(info.Color, Color.white, 0.35f), info.Color);
                    ElementEmblem.Build(hexContent[i], info, HexRadius * 0.6f, 0.01f, alpha, 0.6f);
                    // Merged: each slot's fixed button instead of its role.
                    string role = Merging ? SlotKey(i) : roles[i];
                    hexLabels[i].text = role + "\n" + (i == 0 ? LiveBasicName(e) : ElementMoves.Advanced(e));
                }
                else
                {
                    // Optional: 3 and 4 until merging, 5 and 6 until merging those too.
                    bool optional = i >= 4 ? !SixMerging : i >= 2 && !Merging;
                    bool mergeSlot = i >= 2;
                    MagicBuild.SetDiscColors(hexFills[i], new Color(0.95f, 0.95f, 1f, mergeSlot ? 0.5f : 0.9f), new Color(0.8f, 0.8f, 0.9f, mergeSlot ? 0.5f : 0.9f));
                    var q = MagicBuild.Text("?", hexContent[i], optional ? "+" : "?", 0.02f, MagicPalette.Plum);
                    q.fontStyle = FontStyle.Bold;
                    hexLabels[i].text = optional ? (i >= 4 ? "MERGE 5 + 6\n(optional)" : "MERGE\n(optional)") : Merging ? SlotKey(i) : roles[i];
                }
            }
            comboNames[0].text = slots[0] != null && slots[1] != null ? SpellCombos.NameOf(slots[0].Value, slots[1].Value) : "";
            comboNames[1].text = slots[2] != null && slots[3] != null ? SpellCombos.NameOf(slots[2].Value, slots[3].Value) : "";
            comboNames[2].text = slots[4] != null && slots[5] != null ? SpellCombos.NameOf(slots[4].Value, slots[5].Value) : "";
        }

        /// <summary>A four-element spell's fixed button for slot i, for this device ("Z", "L trigger" ...).</summary>
        string SlotKey(int i)
        {
            bool xr = player != null && player.Input.XRActive;
            if (SixMerging) return (xr ? CustomSpell.HexKeysXR : CustomSpell.HexKeysDesktop)[i];
            return i < 4 ? (xr ? CustomSpell.QuadKeysXR : CustomSpell.QuadKeysDesktop)[i] : "";
        }

        void RefreshHover()
        {
            string[] picks = { "PICK THE BASIC ELEMENT", "PICK THE ADVANCED ELEMENT", "MERGE: 1ST SPECIAL ELEMENT", "MERGE: 2ND SPECIAL ELEMENT" };
            pickTitle.text = picks[activeSlot];
            if (hoveredElement < 0)
            {
                hoverName.text = "";
                hoverHint.text = "";
                return;
            }
            var e = (MagicElement)hoveredElement;
            var info = ElementDatabase.Get(e);
            hoverName.text = info.DisplayName;
            hoverHint.text = (activeSlot == 0 ? "basic: " + ElementMoves.Basic(e)
                    : activeSlot == 1 ? "advanced: " + ElementMoves.Advanced(e)
                    : "special part " + (activeSlot - 1) + ": " + ElementMoves.Advanced(e))
                + "\n" + (info.IsLight ? "light: gives POWER" : "heavy: gives CONTROL");
        }

        void RefreshTexts()
        {
            RefreshPathScale();
            CustomSpell spell = CurrentSpell();
            if (spell != null)
            {
                spellName.text = spell.Name.ToUpperInvariant();
                spellName.color = Color.Lerp(spell.Color, MagicPalette.Plum, 0.55f);
                recipe.text = Wrap(spell.Recipe, 46);
                moves.text = Wrap(LiveBasicName(spell.A) + " + " + ElementMoves.Advanced(spell.B)
                    // (the special is on the HOW card)
                    + (sketch.ReplacesTrigger ? "  |  V: " + sketch.TriggerName : ""), 46);
                statsBody.text = spell.StatsText();
                if (spell.IsHexa)
                {
                    // Six elements: 1 and 2 basic moves, 3 and 4 advanced moves, 5 + 6 together, V the merged ride.
                    var sb = new System.Text.StringBuilder();
                    sb.Append(Wrap(CustomSpell.HexKeys[0] + ": " + LiveBasicName(spell.A) + " (" + ElementDatabase.Get(spell.A).DisplayName + ")", 58));
                    sb.Append("\n").Append(Wrap(CustomSpell.HexKeys[1] + ": " + LiveBasicName(spell.B) + " (" + ElementDatabase.Get(spell.B).DisplayName + ")", 58));
                    for (int i = 2; i < 4; i++)
                        sb.Append("\n").Append(Wrap(CustomSpell.HexKeys[i] + ": " + ElementMoves.Advanced(spell.ElementAt(i))
                            + " (" + ElementDatabase.Get(spell.ElementAt(i)).DisplayName + ")", 58));
                    sb.Append("\n").Append(Wrap(CustomSpell.HexKeys[4] + ": " + ElementMoves.Advanced(spell.E.Value) + " + "
                        + ElementMoves.Advanced(spell.F.Value) + " together", 58));
                    if (sketch.ReplacesTrigger)
                        sb.Append("\n\n").Append(Wrap(LiveShapeLine(spell), 58) + "\n" + LiveShapeRoles(spell));
                    else
                        sb.Append("\n\n").Append(Wrap("V (hold right stick): pick a 3D shape on LOOK to ride all six merged", 58));
                    howBody.text = sb.ToString();
                }
                else if (spell.IsQuad)
                {
                    // One fixed button per element, the same in every four-element spell.
                    var sb = new System.Text.StringBuilder();
                    sb.Append(Wrap(CustomSpell.QuadKeys[0] + ": " + LiveBasicName(spell.A) + " - " + LiveBasicHow(spell.A), 58));
                    for (int i = 1; i < 4; i++)
                        sb.Append("\n\n").Append(Wrap(CustomSpell.QuadKeys[i] + ": " + ElementMoves.Advanced(spell.ElementAt(i))
                            + " (" + ElementDatabase.Get(spell.ElementAt(i)).DisplayName + ")", 58));
                    if (sketch.ReplacesTrigger) // V rides the shape: the special keeps its chord only
                        sb.Append("\n\n").Append(Wrap(LiveShapeLine(spell), 58) + "\n" + LiveShapeRoles(spell)).Append("\n\n").Append(Wrap(SpecialLine(spell), 58));
                    else
                        sb.Append("\n\n").Append(Wrap(CustomSpell.QuadSpecialKey + ": " + SpecialLine(spell).Replace("SPECIAL (Shift + Tab + Space): ", "SPECIAL - "), 58));
                    howBody.text = sb.ToString();
                }
                else
                    howBody.text = Wrap("BASIC  " + LiveBasicName(spell.A) + ": " + LiveBasicHow(spell.A), 58)
                        + "\n\n" + Wrap("ADVANCED  " + ElementMoves.Advanced(spell.B) + ": " + ElementMoves.AdvancedHow(spell.B), 58)
                        + "\n\n" + Wrap(SpecialLine(spell), 58)
                        + (sketch.ReplacesTrigger ? "\n\n" + Wrap(LiveShapeLine(spell), 58) + "\n" + LiveShapeRoles(spell) : "");
            }
            else
            {
                spellName.text = "NEW SPELL";
                spellName.color = MagicPalette.Plum;
                string Slot(int i) => slots[i] != null ? ElementDatabase.Get(slots[i].Value).DisplayName : "?";
                recipe.text = Slot(0) + "  +  " + Slot(1) + (Merging ? "  +  " + Slot(2) + "  +  " + Slot(3) : "")
                    + (SixMerging ? "  +  " + Slot(4) + "  +  " + Slot(5) : "");
                moves.text = slots[0] != null && slots[1] != null ? "Fill the merge slots in pairs, or Unmerge" : "Pick two elements";
                statsBody.text = "Light elements (Air, Fire, Light, Electricity)\ngive POWER: speed, acceleration, air control\n\n"
                    + "Heavy elements (Earth, Water, Nature, Darkness)\ngive CONTROL: steadiness, friction, gravity\n\nGravity: both multiplied.\n\n"
                    + "FOUR elements (merged): all four added.\nSIX: Fire > Light > Electricity > Air give\nacceleration, speed, air control, steadiness;\nWater + Darkness gravity, Earth + Nature steadiness.";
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
                    stageTitle.text = "PATH  -  your special move's flight in 3D  (a square = " + (sketch.PathMetres * 0.3f).ToString("0") + " m)";
                    break;
                case Tab.Look:
                    stageTitle.text = "LOOK  -  the glow you draw around you while you cast";
                    break;
                case Tab.Shape:
                    stageTitle.text = "SHAPE  -  the 3D shape you ride on V (hold the right stick)";
                    break;
                case Tab.Blast:
                    stageTitle.text = "BLAST  -  the shape you ride on V, like a wave  (a square = 2 m)";
                    break;
            }
            sketchTitle.text = tab == Tab.Path ? "PATH TOOLS  (" + pathStrokes + " strokes)" : "LOOK TOOLS  (" + lookStrokes + " strokes)";
            sketchHelp.text = tab == Tab.Path
                ? "Draw on the map in 3D: scroll (right stick)\nraises the drawing height, even while you\ndraw, so the path climbs and dives. Each\nstroke goes on from the end; it starts at\nyou (gold arrow = where you face).\nMAP SCALE: whole map down to 18 m.\nSHIFT + TAB + SPACE flies it."
                : (sketch.HasVehicle
                    ? Wrap("3D " + SpellSketch.VehicleLabels[sketch.Vehicle].ToUpperInvariant() + ": " + SpellSketch.VehicleMoves[sketch.Vehicle] + " - " + SpellSketch.VehicleHow[sketch.Vehicle] + ".", 46)
                    : "Draw lines around the figure: they glow around\nyou when you cast. Mirror copies each line.\nThe SHAPE tab has the 3D shapes you ride.");

            hint.text = player != null && player.Input.XRActive
                ? (tab == Tab.Shape ? "Left grip: next 3D shape     " : "") + "Trigger: pick / draw     Left stick: turn the stage     Right stick: draw plane nearer / farther     X / Y: tabs     A: bind     B: close"
                : "Click: pick / draw     Right-drag or arrows: turn the stage     Scroll: draw plane nearer / farther     Z / Y: undo / redo     M: mirror     1-6 or Q / E: tabs     Space: bind     X or Esc: close";
        }

        static string SpecialLine(CustomSpell spell)
        {
            var sk = spell.Sketch;
            return "SPECIAL (Shift + Tab + Space): " + (sk != null && sk.HasPath
                ? "your drawn path, then " + ElementMoves.Advanced(spell.SpecialSecond)
                : ElementMoves.Advanced(spell.SpecialFirst) + " into " + ElementMoves.Advanced(spell.SpecialSecond))
                + ", " + spell.AllWord + " elements' stats added";
        }

        void RefreshBook()
        {
            for (int i = 0; i < bookRows.Length; i++)
            {
                var s = SpellBook.Get(i);
                if (s == null) continue;
                var sk = s.Sketch;
                // Name and tags only (the recipe is on the card once the spell is picked): long rows ran off the panel.
                bookRows[i].Label.text = s.Name + (sk != null && sk.HasPath ? "   ~path" : "") + (sk != null && sk.HasLook ? "   *look" : "") + (sk != null && sk.HasVehicle ? "   &" + SpellSketch.VehicleLabels[sk.Vehicle].ToLowerInvariant() : sk != null && sk.HasBlast ? "   #blast" : "");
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
                // Only touch the mesh and transform when something changed (most frames nothing does).
                if (c != w.Painted) { Paint(w.Mesh, c); w.Painted = c; }
                float s = 1f + 0.04f * w.Hover;
                if (s != w.Scaled) { w.Go.transform.localScale = Vector3.one * s; w.Scaled = s; }
            }
            bool ready = SpellReady;
            bindButton.Go.transform.localScale = Vector3.one * (ready ? 1.04f + 0.04f * Mathf.Sin(t * 4f) : 1f);

            if (elementsGroup.activeSelf)
                for (int i = 0; i < wheelDiscs.Length; i++)
                {
                    bool inSlot = Array.IndexOf(slots, (MagicElement?)(MagicElement)i) >= 0;
                    hoverAmount[i] = Mathf.MoveTowards(hoverAmount[i], i == hoveredElement ? 1f : 0f, dt * 8f);
                    float h = MagicBuild.Smooth01(hoverAmount[i]);
                    wheelDiscs[i].localPosition = WheelCentre + DirFor(i) * WheelRadius * (1f + 0.08f * h) + Vector3.back * 0.02f * h;
                    wheelDiscs[i].localScale = Vector3.one * (1f + 0.35f * h);
                    Color g = ElementDatabase.Get(i).GlowColor;
                    var inner = new Color(g.r, g.g, g.b, 0.85f * h + (inSlot ? 0.35f : 0f));
                    if (haloPainted == null) haloPainted = new Color[wheelHalos.Length];
                    if (inner != haloPainted[i])
                    {
                        MagicBuild.SetDiscColors(wheelHalos[i], inner, new Color(g.r, g.g, g.b, 0f));
                        haloPainted[i] = inner;
                    }
                }

            for (int i = 0; i < slots.Length; i++)
            {
                bool sel = i == activeSlot;
                float pulse = sel ? 0.7f + 0.3f * Mathf.Sin(t * 5f) : 0.6f;
                MagicBuild.SetLineColor(hexOutlines[i], sel ? new Color(MagicPalette.Gold.r, MagicPalette.Gold.g, MagicPalette.Gold.b, pulse) : new Color(1f, 1f, 1f, pulse));
                hexOutlines[i].widthMultiplier = sel ? 0.018f : 0.01f;
            }

            bool sketchTab = tab == Tab.Path || tab == Tab.Look || tab == Tab.Blast;
            planeMarker.gameObject.SetActive(sketchTab);
            planeMarker.localPosition = new Vector3(StagePivot.x, StagePivot.y, StagePivot.z - depth);
            brushTip.gameObject.SetActive(sketchTab && brushInStage);
            brushTip.localScale = Vector3.one * (liveStroke != null ? 1.4f : 1f);
            if (tool != brushPainted)
            {
                MagicBuild.SetDiscColors(brushTip.gameObject, tool == Tool.Erase ? MagicPalette.Pink : Color.white, new Color(1f, 1f, 1f, 0.2f));
                brushPainted = tool;
            }
            mirrorMarker.SetActive(tab == Tab.Look && mirror);
            // The depth label's text only changes with whole centimetres (setting text rebuilds its mesh).
            int cm = Mathf.RoundToInt((tab == Tab.Path ? pathHeight * 1000f + 100000f : depth * 100f));
            int key = sketchTab ? cm : int.MaxValue;
            if (key != depthShown)
            {
                depthShown = key;
                depthLabel.text = tab == Tab.Path
                    ? "flight height: " + (pathHeight * sketch.PathHeightMetres).ToString("0") + " m above the ground   (scroll / right stick)"
                    : sketchTab ? "draw plane: " + (depth >= 0f ? "+" : "") + cm + " cm  " + (cm > 0 ? "(nearer)" : cm < 0 ? "(farther)" : "(centre)") : "";
            }

            // Turn the figure slowly while nobody is sketching (like a model on a turntable).
            if (!sketchTab) lookOrbit.x += dt * 12f;
            AnimateBlast();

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
