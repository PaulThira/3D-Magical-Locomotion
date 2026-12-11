using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Small "wrist charm" showing the active element: its emblem plus name, movement and what the
    /// trigger does. Sits above the left wrist in XR and in the lower-left of the view on desktop.
    /// Flares up for a few seconds after every switch, then calms down.
    /// </summary>
    [DefaultExecutionOrder(30)]
    public class ElementHud : MonoBehaviour
    {
        PlayerRig rig;
        MagicLocomotion loco;
        Transform emblemHolder;
        GameObject emblem;
        TextMesh title, hint;
        // A light plate behind the text, so it reads on any background (bright snow or a night sky).
        Transform plate;
        Material alpha;
        float highlight;

        public void Init(PlayerRig playerRig, MagicLocomotion locomotion)
        {
            rig = playerRig;
            loco = locomotion;
            alpha = MagicMaterials.Alpha();

            emblemHolder = new GameObject("Emblem").transform;
            emblemHolder.SetParent(transform, false);
            emblemHolder.localPosition = new Vector3(-0.045f, 0f, 0f);

            title = MagicBuild.Text("Title", transform, "", 0.0024f, MagicPalette.Plum, TextAnchor.MiddleLeft);
            title.transform.localPosition = new Vector3(-0.012f, 0.008f, 0f);
            hint = MagicBuild.Text("Hint", transform, "", 0.0013f, new Color(0.3f, 0.25f, 0.35f), TextAnchor.MiddleLeft);
            hint.transform.localPosition = new Vector3(-0.012f, -0.012f, 0f);

            var plateGo = MagicBuild.Primitive(PrimitiveType.Quad, "Plate", transform, new Vector3(0f, 0f, 0.002f), Vector3.one,
                MagicMaterials.Unlit(new Color(1f, 0.97f, 1f, 0.82f)), false);
            MagicMaterials.MakeTransparent(plateGo.GetComponent<Renderer>().sharedMaterial, false);
            MagicBuild.NoShadows(plateGo);
            plate = plateGo.transform;

            loco.ElementChanged += OnChanged;
            OnChanged(loco.Current);
        }

        void OnDestroy()
        {
            if (loco != null) loco.ElementChanged -= OnChanged;
        }

        void OnChanged(MagicElement e)
        {
            var info = loco.CurrentInfo;
            var spell = loco.ActiveSpell;
            if (emblem != null) Destroy(emblem);
            emblem = spell != null
                ? SpellEmblem.Build(emblemHolder, spell, 0.022f, 0.006f, alpha, 0.6f)
                : ElementEmblem.Build(emblemHolder, info, 0.022f, 0.006f, alpha, 0.6f);
            title.text = spell != null
                ? spell.Name + (spell.HasShapeRide ? "  |  V: " + spell.ShapeRideName : "")
                : info.DisplayName + "  |  " + info.MovementName;
            // A spell's full how-to is long (it is on the Spell Creator's card): here just its first buttons.
            hint.text = (spell == null ? Wrap(info.CastHint.Replace("   |   ", "\n"), 78) : Brief(info.CastHint, 3, 72))
                + (spell == null ? "" : "\n" + (rig.XRActive
                    ? "Wheel: grip, then X: elements   Y: spell book"
                    : "Wheel: " + (loco.Input.TabIsFireBomb ? "Shift + Tab" : "Tab") + ", then Q: elements   E: spell book"));
            highlight = 1f;
            FitPlate();
        }

        /// <summary>The first <paramref name="lines"/> parts of a "   |   "-joined how-to, each cut to <paramref name="width"/> characters.</summary>
        static string Brief(string text, int lines, int width)
        {
            var parts = text.Split(new[] { "   |   " }, System.StringSplitOptions.RemoveEmptyEntries);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Length && i < lines; i++)
            {
                string p = parts[i].Trim();
                if (p.Length > width) p = p.Substring(0, width - 3).TrimEnd() + "...";
                if (i > 0) sb.Append('\n');
                sb.Append(p);
            }
            return sb.ToString();
        }

        /// <summary>Line breaks at spaces, so no line is longer than <paramref name="width"/> characters.</summary>
        static string Wrap(string text, int width)
        {
            var sb = new System.Text.StringBuilder();
            foreach (string line in text.Split('\n'))
            {
                int col = 0;
                foreach (string word in line.Split(' '))
                {
                    if (col > 0 && col + word.Length > width) { sb.Append('\n'); col = 0; }
                    else if (col > 0) { sb.Append(' '); col++; }
                    sb.Append(word);
                    col += word.Length;
                }
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }

        /// <summary>Sizes the plate to the emblem and both texts (in the HUD's own space).</summary>
        void FitPlate()
        {
            if (plate == null) return;
            // Measured with the HUD upright and unscaled, so the world bounds are its own.
            Quaternion rot = transform.rotation;
            Vector3 scale = transform.localScale;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            Bounds b = new Bounds(emblemHolder.localPosition, Vector3.one * 0.05f);
            foreach (var t in new[] { title, hint })
            {
                var r = t.GetComponent<Renderer>();
                if (r == null) continue;
                Bounds w = r.bounds;
                b.Encapsulate(transform.InverseTransformPoint(w.min));
                b.Encapsulate(transform.InverseTransformPoint(w.max));
            }
            plate.localPosition = new Vector3(b.center.x, b.center.y, 0.002f);
            plate.localScale = new Vector3(b.size.x + 0.016f, b.size.y + 0.012f, 1f);
            transform.rotation = rot;
            transform.localScale = scale;
        }

        void LateUpdate()
        {
            if (rig == null) return;
            highlight = Mathf.MoveTowards(highlight, 0f, Time.deltaTime / 4f);

            Vector3 pos;
            if (rig.XRActive)
            {
                pos = rig.LeftHand.position + Vector3.up * 0.09f;
            }
            else
            {
                pos = rig.Head.TransformPoint(new Vector3(-0.2f, -0.14f, 0.42f));
            }
            // On desktop flat to the screen (not turned toward the eye, which looked tilted); in XR it faces you.
            Quaternion rot = rig.XRActive ? Quaternion.LookRotation(pos - rig.Head.position, Vector3.up) : rig.Head.rotation;
            transform.SetPositionAndRotation(pos, rot);

            float s = 0.95f * (1f + 0.1f * highlight);
            transform.localScale = Vector3.one * s;
            bool show = !loco.Wheel.IsOpen && !loco.Frozen; // hidden behind the wheel and while the Spell Creator is open
            if (title.gameObject.activeSelf != show)
            {
                title.gameObject.SetActive(show);
                hint.gameObject.SetActive(show);
                emblemHolder.gameObject.SetActive(show);
                plate.gameObject.SetActive(show);
                if (show) FitPlate();
            }
            if (emblem != null) emblem.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.5f) * 8f * (0.3f + highlight));
        }
    }
}
