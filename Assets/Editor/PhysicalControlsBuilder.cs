using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRWeaponSimulator.Editor
{
    /// <summary>
    /// Idempotently adds lightweight, non-intrusive physical trigger interactables
    /// (MagReleaseCatch and BoltCatchPaddle) to all weapon prefabs under a
    /// "Physical Controls" root without mutating Parts/, Sockets/, or Ghost Visuals/.
    /// </summary>
    public static class PhysicalControlsBuilder
    {
        private const string WeaponsFolder = "Assets/_My Files/Prefabs/Weapons";
        private const string PhysicalControlsRootName = "Physical Controls";
        private const string MagReleaseName = "MagReleaseCatch";
        private const string BoltCatchName = "BoltCatchPaddle";
        private const string ShotGunEName = "ShotGun_E";

        private static readonly Vector3 MagReleaseBoxSize = new Vector3(0.028f, 0.028f, 0.032f);
        private static readonly Vector3 BoltCatchBoxSize = new Vector3(0.026f, 0.028f, 0.038f);

        [MenuItem("Tools/Weapon Simulator/Add Physical Mag Release & Bolt Catch")]
        public static void BuildAll()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { WeaponsFolder });
            int processedCount = 0;
            int magReleaseCount = 0;
            int boltCatchCount = 0;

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
                        Debug.LogWarning($"[PhysicalControlsBuilder] Skipping '{root.name}' — no WeaponBase component found.");
                        continue;
                    }

                    Transform controlsRoot = root.transform.Find(PhysicalControlsRootName);
                    if (controlsRoot == null)
                    {
                        var controlsGo = new GameObject(PhysicalControlsRootName);
                        controlsGo.transform.SetParent(root.transform, false);
                        controlsRoot = controlsGo.transform;
                    }

                    Transform socketsRoot = root.transform.Find("Sockets");
                    WeaponSocket[] sockets = socketsRoot != null
                        ? socketsRoot.GetComponentsInChildren<WeaponSocket>(true)
                        : Array.Empty<WeaponSocket>();

                    // 1. Magazine Release Catch (skip ShotGun_E which has no mag socket)
                    WeaponSocket magSocket = FindMagazineSocket(weaponBase, sockets);
                    if (!string.Equals(root.name, ShotGunEName, StringComparison.OrdinalIgnoreCase) && magSocket != null)
                    {
                        Transform magReleaseT = GetOrCreateChild(controlsRoot, MagReleaseName);
                        magReleaseT.localPosition = ComputeMagReleaseLocalPosition(root.transform, magSocket);
                        magReleaseT.localRotation = Quaternion.identity;
                        magReleaseT.localScale = Vector3.one;

                        ConfigureTriggerBox(magReleaseT.gameObject, MagReleaseBoxSize);
                        GetOrAddComponent<XRSimpleInteractable>(magReleaseT.gameObject);

                        var magButton = GetOrAddComponent<MagazineReleaseButton>(magReleaseT.gameObject);
                        magButton.weaponBase = weaponBase;
                        magButton.triggerOnSelect = true;
                        magButton.triggerOnHover = false;

                        magReleaseCount++;
                    }
                    else
                    {
                        // Ensure ShotGun_E (or any mag-less weapon) does not retain a stale MagReleaseCatch
                        Transform existingMagRelease = controlsRoot.Find(MagReleaseName);
                        if (existingMagRelease != null)
                            UnityEngine.Object.DestroyImmediate(existingMagRelease.gameObject);
                    }

                    // 2. Bolt Catch / Slide Release Paddle
                    WeaponSlide slide = weaponBase.weaponSlide != null
                        ? weaponBase.weaponSlide
                        : root.GetComponentInChildren<WeaponSlide>(true);
                    WeaponSocket slideSocket = FindSlideSocket(slide, sockets);

                    Transform boltCatchT = GetOrCreateChild(controlsRoot, BoltCatchName);
                    boltCatchT.localPosition = ComputeBoltCatchLocalPosition(root.transform, slideSocket, slide);
                    boltCatchT.localRotation = Quaternion.identity;
                    boltCatchT.localScale = Vector3.one;

                    ConfigureTriggerBox(boltCatchT.gameObject, BoltCatchBoxSize);
                    GetOrAddComponent<XRSimpleInteractable>(boltCatchT.gameObject);

                    var boltCatch = GetOrAddComponent<WeaponBoltCatch>(boltCatchT.gameObject);
                    boltCatch.weaponBase = weaponBase;
                    boltCatch.weaponSlide = slide;
                    boltCatch.triggerOnSelect = true;
                    boltCatch.triggerOnHover = false;

                    boltCatchCount++;
                    processedCount++;

                    EditorUtility.SetDirty(root);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PhysicalControlsBuilder] Completed on {processedCount} weapons (MagRelease={magReleaseCount}, BoltCatch={boltCatchCount}).");
        }

        private static WeaponSocket FindMagazineSocket(WeaponBase weaponBase, WeaponSocket[] sockets)
        {
            if (weaponBase.magazineSocket != null)
                return weaponBase.magazineSocket;

            for (int i = 0; i < sockets.Length; i++)
            {
                WeaponSocket s = sockets[i];
                if (s == null) continue;
                if (s.isMagazineSocket || s.name.IndexOf("Mag", StringComparison.OrdinalIgnoreCase) >= 0)
                    return s;
            }

            return null;
        }

        private static WeaponSocket FindSlideSocket(WeaponSlide slide, WeaponSocket[] sockets)
        {
            if (slide != null && slide.socket != null)
                return slide.socket;

            string[] slideKeywords = { "Slide", "Bolt", "Charge", "Charging", "Rack", "Pump" };
            for (int k = 0; k < slideKeywords.Length; k++)
            {
                string kw = slideKeywords[k];
                for (int i = 0; i < sockets.Length; i++)
                {
                    WeaponSocket s = sockets[i];
                    if (s == null) continue;
                    if (s.name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                        return s;
                }
            }

            if (slide != null)
            {
                for (int i = 0; i < sockets.Length; i++)
                {
                    WeaponSocket s = sockets[i];
                    if (s != null && string.Equals(s.name, slide.name, StringComparison.OrdinalIgnoreCase))
                        return s;
                }
            }

            return null;
        }

        private static Vector3 ComputeMagReleaseLocalPosition(Transform weaponRoot, WeaponSocket magSocket)
        {
            if (TryGetLocalBounds(weaponRoot, magSocket.expectedPart != null ? magSocket.expectedPart.transform : null, out Bounds partBounds))
            {
                // Upper-right edge beside the magazine socket
                return new Vector3(
                    partBounds.max.x + 0.012f,
                    partBounds.max.y - 0.010f,
                    partBounds.center.z + 0.010f);
            }

            Vector3 localPos = weaponRoot.InverseTransformPoint(magSocket.transform.position);
            return localPos + new Vector3(0.025f, 0.030f, 0.010f);
        }

        private static Vector3 ComputeBoltCatchLocalPosition(Transform weaponRoot, WeaponSocket slideSocket, WeaponSlide slide)
        {
            Transform refTransform = null;
            if (slideSocket != null && slideSocket.expectedPart != null)
                refTransform = slideSocket.expectedPart.transform;
            else if (slide != null)
                refTransform = slide.transform;

            if (TryGetLocalBounds(weaponRoot, refTransform, out Bounds partBounds))
            {
                // Left edge beside the slide/bolt socket
                return new Vector3(
                    partBounds.min.x - 0.012f,
                    partBounds.center.y,
                    partBounds.center.z);
            }

            Vector3 anchor = slideSocket != null
                ? weaponRoot.InverseTransformPoint(slideSocket.transform.position)
                : (slide != null ? weaponRoot.InverseTransformPoint(slide.transform.position) : new Vector3(0f, 0.04f, 0f));

            return anchor + new Vector3(-0.025f, 0f, 0f);
        }

        private static bool TryGetLocalBounds(Transform root, Transform target, out Bounds localBounds)
        {
            localBounds = default;
            if (target == null)
                return false;

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return false;

            bool hasAny = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Bounds wb = renderers[i].bounds;
                Vector3 c = wb.center;
                Vector3 e = wb.extents;

                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 worldCorner = new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz);
                    Vector3 localCorner = root.InverseTransformPoint(worldCorner);
                    if (!hasAny)
                    {
                        localBounds = new Bounds(localCorner, Vector3.zero);
                        hasAny = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(localCorner);
                    }
                }
            }

            return hasAny;
        }

        private static Transform GetOrCreateChild(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child == null)
            {
                var go = new GameObject(childName);
                go.transform.SetParent(parent, false);
                child = go.transform;
            }
            return child;
        }

        private static void ConfigureTriggerBox(GameObject go, Vector3 size)
        {
            BoxCollider box = GetOrAddComponent<BoxCollider>(go);
            box.center = Vector3.zero;
            box.size = size;
            box.isTrigger = true;
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null)
                comp = go.AddComponent<T>();
            return comp;
        }
    }
}
