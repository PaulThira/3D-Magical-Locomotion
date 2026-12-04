using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MagicalLocomotion.EditorTools
{
    /// <summary>
    /// Adds the flowery meadow (terrain hills, flowers, trees, rocks, butterflies) to the open scene.
    ///
    /// Menu: Magical Locomotion / Add Meadow To Open Scene. Running it again replaces the meadow.
    /// Undo (Ctrl+Z) removes it.
    ///
    /// One-shot: if the file "AddMeadowToSampleScene.pending" exists next to this script, the meadow
    /// is added to SampleScene automatically the next time Unity reloads scripts, the scene is saved,
    /// and the file is deleted so this happens only once.
    /// </summary>
    [InitializeOnLoad]
    public static class MeadowSetup
    {
        const string Marker = "Assets/MagicalLocomotion/Editor/AddMeadowToSampleScene.pending";
        const string GeneratedDir = "Assets/MagicalLocomotion/Generated/Meadow";
        const string RootName = "Meadow";
        const string SpawnName = "Player Spawn (Magical Locomotion)";

        static MeadowSetup()
        {
            EditorApplication.delayCall += TryAutoAdd;
        }

        static void TryAutoAdd()
        {
            if (!File.Exists(Marker)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryAutoAdd;
                return;
            }
            var scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.name != "SampleScene") return; // wait until SampleScene is the open scene

            AssetDatabase.DeleteAsset(Marker);
            AddMeadow(scene, save: true);
        }

        [MenuItem("Magical Locomotion/Add Meadow To Open Scene", priority = 5)]
        public static void AddMeadowToOpenScene() => AddMeadow(SceneManager.GetActiveScene(), save: false);

        static void AddMeadow(Scene scene, bool save)
        {
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName || g.name == SpawnName))
                Object.DestroyImmediate(old);
            // Loose terrains next to the meadow (e.g. made with "Create Neighbor Terrains"): the meadow
            // brings its own hills, so they go too.
            foreach (var stray in scene.GetRootGameObjects().Where(g => g.GetComponent<Terrain>() != null))
            {
                Debug.Log("[Magical Locomotion] Removing loose terrain " + stray.name + " (the meadow has its own hills).");
                Object.DestroyImmediate(stray);
            }

            try
            {
                EditorUtility.DisplayProgressBar("Magical Locomotion", "Preparing materials and sky...", 0.1f);
                MagicalLocomotionSetup.CreateMaterialAssets();
                GeneratedAssetBaker.Prepare(GeneratedDir);
                SkyAndLight.Apply();

                EditorUtility.DisplayProgressBar("Magical Locomotion", "Growing hills, flowers and trees...", 0.4f);
                var root = MeadowBuilder.Build();
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);

                EditorUtility.DisplayProgressBar("Magical Locomotion", "Saving generated assets...", 0.8f);
                GeneratedAssetBaker.Bake(root.gameObject, GeneratedDir);
                // Only rocks and water are batched as static: plants and trees stay movable, because Nature
                // makes them grow, Earth throws them about and Light turns them to chrome while you play.
                foreach (Transform group in root)
                    if (group.name == "Rocks" || group.name == "River And Lake") GeneratedAssetBaker.MarkStatic(group);
                Undo.RegisterCreatedObjectUndo(root.gameObject, "Add Meadow");

                // Spawn point: pressing Play builds the XR / desktop rig and the magic wheel here.
                var spawn = new GameObject(SpawnName);
                SceneManager.MoveGameObjectToScene(spawn, scene);
                spawn.transform.position = MeadowBuilder.SpawnPoint;
                spawn.AddComponent<MagicDemoBootstrap>().environment = MagicDemoBootstrap.Environment.None;
                Undo.RegisterCreatedObjectUndo(spawn, "Add Meadow");

                // Point the existing camera at the meadow so the Game view shows it too.
                var cam = Camera.main;
                if (cam != null)
                {
                    Undo.RecordObject(cam.transform, "Add Meadow");
                    cam.transform.SetPositionAndRotation(new Vector3(0f, 2.2f, -16f), Quaternion.Euler(6f, 0f, 0f));
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (save) EditorSceneManager.SaveScene(scene);

            var view = SceneView.lastActiveSceneView;
            if (view != null) view.LookAt(new Vector3(0f, 2f, 4f), Quaternion.Euler(22f, 0f, 0f), 40f);
            Debug.Log("[Magical Locomotion] Meadow added to " + scene.name + ". Press Play to walk around (WASD + mouse, or a Quest headset).");
        }
    }
}
