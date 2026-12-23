using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Attach this to a weapon's front handguard, barrel guard, or forward grip.
    /// Provides authentic two-handed stabilization and aiming in VR when held with the offhand.
    /// </summary>
    [RequireComponent(typeof(XRBaseInteractable))]
    public class WeaponSecondaryGrip : MonoBehaviour
    {
        private static readonly Dictionary<WeaponBase, WeaponSecondaryGrip> ActiveGrips = new();

        [Header("Weapon References")]
        public WeaponBase weaponBase;

        [Header("Haptics")]
        public bool enableHaptics = true;
        [Range(0f, 1f)] public float gripHapticAmplitude = 0.45f;
        public float gripHapticDuration = 0.08f;

        [Header("Stabilization")]
        [Tooltip("How smoothly the weapon rotates towards the secondary hand (higher = snappier).")]
        public float rotationSmoothing = 25f;

        private XRBaseInteractable _interactable;
        private IXRInteractor _secondaryHand;
        private XRGrabInteractable _mainWeaponGrab;
        private Quaternion _smoothedRotation;
        private bool _hasSmoothedRotation;

        public bool IsBeingHeld => _secondaryHand != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveGrips.Clear();
        }

        private void Awake()
        {
            _interactable = GetComponent<XRBaseInteractable>();

            if (weaponBase == null)
                weaponBase = GetComponentInParent<WeaponBase>();
        }

        private void Start()
        {
            if (weaponBase != null)
                _mainWeaponGrab = weaponBase.GetComponent<XRGrabInteractable>();
        }

        private void OnEnable()
        {
            if (_interactable != null)
            {
                _interactable.selectEntered.AddListener(OnSelectEntered);
                _interactable.selectExited.AddListener(OnSelectExited);
            }
        }

        private void OnDisable()
        {
            if (_interactable != null)
            {
                _interactable.selectEntered.RemoveListener(OnSelectEntered);
                _interactable.selectExited.RemoveListener(OnSelectExited);
            }

            ReleaseOwnership();
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (args.interactorObject is not XRSocketInteractor)
            {
                _secondaryHand = args.interactorObject;
                if (weaponBase != null)
                {
                    ActiveGrips[weaponBase] = this;
                    _smoothedRotation = weaponBase.transform.rotation;
                    _hasSmoothedRotation = true;
                }

                if (enableHaptics)
                    WeaponHaptics.SendImpulse(_secondaryHand, gripHapticAmplitude, gripHapticDuration);
            }
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            if (args.interactorObject == _secondaryHand)
            {
                ReleaseOwnership();
            }
        }

        private void ReleaseOwnership()
        {
            _secondaryHand = null;
            _hasSmoothedRotation = false;
            if (weaponBase != null && ActiveGrips.TryGetValue(weaponBase, out var active) && active == this)
            {
                ActiveGrips.Remove(weaponBase);
            }
        }

        private void LateUpdate()
        {
            // Only stabilize when both the main weapon and this secondary grip are held,
            // and only let one secondary grip drive a given weapon at a time.
            if (_secondaryHand == null || weaponBase == null) return;
            if (ActiveGrips.TryGetValue(weaponBase, out var active) && active != this) return;

            if (_mainWeaponGrab == null)
                _mainWeaponGrab = weaponBase.GetComponent<XRGrabInteractable>();

            // Check if main weapon is held
            if (_mainWeaponGrab != null && _mainWeaponGrab.interactorsSelecting.Count > 0)
            {
                var mainHand = _mainWeaponGrab.interactorsSelecting[0];
                Transform attach = _mainWeaponGrab.attachTransform != null
                    ? _mainWeaponGrab.attachTransform
                    : weaponBase.transform;

                Vector3 pivot = mainHand.transform.position;
                Vector3 targetForward = (_secondaryHand.transform.position - pivot).normalized;
                if (targetForward.sqrMagnitude > 0.001f)
                {
                    Vector3 up = mainHand.transform.up;
                    if (Mathf.Abs(Vector3.Dot(targetForward, up)) > 0.98f)
                    {
                        up = Mathf.Abs(Vector3.Dot(targetForward, mainHand.transform.right)) <= 0.98f
                            ? mainHand.transform.right
                            : Vector3.up;
                    }

                    Quaternion targetRotation = Quaternion.LookRotation(targetForward, up);
                    if (!_hasSmoothedRotation)
                    {
                        _smoothedRotation = weaponBase.transform.rotation;
                        _hasSmoothedRotation = true;
                    }

                    float t = 1f - Mathf.Exp(-rotationSmoothing * Time.deltaTime);
                    _smoothedRotation = Quaternion.Slerp(_smoothedRotation, targetRotation, t);

                    // Preserve the attach point offset relative to the main hand when applying rotation
                    Vector3 attachLocalOffset = Quaternion.Inverse(weaponBase.transform.rotation) * (attach.position - weaponBase.transform.position);
                    weaponBase.transform.rotation = _smoothedRotation;
                    weaponBase.transform.position = pivot - (_smoothedRotation * attachLocalOffset);
                }
            }
            else
            {
                _hasSmoothedRotation = false;
            }
        }
    }
}
