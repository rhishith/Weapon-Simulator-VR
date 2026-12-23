using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Builds lightweight VR-ready modular attachment prefab variants under
    /// Assets/_My Files/Prefabs/Attachments/ from curated prefabs in Assets/Packages/.
    /// Never mutates source assets in Assets/Packages/.
    /// </summary>
    public static class AttachmentSetupTool
    {
        private const string OutputRoot = "Assets/_My Files/Prefabs/Attachments";

        private struct AttachmentSpec
        {
            public readonly string AssetName;
            public readonly string DisplayName;
            public readonly AttachmentSlotType SlotType;
            public readonly float WeightKg;
            public readonly string Description;
            public readonly string SourcePrefabPath;

            public AttachmentSpec(
                string assetName,
                string displayName,
                AttachmentSlotType slotType,
                float weightKg,
                string description,
                string sourcePrefabPath)
            {
                AssetName = assetName;
                DisplayName = displayName;
                SlotType = slotType;
                WeightKg = weightKg;
                Description = description;
                SourcePrefabPath = sourcePrefabPath;
            }
        }

        private static readonly AttachmentSpec[] CuratedLibrary =
        {
            // Optics
            new AttachmentSpec(
                "Optic_RedDot_A", "Micro Red Dot A", AttachmentSlotType.Optic, 0.14f,
                "Compact 1x parallax-free red dot optic for rapid close-quarters target acquisition.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Optics/Optics/Optic_A.prefab"),
            new AttachmentSpec(
                "Optic_Holo_B", "Holographic Sight B", AttachmentSlotType.Optic, 0.28f,
                "Wide-window holographic sight built for unobstructed situational awareness.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Optics/Optics/Optic_B.prefab"),
            new AttachmentSpec(
                "Optic_Reflex_C", "Reflex Optic C", AttachmentSlotType.Optic, 0.20f,
                "Low-profile open reflex sight with crisp center reticle.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Optics/Optics/Optic_C.prefab"),
            new AttachmentSpec(
                "Optic_Combo_J", "Magnifier Combo J", AttachmentSlotType.Optic, 0.46f,
                "Flip-to-side magnifier paired with a 1x tactical optic for mid-range flexibility.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Optics/Optics_Combo/Optic_J.prefab"),
            new AttachmentSpec(
                "Optic_IronSight_G", "Backup Iron Sight G", AttachmentSlotType.Optic, 0.08f,
                "Lightweight rail-mounted backup iron sight assembly.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Optics/Optics_IronSight/Optic_G.prefab"),
            new AttachmentSpec(
                "Optic_Recon_A", "Recon Scope A", AttachmentSlotType.Optic, 0.62f,
                "Variable-power magnified optic engineered for precision long-range observation.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Optics/Optics_Recon/Optic_Recon_A.prefab"),
            new AttachmentSpec(
                "Optic_Pistol_A", "Pistol Mini Sight A", AttachmentSlotType.Optic, 0.05f,
                "Slide-mounted micro reflex optic for compact sidearms.",
                "Assets/Packages/Low Poly Pistol Weapon Pack 2/Prefabs/Attachments/Optics/Optic_Pistol_A.prefab"),
            new AttachmentSpec(
                "Optic_Pistol_B", "Pistol Mini Sight B", AttachmentSlotType.Optic, 0.06f,
                "Reinforced hood micro optic designed for heavy-recoil handguns.",
                "Assets/Packages/Low Poly Pistol Weapon Pack 2/Prefabs/Attachments/Optics/Optic_Pistol_B.prefab"),

            // Muzzles
            new AttachmentSpec(
                "Muzzle_Suppressor_A", "Tactical Suppressor A", AttachmentSlotType.Muzzle, 0.42f,
                "Multi-baffle cylindrical suppressor that reduces acoustic report and muzzle flash.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Barrels/Muzzles/Muzzle_Suppressor_A.prefab"),
            new AttachmentSpec(
                "Muzzle_Suppressor_B", "Compact Suppressor B", AttachmentSlotType.Muzzle, 0.34f,
                "Shortened suppressor tuned for maneuverability in confined environments.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Barrels/Muzzles/Muzzle_Suppressor_B.prefab"),
            new AttachmentSpec(
                "Muzzle_Brake_A", "Muzzle Brake A", AttachmentSlotType.Muzzle, 0.14f,
                "Dual-chamber lateral brake that vents gases sideways to tame felt recoil.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Barrels/Muzzles/Muzzle_Brake_A.prefab"),
            new AttachmentSpec(
                "Muzzle_Brake_B", "Muzzle Brake B", AttachmentSlotType.Muzzle, 0.16f,
                "Aggressive ported brake designed for rapid follow-up shot stability.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Barrels/Muzzles/Muzzle_Brake_B.prefab"),
            new AttachmentSpec(
                "Muzzle_FlashHider_A", "Flash Hider A", AttachmentSlotType.Muzzle, 0.10f,
                "Slotted prong flash suppressor that disperses muzzle signature.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Barrels/Muzzles/Muzzle_Flash Hider_A.prefab"),
            new AttachmentSpec(
                "Muzzle_Pistol_Suppressor_A", "Pistol Suppressor A", AttachmentSlotType.Muzzle, 0.24f,
                "Lightweight baffled pistol suppressor optimized for cycling reliability.",
                "Assets/Packages/Low Poly Pistol Weapon Pack 2/Prefabs/Attachments/Muzzles/Muzzle_Pistol_Suppressor_A.prefab"),
            new AttachmentSpec(
                "Muzzle_Pistol_Brake_A", "Pistol Compensator A", AttachmentSlotType.Muzzle, 0.09f,
                "Top-ported handgun compensator that reduces muzzle flip.",
                "Assets/Packages/Low Poly Pistol Weapon Pack 2/Prefabs/Attachments/Muzzles/Muzzle_Pistol_Brake_A.prefab"),
            new AttachmentSpec(
                "Muzzle_ShotGun_Choke_A", "Shotgun Choke A", AttachmentSlotType.Muzzle, 0.15f,
                "Extended threaded choke tube engineered to tighten pellet spread.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Barrels/Muzzles_ShotGun/Muzzle_ShotGun_Shoke_A.prefab"),

            // Underbarrel
            new AttachmentSpec(
                "Grip_Forward_A", "Vertical Foregrip A", AttachmentSlotType.Underbarrel, 0.13f,
                "Polymer vertical grip providing stable support-hand leverage.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/UnderBarrels/ForwardGrips/ForwardGrip_A.prefab"),
            new AttachmentSpec(
                "Grip_Forward_B", "Angled Foregrip B", AttachmentSlotType.Underbarrel, 0.11f,
                "Ergonomic angled grip promoting a high C-clamp weapon hold.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/UnderBarrels/ForwardGrips/ForwardGrip_B.prefab"),
            new AttachmentSpec(
                "Grip_Forward_C", "Stubby Foregrip C", AttachmentSlotType.Underbarrel, 0.09f,
                "Compact handstop grip minimizing snag profile on lower rails.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/UnderBarrels/ForwardGrips/ForwardGrip_C.prefab"),
            new AttachmentSpec(
                "Bipod_A", "Folding Bipod A", AttachmentSlotType.Underbarrel, 0.36f,
                "Deployable twin-leg bipod offering steady prone and benchrest support.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/UnderBarrels/Bipods/Bipod_A.prefab"),
            new AttachmentSpec(
                "Bayonet_A", "Tactical Bayonet A", AttachmentSlotType.Underbarrel, 0.32f,
                "Rail-mountable utility bayonet for close-quarters display configurations.",
                "Assets/Packages/Low Poly SMG Weapon Pack 3/Prefabs/Attachments/UnderBarrels/Bayonets/Bayonet_A.prefab"),

            // SideRail
            new AttachmentSpec(
                "Laser_Tactical_Left", "Tactical Laser (Left)", AttachmentSlotType.SideRail, 0.16f,
                "Left-rail laser aiming module for point-shooting alignment.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Accessories/Tatical Lasers/Laser_A_Left.prefab"),
            new AttachmentSpec(
                "Laser_Tactical_Right", "Tactical Laser (Right)", AttachmentSlotType.SideRail, 0.16f,
                "Right-rail laser aiming module for point-shooting alignment.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Accessories/Tatical Lasers/Laser_A_Right.prefab"),
            new AttachmentSpec(
                "Light_Tactical_Left", "Weapon Light (Left)", AttachmentSlotType.SideRail, 0.18f,
                "Left-rail LED tactical flashlight housing.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Accessories/Tatical Lights/Light_A_Left.prefab"),
            new AttachmentSpec(
                "Light_Tactical_Right", "Weapon Light (Right)", AttachmentSlotType.SideRail, 0.18f,
                "Right-rail LED tactical flashlight housing.",
                "Assets/Packages/Low Poly Weapon Pack 4_MW_1/Prefabs/Previous/Attachments/Accessories/Tatical Lights/Light_A_Right.prefab"),
            new AttachmentSpec(
                "Laser_Pistol_A", "Pistol Laser Module A", AttachmentSlotType.SideRail, 0.08f,
                "Low-profile under-rail laser designator for sidearms.",
                "Assets/Packages/Low Poly Pistol Weapon Pack 2/Prefabs/Attachments/Accessories/Tatical Lasers/Laser_Pistol_A.prefab"),
            new AttachmentSpec(
                "Light_Pistol_A", "Pistol Weapon Light A", AttachmentSlotType.SideRail, 0.11f,
                "Compact accessory-rail flashlight tailored to pistol dust covers.",
                "Assets/Packages/Low Poly Pistol Weapon Pack 2/Prefabs/Attachments/Accessories/Tatical Lights/Light_Pistol_A.prefab")
        };

        [MenuItem("Tools/Weapon Simulator/Build Universal Attachment Library")]
        public static void BuildLibraryMenu()
        {
            int count = BuildLibrary();
            Debug.Log($"[AttachmentSetupTool] Built {count} VR-ready attachment prefab variants under '{OutputRoot}'.");
        }

        /// <summary>
        /// Creates or refreshes VR-ready modular attachment prefabs without modifying Assets/Packages/.
        /// </summary>
        public static int BuildLibrary()
        {
            EnsureFolder(OutputRoot);
            int createdCount = 0;

            for (int i = 0; i < CuratedLibrary.Length; i++)
            {
                var spec = CuratedLibrary[i];
                var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.SourcePrefabPath);
                if (sourcePrefab == null)
                {
                    Debug.LogWarning($"[AttachmentSetupTool] Missing source prefab: '{spec.SourcePrefabPath}' (skipping '{spec.AssetName}').");
                    continue;
                }

                string slotFolder = $"{OutputRoot}/{spec.SlotType}";
                EnsureFolder(slotFolder);
                string outputPath = $"{slotFolder}/{spec.AssetName}.prefab";

                var root = new GameObject(spec.AssetName);
                try
                {
                    var visual = PrefabUtility.InstantiatePrefab(sourcePrefab, root.transform) as GameObject;
                    if (visual != null)
                    {
                        visual.transform.localPosition = Vector3.zero;
                        visual.transform.localRotation = Quaternion.identity;
                        visual.transform.localScale = Vector3.one;
                    }

                    FitBoxColliderToRenderers(root);

                    var rb = root.AddComponent<Rigidbody>();
                    rb.mass = Mathf.Max(0.02f, spec.WeightKg);
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;

                    var grab = root.AddComponent<XRGrabInteractable>();
                    grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                    grab.throwOnDetach = true;
                    grab.useDynamicAttach = true;

                    var attachment = root.AddComponent<WeaponAttachment>();
                    attachment.displayName = spec.DisplayName;
                    attachment.slotType = spec.SlotType;
                    attachment.weightKg = spec.WeightKg;
                    attachment.description = spec.Description;

                    PrefabUtility.SaveAsPrefabAsset(root, outputPath);
                    createdCount += 1;
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return createdCount;
        }

        private static void FitBoxColliderToRenderers(GameObject root)
        {
            var box = root.AddComponent<BoxCollider>();
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                box.center = Vector3.zero;
                box.size = new Vector3(0.05f, 0.05f, 0.05f);
                return;
            }

            bool hasBounds = false;
            Bounds localBounds = default;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null)
                    continue;

                Bounds wb = r.bounds;
                Vector3 extents = wb.extents;

                // Encapsulate all 8 world-bounds corners transformed into root local space.
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 cornerWorld = wb.center + Vector3.Scale(extents, new Vector3(sx, sy, sz));
                            Vector3 cornerLocal = root.transform.InverseTransformPoint(cornerWorld);
                            if (!hasBounds)
                            {
                                localBounds = new Bounds(cornerLocal, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(cornerLocal);
                            }
                        }
                    }
                }
            }

            if (!hasBounds)
            {
                box.center = Vector3.zero;
                box.size = new Vector3(0.05f, 0.05f, 0.05f);
                return;
            }

            box.center = localBounds.center;
            box.size = new Vector3(
                Mathf.Max(0.015f, localBounds.size.x),
                Mathf.Max(0.015f, localBounds.size.y),
                Mathf.Max(0.015f, localBounds.size.z));
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
                return;

            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
