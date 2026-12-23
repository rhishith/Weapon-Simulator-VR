using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Manages ghost visuals for weapon assembly.
    /// Supports proximity-based fading so ghost hints only appear when the player
    /// is actively holding the matching part near its target socket.
    /// </summary>
    public class WeaponGhostVisualController : MonoBehaviour
    {
        [Header("References")]
        public WeaponBase weaponBase;
        public GameObject ghostRoot;

        [Header("Display Settings")]
        [Tooltip("Master toggle for ghost visuals. Controls child ghost objects without disabling this component.")]
        public bool ghostsEnabled = true;

        [Header("Proximity Settings")]
        [Tooltip("If true, detached ghosts only illuminate when the player holds the matching part near the weapon.")]
        public bool useProximityFading = true;

        [Tooltip("Distance in meters within which the ghost will appear when holding the matching part.")]
        public float proximityDistance = 0.5f;

        [Header("Visual Options")]
        [Tooltip("If true, all ghosts show continuously when weapon is incomplete.")]
        public bool showAllGhostsWhenIncomplete = false;

        private float _checkTimer = 0f;
        private const float CheckInterval = 0.05f; // 20Hz update is plenty for distance checks

        private WeaponSocket[] _cachedSockets;
        private GameObject[] _cachedGhostObjects;
        private bool _hasTutorialOverride;
        private WeaponSocket _tutorialActiveSocket;

        public bool HasTutorialOverride => _hasTutorialOverride;

        private void Awake()
        {
            if (ghostRoot == null)
                ghostRoot = gameObject;

            if (weaponBase == null)
                weaponBase = GetComponentInParent<WeaponBase>();

            CacheSocketsAndGhosts();
        }

        private void OnEnable()
        {
            if (weaponBase == null) return;

            weaponBase.onWeaponFullyAssembled.AddListener(OnFullyAssembled);
            weaponBase.onWeaponIncomplete.AddListener(OnIncomplete);

            CacheSocketsAndGhosts();
            RefreshVisibility();
        }

        private void OnDisable()
        {
            if (weaponBase == null) return;

            weaponBase.onWeaponFullyAssembled.RemoveListener(OnFullyAssembled);
            weaponBase.onWeaponIncomplete.RemoveListener(OnIncomplete);
        }

        private void Update()
        {
            if (_hasTutorialOverride)
            {
                _checkTimer += Time.deltaTime;
                if (_checkTimer >= CheckInterval)
                {
                    _checkTimer = 0f;
                    ApplyTutorialOverride();
                }
                return;
            }

            if (!ghostsEnabled || !useProximityFading || showAllGhostsWhenIncomplete || weaponBase == null || weaponBase.isFullyAssembled)
                return;

            _checkTimer += Time.deltaTime;
            if (_checkTimer < CheckInterval) return;
            _checkTimer = 0f;

            UpdateProximityGhosts();
        }

        /// <summary>
        /// Overrides normal ghost visibility (Proximity, AlwaysOn, or Disabled) so only activeSocket's
        /// ghost is shown during guided tutorials without fighting the 20Hz proximity loop.
        /// Pass null to hide all ghosts (e.g. during Disassemble phase).
        /// </summary>
        public void SetTutorialOverride(WeaponSocket activeSocket)
        {
            _hasTutorialOverride = true;
            _tutorialActiveSocket = activeSocket;
            ApplyTutorialOverride();
        }

        /// <summary>
        /// Clears any active tutorial override and restores normal ghost visibility mode.
        /// </summary>
        public void ClearTutorialOverride()
        {
            _hasTutorialOverride = false;
            _tutorialActiveSocket = null;
            RefreshVisibility();
        }

        private void ApplyTutorialOverride()
        {
            if (_cachedSockets == null || _cachedGhostObjects == null)
                CacheSocketsAndGhosts();

            if (_cachedSockets == null || _cachedGhostObjects == null) return;

            for (int i = 0; i < _cachedSockets.Length; i++)
            {
                var socket = _cachedSockets[i];
                var ghostObj = _cachedGhostObjects[i];
                if (socket == null || ghostObj == null) continue;

                bool shouldShow = _tutorialActiveSocket != null && socket == _tutorialActiveSocket && !socket.hasSelection;
                if (ghostObj.activeSelf != shouldShow)
                    ghostObj.SetActive(shouldShow);
            }
        }

        public void CacheSocketsAndGhosts()
        {
            if (weaponBase == null || ghostRoot == null)
            {
                _cachedSockets = null;
                _cachedGhostObjects = null;
                return;
            }

            Transform socketsRoot = weaponBase.transform.Find("Sockets");
            Transform ghostRootT = ghostRoot.transform;
            if (socketsRoot == null || ghostRootT == null)
            {
                _cachedSockets = null;
                _cachedGhostObjects = null;
                return;
            }

            _cachedSockets = socketsRoot.GetComponentsInChildren<WeaponSocket>(true);
            _cachedGhostObjects = new GameObject[_cachedSockets.Length];

            for (int i = 0; i < _cachedSockets.Length; i++)
            {
                var socket = _cachedSockets[i];
                if (socket == null) continue;

                if (socket.ghostMesh != null)
                {
                    _cachedGhostObjects[i] = socket.ghostMesh;
                }
                else
                {
                    Transform found = ghostRootT.Find(socket.name);
                    if (found != null)
                        _cachedGhostObjects[i] = found.gameObject;
                }
            }
        }

        public void SetGhostMode(bool enabledState, bool proximityFading, bool showAllWhenIncomplete)
        {
            ghostsEnabled = enabledState;
            useProximityFading = proximityFading;
            showAllGhostsWhenIncomplete = showAllWhenIncomplete;

            // Ensure controller stays active so it can keep responding to weapon events
            if (ghostRoot != null && !ghostRoot.activeSelf && ghostRoot == gameObject)
                ghostRoot.SetActive(true);

            RefreshVisibility();
        }

        private void SetAllGhostsActive(bool active)
        {
            if (_cachedGhostObjects == null)
                CacheSocketsAndGhosts();

            if (_cachedGhostObjects != null)
            {
                for (int i = 0; i < _cachedGhostObjects.Length; i++)
                {
                    var g = _cachedGhostObjects[i];
                    if (g != null && g.activeSelf != active)
                        g.SetActive(active);
                }
            }
        }

        private void UpdateProximityGhosts()
        {
            if (_cachedSockets == null || _cachedGhostObjects == null)
            {
                CacheSocketsAndGhosts();
                if (_cachedSockets == null || _cachedGhostObjects == null) return;
            }

            for (int i = 0; i < _cachedSockets.Length; i++)
            {
                var socket = _cachedSockets[i];
                var ghostObj = _cachedGhostObjects[i];
                if (socket == null || ghostObj == null) continue;

                // If already attached, ghost should always stay hidden
                if (socket.hasSelection)
                {
                    if (ghostObj.activeSelf)
                        ghostObj.SetActive(false);
                    continue;
                }

                // If part is detached, check if held by player near this socket
                bool shouldShow = false;
                if (socket.expectedPart != null && socket.expectedPart.GrabInteractable != null)
                {
                    bool isGrabbedByHand = false;
                    var interactors = socket.expectedPart.GrabInteractable.interactorsSelecting;
                    for (int j = 0; j < interactors.Count; j++)
                    {
                        if (interactors[j] is not XRSocketInteractor)
                        {
                            isGrabbedByHand = true;
                            break;
                        }
                    }

                    if (isGrabbedByHand)
                    {
                        float dist = Vector3.Distance(socket.expectedPart.transform.position, socket.transform.position);
                        if (dist <= proximityDistance)
                        {
                            shouldShow = true;
                        }
                    }
                }

                if (ghostObj.activeSelf != shouldShow)
                {
                    ghostObj.SetActive(shouldShow);
                }
            }
        }

        private void OnFullyAssembled()
        {
            if (_hasTutorialOverride)
            {
                ApplyTutorialOverride();
                return;
            }

            // Keep controller GameObject active so it remains subscribed to onWeaponIncomplete.
            // Hide child ghost meshes instead of deactivating this GameObject.
            SetAllGhostsActive(false);
        }

        private void OnIncomplete()
        {
            if (_hasTutorialOverride)
            {
                ApplyTutorialOverride();
                return;
            }

            if (!ghostsEnabled)
            {
                SetAllGhostsActive(false);
                return;
            }

            if (_cachedSockets == null || _cachedGhostObjects == null)
                CacheSocketsAndGhosts();

            if (showAllGhostsWhenIncomplete)
            {
                if (_cachedSockets == null || _cachedGhostObjects == null) return;

                for (int i = 0; i < _cachedSockets.Length; i++)
                {
                    var socket = _cachedSockets[i];
                    var ghostObj = _cachedGhostObjects[i];
                    if (socket == null || ghostObj == null) continue;

                    bool shouldShow = !socket.hasSelection;
                    if (ghostObj.activeSelf != shouldShow)
                        ghostObj.SetActive(shouldShow);
                }
            }
            else if (useProximityFading)
            {
                UpdateProximityGhosts();
            }
            else
            {
                SetAllGhostsActive(false);
            }
        }

        public void RefreshVisibility()
        {
            if (_hasTutorialOverride)
            {
                ApplyTutorialOverride();
                return;
            }

            if (weaponBase == null) return;

            if (!ghostsEnabled || weaponBase.isFullyAssembled)
                OnFullyAssembled();
            else
                OnIncomplete();
        }
    }
}
