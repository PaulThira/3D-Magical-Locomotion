using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MagicalLocomotion.EditorTools
{
    /// <summary>
    /// Saves everything a builder created only in memory (meshes, materials, textures, terrain data,
    /// terrain layers) as assets in one folder, so a scene built in edit mode survives save / reopen.
    /// </summary>
    public static class GeneratedAssetBaker
    {
        /// <summary>Call before building: empties the folder and makes builders create fresh materials.</summary>
        public static void Prepare(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
            MagicMaterials.ResetGenerated();
            WorldKit.ResetMaterials();
        }

        public static int Bake(GameObject root, string folder)
        {
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            var saved = new HashSet<Object>();
            int n = 0;

            void SaveObject(Object o, string ext)
            {
                if (o == null || EditorUtility.IsPersistent(o) || saved.Contains(o)) return;
                string name = string.IsNullOrEmpty(o.name) ? o.GetType().Name : o.name;
                foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
                AssetDatabase.CreateAsset(o, $"{folder}/{name}_{n++}{ext}");
                saved.Add(o);
            }

            void SaveMaterial(Material m)
            {
                if (m == null || EditorUtility.IsPersistent(m)) return;
                foreach (string prop in m.GetTexturePropertyNames())
                    SaveObject(m.GetTexture(prop), ".asset");
                SaveObject(m, ".mat");
            }

            foreach (var t in root.GetComponentsInChildren<Terrain>(true))
            {
                var data = t.terrainData;
                if (data == null) continue;
                foreach (var layer in data.terrainLayers)
                {
                    if (layer == null) continue;
                    SaveObject(layer.diffuseTexture, ".asset");
                    SaveObject(layer.normalMapTexture, ".asset");
                    SaveObject(layer, ".terrainlayer");
                }
                SaveObject(data, ".asset");
                SaveMaterial(t.materialTemplate);
            }

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) SaveMaterial(m);
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                SaveObject(mf.sharedMesh, ".asset");
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
                SaveObject(mc.sharedMesh, ".asset");

            AssetDatabase.SaveAssets();
            return n;
        }

        /// <summary>Marks plain decoration as batching-static (fewer draw calls on Quest).</summary>
        public static void MarkStatic(Transform group)
        {
            foreach (var r in group.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponentInParent<Bobber>() != null) continue;
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.BatchingStatic;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
            }
        }
    }
}
