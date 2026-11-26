using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The "track": a path of floating islands in a pastel sky, where every stage favours a
    /// different element.
    ///
    ///   Sanctuary (spawn) ...... magic circle with the eight element emblems
    ///   1 The Gap .............. a 4 m jump: Fire, Earth, Air, Electricity
    ///   2 The Ledge ............ a raised island: Earth, Light, Nature
    ///   3 The Spire ............ a tall tower: Air, Light, Nature (anchor pods), Electricity
    ///   4 The Shadow Wall ...... a solid wall across the island: Darkness (or fly over it)
    ///   5 The Stream ........... a long winding ribbon down to the goal: Water
    ///   Goal ................... the Sanctum of All Magic Forces
    /// </summary>
    public static class TrackBuilder
    {
        public static readonly Vector3 SpawnPoint = new Vector3(0f, 0f, -4f);

        public static Transform Build()
        {
            WorldKit.InitMaterials();
            var root = new GameObject("Magic Track").transform;

            // Sanctuary
            var sanctuary = WorldKit.Island(root, "Sanctuary", Vector3.zero, 9f);
            WorldKit.MagicCircle(sanctuary, Vector3.zero);
            WorldKit.ControlsSign(sanctuary, new Vector3(-3.2f, 1.7f, 1.5f), SpawnPoint + Vector3.up * 1.6f);

            // 1. The Gap
            WorldKit.Island(root, "1 The Gap", new Vector3(0f, 0f, 17f), 4f);
            WorldKit.Hoop(root, new Vector3(0f, 2.5f, 11f), 1.6f, ElementDatabase.Get(MagicElement.Fire).GlowColor);
            WorldKit.AnchorPod(root, new Vector3(0f, 7f, 12f));

            // 2. The Ledge
            WorldKit.Island(root, "2 The Ledge", new Vector3(6f, 4f, 30f), 4.5f);
            WorldKit.AnchorPod(root, new Vector3(4f, 10f, 24f));
            WorldKit.Crystal(root, new Vector3(8f, 4f, 31f), ElementDatabase.Get(MagicElement.Earth).GlowColor, 1.4f);

            // 3. The Spire
            var spire = WorldKit.Island(root, "3 The Spire", new Vector3(0f, 12f, 44f), 3.5f);
            var column = MagicBuild.Primitive(PrimitiveType.Cylinder, "Spire Column", spire, new Vector3(0f, -17f, 0f), new Vector3(3.2f, 16f, 3.2f), WorldKit.RockDark, true);
            column.transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
            WorldKit.AnchorPod(root, new Vector3(4f, 17f, 38f));
            WorldKit.AnchorPod(root, new Vector3(-3f, 19f, 47f));
            WorldKit.Hoop(root, new Vector3(3f, 9f, 37f), 1.8f, ElementDatabase.Get(MagicElement.Air).GlowColor);
            WorldKit.Crystal(root, new Vector3(0f, 12f, 44f), ElementDatabase.Get(MagicElement.Light).GlowColor, 2f);

            // 4. The Shadow Wall
            WorldKit.Island(root, "4 The Shadow Wall", new Vector3(-4f, 6f, 60f), 7f);
            var wall = MagicBuild.Primitive(PrimitiveType.Cube, "Shadow Wall", root, new Vector3(-4f, 10f, 59f), new Vector3(15f, 8f, 1.2f), WorldKit.WallMat, true);
            for (int i = 0; i < 7; i++)
            {
                var spike = MagicBuild.Primitive(PrimitiveType.Cube, "Wall Crystal", wall.transform,
                    new Vector3(-0.45f + i * 0.15f, 0.55f + (i % 2) * 0.08f, 0f), new Vector3(0.06f, 0.35f, 0.8f), WorldKit.WallMat, false);
                spike.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            WorldKit.Crystal(root, new Vector3(-4f, 6f, 63f), ElementDatabase.Get(MagicElement.Darkness).GlowColor, 1.6f);

            // 5. The Stream
            BuildStream(root, new Vector3(-4f, 6f, 66.5f), new Vector3(10f, 0.3f, 111f));

            // Goal
            BuildGoal(root, new Vector3(10f, 0f, 120f));

            WorldKit.SkyDecor(root, new Vector3(0f, 0f, 60f));
            return root;
        }

        static void BuildStream(Transform root, Vector3 from, Vector3 to)
        {
            var t = new GameObject("5 The Stream").transform;
            t.SetParent(root, false);
            const int segments = 16;
            Vector3 prev = from;
            for (int i = 1; i <= segments; i++)
            {
                float s = i / (float)segments;
                Vector3 p = Vector3.Lerp(from, to, s);
                p.x += Mathf.Sin(s * Mathf.PI * 2f) * 7f;          // winding
                p.y = Mathf.Lerp(from.y, to.y, MagicBuild.Smooth01(s));
                Vector3 mid = (prev + p) * 0.5f;
                Vector3 dir = p - prev;
                var seg = MagicBuild.Primitive(PrimitiveType.Cube, "Stream " + i, t, mid, new Vector3(4.2f, 0.25f, dir.magnitude + 0.9f), WorldKit.Stream, true);
                seg.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                MagicBuild.Primitive(PrimitiveType.Cube, "Bank", seg.transform, new Vector3(0f, -0.9f, 0f), new Vector3(1.12f, 3f, 0.98f), WorldKit.Rock, false);
                prev = p;
            }
        }

        static void BuildGoal(Transform root, Vector3 top)
        {
            var t = WorldKit.Island(root, "Sanctum of All Magic Forces", top, 8f);
            MagicPortal.Build(t, new Vector3(0f, 3.4f, 3f));
            var title = MagicBuild.Text("Goal Title", t, "Sanctum of All Magic Forces", 0.05f, MagicPalette.Plum);
            title.transform.localPosition = new Vector3(0f, 7.3f, 3f);
        }
    }

    /// <summary>Ring of the eight emblems around a glowing disc; faces -Z. Slowly rotates.</summary>
    public class MagicPortal : MonoBehaviour
    {
        public float Speed = 10f;

        public static Transform Build(Transform parent, Vector3 localPos, float radius = 3f)
        {
            var add = MagicMaterials.Additive();
            var portal = new GameObject("Portal").transform;
            portal.SetParent(parent, false);
            portal.localPosition = localPos;
            var ring = MagicBuild.Line("Portal Ring", portal, add, 0.18f, new Color(1f, 0.95f, 0.9f, 0.9f), false, true);
            MagicBuild.SetPoints(ring, MagicBuild.Circle(radius, 128));
            ring.alignment = LineAlignment.TransformZ;
            MagicBuild.Disc("Portal Glow", portal, radius, new Color(1f, 0.85f, 0.95f, 0.55f), new Color(0.8f, 0.85f, 1f, 0.05f), add, 64, 0.02f);
            var alpha = MagicMaterials.Alpha();
            for (int i = 0; i < ElementDatabase.Count; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var holder = new GameObject("Portal Emblem").transform;
                holder.SetParent(portal, false);
                holder.localPosition = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * radius;
                ElementEmblem.Build(holder, ElementDatabase.Get(i), 0.14f * radius, 0.08f, alpha, 0.9f);
            }
            portal.gameObject.AddComponent<MagicPortal>();
            return portal;
        }

        void Update() => transform.Rotate(0f, 0f, Speed * Time.deltaTime, Space.Self);
    }
}
