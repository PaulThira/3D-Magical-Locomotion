using System.Collections.Generic;
using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The LOOK of the equipped spell: the lines drawn around the figure in the Spell Creator, at your size,
    /// glowing around you in the second element's colour while you cast (and during the special move).
    /// </summary>
    [DefaultExecutionOrder(40)]
    public class SpellAura : MonoBehaviour
    {
        PlayerRig rig;
        MagicLocomotion loco;
        Material mat;
        readonly List<LineRenderer> lines = new List<LineRenderer>();
        Color colour = Color.white;
        float shown;

        public void Init(PlayerRig playerRig, MagicLocomotion locomotion)
        {
            rig = playerRig;
            loco = locomotion;
            mat = MagicMaterials.Additive();
            loco.ElementChanged += OnChanged;
            OnChanged(loco.Current);
        }

        void OnDestroy()
        {
            if (loco != null) loco.ElementChanged -= OnChanged;
        }

        void OnChanged(MagicElement _)
        {
            foreach (var l in lines) if (l != null) Destroy(l.gameObject);
            lines.Clear();
            var spell = loco.ActiveSpell;
            var sketch = spell?.Sketch;
            if (sketch == null || !sketch.HasLook) return;

            colour = ElementDatabase.Get(spell.SpecialSecond).GlowColor;
            foreach (var s in sketch.Strokes)
            {
                if (s.Path || s.Points.Count < 2) continue;
                var lr = MagicBuild.Line("Aura Stroke", transform, mat, 0.03f, colour);
                SpellSketch.Style(lr, s.Profile, 0.035f);
                MagicBuild.SetPoints(lr, s.Points.ToArray());
                lines.Add(lr);
            }
            transform.localScale = Vector3.one * SpellSketch.LookWorldScale;
            SetAlpha(0f);
        }

        void LateUpdate()
        {
            if (rig == null || lines.Count == 0) return;
            bool casting = (loco.CastHeld || loco.Special != null) && !loco.Frozen;
            float before = shown;
            shown = Mathf.MoveTowards(shown, casting ? 1f : 0f, Time.deltaTime * (casting ? 5f : 2f));

            // At your feet, facing where you face.
            Vector3 fwd = Vector3.ProjectOnPlane(rig.Head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = rig.transform.forward;
            transform.SetPositionAndRotation(rig.Feet, Quaternion.LookRotation(fwd.normalized, Vector3.up));

            if (!Mathf.Approximately(before, shown) || shown > 0f) SetAlpha(shown * (0.75f + 0.25f * Mathf.Sin(Time.time * 6f)));
        }

        void SetAlpha(float a)
        {
            var c = new Color(colour.r, colour.g, colour.b, a);
            foreach (var l in lines)
            {
                l.enabled = a > 0.01f;
                MagicBuild.SetLineColor(l, c);
            }
        }
    }
}
