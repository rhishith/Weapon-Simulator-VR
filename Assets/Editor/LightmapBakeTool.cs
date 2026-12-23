using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Configures Quest-friendly conservative lightmap settings and bakes
    /// lighting synchronously for Main.unity.
    /// </summary>
    public static class LightmapBakeTool
    {
        private const string MainScenePath = "Assets/_My Files/Scenes/Main.unity";
        private const string LightingSettingsAssetPath = "Assets/_My Files/Scenes/Main_LightingSettings.lighting";

        [MenuItem("Tools/Weapon Simulator/Bake Main Scene Lightmaps")]
        public static void BakeMainScene()
        {
            if (EditorSceneManager.GetActiveScene().path != MainScenePath)
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            LightingSettings settings = Lightmapping.lightingSettings;
            if (settings == null)
            {
                settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsAssetPath);
                if (settings == null)
                {
                    settings = new LightingSettings { name = "Main_LightingSettings" };
                    AssetDatabase.CreateAsset(settings, LightingSettingsAssetPath);
                }
                Lightmapping.lightingSettings = settings;
            }

            // Conservative Quest-friendly settings
            settings.bakedGI = true;
#pragma warning disable CS0618
            settings.realtimeGI = false;
#pragma warning restore CS0618
            settings.mixedBakeMode = MixedLightingMode.Shadowmask;
            settings.directionalityMode = LightmapsMode.NonDirectional;
            settings.lightmapResolution = 20f;
            settings.lightmapMaxSize = 1024;
            settings.lightmapPadding = 4;
            settings.ao = false;
            settings.directSampleCount = 16;
            settings.indirectSampleCount = 64;
            settings.environmentSampleCount = 64;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            Debug.Log("[LightmapBakeTool] Starting synchronous lightmap bake for Main.unity...");
            bool success = Lightmapping.Bake();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

            if (success)
                Debug.Log("[LightmapBakeTool] Lightmap bake completed and Main.unity saved.");
            else
                Debug.LogWarning("[LightmapBakeTool] Lightmap bake finished with success=false. Check Lighting window / console for details.");
        }
    }
}
