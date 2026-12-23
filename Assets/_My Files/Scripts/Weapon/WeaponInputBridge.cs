using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Bridges XR controller face buttons on the hand holding a weapon to magazine ejection
    /// and bolt release, without requiring per-prefab InputActionReference assets.
    /// </summary>
    [RequireComponent(typeof(WeaponBase))]
    public class WeaponInputBridge : MonoBehaviour
    {
        [Header("Controller Button Mapping")]
        [Tooltip("If true, pressing Primary Button (A / X) on the holding hand ejects the magazine.")]
        public bool primaryButtonEjectsMag = true;

        [Tooltip("If true, pressing Secondary Button (B / Y) on the holding hand releases a locked bolt.")]
        public bool secondaryButtonReleasesBolt = true;

        private WeaponBase _weaponBase;
        private XRGrabInteractable _weaponGrab;
        private IXRInteractor _lastHoldingInteractor;
        private bool _wasPrimaryPressed;
        private bool _wasSecondaryPressed;

        private void Awake()
        {
            _weaponBase = GetComponent<WeaponBase>();
            _weaponGrab = GetComponent<XRGrabInteractable>();
        }

        private void Update()
        {
            if (_weaponBase == null || _weaponGrab == null || _weaponGrab.interactorsSelecting.Count == 0)
            {
                _lastHoldingInteractor = null;
                _wasPrimaryPressed = false;
                _wasSecondaryPressed = false;
                return;
            }

            var holdingInteractor = _weaponGrab.interactorsSelecting[0];
            if (holdingInteractor == null)
            {
                _lastHoldingInteractor = null;
                _wasPrimaryPressed = false;
                _wasSecondaryPressed = false;
                return;
            }

            if (holdingInteractor != _lastHoldingInteractor)
            {
                _lastHoldingInteractor = holdingInteractor;
                _wasPrimaryPressed = false;
                _wasSecondaryPressed = false;
            }

            XRNode node = ResolveHandNode(holdingInteractor);
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.isValid) return;

            if (primaryButtonEjectsMag && device.TryGetFeatureValue(CommonUsages.primaryButton, out bool primaryPressed))
            {
                if (primaryPressed && !_wasPrimaryPressed)
                {
                    _weaponBase.EjectMagazine();
                }
                _wasPrimaryPressed = primaryPressed;
            }

            if (secondaryButtonReleasesBolt && device.TryGetFeatureValue(CommonUsages.secondaryButton, out bool secondaryPressed))
            {
                if (secondaryPressed && !_wasSecondaryPressed && _weaponBase.weaponSlide != null && _weaponBase.weaponSlide.isLockedBack)
                {
                    _weaponBase.weaponSlide.ReleaseBolt();
                }
                _wasSecondaryPressed = secondaryPressed;
            }
        }

        private static XRNode ResolveHandNode(IXRInteractor interactor)
        {
            if (interactor is XRBaseInputInteractor inputInteractor && inputInteractor.handedness == InteractorHandedness.Left)
                return XRNode.LeftHand;

            string objName = interactor.transform != null ? interactor.transform.name : string.Empty;
            if (objName.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return XRNode.LeftHand;

            return XRNode.RightHand;
        }
    }
}
