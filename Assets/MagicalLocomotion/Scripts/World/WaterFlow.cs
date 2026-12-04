using UnityEngine;

namespace MagicalLocomotion
{
    /// <summary>
    /// Makes a baked water surface (the meadow's big river or its lake) flow: scrolls the texture of its
    /// own copy of the material while playing. The saved material asset is never changed.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class WaterFlow : MonoBehaviour
    {
        [Tooltip("Texture scroll per second (u runs downstream / around the lake).")]
        public Vector2 scroll = new Vector2(-0.25f, 0f);

        Material material;
        Vector2 offset;

        void Start()
        {
            material = GetComponent<Renderer>().material; // an instance, so the asset stays untouched
            offset = new Vector2(Random.value, 0f);
        }

        void Update()
        {
            if (material == null) return;
            offset += scroll * Time.deltaTime;
            offset.x = Mathf.Repeat(offset.x, 1f);
            offset.y = Mathf.Repeat(offset.y, 1f);
            material.SetTextureOffset("_BaseMap", offset);
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
