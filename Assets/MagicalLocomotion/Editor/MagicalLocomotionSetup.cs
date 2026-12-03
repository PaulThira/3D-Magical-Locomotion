using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MagicalLocomotion.EditorTools
{
    /// <summary>
    /// Menu "Magical Locomotion":
    ///   Create Fantasy Glade Scene  - builds the Elemental Glade in edit mode, saves all generated
    ///                                 meshes / materials / textures as assets, and writes a real scene
    ///                                 you can see and edit in the Scene view (only the player rig is
    ///                                 created at Play time).
    ///   Create Playground / Island Track Scene - scenes whose world is generated when you press Play.
    ///   Rebuild Materials           - base materials + sky in Resources (so shaders end up in builds).
    /// </summary>
    public static class MagicalLocomotionSetup
    {
        const string ResourcesDir = "Assets/MagicalLocomotion/Resources/MagicalLocomotion";
        const string GeneratedDir = "Assets/MagicalLocomotion/Generated/FantasyGlade";
        const string GladeScenePath = "Assets/Scenes/MagicalFantasyGlade.unity";

        // ------------------------------------------------------------------ fantasy glade (baked)

        [MenuItem("Magical Locomotion/Create Fantasy Glade Scene (editable)", priority = 0)]
        public static void CreateFantasyGladeScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateMaterialAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GeneratedAssetBaker.Prepare(GeneratedDir);

            var sun = CreateSun();
            SkyAndLight.Apply();
            RenderSettings.sun = sun;

            Transform glade;
            try
            {
                EditorUtility.DisplayProgressBar("Magical Locomotion", "Growing the Elemental Glade...", 0.3f);
                glade = FantasyGladeBuilder.Build();
                EditorUtility.DisplayProgressBar("Magical Locomotion", "Saving generated meshes and materials...", 0.7f);
                int count = GeneratedAssetBaker.Bake(glade.gameObject, GeneratedDir);
                Debug.Log($"[Magical Locomotion] Saved {count} generated assets to {GeneratedDir}.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            var boot = new GameObject("Magical Locomotion (player spawn)");
            boot.transform.position = FantasyGladeBuilder.SpawnPoint;
            boot.AddComponent<MagicDemoBootstrap>().environment = MagicDemoBootstrap.Environment.None;

            SaveAndRegister(scene, GladeScenePath);

            var view = SceneView.lastActiveSceneView;
            if (view != null) view.LookAt(new Vector3(0f, 4f, 0f), Quaternion.Euler(25f, 20f, 0f), 45f);
            Selection.activeGameObject = glade.gameObject;
            Debug.Log("[Magical Locomotion] Fantasy glade created at " + GladeScenePath + ". Edit it freely, then press Play.");
        }

        // ------------------------------------------------------------------ runtime-generated scenes

        [MenuItem("Magical Locomotion/Create Playground Scene", priority = 10)]
        public static void CreateDemoScene() =>
            CreateRuntimeScene(MagicDemoBootstrap.Environment.Playground, "Assets/Scenes/MagicalLocomotionDemo.unity");

        [MenuItem("Magical Locomotion/Create Island Track Scene", priority = 11)]
        public static void CreateTrackScene() =>
            CreateRuntimeScene(MagicDemoBootstrap.Environment.IslandTrack, "Assets/Scenes/MagicalLocomotionTrack.unity");

        static void CreateRuntimeScene(MagicDemoBootstrap.Environment environment, string scenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateMaterialAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = CreateSun();
            new GameObject("Magical Locomotion Demo").AddComponent<MagicDemoBootstrap>().environment = environment;

            // Bake the look into the scene so fog / skybox variants survive build stripping.
            SkyAndLight.Apply();
            RenderSettings.sun = sun;

            SaveAndRegister(scene, scenePath);
            Debug.Log("[Magical Locomotion] Scene created at " + scenePath + ". Its world is generated when you press Play.");
        }

        // ------------------------------------------------------------------ shared

        static Light CreateSun()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            return sun;
        }

        static void SaveAndRegister(Scene scene, string scenePath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(scenePath));
            EditorSceneManager.SaveScene(scene, scenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != scenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        [MenuItem("Magical Locomotion/Rebuild Materials", priority = 30)]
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
            importer.maxTextureSize = 2048;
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
