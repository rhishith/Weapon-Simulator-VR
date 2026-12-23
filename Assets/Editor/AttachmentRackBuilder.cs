using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Idempotently places a compact Modular Attachment Rack on the left side of
    /// autopsy_table in Main.unity with 8 curated VR-ready optics, muzzles, grips,
    /// lasers, and lights ready to grab and snap onto weapon AttachmentSockets.
    /// </summary>
    public static class AttachmentRackBuilder
    {
        private const string MainScenePath = "Assets/_My Files/Scenes/Main.unity";
        private const string RackObjectName = "WorkbenchAttachmentRack";
        private const string TrayMatPath = "Assets/_My Files/Materials/M_MagneticTray.mat";

        private static readonly string[] CuratedAttachmentPaths =
        {
            "Assets/_My Files/Prefabs/Attachments/Optic/Optic_RedDot_A.prefab",
            "Assets/_My Files/Prefabs/Attachments/Optic/Optic_Holo_B.prefab",
            "Assets/_My Files/Prefabs/Attachments/Muzzle/Muzzle_Suppressor_A.prefab",
            "Assets/_My Files/Prefabs/Attachments/Muzzle/Muzzle_Brake_A.prefab",
            "Assets/_My Files/Prefabs/Attachments/Underbarrel/Grip_Forward_A.prefab",
            "Assets/_My Files/Prefabs/Attachments/Underbarrel/Bipod_A.prefab",
            "Assets/_My Files/Prefabs/Attachments/SideRail/Laser_Tactical_Right.prefab",
            "Assets/_My Files/Prefabs/Attachments/SideRail/Light_Tactical_Left.prefab"
        };

        [MenuItem("Tools/Weapon Simulator/Build Attachment Rack in Main.unity")]
        public static void BuildRack()
        {
            if (EditorSceneManager.GetActiveScene().path != MainScenePath)
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            var existing = GameObject.Find(RackObjectName);
            if (existing != null)
                Undo.DestroyObjectImmediate(existing);

            var rackGo = new GameObject(RackObjectName);
            Undo.RegisterCreatedObjectUndo(rackGo, "Create Attachment Rack");

            // Placed cleanly on left end of autopsy_table (X=[-2.459, 0.615], maxY=1.144)
            // Leaves clear margin from WorkbenchPartsTray (left edge X=-1.60)
            rackGo.transform.position = new Vector3(-2.04f, 1.150f, 0.80f);
            rackGo.transform.rotation = Quaternion.identity;

            // Base mat visual
            var baseMat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseMat.name = "AttachmentRackBase";
            baseMat.transform.SetParent(rackGo.transform, false);
            baseMat.transform.localPosition = new Vector3(0f, -0.005f, 0f);
            baseMat.transform.localScale = new Vector3(0.60f, 0.01f, 0.72f);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(TrayMatPath);
            if (mat != null)
            {
                var mr = baseMat.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = mat;
            }

            // Lay out 8 attachments in a 2-column x 4-row grid
            int cols = 2;
            int rows = 4;
            float spacingX = 0.24f;
            float spacingZ = 0.16f;
            int placed = 0;

            for (int i = 0; i < CuratedAttachmentPaths.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CuratedAttachmentPaths[i]);
                if (prefab == null)
                {
                    Debug.LogWarning($"[AttachmentRackBuilder] Missing attachment prefab: {CuratedAttachmentPaths[i]}");
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                if (instance == null) continue;

                instance.transform.SetParent(rackGo.transform, false);

                int col = i % cols;
                int row = i / cols;
                float x = (col - (cols - 1) * 0.5f) * spacingX;
                float z = ((rows - 1) * 0.5f - row) * spacingZ;
                instance.transform.localPosition = new Vector3(x, 0.045f, z);
                instance.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                // Keep resting cleanly on the rack until grabbed by player
                if (instance.TryGetComponent<Rigidbody>(out var rb))
                {
                    rb.isKinematic = true;
                }

                // Disable throwOnDetach on kinematic rack attachment
                if (instance.TryGetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(out var grab))
                {
                    grab.throwOnDetach = false;
                }

                // Lift bottom bounds flush onto rack surface (local Y = 0)
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    Bounds b = renderers[0].bounds;
                    for (int r = 1; r < renderers.Length; r++)
                        b.Encapsulate(renderers[r].bounds);
                    float rackTopY = rackGo.transform.position.y;
                    float deltaY = (rackTopY + 0.004f) - b.min.y;
                    instance.transform.position += new Vector3(0f, deltaY, 0f);
                }

                placed++;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log($"[AttachmentRackBuilder] Placed {placed} curated attachments on {RackObjectName} in Main.unity.");
        }
    }
}
