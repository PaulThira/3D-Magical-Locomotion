using System;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The magic wheel from the painting: eight element discs on a silver ring with gold dashes,
    /// spokes running to a Vitruvian figure in the centre.
    ///
    /// XR: appears above the left hand while the left grip is held. Choose by tilting the left
    /// thumbstick toward a disc, or by touching a disc with the tip of the staff. Release to cast.
    /// Desktop: hold Tab, move the mouse toward a disc, release.
    /// Tapping grip / Tab instead keeps the wheel open until the next press (see MagicInput).
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class MagicWheel : MonoBehaviour
    {
        const float Radius = 0.16f;
        const float DiscRadius = 0.045f;
        const float DiscThickness = 0.012f;

        public bool IsOpen { get; private set; }
        public int Hovered { get; private set; } = -1;
        public event Action<int> HoverChanged;

        PlayerRig rig;
        MagicInput input;
        Transform staffTip;
        Transform content;

        sealed class Disc
        {
            public Transform Root;
            public Vector3 BasePos;
            public GameObject Halo;
            public float Hover;
            public ElementInfo Info;
        }

        Disc[] discs;
        LineRenderer[] figureLines;
        LineRenderer currentMarker;
        GameObject centreGlow;
        TextMesh title, subtitle, hint;
        int current;
        float open;
        bool placed;
        Color figureColor = MagicPalette.Silver;

        public void Init(PlayerRig playerRig, MagicInput magicInput, Transform tip)
        {
            rig = playerRig;
            input = magicInput;
            staffTip = tip;
            Build();
            content.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            content = new GameObject("Wheel Content").transform;
            content.SetParent(transform, false);

            var alpha = MagicMaterials.Alpha();
            var additive = MagicMaterials.Additive();

            // Soft painted backplate.
            MagicBuild.Disc("Backplate", content, Radius + DiscRadius + 0.035f,
                new Color(MagicPalette.Cream.r, MagicPalette.Cream.g, MagicPalette.Cream.b, 0.72f),
                new Color(MagicPalette.Lavender.r, MagicPalette.Lavender.g, MagicPalette.Lavender.b, 0.35f), alpha, 64, 0.004f);

            // Silver ring with beige dashes between the discs.
            var ring = MagicBuild.Line("Ring", content, alpha, 0.007f, MagicPalette.Silver, false, true);
            MagicBuild.SetPoints(ring, MagicBuild.Circle(Radius, 96, 0.001f));
            for (int i = 0; i < ElementDatabase.Count; i++)
            {
                var dash = MagicBuild.Line("Dash " + i, content, alpha, 0.009f, ElementDatabase.Hex(0xD8C49A));
                MagicBuild.SetPoints(dash, MagicBuild.Circle(Radius, 6, -0.001f, 22.5f + 45f * i - 6f, 12f));
            }

            // Spokes to the centre figure, each with a small dash.
            for (int i = 0; i < ElementDatabase.Count; i++)
            {
                Vector3 dir = DirFor(i);
                var spoke = MagicBuild.Line("Spoke " + i, content, alpha, 0.0022f, MagicPalette.Plum);
                MagicBuild.SetPoints(spoke, new[] { dir * 0.05f, dir * (Radius - DiscRadius) });
                var dash = MagicBuild.Line("Spoke Dash " + i, content, alpha, 0.006f, ElementDatabase.Hex(0xD8C49A));
                MagicBuild.SetPoints(dash, new[] { dir * 0.085f + Vector3.back * 0.001f, dir * 0.1f + Vector3.back * 0.001f });
            }

            centreGlow = MagicBuild.Disc("Centre Glow", content, 0.075f, new Color(1, 1, 1, 0.0f), new Color(1, 1, 1, 0f), additive, 32, -0.002f);
            BuildFigure(alpha);

            discs = new Disc[ElementDatabase.Count];
            for (int i = 0; i < ElementDatabase.Count; i++) discs[i] = BuildDisc(i, alpha, additive);

            currentMarker = MagicBuild.Line("Current Marker", content, additive, 0.004f, MagicPalette.Gold, false, true);
            MagicBuild.SetPoints(currentMarker, MagicBuild.Circle(DiscRadius * 1.42f, 48));

            float y = -(Radius + DiscRadius + 0.05f);
            title = MagicBuild.Text("Title", content, "", 0.0042f, MagicPalette.Plum);
            title.transform.localPosition = new Vector3(0, y, -0.002f);
            subtitle = MagicBuild.Text("Subtitle", content, "", 0.0026f, MagicPalette.Plum);
            subtitle.transform.localPosition = new Vector3(0, y - 0.032f, -0.002f);
            hint = MagicBuild.Text("Hint", content, "", 0.0019f, new Color(0.3f, 0.25f, 0.35f));
            hint.transform.localPosition = new Vector3(0, y - 0.056f, -0.002f);
        }

        Disc BuildDisc(int i, Material alpha, Material additive)
        {
            var info = ElementDatabase.Get(i);
            var d = new Disc { Info = info, BasePos = DirFor(i) * Radius };
            d.Root = new GameObject(info.DisplayName).transform;
            d.Root.SetParent(content, false);
            d.Root.localPosition = d.BasePos;

            d.Halo = MagicBuild.Disc("Halo", d.Root, DiscRadius * 1.9f, Color.clear, Color.clear, additive, 40, 0.004f);
            ElementEmblem.Build(d.Root, info, DiscRadius, DiscThickness, alpha);
            return d;
        }

        void BuildFigure(Material mat)
        {
            const float w = 0.0065f;
            var head = MagicBuild.Line("Figure Head", content, mat, w, figureColor, false, true);
            MagicBuild.SetPoints(head, MagicBuild.Circle(0.011f, 20, -0.002f));
            head.transform.localPosition = new Vector3(0, 0.034f, 0);

            var body = MagicBuild.Line("Figure Body", content, mat, w * 1.3f, figureColor);
            MagicBuild.SetPoints(body, new[] { new Vector3(0, 0.022f, -0.002f), new Vector3(0, -0.012f, -0.002f) });
            var arms = MagicBuild.Line("Figure Arms", content, mat, w, figureColor);
            MagicBuild.SetPoints(arms, new[] { new Vector3(-0.038f, 0.02f, -0.002f), new Vector3(0, 0.013f, -0.002f), new Vector3(0.038f, 0.02f, -0.002f) });
            var legs = MagicBuild.Line("Figure Legs", content, mat, w, figureColor);
            MagicBuild.SetPoints(legs, new[] { new Vector3(-0.022f, -0.05f, -0.002f), new Vector3(0, -0.012f, -0.002f), new Vector3(0.022f, -0.05f, -0.002f) });
            var circle = MagicBuild.Line("Figure Circle", content, mat, 0.0018f, new Color(0.55f, 0.55f, 0.65f, 0.6f), false, true);
            MagicBuild.SetPoints(circle, MagicBuild.Circle(0.056f, 48, -0.001f));

            figureLines = new[] { head, body, arms, legs };
        }

        /// <summary>Clockwise from the top, as seen by the user.</summary>
        static Vector3 DirFor(int i)
        {
            float a = i * 45f * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
        }

        // ------------------------------------------------------------------ API

        public void Open(int currentIndex)
        {
            IsOpen = true;
            current = currentIndex;
            Hovered = -1;
            input.WheelHasChoice = false;
            placed = false;
            content.gameObject.SetActive(true);
            RefreshLabels();
        }

        /// <summary>Closes the wheel and returns the chosen element index, or -1.</summary>
        public int Close()
        {
            IsOpen = false;
            input.WheelHasChoice = false;
            return Hovered;
        }

        public void SetCurrent(int index) => current = index;

        // ------------------------------------------------------------------ update

        void LateUpdate()
        {
            if (content == null) return;
            float dt = Time.deltaTime;
            open = Mathf.MoveTowards(open, IsOpen ? 1f : 0f, dt / (IsOpen ? 0.18f : 0.12f));
            if (open <= 0f && !IsOpen)
            {
                if (content.gameObject.activeSelf) content.gameObject.SetActive(false);
                return;
            }

            Place(dt);

            float e = MagicBuild.Smooth01(open);
            float baseScale = rig.XRActive ? 1f : 0.85f;
            content.localScale = Vector3.one * Mathf.Max(0.001f, e * baseScale);
            content.localRotation = Quaternion.Euler(0f, 0f, (1f - e) * -50f);

            if (IsOpen) UpdateHover();
            Animate(dt);
        }

        void Place(float dt)
        {
            Vector3 head = rig.Head.position;
            Vector3 targetPos;
            if (rig.XRActive)
            {
                Vector3 hand = rig.LeftHand.position;
                Vector3 away = hand - head;
                away.y = 0f;
                away = away.sqrMagnitude > 0.0001f ? away.normalized : rig.Head.forward;
                targetPos = hand + away * 0.06f + Vector3.up * 0.16f;
            }
            else
            {
                targetPos = head + rig.Head.forward * 0.55f;
            }

            Quaternion targetRot = Quaternion.LookRotation(targetPos - head, Vector3.up);
            if (!placed)
            {
                transform.SetPositionAndRotation(targetPos, targetRot);
                placed = true;
            }
            else
            {
                float k = MagicBuild.ExpLerp(18f, dt);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPos, k), Quaternion.Slerp(transform.rotation, targetRot, k));
            }
        }

        void UpdateHover()
        {
            int next = Hovered;
            Vector2 p = input.WheelPointer;
            if (p.magnitude > 0.45f)
            {
                float angle = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg; // 0 = up, clockwise positive
                next = ElementDatabase.Mod(Mathf.RoundToInt(angle / 45f), ElementDatabase.Count);
            }
            else if (rig.XRActive && staffTip != null)
            {
                // Touch a disc with the staff tip.
                Vector3 local = content.InverseTransformPoint(staffTip.position);
                if (Mathf.Abs(local.z) < 0.09f)
                {
                    float best = DiscRadius * 1.7f;
                    for (int i = 0; i < discs.Length; i++)
                    {
                        float dist = Vector2.Distance(local, discs[i].BasePos);
                        if (dist < best) { best = dist; next = i; }
                    }
                }
            }

            input.WheelHasChoice = next >= 0;
            if (next != Hovered)
            {
                Hovered = next;
                if (Hovered >= 0)
                {
                    input.Haptic(false, 0.25f, 0.03f);
                    input.Haptic(true, 0.12f, 0.02f);
                }
                RefreshLabels();
                HoverChanged?.Invoke(Hovered);
            }
        }

        void Animate(float dt)
        {
            float t = Time.time;
            for (int i = 0; i < discs.Length; i++)
            {
                var d = discs[i];
                d.Hover = Mathf.MoveTowards(d.Hover, i == Hovered ? 1f : 0f, dt * 8f);
                float h = MagicBuild.Smooth01(d.Hover);
                float bob = Mathf.Sin(t * 2f + i) * 0.0015f;
                d.Root.localPosition = d.BasePos * (1f + 0.06f * h) + new Vector3(0, bob, -0.025f * h);
                d.Root.localScale = Vector3.one * (1f + 0.3f * h);
                Color g = d.Info.GlowColor;
                MagicBuild.SetDiscColors(d.Halo, new Color(g.r, g.g, g.b, 0.85f * h + (i == current ? 0.25f : 0f)), new Color(g.r, g.g, g.b, 0f));
            }

            // Gold marker orbits the active element.
            var cur = discs[current];
            currentMarker.transform.localPosition = cur.Root.localPosition + Vector3.back * 0.002f;
            currentMarker.transform.localScale = cur.Root.localScale;
            currentMarker.transform.localRotation = Quaternion.Euler(0, 0, -t * 60f);
            float pulse = 0.65f + 0.35f * Mathf.Sin(t * 4f);
            MagicBuild.SetLineColor(currentMarker, new Color(MagicPalette.Gold.r, MagicPalette.Gold.g, MagicPalette.Gold.b, pulse));

            // The figure takes on the colour of the element being considered.
            Color target = Hovered >= 0 ? discs[Hovered].Info.Color : MagicPalette.Silver;
            figureColor = Color.Lerp(figureColor, target, MagicBuild.ExpLerp(10f, dt));
            foreach (var lr in figureLines) MagicBuild.SetLineColor(lr, figureColor);
            Color glow = Hovered >= 0 ? discs[Hovered].Info.GlowColor : Color.white;
            MagicBuild.SetDiscColors(centreGlow, new Color(glow.r, glow.g, glow.b, Hovered >= 0 ? 0.5f : 0.15f), new Color(glow.r, glow.g, glow.b, 0f));
        }

        void RefreshLabels()
        {
            var info = ElementDatabase.Get(Hovered >= 0 ? Hovered : current);
            title.text = info.DisplayName.ToUpperInvariant();
            title.color = Color.Lerp(info.Color, MagicPalette.Plum, info.Element == MagicElement.Light || info.Element == MagicElement.Air ? 0.6f : 0.15f);
            subtitle.text = info.MovementName + "  -  " + info.Description;
            hint.text = Hovered >= 0 ? info.CastHint : (rig.XRActive ? "Tilt the stick or touch a disc with your staff, then release (or tap) grip" : "Move the mouse toward an element, then release (or tap) Tab");
        }
    }
}
