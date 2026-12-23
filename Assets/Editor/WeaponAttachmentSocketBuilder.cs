using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Idempotently adds modular AttachmentSocket snap points to all 9 weapon prefabs
    /// (Optic, Muzzle, Underbarrel, SideRail) and generates/assigns per-class
    /// WeaponAudioProfile assets wired to both WeaponCatalog and weapon prefabs.
    /// </summary>
    public static class WeaponAttachmentSocketBuilder
    {
        private const string WeaponsFolder = "Assets/_My Files/Prefabs/Weapons";
        private const string AudioProfilesFolder = "Assets/_My Files/Scriptable Objects/AudioProfiles";
        private const string CatalogPath = "Assets/_My Files/Scriptable Objects/WeaponCatalog.asset";
        private const string AttachmentSocketsRootName = "Attachment Sockets";

        [MenuItem("Tools/Weapon Simulator/Build Attachment Sockets & Audio Profiles")]
        public static void BuildAll()
        {
            var profiles = EnsureAudioProfiles();
            int updatedWeapons = SetupAttachmentSocketsAndAudio(profiles);
            UpdateCatalogAudioProfiles(profiles);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WeaponAttachmentSocketBuilder] Done! AudioProfiles={profiles.Count}, UpdatedWeapons={updatedWeapons}");
        }

        private static Dictionary<string, WeaponAudioProfile> EnsureAudioProfiles()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_My Files/Scriptable Objects"))
                AssetDatabase.CreateFolder("Assets/_My Files", "Scriptable Objects");
            if (!AssetDatabase.IsValidFolder(AudioProfilesFolder))
                AssetDatabase.CreateFolder("Assets/_My Files/Scriptable Objects", "AudioProfiles");

            var defs = new (string key, float pitchVar, float masterVol)[]
            {
                ("AR", 0.05f, 1.0f),
                ("Pistol", 0.08f, 0.90f),
                ("SMG", 0.07f, 0.95f),
                ("Shotgun", 0.04f, 1.08f),
                ("Sniper", 0.03f, 1.05f),
            };

            var result = new Dictionary<string, WeaponAudioProfile>();
            foreach (var d in defs)
            {
                string path = $"{AudioProfilesFolder}/AudioProfile_{d.key}.asset";
                var profile = AssetDatabase.LoadAssetAtPath<WeaponAudioProfile>(path);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<WeaponAudioProfile>();
                    profile.pitchVariance = d.pitchVar;
                    profile.masterVolume = d.masterVol;
                    AssetDatabase.CreateAsset(profile, path);
                }
                result[d.key] = profile;
            }
            return result;
        }

        private static string GetProfileKey(string weaponName)
        {
            if (weaponName.StartsWith("Pistol_")) return "Pistol";
            if (weaponName.StartsWith("SMG_")) return "SMG";
            if (weaponName.StartsWith("ShotGun_")) return "Shotgun";
            if (weaponName.StartsWith("Recon_")) return "Sniper";
            return "AR";
        }

        private static void UpdateCatalogAudioProfiles(Dictionary<string, WeaponAudioProfile> profiles)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WeaponCatalog>(CatalogPath);
            if (catalog == null || catalog.weapons == null) return;

            foreach (var entry in catalog.weapons)
            {
                if (entry == null) continue;
                string key = GetProfileKey(entry.id ?? string.Empty);
                if (profiles.TryGetValue(key, out var prof))
                    entry.audioProfile = prof;
            }
            EditorUtility.SetDirty(catalog);
        }

        private static int SetupAttachmentSocketsAndAudio(Dictionary<string, WeaponAudioProfile> profiles)
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { WeaponsFolder });
            int updated = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;

                var wb = root.GetComponent<WeaponBase>();
                if (wb != null)
                {
                    string key = GetProfileKey(root.name);
                    if (profiles.TryGetValue(key, out var prof))
                        wb.audioProfile = prof;
                }

                Transform partsRoot = root.transform.Find("Parts");
                Transform attachRoot = root.transform.Find(AttachmentSocketsRootName);
                if (attachRoot == null)
                {
                    var go = new GameObject(AttachmentSocketsRootName);
                    go.transform.SetParent(root.transform, false);
                    attachRoot = go.transform;
                }

                if (partsRoot != null)
                {
                    Bounds overall = ComputeLocalBounds(root.transform, partsRoot);
                    Transform railPart = FindPartContaining(partsRoot, "Rail", "Receiver_Up", "Receiver");
                    Transform barrelPart = FindPartContaining(partsRoot, "Barrel");
                    Transform guardPart = FindPartContaining(partsRoot, "BarrelGuard", "Grip");

                    // Optic socket on top rail/receiver
                    Vector3 opticPos = railPart != null
                        ? GetTopCenterLocal(root.transform, railPart) + new Vector3(0f, 0.012f, 0f)
                        : new Vector3(overall.center.x, overall.max.y + 0.01f, overall.center.z);
                    EnsureSocket(attachRoot, "Attach_Optic", AttachmentSlotType.Optic, "Optic Rail", opticPos);

                    // Muzzle socket at front tip of barrel
                    Vector3 muzzlePos = barrelPart != null
                        ? GetFrontCenterLocal(root.transform, barrelPart)
                        : new Vector3(overall.center.x, overall.center.y, overall.max.z);
                    EnsureSocket(attachRoot, "Attach_Muzzle", AttachmentSlotType.Muzzle, "Muzzle Thread", muzzlePos);

                    // Underbarrel & SideRail sockets on rifles/SMGs/shotguns
                    if (!root.name.StartsWith("Pistol_"))
                    {
                        Vector3 underPos = guardPart != null
                            ? GetBottomCenterLocal(root.transform, guardPart) + new Vector3(0f, -0.012f, 0.04f)
                            : new Vector3(overall.center.x, overall.min.y, overall.center.z + overall.extents.z * 0.35f);
                        EnsureSocket(attachRoot, "Attach_Underbarrel", AttachmentSlotType.Underbarrel, "Underbarrel Rail", underPos);

                        Vector3 sidePos = guardPart != null
                            ? GetRightSideCenterLocal(root.transform, guardPart) + new Vector3(0.012f, 0f, 0.04f)
                            : new Vector3(overall.max.x + 0.012f, overall.center.y, overall.center.z + overall.extents.z * 0.35f);
                        EnsureSocket(attachRoot, "Attach_SideRail", AttachmentSlotType.SideRail, "Tactical Side Rail", sidePos);
                    }
                    else
                    {
                        // Compact pistols get an under-frame tactical rail
                        Vector3 sidePos = new Vector3(overall.center.x, overall.min.y + 0.04f, overall.max.z - 0.04f);
                        EnsureSocket(attachRoot, "Attach_SideRail", AttachmentSlotType.SideRail, "Accessory Rail", sidePos);
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                updated++;
            }

            return updated;
        }

        private static void EnsureSocket(Transform parent, string name, AttachmentSlotType slotType, string label, Vector3 localPos)
        {
            Transform existing = parent.Find(name);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(name);
                go.transform.SetParent(parent, false);
            }

            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;

            var col = go.GetComponent<BoxCollider>();
            if (col == null) col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.08f, 0.08f, 0.09f);

            var sock = go.GetComponent<AttachmentSocket>();
            if (sock == null) sock = go.AddComponent<AttachmentSocket>();
            sock.acceptedSlot = slotType;
            sock.socketLabel = label;
            sock.showInteractableHoverMeshes = true;
            sock.recycleDelayTime = 0.5f;
        }

        private static Transform FindPartContaining(Transform partsRoot, params string[] keywords)
        {
            foreach (var kw in keywords)
            {
                foreach (Transform t in partsRoot)
                {
                    if (t.name.Contains(kw) && !t.name.Contains("Part"))
                        return t;
                }
            }
            return null;
        }

        private static Bounds ComputeLocalBounds(Transform root, Transform target)
        {
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(Vector3.zero, new Vector3(0.08f, 0.16f, 0.4f));

            Bounds b = TransformBounds(root, renderers[0]);
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(TransformBounds(root, renderers[i]));
            return b;
        }

        private static Bounds TransformBounds(Transform root, Renderer r)
        {
            Bounds wb = r.bounds;
            Vector3 c = root.InverseTransformPoint(wb.center);
            Vector3[] corners = new Vector3[8]
            {
                new Vector3(wb.min.x, wb.min.y, wb.min.z),
                new Vector3(wb.max.x, wb.min.y, wb.min.z),
                new Vector3(wb.min.x, wb.max.y, wb.min.z),
                new Vector3(wb.max.x, wb.max.y, wb.min.z),
                new Vector3(wb.min.x, wb.min.y, wb.max.z),
                new Vector3(wb.max.x, wb.min.y, wb.max.z),
                new Vector3(wb.min.x, wb.max.y, wb.max.z),
                new Vector3(wb.max.x, wb.max.y, wb.max.z),
            };
            Bounds lb = new Bounds(c, Vector3.zero);
            for (int i = 0; i < corners.Length; i++)
                lb.Encapsulate(root.InverseTransformPoint(corners[i]));
            return lb;
        }

        private static Vector3 GetTopCenterLocal(Transform root, Transform part)
        {
            var b = ComputeLocalBounds(root, part);
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        private static Vector3 GetFrontCenterLocal(Transform root, Transform part)
        {
            var b = ComputeLocalBounds(root, part);
            return new Vector3(b.center.x, b.center.y, b.max.z);
        }

        private static Vector3 GetBottomCenterLocal(Transform root, Transform part)
        {
            var b = ComputeLocalBounds(root, part);
            return new Vector3(b.center.x, b.min.y, b.center.z);
        }

        private static Vector3 GetRightSideCenterLocal(Transform root, Transform part)
        {
            var b = ComputeLocalBounds(root, part);
            return new Vector3(b.max.x, b.center.y, b.center.z);
        }
    }
}
