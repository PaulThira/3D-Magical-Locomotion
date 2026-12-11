using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The Spell Creator's BLAST tab: a small 3D shape editor in the style of Gravity Sketch. The shape you
    /// build around the figure is what you ride on V (right stick click) (<see cref="BlastRide"/>), like Water's wave:
    /// you stand on top of it, above the figure or on its middle (the gold disc shows where).
    ///
    ///   Primitives: Sphere, Cube, Cylinder, Cone, Torus - pick one, click in the stage to place it (1 m).
    ///   Select:     click a piece to select it, drag to move it on the drawing plane.
    ///   Tube:       draw a line: it becomes a solid tube.
    ///   Surface:    draw two lines: a sheet is stretched between them.
    ///   Selected:   Bigger / Smaller, Wider / Taller / Longer, Turn / Tilt / Roll (15 degrees), Duplicate,
    ///               Delete. Reverse (or hold Shift) makes the stretch and turn buttons go the other way.
    ///   Mirror:     new pieces get a copy on the other side of the middle.
    /// Units are metres around your feet (+Z = where you ride).
    /// </summary>
    public partial class SpellCreator
    {
        const float BlastViewScale = 0.11f;   // stage units per metre (the stage shows about 12 m)
        const int MaxBlastPieces = 60;
        const int MaxBlastPoints = 200;
        static readonly Vector2 DefaultBlastOrbit = new Vector2(135f, -20f);

        enum BlastTool { Place, Select, Tube, Surface }

        Transform blastView, blastPieces;
        GameObject blastGroup, blastMirrorMarker, riderMarker;
        bool riderMarkerDirty;
        TextMesh blastTitle, blastHelp, blastSelected, lookShapeSize;
        GameObject lookShapeGroup;
        GameObject vehiclePreview;
        Material vehicleMat;
        Texture2D previewGradient;
        Material blastMat, blastSelMat;
        readonly List<GameObject> blastObjects = new List<GameObject>();
        readonly List<Mesh> blastOwnedMeshes = new List<Mesh>();

        BlastTool blastTool = BlastTool.Place;
        int placeKind = BlastPiece.Sphere;
        int selected = -1;
        bool reverse;
        Vector2 blastOrbit = DefaultBlastOrbit;

        // A line being drawn (tube, or a surface rail), and a surface's first rail waiting for its second.
        List<Vector3> blastLive;
        LineRenderer blastLiveLine, pendingRailLine;
        List<Vector3> pendingRail;

        // Dragging the selected piece.
        bool dragging, dragMoved;
        Vector3 dragStartBrush, dragStartPos;

        bool OnBlastTab => tab == Tab.Blast;

        /// <summary>The trigger (Click) move: always the first element's basic move.</summary>
        string LiveBasicName(MagicElement first) => ElementMoves.Basic(first);
        string LiveBasicHow(MagicElement first) => ElementMoves.BasicHow(first);

        /// <summary>V's line as drawn right now: the 3D shape (or BLAST shape) ride, all elements merged; "" without one.</summary>
        string LiveShapeLine(CustomSpell spell) => !sketch.ReplacesTrigger ? ""
            : "SHAPE  " + CustomSpell.QuadSpecialKey + ": " + sketch.TriggerName + ", " + spell.AllWord
              + " elements merged - " + sketch.TriggerHow;

        /// <summary>What each element does in that ride (surface, Z, X, letting go), for this device.</summary>
        string LiveShapeRoles(CustomSpell spell) => !sketch.ReplacesTrigger ? ""
            : ShapeElements.RolesText(spell, player != null && player.Input.XRActive ? "L trigger" : "Z", player != null && player.Input.XRActive ? "R grip" : "X");

        // ================================================================== build

        void BuildBlastView()
        {
            blastView = new GameObject("Blast View").transform;
            blastView.SetParent(stage, false);
            blastView.localScale = Vector3.one * BlastViewScale;
            blastView.localPosition = new Vector3(0f, -0.08f, 0f);

            // The ground at your feet: a grid of 2 m squares, and an arrow where you ride.
            var grid = new Color(MagicPalette.Plum.r, MagicPalette.Plum.g, MagicPalette.Plum.b, 0.22f);
            for (int i = 0; i <= 4; i++)
            {
                float v = -4f + i * 2f;
                MagicBuild.SetPoints(MagicBuild.Line("Grid X", blastView, alpha, 0.0025f, grid), new[] { new Vector3(-4f, 0f, v), new Vector3(4f, 0f, v) });
                MagicBuild.SetPoints(MagicBuild.Line("Grid Z", blastView, alpha, 0.0025f, grid), new[] { new Vector3(v, 0f, -4f), new Vector3(v, 0f, 4f) });
            }
            MagicBuild.SetPoints(MagicBuild.Line("Ride", blastView, alpha, 0.007f, MagicPalette.Gold), new[] { new Vector3(0f, 0.02f, 0.6f), new Vector3(0f, 0.02f, 3.2f) });
            MagicBuild.SetPoints(MagicBuild.Line("Ride L", blastView, alpha, 0.007f, MagicPalette.Gold), new[] { new Vector3(-0.5f, 0.02f, 2.6f), new Vector3(0f, 0.02f, 3.2f) });
            MagicBuild.SetPoints(MagicBuild.Line("Ride R", blastView, alpha, 0.007f, MagicPalette.Gold), new[] { new Vector3(0.5f, 0.02f, 2.6f), new Vector3(0f, 0.02f, 3.2f) });

            // You, 1.8 m tall: the shape carries you with your feet here.
            var figureMat = MagicMaterials.Lit(MagicPalette.Mist);
            BlastPart(PrimitiveType.Capsule, "Body", new Vector3(0f, 0.75f, 0f), new Vector3(0.45f, 0.62f, 0.35f), figureMat);
            BlastPart(PrimitiveType.Sphere, "Head", new Vector3(0f, 1.6f, 0f), Vector3.one * 0.34f, figureMat);
            BlastPart(PrimitiveType.Sphere, "Facing", new Vector3(0f, 1.6f, 0.17f), Vector3.one * 0.09f, MagicMaterials.Lit(MagicPalette.Gold));

            var m = MagicBuild.Line("Mirror Plane", blastView, alpha, 0.004f, new Color(1f, 0.85f, 0.5f, 0.5f), false, true);
            MagicBuild.SetPoints(m, new[] { new Vector3(0f, -3f, -4f), new Vector3(0f, 3f, -4f), new Vector3(0f, 3f, 4f), new Vector3(0f, -3f, 4f) });
            blastMirrorMarker = m.gameObject;

            blastPieces = new GameObject("Pieces").transform;
            blastPieces.SetParent(blastView, false);
            // Where you will stand when riding: on top of the shape.
            riderMarker = MagicBuild.Primitive(PrimitiveType.Cylinder, "Rider Spot", blastView, Vector3.zero, new Vector3(0.7f, 0.04f, 0.7f), MagicMaterials.Lit(MagicPalette.Gold), false);
            MagicBuild.NoShadows(riderMarker);
            riderMarker.SetActive(false);
            blastMat = MagicMaterials.Lit(MagicPalette.SkyBlue, 0.5f);
            blastSelMat = MagicMaterials.Lit(MagicPalette.Gold, 0.5f);
            vehicleMat = MagicMaterials.Lit(new Color(1f, 1f, 1f, 0.3f), 0.8f);
            MagicMaterials.MakeTransparent(vehicleMat, false);
            blastView.gameObject.SetActive(false);
        }

        void BlastPart(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = MagicBuild.Primitive(type, name, blastView, pos, scale, mat, false);
            MagicBuild.NoShadows(go);
        }

        void BuildBlastTools()
        {
            Color ink = MagicPalette.Plum;
            Color soft = new Color(0.35f, 0.27f, 0.42f);
            blastGroup = Group("Blast");
            blastTitle = Text("Blast Title", new Vector2(1.09f, 0.56f), "", 0.0075f, ink, blastGroup.transform);
            blastTitle.fontStyle = FontStyle.Bold;

            System.Func<bool> on = () => OnBlastTab;
            Vector2 small = new Vector2(0.165f, 0.08f), wide = new Vector2(0.28f, 0.08f);
            for (int i = 0; i < 5; i++)
            {
                int kind = i;
                Btn(BlastPiece.KindNames[i], new Vector2(0.735f + i * 0.1775f, 0.465f), small, MagicPalette.Mint,
                    () => { blastTool = BlastTool.Place; placeKind = kind; CancelBlastLine(); RefreshAll(); },
                    on, () => blastTool == BlastTool.Place && placeKind == kind, 0.0042f);
            }
            float[] x3 = { 0.79f, 1.09f, 1.39f };
            Btn("Select", new Vector2(x3[0], 0.37f), wide, MagicPalette.SkyBlue, () => SetBlastTool(BlastTool.Select), on, () => blastTool == BlastTool.Select);
            Btn("Tube", new Vector2(x3[1], 0.37f), wide, MagicPalette.SkyBlue, () => SetBlastTool(BlastTool.Tube), on, () => blastTool == BlastTool.Tube);
            Btn("Surface", new Vector2(x3[2], 0.37f), wide, MagicPalette.SkyBlue, () => SetBlastTool(BlastTool.Surface), on, () => blastTool == BlastTool.Surface);

            blastSelected = Text("Selected", new Vector2(1.09f, 0.29f), "", 0.0052f, ink, blastGroup.transform);
            blastSelected.fontStyle = FontStyle.Bold;
            Btn("Bigger", new Vector2(x3[0], 0.215f), wide, MagicPalette.Butter, () => EditSelected(p => p.Scale *= 1.2f), on);
            Btn("Smaller", new Vector2(x3[1], 0.215f), wide, MagicPalette.Butter, () => EditSelected(p => p.Scale /= 1.2f), on);
            Btn("Duplicate", new Vector2(x3[2], 0.215f), wide, MagicPalette.Butter, DuplicateSelected, on);
            Btn("Wider", new Vector2(x3[0], 0.125f), wide, MagicPalette.Butter, () => EditSelected(p => p.Scale.x *= Grow), on);
            Btn("Taller", new Vector2(x3[1], 0.125f), wide, MagicPalette.Butter, () => EditSelected(p => p.Scale.y *= Grow), on);
            Btn("Longer", new Vector2(x3[2], 0.125f), wide, MagicPalette.Butter, () => EditSelected(p => p.Scale.z *= Grow), on);
            Btn("Turn", new Vector2(x3[0], 0.035f), wide, MagicPalette.Butter, () => EditSelected(p => Rotate(p, Vector3.up)), on);
            Btn("Tilt", new Vector2(x3[1], 0.035f), wide, MagicPalette.Butter, () => EditSelected(p => Rotate(p, Vector3.right)), on);
            Btn("Roll", new Vector2(x3[2], 0.035f), wide, MagicPalette.Butter, () => EditSelected(p => Rotate(p, Vector3.forward)), on);
            Btn("Reverse", new Vector2(x3[0], -0.055f), wide, MagicPalette.Lavender, () => reverse = !reverse, on, () => reverse);
            Btn("Delete", new Vector2(x3[1], -0.055f), wide, MagicPalette.Pink, DeleteSelected, on);
            Btn("Mirror", new Vector2(x3[2], -0.055f), wide, MagicPalette.Lavender, () => mirror = !mirror, on, () => mirror);
            Btn("Undo", new Vector2(x3[0], -0.145f), wide, MagicPalette.SkyBlue, Undo, on);
            Btn("Redo", new Vector2(x3[1], -0.145f), wide, MagicPalette.SkyBlue, Redo, on);
            Btn("Clear", new Vector2(x3[2], -0.145f), wide, MagicPalette.Peach, ClearBlast, on);
            Btn("Reset view", new Vector2(1.09f, -0.235f), new Vector2(0.88f, 0.08f), MagicPalette.Butter, () => { blastOrbit = DefaultBlastOrbit; depth = 0f; }, on);

            blastHelp = Text("Blast Help", new Vector2(0.68f, -0.3f), "", 0.0044f, soft, blastGroup.transform, TextAnchor.UpperLeft);
            blastHelp.alignment = TextAlignment.Left;
            blastGroup.SetActive(false);
            BuildLookShapeTools();
        }

        // ================================================================== tools

        /// <summary>Stretch factor of the stretch buttons: shrinks with Reverse or Shift held.</summary>
        float Grow => Backwards ? 1f / 1.2f : 1.2f;
        bool Backwards => reverse || (!player.Input.XRActive && player.Input.ModifierHeld);

        void Rotate(BlastPiece p, Vector3 axis)
        {
            var q = Quaternion.Euler(p.Euler) * Quaternion.AngleAxis(Backwards ? -15f : 15f, axis);
            p.Euler = q.eulerAngles;
        }

        void SetBlastTool(BlastTool t)
        {
            CancelBlastLine();
            blastTool = t;
            if (t == BlastTool.Surface) ShowStatus("Draw two lines: a surface stretches between them");
            RefreshAll();
        }

        void EditSelected(System.Action<BlastPiece> edit)
        {
            if (!HasSelection) { ShowStatus("Select a piece first (Select, then click it)"); return; }
            Snapshot();
            edit(sketch.Blast[selected]);
            var p = sketch.Blast[selected];
            p.Scale = new Vector3(Mathf.Clamp(p.Scale.x, 0.1f, 20f), Mathf.Clamp(p.Scale.y, 0.1f, 20f), Mathf.Clamp(p.Scale.z, 0.1f, 20f));
            player.Input.Haptic(true, 0.2f, 0.03f);
            RebuildBlast();
            RefreshAll();
        }

        bool HasSelection => selected >= 0 && selected < sketch.Blast.Count;

        void DuplicateSelected()
        {
            if (!HasSelection) { ShowStatus("Select a piece first (Select, then click it)"); return; }
            if (sketch.Blast.Count >= MaxBlastPieces) { ShowStatus("That's a lot of pieces - delete some first"); return; }
            Snapshot();
            var copy = sketch.Blast[selected].Copy();
            copy.Position += new Vector3(0.6f, 0f, 0.6f);
            sketch.Blast.Add(copy);
            selected = sketch.Blast.Count - 1;
            ShowStatus("Copied: drag it into place (Select)");
            RebuildBlast();
            RefreshAll();
        }

        void DeleteSelected()
        {
            if (!HasSelection) { ShowStatus("Select a piece first (Select, then click it)"); return; }
            Snapshot();
            sketch.Blast.RemoveAt(selected);
            selected = -1;
            player.Input.Haptic(true, 0.4f, 0.05f);
            RebuildBlast();
            RefreshAll();
        }

        void ClearBlast()
        {
            if (!sketch.HasBlast || sketch.HasVehicle) return;
            Snapshot();
            sketch.Blast.Clear();
            selected = -1;
            ShowStatus("Blast cleared");
            RebuildBlast();
            RefreshAll();
        }

        /// <summary>Adds a piece (and its mirror copy) and selects it.</summary>
        void AddPiece(BlastPiece p)
        {
            if (sketch.Blast.Count >= MaxBlastPieces) { ShowStatus("That's a lot of pieces - delete some first"); return; }
            Snapshot();
            sketch.Blast.Add(p);
            selected = sketch.Blast.Count - 1;
            if (mirror && Mathf.Abs(p.Position.x) > 0.15f && sketch.Blast.Count < MaxBlastPieces) sketch.Blast.Add(p.Mirrored());
            player.Input.Haptic(true, 0.35f, 0.05f);
            RebuildBlast();
            RefreshAll();
        }

        Vector3 BrushLocal => blastView.InverseTransformPoint(brushWorld);

        // ================================================================== pointer

        /// <summary>The trigger / click went down in the stage on the BLAST tab.</summary>
        void BlastPress()
        {
            Vector3 p = BrushLocal;
            switch (blastTool)
            {
                case BlastTool.Place:
                    AddPiece(new BlastPiece { Kind = placeKind, Position = p });
                    break;
                case BlastTool.Select:
                    selected = PieceUnderPointer();
                    if (HasSelection)
                    {
                        dragging = true;
                        dragMoved = false;
                        dragStartBrush = p;
                        dragStartPos = sketch.Blast[selected].Position;
                        player.Input.Haptic(true, 0.25f, 0.03f);
                    }
                    RebuildBlast();
                    RefreshAll();
                    break;
                default:
                    blastLive = new List<Vector3> { p };
                    blastLiveLine = MagicBuild.Line("Blast Line", blastView, alpha, 0.012f, MagicPalette.Plum);
                    MagicBuild.SetPoints(blastLiveLine, blastLive.ToArray());
                    break;
            }
        }

        /// <summary>Every frame on the BLAST tab: drags and draws while the trigger / click is held.</summary>
        void BlastHeld(bool primary)
        {
            if (dragging)
            {
                if (!primary || !HasSelection) { EndDrag(); return; }
                if (!brushInStage) return;
                Vector3 to = dragStartPos + (BrushLocal - dragStartBrush);
                if (!dragMoved && (to - dragStartPos).sqrMagnitude > 0.0025f)
                {
                    dragMoved = true;
                    Snapshot();
                }
                if (dragMoved)
                {
                    sketch.Blast[selected].Position = to;
                    if (selected < blastObjects.Count && blastObjects[selected] != null) blastObjects[selected].transform.localPosition = to;
                }
                return;
            }
            if (blastLive == null) return;
            if (!primary) { FinishBlastLine(); return; }
            if (!brushInStage || blastLive.Count >= MaxBlastPoints) return;
            Vector3 p = BrushLocal;
            if ((p - blastLive[blastLive.Count - 1]).magnitude < 0.08f) return;
            blastLive.Add(p);
            MagicBuild.SetPoints(blastLiveLine, blastLive.ToArray());
            if (Time.frameCount % 3 == 0) player.Input.Haptic(true, 0.05f, 0.02f);
        }

        void EndDrag()
        {
            dragging = false;
            RebuildBlast();
            RefreshAll();
        }

        void FinishBlastLine()
        {
            var line = blastLive;
            DropBlastLive();
            if (line == null || line.Count < 2) return;

            if (blastTool == BlastTool.Tube)
            {
                AddPiece(DrawnPiece(BlastPiece.Tube, line, null));
                return;
            }
            // Surface: the first line waits for the second.
            if (pendingRail == null)
            {
                pendingRail = line;
                pendingRailLine = MagicBuild.Line("Rail", blastView, alpha, 0.012f, MagicPalette.Gold);
                MagicBuild.SetPoints(pendingRailLine, line.ToArray());
                ShowStatus("Now draw the second line");
                return;
            }
            var first = pendingRail;
            CancelBlastLine();
            AddPiece(DrawnPiece(BlastPiece.Surface, first, line));
        }

        /// <summary>A tube or surface from drawn lines: its pivot in their middle, the points around it.</summary>
        static BlastPiece DrawnPiece(int kind, List<Vector3> a, List<Vector3> b)
        {
            Vector3 c = Vector3.zero;
            int n = 0;
            foreach (var p in a) { c += p; n++; }
            if (b != null) foreach (var p in b) { c += p; n++; }
            c /= Mathf.Max(1, n);
            var piece = new BlastPiece { Kind = kind, Position = c };
            foreach (var p in a) piece.Points.Add(p - c);
            if (b != null) foreach (var p in b) piece.Points2.Add(p - c);
            return piece;
        }

        void DropBlastLive()
        {
            if (blastLiveLine != null) Destroy(blastLiveLine.gameObject);
            blastLiveLine = null;
            blastLive = null;
        }

        /// <summary>Drops a line being drawn and a surface's waiting first line.</summary>
        void CancelBlastLine()
        {
            DropBlastLive();
            if (pendingRailLine != null) Destroy(pendingRailLine.gameObject);
            pendingRailLine = null;
            pendingRail = null;
            dragging = false;
        }

        /// <summary>The piece the pointer is over (nearest along the ray), or -1.</summary>
        int PieceUnderPointer()
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < blastObjects.Count; i++)
            {
                var go = blastObjects[i];
                if (go == null) continue;
                var r = go.GetComponent<Renderer>();
                if (r != null && r.bounds.IntersectRay(pointerRay, out float d) && d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        // ================================================================== view

        /// <summary>One object per piece, in the stage; the selected one in gold.</summary>
        void RebuildBlast()
        {
            if (blastPieces == null) return;
            foreach (var go in blastObjects) if (go != null) Destroy(go);
            blastObjects.Clear();
            foreach (var m in blastOwnedMeshes) if (m != null) Destroy(m);
            blastOwnedMeshes.Clear();
            if (selected >= sketch.Blast.Count) selected = -1;

            var colourEl = slots[0];
            Color c = colourEl != null ? Color.Lerp(ElementDatabase.Get(colourEl.Value).Color, Color.white, 0.15f) : MagicPalette.SkyBlue;
            MagicMaterials.SetColor(blastMat, c);
            // The 3D shape preview: every picked element's colour as a gradient, as solid as in the game.
            var picked = new System.Collections.Generic.List<Color>();
            foreach (var e in slots) if (e != null) picked.Add(ElementDatabase.Get(e.Value).Color);
            if (picked.Count == 0) picked.Add(c);
            previewGradient = SpellColours.Texture(picked.ToArray(), previewGradient);
            MagicMaterials.SetColor(vehicleMat, new Color(1f, 1f, 1f, VehicleRide.ShellAlpha));
            SpellColours.UseGradient(vehicleMat, previewGradient);
            RebuildVehiclePreview(); // undo, redo and loading a spell change the vehicle too

            for (int i = 0; i < sketch.Blast.Count; i++)
            {
                var p = sketch.Blast[i];
                var mesh = BlastMesh.PieceMesh(p, out bool owned);
                if (owned && mesh != null) blastOwnedMeshes.Add(mesh);
                var go = new GameObject(BlastPiece.KindNames[Mathf.Clamp(p.Kind, 0, 6)]);
                go.transform.SetParent(blastPieces, false);
                go.transform.localPosition = p.Position;
                go.transform.localRotation = Quaternion.Euler(p.Euler);
                go.transform.localScale = p.Scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = i == selected ? blastSelMat : blastMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                blastObjects.Add(go);
            }
            PlaceRiderMarker();
        }

        /// <summary>The gold disc where you will stand when riding (see <see cref="BlastMesh.RiderSpot"/>).</summary>
        void PlaceRiderMarker()
        {
            if (riderMarker == null) return;
            riderMarker.SetActive(sketch.HasBlast && !sketch.HasVehicle); // a vehicle replaces the wave ride
            if (!sketch.HasBlast || sketch.HasVehicle) return;
            // Building the whole shape and scanning it is the costly part: only when the BLAST tab shows it.
            if (!OnBlastTab) { riderMarkerDirty = true; return; }
            riderMarkerDirty = false;
            var whole = BlastMesh.Build(sketch.Blast);
            riderMarker.transform.localPosition = BlastMesh.RiderSpot(whole) + Vector3.up * 0.03f;
            Destroy(whole);
        }

        void RefreshBlastTexts()
        {
            if (blastTitle == null) return;
            blastTitle.text = "BLAST SHAPE  (" + sketch.Blast.Count + " pieces)";
            blastSelected.text = HasSelection
                ? "SELECTED: " + BlastPiece.KindNames[Mathf.Clamp(sketch.Blast[selected].Kind, 0, 6)].ToUpperInvariant()
                : "SELECTED: none";
            lookShapeSize.text = sketch.HasVehicle ? "size " + sketch.VehicleScale.ToString("0.0") + "x" : "no shape yet";
            if (shapeList != null)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 1; i < SpellSketch.VehicleLabels.Length; i++)
                {
                    bool chosen = sketch.HasVehicle && sketch.Vehicle == i;
                    sb.Append(chosen ? "> " : "   ").Append(SpellSketch.VehicleLabels[i].ToUpperInvariant()).Append(" - ")
                      .Append(SpellSketch.VehicleMoves[i]).Append(chosen ? "  (yours)" : "").Append('\n');
                }
                sb.Append('\n').Append(sketch.HasVehicle
                    ? Wrap(SpellSketch.VehicleHow[sketch.Vehicle] + ".", 50)
                    : "None: no shape, V rides your BLAST shape if\nyou built one.");
                shapeList.text = sb.ToString();
            }
            blastHelp.text = (sketch.HasVehicle
                    ? "Your SHAPE tab has a 3D " + SpellSketch.VehicleLabels[sketch.Vehicle].ToLowerInvariant() + ": its ride\n("
                        + SpellSketch.VehicleMoves[sketch.Vehicle] + ") is on V instead of this one.\n\n"
                    : "You ride standing on top of the shape, on the\ngold disc. Hold V (right stick click) to ride it\nlike a wave, all elements merged.\n\n")
                + (player != null && player.Input.XRActive
                    ? "Trigger: place / select + drag / draw.\nReverse: shrink and turn the other way."
                    : "Click: place / select + drag / draw.\nShift + a button (or Reverse): shrink / turn back.\nDelete: delete the selected piece.");
        }

        // ================================================================== LOOK: 3D shapes

        /// <summary>
        /// The SHAPE tab: a sphere, capsule, tube or disc around the figure, part of the spell's
        /// look. Each one is also a way to travel, on V (see <see cref="VehicleRide"/>).
        /// </summary>
        void BuildLookShapeTools()
        {
            Color ink = MagicPalette.Plum;
            lookShapeGroup = Group("Look Shapes");
            System.Func<bool> onLook = () => tab == Tab.Shape;
            // The SHAPE tab: every 3D shape on one card, and under it what each one does.
            Card("Shape Card", new Vector2(1.09f, ShapeCardY), new Vector2(0.96f, 0.44f), 0.05f,
                Color.Lerp(MagicPalette.Butter, Color.white, 0.25f), -0.004f, lookShapeGroup.transform);
            Text("Shape Label", new Vector2(1.09f, ShapeCardY + 0.17f), "3D SHAPES  -  ride one on V", 0.0078f, ink, lookShapeGroup.transform).fontStyle = FontStyle.Bold;
            // Every shape and its ride, the chosen one marked.
            shapeList = Text("Shape List", new Vector2(0.64f, ShapeCardY - 0.25f), "", 0.0046f, MagicPalette.Plum, lookShapeGroup.transform, TextAnchor.UpperLeft);
            shapeList.alignment = TextAlignment.Left;
            // Two rows of three: None / Sphere / Capsule, then Tube / Disc / Cube.
            float[] cols = { 0.78f, 1.09f, 1.40f };
            for (int i = 0; i < SpellSketch.VehicleLabels.Length; i++)
            {
                int v = i;
                Btn(SpellSketch.VehicleLabels[i], new Vector2(cols[i % 3], ShapeCardY + (i < 3 ? 0.075f : -0.035f)), new Vector2(0.29f, 0.1f), MagicPalette.Peach,
                    () => SetVehicle(v), onLook, () => sketch.Vehicle == v || (v == 0 && !sketch.HasVehicle), 0.0072f);
            }
            Btn("Smaller", new Vector2(cols[0], ShapeCardY - 0.145f), new Vector2(0.29f, 0.08f), MagicPalette.Butter, () => ResizeVehicle(1f / 1.2f), () => tab == Tab.Shape && sketch.HasVehicle, null, 0.0062f);
            lookShapeSize = Text("Shape Size", new Vector2(cols[1], ShapeCardY - 0.145f), "", 0.006f, ink, lookShapeGroup.transform);
            Btn("Bigger", new Vector2(cols[2], ShapeCardY - 0.145f), new Vector2(0.29f, 0.08f), MagicPalette.Butter, () => ResizeVehicle(1.2f), () => tab == Tab.Shape && sketch.HasVehicle, null, 0.0062f);
            lookShapeGroup.SetActive(false);
        }

        /// <summary>Picks the look's 3D shape (0 = none), and with it V's ride.</summary>
        void SetVehicle(int v)
        {
            if (sketch.Vehicle == v) return;
            Snapshot();
            sketch.Vehicle = v;
            if (sketch.VehicleSize <= 0.01f) sketch.VehicleSize = 1f;
            ShowStatus(v == SpellSketch.NoVehicle
                ? "No 3D shape" + (sketch.HasBlast ? ": V rides your BLAST shape" : "")
                : "A " + SpellSketch.VehicleLabels[v].ToLowerInvariant() + ": V is now " + SpellSketch.VehicleMoves[v] + ", all elements merged");
            player.Input.Haptic(true, 0.35f, 0.05f);
            RebuildBlast(); // the preview, and the gold disc goes or comes back
            RefreshAll();
        }

        void ResizeVehicle(float factor)
        {
            if (!sketch.HasVehicle) { ShowStatus("Pick a vehicle first"); return; }
            Snapshot();
            sketch.VehicleSize = Mathf.Clamp(sketch.VehicleScale * factor, 0.5f, 2.5f);
            player.Input.Haptic(true, 0.2f, 0.03f);
            RebuildVehiclePreview();
            RefreshAll();
        }

        /// <summary>The biggest shape (in metres) the stage shows at full size; bigger ones zoom the stage out.</summary>
        const float PreviewFitMetres = 2.2f;

        /// <summary>The look's 3D shape around the figure in the LOOK view, at its riding size.</summary>
        void RebuildVehiclePreview()
        {
            if (vehiclePreview != null) Destroy(vehiclePreview);
            vehiclePreview = null;
            if (lookView != null) lookView.localScale = Vector3.one * LookViewScale;
            if (lookView == null || !sketch.HasVehicle) return;
            float s = sketch.VehicleScale;
            // A big shape (or a big size) would fill the stage, the camera ending up inside it: the stage zooms out
            // instead, the figure and the drawn look with it, so the whole shape stays in view.
            float biggest = sketch.Vehicle == SpellSketch.Ball ? 2.6f : sketch.Vehicle == SpellSketch.Pod ? 2f
                : sketch.Vehicle == SpellSketch.Tunnel ? 2.8f : sketch.Vehicle == SpellSketch.Lift ? 2.2f : 1.7f;
            lookView.localScale = Vector3.one * LookViewScale * Mathf.Min(1f, PreviewFitMetres / (biggest * s));
            vehiclePreview = new GameObject("Vehicle Preview");
            var t = vehiclePreview.transform;
            t.SetParent(lookView, false);
            t.localScale = Vector3.one / SpellSketch.LookWorldScale; // the look view counts in your heights, the shape in metres
            switch (sketch.Vehicle)
            {
                case SpellSketch.Ball:
                    PreviewPart(PrimitiveType.Sphere, t, new Vector3(0f, 1.3f * s, 0f), Vector3.one * 2.6f * s, Quaternion.identity);
                    break;
                case SpellSketch.Pod:
                    PreviewPart(PrimitiveType.Capsule, t, new Vector3(0f, 0.9f, 0f), new Vector3(2f * s, 1.6f * s, 2f * s), Quaternion.Euler(90f, 0f, 0f));
                    break;
                case SpellSketch.Tunnel:
                    // The first stretch of the tube, from your body toward where you look.
                    PreviewPart(PrimitiveType.Cylinder, t, new Vector3(0f, 0.9f, 0.4f * s), new Vector3(2.8f * s, 0.8f * s, 2.8f * s), Quaternion.Euler(90f, 0f, 0f)); // short and centred, so it stays in the stage
                    break;
                case SpellSketch.Lift:
                    PreviewPart(PrimitiveType.Cube, t, new Vector3(0f, 1.1f * s, 0f), new Vector3(1.8f * s, 2.2f * s, 1.8f * s), Quaternion.identity);
                    break;
                default:
                    PreviewPart(PrimitiveType.Cylinder, t, new Vector3(0f, -0.06f, 0f), new Vector3(1.7f * s, 0.035f, 1.7f * s), Quaternion.identity);
                    break;
            }
        }

        void PreviewPart(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = MagicBuild.Primitive(type, "Vehicle", parent, pos, scale, vehicleMat, false);
            go.transform.localRotation = rot;
            MagicBuild.NoShadows(go);
        }

        void AnimateBlast()
        {
            if (blastView == null) return;
            blastMirrorMarker.SetActive(OnBlastTab && mirror);
            if (lookShapeGroup != null) lookShapeGroup.SetActive(tab == Tab.Shape);
            if (riderMarkerDirty && OnBlastTab) PlaceRiderMarker();
        }
    }
}
