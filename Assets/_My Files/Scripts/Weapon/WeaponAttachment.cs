using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    public enum AttachmentSlotType
    {
        Optic,
        Muzzle,
        Underbarrel,
        SideRail,
        Stock
    }

    /// <summary>
    /// Universal modular weapon attachment that can snap into any matching AttachmentSocket.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class WeaponAttachment : MonoBehaviour
    {
        [Header("Metadata")]
        public string displayName;
        public AttachmentSlotType slotType = AttachmentSlotType.Optic;
        public float weightKg = 0.25f;
        [TextArea] public string description;

        [Header("Haptics")]
        public bool enableGrabHaptics = true;
        [Range(0f, 1f)] public float grabHapticAmplitude = 0.3f;
        public float grabHapticDuration = 0.05f;

        [Header("Audio (Optional)")]
        public AudioClip grabSound;
        public AudioClip dropSound;
        [Tooltip("Minimum collision speed (m/s) required to trigger drop foley.")]
        public float minDropSoundSpeed = 0.45f;

        public XRGrabInteractable GrabInteractable { get; private set; }
        public bool IsAttached { get; internal set; }
        public AttachmentSocket CurrentSocket { get; internal set; }

        private float _lastDropSoundTime;
        private const float DropSoundCooldown = 0.14f;

        private void Awake()
        {
            GrabInteractable = GetComponent<XRGrabInteractable>();
            if (string.IsNullOrWhiteSpace(displayName))
                displayName = name.Replace("(Clone)", string.Empty).Trim();
        }

        private void OnEnable()
        {
            if (GrabInteractable != null)
                GrabInteractable.selectEntered.AddListener(OnSelectEntered);
        }

        private void OnDisable()
        {
            if (GrabInteractable != null)
                GrabInteractable.selectEntered.RemoveListener(OnSelectEntered);
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor)
                return;

            if (enableGrabHaptics)
                WeaponHaptics.SendImpulse(args.interactorObject, grabHapticAmplitude, grabHapticDuration);

            if (grabSound != null)
                WeaponSoundManager.PlayAtPoint(grabSound, transform.position, 0.45f);
            else
                WeaponSoundManager.PlayAtPoint(WeaponSoundManager.GrabClip, transform.position, 0.4f);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsAttached)
                return;

            if (Time.time - _lastDropSoundTime < DropSoundCooldown)
                return;

            float speed = collision.relativeVelocity.magnitude;
            if (speed < minDropSoundSpeed)
                return;

            _lastDropSoundTime = Time.time;
            float vol = Mathf.Clamp(speed * 0.22f, 0.15f, 0.85f);

            if (dropSound != null)
                WeaponSoundManager.PlayAtPoint(dropSound, transform.position, vol, 1f + Random.Range(-0.08f, 0.08f));
            else
                WeaponSoundManager.PlayAtPoint(WeaponSoundManager.DropClip, transform.position, vol, 1f + Random.Range(-0.06f, 0.06f));
        }
    }
}
