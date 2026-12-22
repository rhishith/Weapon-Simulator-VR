using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Idempotently enhances Main.unity with Quest-friendly workbench lighting,
    /// subtle ACES post-processing, an organized magnetic parts tray anchor,
    /// and an under-table drop recovery safety volume.
    /// </summary>
    public static class WorkbenchScenePolish
    {
        private const string MainScenePath = "Assets/_My Files/Scenes/Main.unity";
        private const string PostProfilePath = "Assets/_My Files/Materials/WorkbenchVolumeProfile.asset";

        [MenuItem("Tools/Weapon Simulator/Setup Workbench Scene & Polish")]
        public static void SetupScene()
        {
            if (EditorSceneManager.GetActiveScene().path != MainScenePath)
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            EnsureWorkbenchLight();
            EnsureGlobalVolume();
            var tray = EnsurePartsTray();
            EnsureDropRecovery(tray.transform);

            // Wire tray into WorkbenchHUD if present
            var hud = Object.FindAnyObjectByType<VRWeaponSimulator.UI.WorkbenchHUD>();
            if (hud != null)
            {
                hud.partsTray = tray;
                EditorUtility.SetDirty(hud);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[WorkbenchScenePolish] Workbench lighting, URP volume, magnetic tray, and drop recovery configured in Main.unity.");
        }

        private static void EnsureWorkbenchLight()
        {
            const string lightName = "WorkbenchKeyLight";
            var existing = GameObject.Find(lightName);
            if (existing != null) return;

            var go = new GameObject(lightName);
            go.transform.position = new Vector3(0.0f, 2.35f, 0.72f);
            go.transform.LookAt(new Vector3(0.0f, 1.16f, 0.80f));

            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(0.95f, 0.97f, 1.0f);
            light.intensity = 6.5f;
            light.range = 4.5f;
            light.spotAngle = 72f;
            light.innerSpotAngle = 42f;
            // Soft baked/mixed shadow-free fill keeps Quest frame budgets crisp
            light.shadows = LightShadows.None;
            Undo.RegisterCreatedObjectUndo(go, "Create Workbench Key Light");
        }

        private static void EnsureGlobalVolume()
        {
            const string volName = "WorkbenchPostProcessVolume";
            var existing = GameObject.Find(volName);
            if (existing != null) return;

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProfilePath);
            }

            if (!profile.Has<Tonemapping>())
            {
                var tm = profile.Add<Tonemapping>(true);
                tm.mode.Override(TonemappingMode.ACES);
            }
            if (!profile.Has<Bloom>())
            {
                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.1f);
                bloom.intensity.Override(0.22f);
                bloom.scatter.Override(0.55f);
                bloom.highQualityFiltering.Override(false); // Quest-friendly
            }
            EditorUtility.SetDirty(profile);

            var go = new GameObject(volName);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
            Undo.RegisterCreatedObjectUndo(go, "Create Workbench Volume");
        }

        private static WeaponPartsTray EnsurePartsTray()
        {
            const string trayName = "WorkbenchPartsTray";
            var existing = GameObject.Find(trayName);
            if (existing != null)
            {
                var existingTray = existing.GetComponent<WeaponPartsTray>();
                if (existingTray != null) return existingTray;
                return existing.AddComponent<WeaponPartsTray>();
            }

            var go = new GameObject(trayName);
            go.transform.position = new Vector3(-0.62f, 1.04f, 0.78f);
            go.transform.rotation = Quaternion.identity;

            var tray = go.AddComponent<WeaponPartsTray>();
            tray.columns = 3;
            tray.spacingX = 0.22f;
            tray.spacingZ = 0.16f;
            tray.surfaceHeightOffset = 0.04f;

            // Subtle dark metallic tray base visual
            var matGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            matGo.name = "MagneticTrayMat";
            matGo.transform.SetParent(go.transform, false);
            matGo.transform.localPosition = new Vector3(0f, -0.005f, -0.18f);
            matGo.transform.localScale = new Vector3(0.76f, 0.01f, 0.62f);

            var col = matGo.GetComponent<Collider>();
            if (col != null) col.enabled = true;

            var mr = matGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                const string trayMatPath = "Assets/_My Files/Materials/M_MagneticTray.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(trayMatPath);
                if (mat == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    if (shader != null)
                    {
                        mat = new Material(shader);
                        mat.name = "M_MagneticTray";
                        var baseCol = new Color(0.11f, 0.13f, 0.17f);
                        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
                        mat.color = baseCol;
                        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
                        AssetDatabase.CreateAsset(mat, trayMatPath);
                    }
                }
                if (mat != null) mr.sharedMaterial = mat;
            }

            Undo.RegisterCreatedObjectUndo(go, "Create Workbench Parts Tray");
            return tray;
        }

        private static void EnsureDropRecovery(Transform recoveryAnchor)
        {
            const string recName = "WorkbenchDropRecovery";
            var existing = GameObject.Find(recName);
            if (existing != null) return;

            var go = new GameObject(recName);
            go.transform.position = new Vector3(0f, 0.05f, 0.80f);

            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(12f, 0.4f, 12f);

            var rec = go.AddComponent<WeaponDropRecovery>();
            rec.recoveryAnchor = recoveryAnchor;
            rec.fallbackPosition = new Vector3(0f, 1.25f, 0.80f);
            Undo.RegisterCreatedObjectUndo(go, "Create Drop Recovery Volume");
        }
    }
}
