using UnityEngine;
using UnityEngine.Rendering;

namespace MagicalLocomotion
{
    /// <summary>
    /// Creates URP materials at runtime. Base materials are loaded from
    /// Resources/MagicalLocomotion (created by the menu "Magical Locomotion/Create Demo Scene"),
    /// which guarantees the shaders and keyword variants are included in a Quest build.
    /// In the editor it falls back to Shader.Find, so pressing Play works even without that step.
    /// </summary>
    public static class MagicMaterials
    {
        public const string ResourceFolder = "MagicalLocomotion/";
        public const string LitShader = "Universal Render Pipeline/Lit";
        public const string UnlitShader = "Universal Render Pipeline/Unlit";
        public const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";
        public const string SkyShader = "Skybox/Panoramic";

        static Material litBase, litEmissiveBase, unlitBase, additiveBase, alphaBase;
        static Texture2D softDot;

        // ---------------------------------------------------------------- public API

        public static Material Lit(Color color, float smoothness = 0.25f)
        {
            var m = new Material(Base(ref litBase, "ML_Lit", CreateLitBase));
            SetColor(m, color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        /// <summary>Lit with HDR emission so it blooms on desktop and still reads as "glowing" on Quest.</summary>
        public static Material Glow(Color color, float intensity = 1.6f)
        {
            var m = new Material(Base(ref litEmissiveBase, "ML_LitEmissive", CreateLitEmissiveBase));
            SetColor(m, color);
            SetEmission(m, color * intensity);
            return m;
        }

        static readonly System.Collections.Generic.Dictionary<string, Material> shared = new System.Collections.Generic.Dictionary<string, Material>();

        /// <summary>Lit material shared by everything with the same colour (keeps material count low).</summary>
        public static Material LitShared(Color color, float smoothness = 0.2f)
        {
            string key = "L" + ColorUtility.ToHtmlStringRGBA(color) + smoothness.ToString("F2");
            if (shared.TryGetValue(key, out var m) && m != null) return m;
            return shared[key] = Lit(color, smoothness);
        }

        /// <summary>
        /// Forgets shared materials and textures so the next build creates fresh ones
        /// (used by the editor before baking a scene into its own asset folder).
        /// </summary>
        public static void ResetGenerated()
        {
            shared.Clear();
            softDot = null;
        }

        public static Material GlowShared(Color color, float intensity)
        {
            string key = "G" + ColorUtility.ToHtmlStringRGBA(color) + intensity.ToString("F2");
            if (shared.TryGetValue(key, out var m) && m != null) return m;
            return shared[key] = Glow(color, intensity);
        }

        public static Material Unlit(Color color)
        {
            var m = new Material(Base(ref unlitBase, "ML_Unlit", CreateUnlitBase));
            SetColor(m, color);
            return m;
        }

        /// <summary>Additive, vertex-coloured. Used for particles, line renderers, glows.</summary>
        public static Material Additive(Texture texture = null)
        {
            var m = new Material(Base(ref additiveBase, "ML_Additive", CreateAdditiveBase));
            if (texture != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
            return m;
        }

        /// <summary>Alpha-blended, vertex-coloured. Used for lines, smoke, overlays.</summary>
        public static Material Alpha(Texture texture = null)
        {
            var m = new Material(Base(ref alphaBase, "ML_Alpha", CreateAlphaBase));
            if (texture != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        public static void SetEmission(Material m, Color hdr)
        {
            if (!m.HasProperty("_EmissionColor")) return;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", hdr);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        /// <summary>Soft round sprite for particles.</summary>
        public static Texture2D SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int size = 64;
                softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ML_SoftDot", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
                softDot.SetPixels(px);
                softDot.Apply();
                return softDot;
            }
        }

        // ---------------------------------------------------------------- base materials
        // These Create* methods are also used by the editor setup to write the assets.

        public static Material CreateLitBase()
        {
            var m = new Material(FindShader(LitShader)) { name = "ML_Lit" };
            return m;
        }

        public static Material CreateLitEmissiveBase()
        {
            var m = new Material(FindShader(LitShader)) { name = "ML_LitEmissive" };
            SetEmission(m, Color.white);
            return m;
        }

        public static Material CreateUnlitBase()
        {
            return new Material(FindShader(UnlitShader)) { name = "ML_Unlit" };
        }

        public static Material CreateAdditiveBase()
        {
            var m = new Material(FindShader(ParticleShader)) { name = "ML_Additive" };
            MakeTransparent(m, additive: true);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            SetColor(m, Color.white);
            return m;
        }

        public static Material CreateAlphaBase()
        {
            var m = new Material(FindShader(ParticleShader)) { name = "ML_Alpha" };
            MakeTransparent(m, additive: false);
            SetColor(m, Color.white);
            return m;
        }

        public static Material CreateSkyBase(Texture2D gradient)
        {
            var shader = Shader.Find(SkyShader);
            if (shader == null) return null;
            var m = new Material(shader) { name = "ML_Sky" };
            m.SetTexture("_MainTex", gradient);
            m.SetFloat("_Mapping", 1f);   // latitude / longitude layout
            m.SetFloat("_ImageType", 0f); // 360 degrees
            m.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            m.SetFloat("_Exposure", 1f);
            return m;
        }

        /// <summary>Configures a URP (Particles/)Unlit material as transparent.</summary>
        public static void MakeTransparent(Material m, bool additive)
        {
            m.SetOverrideTag("RenderType", "Transparent");
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static Material Base(ref Material cache, string resourceName, System.Func<Material> create)
        {
            if (cache != null) return cache;
            cache = Resources.Load<Material>(ResourceFolder + resourceName);
            if (cache == null) cache = create();
            return cache;
        }

        static Shader FindShader(string name)
        {
            var s = Shader.Find(name);
            if (s == null) s = Shader.Find(UnlitShader);
            if (s == null) s = Shader.Find("Sprites/Default");
            return s;
        }
    }
}
