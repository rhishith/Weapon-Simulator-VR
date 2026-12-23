using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    public class WeaponSocket : XRSocketInteractor, IXRSelectFilter
    {
        [Header("Weapon")]
        public WeaponBase weaponBase;

        [Header("Dependencies (Optional)")]
        public List<WeaponSocket> requiredSockets = new();

        [Header("Auto References")]
        public WeaponPart expectedPart;
        public GameObject ghostMesh;

        [Header("Haptics")]
        public bool enableHaptics = true;
        [Range(0f, 1f)] public float snapHapticAmplitude = 0.85f;
        public float snapHapticDuration = 0.12f;
        [Range(0f, 1f)] public float hoverHapticAmplitude = 0.2f;
        public float hoverHapticDuration = 0.04f;
        [Range(0f, 1f)] public float detachHapticAmplitude = 0.45f;
        public float detachHapticDuration = 0.08f;

        [Header("Magazine Specific")]
        public bool isMagazineSocket;
        public bool lockMagazineWhenAttached = true;
        public float ejectDownwardForce = 0.75f;
        public AudioClip ejectSound;
        public AudioClip snapSound;

        private XRGrabInteractable _lockedMagGrab;
        private bool _hasInitialized = false;
        private bool _interactionSuspended = false;
        private bool _isSlideSocket = false;
        private float _lastDetachTime = -100f;
        private WeaponPart _lastDetachedPart;
        private MaterialPropertyBlock _ghostMpb;
        private Renderer[] _ghostRenderers;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private const float DefaultRecycleDelay = 0.75f;
        private const string PartsRootName = "Parts";
        private const string GhostRootName = "Ghost Visuals";

        public bool IsInteractionSuspended => _interactionSuspended;
        public bool canProcess => isActiveAndEnabled;

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            // Block player hands from pulling a locked magazine directly out of its socket
            // without touching interactionLayers (which would break socket selection in XRI 3.7+).
            if (isMagazineSocket
                && lockMagazineWhenAttached
                && hasSelection
                && ReferenceEquals(interactable, firstInteractableSelected)
                && interactor is not XRSocketInteractor)
            {
                return false;
            }

            return true;
        }

        private float EffectiveRecycleDelay => recycleDelayTime > 0f ? recycleDelayTime : DefaultRecycleDelay;

        public void SetInteractionSuspended(bool suspended)
        {
            _interactionSuspended = suspended;
            socketActive = !suspended;
        }

        /// <summary>
        /// Clears the post-detach re-snap cooldown so explicit assembly commands
        /// (e.g. AssembleAllParts or ExplodedView collapse) can re-attach immediately.
        /// </summary>
        public void ResetRecycleCooldown()
        {
            _lastDetachedPart = null;
            _lastDetachTime = -100f;
        }

        protected override void Awake()
        {
            base.Awake();

            if (weaponBase == null)
            {
                weaponBase = GetComponentInParent<WeaponBase>();

                if (weaponBase == null)
                {
                    Debug.LogError($"[WeaponSocket] {name} could not find WeaponBase in parents!", this);
                    return;
                }
            }

            AutoResolvePart();
            AutoResolveGhost();

            _isSlideSocket = expectedPart != null && expectedPart.GetComponent<WeaponSlide>() != null;

            // Detect if this is a magazine socket
            if (name.Contains("Mag") || (expectedPart != null && expectedPart.data != null && expectedPart.data.type == PartType.Magazine))
            {
                isMagazineSocket = true;
            }
        }

        protected override void Start()
        {
            base.Start();

            if (hasSelection && ghostMesh != null)
                ghostMesh.SetActive(false);

            // Ensure already attached parts start kinematic to eliminate PhysX jitter
            if (hasSelection && firstInteractableSelected != null)
            {
                if (firstInteractableSelected.transform.TryGetComponent<Rigidbody>(out var rb))
                {
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.isKinematic = true;
                    }
                }
            }
        }

        private void AutoResolvePart()
        {
            if (expectedPart != null) return;
            if (weaponBase == null) return;

            Transform partsRoot = weaponBase.transform.Find(PartsRootName);
            if (partsRoot == null) return;

            Transform found = partsRoot.Find(name);
            if (found != null)
                expectedPart = found.GetComponent<WeaponPart>();
        }

        private void AutoResolveGhost()
        {
            if (ghostMesh != null) return;
            if (weaponBase == null) return;

            Transform ghostRoot = weaponBase.transform.Find(GhostRootName);
            if (ghostRoot == null) return;

            Transform found = ghostRoot.Find(name);
            if (found != null)
                ghostMesh = found.gameObject;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            selectEntered.AddListener(OnPartAttached);
            selectExited.AddListener(OnPartDetached);
            hoverEntered.AddListener(OnHoverEnterHaptics);
            hoverExited.AddListener(OnHoverExitClearTint);

            if (isMagazineSocket && lockMagazineWhenAttached && hasSelection && firstInteractableSelected != null)
            {
                if (firstInteractableSelected.transform.TryGetComponent<XRGrabInteractable>(out var magGrab))
                    AttachMagLockFilter(magGrab);
            }
        }

        protected override void OnDisable()
        {
            DetachMagLockFilter(_lockedMagGrab);
            base.OnDisable();
            selectEntered.RemoveListener(OnPartAttached);
            selectExited.RemoveListener(OnPartDetached);
            hoverEntered.RemoveListener(OnHoverEnterHaptics);
            hoverExited.RemoveListener(OnHoverExitClearTint);
        }

        private void AttachMagLockFilter(XRGrabInteractable magGrab)
        {
            if (magGrab == null) return;
            if (_lockedMagGrab != null && _lockedMagGrab != magGrab)
                DetachMagLockFilter(_lockedMagGrab);

            if (!ContainsFilter(magGrab.selectFilters, this))
                magGrab.selectFilters.Add(this);

            _lockedMagGrab = magGrab;
        }

        private void DetachMagLockFilter(XRGrabInteractable magGrab)
        {
            if (magGrab != null)
                magGrab.selectFilters.Remove(this);

            if (magGrab == _lockedMagGrab)
                _lockedMagGrab = null;
        }

        private static bool ContainsFilter(IXRFilterList<IXRSelectFilter> list, IXRSelectFilter target)
        {
            for (int i = 0; i < list.count; i++)
            {
                if (ReferenceEquals(list.GetAt(i), target))
                    return true;
            }
            return false;
        }

        private void OnHoverExitClearTint(HoverExitEventArgs args)
        {
            ClearGhostTint();
        }

        public override bool CanSelect(IXRSelectInteractable interactable)
        {
            if (_interactionSuspended) return false;
            if (expectedPart == null) return false;

            var part = interactable.transform.GetComponent<WeaponPart>();
            if (part == null || part != expectedPart) return false;

            // XRSocketInteractor.CanSelect requires interactorsSelecting.Count == 1, which drops
            // a WeaponSlide from its socket as soon as a player hand grabs it to rack it.
            if (_isSlideSocket
                && isActiveAndEnabled
                && socketActive
                && IsSelecting(interactable)
                && interactable.interactorsSelecting.Count <= 2)
            {
                return true;
            }

            if (!base.CanSelect(interactable)) return false;

            // XRI's recycleDelayTime only gates CanHover, not CanSelect; enforce post-detach cooldown here
            if (part == _lastDetachedPart && Time.time - _lastDetachTime < EffectiveRecycleDelay)
                return false;

            // Dependency check (enforced only in RealisticArmorer mode)
            if (weaponBase != null && weaponBase.assemblyMode == AssemblyMode.RealisticArmorer)
            {
                // Allow initial weapon assembly when spawned
                if (!_hasInitialized && (object)interactable == (object)startingSelectedInteractable)
                    return true;

                if (!AreRequiredSocketsSatisfied())
                    return false;
            }

            return true;
        }

        public bool AreRequiredSocketsSatisfied()
        {
            foreach (var socket in requiredSockets)
            {
                if (socket == null) continue;
                if (!socket.hasSelection) return false;
            }
            return true;
        }

        private void ApplyGhostTint(Color tint)
        {
            if (ghostMesh == null) return;
            _ghostMpb ??= new MaterialPropertyBlock();
            _ghostRenderers ??= ghostMesh.GetComponentsInChildren<Renderer>(true);

            for (int i = 0; i < _ghostRenderers.Length; i++)
            {
                var r = _ghostRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_ghostMpb);
                _ghostMpb.SetColor(BaseColorId, tint);
                _ghostMpb.SetColor(ColorId, tint);
                r.SetPropertyBlock(_ghostMpb);
            }
        }

        private void ClearGhostTint()
        {
            if (_ghostRenderers == null) return;
            for (int i = 0; i < _ghostRenderers.Length; i++)
            {
                if (_ghostRenderers[i] != null)
                    _ghostRenderers[i].SetPropertyBlock(null);
            }
        }

        private void OnHoverEnterHaptics(HoverEnterEventArgs args)
        {
            if (_interactionSuspended) return;
            if (args.interactableObject is not XRGrabInteractable grab) return;

            var part = grab.GetComponent<WeaponPart>();
            bool isExpected = expectedPart != null && part == expectedPart;
            bool isBlockedPrerequisite = weaponBase != null
                && weaponBase.assemblyMode == AssemblyMode.RealisticArmorer
                && isExpected
                && !AreRequiredSocketsSatisfied();

            if (isBlockedPrerequisite)
            {
                ApplyGhostTint(new Color(1f, 0.25f, 0.2f, 0.65f));
                WeaponSoundManager.PlayFromProfile(weaponBase.audioProfile, WeaponSoundType.Blocked, transform.position, 0.6f);

                string missing = weaponBase.GetMissingPrerequisiteNames(this);
                weaponBase.onBlockedAttempt?.Invoke(this, missing);

                if (enableHaptics)
                    WeaponHaptics.SendImpulseToHolders(grab, Mathf.Clamp01(detachHapticAmplitude * 1.1f), 0.10f);
                return;
            }

            if (isExpected)
            {
                ApplyGhostTint(new Color(0.15f, 0.95f, 0.55f, 0.65f));
            }

            if (!enableHaptics) return;

            // Send subtle hover feedback to the hand holding the part entering this socket
            WeaponHaptics.SendImpulseToHolders(grab, hoverHapticAmplitude, hoverHapticDuration);
        }

        private void OnPartAttached(SelectEnterEventArgs args)
        {
            _hasInitialized = true;
            var part = args.interactableObject.transform.GetComponent<WeaponPart>();

            if (part != null && weaponBase != null)
                weaponBase.RegisterPart(part);

            // Set kinematic to avoid multi-body physics jitter on attached weapon
            if (part != null && part.TryGetComponent<Rigidbody>(out var partRb))
            {
                if (!partRb.isKinematic)
                {
                    partRb.linearVelocity = Vector3.zero;
                    partRb.angularVelocity = Vector3.zero;
                    partRb.isKinematic = true;
                }
            }

            // Snap transform in world space so non-reparented Parts align cleanly to the socket
            if (args.interactableObject != null)
            {
                var t = args.interactableObject.transform;
                Transform targetAttach = GetAttachTransform(args.interactableObject);
                if (targetAttach != null)
                {
                    t.SetPositionAndRotation(targetAttach.position, targetAttach.rotation);
                }
                else
                {
                    t.SetPositionAndRotation(transform.position, transform.rotation);
                }
            }

            if (ghostMesh != null)
            {
                ClearGhostTint();
                ghostMesh.SetActive(false);
            }

            // Audio & Haptics
            if (snapSound != null)
                WeaponSoundManager.PlayAtPoint(snapSound, transform.position, 0.75f);
            else
                WeaponSoundManager.PlayFromProfile(weaponBase != null ? weaponBase.audioProfile : null, isMagazineSocket ? WeaponSoundType.MagInsert : WeaponSoundType.Snap, transform.position, 0.7f);

            if (enableHaptics && args.interactableObject is XRGrabInteractable grab)
            {
                WeaponHaptics.SendImpulseToHolders(grab, snapHapticAmplitude, snapHapticDuration);
            }

            // If it's a locked magazine, attach this socket as a select filter so hands cannot grab it
            // directly while the socket itself remains selected cleanly.
            if (isMagazineSocket && lockMagazineWhenAttached && part != null)
            {
                if (part.TryGetComponent<XRGrabInteractable>(out var magGrab))
                    AttachMagLockFilter(magGrab);
            }
        }

        private void OnPartDetached(SelectExitEventArgs args)
        {
            var part = args.interactableObject != null
                ? args.interactableObject.transform.GetComponent<WeaponPart>()
                : null;

            if (part != null)
            {
                _lastDetachedPart = part;
                _lastDetachTime = Time.time;

                if (weaponBase != null)
                    weaponBase.UnregisterPart(part);
            }

            // Restore dynamic physics on detach
            if (part != null && part.TryGetComponent<Rigidbody>(out var partRb))
            {
                partRb.isKinematic = false;
            }

            if (ghostMesh != null)
                ghostMesh.SetActive(true);

            // Remove magazine lock filter so the player can grab the detached magazine
            if (part != null && part.TryGetComponent<XRGrabInteractable>(out var grab))
                DetachMagLockFilter(grab);
            else if (_lockedMagGrab != null)
                DetachMagLockFilter(_lockedMagGrab);

            if (enableHaptics && args.interactorObject != null)
            {
                WeaponHaptics.SendImpulse(args.interactorObject, detachHapticAmplitude, detachHapticDuration);
            }
        }

        /// <summary>
        /// Ejects or drops the part from this socket (specifically designed for magazine release).
        /// </summary>
        public void EjectMagazine()
        {
            if (!hasSelection || interactablesSelected.Count == 0) return;

            var selected = interactablesSelected[0];
            if (selected == null) return;

            // Record detach cooldown BEFORE SelectExit so XRI cannot immediately re-snap the ejected magazine
            var part = selected.transform.GetComponent<WeaponPart>();
            if (part != null)
            {
                _lastDetachedPart = part;
                _lastDetachTime = Time.time;
            }

            // Remove magazine lock filter before exiting
            if (selected.transform.TryGetComponent<XRGrabInteractable>(out var grab))
                DetachMagLockFilter(grab);
            else if (_lockedMagGrab != null)
                DetachMagLockFilter(_lockedMagGrab);

            // Drop from socket
            if (interactionManager != null)
                interactionManager.SelectExit(this, selected);

            // Downward ejection impulse
            if (selected.transform.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.isKinematic = false;
                if (!rb.isKinematic)
                    rb.linearVelocity = -transform.up * ejectDownwardForce;
            }

            // Audio & Haptics
            if (ejectSound != null)
                WeaponSoundManager.PlayAtPoint(ejectSound, transform.position, 0.8f);
            else
                WeaponSoundManager.PlayFromProfile(weaponBase != null ? weaponBase.audioProfile : null, WeaponSoundType.MagEject, transform.position, 0.8f);

            if (enableHaptics && weaponBase != null)
            {
                // Send haptic impulse to whoever is holding the weapon
                if (weaponBase.TryGetComponent<XRGrabInteractable>(out var weaponGrab))
                {
                    WeaponHaptics.SendImpulseToHolders(weaponGrab, snapHapticAmplitude * 0.7f, snapHapticDuration);
                }
            }

            Debug.Log($"[WeaponSocket] Ejected magazine '{selected.transform.name}' from {weaponBase?.weaponName}");
        }
    }
}
