using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace VRWeaponSimulator
{
    public enum AssemblyMode
    {
        FreeSandbox,
        RealisticArmorer
    }

    public class WeaponBase : MonoBehaviour
    {
        [Header("Info")]
        public string weaponName;

        [Header("Audio Profile (Optional)")]
        [Tooltip("Assign a WeaponAudioProfile to override procedural sounds with real foley .wav clips.")]
        public WeaponAudioProfile audioProfile;

        [Header("Assembly Rules")]
        public AssemblyMode assemblyMode = AssemblyMode.FreeSandbox;

        [Header("State")]
        public List<WeaponPart> attachedParts = new();
        public List<WeaponPart> allParts = new();

        public bool isFullyAssembled;
        public bool isChambered;

        [Header("Magazine Release Input")]
        [Tooltip("Optional Input Action to eject magazine (e.g. Primary or Secondary button on holding hand)")]
        public InputActionProperty ejectMagAction;

        [Header("Sockets")]
        public WeaponSocket magazineSocket;
        public WeaponSlide weaponSlide;

        [Header("Events")]
        public UnityEvent onWeaponFullyAssembled;
        public UnityEvent onWeaponIncomplete;
        public UnityEvent onWeaponChambered;
        public UnityEvent onMagazineEjected;
        public UnityEvent<WeaponPart> onPartAttached;
        public UnityEvent<WeaponPart> onPartDetached;
        public UnityEvent<WeaponSocket, string> onBlockedAttempt;

        private const string PartsRootName = "Parts";
        private const string SocketsRootName = "Sockets";
        private WeaponSocket[] _cachedSockets;

        private void Awake()
        {
            AutoCollectParts();
            AutoFindSpecialComponents();
        }

        public WeaponSocket[] GetSockets()
        {
            if (_cachedSockets == null || _cachedSockets.Length == 0)
            {
                Transform socketsRoot = transform.Find(SocketsRootName);
                _cachedSockets = socketsRoot != null
                    ? socketsRoot.GetComponentsInChildren<WeaponSocket>(true)
                    : GetComponentsInChildren<WeaponSocket>(true);
            }
            return _cachedSockets;
        }

        public void InvalidateSocketCache()
        {
            _cachedSockets = null;
        }

        public bool IsPartAttached(WeaponPart part)
        {
            return part != null && attachedParts.Contains(part);
        }

        public string GetMissingPrerequisiteNames(WeaponSocket socket)
        {
            if (socket == null || socket.requiredSockets == null || socket.requiredSockets.Count == 0)
                return string.Empty;

            List<string> missing = null;
            for (int i = 0; i < socket.requiredSockets.Count; i++)
            {
                var req = socket.requiredSockets[i];
                if (req == null || req.hasSelection) continue;
                missing ??= new List<string>();
                string label = req.expectedPart != null && req.expectedPart.data != null && !string.IsNullOrEmpty(req.expectedPart.data.partName)
                    ? req.expectedPart.data.partName
                    : req.name;
                missing.Add(label);
            }

            return missing != null && missing.Count > 0 ? string.Join(", ", missing) : string.Empty;
        }

        private void Start()
        {
            UpdateAssemblyState();
        }

        private void OnEnable()
        {
            if (ejectMagAction.action != null)
            {
                // Only manage Enable/Disable for embedded actions; shared InputActionReferences
                // may be used by other active objects.
                if (ejectMagAction.reference == null)
                    ejectMagAction.action.Enable();
                ejectMagAction.action.performed += OnEjectActionPerformed;
            }
        }

        private void OnDisable()
        {
            if (ejectMagAction.action != null)
            {
                ejectMagAction.action.performed -= OnEjectActionPerformed;
                if (ejectMagAction.reference == null)
                    ejectMagAction.action.Disable();
            }
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Fallback keyboard testing shortcut (E)
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                EjectMagazine();
            }
#endif
        }

        private void OnEjectActionPerformed(InputAction.CallbackContext context)
        {
            EjectMagazine();
        }

        public void AutoFindSpecialComponents()
        {
            // Find magazine socket
            if (magazineSocket == null)
            {
                Transform socketsRoot = transform.Find(SocketsRootName);
                if (socketsRoot != null)
                {
                    foreach (var s in socketsRoot.GetComponentsInChildren<WeaponSocket>())
                    {
                        if (s.isMagazineSocket || s.name.Contains("Mag"))
                        {
                            magazineSocket = s;
                            break;
                        }
                    }
                }
            }

            // Find slide
            if (weaponSlide == null)
            {
                weaponSlide = GetComponentInChildren<WeaponSlide>(true);
            }
        }

        public void AutoCollectParts()
        {
            Transform partsRoot = transform.Find(PartsRootName);

            if (partsRoot == null)
            {
                Debug.LogError($"[WeaponBase] Parts root not found on {name}!", this);
                return;
            }

            allParts.Clear();
            foreach (var part in partsRoot.GetComponentsInChildren<WeaponPart>())
            {
                if (part != null && !allParts.Contains(part))
                    allParts.Add(part);
            }
        }

        public void RegisterPart(WeaponPart part)
        {
            if (part == null) return;
            if (!attachedParts.Contains(part))
            {
                attachedParts.Add(part);
                onPartAttached?.Invoke(part);
                UpdateAssemblyState();
            }
        }

        public void UnregisterPart(WeaponPart part)
        {
            if (part == null) return;
            if (attachedParts.Contains(part))
            {
                attachedParts.Remove(part);
                onPartDetached?.Invoke(part);
                UpdateAssemblyState();
            }
        }

        public void UpdateAssemblyState()
        {
            bool wasFull = isFullyAssembled;

            isFullyAssembled = allParts.Count > 0 && attachedParts.Count >= allParts.Count;

            if (!wasFull && isFullyAssembled)
            {
                onWeaponFullyAssembled?.Invoke();
                Debug.Log($"[WeaponBase] {weaponName} Fully Assembled ({attachedParts.Count}/{allParts.Count})");
            }
            else if (wasFull && !isFullyAssembled)
            {
                onWeaponIncomplete?.Invoke();
                Debug.Log($"[WeaponBase] {weaponName} Incomplete ({attachedParts.Count}/{allParts.Count})");
            }
        }

        /// <summary>
        /// Ejects the magazine from the weapon socket.
        /// </summary>
        public void EjectMagazine()
        {
            if (magazineSocket == null)
                AutoFindSpecialComponents();

            if (magazineSocket != null && magazineSocket.hasSelection)
            {
                magazineSocket.EjectMagazine();
                onMagazineEjected?.Invoke();
            }
            else
            {
                Debug.Log($"[WeaponBase] No magazine to eject in {weaponName}.");
            }
        }

        /// <summary>
        /// Chambers a round (called by WeaponSlide when racked back and released forward).
        /// </summary>
        public void ChamberRound()
        {
            isChambered = true;
            onWeaponChambered?.Invoke();
            Debug.Log($"[WeaponBase] {weaponName} Chambered!");
        }
    }
}
