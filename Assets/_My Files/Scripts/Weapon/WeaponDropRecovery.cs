using UnityEngine;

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
            if (part == null) return;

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
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = part.hasTraySlot;
            }

            part.transform.SetPositionAndRotation(targetPos, targetRot);
            WeaponSoundManager.PlayAtPoint(WeaponSoundManager.GrabClip, targetPos, 0.35f);
        }
    }
}
