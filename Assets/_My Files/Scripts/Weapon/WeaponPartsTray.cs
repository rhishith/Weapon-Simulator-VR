using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Organizes field-stripped weapon parts neatly into a centered 4x3 grid of magnetic tray slots
    /// on the workbench so parts stay readable and never scatter or clip into the mat.
    /// </summary>
    public class WeaponPartsTray : MonoBehaviour
    {
        [Header("Grid Layout")]
        public int columns = 4;
        public float spacingX = 0.21f;
        public float spacingZ = 0.16f;
        public float surfaceHeightOffset = 0.008f;

        [Header("Animation")]
        public float glideDuration = 0.28f;

        private readonly List<Coroutine> _activeGlides = new();
        private WeaponBase _suspendedWeapon;
        private Coroutine _resumeSocketsCoroutine;

        private void OnDisable()
        {
            StopAllGlides();
            StopResumeCoroutine();
            ResumeSuspendedSockets();
        }

        public void AssignAndArrangeParts(WeaponBase weapon)
        {
            if (weapon == null) return;
            StopAllGlides();
            StopResumeCoroutine();

            if (_suspendedWeapon != null && _suspendedWeapon != weapon)
                ResumeSuspendedSockets();

            var parts = weapon.allParts;
            if (parts == null || parts.Count == 0) return;

            int validCount = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] != null)
                    validCount++;
            }
            if (validCount == 0) return;

            // Suspend sockets while parts glide to the tray so they cannot snap back mid-flight
            SetWeaponSocketsSuspended(weapon, true);
            _suspendedWeapon = weapon;

            int cols = Mathf.Max(1, columns);
            int rows = Mathf.CeilToInt((float)validCount / cols);

            int validIndex = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                if (part == null) continue;

                int col = validIndex % cols;
                int row = validIndex / cols;

                float centeredX = (col - (cols - 1) * 0.5f) * spacingX;
                float centeredZ = ((rows - 1) * 0.5f - row) * spacingZ;
                Quaternion worldRot = transform.rotation * Quaternion.Euler(0f, 90f, 0f);
                float bottomLift = GetBottomOffsetFromPivot(part, worldRot);

                Vector3 localOffset = new Vector3(centeredX, surfaceHeightOffset, centeredZ);
                Vector3 worldPos = transform.TransformPoint(localOffset) + Vector3.up * bottomLift;

                part.hasTraySlot = true;
                part.traySlotPosition = worldPos;
                part.traySlotRotation = worldRot;

                if (part.TryGetComponent<Rigidbody>(out var rb))
                {
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                    rb.isKinematic = true;
                }

                _activeGlides.Add(StartCoroutine(GlidePartToSlot(part, worldPos, worldRot)));
                validIndex++;
            }

            _resumeSocketsCoroutine = StartCoroutine(ResumeSocketsAfterGlides(weapon));
        }

        public void ClearTraySlots(WeaponBase weapon)
        {
            StopAllGlides();
            StopResumeCoroutine();
            ResumeSuspendedSockets();

            if (weapon == null || weapon.allParts == null) return;

            for (int i = 0; i < weapon.allParts.Count; i++)
            {
                if (weapon.allParts[i] != null)
                    weapon.allParts[i].hasTraySlot = false;
            }
        }

        private IEnumerator ResumeSocketsAfterGlides(WeaponBase weapon)
        {
            float waitTime = Mathf.Max(glideDuration + 0.05f, 0.35f);
            yield return new WaitForSeconds(waitTime);

            _resumeSocketsCoroutine = null;
            if (_suspendedWeapon == weapon)
                ResumeSuspendedSockets();
        }

        private void ResumeSuspendedSockets()
        {
            if (_suspendedWeapon != null)
            {
                SetWeaponSocketsSuspended(_suspendedWeapon, false);
                _suspendedWeapon = null;
            }
        }

        private void StopResumeCoroutine()
        {
            if (_resumeSocketsCoroutine != null)
            {
                StopCoroutine(_resumeSocketsCoroutine);
                _resumeSocketsCoroutine = null;
            }
        }

        private static void SetWeaponSocketsSuspended(WeaponBase weapon, bool suspended)
        {
            if (weapon == null) return;
            var sockets = weapon.GetSockets();
            if (sockets == null) return;

            for (int i = 0; i < sockets.Length; i++)
            {
                if (sockets[i] != null)
                    sockets[i].SetInteractionSuspended(suspended);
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

        private IEnumerator GlidePartToSlot(WeaponPart part, Vector3 targetPos, Quaternion targetRot)
        {
            if (part == null) yield break;

            Transform partT = part.transform;
            Vector3 startPos = partT.position;
            Quaternion startRot = partT.rotation;
            float elapsed = 0f;

            while (elapsed < glideDuration)
            {
                if (part == null || partT == null) yield break;
                if (IsGrabbedByHand(part)) yield break;

                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, glideDuration));
                float eased = 1f - Mathf.Pow(1f - u, 3f);

                // Arc slightly upward so parts glide cleanly over the weapon silhouette
                Vector3 pos = Vector3.Lerp(startPos, targetPos, eased);
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.08f;

                partT.SetPositionAndRotation(pos, Quaternion.Slerp(startRot, targetRot, eased));
                yield return null;
            }

            if (part != null && partT != null && !IsGrabbedByHand(part))
                partT.SetPositionAndRotation(targetPos, targetRot);
        }

        private static bool IsGrabbedByHand(WeaponPart part)
        {
            if (part == null || part.GrabInteractable == null || !part.GrabInteractable.isSelected)
                return false;

            var selecting = part.GrabInteractable.interactorsSelecting;
            for (int i = 0; i < selecting.Count; i++)
            {
                if (selecting[i] is not XRSocketInteractor)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Computes how far upward (in world meters) to lift the part's pivot so the bottom of its
        /// visual meshes (or colliders) rests cleanly on the tray surface under targetWorldRot.
        /// </summary>
        private static float GetBottomOffsetFromPivot(WeaponPart part, Quaternion targetWorldRot)
        {
            if (part == null) return 0f;

            Transform partT = part.transform;
            Quaternion deltaRot = targetWorldRot * Quaternion.Inverse(partT.rotation);
            float minY = float.PositiveInfinity;
            bool found = false;

            var meshFilters = part.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;

                AccumulateMinY(mf.sharedMesh.bounds, mf.transform, partT.position, deltaRot, ref minY, ref found);
            }

            if (!found)
            {
                var renderers = part.GetComponentsInChildren<Renderer>(false);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || !r.enabled) continue;
                    AccumulateWorldBoundsMinY(r.bounds, partT.position, deltaRot, ref minY, ref found);
                }
            }

            if (!found)
            {
                var colliders = part.GetComponentsInChildren<Collider>(false);
                for (int i = 0; i < colliders.Length; i++)
                {
                    var col = colliders[i];
                    if (col == null || !col.enabled || col.isTrigger) continue;
                    AccumulateWorldBoundsMinY(col.bounds, partT.position, deltaRot, ref minY, ref found);
                }
            }

            if (!found || float.IsInfinity(minY))
                return 0f;

            return -minY;
        }

        private static void AccumulateMinY(Bounds localBounds, Transform meshT, Vector3 pivotWorld, Quaternion deltaRot, ref float minY, ref bool found)
        {
            Vector3 c = localBounds.center;
            Vector3 e = localBounds.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 worldCorner = meshT.TransformPoint(c + new Vector3(sx * e.x, sy * e.y, sz * e.z));
                float y = (deltaRot * (worldCorner - pivotWorld)).y;
                if (y < minY) minY = y;
                found = true;
            }
        }

        private static void AccumulateWorldBoundsMinY(Bounds worldBounds, Vector3 pivotWorld, Quaternion deltaRot, ref float minY, ref bool found)
        {
            Vector3 c = worldBounds.center - pivotWorld;
            Vector3 e = worldBounds.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = c + new Vector3(sx * e.x, sy * e.y, sz * e.z);
                float y = (deltaRot * corner).y;
                if (y < minY) minY = y;
                found = true;
            }
        }
    }
}
