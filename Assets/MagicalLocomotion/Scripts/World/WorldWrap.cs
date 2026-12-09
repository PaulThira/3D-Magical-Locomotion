using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Makes a square world wrap around like a globe: when the player goes further than
    /// <see cref="beyondEdge"/> metres past an edge, they are moved to the opposite edge (east to west,
    /// north to south) and keep going in the same direction, at the same height above the ground and
    /// with the same speed (an Air flight stays in the air).
    ///
    /// Put it on any object (the meadow root gets one automatically). The world is the square of
    /// <see cref="size"/> metres centred on <see cref="centre"/>; the height above ground is measured
    /// on the terrain in <see cref="terrain"/> (or the active terrain).
    /// </summary>
    public class WorldWrap : MonoBehaviour
    {
        [Tooltip("Side length of the square world in metres.")]
        public float size = 360f;
        [Tooltip("Centre of the world (x / z).")]
        public Vector3 centre = Vector3.zero;
        [Tooltip("How far past an edge (metres) the player may go before being sent to the opposite side.")]
        public float beyondEdge = 3f;
        [Tooltip("Terrain used to keep the height above the ground. Empty = the active terrain.")]
        public Terrain terrain;

        MagicLocomotion player;

        void Update()
        {
            if (player == null)
            {
                player = FindFirstObjectByType<MagicLocomotion>();
                if (player == null) return;
            }

            Vector3 feet = player.Rig.Feet;
            float half = size * 0.5f;
            float limit = half + beyondEdge;
            float dx = feet.x - centre.x, dz = feet.z - centre.z;
            if (Mathf.Abs(dx) <= limit && Mathf.Abs(dz) <= limit) return;
            // Far outside the world (another realm, e.g. the Spell Forge): not a walk off the edge.
            if (Mathf.Abs(dx) > size * 2f || Mathf.Abs(dz) > size * 2f) return;

            // Jump one world width back: just past the edge on one side becomes just inside the other.
            Vector3 target = feet;
            if (Mathf.Abs(dx) > limit) target.x -= Mathf.Sign(dx) * (size + 2f * beyondEdge);
            if (Mathf.Abs(dz) > limit) target.z -= Mathf.Sign(dz) * (size + 2f * beyondEdge);

            // Same height above the ground as before (measured at the nearest point inside the world,
            // since past the edge there is no ground), never below the ground.
            float aboveGround = feet.y - GroundY(feet);
            target.y = GroundY(target) + Mathf.Max(aboveGround, 0.05f);

            player.WrapTo(target);
        }

        float GroundY(Vector3 p)
        {
            var t = terrain != null ? terrain : Terrain.activeTerrain;
            if (t == null) return p.y;
            Vector3 o = t.transform.position, s = t.terrainData.size;
            p.x = Mathf.Clamp(p.x, o.x, o.x + s.x);
            p.z = Mathf.Clamp(p.z, o.z, o.z + s.z);
            return t.SampleHeight(p) + o.y;
        }
    }
}
