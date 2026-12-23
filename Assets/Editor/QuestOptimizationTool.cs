using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Quest / Android XR optimization helper:
    /// 1) Configures explicit Android ASTC 6x6 texture compression overrides on Morgue Room PBR.
    /// 2) Marks static environment geometry in Main.unity with BatchingStatic flags.
    /// </summary>
    public static class QuestOptimizationTool
    {
        private const string MorgueRoot = "Assets/Packages/Morgue Room PBR";
        private const string MainScenePath = "Assets/_My Files/Scenes/Main.unity";

        private static readonly string[] StaticPropPrefixes =
        {
            "wall_", "floor_", "ceiling_", "door_", "doubledoor_",
            "corpse_drawer", "autopsy_table", "shelf", "cabinet",
            "desk", "table", "drain_decal", "brain_jar", "trash_can",
            "instrument_tray"
        };

        [MenuItem("Tools/Weapon Simulator/Apply Quest Optimizations (ASTC + Static Batching)")]
        public static void ApplyAll()
        {
            int updatedTextures = ApplyMorgueAndroidAstcOverrides();
            int staticObjects = MarkMainSceneStaticProps();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[QuestOptimizationTool] Done! Android ASTC overrides updated={updatedTextures}, StaticBatching objects marked={staticObjects}");
        }

        private static int ApplyMorgueAndroidAstcOverrides()
        {
            if (!AssetDatabase.IsValidFolder(MorgueRoot))
            {
                Debug.LogWarning($"[QuestOptimizationTool] Folder not found: {MorgueRoot}");
                return 0;
            }

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { MorgueRoot });
            int updated = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                var android = importer.GetPlatformTextureSettings("Android");
                bool isNormal = importer.textureType == TextureImporterType.NormalMap;
                TextureImporterFormat targetFormat = isNormal
                    ? TextureImporterFormat.ASTC_6x6
                    : TextureImporterFormat.ASTC_6x6;
                int targetSize = isNormal ? 1024 : 1024;

                if (android.overridden && android.format == targetFormat && android.maxTextureSize == targetSize)
                    continue;

                android.name = "Android";
                android.overridden = true;
                android.maxTextureSize = targetSize;
                android.format = targetFormat;
                android.compressionQuality = 50;
                importer.SetPlatformTextureSettings(android);
                importer.SaveAndReimport();
                updated++;
            }

            return updated;
        }

        private static int MarkMainSceneStaticProps()
        {
            if (EditorSceneManager.GetActiveScene().path != MainScenePath)
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            int marked = 0;
            var allObjects = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
            foreach (var t in allObjects)
            {
                if (t == null || t.GetComponentInParent<WeaponBase>() != null) continue;
                if (!MatchesStaticPrefix(t.name)) continue;

                foreach (var childT in t.GetComponentsInChildren<Transform>(true))
                {
                    if (childT == null) continue;
                    var flags = GameObjectUtility.GetStaticEditorFlags(childT.gameObject);
                    var desired = flags | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI;
                    if (flags != desired)
                    {
                        GameObjectUtility.SetStaticEditorFlags(childT.gameObject, desired);
                        marked++;
                    }
                }
            }

            if (marked > 0)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            }

            return marked;
        }

        private static bool MatchesStaticPrefix(string objName)
        {
            for (int i = 0; i < StaticPropPrefixes.Length; i++)
            {
                if (objName.StartsWith(StaticPropPrefixes[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
