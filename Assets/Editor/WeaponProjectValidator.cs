using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VRWeaponSimulator.UI;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Automated validation checks for weapon prefabs, PartData assets, WeaponCatalog,
    /// and Main.unity workbench wiring. Usable from menu or Unity CLI (-executeMethod).
    /// </summary>
    public static class WeaponProjectValidator
    {
        private const string WeaponsFolder = "Assets/_My Files/Prefabs/Weapons";
        private const string PartDataFolder = "Assets/_My Files/Part Data";
        private const string CatalogPath = "Assets/_My Files/Scriptable Objects/WeaponCatalog.asset";
        private const string MainScenePath = "Assets/_My Files/Scenes/Main.unity";

        [MenuItem("Tools/Weapon Simulator/Run Validation Checks")]
        public static void RunAllChecks()
        {
            var errors = new List<string>();
            int checkedWeapons = CheckWeaponPrefabs(errors);
            int checkedParts = CheckPartDataAssets(errors);
            int checkedCatalog = CheckWeaponCatalog(errors);
            int checkedButtons = CheckMainSceneWiring(errors);

            if (errors.Count > 0)
            {
                string summary = $"[Validator] FAILED with {errors.Count} error(s):\n- " + string.Join("\n- ", errors);
                Debug.LogError(summary);
                if (Application.isBatchMode)
                    throw new Exception(summary);
                return;
            }

            Debug.Log($"[Validator] PASSED ALL CHECKS! Weapons={checkedWeapons}, PartData={checkedParts}, CatalogEntries={checkedCatalog}, PersistentUIButtons={checkedButtons}");
        }

        private static int CheckWeaponPrefabs(List<string> errors)
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { WeaponsFolder });
            if (guids.Length != 9)
                errors.Add($"Expected 9 weapon prefabs, found {guids.Length}.");

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { errors.Add($"Failed to load prefab: {path}"); continue; }

                if (prefab.GetComponent<WeaponBase>() == null) errors.Add($"{prefab.name}: missing WeaponBase.");
                if (prefab.GetComponent<WeaponInputBridge>() == null) errors.Add($"{prefab.name}: missing WeaponInputBridge.");
                if (prefab.GetComponent<WeaponExplodedView>() == null) errors.Add($"{prefab.name}: missing WeaponExplodedView.");
                if (prefab.GetComponentInChildren<WeaponGhostVisualController>(true) == null) errors.Add($"{prefab.name}: missing WeaponGhostVisualController.");
                if (prefab.GetComponentInChildren<WeaponSlide>(true) == null) errors.Add($"{prefab.name}: missing WeaponSlide.");

                var partsRoot = prefab.transform.Find("Parts");
                var socketsRoot = prefab.transform.Find("Sockets");
                if (partsRoot == null || socketsRoot == null)
                {
                    errors.Add($"{prefab.name}: missing Parts or Sockets root.");
                    continue;
                }

                var sockets = socketsRoot.GetComponentsInChildren<WeaponSocket>(true);
                if (partsRoot.childCount != sockets.Length)
                    errors.Add($"{prefab.name}: Parts ({partsRoot.childCount}) != Sockets ({sockets.Length}).");

                foreach (var s in sockets)
                {
                    if (s.expectedPart == null) errors.Add($"{prefab.name}/{s.name}: null expectedPart.");
                    else if (s.expectedPart.data == null) errors.Add($"{prefab.name}/{s.expectedPart.name}: null PartData.");
                    if (s.ghostMesh == null) errors.Add($"{prefab.name}/{s.name}: null ghostMesh.");
                }

                if (HasDependencyCycle(sockets))
                    errors.Add($"{prefab.name}: cycle detected in requiredSockets.");
            }

            return guids.Length;
        }

        private static int CheckPartDataAssets(List<string> errors)
        {
            string[] guids = AssetDatabase.FindAssets("t:PartData", new[] { PartDataFolder });
            if (guids.Length < 84)
                errors.Add($"Expected at least 84 PartData assets, found {guids.Length}.");

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<PartData>(path);
                if (data == null) { errors.Add($"Failed to load PartData: {path}"); continue; }
                if (string.IsNullOrWhiteSpace(data.partName)) errors.Add($"{path}: empty partName.");
                if (string.IsNullOrWhiteSpace(data.description)) errors.Add($"{path}: empty description.");
                if (data.weight <= 0f) errors.Add($"{path}: weight must be > 0.");
                if (path.Contains("Tigger")) errors.Add($"{path}: typo 'Tigger' still present.");
            }

            return guids.Length;
        }

        private static int CheckWeaponCatalog(List<string> errors)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponCatalog>(CatalogPath);
            if (catalog == null)
            {
                errors.Add($"Missing WeaponCatalog at {CatalogPath}.");
                return 0;
            }

            if (catalog.weapons.Count != 9)
                errors.Add($"Expected 9 WeaponCatalog entries, found {catalog.weapons.Count}.");

            foreach (var entry in catalog.weapons)
            {
                if (entry == null) { errors.Add("Null entry in WeaponCatalog."); continue; }
                if (entry.prefab == null) errors.Add($"WeaponCatalog entry '{entry.id}' has null prefab.");
                if (string.IsNullOrWhiteSpace(entry.displayName)) errors.Add($"WeaponCatalog entry '{entry.id}' has empty displayName.");
                if (string.IsNullOrWhiteSpace(entry.categoryLine)) errors.Add($"WeaponCatalog entry '{entry.id}' has empty categoryLine.");
            }

            var sgE = catalog.FindByPrefabName("ShotGun_E");
            if (sgE == null) errors.Add("ShotGun_E missing from WeaponCatalog.");
            else if (sgE.hasDetachableMagazine) errors.Add("ShotGun_E should have hasDetachableMagazine = false.");

            return catalog.weapons.Count;
        }

        private static int CheckMainSceneWiring(List<string> errors)
        {
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            var hud = UnityEngine.Object.FindAnyObjectByType<WorkbenchHUD>();
            if (hud == null) { errors.Add("Main.unity missing WorkbenchHUD."); return 0; }
            if (hud.weaponCatalog == null) errors.Add("WorkbenchHUD.weaponCatalog is null.");
            if (hud.partsTray == null) errors.Add("WorkbenchHUD.partsTray is null.");
            if (hud.tutorialController == null) errors.Add("WorkbenchHUD.tutorialController is null.");
            if (hud.explodedButtonText == null) errors.Add("WorkbenchHUD.explodedButtonText is null.");
            if (hud.tutorialButtonText == null) errors.Add("WorkbenchHUD.tutorialButtonText is null.");

            if (UnityEngine.Object.FindAnyObjectByType<WeaponPartsTray>() == null)
                errors.Add("Main.unity missing WeaponPartsTray.");
            if (UnityEngine.Object.FindAnyObjectByType<WeaponDropRecovery>() == null)
                errors.Add("Main.unity missing WeaponDropRecovery.");
            if (GameObject.Find("WorkbenchKeyLight") == null)
                errors.Add("Main.unity missing WorkbenchKeyLight.");
            if (GameObject.Find("WorkbenchPostProcessVolume") == null)
                errors.Add("Main.unity missing WorkbenchPostProcessVolume.");

            var buttons = hud.GetComponentsInChildren<Button>(true);
            int persistentCount = 0;
            foreach (var b in buttons)
            {
                if (b.onClick.GetPersistentEventCount() == 0)
                    errors.Add($"Button '{b.name}' has 0 persistent onClick listeners.");
                else
                    persistentCount++;
            }

            return persistentCount;
        }

        private static bool HasDependencyCycle(WeaponSocket[] sockets)
        {
            var state = new Dictionary<WeaponSocket, int>();

            bool Dfs(WeaponSocket s)
            {
                if (s == null) return false;
                if (state.TryGetValue(s, out int st))
                    return st == 1;

                state[s] = 1;
                if (s.requiredSockets != null)
                {
                    foreach (var req in s.requiredSockets)
                    {
                        if (Dfs(req)) return true;
                    }
                }
                state[s] = 2;
                return false;
            }

            foreach (var s in sockets)
            {
                if (Dfs(s)) return true;
            }
            return false;
        }
    }
}
