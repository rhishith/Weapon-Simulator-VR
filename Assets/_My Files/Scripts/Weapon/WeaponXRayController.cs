using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Toggles an engineering X-ray cutaway view on outer weapon shell parts while keeping
    /// internal moving components opaque, and provides a clean slow-motion toggle.
    /// Attach to any WeaponBase root object.
    /// </summary>
    public class WeaponXRayController : MonoBehaviour
    {
        public const string XRayShaderName = "WeaponSimulator/XRayCutaway";
        public const string DefaultXRayMaterialAssetPath = "Assets/_My Files/Materials/M_XRay.mat";
        private const float BaseFixedDeltaTime = 0.02f;
        private const string BarrelGuardToken = "BarrelGuard";
        private const string GhostsRootName = "Ghosts";

        private static readonly Color DefaultBaseColor = new Color(0.08f, 0.55f, 0.95f, 0.16f);
        private static readonly Color DefaultRimColor = new Color(0.35f, 0.92f, 1.0f, 0.9f);
        private const float DefaultRimPower = 2.5f;

        [Header("References")]
        [Tooltip("WeaponBase on this weapon. Auto-resolved from this GameObject or parent if unassigned.")]
        public WeaponBase weaponBase;

        [Tooltip("Optional X-ray material asset. Falls back to CreateOrLoadXRayMaterial() if unassigned.")]
        public Material xrayMaterial;

        [Header("Slow Motion")]
        [Tooltip("Time.timeScale applied while slow motion is active.")]
        [Range(0.05f, 1f)]
        public float slowMotionTimeScale = 0.25f;

        [Header("Shell Filtering")]
        [Tooltip("Treat any renderer whose GameObject or ancestor name contains 'BarrelGuard' as an outer shell.")]
        public bool includeBarrelGuardByName = true;

        private readonly Dictionary<Renderer, Material[]> _originalMaterials = new Dictionary<Renderer, Material[]>();
        private Material _runtimeCreatedMaterial;
        private bool _isXRayActive;
        private bool _isSlowMotionActive;
        private bool _materialsCached;

        public bool IsXRayActive => _isXRayActive;
        public bool IsSlowMotionActive => _isSlowMotionActive;

        private void Awake()
        {
            if (weaponBase == null)
            {
                weaponBase = GetComponent<WeaponBase>();
                if (weaponBase == null)
                    weaponBase = GetComponentInParent<WeaponBase>();
            }
        }

        private void OnDisable()
        {
            if (_isXRayActive)
                RestoreOriginalMaterials();

            RestoreTimeScale();
        }

        private void OnDestroy()
        {
            if (_isXRayActive)
                RestoreOriginalMaterials();

            RestoreTimeScale();

            if (_runtimeCreatedMaterial != null)
            {
                Destroy(_runtimeCreatedMaterial);
                _runtimeCreatedMaterial = null;
            }
        }

        /// <summary>
        /// Toggles the X-ray cutaway material swap on outer shell parts.
        /// </summary>
        public void ToggleXRay()
        {
            SetXRay(!_isXRayActive);
        }

        /// <summary>
        /// Enables or disables the X-ray cutaway material swap on outer shell parts.
        /// Internal moving parts (Slide, Bolt, Trigger, Magazine) remain opaque.
        /// </summary>
        public void SetXRay(bool enabled)
        {
            if (_isXRayActive == enabled)
                return;

            if (enabled)
            {
                Material mat = ResolveXRayMaterial();
                if (mat == null)
                {
                    Debug.LogWarning($"[WeaponXRayController] Shader '{XRayShaderName}' not found; X-ray mode could not be enabled.", this);
                    return;
                }

                if (!_materialsCached || _originalMaterials.Count == 0)
                    RefreshCachedRenderers();

                ApplyXRayMaterial(mat);
                _isXRayActive = true;
            }
            else
            {
                RestoreOriginalMaterials();
                _isXRayActive = false;
            }

            PlayToggleSound(enabled);
        }

        /// <summary>
        /// Toggles slow motion (Time.timeScale between 1.0 and slowMotionTimeScale).
        /// </summary>
        public void ToggleSlowMotion()
        {
            SetSlowMotion(!_isSlowMotionActive);
        }

        /// <summary>
        /// Enables or disables slow motion and keeps Time.fixedDeltaTime scaled consistently.
        /// </summary>
        public void SetSlowMotion(bool slow)
        {
            if (_isSlowMotionActive == slow)
                return;

            _isSlowMotionActive = slow;
            Time.timeScale = slow ? Mathf.Clamp(slowMotionTimeScale, 0.05f, 1f) : 1f;
            Time.fixedDeltaTime = BaseFixedDeltaTime * Time.timeScale;

            PlayToggleSound(slow);
        }

        /// <summary>
        /// Re-scans child renderers on this weapon and caches original sharedMaterials for outer shells.
        /// </summary>
        public void RefreshCachedRenderers()
        {
            if (_isXRayActive)
                RestoreOriginalMaterials();

            _originalMaterials.Clear();

            Transform root = weaponBase != null ? weaponBase.transform : transform;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                    continue;

                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))
                    continue;

                if (IsGhostRenderer(r.transform, root))
                    continue;

                if (!ShouldApplyXRay(r, root))
                    continue;

                Material[] originals = r.sharedMaterials;
                if (originals == null || originals.Length == 0)
                    continue;

                Material[] copy = new Material[originals.Length];
                Array.Copy(originals, copy, originals.Length);
                _originalMaterials[r] = copy;
            }

            _materialsCached = true;
        }

        /// <summary>
        /// Loads the default M_XRay material asset in Editor (creating it if missing),
        /// or creates a runtime material using the WeaponSimulator/XRayCutaway shader.
        /// </summary>
        public static Material CreateOrLoadXRayMaterial()
        {
#if UNITY_EDITOR
            Material existing = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(DefaultXRayMaterialAssetPath);
            if (existing != null)
                return existing;
#endif

            Shader shader = Shader.Find(XRayShaderName);
            if (shader == null)
                return null;

            Material mat = new Material(shader)
            {
                name = "M_XRay",
                renderQueue = 3000
            };

            mat.SetColor("_BaseColor", DefaultBaseColor);
            mat.SetColor("_RimColor", DefaultRimColor);
            mat.SetFloat("_RimPower", DefaultRimPower);

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                string folder = System.IO.Path.GetDirectoryName(DefaultXRayMaterialAssetPath);
                if (!string.IsNullOrEmpty(folder) && !System.IO.Directory.Exists(folder))
                    System.IO.Directory.CreateDirectory(folder);

                UnityEditor.AssetDatabase.CreateAsset(mat, DefaultXRayMaterialAssetPath);
                UnityEditor.AssetDatabase.SaveAssets();
            }
#endif

            return mat;
        }

        private Material ResolveXRayMaterial()
        {
            if (xrayMaterial != null)
                return xrayMaterial;

            if (_runtimeCreatedMaterial != null)
                return _runtimeCreatedMaterial;

            Material loaded = CreateOrLoadXRayMaterial();
            if (loaded == null)
                return null;

#if UNITY_EDITOR
            if (UnityEditor.AssetDatabase.Contains(loaded))
            {
                xrayMaterial = loaded;
                return xrayMaterial;
            }
#endif

            _runtimeCreatedMaterial = loaded;
            return _runtimeCreatedMaterial;
        }

        private void ApplyXRayMaterial(Material mat)
        {
            foreach (KeyValuePair<Renderer, Material[]> kvp in _originalMaterials)
            {
                Renderer r = kvp.Key;
                if (r == null)
                    continue;

                int count = kvp.Value.Length;
                Material[] swapped = new Material[count];
                for (int i = 0; i < count; i++)
                    swapped[i] = mat;

                r.sharedMaterials = swapped;
            }
        }

        private void RestoreOriginalMaterials()
        {
            foreach (KeyValuePair<Renderer, Material[]> kvp in _originalMaterials)
            {
                Renderer r = kvp.Key;
                if (r == null)
                    continue;

                r.sharedMaterials = kvp.Value;
            }

            _isXRayActive = false;
        }

        private void RestoreTimeScale()
        {
            if (!_isSlowMotionActive)
                return;

            _isSlowMotionActive = false;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = BaseFixedDeltaTime;
        }

        private bool ShouldApplyXRay(Renderer renderer, Transform root)
        {
            WeaponPart part = renderer.GetComponentInParent<WeaponPart>();
            if (part != null && part.data != null)
            {
                switch (part.data.type)
                {
                    case PartType.Slide:
                    case PartType.Bolt:
                    case PartType.Trigger:
                    case PartType.Magazine:
                        return false;

                    case PartType.Receiver:
                    case PartType.Barrel:
                    case PartType.Stock:
                    case PartType.Rail:
                        return true;
                }
            }

            if (includeBarrelGuardByName && HasBarrelGuardInHierarchy(renderer.transform, root))
                return true;

            return false;
        }

        private static bool HasBarrelGuardInHierarchy(Transform target, Transform stopRoot)
        {
            Transform current = target;
            while (current != null && current != stopRoot)
            {
                if (current.name.IndexOf(BarrelGuardToken, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                current = current.parent;
            }

            return false;
        }

        private static bool IsGhostRenderer(Transform target, Transform stopRoot)
        {
            Transform current = target;
            while (current != null && current != stopRoot)
            {
                if (current.name.Equals(GhostsRootName, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (current.GetComponent<WeaponGhostVisualController>() != null)
                    return true;
                current = current.parent;
            }

            return false;
        }

        private void PlayToggleSound(bool activated)
        {
            WeaponAudioProfile profile = weaponBase != null ? weaponBase.audioProfile : null;
            WeaponSoundType soundType = activated ? WeaponSoundType.RackBack : WeaponSoundType.RackForward;
            WeaponSoundManager.PlayFromProfile(profile, soundType, transform.position, 0.5f);
        }
    }
}
