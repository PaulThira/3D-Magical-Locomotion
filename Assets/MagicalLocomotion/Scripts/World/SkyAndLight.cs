using UnityEngine;
using UnityEngine.Rendering;

namespace MagicalLocomotion
{
    /// <summary>
    /// Pastel dream sky built from the slide deck's gradient (sky blue, butter yellow, peach,
    /// pink, lavender), plus matching light, ambient and fog.
    /// </summary>
    public static class SkyAndLight
    {
        public static Texture2D CreateGradientTexture(int width = 2048, int height = 1024)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "ML_SkyGradient",
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
            };
            var px = new Color[width * height];
            Vector2 sun = new Vector2(0.62f, 0.6f);
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float lon = u * Mathf.PI * 2f;

                    // Hue drifts around the horizon: blue -> lavender -> pink -> blue.
                    float wBlue = Mathf.Max(0f, Mathf.Cos(lon));
                    float wPink = Mathf.Max(0f, Mathf.Cos(lon - 2.1f));
                    float wLav = Mathf.Max(0f, Mathf.Cos(lon + 2.1f));
                    float wSum = wBlue + wPink + wLav + 1e-4f;
                    Color top = (MagicPalette.SkyBlue * wBlue + MagicPalette.Pink * wPink + MagicPalette.Lavender * wLav) / wSum;
                    Color horizon = Color.Lerp(MagicPalette.Butter, MagicPalette.Peach, 0.5f + 0.5f * Mathf.Sin(lon * 2f));
                    Color below = Color.Lerp(MagicPalette.Mist, MagicPalette.Lavender, 0.4f);

                    Color c;
                    if (v >= 0.5f)
                    {
                        float t = Mathf.Pow(MagicBuild.Smooth01((v - 0.5f) / 0.45f), 0.6f);
                        c = Color.Lerp(horizon, top, t);
                    }
                    else
                    {
                        float t = Mathf.Pow(MagicBuild.Smooth01((0.5f - v) / 0.5f), 0.5f);
                        c = Color.Lerp(horizon, below, t);
                    }

                    // Soft sun glow.
                    float du = Mathf.Abs(u - sun.x);
                    du = Mathf.Min(du, 1f - du) * 2f;
                    float d = Mathf.Sqrt(du * du + (v - sun.y) * (v - sun.y) * 4f);
                    c = Color.Lerp(c, new Color(1f, 0.98f, 0.9f), Mathf.Exp(-d * d * 60f) * 0.9f + Mathf.Exp(-d * 9f) * 0.15f);

                    // Two pastel moons: a big crescent (like the darkness glyph) and a small pink one.
                    c = Moon(c, u, v, 0.30f, 0.66f, 0.10f, new Color(0.98f, 0.96f, 1f), 0.45f);
                    c = Moon(c, u, v, 0.83f, 0.73f, 0.045f, new Color(1f, 0.85f, 0.92f), 0f);
                    c.a = 1f;
                    px[y * width + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Paints a moon into the equirectangular sky. Radius is in radians; crescent > 0 cuts a
        /// shadow disc out of the moon (shifted by that fraction of the radius).
        /// </summary>
        static Color Moon(Color sky, float u, float v, float mu, float mv, float radius, Color moon, float crescent)
        {
            float lat = (v - 0.5f) * Mathf.PI;
            float du = u - mu;
            if (du > 0.5f) du -= 1f;
            if (du < -0.5f) du += 1f;
            float dlon = du * Mathf.PI * 2f * Mathf.Cos(lat);
            float dlat = (v - mv) * Mathf.PI;
            float d = Mathf.Sqrt(dlon * dlon + dlat * dlat);

            const float soft = 0.006f;
            float disc = 1f - MagicBuild.Smooth01((d - radius + soft) / (soft * 2f));
            if (crescent > 0f)
            {
                float sx = dlon - radius * crescent, sy = dlat - radius * crescent * 0.35f;
                float ds = Mathf.Sqrt(sx * sx + sy * sy);
                float shadow = 1f - MagicBuild.Smooth01((ds - radius * 0.92f + soft) / (soft * 2f));
                disc *= 1f - shadow * 0.85f;
            }
            float halo = Mathf.Exp(-Mathf.Max(0f, d - radius) * 18f) * 0.25f;
            Color result = Color.Lerp(sky, Color.Lerp(sky, Color.white, 0.6f), halo);
            return Color.Lerp(result, moon, disc);
        }

        public static void Apply()
        {
            var sky = Resources.Load<Material>(MagicMaterials.ResourceFolder + "ML_Sky");
            if (sky == null) sky = MagicMaterials.CreateSkyBase(CreateGradientTexture());
            if (sky != null) RenderSettings.skybox = sky;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.82f, 0.86f, 1f);
            RenderSettings.ambientEquatorColor = new Color(1f, 0.88f, 0.86f);
            RenderSettings.ambientGroundColor = new Color(0.72f, 0.66f, 0.8f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.98f, 0.9f, 0.93f);
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 260f;

            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.94f, 0.86f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            RenderSettings.sun = sun;
        }
    }
}
