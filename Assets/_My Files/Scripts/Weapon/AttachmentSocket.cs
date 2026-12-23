using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Universal modular rail/mount socket that accepts any WeaponAttachment whose slotType
    /// matches acceptedSlot. Snaps in world space and manages kinematic Rigidbody state safely.
    /// </summary>
    public class AttachmentSocket : XRSocketInteractor
    {
        [Header("Slot Configuration")]
        public AttachmentSlotType acceptedSlot = AttachmentSlotType.Optic;
        public string socketLabel;
        public GameObject ghostMesh;

        [Header("Haptics")]
        public bool enableHaptics = true;
        [Range(0f, 1f)] public float snapHapticAmplitude = 0.75f;
        public float snapHapticDuration = 0.10f;
        [Range(0f, 1f)] public float hoverHapticAmplitude = 0.2f;
        public float hoverHapticDuration = 0.04f;
        [Range(0f, 1f)] public float detachHapticAmplitude = 0.4f;
        public float detachHapticDuration = 0.07f;

        [Header("Audio (Optional)")]
        public AudioClip snapSound;
        public AudioClip detachSound;

        [Header("Events")]
        public UnityEvent<WeaponAttachment> onAttachmentChanged = new();

        public WeaponAttachment CurrentAttachment { get; private set; }
        public bool HasAttachment => CurrentAttachment != null;

        private WeaponBase _weaponBase;
        private MaterialPropertyBlock _ghostMpb;
        private Renderer[] _ghostRenderers;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        protected override void Awake()
        {
            base.Awake();
            _weaponBase = GetComponentInParent<WeaponBase>();
        }

        protected override void Start()
        {
            base.Start();

            if (hasSelection && firstInteractableSelected != null)
            {
                var attachment = firstInteractableSelected.transform.GetComponent<WeaponAttachment>();
                if (attachment != null)
                {
                    CurrentAttachment = attachment;
                    attachment.IsAttached = true;
                    attachment.CurrentSocket = this;
                }

                if (firstInteractableSelected.transform.TryGetComponent<Rigidbody>(out var rb))
                {
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.isKinematic = true;
                    }
                }

                if (ghostMesh != null)
                    ghostMesh.SetActive(false);
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            selectEntered.AddListener(OnAttachmentEntered);
            selectExited.AddListener(OnAttachmentExited);
            hoverEntered.AddListener(OnAttachmentHoverEntered);
            hoverExited.AddListener(OnAttachmentHoverExited);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            selectEntered.RemoveListener(OnAttachmentEntered);
            selectExited.RemoveListener(OnAttachmentExited);
            hoverEntered.RemoveListener(OnAttachmentHoverEntered);
            hoverExited.RemoveListener(OnAttachmentHoverExited);
        }

        public override bool CanSelect(IXRSelectInteractable interactable)
        {
            if (!base.CanSelect(interactable))
                return false;

            var attachment = interactable.transform.GetComponent<WeaponAttachment>();
            return attachment != null && attachment.slotType == acceptedSlot;
        }

        /// <summary>
        /// Releases the currently attached WeaponAttachment, if any.
        /// </summary>
        public void DetachCurrent()
        {
            if (!hasSelection || interactablesSelected.Count == 0 || interactionManager == null)
                return;

            var selected = interactablesSelected[0];
            if (selected != null)
                interactionManager.SelectExit(this, selected);
        }

        private void OnAttachmentHoverEntered(HoverEnterEventArgs args)
        {
            if (args.interactableObject is not XRGrabInteractable grab)
                return;

            var attachment = grab.GetComponent<WeaponAttachment>();
            if (attachment == null)
                return;

            bool matches = attachment.slotType == acceptedSlot;
            ApplyGhostTint(matches
                ? new Color(0.15f, 0.95f, 0.55f, 0.65f)
                : new Color(1f, 0.25f, 0.2f, 0.65f));

            if (enableHaptics && matches)
                WeaponHaptics.SendImpulseToHolders(grab, hoverHapticAmplitude, hoverHapticDuration);
        }

        private void OnAttachmentHoverExited(HoverExitEventArgs _)
        {
            ClearGhostTint();
        }

        private void OnAttachmentEntered(SelectEnterEventArgs args)
        {
            var interactable = args.interactableObject;
            var attachment = interactable != null ? interactable.transform.GetComponent<WeaponAttachment>() : null;

            if (attachment != null)
            {
                CurrentAttachment = attachment;
                attachment.IsAttached = true;
                attachment.CurrentSocket = this;

                if (attachment.TryGetComponent<Rigidbody>(out var rb))
                {
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.isKinematic = true;
                    }
                }
            }

            if (interactable != null)
            {
                Transform targetAttach = GetAttachTransform(interactable);
                if (targetAttach != null)
                    interactable.transform.SetPositionAndRotation(targetAttach.position, targetAttach.rotation);
                else
                    interactable.transform.SetPositionAndRotation(transform.position, transform.rotation);
            }

            if (ghostMesh != null)
            {
                ClearGhostTint();
                ghostMesh.SetActive(false);
            }

            if (snapSound != null)
                WeaponSoundManager.PlayAtPoint(snapSound, transform.position, 0.75f);
            else
                WeaponSoundManager.PlayFromProfile(_weaponBase != null ? _weaponBase.audioProfile : null, WeaponSoundType.Snap, transform.position, 0.7f);

            if (enableHaptics && interactable is XRGrabInteractable grab)
                WeaponHaptics.SendImpulseToHolders(grab, snapHapticAmplitude, snapHapticDuration);

            onAttachmentChanged?.Invoke(attachment);
        }

        private void OnAttachmentExited(SelectExitEventArgs args)
        {
            var interactable = args.interactableObject;
            var attachment = interactable != null ? interactable.transform.GetComponent<WeaponAttachment>() : null;

            if (attachment != null)
            {
                attachment.IsAttached = false;
                if (attachment.CurrentSocket == this)
                    attachment.CurrentSocket = null;

                if (attachment.TryGetComponent<Rigidbody>(out var rb))
                    rb.isKinematic = false;
            }

            if (CurrentAttachment == attachment)
                CurrentAttachment = null;

            if (ghostMesh != null)
                ghostMesh.SetActive(true);

            if (detachSound != null)
                WeaponSoundManager.PlayAtPoint(detachSound, transform.position, 0.6f);

            if (enableHaptics && args.interactorObject != null)
                WeaponHaptics.SendImpulse(args.interactorObject, detachHapticAmplitude, detachHapticDuration);

            onAttachmentChanged?.Invoke(null);
        }

        private void ApplyGhostTint(Color tint)
        {
            if (ghostMesh == null)
                return;

            _ghostMpb ??= new MaterialPropertyBlock();
            _ghostRenderers ??= ghostMesh.GetComponentsInChildren<Renderer>(true);

            for (int i = 0; i < _ghostRenderers.Length; i++)
            {
                var r = _ghostRenderers[i];
                if (r == null)
                    continue;

                r.GetPropertyBlock(_ghostMpb);
                _ghostMpb.SetColor(BaseColorId, tint);
                _ghostMpb.SetColor(ColorId, tint);
                r.SetPropertyBlock(_ghostMpb);
            }
        }

        private void ClearGhostTint()
        {
            if (_ghostRenderers == null)
                return;

            for (int i = 0; i < _ghostRenderers.Length; i++)
            {
                if (_ghostRenderers[i] != null)
                    _ghostRenderers[i].SetPropertyBlock(null);
            }
        }
    }
}
