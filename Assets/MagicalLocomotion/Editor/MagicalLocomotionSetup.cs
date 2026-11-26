using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MagicalLocomotion.EditorTools
{
    /// <summary>
    /// Menu: Magical Locomotion / Create Demo Scene
    ///   - writes the base materials + sky into Assets/MagicalLocomotion/Resources so that the
    ///     URP shaders (and their transparent / emissive variants) are included in Quest builds
    ///   - creates Assets/Scenes/MagicalLocomotionDemo.unity with the bootstrap and adds it to
    ///     the build settings as the first scene
    /// </summary>
    public static class MagicalLocomotionSetup
    {
        const string ResourcesDir = "Assets/MagicalLocomotion/Resources/MagicalLocomotion";
        [MenuItem("Magical Locomotion/Create Demo Scene (Playground)", priority = 0)]
        public static void CreateDemoScene() =>
            CreateScene(MagicDemoBootstrap.Environment.Playground, "Assets/Scenes/MagicalLocomotionDemo.unity");

        [MenuItem("Magical Locomotion/Create Island Track Scene", priority = 1)]
        public static void CreateTrackScene() =>
            CreateScene(MagicDemoBootstrap.Environment.IslandTrack, "Assets/Scenes/MagicalLocomotionTrack.unity");

        static void CreateScene(MagicDemoBootstrap.Environment environment, string ScenePath)
        {
            CreateMaterialAssets();

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

            new GameObject("Magical Locomotion Demo").AddComponent<MagicDemoBootstrap>().environment = environment;

            // Bake the look into the scene so fog / skybox variants survive build stripping.
            var sky = AssetDatabase.LoadAssetAtPath<Material>(ResourcesDir + "/ML_Sky.mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.98f, 0.9f, 0.93f);
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 260f;
            RenderSettings.sun = sun;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);

            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log("[Magical Locomotion] Demo scene created at " + ScenePath + ". Press Play (desktop) or build to Quest.");
        }

        [MenuItem("Magical Locomotion/Rebuild Materials", priority = 20)]
        public static void CreateMaterialAssets()
        {
            Directory.CreateDirectory(ResourcesDir);
            Save(MagicMaterials.CreateLitBase(), "ML_Lit");
            Save(MagicMaterials.CreateLitEmissiveBase(), "ML_LitEmissive");
            Save(MagicMaterials.CreateUnlitBase(), "ML_Unlit");
            Save(MagicMaterials.CreateAdditiveBase(), "ML_Additive");
            Save(MagicMaterials.CreateAlphaBase(), "ML_Alpha");

            string texPath = ResourcesDir + "/ML_SkyGradient.png";
            File.WriteAllBytes(texPath, SkyAndLight.CreateGradientTexture().EncodeToPNG());
            AssetDatabase.ImportAsset(texPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            var sky = MagicMaterials.CreateSkyBase(tex);
            if (sky != null) Save(sky, "ML_Sky");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void Save(Material m, string name)
        {
            string path = ResourcesDir + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = m.shader;
                existing.CopyPropertiesFromMaterial(m);
                existing.shaderKeywords = m.shaderKeywords;
                existing.renderQueue = m.renderQueue;
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(m, path);
            }
        }
    }
}
