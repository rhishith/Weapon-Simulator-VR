using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Batch-populates realistic display names, masses (kg), and descriptions across all
    /// PartData assets, fixes SMG_N_Tigger typo preserving GUIDs, generates WeaponCatalog.asset,
    /// and ensures all 9 weapon prefabs include WeaponInputBridge and WeaponExplodedView.
    /// </summary>
    public static class PartDataPopulator
    {
        private const string PartDataRoot = "Assets/_My Files/Part Data";
        private const string WeaponsFolder = "Assets/_My Files/Prefabs/Weapons";
        private const string CatalogPath = "Assets/_My Files/Scriptable Objects/WeaponCatalog.asset";

        [MenuItem("Tools/Weapon Simulator/Populate Part Data, Catalog & Prefabs")]
        public static void PopulateAll()
        {
            FixKnownTypos();
            int updatedParts = PopulateAllPartData();
            BuildWeaponCatalog();
            int updatedPrefabs = EnhanceWeaponPrefabs();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PartDataPopulator] Done! Updated {updatedParts} PartData assets, built WeaponCatalog, and enhanced {updatedPrefabs} weapon prefabs.");
        }

        private static void FixKnownTypos()
        {
            const string typoPath = "Assets/_My Files/Part Data/SMG_N/SMG_N_Tigger.asset";
            if (AssetDatabase.LoadAssetAtPath<PartData>(typoPath) != null)
            {
                string err = AssetDatabase.RenameAsset(typoPath, "SMG_N_Trigger");
                if (string.IsNullOrEmpty(err))
                    Debug.Log("[PartDataPopulator] Renamed SMG_N_Tigger.asset -> SMG_N_Trigger.asset (GUID preserved).");
                else
                    Debug.LogWarning($"[PartDataPopulator] Rename warning: {err}");
            }
        }

        private static int PopulateAllPartData()
        {
            string[] guids = AssetDatabase.FindAssets("t:PartData", new[] { PartDataRoot });
            int count = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<PartData>(path);
                if (data == null) continue;

                string rawName = System.IO.Path.GetFileNameWithoutExtension(path);
                bool isPistol = rawName.StartsWith("Pistol_");
                bool isSmg = rawName.StartsWith("SMG_");
                bool isShotgun = rawName.StartsWith("ShotGun_");
                bool isSniper = rawName.StartsWith("Recon_");

                data.partName = FormatPartDisplayName(rawName);
                data.weight = EstimatePartWeight(rawName, data.type, isPistol, isSmg, isShotgun, isSniper);
                data.description = GenerateDescription(rawName, data.type, isPistol, isSmg, isShotgun, isSniper);

                EditorUtility.SetDirty(data);
                count++;
            }

            return count;
        }

        private static void BuildWeaponCatalog()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_My Files/Scriptable Objects"))
                AssetDatabase.CreateFolder("Assets/_My Files", "Scriptable Objects");

            var catalog = AssetDatabase.LoadAssetAtPath<WeaponCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<WeaponCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.weapons = new List<WeaponCatalogEntry>
            {
                MakeEntry("AR_B", "AR-15 CQB CARBINE (AR_B)", "AR-B", "ASSAULT RIFLE  |  5.56x45mm NATO  |  SEMI / AUTO", true),
                MakeEntry("AR_C", "AR-15 MODULAR RIFLE (AR_C)", "AR-C", "ASSAULT RIFLE  |  5.56x45mm NATO  |  SEMI / AUTO", true),
                MakeEntry("Pistol_G", "TACTICAL 9MM PISTOL (Pistol_G)", "Pistol-G", "SIDEARM HANDGUN  |  9x19mm PARABELLUM  |  SEMI", true),
                MakeEntry("Pistol_K", "COMPACT COMBAT PISTOL (Pistol_K)", "Pistol-K", "SIDEARM HANDGUN  |  9x19mm PARABELLUM  |  SEMI", true),
                MakeEntry("Recon_P_PreSet", "RECON-P PRECISION SNIPER", "Recon-P", "SNIPER PLATFORM  |  7.62x51mm NATO  |  BOLT ACTION", true),
                MakeEntry("ShotGun_C", "COMBAT PUMP SHOTGUN (ShotGun_C)", "ShotGun-C", "SHOTGUN PLATFORM  |  12 GAUGE  |  MAG-FED PUMP", true),
                MakeEntry("ShotGun_E", "ENFORCER TACTICAL SHOTGUN (ShotGun_E)", "ShotGun-E", "SHOTGUN PLATFORM  |  12 GAUGE  |  TUBE-FED PUMP", false),
                MakeEntry("SMG_F", "SUBMACHINE GUN MK-F (SMG_F)", "SMG-F", "SUBMACHINE GUN  |  9x19mm  |  HIGH CYCLIC RATE", true),
                MakeEntry("SMG_N", "COMPACT PDW SUBMACHINE (SMG_N)", "SMG-N", "PERSONAL DEFENSE  |  9x19mm  |  HIGH CYCLIC RATE", true),
            };

            EditorUtility.SetDirty(catalog);
        }

        private static WeaponCatalogEntry MakeEntry(string id, string displayName, string shortLabel, string category, bool hasMag)
        {
            return new WeaponCatalogEntry
            {
                id = id,
                displayName = displayName,
                shortLabel = shortLabel,
                categoryLine = category,
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WeaponsFolder}/{id}.prefab"),
                hasDetachableMagazine = hasMag,
                spawnPosition = new Vector3(-0.10f, 1.32f, 0.80f),
                spawnEulerAngles = new Vector3(0f, 90f, 0f)
            };
        }

        private static int EnhanceWeaponPrefabs()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { WeaponsFolder });
            int count = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;

                bool changed = false;
                if (root.GetComponent<WeaponInputBridge>() == null)
                {
                    root.AddComponent<WeaponInputBridge>();
                    changed = true;
                }
                if (root.GetComponent<WeaponExplodedView>() == null)
                {
                    root.AddComponent<WeaponExplodedView>();
                    changed = true;
                }

                // Sync Rigidbody mass to sum of PartData weights, disable throwOnDetach on kinematic parts,
                // and remove unintended WeaponSecondaryGrip from Pistol_G_BarrelGuard
                var wb = root.GetComponent<WeaponBase>();
                if (wb != null)
                {
                    wb.AutoCollectParts();
                    foreach (var p in wb.allParts)
                    {
                        if (p == null) continue;

                        if (p.data != null && p.TryGetComponent<Rigidbody>(out var rb))
                        {
                            if (!Mathf.Approximately(rb.mass, p.data.weight))
                            {
                                rb.mass = Mathf.Max(0.05f, p.data.weight);
                                changed = true;
                            }
                        }

                        if (p.TryGetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(out var grab) && grab.throwOnDetach)
                        {
                            grab.throwOnDetach = false;
                            changed = true;
                        }

                        if (p.name == "Pistol_G_BarrelGuard")
                        {
                            var strayGrip = p.GetComponent<WeaponSecondaryGrip>();
                            if (strayGrip != null)
                            {
                                Object.DestroyImmediate(strayGrip);
                                changed = true;
                            }
                        }
                    }
                }

                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    count++;
                }

                PrefabUtility.UnloadPrefabContents(root);
            }

            return count;
        }

        private static string FormatPartDisplayName(string raw)
        {
            string cleaned = raw.Replace("_Tigger", "_Trigger").Replace("_", " ").Trim();
            return cleaned;
        }

        private static float EstimatePartWeight(string rawName, PartType type, bool isPistol, bool isSmg, bool isShotgun, bool isSniper)
        {
            if (rawName.Contains("Receiver_Down")) return isSmg ? 0.42f : 0.62f;
            if (rawName.Contains("Receiver_Up")) return isSmg ? 0.38f : 0.54f;
            if (rawName.Contains("BarrelGuard")) return isShotgun ? 0.34f : 0.28f;
            if (rawName.Contains("Bipod")) return 0.38f;
            if (rawName.Contains("Sight_Back_Part")) return 0.05f;
            if (rawName.Contains("Receiver_Part")) return 0.09f;

            return type switch
            {
                PartType.Magazine => isPistol ? 0.22f : (isShotgun ? 0.36f : (isSniper ? 0.45f : 0.32f)),
                PartType.Barrel => isPistol ? 0.16f : (isSniper ? 1.45f : (isShotgun ? 0.92f : (isSmg ? 0.42f : 0.78f))),
                PartType.Slide => isPistol ? 0.32f : (isSniper ? 0.38f : (isShotgun ? 0.40f : 0.34f)),
                PartType.Bolt => 0.34f,
                PartType.Stock => isSniper ? 0.85f : (isShotgun ? 0.48f : (isSmg ? 0.29f : 0.36f)),
                PartType.Sight => 0.11f,
                PartType.Muzzle => 0.12f,
                PartType.Receiver => isPistol ? 0.28f : (isSniper ? 1.25f : (isShotgun ? 0.88f : 0.68f)),
                PartType.Trigger => isPistol ? 0.08f : 0.14f,
                PartType.Grip => isPistol ? 0.09f : 0.18f,
                PartType.Rail => 0.15f,
                _ => 0.20f
            };
        }

        private static string GenerateDescription(string rawName, PartType type, bool isPistol, bool isSmg, bool isShotgun, bool isSniper)
        {
            if (rawName.Contains("Receiver_Down"))
                return "Machined lower receiver chassis housing the fire control group, trigger pin bores, and magazine well.";
            if (rawName.Contains("Receiver_Up"))
                return "Upper receiver housing with precision bolt guide channels and optics mounting surface.";
            if (rawName.Contains("BarrelGuard"))
                return isShotgun
                    ? "Ribbed pump-action forend allowing positive cycle traction during wet or gloved handling."
                    : "Ventilated forward handguard shielding the barrel while providing two-handed support leverage.";
            if (rawName.Contains("Bipod"))
                return "Folding dual-leg stabilization bipod engineered for prone precision shooting.";
            if (rawName.Contains("Sight_Back_Part"))
                return "Fine windage/elevation aperture leaf securing zero alignment on the rear iron sight.";
            if (rawName.Contains("Receiver_Part"))
                return "Retention plate / auxiliary receiver sub-assembly locking internal pins and spring tension.";

            return type switch
            {
                PartType.Magazine => isShotgun
                    ? "Detachable high-capacity 12-gauge box magazine with steel feed lips."
                    : "Detachable box magazine featuring a heat-treated follower and high-tension spring.",
                PartType.Barrel => isSniper
                    ? "Heavy free-floated match barrel lapped for sub-MOA 7.62mm ballistic consistency."
                    : (isShotgun
                        ? "Thick-walled 12-gauge smoothbore cylinder barrel rated for magnum pressure loads."
                        : "Cold hammer-forged rifled barrel engineered for thermal stability and accuracy."),
                PartType.Slide => isPistol
                    ? "Reciprocating steel slide containing breech face, extractor, and recoil spring channel."
                    : (isSniper
                        ? "Precision locking bolt assembly with oversized handle for gloved rapid cycling."
                        : "Smooth-cycling bolt carrier group with cam pin, firing pin, and extractor claw."),
                PartType.Stock => "Ergonomic buttstock transferring recoil straight into the shooter's shoulder pocket.",
                PartType.Sight => "Low-profile protective iron sight blade designed for fast target acquisition.",
                PartType.Muzzle => "Ported muzzle device redirecting high-pressure gases to dampen recoil and rise.",
                PartType.Receiver => "Core structural frame uniting the barrel, action, fire control group, and furniture.",
                PartType.Trigger => "Crisp single-stage trigger pack with internal safety engagement surfaces.",
                PartType.Grip => "Textured ergonomic grip surface improving weapon control and wrist alignment.",
                PartType.Rail => "MIL-STD-1913 Picatinny rail segment supporting modular optics and accessories.",
                _ => "Precision-fitted modular firearm sub-component designed for field maintenance."
            };
        }
    }
}
