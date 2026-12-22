using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    [RequireComponent(typeof(XRGrabInteractable))]
    public class WeaponPart : MonoBehaviour
    {
        [Header("Data")]
        public PartData data;

        [Header("Haptics")]
        public bool enableGrabHaptics = true;
        [Range(0f, 1f)] public float grabHapticAmplitude = 0.35f;
        public float grabHapticDuration = 0.06f;

        [Header("Audio (Optional)")]
        public AudioClip grabSound;
        public AudioClip dropSound;
        [Tooltip("Minimum collision speed (m/s) required to trigger drop foley.")]
        public float minDropSoundSpeed = 0.45f;

        private XRGrabInteractable _grab;
        private WeaponBase _weaponBase;
        private float _lastDropSoundTime;
        private const float DropSoundCooldown = 0.14f;

        public XRGrabInteractable GrabInteractable => _grab;

        [HideInInspector] public bool hasTraySlot;
        [HideInInspector] public Vector3 traySlotPosition;
        [HideInInspector] public Quaternion traySlotRotation = Quaternion.identity;

        private void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            _weaponBase = GetComponentInParent<WeaponBase>();

            if (data == null)
            {
                Debug.LogWarning($"[WeaponPart] {name} has no PartData assigned!", this);
            }
        }

        private void OnEnable()
        {
            if (_grab != null)
            {
                _grab.selectEntered.AddListener(OnSelectEntered);
            }
        }

        private void OnDisable()
        {
            if (_grab != null)
            {
                _grab.selectEntered.RemoveListener(OnSelectEntered);
            }
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            // Only trigger grab haptic/audio if grabbed by a hand/controller (not a socket)
            if (args.interactorObject is not XRSocketInteractor)
            {
                if (enableGrabHaptics)
                {
                    WeaponHaptics.SendImpulse(args.interactorObject, grabHapticAmplitude, grabHapticDuration);
                }

                if (grabSound != null)
                {
                    WeaponSoundManager.PlayAtPoint(grabSound, transform.position, 0.45f);
                }
                else
                {
                    WeaponSoundManager.PlayFromProfile(_weaponBase != null ? _weaponBase.audioProfile : null, WeaponSoundType.Grab, transform.position, 0.4f);
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Time.time - _lastDropSoundTime < DropSoundCooldown) return;
            float speed = collision.relativeVelocity.magnitude;
            if (speed < minDropSoundSpeed) return;

            _lastDropSoundTime = Time.time;
            float vol = Mathf.Clamp(speed * 0.22f, 0.15f, 0.85f);

            if (dropSound != null)
            {
                WeaponSoundManager.PlayAtPoint(dropSound, transform.position, vol, 1f + Random.Range(-0.08f, 0.08f));
            }
            else
            {
                WeaponSoundManager.PlayFromProfile(_weaponBase != null ? _weaponBase.audioProfile : null, WeaponSoundType.Drop, transform.position, vol);
            }
        }
    }
}
