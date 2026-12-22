using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Organizes field-stripped weapon parts neatly into a grid of magnetic tray slots
    /// on the workbench so parts stay readable and never scatter or clip off the table.
    /// </summary>
    public class WeaponPartsTray : MonoBehaviour
    {
        [Header("Grid Layout")]
        public int columns = 4;
        public float spacingX = 0.22f;
        public float spacingZ = 0.17f;
        public float surfaceHeightOffset = 0.035f;

        [Header("Animation")]
        public float glideDuration = 0.28f;

        private readonly List<Coroutine> _activeGlides = new();

        public void AssignAndArrangeParts(WeaponBase weapon)
        {
            if (weapon == null) return;
            StopAllGlides();

            var parts = weapon.allParts;
            if (parts == null || parts.Count == 0) return;

            int validIndex = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                if (part == null) continue;

                int col = validIndex % Mathf.Max(1, columns);
                int row = validIndex / Mathf.Max(1, columns);

                float centeredX = (col - (Mathf.Max(1, columns) - 1) * 0.5f) * spacingX;
                Vector3 localOffset = new Vector3(centeredX, surfaceHeightOffset, -row * spacingZ);
                Vector3 worldPos = transform.TransformPoint(localOffset);
                Quaternion worldRot = transform.rotation * Quaternion.Euler(0f, 90f, 0f);

                part.hasTraySlot = true;
                part.traySlotPosition = worldPos;
                part.traySlotRotation = worldRot;

                if (part.TryGetComponent<Rigidbody>(out var rb))
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                }

                _activeGlides.Add(StartCoroutine(GlidePartToSlot(part.transform, worldPos, worldRot)));
                validIndex++;
            }
        }

        public void ClearTraySlots(WeaponBase weapon)
        {
            StopAllGlides();
            if (weapon == null || weapon.allParts == null) return;

            for (int i = 0; i < weapon.allParts.Count; i++)
            {
                if (weapon.allParts[i] != null)
                    weapon.allParts[i].hasTraySlot = false;
            }
        }

        private void StopAllGlides()
        {
            for (int i = 0; i < _activeGlides.Count; i++)
            {
                if (_activeGlides[i] != null)
                    StopCoroutine(_activeGlides[i]);
            }
            _activeGlides.Clear();
        }

        private IEnumerator GlidePartToSlot(Transform partT, Vector3 targetPos, Quaternion targetRot)
        {
            if (partT == null) yield break;

            Vector3 startPos = partT.position;
            Quaternion startRot = partT.rotation;
            float elapsed = 0f;

            while (elapsed < glideDuration)
            {
                if (partT == null) yield break;
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, glideDuration));
                float eased = 1f - Mathf.Pow(1f - u, 3f);

                // Arc slightly upward so parts glide cleanly over the weapon silhouette
                Vector3 pos = Vector3.Lerp(startPos, targetPos, eased);
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.08f;

                partT.SetPositionAndRotation(pos, Quaternion.Slerp(startRot, targetRot, eased));
                yield return null;
            }

            if (partT != null)
                partT.SetPositionAndRotation(targetPos, targetRot);
        }
    }
}
