using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// The meadow's big river, as the Water element sees it: on Play its centreline is registered as a
    /// lasting <see cref="WaterRiver"/>, so with Water selected you can step into it and ride it like a
    /// river you drew yourself (Up/U faster, Down/D slower, Shift / B to get off).
    /// </summary>
    public class MeadowRiver : MonoBehaviour
    {
        [Tooltip("Centreline on the water surface, from the spring to the lake.")]
        public Vector3[] path;
        [Tooltip("Width of the water (m).")]
        public float width = 9f;

        WaterRiver river;

        void Start()
        {
            if (path != null && path.Length >= 2) river = WaterRiver.Register(path, width, transform);
        }

        void OnDestroy()
        {
            if (river != null) Destroy(river.gameObject);
        }
    }
}
