using System;
using UnityEngine;
using UnityEngine.Events;

namespace VRWeaponSimulator
{
    public enum ChallengeMode
    {
        FieldStripAndReassemble,
        ReassembleOnly
    }

    public enum ChallengePhase
    {
        Inactive,
        Disassemble,
        Reassemble,
        Complete
    }

    /// <summary>
    /// Timed Armorer Challenge speedrun controller (Field-Strip -> Reassemble or Reassemble-only).
    /// Tracks elapsed time, mistake count from blocked attempts, S/A/B/C rank, and persists best runs
    /// via ChallengeRecordStore.
    /// </summary>
    public class ArmorerChallengeController : MonoBehaviour
    {
        [Header("Target Weapon")]
        public WeaponBase weaponBase;

        [Header("Challenge Settings")]
        public ChallengeMode challengeMode = ChallengeMode.FieldStripAndReassemble;
        [Tooltip("Par time in seconds per weapon part (scaled by weaponBase.allParts.Count).")]
        public float parSecondsPerPart = 4.5f;
        [Tooltip("Multiplier applied to par time for S rank (must also have 0 mistakes).")]
        public float sRankTimeMultiplier = 0.85f;
        [Tooltip("Multiplier applied to par time for A rank.")]
        public float aRankTimeMultiplier = 1.15f;
        [Tooltip("Multiplier applied to par time for B rank.")]
        public float bRankTimeMultiplier = 1.50f;
        public int aRankMaxMistakes = 2;
        public int bRankMaxMistakes = 5;
        [Tooltip("Minimum interval between UI update events while the stopwatch is ticking.")]
        public float timerNotifyInterval = 0.1f;

        [Header("Events")]
        public UnityEvent onChallengeUpdated = new();
        public UnityEvent onChallengeCompleted = new();

        public bool IsRunning => Phase == ChallengePhase.Disassemble || Phase == ChallengePhase.Reassemble;
        public ChallengePhase Phase { get; private set; } = ChallengePhase.Inactive;
        public float ElapsedSeconds { get; private set; }
        public int Mistakes { get; private set; }
        public string CurrentRank { get; private set; } = "-";
        public float BestTimeSeconds { get; private set; } = -1f;
        public bool HasBestRecord => BestTimeSeconds > 0f;
        public bool LastRunWasNewBest { get; private set; }
        public float ParTimeSeconds => Mathf.Max(1, weaponBase != null ? weaponBase.allParts.Count : 1) * Mathf.Max(0.5f, parSecondsPerPart);

        private bool _subscribed;
        private bool _hasSavedAssemblyMode;
        private AssemblyMode _savedAssemblyMode;
        private bool _needsRemovalBeforeComplete;
        private float _notifyTimer;

        private void OnDisable()
        {
            if (IsRunning)
            {
                StopChallenge();
            }
            else
            {
                Unsubscribe();
                RestoreAssemblyMode();
            }
        }

        private void Update()
        {
            if (!IsRunning)
                return;

            ElapsedSeconds += Time.deltaTime;
            CurrentRank = CalculateRank(ElapsedSeconds, Mistakes);

            _notifyTimer += Time.deltaTime;
            if (_notifyTimer >= Mathf.Max(0.02f, timerNotifyInterval))
            {
                _notifyTimer = 0f;
                onChallengeUpdated?.Invoke();
            }
        }

        /// <summary>
        /// Binds the challenge controller to a weapon instance and loads its best record.
        /// Stops any active run on the previously bound weapon cleanly.
        /// </summary>
        public void BindWeapon(WeaponBase weapon)
        {
            if (weaponBase == weapon)
            {
                RefreshBestRecord();
                return;
            }

            if (IsRunning)
                StopChallenge();
            else
                Unsubscribe();

            weaponBase = weapon;
            ElapsedSeconds = 0f;
            Mistakes = 0;
            LastRunWasNewBest = false;
            CurrentRank = "-";
            Phase = ChallengePhase.Inactive;
            RefreshBestRecord();
            onChallengeUpdated?.Invoke();
        }

        public void ToggleChallenge()
        {
            if (IsRunning)
                StopChallenge();
            else
                StartChallenge();
        }

        public void StartChallenge(ChallengeMode mode)
        {
            challengeMode = mode;
            StartChallenge();
        }

        public void StartChallenge()
        {
            if (weaponBase == null)
            {
                Debug.LogWarning("[ArmorerChallengeController] Cannot start challenge: no WeaponBase bound.", this);
                return;
            }

            if (weaponBase.allParts.Count == 0)
            {
                Debug.LogWarning($"[ArmorerChallengeController] Cannot start challenge: {weaponBase.name} has no parts.", this);
                return;
            }

            Unsubscribe();

            if (!_hasSavedAssemblyMode)
            {
                _savedAssemblyMode = weaponBase.assemblyMode;
                _hasSavedAssemblyMode = true;
            }

            weaponBase.assemblyMode = AssemblyMode.RealisticArmorer;

            ElapsedSeconds = 0f;
            Mistakes = 0;
            LastRunWasNewBest = false;
            _notifyTimer = 0f;
            _needsRemovalBeforeComplete = false;

            if (challengeMode == ChallengeMode.FieldStripAndReassemble)
            {
                Phase = weaponBase.attachedParts.Count > 0
                    ? ChallengePhase.Disassemble
                    : ChallengePhase.Reassemble;
            }
            else
            {
                Phase = ChallengePhase.Reassemble;
                // Avoid completing immediately in 0.00s if the player starts ReassembleOnly on an assembled weapon.
                if (weaponBase.attachedParts.Count >= weaponBase.allParts.Count)
                    _needsRemovalBeforeComplete = true;
            }

            CurrentRank = CalculateRank(ElapsedSeconds, Mistakes);
            RefreshBestRecord();
            Subscribe();
            onChallengeUpdated?.Invoke();
        }

        public void StopChallenge()
        {
            Unsubscribe();
            RestoreAssemblyMode();
            Phase = ChallengePhase.Inactive;
            _needsRemovalBeforeComplete = false;
            _notifyTimer = 0f;
            onChallengeUpdated?.Invoke();
        }

        /// <summary>
        /// Reloads the stored best time for the currently bound weapon from ChallengeRecordStore.
        /// </summary>
        public void RefreshBestRecord()
        {
            string weaponId = GetWeaponId(weaponBase);
            var record = ChallengeRecordStore.GetRecord(weaponId);
            BestTimeSeconds = record != null && record.bestTimeSeconds > 0f ? record.bestTimeSeconds : -1f;
        }

        /// <summary>
        /// Computes S, A, B, or C rank based on elapsed time relative to weapon par time and mistake count.
        /// </summary>
        public string CalculateRank(float elapsedSeconds, int mistakes)
        {
            float par = ParTimeSeconds;

            if (mistakes == 0 && elapsedSeconds <= par * sRankTimeMultiplier)
                return "S";

            if (mistakes <= aRankMaxMistakes && elapsedSeconds <= par * aRankTimeMultiplier)
                return "A";

            if (mistakes <= bRankMaxMistakes && elapsedSeconds <= par * bRankTimeMultiplier)
                return "B";

            return "C";
        }

        /// <summary>
        /// Formats seconds as MM:SS.ff for HUD display.
        /// </summary>
        public static string FormatTime(float seconds)
        {
            if (seconds < 0f)
                return "--:--.--";

            int totalHundredths = Mathf.FloorToInt(seconds * 100f);
            int minutes = totalHundredths / 6000;
            int secs = (totalHundredths / 100) % 60;
            int hundredths = totalHundredths % 100;
            return $"{minutes:00}:{secs:00}.{hundredths:00}";
        }

        private void Subscribe()
        {
            if (_subscribed || weaponBase == null)
                return;

            weaponBase.onPartAttached.AddListener(OnPartAttached);
            weaponBase.onPartDetached.AddListener(OnPartDetached);
            weaponBase.onBlockedAttempt.AddListener(OnBlockedAttempt);
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || weaponBase == null)
                return;

            weaponBase.onPartAttached.RemoveListener(OnPartAttached);
            weaponBase.onPartDetached.RemoveListener(OnPartDetached);
            weaponBase.onBlockedAttempt.RemoveListener(OnBlockedAttempt);
            _subscribed = false;
        }

        private void RestoreAssemblyMode()
        {
            if (!_hasSavedAssemblyMode)
                return;

            if (weaponBase != null)
                weaponBase.assemblyMode = _savedAssemblyMode;

            _hasSavedAssemblyMode = false;
        }

        private void OnPartDetached(WeaponPart _)
        {
            if (!IsRunning || weaponBase == null)
                return;

            _needsRemovalBeforeComplete = false;

            if (Phase == ChallengePhase.Disassemble && weaponBase.attachedParts.Count == 0)
            {
                Phase = ChallengePhase.Reassemble;
                PlayStepSound(0.65f);
                onChallengeUpdated?.Invoke();
            }
        }

        private void OnPartAttached(WeaponPart _)
        {
            if (!IsRunning || weaponBase == null)
                return;

            if (Phase != ChallengePhase.Reassemble || _needsRemovalBeforeComplete)
                return;

            if (weaponBase.allParts.Count > 0 && weaponBase.attachedParts.Count >= weaponBase.allParts.Count)
            {
                CompleteChallenge();
            }
        }

        private void OnBlockedAttempt(WeaponSocket _, string __)
        {
            if (!IsRunning)
                return;

            Mistakes += 1;
            CurrentRank = CalculateRank(ElapsedSeconds, Mistakes);
            onChallengeUpdated?.Invoke();
        }

        private void CompleteChallenge()
        {
            Unsubscribe();
            RestoreAssemblyMode();

            Phase = ChallengePhase.Complete;
            CurrentRank = CalculateRank(ElapsedSeconds, Mistakes);

            string weaponId = GetWeaponId(weaponBase);
            LastRunWasNewBest = ChallengeRecordStore.RecordRun(weaponId, ElapsedSeconds, Mistakes, CurrentRank);
            RefreshBestRecord();

            PlayCompleteSound(0.85f);
            onChallengeUpdated?.Invoke();
            onChallengeCompleted?.Invoke();
        }

        private void PlayStepSound(float volume)
        {
            if (weaponBase == null)
                return;

            if (weaponBase.audioProfile != null)
                WeaponSoundManager.PlayFromProfile(weaponBase.audioProfile, WeaponSoundType.StepComplete, weaponBase.transform.position, volume);
            else
                WeaponSoundManager.PlayAtPoint(WeaponSoundManager.StepCompleteClip, weaponBase.transform.position, volume);
        }

        private void PlayCompleteSound(float volume)
        {
            if (weaponBase == null)
                return;

            if (weaponBase.audioProfile != null)
                WeaponSoundManager.PlayFromProfile(weaponBase.audioProfile, WeaponSoundType.TutorialComplete, weaponBase.transform.position, volume);
            else
                WeaponSoundManager.PlayAtPoint(WeaponSoundManager.TutorialCompleteClip, weaponBase.transform.position, volume);
        }

        private static string GetWeaponId(WeaponBase weapon)
        {
            if (weapon == null)
                return string.Empty;

            if (!string.IsNullOrWhiteSpace(weapon.weaponName))
                return weapon.weaponName.Trim();

            return weapon.name.Replace("(Clone)", string.Empty, StringComparison.Ordinal).Trim();
        }
    }
}
