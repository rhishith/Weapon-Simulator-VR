using UnityEditor;
using UnityEngine;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Creates/loads M_XRay.mat using the WeaponSimulator/XRayCutaway shader and attaches
    /// WeaponXRayController (with xrayMaterial assigned) to all weapon prefabs.
    /// </summary>
    public static class XRaySetupTool
    {
        private const string WeaponsFolder = "Assets/_My Files/Prefabs/Weapons";

        [MenuItem("Tools/Weapon Simulator/Setup X-Ray Material & Weapons")]
        public static void CreateMaterialAndAttachToWeapons()
        {
            Material xrayMat = WeaponXRayController.CreateOrLoadXRayMaterial();
            if (xrayMat == null)
            {
                Debug.LogError($"[XRaySetupTool] Failed to create or load '{WeaponXRayController.DefaultXRayMaterialAssetPath}'. Ensure shader '{WeaponXRayController.XRayShaderName}' compiled without errors.");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { WeaponsFolder });
            int processed = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null)
                    continue;

                try
                {
                    WeaponBase weaponBase = root.GetComponent<WeaponBase>();
                    if (weaponBase == null)
                    {
                        Debug.LogWarning($"[XRaySetupTool] Skipping '{root.name}' — no WeaponBase component found.");
                        continue;
                    }

                    WeaponXRayController xray = root.GetComponent<WeaponXRayController>();
                    if (xray == null)
                        xray = root.AddComponent<WeaponXRayController>();

                    xray.weaponBase = weaponBase;
                    xray.xrayMaterial = xrayMat;

                    EditorUtility.SetDirty(xray);
                    EditorUtility.SetDirty(root);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    processed++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[XRaySetupTool] Saved '{WeaponXRayController.DefaultXRayMaterialAssetPath}' and wired WeaponXRayController on {processed} weapon prefab(s).");
        }
    }
}
