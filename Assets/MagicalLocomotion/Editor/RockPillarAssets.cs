using System.IO;
using UnityEditor;
using UnityEngine;

namespace MagicalLocomotion.EditorTools
{
    /// <summary>
    /// Saves the Earth rock pillar (see <see cref="RockPillar"/>) as real project assets, so it can be
    /// placed in scenes, inspected and tweaked like any model:
    ///   Assets/MagicalLocomotion/Art/RockPillar/
    ///     RockPillar_Mesh_0..3.asset    the four shape variants (one unit tall, base at y = 0)
    ///     RockPillar_Rock / _Crack / _Top.mat
    ///     RockPillar_0..3.prefab        3 m tall pillars with a mesh collider, ready to drag into a scene
    ///
    /// Menu: Magical Locomotion / Create Rock Pillar Assets (running it again overwrites them).
    /// The assets are also created once automatically if they do not exist yet.
    /// </summary>
    [InitializeOnLoad]
    public static class RockPillarAssets
    {
        public const string Folder = "Assets/MagicalLocomotion/Art/RockPillar";
        const float PrefabHeight = 3f;
        const float PrefabDiameter = 1f;

        static RockPillarAssets()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (SessionState.GetBool("ML_RockPillarChecked", false)) return;
                SessionState.SetBool("ML_RockPillarChecked", true);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/RockPillar_0.prefab") == null) Create();
            };
        }

        [MenuItem("Magical Locomotion/Create Rock Pillar Assets", priority = 31)]
        public static void Create()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();

            var mats = new[]
            {
                SaveMaterial(MagicMaterials.Lit(RockPillar.RockColor, 0.05f), "RockPillar_Rock"),
                SaveMaterial(MagicMaterials.Lit(RockPillar.CrackColor, 0.02f), "RockPillar_Crack"),
                SaveMaterial(MagicMaterials.Lit(RockPillar.TopColor, 0.05f), "RockPillar_Top"),
            };

            for (int i = 0; i < RockPillar.VariantCount; i++)
            {
                var mesh = SaveMesh(RockPillar.BuildMesh(1000 + i * 7919), "RockPillar_Mesh_" + i);

                var root = new GameObject("RockPillar_" + i);
                var rock = new GameObject("Rock");
                rock.transform.SetParent(root.transform, false);
                rock.transform.localScale = new Vector3(PrefabDiameter, PrefabHeight, PrefabDiameter);
                rock.AddComponent<MeshFilter>().sharedMesh = mesh;
                rock.AddComponent<MeshRenderer>().sharedMaterials = mats;
                rock.AddComponent<MeshCollider>().sharedMesh = mesh;

                PrefabUtility.SaveAsPrefabAsset(root, Folder + "/RockPillar_" + i + ".prefab");
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Magical Locomotion: rock pillar assets saved to " + Folder);
        }

        static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = Folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            // Keep the asset (and its GUID, so prefabs and scenes stay linked), replace its content.
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static Material SaveMaterial(Material m, string name)
        {
            string path = Folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(m, path);
                return m;
            }
            existing.shader = m.shader;
            existing.CopyPropertiesFromMaterial(m);
            existing.shaderKeywords = m.shaderKeywords;
            EditorUtility.SetDirty(existing);
            return existing;
        }
    }
}
