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
                ? spell.Name + "  |  " + spell.MovesText
                : info.DisplayName + "  |  " + info.MovementName;
            hint.text = spell == null ? info.CastHint
                : info.CastHint + "\n" + (rig.XRActive
                    ? "Wheel: grip, then X: elements   Y: spell book"
                    : "Wheel: " + (loco.Input.TabIsFireBomb ? "Shift + Tab" : "Tab") + ", then Q: elements   E: spell book");
            highlight = 1f;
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
                pos = rig.Head.TransformPoint(new Vector3(-0.17f, -0.15f, 0.42f));
            }
            Quaternion rot = Quaternion.LookRotation(pos - rig.Head.position, rig.XRActive ? Vector3.up : rig.Head.up);
            transform.SetPositionAndRotation(pos, rot);

            float s = (rig.XRActive ? 1f : 0.9f) * (1f + 0.15f * highlight);
            transform.localScale = Vector3.one * s;
            bool show = !loco.Wheel.IsOpen && !loco.Frozen; // hidden behind the wheel and while the Spell Creator is open
            if (title.gameObject.activeSelf != show)
            {
                title.gameObject.SetActive(show);
                hint.gameObject.SetActive(show);
                emblemHolder.gameObject.SetActive(show);
            }
            if (emblem != null) emblem.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.5f) * 8f * (0.3f + highlight));
        }
    }
}
