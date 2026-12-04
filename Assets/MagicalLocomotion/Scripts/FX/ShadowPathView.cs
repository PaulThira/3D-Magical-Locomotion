using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// What the Darkness element shows on the ground (see <see cref="ShadowPhase"/>): your own shadow,
    /// stretched away from the sun, and from its tip a dark path to each of the nearby shadows you can
    /// slip into, each ending in a pool of darkness. The path you are pointing at glows violet.
    /// </summary>
    public class ShadowPathView : MonoBehaviour
    {
        public const int MaxPaths = 4;
        const float Lift = 0.06f;

        static readonly Color PathDark = new Color(0.07f, 0.02f, 0.1f, 0.62f);
        static readonly Color PathChosen = new Color(0.12f, 0.03f, 0.18f, 0.85f);

        GameObject self;
        Mesh selfMesh;
        readonly LineRenderer[] paths = new LineRenderer[MaxPaths];
        readonly LineRenderer[] glows = new LineRenderer[MaxPaths];
        readonly GameObject[] pools = new GameObject[MaxPaths];
        readonly LineRenderer[] rings = new LineRenderer[MaxPaths];
        Color glow;

        // Body shadow (headset on): the tracked pose projected onto the ground.
        enum Part { Torso, ArmL, ArmR, LegL, LegR, Staff, Shoulders, Count }
        static readonly float[] PartWidth = { 0.34f, 0.1f, 0.1f, 0.15f, 0.15f, 0.05f, 0.12f };
        readonly LineRenderer[] parts = new LineRenderer[(int)Part.Count];
        GameObject head, handL, handR;
        GameObject body;

        /// <summary>Shadow points on the ground of a tracked body (see <see cref="SetBody"/>).</summary>
        public struct BodyShadow
        {
            public Vector3 Head, Neck, Pelvis, ShoulderL, ShoulderR, HandL, HandR, HipL, HipR, FootL, FootR, StaffTip;
            /// <summary>Horizontal direction the shadow points in.</summary>
            public Vector3 Dir;
            /// <summary>How much round things (the head) are stretched along Dir.</summary>
            public float Stretch;
        }

        public static ShadowPathView Create(Color glowColor)
        {
            var v = new GameObject("Shadow Paths").AddComponent<ShadowPathView>();
            v.glow = glowColor;
            v.Build();
            v.gameObject.SetActive(false);
            return v;
        }

        void Build()
        {
            var dark = MagicMaterials.Alpha();
            dark.renderQueue -= 15;
            var add = MagicMaterials.Additive(MagicMaterials.SoftDot);

            // Your shadow: a soft dark ellipse.
            self = MagicBuild.Disc("Own Shadow", transform, 1f, new Color(0.05f, 0.01f, 0.08f, 0.85f), new Color(0.05f, 0.01f, 0.08f, 0f), dark, 40);
            selfMesh = self.GetComponent<MeshFilter>().sharedMesh;

            body = new GameObject("Body Shadow");
            body.transform.SetParent(transform, false);
            Color shade = new Color(0.05f, 0.01f, 0.08f, 0.85f);
            for (int p = 0; p < parts.Length; p++)
            {
                parts[p] = MagicBuild.Line("Shadow " + (Part)p, body.transform, dark, PartWidth[p], shade, worldSpace: true);
                parts[p].alignment = LineAlignment.TransformZ;
                parts[p].transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                parts[p].numCapVertices = 6;
            }
            head = MagicBuild.Disc("Shadow Head", body.transform, 1f, shade, new Color(shade.r, shade.g, shade.b, 0.6f), dark, 24);
            handL = MagicBuild.Disc("Shadow Hand L", body.transform, 1f, shade, new Color(shade.r, shade.g, shade.b, 0.5f), dark, 16);
            handR = MagicBuild.Disc("Shadow Hand R", body.transform, 1f, shade, new Color(shade.r, shade.g, shade.b, 0.5f), dark, 16);
            body.SetActive(false);

            for (int i = 0; i < MaxPaths; i++)
            {
                paths[i] = MagicBuild.Line("Shadow Path " + i, transform, dark, 0.9f, PathDark, worldSpace: true);
                paths[i].alignment = LineAlignment.TransformZ;
                paths[i].transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lies flat on the ground
                glows[i] = MagicBuild.Line("Shadow Path Glow " + i, transform, add, 0.35f, glow, worldSpace: true);
                glows[i].alignment = LineAlignment.TransformZ;
                glows[i].transform.rotation = Quaternion.Euler(90f, 0f, 0f);

                pools[i] = MagicBuild.Disc("Shadow Pool " + i, transform, 1f, new Color(0.05f, 0.01f, 0.08f, 0.8f), new Color(0.05f, 0.01f, 0.08f, 0f), dark, 32);
                rings[i] = MagicBuild.Line("Shadow Pool Ring " + i, pools[i].transform, add, 0.06f, glow, worldSpace: false, loop: true);
                MagicBuild.SetPoints(rings[i], MagicBuild.Circle(0.85f, 32));
            }
        }

        /// <summary>
        /// Your shadow drawn from your tracked body (headset on): head, shoulders, arms out to the
        /// controllers, the staff, torso and legs, each projected along the sunlight. Replaces the
        /// simple shadow until <see cref="SetSelf"/> is called again.
        /// </summary>
        public void SetBody(in BodyShadow b, float alpha)
        {
            if (self.activeSelf) self.SetActive(false);
            if (!body.activeSelf) body.SetActive(true);

            Color shade = new Color(0.05f, 0.01f, 0.08f, 0.85f * alpha);
            Seg(Part.Torso, b.Neck, b.Pelvis, shade);
            Seg(Part.Shoulders, b.ShoulderL, b.ShoulderR, shade);
            Seg(Part.ArmL, b.ShoulderL, b.HandL, shade);
            Seg(Part.ArmR, b.ShoulderR, b.HandR, shade);
            Seg(Part.LegL, b.HipL, b.FootL, shade);
            Seg(Part.LegR, b.HipR, b.FootR, shade);
            Seg(Part.Staff, b.HandR, b.StaffTip, shade);

            Blob(head, b.Head, b.Dir, 0.12f, b.Stretch, alpha);
            Blob(handL, b.HandL, b.Dir, 0.06f, b.Stretch, alpha);
            Blob(handR, b.HandR, b.Dir, 0.06f, b.Stretch, alpha);
        }

        void Seg(Part p, Vector3 a, Vector3 b, Color c)
        {
            var lr = parts[(int)p];
            lr.positionCount = 2;
            lr.SetPosition(0, a + Vector3.up * Lift);
            lr.SetPosition(1, b + Vector3.up * Lift);
            MagicBuild.SetLineColor(lr, c);
        }

        static void Blob(GameObject disc, Vector3 at, Vector3 dir, float radius, float stretch, float alpha)
        {
            disc.transform.SetPositionAndRotation(at + Vector3.up * (Lift + 0.002f), Quaternion.LookRotation(Vector3.down, dir));
            disc.transform.localScale = new Vector3(radius, radius * stretch, 1f);
            MagicBuild.SetDiscColors(disc, new Color(0.05f, 0.01f, 0.08f, 0.85f * alpha), new Color(0.05f, 0.01f, 0.08f, 0.5f * alpha));
        }

        /// <summary>Your shadow, from your feet along dir, this long (m).</summary>
        public void SetSelf(Vector3 feet, Vector3 dir, float length, float alpha)
        {
            if (body.activeSelf) body.SetActive(false);
            if (!self.activeSelf) self.SetActive(true);
            Vector3 mid = feet + dir * (length * 0.5f);
            mid.y = ShadowCasters.GroundY(mid, feet.y) + Lift;
            self.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(Vector3.down, dir)); // disc's Y along the shadow
            self.transform.localScale = new Vector3(0.38f, Mathf.Max(0.5f, length * 0.5f), 1f);
            MagicBuild.SetDiscColors(self, new Color(0.05f, 0.01f, 0.08f, 0.85f * alpha), new Color(0.05f, 0.01f, 0.08f, 0f));
        }

        /// <summary>Shows path i along these ground points (or hides it with null), ending in a pool.</summary>
        public void SetPath(int i, Vector3[] points, int count, float poolRadius, bool chosen, float alpha)
        {
            if (points == null || count < 2)
            {
                paths[i].gameObject.SetActive(false);
                glows[i].gameObject.SetActive(false);
                pools[i].SetActive(false);
                return;
            }
            paths[i].gameObject.SetActive(true);
            pools[i].SetActive(true);
            glows[i].gameObject.SetActive(chosen);

            paths[i].positionCount = count;
            for (int k = 0; k < count; k++) paths[i].SetPosition(k, points[k] + Vector3.up * Lift);
            Color c = chosen ? PathChosen : PathDark;
            c.a *= alpha;
            MagicBuild.SetLineColor(paths[i], c);
            paths[i].widthMultiplier = chosen ? 1.15f : 0.8f;

            if (chosen)
            {
                glows[i].positionCount = count;
                for (int k = 0; k < count; k++) glows[i].SetPosition(k, points[k] + Vector3.up * (Lift + 0.01f));
                float pulse = 0.55f + 0.3f * Mathf.Sin(Time.time * 5f);
                MagicBuild.SetLineColor(glows[i], new Color(glow.r, glow.g, glow.b, pulse * alpha));
            }

            Vector3 end = points[count - 1] + Vector3.up * (Lift + 0.005f);
            pools[i].transform.SetPositionAndRotation(end, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            float r = poolRadius * (chosen ? 1f + 0.08f * Mathf.Sin(Time.time * 5f) : 1f);
            pools[i].transform.localScale = new Vector3(r, r, 1f);
            rings[i].gameObject.SetActive(chosen);
            if (chosen) MagicBuild.SetLineColor(rings[i], new Color(glow.r, glow.g, glow.b, 0.8f * alpha));
        }

        GameObject marker;
        LineRenderer markerRing;

        /// <summary>The moon teleport target: a spinning ring of darkness on the ground (or hidden).</summary>
        public void SetMarker(bool show, Vector3 at)
        {
            if (marker == null)
            {
                var dark = MagicMaterials.Alpha();
                var add = MagicMaterials.Additive(MagicMaterials.SoftDot);
                marker = MagicBuild.Disc("Moon Teleport Target", transform, 1.3f, new Color(0.05f, 0.01f, 0.08f, 0.85f), new Color(0.05f, 0.01f, 0.08f, 0f), dark, 32);
                markerRing = MagicBuild.Line("Moon Teleport Ring", marker.transform, add, 0.08f, glow, worldSpace: false, loop: true);
                MagicBuild.SetPoints(markerRing, MagicBuild.Circle(1.1f, 6)); // a hexagon, turning
            }
            if (marker.activeSelf != show) marker.SetActive(show);
            if (!show) return;
            marker.transform.SetPositionAndRotation(at + Vector3.up * (Lift + 0.01f),
                Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0f, Time.time * 90f, 0f) * Vector3.forward));
            float pulse = 1f + 0.1f * Mathf.Sin(Time.time * 6f);
            marker.transform.localScale = new Vector3(pulse, pulse, 1f);
            MagicBuild.SetLineColor(markerRing, new Color(glow.r, glow.g, glow.b, 0.9f));
        }

        void OnDestroy()
        {
            if (selfMesh != null) Destroy(selfMesh);
        }
    }
}
