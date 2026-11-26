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
