using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Idempotently builds a 3-plate reactive steel target gallery downrange inside Main.unity
    /// and attaches WeaponFiringController across all weapon prefabs.
    /// </summary>
    public static class FiringRangeBuilder
    {
        private const string MainScenePath = "Assets/_My Files/Scenes/Main.unity";
        private const string GalleryObjectName = "TestTargetGallery";
        private const string WeaponsFolder = "Assets/_My Files/Prefabs/Weapons";

        private static readonly float[] TargetOffsetsX = { -0.75f, 0.0f, 0.75f };

        [MenuItem("Tools/Weapon Simulator/Build Test Target Gallery")]
        public static void BuildGallery()
        {
            if (EditorSceneManager.GetActiveScene().path != MainScenePath)
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            GameObject existing = GameObject.Find(GalleryObjectName);
            if (existing != null)
                Undo.DestroyObjectImmediate(existing);

            GameObject gallery = new GameObject(GalleryObjectName);
            Undo.RegisterCreatedObjectUndo(gallery, "Build Test Target Gallery");

            // Placed cleanly downrange inside the room far wall, elevated at torso/eye height
            gallery.transform.position = new Vector3(0f, 1.25f, 4.2f);
            gallery.transform.rotation = Quaternion.identity;

            Material steelMat = CreateOrLoadMaterial(
                "Assets/_My Files/Materials/M_TargetSteel.mat",
                new Color(0.55f, 0.58f, 0.62f, 1f),
                0.85f,
                0.55f
            );

            Material bullseyeMat = CreateOrLoadMaterial(
                "Assets/_My Files/Materials/M_TargetBullseye.mat",
                new Color(0.92f, 0.36f, 0.14f, 1f),
                0.15f,
                0.45f
            );

            Material frameMat = CreateOrLoadMaterial(
                "Assets/_My Files/Materials/M_TargetFrame.mat",
                new Color(0.16f, 0.17f, 0.19f, 1f),
                0.6f,
                0.35f
            );

            // Horizontal steel mounting rail behind the three targets
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "GallerySupportRail";
            rail.transform.SetParent(gallery.transform, false);
            rail.transform.localPosition = new Vector3(0f, -0.02f, 0.04f);
            rail.transform.localScale = new Vector3(2.15f, 0.06f, 0.06f);
            AssignMaterial(rail, frameMat);

            // Left and right support legs extending down toward floor
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leg.name = side < 0 ? "SupportLeg_Left" : "SupportLeg_Right";
                leg.transform.SetParent(gallery.transform, false);
                leg.transform.localPosition = new Vector3(side * 0.98f, -0.64f, 0.04f);
                leg.transform.localScale = new Vector3(0.06f, 1.24f, 0.06f);
                AssignMaterial(leg, frameMat);
            }

            // Build 3 reactive steel silhouette/plate targets spaced at X = -0.75, 0.0, +0.75
            for (int i = 0; i < TargetOffsetsX.Length; i++)
            {
                float x = TargetOffsetsX[i];

                GameObject targetRoot = new GameObject($"SteelTarget_{i + 1}");
                targetRoot.transform.SetParent(gallery.transform, false);
                targetRoot.transform.localPosition = new Vector3(x, 0.01f, 0f);
                targetRoot.transform.localRotation = Quaternion.identity;

                // Bottom-hinge pivot so knockback tilts backward naturally
                GameObject pivot = new GameObject("TiltPivot");
                pivot.transform.SetParent(targetRoot.transform, false);
                pivot.transform.localPosition = Vector3.zero;
                pivot.transform.localRotation = Quaternion.identity;

                GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.name = "PlateMesh";
                plate.transform.SetParent(pivot.transform, false);
                plate.transform.localPosition = new Vector3(0f, 0.16f, 0f);
                plate.transform.localScale = new Vector3(0.28f, 0.32f, 0.025f);
                AssignMaterial(plate, steelMat);

                // Inner orange aiming zone for clear sight picture at 4m
                GameObject bullseye = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bullseye.name = "BullseyeAccent";
                bullseye.transform.SetParent(plate.transform, false);
                bullseye.transform.localPosition = new Vector3(0f, 0.05f, -0.55f);
                bullseye.transform.localScale = new Vector3(0.45f, 0.42f, 0.18f);
                Collider accentCol = bullseye.GetComponent<Collider>();
                if (accentCol != null)
                    Object.DestroyImmediate(accentCol);
                AssignMaterial(bullseye, bullseyeMat);

                ReactiveTarget reactive = targetRoot.AddComponent<ReactiveTarget>();
                reactive.tiltPivot = pivot.transform;
                reactive.targetRenderers = targetRoot.GetComponentsInChildren<Renderer>(true);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log($"[FiringRangeBuilder] Built {GalleryObjectName} with {TargetOffsetsX.Length} reactive steel targets in Main.unity.");
        }

        [MenuItem("Tools/Weapon Simulator/Attach Firing Controller to All Weapons")]
        public static void AttachToAllWeapons()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { WeaponsFolder });
            int updated = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;

                try
                {
                    if (root.GetComponent<WeaponBase>() == null)
                        continue;

                    WeaponFiringController controller = root.GetComponent<WeaponFiringController>();
                    if (controller == null)
                        controller = root.AddComponent<WeaponFiringController>();

                    controller.autoSizeByWeaponType = true;
                    controller.maxMagazineCapacity = controller.ResolveDefaultCapacity();
                    controller.currentAmmo = controller.maxMagazineCapacity;

                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    updated++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[FiringRangeBuilder] Attached/verified WeaponFiringController on {updated} weapon prefabs.");
        }

        private static Material CreateOrLoadMaterial(string assetPath, Color color, float metallic, float smoothness)
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
                return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", smoothness);

            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }

        private static void AssignMaterial(GameObject go, Material mat)
        {
            if (go == null || mat == null) return;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
                mr.sharedMaterial = mat;
        }
    }
}
