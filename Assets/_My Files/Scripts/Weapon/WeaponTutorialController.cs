using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace VRWeaponSimulator
{
    public enum TutorialPhase
    {
        Inactive,
        Disassemble,
        Reassemble,
        Complete
    }

    /// <summary>
    /// Guided step-by-step armorer tutorial computed automatically from each weapon's
    /// requiredSockets dependency graph (works on all 9 weapons without manual lists).
    /// </summary>
    public class WeaponTutorialController : MonoBehaviour
    {
        public WeaponBase weaponBase;
        public TutorialPhase CurrentPhase { get; private set; } = TutorialPhase.Inactive;
        public int CurrentStepIndex { get; private set; }
        public int TotalSteps => _orderedSockets.Count;
        public string CurrentInstruction { get; private set; } = string.Empty;

        public UnityEvent onTutorialUpdated;
        public UnityEvent onTutorialCompleted;

        private readonly List<WeaponSocket> _orderedSockets = new();
        private bool _subscribed;
        private AssemblyMode _savedAssemblyMode;
        private bool _hasSavedAssemblyMode;
        private WeaponGhostVisualController _cachedGhostCtrl;

        public bool IsActive => CurrentPhase == TutorialPhase.Disassemble || CurrentPhase == TutorialPhase.Reassemble;

        private void OnDisable()
        {
            Unsubscribe();
            ClearGhostHighlights();
        }

        public void BindWeapon(WeaponBase weapon)
        {
            if (weaponBase == weapon) return;

            bool wasActive = IsActive;
            Unsubscribe();
            ClearGhostHighlights();
            RestoreSavedAssemblyMode();

            weaponBase = weapon;
            _cachedGhostCtrl = null;

            if (wasActive && weaponBase != null)
                StartTutorial();
        }

        public void ToggleTutorial()
        {
            if (IsActive)
                StopTutorial();
            else
                StartTutorial();
        }

        public void StartTutorial()
        {
            if (weaponBase == null) return;

            BuildAssemblyOrder(weaponBase);
            if (_orderedSockets.Count == 0) return;

            Subscribe();

            if (!_hasSavedAssemblyMode)
            {
                _savedAssemblyMode = weaponBase.assemblyMode;
                _hasSavedAssemblyMode = true;
            }
            weaponBase.assemblyMode = AssemblyMode.RealisticArmorer;

            // Start with Disassemble if weapon has parts attached, otherwise Reassemble
            if (weaponBase.attachedParts.Count > 0)
            {
                CurrentPhase = TutorialPhase.Disassemble;
                CurrentStepIndex = _orderedSockets.Count - 1;
            }
            else
            {
                CurrentPhase = TutorialPhase.Reassemble;
                CurrentStepIndex = 0;
            }

            AdvanceToNextIncompleteStep(false);
            UpdateInstructionAndHighlight();
            onTutorialUpdated?.Invoke();
        }

        public void StopTutorial()
        {
            Unsubscribe();
            RestoreSavedAssemblyMode();
            CurrentPhase = TutorialPhase.Inactive;
            CurrentInstruction = string.Empty;
            ClearGhostHighlights();
            onTutorialUpdated?.Invoke();
        }

        private void RestoreSavedAssemblyMode()
        {
            if (_hasSavedAssemblyMode && weaponBase != null)
                weaponBase.assemblyMode = _savedAssemblyMode;
            _hasSavedAssemblyMode = false;
        }

        private WeaponGhostVisualController GetGhostController()
        {
            if (weaponBase == null) return null;
            if (_cachedGhostCtrl == null || _cachedGhostCtrl.weaponBase != weaponBase)
                _cachedGhostCtrl = weaponBase.GetComponentInChildren<WeaponGhostVisualController>(true);
            return _cachedGhostCtrl;
        }

        private void Subscribe()
        {
            if (_subscribed || weaponBase == null) return;
            weaponBase.onPartAttached.AddListener(OnPartChanged);
            weaponBase.onPartDetached.AddListener(OnPartChanged);
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || weaponBase == null) return;
            weaponBase.onPartAttached.RemoveListener(OnPartChanged);
            weaponBase.onPartDetached.RemoveListener(OnPartChanged);
            _subscribed = false;
        }

        private void OnPartChanged(WeaponPart _)
        {
            if (!IsActive || weaponBase == null) return;
            AdvanceToNextIncompleteStep(true);
            UpdateInstructionAndHighlight();
            onTutorialUpdated?.Invoke();
        }

        private void AdvanceToNextIncompleteStep(bool playStepSound)
        {
            if (CurrentPhase == TutorialPhase.Disassemble)
            {
                // Find last still-attached socket (reverse topological order)
                int nextIdx = -1;
                for (int i = _orderedSockets.Count - 1; i >= 0; i--)
                {
                    if (IsSocketAttached(_orderedSockets[i]))
                    {
                        nextIdx = i;
                        break;
                    }
                }

                if (nextIdx >= 0)
                {
                    if (playStepSound && nextIdx != CurrentStepIndex)
                        WeaponSoundManager.PlayFromProfile(weaponBase.audioProfile, WeaponSoundType.StepComplete, weaponBase.transform.position, 0.5f);
                    CurrentStepIndex = nextIdx;
                }
                else
                {
                    CurrentPhase = TutorialPhase.Reassemble;
                    CurrentStepIndex = 0;
                    if (playStepSound)
                        WeaponSoundManager.PlayFromProfile(weaponBase.audioProfile, WeaponSoundType.StepComplete, weaponBase.transform.position, 0.65f);
                }
            }
            else if (CurrentPhase == TutorialPhase.Reassemble)
            {
                int nextIdx = -1;
                for (int i = 0; i < _orderedSockets.Count; i++)
                {
                    if (!IsSocketAttached(_orderedSockets[i]))
                    {
                        nextIdx = i;
                        break;
                    }
                }

                if (nextIdx >= 0)
                {
                    if (playStepSound && nextIdx != CurrentStepIndex)
                        WeaponSoundManager.PlayFromProfile(weaponBase.audioProfile, WeaponSoundType.StepComplete, weaponBase.transform.position, 0.5f);
                    CurrentStepIndex = nextIdx;
                }
                else
                {
                    CurrentPhase = TutorialPhase.Complete;
                    CurrentInstruction = "Tutorial Complete! Field-strip and reassembly mastered.";
                    ClearGhostHighlights();
                    WeaponSoundManager.PlayFromProfile(weaponBase.audioProfile, WeaponSoundType.TutorialComplete, weaponBase.transform.position, 0.8f);
                    onTutorialCompleted?.Invoke();
                }
            }
        }

        private void UpdateInstructionAndHighlight()
        {
            if (CurrentPhase == TutorialPhase.Complete || !IsActive || _orderedSockets.Count == 0)
                return;

            var socket = _orderedSockets[Mathf.Clamp(CurrentStepIndex, 0, _orderedSockets.Count - 1)];
            string partName = GetSocketLabel(socket);
            int displayStep = CurrentPhase == TutorialPhase.Disassemble
                ? (_orderedSockets.Count - CurrentStepIndex)
                : (CurrentStepIndex + 1);

            if (CurrentPhase == TutorialPhase.Disassemble)
            {
                CurrentInstruction = $"<b>DISASSEMBLE ({displayStep}/{_orderedSockets.Count}):</b> Grab and remove <b>{partName}</b>";
            }
            else
            {
                CurrentInstruction = $"<b>REASSEMBLE ({displayStep}/{_orderedSockets.Count}):</b> Snap <b>{partName}</b> onto the highlighted ghost";
            }

            // Coordinate with WeaponGhostVisualController so tutorial highlighting works identically
            // in Proximity, AlwaysOn, and Disabled modes without being overwritten at 20Hz.
            WeaponSocket activeHighlight = (CurrentPhase == TutorialPhase.Reassemble && socket != null && !socket.hasSelection)
                ? socket
                : null;

            var ghostCtrl = GetGhostController();
            if (ghostCtrl != null)
            {
                ghostCtrl.SetTutorialOverride(activeHighlight);
            }
            else
            {
                for (int i = 0; i < _orderedSockets.Count; i++)
                {
                    var s = _orderedSockets[i];
                    if (s != null && s.ghostMesh != null)
                        s.ghostMesh.SetActive(s == activeHighlight);
                }
            }
        }

        private void ClearGhostHighlights()
        {
            var ghostCtrl = GetGhostController();
            if (ghostCtrl != null)
            {
                ghostCtrl.ClearTutorialOverride();
                return;
            }

            for (int i = 0; i < _orderedSockets.Count; i++)
            {
                if (_orderedSockets[i] != null && _orderedSockets[i].ghostMesh != null)
                    _orderedSockets[i].ghostMesh.SetActive(false);
            }
        }

        private static bool IsSocketAttached(WeaponSocket socket)
        {
            return socket != null && socket.hasSelection;
        }

        private static string GetSocketLabel(WeaponSocket socket)
        {
            if (socket == null) return "Component";
            if (socket.expectedPart != null && socket.expectedPart.data != null && !string.IsNullOrEmpty(socket.expectedPart.data.partName))
                return socket.expectedPart.data.partName;
            return socket.name;
        }

        /// <summary>
        /// Topological sort over requiredSockets (receivers first, dependent parts later).
        /// </summary>
        private void BuildAssemblyOrder(WeaponBase weapon)
        {
            _orderedSockets.Clear();
            var sockets = weapon.GetSockets();
            var visited = new HashSet<WeaponSocket>();
            var visiting = new HashSet<WeaponSocket>();

            void Visit(WeaponSocket s)
            {
                if (s == null || visited.Contains(s) || visiting.Contains(s)) return;
                visiting.Add(s);
                if (s.requiredSockets != null)
                {
                    for (int i = 0; i < s.requiredSockets.Count; i++)
                        Visit(s.requiredSockets[i]);
                }
                visiting.Remove(s);
                visited.Add(s);
                _orderedSockets.Add(s);
            }

            for (int i = 0; i < sockets.Length; i++)
                Visit(sockets[i]);
        }
    }
}
