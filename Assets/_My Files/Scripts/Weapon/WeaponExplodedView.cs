using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Smoothly explodes all weapon parts outward along logical disassembly axes with
    /// pooled blueprint guide lines, cleanly detaching/re-attaching sockets around transitions.
    /// </summary>
    public class WeaponExplodedView : MonoBehaviour
    {
        [Header("Exploded View Settings")]
        public float explosionScale = 0.24f;
        public float transitionSpeed = 7f;
        public bool showGuideLines = true;
        public Color guideLineColor = new Color(0.0f, 0.9f, 1.0f, 0.55f);

        private WeaponBase _weaponBase;
        private bool _isExploded;
        private bool _needsReattach;
        private float _currentAmount;
        private WeaponSocket[] _sockets;
        private Vector3[] _explodeOffsetsLocal;
        private LineRenderer[] _guideLines;
        private Material _lineMaterial;

        public bool IsExploded => _isExploded;

        private void Awake()
        {
            _weaponBase = GetComponent<WeaponBase>();
        }

        private void OnDisable()
        {
            SetGuideLinesVisible(false);

            // Guard cleanup when weapon is switched/deactivated mid-transition
            if (_isExploded || _currentAmount > 0f || _needsReattach)
            {
                _isExploded = false;
                _currentAmount = 0f;
                _needsReattach = false;
                SuspendSockets(false);
            }
        }

        private void OnDestroy()
        {
            CleanupGuideLines();
        }

        public void ToggleExploded()
        {
            SetExploded(!_isExploded);
        }

        public void SetExploded(bool exploded)
        {
            if (_weaponBase == null)
                _weaponBase = GetComponent<WeaponBase>();

            if (_weaponBase == null || _isExploded == exploded)
                return;

            _isExploded = exploded;
            _sockets = _weaponBase.GetSockets();

            if (_isExploded)
            {
                _needsReattach = false;
                PrepareExplodedOffsets();
                SuspendSockets(true);

                // Properly exit socket selections so XRI tracking does not fight the animation
                for (int i = 0; i < _sockets.Length; i++)
                {
                    var s = _sockets[i];
                    if (s == null) continue;

                    if (s.hasSelection && s.interactionManager != null && s.interactablesSelected.Count > 0)
                    {
                        var selected = s.interactablesSelected[0];
                        if (selected != null)
                            s.interactionManager.SelectExit((IXRSelectInteractor)s, selected);
                    }

                    if (s.expectedPart != null && s.expectedPart.TryGetComponent<Rigidbody>(out var rb))
                    {
                        if (!rb.isKinematic)
                        {
                            rb.linearVelocity = Vector3.zero;
                            rb.angularVelocity = Vector3.zero;
                        }
                        rb.isKinematic = true;
                    }
                }
            }
            else
            {
                _needsReattach = true;
                SetGuideLinesVisible(false);
            }

            WeaponSoundManager.PlayFromProfile(_weaponBase.audioProfile, _isExploded ? WeaponSoundType.RackBack : WeaponSoundType.RackForward, transform.position, 0.65f);
        }

        /// <summary>
        /// Immediately cancels any active explosion or collapse transition (e.g., before FieldStrip or AssembleAllParts).
        /// </summary>
        public void CancelExplodedView(bool reattach = false)
        {
            if (_weaponBase == null)
                _weaponBase = GetComponent<WeaponBase>();

            _sockets ??= _weaponBase != null ? _weaponBase.GetSockets() : null;
            _isExploded = false;
            _currentAmount = 0f;
            _needsReattach = false;
            SetGuideLinesVisible(false);

            if (reattach)
                ReattachPartsToSockets();
            else
                SuspendSockets(false);
        }

        private void Update()
        {
            if (_weaponBase == null || _sockets == null) return;

            float target = _isExploded ? 1f : 0f;
            if (Mathf.Approximately(_currentAmount, target))
            {
                if (!_isExploded && _needsReattach)
                {
                    _needsReattach = false;
                    CompleteCollapse();
                }
                else if (!_isExploded && _sockets.Length > 0 && _sockets[0] != null && _sockets[0].IsInteractionSuspended)
                {
                    SuspendSockets(false);
                }
                return;
            }

            _currentAmount = Mathf.MoveTowards(_currentAmount, target, transitionSpeed * Time.deltaTime);
            float eased = _currentAmount * _currentAmount * (3f - 2f * _currentAmount);

            for (int i = 0; i < _sockets.Length; i++)
            {
                var socket = _sockets[i];
                if (socket == null || socket.expectedPart == null) continue;

                Transform partT = socket.expectedPart.transform;
                Vector3 restPos = socket.transform.position;
                Vector3 explodedPos = restPos + transform.TransformVector(_explodeOffsetsLocal[i] * explosionScale);

                partT.SetPositionAndRotation(Vector3.Lerp(restPos, explodedPos, eased), socket.transform.rotation);

                if (_guideLines != null && i < _guideLines.Length && _guideLines[i] != null)
                {
                    bool lineActive = showGuideLines && _currentAmount > 0.02f;
                    _guideLines[i].enabled = lineActive;
                    if (lineActive)
                    {
                        _guideLines[i].SetPosition(0, restPos);
                        _guideLines[i].SetPosition(1, partT.position);
                    }
                }
            }

            if (!_isExploded && _currentAmount <= 0.001f)
            {
                _currentAmount = 0f;
                _needsReattach = false;
                SetGuideLinesVisible(false);
                CompleteCollapse();
            }
        }

        private void CompleteCollapse()
        {
            // If parts were sent to the tray mid-collapse, do not yank them back onto sockets
            bool anyInTray = false;
            if (_sockets != null)
            {
                for (int i = 0; i < _sockets.Length; i++)
                {
                    var s = _sockets[i];
                    if (s != null && s.expectedPart != null && s.expectedPart.hasTraySlot)
                    {
                        anyInTray = true;
                        break;
                    }
                }
            }

            if (anyInTray)
                SuspendSockets(false);
            else
                ReattachPartsToSockets();
        }

        private void ReattachPartsToSockets()
        {
            if (_sockets == null) return;

            for (int i = 0; i < _sockets.Length; i++)
            {
                var s = _sockets[i];
                if (s == null) continue;
                s.ResetRecycleCooldown();
                s.SetInteractionSuspended(false);
            }

            for (int i = 0; i < _sockets.Length; i++)
            {
                var s = _sockets[i];
                if (s == null || s.expectedPart == null) continue;

                s.expectedPart.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                if (s.expectedPart.TryGetComponent<Rigidbody>(out var rb))
                {
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                    rb.isKinematic = true;
                }
            }

            // Multi-pass SelectEnter so prerequisites attach before dependent parts in RealisticArmorer mode
            int maxPasses = Mathf.Max(1, _sockets.Length);
            for (int pass = 0; pass < maxPasses; pass++)
            {
                bool attachedAny = false;
                for (int i = 0; i < _sockets.Length; i++)
                {
                    var s = _sockets[i];
                    if (s == null || s.hasSelection || s.expectedPart == null || s.interactionManager == null) continue;

                    var grab = s.expectedPart.GrabInteractable != null
                        ? s.expectedPart.GrabInteractable
                        : s.expectedPart.GetComponent<XRGrabInteractable>();
                    if (grab == null || !s.CanSelect((IXRSelectInteractable)grab)) continue;

                    s.interactionManager.SelectEnter((IXRSelectInteractor)s, (IXRSelectInteractable)grab);
                    if (s.hasSelection)
                        attachedAny = true;
                }
                if (!attachedAny)
                    break;
            }
        }

        private void PrepareExplodedOffsets()
        {
            if (_explodeOffsetsLocal == null || _explodeOffsetsLocal.Length != _sockets.Length)
                _explodeOffsetsLocal = new Vector3[_sockets.Length];

            if (showGuideLines)
                EnsureGuideLinesPool();

            for (int i = 0; i < _sockets.Length; i++)
            {
                var s = _sockets[i];
                if (s == null) continue;

                PartType type = (s.expectedPart != null && s.expectedPart.data != null)
                    ? s.expectedPart.data.type
                    : PartType.Other;

                Vector3 dir = GetDisassemblyDirection(type, s.name);
                // Add slight radial separation from weapon center so co-typed parts stay clear
                Vector3 fromCenter = transform.InverseTransformPoint(s.transform.position);
                dir += new Vector3(fromCenter.x * 0.6f, 0f, fromCenter.z * 0.4f);
                if (dir.sqrMagnitude < 0.01f)
                    dir = Vector3.up;

                _explodeOffsetsLocal[i] = dir.normalized * (0.75f + (i % 3) * 0.22f);
            }
        }

        private void EnsureGuideLinesPool()
        {
            if (_lineMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    _lineMaterial = new Material(shader);
                    if (_lineMaterial.HasProperty("_BaseColor"))
                        _lineMaterial.SetColor("_BaseColor", guideLineColor);
                    _lineMaterial.color = guideLineColor;
                }
            }
            else
            {
                if (_lineMaterial.HasProperty("_BaseColor"))
                    _lineMaterial.SetColor("_BaseColor", guideLineColor);
                _lineMaterial.color = guideLineColor;
            }

            if (_guideLines != null && _guideLines.Length != _sockets.Length)
            {
                for (int i = 0; i < _guideLines.Length; i++)
                {
                    if (_guideLines[i] != null)
                        Destroy(_guideLines[i].gameObject);
                }
                _guideLines = null;
            }

            _guideLines ??= new LineRenderer[_sockets.Length];

            for (int i = 0; i < _sockets.Length; i++)
            {
                var s = _sockets[i];
                if (s == null) continue;

                var lr = _guideLines[i];
                if (lr == null)
                {
                    var lineGo = new GameObject($"BlueprintLine_{s.name}");
                    lineGo.transform.SetParent(transform, false);
                    lr = lineGo.AddComponent<LineRenderer>();
                    lr.positionCount = 2;
                    lr.startWidth = 0.0025f;
                    lr.endWidth = 0.0025f;
                    lr.useWorldSpace = true;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    _guideLines[i] = lr;
                }

                if (_lineMaterial != null) lr.sharedMaterial = _lineMaterial;
                lr.startColor = guideLineColor;
                lr.endColor = guideLineColor;
                lr.enabled = false;
            }
        }

        private static Vector3 GetDisassemblyDirection(PartType type, string partName)
        {
            if (partName.Contains("Receiver_Up")) return Vector3.up * 1.15f;
            if (partName.Contains("Receiver_Down")) return Vector3.down * 0.65f;
            if (partName.Contains("BarrelGuard")) return new Vector3(0f, 0.35f, 1.0f);

            return type switch
            {
                PartType.Barrel => Vector3.forward * 1.2f,
                PartType.Muzzle => Vector3.forward * 1.8f,
                PartType.Stock => Vector3.back * 1.25f,
                PartType.Magazine => Vector3.down * 1.25f,
                PartType.Trigger => Vector3.down * 0.9f,
                PartType.Grip => new Vector3(0f, -1.0f, -0.25f),
                PartType.Sight => Vector3.up * 1.35f,
                PartType.Rail => Vector3.up * 0.95f,
                PartType.Slide => new Vector3(0.75f, 0.45f, -0.5f),
                PartType.Bolt => new Vector3(0.75f, 0.45f, -0.5f),
                PartType.Receiver => Vector3.zero,
                _ => new Vector3(0.5f, 0.6f, 0f)
            };
        }

        private void SuspendSockets(bool suspend)
        {
            if (_sockets == null) return;
            for (int i = 0; i < _sockets.Length; i++)
            {
                if (_sockets[i] != null)
                    _sockets[i].SetInteractionSuspended(suspend);
            }
        }

        private void SetGuideLinesVisible(bool visible)
        {
            if (_guideLines == null) return;
            for (int i = 0; i < _guideLines.Length; i++)
            {
                if (_guideLines[i] != null)
                    _guideLines[i].enabled = visible;
            }
        }

        private void CleanupGuideLines()
        {
            if (_guideLines != null)
            {
                for (int i = 0; i < _guideLines.Length; i++)
                {
                    if (_guideLines[i] != null)
                        Destroy(_guideLines[i].gameObject);
                }
                _guideLines = null;
            }
            if (_lineMaterial != null)
            {
                Destroy(_lineMaterial);
                _lineMaterial = null;
            }
        }
    }
}
