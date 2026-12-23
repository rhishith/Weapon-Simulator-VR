using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Safety trigger volume placed beneath the workbench floor.
    /// Any WeaponPart that falls into it is cleanly recovered back to its magnetic tray slot
    /// or the configured fallback spawn anchor.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class WeaponDropRecovery : MonoBehaviour
    {
        [Tooltip("Fallback world position if a dropped part has no assigned tray slot.")]
        public Transform recoveryAnchor;
        public Vector3 fallbackPosition = new Vector3(0.0f, 1.25f, 0.80f);

        private void Awake()
        {
            var col = GetComponent<Collider>();
            if (col != null)
                col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            var part = other.GetComponentInParent<WeaponPart>();
            if (part != null)
            {
                RecoverWeaponPart(part);
                return;
            }

            var attachment = other.GetComponentInParent<WeaponAttachment>();
            if (attachment != null)
            {
                RecoverAttachment(attachment);
            }
        }

        private void RecoverWeaponPart(WeaponPart part)
        {
            // Never rip a part out of the player's hand or detach a part currently snapped onto a weapon socket
            if (part.GrabInteractable != null && part.GrabInteractable.isSelected)
                return;

            Vector3 targetPos;
            Quaternion targetRot = Quaternion.identity;

            if (part.hasTraySlot)
            {
                targetPos = part.traySlotPosition;
                targetRot = part.traySlotRotation;
            }
            else if (recoveryAnchor != null)
            {
                targetPos = recoveryAnchor.position + new Vector3(Random.Range(-0.12f, 0.12f), 0.08f, Random.Range(-0.08f, 0.08f));
                targetRot = recoveryAnchor.rotation;
            }
            else
            {
                targetPos = fallbackPosition + new Vector3(Random.Range(-0.12f, 0.12f), 0.08f, Random.Range(-0.08f, 0.08f));
            }

            if (part.TryGetComponent<Rigidbody>(out var rb))
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = part.hasTraySlot;
            }

            part.transform.SetPositionAndRotation(targetPos, targetRot);

            var weaponBase = part.GetComponentInParent<WeaponBase>();
            WeaponSoundManager.PlayFromProfile(weaponBase != null ? weaponBase.audioProfile : null, WeaponSoundType.Grab, targetPos, 0.35f);
        }

        private void RecoverAttachment(WeaponAttachment attachment)
        {
            if (attachment.IsAttached) return;
            if (attachment.GrabInteractable != null && attachment.GrabInteractable.isSelected)
                return;

            Vector3 targetPos = recoveryAnchor != null
                ? recoveryAnchor.position + new Vector3(Random.Range(-0.14f, 0.14f), 0.09f, Random.Range(-0.08f, 0.08f))
                : fallbackPosition + new Vector3(Random.Range(-0.14f, 0.14f), 0.09f, Random.Range(-0.08f, 0.08f));

            if (attachment.TryGetComponent<Rigidbody>(out var rb))
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }

            attachment.transform.SetPositionAndRotation(targetPos, Quaternion.identity);
            WeaponSoundManager.PlayFromProfile(null, WeaponSoundType.Grab, targetPos, 0.35f);
        }
    }
}
