using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// A painted element disc (coloured disc, cream outline, glyph). Used on the wheel, in the HUD
    /// and as big floating emblems in the world. Faces -Z, like a sign.
    /// </summary>
    public static class ElementEmblem
    {
        public static GameObject Build(Transform parent, ElementInfo info, float radius, float thickness, Material alpha, float glow = 0.35f)
        {
            var root = new GameObject(info.DisplayName + " Emblem");
            root.transform.SetParent(parent, false);

            var body = MagicBuild.Primitive(PrimitiveType.Cylinder, "Disc", root.transform, Vector3.zero,
                new Vector3(radius * 2f, thickness * 0.5f, radius * 2f), MagicMaterials.Glow(info.Color, glow));
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MagicBuild.NoShadows(body);

            float front = -thickness * 0.5f;
            var outline = MagicBuild.Line("Outline", root.transform, alpha, radius * 0.06f, MagicPalette.Cream, false, true);
            MagicBuild.SetPoints(outline, MagicBuild.Circle(radius * 1.03f, 40, front - radius * 0.02f));

            float s = radius * 0.62f;
            float z = front - radius * 0.035f;
            var strokes = ElementGlyphs.Get(info.Element);
            for (int k = 0; k < strokes.Count; k++)
            {
                var lr = MagicBuild.Line("Glyph " + k, root.transform, alpha, s * ElementGlyphs.StrokeWidth(info.Element), info.GlyphColor);
                var pts = new Vector3[strokes[k].Length];
                for (int p = 0; p < pts.Length; p++) pts[p] = new Vector3(strokes[k][p].x * s, strokes[k][p].y * s, z);
                MagicBuild.SetPoints(lr, pts);
            }
            return root;
        }
    }

    /// <summary>
    /// A custom spell's disc: the blended colour with the two element glyphs side by side, each on a
    /// small disc of its own colour (the core element on the left). A null spell gives an empty grey slot.
    /// </summary>
    public static class SpellEmblem
    {
        public static GameObject Build(Transform parent, CustomSpell spell, float radius, float thickness, Material alpha, float glow = 0.35f)
        {
            var root = new GameObject(spell != null ? spell.Name + " Emblem" : "Empty Spell Slot");
            root.transform.SetParent(parent, false);

            Color body = spell != null ? spell.Color : new Color(0.78f, 0.76f, 0.84f);
            var disc = MagicBuild.Primitive(PrimitiveType.Cylinder, "Disc", root.transform, Vector3.zero,
                new Vector3(radius * 2f, thickness * 0.5f, radius * 2f), MagicMaterials.Glow(body, spell != null ? glow : 0.05f));
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MagicBuild.NoShadows(disc);

            float front = -thickness * 0.5f;
            var outline = MagicBuild.Line("Outline", root.transform, alpha, radius * 0.06f, spell != null ? MagicPalette.Gold : MagicPalette.Silver, false, true);
            MagicBuild.SetPoints(outline, MagicBuild.Circle(radius * 1.03f, 40, front - radius * 0.02f));
            if (spell == null)
            {
                var plus = MagicBuild.Line("Empty", root.transform, alpha, radius * 0.08f, MagicPalette.Silver);
                MagicBuild.SetPoints(plus, new[] { new Vector3(-radius * 0.3f, 0f, front - radius * 0.03f), new Vector3(radius * 0.3f, 0f, front - radius * 0.03f) });
                return root;
            }

            if (spell.IsHexa)
            {
                // Six elements: three combos, one row each.
                float ox = radius * 0.3f, oy = radius * 0.5f, q = radius * 0.24f;
                for (int i = 0; i < 6; i++)
                    Half(root.transform, ElementDatabase.Get(spell.ElementAt(i)), i % 2 == 0 ? -ox : ox, oy * (1 - i / 2), q, radius, front, alpha);
                return root;
            }
            if (spell.IsQuad)
            {
                // Four elements: the first combo on top, the merged one below.
                float o = radius * 0.34f, q = radius * 0.32f;
                Half(root.transform, ElementDatabase.Get(spell.A), -o, o, q, radius, front, alpha);
                Half(root.transform, ElementDatabase.Get(spell.B), o, o, q, radius, front, alpha);
                Half(root.transform, ElementDatabase.Get(spell.C.Value), -o, -o, q, radius, front, alpha);
                Half(root.transform, ElementDatabase.Get(spell.D.Value), o, -o, q, radius, front, alpha);
                return root;
            }
            Half(root.transform, ElementDatabase.Get(spell.A), -radius * 0.44f, 0f, radius * 0.46f, radius, front, alpha);
            Half(root.transform, ElementDatabase.Get(spell.B), radius * 0.44f, 0f, radius * 0.46f, radius, front, alpha);
            return root;
        }

        static void Half(Transform root, ElementInfo info, float x, float y, float r, float radius, float front, Material alpha)
        {
            var bg = MagicBuild.Disc(info.DisplayName + " Half", root, r, info.Color, info.Color, alpha, 32, front - radius * 0.025f);
            bg.transform.localPosition = new Vector3(x, y, front - radius * 0.025f);
            float s = r * 0.62f;
            float z = front - radius * 0.045f;
            var strokes = ElementGlyphs.Get(info.Element);
            for (int k = 0; k < strokes.Count; k++)
            {
                var lr = MagicBuild.Line("Glyph " + k, root, alpha, s * ElementGlyphs.StrokeWidth(info.Element), info.GlyphColor);
                var pts = new Vector3[strokes[k].Length];
                for (int p = 0; p < pts.Length; p++) pts[p] = new Vector3(x + strokes[k][p].x * s, y + strokes[k][p].y * s, z);
                MagicBuild.SetPoints(lr, pts);
            }
        }
    }

    /// <summary>Gentle floating motion for decorative objects.</summary>
    public class Bobber : MonoBehaviour
    {
        public float Amplitude = 0.15f;
        public float Speed = 1f;
        public float Spin = 0f;
        public bool FaceCamera;
        Vector3 start;
        float phase;

        void Start()
        {
            start = transform.localPosition;
            phase = Random.value * 10f;
        }

        void Update()
        {
            transform.localPosition = start + Vector3.up * Mathf.Sin(Time.time * Speed + phase) * Amplitude;
            if (FaceCamera && Camera.main != null)
            {
                Vector3 d = transform.position - Camera.main.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
            }
            else if (Spin != 0f)
            {
                transform.Rotate(0f, Spin * Time.deltaTime, 0f, Space.World);
            }
        }
    }
}
