using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VRWeaponSimulator;

namespace VRWeaponSimulator.UI
{
    public enum GhostDisplayMode
    {
        Proximity,
        AlwaysOn,
        Disabled
    }

    /// <summary>
    /// Interactive 3D Armorer Terminal HUD for the VR Workbench.
    /// Manages weapon spawning, live telemetry, assembly progress, and tactile workbench actions.
    /// </summary>
    public class WorkbenchHUD : MonoBehaviour
    {
        [Header("Target Weapon")]
        public WeaponBase targetWeapon;
        public Vector3 weaponSpawnPosition = new Vector3(-0.10f, 1.32f, 0.80f);
        public Vector3 weaponSpawnEulerAngles = new Vector3(0f, 90f, 0f);

        [Header("Weapon Catalog")]
        public WeaponCatalog weaponCatalog;
        public List<GameObject> availableWeaponPrefabs = new List<GameObject>();
        public int currentWeaponIndex = 0;

        [Header("Workbench Systems")]
        public WeaponPartsTray partsTray;
        public WeaponTutorialController tutorialController;
        public ArmorerChallengeController challengeController;
        public ComfortSettingsPanel comfortSettings;
        public WeaponMRModeController mrModeController;
        public GameObject comfortPanel;

        [Header("Header UI")]
        public TMP_Text weaponNameText;
        public TMP_Text weaponCategoryText;
        public TMP_Text statusBadgeText;
        public Image statusBadgeBackground;
        public TMP_Text progressCountText;
        public Image progressBar;

        [Header("Component Telemetry Card")]
        public TMP_Text telemetryTitleText;
        public TMP_Text telemetryTypeBadgeText;
        public TMP_Text telemetryWeightText;
        public TMP_Text telemetryStatusText;
        public TMP_Text telemetryDescriptionText;

        [Header("Control Buttons Text")]
        public TMP_Text modeButtonText;
        public TMP_Text ghostButtonText;
        public TMP_Text explodedButtonText;
        public TMP_Text tutorialButtonText;
        public TMP_Text challengeButtonText;
        public TMP_Text comfortButtonText;
        public TMP_Text xrayButtonText;
        public TMP_Text slowMoButtonText;
        public TMP_Text mrModeButtonText;

        [Header("Weapon Tab Buttons")]
        public List<Button> weaponTabButtons = new List<Button>();

        [Header("Colors")]
        public Color incompleteColor = new Color(0.98f, 0.65f, 0.12f); // Amber
        public Color assembledColor = new Color(0.12f, 0.85f, 0.55f);  // Emerald Green
        public Color chamberedColor = new Color(0.15f, 0.75f, 1.0f);   // Neon Cyan
        public Color activeTabColor = new Color(0.12f, 0.85f, 0.55f);
        public Color inactiveTabColor = new Color(0.18f, 0.22f, 0.28f);

        private WeaponPart _currentlyInspectedPart;
        private bool _currentlyInspectedIsHeld;
        private Button _ejectMagButton;
        private GhostDisplayMode _currentGhostMode = GhostDisplayMode.Proximity;
        private string _blockedAlertText;
        private float _blockedAlertUntil;

        private void Start()
        {
            if (targetWeapon == null)
                targetWeapon = FindAnyObjectByType<WeaponBase>();

            if (partsTray == null)
                partsTray = FindAnyObjectByType<WeaponPartsTray>();

            if (tutorialController == null)
                tutorialController = GetComponent<WeaponTutorialController>();

            if (tutorialController != null)
            {
                tutorialController.BindWeapon(targetWeapon);
                tutorialController.onTutorialUpdated.RemoveListener(OnTutorialUpdated);
                tutorialController.onTutorialUpdated.AddListener(OnTutorialUpdated);
            }

            if (challengeController == null)
                challengeController = GetComponent<ArmorerChallengeController>();

            if (challengeController != null)
            {
                challengeController.BindWeapon(targetWeapon);
                challengeController.onChallengeUpdated.RemoveListener(OnChallengeUpdated);
                challengeController.onChallengeUpdated.AddListener(OnChallengeUpdated);
                challengeController.onChallengeCompleted.RemoveListener(OnChallengeCompleted);
                challengeController.onChallengeCompleted.AddListener(OnChallengeCompleted);
            }

            if (comfortSettings == null)
                comfortSettings = GetComponent<ComfortSettingsPanel>();

            if (mrModeController == null)
                mrModeController = GetComponent<WeaponMRModeController>();

            if (comfortSettings != null)
            {
                comfortSettings.onMasterVolumeChanged.RemoveListener(ApplyMasterVolume);
                comfortSettings.onMasterVolumeChanged.AddListener(ApplyMasterVolume);
                comfortSettings.onHapticsScaleChanged.RemoveListener(ApplyHapticsScale);
                comfortSettings.onHapticsScaleChanged.AddListener(ApplyHapticsScale);

                ApplyMasterVolume(comfortSettings.MasterVolume);
                ApplyHapticsScale(comfortSettings.HapticsScale);
            }

            if (comfortPanel != null)
                comfortPanel.SetActive(false);

            SyncCurrentWeaponIndex();
            EnsureButtonBindings();
            RegisterWeaponEvents();
            ApplyGhostMode();
            UpdateDisplay();
            UpdateWeaponTabsVisual();
            UpdateTelemetryDisplay();
        }

        private void OnDestroy()
        {
            UnregisterWeaponEvents();

            if (tutorialController != null)
                tutorialController.onTutorialUpdated.RemoveListener(OnTutorialUpdated);

            if (challengeController != null)
            {
                challengeController.onChallengeUpdated.RemoveListener(OnChallengeUpdated);
                challengeController.onChallengeCompleted.RemoveListener(OnChallengeCompleted);
            }

            if (comfortSettings != null)
            {
                comfortSettings.onMasterVolumeChanged.RemoveListener(ApplyMasterVolume);
                comfortSettings.onHapticsScaleChanged.RemoveListener(ApplyHapticsScale);
            }
        }

        private void ApplyMasterVolume(float volume)
        {
            WeaponSoundManager.MasterVolume = Mathf.Clamp01(volume);
        }

        private void ApplyHapticsScale(float scale)
        {
            WeaponHaptics.GlobalScale = Mathf.Clamp01(scale);
        }

        private void SyncCurrentWeaponIndex()
        {
            if (targetWeapon == null || availableWeaponPrefabs == null) return;

            string targetName = targetWeapon.name;
            for (int i = 0; i < availableWeaponPrefabs.Count; i++)
            {
                var prefab = availableWeaponPrefabs[i];
                if (prefab != null && (prefab.name == targetName || prefab.name == targetWeapon.weaponName))
                {
                    currentWeaponIndex = i;
                    return;
                }
            }
        }

        /// <summary>
        /// Ensures HUD buttons work even if serialized persistent listeners are missing
        /// (e.g., older scenes rebuilt before persistent listener serialization).
        /// Skips any button that already has persistent listeners to avoid double-firing.
        /// </summary>
        private void EnsureButtonBindings()
        {
            if (weaponTabButtons != null)
            {
                for (int i = 0; i < weaponTabButtons.Count; i++)
                {
                    var tabBtn = weaponTabButtons[i];
                    if (tabBtn == null || tabBtn.onClick.GetPersistentEventCount() > 0) continue;

                    int capturedIndex = i;
                    tabBtn.onClick.RemoveAllListeners();
                    tabBtn.onClick.AddListener(() => SelectWeapon(capturedIndex));
                }
            }

            BindActionButtonByName("Btn_FieldStrip", FieldStripWeapon);
            BindActionButtonByName("Btn_AssembleAll", AssembleAllParts);
            _ejectMagButton = BindActionButtonByName("Btn_EjectMag", EjectMagazine);
            BindActionButtonByName("Btn_CycleBolt", CycleBoltAction);
            BindActionButtonByName("Btn_ToggleMode", ToggleAssemblyMode);
            BindActionButtonByName("Btn_ToggleGhosts", CycleGhostMode);
            BindActionButtonByName("Btn_ExplodedView", ToggleExplodedView);
            BindActionButtonByName("Btn_Tutorial", ToggleTutorial);
            BindActionButtonByName("Btn_Challenge", ToggleChallenge);
            BindActionButtonByName("Btn_Comfort", ToggleComfortPanel);
            BindActionButtonByName("Btn_XRay", ToggleXRay);
            BindActionButtonByName("Btn_SlowMo", ToggleSlowMotion);
            BindActionButtonByName("Btn_MRMode", ToggleMRMode);
        }

        private Button BindActionButtonByName(string objectName, UnityEngine.Events.UnityAction action)
        {
            foreach (var btn in GetComponentsInChildren<Button>(true))
            {
                if (btn != null && btn.name == objectName)
                {
                    if (btn.onClick.GetPersistentEventCount() == 0)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.onClick.AddListener(action);
                    }
                    return btn;
                }
            }
            return null;
        }

        private void OnEnable()
        {
            RegisterWeaponEvents();
        }

        private void OnDisable()
        {
            UnregisterWeaponEvents();
        }

        private void RegisterWeaponEvents()
        {
            if (targetWeapon == null) return;

            targetWeapon.onWeaponFullyAssembled.RemoveListener(UpdateDisplay);
            targetWeapon.onWeaponIncomplete.RemoveListener(UpdateDisplay);
            targetWeapon.onWeaponChambered.RemoveListener(UpdateDisplay);
            targetWeapon.onMagazineEjected.RemoveListener(UpdateDisplay);
            targetWeapon.onBlockedAttempt.RemoveListener(OnBlockedAttempt);
            targetWeapon.onPartAttached.RemoveListener(OnPartMembershipChanged);
            targetWeapon.onPartDetached.RemoveListener(OnPartMembershipChanged);

            targetWeapon.onWeaponFullyAssembled.AddListener(UpdateDisplay);
            targetWeapon.onWeaponIncomplete.AddListener(UpdateDisplay);
            targetWeapon.onWeaponChambered.AddListener(UpdateDisplay);
            targetWeapon.onMagazineEjected.AddListener(UpdateDisplay);
            targetWeapon.onBlockedAttempt.AddListener(OnBlockedAttempt);
            targetWeapon.onPartAttached.AddListener(OnPartMembershipChanged);
            targetWeapon.onPartDetached.AddListener(OnPartMembershipChanged);
        }

        private void UnregisterWeaponEvents()
        {
            if (targetWeapon == null) return;

            targetWeapon.onWeaponFullyAssembled.RemoveListener(UpdateDisplay);
            targetWeapon.onWeaponIncomplete.RemoveListener(UpdateDisplay);
            targetWeapon.onWeaponChambered.RemoveListener(UpdateDisplay);
            targetWeapon.onMagazineEjected.RemoveListener(UpdateDisplay);
            targetWeapon.onBlockedAttempt.RemoveListener(OnBlockedAttempt);
            targetWeapon.onPartAttached.RemoveListener(OnPartMembershipChanged);
            targetWeapon.onPartDetached.RemoveListener(OnPartMembershipChanged);
        }

        private void OnPartMembershipChanged(WeaponPart _)
        {
            UpdateDisplay();
            if (_currentlyInspectedPart == null)
                UpdateTelemetryDisplay();
        }

        private void OnChallengeUpdated()
        {
            UpdateDisplay();
            if (string.IsNullOrEmpty(_blockedAlertText) && _currentlyInspectedPart == null)
                UpdateTelemetryDisplay();
        }

        private void OnChallengeCompleted()
        {
            UpdateDisplay();
            UpdateTelemetryDisplay();
        }

        private void OnBlockedAttempt(WeaponSocket socket, string missingNames)
        {
            _blockedAlertText = string.IsNullOrEmpty(missingNames)
                ? "Prerequisite part required first."
                : $"Requires first: <b>{missingNames}</b>";
            _blockedAlertUntil = Time.time + 3.0f;
            UpdateTelemetryDisplay();
        }

        private void OnTutorialUpdated()
        {
            UpdateDisplay();
            UpdateTelemetryDisplay();
        }

        private void Update()
        {
            if (!string.IsNullOrEmpty(_blockedAlertText) && Time.time >= _blockedAlertUntil)
            {
                _blockedAlertText = null;
                UpdateTelemetryDisplay();
            }

            CheckHeldPartInspection();
        }

        private void CheckHeldPartInspection()
        {
            if (targetWeapon == null) return;

            WeaponPart heldPart = null;
            WeaponPart hoveredPart = null;

            foreach (var part in targetWeapon.allParts)
            {
                if (part == null || part.GrabInteractable == null) continue;

                var grab = part.GrabInteractable;
                for (int i = 0; i < grab.interactorsSelecting.Count; i++)
                {
                    if (grab.interactorsSelecting[i] is not UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor)
                    {
                        heldPart = part;
                        break;
                    }
                }

                if (heldPart != null)
                    break;

                if (hoveredPart == null && grab.isHovered)
                {
                    for (int i = 0; i < grab.interactorsHovering.Count; i++)
                    {
                        if (grab.interactorsHovering[i] is not UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor)
                        {
                            hoveredPart = part;
                            break;
                        }
                    }
                }
            }

            WeaponPart targetPart = heldPart != null ? heldPart : hoveredPart;
            bool isHeld = heldPart != null;

            if (targetPart != _currentlyInspectedPart || isHeld != _currentlyInspectedIsHeld)
            {
                _currentlyInspectedPart = targetPart;
                _currentlyInspectedIsHeld = isHeld;
                UpdateTelemetryDisplay();
            }
        }

        public void UpdateDisplay()
        {
            if (targetWeapon == null)
            {
                if (weaponNameText != null) weaponNameText.text = "NO WEAPON SELECTED";
                if (progressCountText != null) progressCountText.text = "0 / 0 Parts";
                if (progressBar != null) progressBar.fillAmount = 0f;
                return;
            }

            int total = targetWeapon.allParts.Count;
            int attached = targetWeapon.attachedParts.Count;
            float ratio = total > 0 ? (float)attached / total : 0f;

            if (weaponNameText != null)
                weaponNameText.text = GetFormattedWeaponName(targetWeapon.weaponName);

            if (weaponCategoryText != null)
                weaponCategoryText.text = GetWeaponCategory(targetWeapon.weaponName);

            // Status Badge
            if (statusBadgeText != null)
            {
                if (targetWeapon.isChambered)
                {
                    statusBadgeText.text = "[ CHAMBERED / READY ]";
                    if (statusBadgeBackground != null) statusBadgeBackground.color = chamberedColor;
                }
                else if (targetWeapon.isFullyAssembled)
                {
                    statusBadgeText.text = "[ FULLY ASSEMBLED ]";
                    if (statusBadgeBackground != null) statusBadgeBackground.color = assembledColor;
                }
                else
                {
                    statusBadgeText.text = "[ IN PROGRESS ]";
                    if (statusBadgeBackground != null) statusBadgeBackground.color = incompleteColor;
                }
            }

            if (progressCountText != null)
            {
                progressCountText.text = $"{attached} / {total} Parts ({Mathf.RoundToInt(ratio * 100)}%)";
            }

            if (progressBar != null)
            {
                progressBar.fillAmount = ratio;
                progressBar.color = targetWeapon.isFullyAssembled ? assembledColor : incompleteColor;
            }

            // Mode & Ghost button texts
            if (modeButtonText != null)
            {
                bool isRealistic = targetWeapon.assemblyMode == AssemblyMode.RealisticArmorer;
                modeButtonText.text = isRealistic ? "MODE: REALISTIC" : "MODE: FREE SANDBOX";
            }

            if (ghostButtonText != null)
            {
                switch (_currentGhostMode)
                {
                    case GhostDisplayMode.Proximity:
                        ghostButtonText.text = "GHOSTS: PROXIMITY";
                        break;
                    case GhostDisplayMode.AlwaysOn:
                        ghostButtonText.text = "GHOSTS: ALWAYS ON";
                        break;
                    case GhostDisplayMode.Disabled:
                        ghostButtonText.text = "GHOSTS: OFF";
                        break;
                }
            }

            if (explodedButtonText != null)
            {
                var exploded = targetWeapon.GetComponent<WeaponExplodedView>();
                bool isExploded = exploded != null && exploded.IsExploded;
                explodedButtonText.text = isExploded ? "EXPLODED: ON" : "EXPLODED VIEW";
            }

            if (tutorialButtonText != null)
            {
                bool active = tutorialController != null && tutorialController.IsActive;
                tutorialButtonText.text = active ? "TUTORIAL: ON" : "GUIDED TUTORIAL";
            }

            if (challengeButtonText != null)
            {
                bool running = challengeController != null && challengeController.IsRunning;
                challengeButtonText.text = running ? "STOP CHALLENGE" : "CHALLENGE MODE";
            }

            if (comfortButtonText != null)
            {
                bool open = comfortPanel != null && comfortPanel.activeSelf;
                comfortButtonText.text = open ? "CLOSE COMFORT" : "COMFORT / AUDIO";
            }

            if (xrayButtonText != null)
            {
                var xray = targetWeapon.GetComponent<WeaponXRayController>();
                bool active = xray != null && xray.IsXRayActive;
                xrayButtonText.text = active ? "X-RAY: ON" : "X-RAY: OFF";
            }

            if (slowMoButtonText != null)
            {
                var xray = targetWeapon.GetComponent<WeaponXRayController>();
                bool slow = xray != null && xray.IsSlowMotionActive;
                slowMoButtonText.text = slow ? "SLOW-MO: 0.25x" : "SLOW-MO: 1x";
            }

            if (mrModeButtonText != null)
            {
                bool mr = mrModeController != null && mrModeController.IsMREnabled;
                mrModeButtonText.text = mr ? "MR: ON" : "MR: OFF";
            }

            if (_ejectMagButton != null)
            {
                _ejectMagButton.interactable = targetWeapon.magazineSocket != null;
            }
        }

        private float GetAttachedWeaponMass()
        {
            if (targetWeapon == null) return 0f;
            float totalMass = 0f;
            for (int i = 0; i < targetWeapon.attachedParts.Count; i++)
            {
                var part = targetWeapon.attachedParts[i];
                if (part == null) continue;
                totalMass += (part.data != null) ? part.data.weight : 1f;
            }
            return totalMass;
        }

        private void UpdateTelemetryDisplay()
        {
            if (telemetryTitleText == null) return;

            if (!string.IsNullOrEmpty(_blockedAlertText))
            {
                telemetryTitleText.text = "ASSEMBLY ORDER LOCKED";
                if (telemetryTypeBadgeText != null) telemetryTypeBadgeText.text = "[ REALISTIC MODE ]";
                if (telemetryWeightText != null)
                    telemetryWeightText.text = targetWeapon != null ? $"Total: <b>{GetAttachedWeaponMass():F2} kg</b>" : "Mass: --";
                if (telemetryStatusText != null) telemetryStatusText.text = "Status: <color=#FF5A52>Blocked Prerequisite</color>";
                if (telemetryDescriptionText != null) telemetryDescriptionText.text = _blockedAlertText;
                return;
            }

            if (_currentlyInspectedPart == null)
            {
                if (challengeController != null && (challengeController.IsRunning || challengeController.Phase == ChallengePhase.Complete))
                {
                    bool isComplete = challengeController.Phase == ChallengePhase.Complete;
                    telemetryTitleText.text = isComplete ? "CHALLENGE COMPLETE" : "TIMED ARMORER CHALLENGE";
                    if (telemetryTypeBadgeText != null)
                        telemetryTypeBadgeText.text = $"[ {challengeController.Phase.ToString().ToUpper()} ]";
                    if (telemetryWeightText != null)
                        telemetryWeightText.text = $"Rank: <b>{challengeController.CurrentRank}</b>  |  Mistakes: <b>{challengeController.Mistakes}</b>";
                    if (telemetryStatusText != null)
                    {
                        string timeStr = ArmorerChallengeController.FormatTime(challengeController.ElapsedSeconds);
                        string bestStr = challengeController.HasBestRecord ? ArmorerChallengeController.FormatTime(challengeController.BestTimeSeconds) : "--:--.--";
                        telemetryStatusText.text = $"Time: <color=#00E5FF><b>{timeStr}</b></color>  (Best: {bestStr})";
                    }
                    if (telemetryDescriptionText != null)
                    {
                        if (isComplete)
                        {
                            string bestTag = challengeController.LastRunWasNewBest ? "<color=#20D98C>NEW PERSONAL BEST!</color>\n" : string.Empty;
                            telemetryDescriptionText.text = $"{bestTag}Completed in {ArmorerChallengeController.FormatTime(challengeController.ElapsedSeconds)} (Par: {ArmorerChallengeController.FormatTime(challengeController.ParTimeSeconds)}) with {challengeController.Mistakes} mistake(s).";
                        }
                        else if (challengeController.Phase == ChallengePhase.Disassemble)
                        {
                            telemetryDescriptionText.text = "Strip all components off the weapon frame as fast as possible to enter the reassembly phase.";
                        }
                        else
                        {
                            telemetryDescriptionText.text = "Reassemble every component in valid Realistic Armorer order. Out-of-order attempts count as mistakes.";
                        }
                    }
                    return;
                }

                if (tutorialController != null && (tutorialController.IsActive || tutorialController.CurrentPhase == TutorialPhase.Complete))
                {
                    telemetryTitleText.text = tutorialController.CurrentPhase == TutorialPhase.Complete ? "TRAINING COMPLETE" : "GUIDED ARMORER TUTORIAL";
                    if (telemetryTypeBadgeText != null) telemetryTypeBadgeText.text = $"[ {tutorialController.CurrentPhase.ToString().ToUpper()} ]";
                    if (telemetryWeightText != null)
                        telemetryWeightText.text = targetWeapon != null ? $"Total: <b>{GetAttachedWeaponMass():F2} kg</b>" : "Mass: --";
                    if (telemetryStatusText != null) telemetryStatusText.text = "Mode: <color=#00E5FF>Step-by-Step Guide</color>";
                    if (telemetryDescriptionText != null) telemetryDescriptionText.text = tutorialController.CurrentInstruction;
                    return;
                }

                telemetryTitleText.text = "COMPONENT TELEMETRY";
                if (telemetryTypeBadgeText != null) telemetryTypeBadgeText.text = "[STANDBY]";
                if (telemetryWeightText != null)
                    telemetryWeightText.text = targetWeapon != null ? $"Total: <b>{GetAttachedWeaponMass():F2} kg</b>" : "Mass: --";
                if (telemetryStatusText != null) telemetryStatusText.text = "Status: Idle";
                if (telemetryDescriptionText != null)
                    telemetryDescriptionText.text = "<i>Grab or point at any weapon component to inspect armorer specifications and technical details...</i>";
                return;
            }

            var data = _currentlyInspectedPart.data;
            telemetryTitleText.text = data != null ? data.partName : _currentlyInspectedPart.name;

            if (telemetryTypeBadgeText != null)
            {
                telemetryTypeBadgeText.text = data != null ? $"[ {data.type.ToString().ToUpper()} ]" : "[ COMPONENT ]";
            }

            if (telemetryWeightText != null)
            {
                telemetryWeightText.text = data != null ? $"Mass: <b>{data.weight:F2} kg</b>" : "Mass: 1.00 kg";
            }

            if (telemetryStatusText != null)
            {
                telemetryStatusText.text = _currentlyInspectedIsHeld
                    ? "Status: <color=#00E5FF>Held in VR Hand</color>"
                    : "Status: <color=#FFD166>Pointed / Hovered</color>";
            }

            if (telemetryDescriptionText != null)
            {
                string desc = (data != null && !string.IsNullOrEmpty(data.description))
                    ? data.description
                    : GetDefaultPartDescription(telemetryTitleText.text);
                telemetryDescriptionText.text = desc;
            }
        }

        private string GetDefaultPartDescription(string partName)
        {
            if (partName.Contains("Receiver_Down")) return "Precision lower receiver chassis with fire control group and magazine well.";
            if (partName.Contains("Receiver_Up")) return "Upper receiver frame with flattop Picatinny optic rail.";
            if (partName.Contains("Receiver")) return "Main modular receiver frame housing internal firing mechanisms.";
            if (partName.Contains("Barrel")) return "Cold hammer-forged rifled barrel for ballistic velocity and stabilization.";
            if (partName.Contains("Bolt") || partName.Contains("Slide")) return "Smooth-cycling bolt assembly with breach lock and extractor.";
            if (partName.Contains("Mag")) return "Detachable box magazine with high-tension feed spring.";
            if (partName.Contains("Stock")) return "Ergonomic adjustable buttstock for shoulder stabilization and recoil control.";
            if (partName.Contains("Sight") || partName.Contains("Optic")) return "High-visibility iron sight targeting aperture.";
            if (partName.Contains("Grip") || partName.Contains("Guard")) return "Textured forward handguard offering two-handed grip stabilization.";
            if (partName.Contains("Muzzle") || partName.Contains("Brake")) return "Tactical muzzle brake reducing muzzle climb and recoil impulse.";
            if (partName.Contains("Trigger")) return "Match-grade crisp trigger assembly with safety catch.";
            return "Modular MIL-STD component designed for rapid armorer disassembly.";
        }

        private string GetFormattedWeaponName(string rawName)
        {
            if (weaponCatalog != null)
            {
                var entry = weaponCatalog.FindByPrefabName(rawName);
                if (entry != null && !string.IsNullOrEmpty(entry.displayName))
                    return entry.displayName;
            }

            if (rawName.Contains("AR_B")) return "AR-15 CQB CARBINE (AR_B)";
            if (rawName.Contains("AR_C")) return "AR-15 MODULAR RIFLE (AR_C)";
            if (rawName.Contains("Pistol_G")) return "TACTICAL 9MM PISTOL (Pistol_G)";
            if (rawName.Contains("Pistol_K")) return "COMPACT COMBAT PISTOL (Pistol_K)";
            if (rawName.Contains("Recon_P")) return "RECON-P PRECISION SNIPER";
            if (rawName.Contains("ShotGun_C")) return "COMBAT PUMP SHOTGUN (ShotGun_C)";
            if (rawName.Contains("ShotGun_E")) return "ENFORCER TACTICAL SHOTGUN (ShotGun_E)";
            if (rawName.Contains("SMG_F")) return "SUBMACHINE GUN MK-F (SMG_F)";
            if (rawName.Contains("SMG_N")) return "COMPACT PDW SUBMACHINE (SMG_N)";
            return rawName;
        }

        private string GetWeaponCategory(string rawName)
        {
            if (weaponCatalog != null)
            {
                var entry = weaponCatalog.FindByPrefabName(rawName);
                if (entry != null && !string.IsNullOrEmpty(entry.categoryLine))
                    return entry.categoryLine;
            }

            if (rawName.Contains("AR_")) return "ASSAULT RIFLE  |  5.56x45mm NATO  |  SEMI / AUTO";
            if (rawName.Contains("Pistol_")) return "SIDEARM HANDGUN  |  9x19mm PARABELLUM  |  SEMI";
            if (rawName.Contains("Recon_")) return "SNIPER PLATFORM  |  7.62x51mm NATO  |  BOLT ACTION";
            if (rawName.Contains("ShotGun_")) return "SHOTGUN PLATFORM  |  12 GAUGE BUCKSHOT  |  PUMP ACTION";
            if (rawName.Contains("SMG_")) return "SUBMACHINE GUN  |  9x19mm  |  HIGH CYCLIC RATE";
            return "MODULAR FIREARM PLATFORM";
        }

        // ==============================================================
        // WEAPON SELECTION & SPAWNING
        // ==============================================================

        public void SelectWeapon(int index)
        {
            if (availableWeaponPrefabs == null || index < 0 || index >= availableWeaponPrefabs.Count) return;

            currentWeaponIndex = index;
            GameObject prefab = availableWeaponPrefabs[index];
            if (prefab == null) return;

            UnregisterWeaponEvents();
            _currentlyInspectedPart = null;
            _blockedAlertText = null;

            // Destroy current weapon on table safely
            if (targetWeapon != null)
            {
                var exploded = targetWeapon.GetComponent<WeaponExplodedView>();
                if (exploded != null && exploded.IsExploded)
                    exploded.CancelExplodedView(false);

                Destroy(targetWeapon.gameObject);
                targetWeapon = null;
            }

            Vector3 spawnPos = weaponSpawnPosition;
            Vector3 spawnEuler = weaponSpawnEulerAngles;
            if (weaponCatalog != null)
            {
                var entry = weaponCatalog.FindByPrefabName(prefab.name);
                if (entry != null)
                {
                    spawnPos = entry.spawnPosition;
                    spawnEuler = entry.spawnEulerAngles;
                }
            }

            // Spawn new weapon
            GameObject newInstance = Instantiate(prefab, spawnPos, Quaternion.Euler(spawnEuler));
            newInstance.name = prefab.name;

            targetWeapon = newInstance.GetComponent<WeaponBase>();
            if (targetWeapon == null)
                targetWeapon = newInstance.AddComponent<WeaponBase>();

            if (tutorialController != null)
                tutorialController.BindWeapon(targetWeapon);

            if (challengeController != null)
                challengeController.BindWeapon(targetWeapon);

            RegisterWeaponEvents();
            ApplyGhostMode();
            UpdateDisplay();
            UpdateTelemetryDisplay();
            UpdateWeaponTabsVisual();

            StartCoroutine(AssembleOnSpawnRoutine());

            WeaponSoundManager.PlayFromProfile(targetWeapon.audioProfile, WeaponSoundType.Snap, spawnPos, 0.9f);
            Debug.Log($"[WorkbenchHUD] Switched to weapon: {prefab.name}");
        }

        private System.Collections.IEnumerator AssembleOnSpawnRoutine()
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            AssembleAllParts();
        }

        public void SelectWeaponByName(string prefabName)
        {
            for (int i = 0; i < availableWeaponPrefabs.Count; i++)
            {
                if (availableWeaponPrefabs[i] != null && availableWeaponPrefabs[i].name.Equals(prefabName, System.StringComparison.OrdinalIgnoreCase))
                {
                    SelectWeapon(i);
                    return;
                }
            }
        }

        private void UpdateWeaponTabsVisual()
        {
            for (int i = 0; i < weaponTabButtons.Count; i++)
            {
                if (weaponTabButtons[i] == null) continue;

                var img = weaponTabButtons[i].GetComponent<Image>();
                if (img != null)
                {
                    img.color = (i == currentWeaponIndex) ? activeTabColor : inactiveTabColor;
                }
            }
        }

        // ==============================================================
        // BENCH QUICK ACTIONS
        // ==============================================================

        public void FieldStripWeapon()
        {
            if (targetWeapon == null) return;

            var exploded = targetWeapon.GetComponent<WeaponExplodedView>();
            if (exploded != null && exploded.IsExploded)
                exploded.CancelExplodedView(false);

            Transform socketsRoot = targetWeapon.transform.Find("Sockets");
            if (socketsRoot == null) return;

            foreach (var socket in socketsRoot.GetComponentsInChildren<WeaponSocket>())
            {
                if (socket == null || !socket.hasSelection || socket.firstInteractableSelected == null || socket.interactionManager == null)
                    continue;

                var part = socket.firstInteractableSelected;
                socket.interactionManager.SelectExit((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)socket, (UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)part);

                if (partsTray == null && part.transform.TryGetComponent<Rigidbody>(out var rb))
                {
                    rb.isKinematic = false;
                    rb.linearVelocity = (Random.insideUnitSphere + Vector3.up * 0.5f) * 0.3f;
                }
            }

            if (partsTray != null)
                partsTray.AssignAndArrangeParts(targetWeapon);

            targetWeapon.isChambered = false;
            UpdateDisplay();
            WeaponSoundManager.PlayFromProfile(targetWeapon.audioProfile, WeaponSoundType.MagEject, transform.position, 0.8f);
            Debug.Log($"[WorkbenchHUD] Field stripped {targetWeapon.weaponName}");
        }

        public void AssembleAllParts()
        {
            if (targetWeapon == null) return;

            var exploded = targetWeapon.GetComponent<WeaponExplodedView>();
            if (exploded != null && exploded.IsExploded)
                exploded.CancelExplodedView(false);

            if (partsTray != null)
                partsTray.ClearTraySlots(targetWeapon);

            Transform socketsRoot = targetWeapon.transform.Find("Sockets");
            if (socketsRoot == null) return;

            var sockets = socketsRoot.GetComponentsInChildren<WeaponSocket>(true);
            for (int i = 0; i < sockets.Length; i++)
            {
                if (sockets[i] == null) continue;
                sockets[i].ResetRecycleCooldown();
                if (sockets[i].IsInteractionSuspended)
                    sockets[i].SetInteractionSuspended(false);
            }

            // Multi-pass loop satisfies requiredSockets dependencies in RealisticArmorer mode
            int totalAttachedCount = 0;
            bool attachedAny = true;
            int safetyPasses = sockets.Length + 1;
            while (attachedAny && safetyPasses-- > 0)
            {
                attachedAny = false;
                foreach (var socket in sockets)
                {
                    if (socket == null || socket.hasSelection || socket.expectedPart == null) continue;
                    var grab = socket.expectedPart.GrabInteractable;
                    if (grab == null || socket.interactionManager == null) continue;

                    var interactor = (UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)socket;
                    var interactable = (UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)grab;
                    if (!socket.CanSelect(interactable)) continue;

                    socket.interactionManager.SelectEnter(interactor, interactable);
                    if (socket.hasSelection)
                    {
                        attachedAny = true;
                        totalAttachedCount++;
                    }
                }
            }

            UpdateDisplay();
            if (totalAttachedCount > 0)
                WeaponSoundManager.PlayFromProfile(targetWeapon.audioProfile, WeaponSoundType.Snap, transform.position, 1.0f);
            Debug.Log($"[WorkbenchHUD] Assembled {totalAttachedCount} part(s) on {targetWeapon.weaponName}");
        }

        public void EjectMagazine()
        {
            if (targetWeapon != null)
                targetWeapon.EjectMagazine();
        }

        public void CycleBoltAction()
        {
            if (targetWeapon == null) return;

            if (targetWeapon.weaponSlide != null)
            {
                if (targetWeapon.weaponSlide.isLockedBack)
                {
                    targetWeapon.weaponSlide.ReleaseBolt();
                }
                else
                {
                    targetWeapon.weaponSlide.LockBoltOpen();
                }
            }
            else
            {
                targetWeapon.ChamberRound();
            }

            UpdateDisplay();
        }

        public void ToggleAssemblyMode()
        {
            if (targetWeapon == null) return;

            targetWeapon.assemblyMode = (targetWeapon.assemblyMode == AssemblyMode.RealisticArmorer)
                ? AssemblyMode.FreeSandbox
                : AssemblyMode.RealisticArmorer;

            UpdateDisplay();
            WeaponSoundManager.PlayFromProfile(targetWeapon.audioProfile, WeaponSoundType.Snap, transform.position, 0.7f);
            Debug.Log($"[WorkbenchHUD] Switched mode to: {targetWeapon.assemblyMode}");
        }

        public void ToggleExplodedView()
        {
            if (targetWeapon == null) return;

            var exploded = targetWeapon.GetComponent<WeaponExplodedView>();
            if (exploded == null)
                exploded = targetWeapon.gameObject.AddComponent<WeaponExplodedView>();

            exploded.ToggleExploded();
            UpdateDisplay();
        }

        public void ToggleTutorial()
        {
            if (targetWeapon == null) return;

            if (tutorialController == null)
            {
                tutorialController = GetComponent<WeaponTutorialController>();
                if (tutorialController == null)
                    tutorialController = gameObject.AddComponent<WeaponTutorialController>();
                tutorialController.onTutorialUpdated.RemoveListener(OnTutorialUpdated);
                tutorialController.onTutorialUpdated.AddListener(OnTutorialUpdated);
            }

            var exploded = targetWeapon.GetComponent<WeaponExplodedView>();
            if (exploded != null && exploded.IsExploded)
                exploded.CancelExplodedView(false);

            if (challengeController != null && challengeController.IsRunning)
                challengeController.StopChallenge();

            tutorialController.BindWeapon(targetWeapon);
            tutorialController.ToggleTutorial();
            UpdateDisplay();
            UpdateTelemetryDisplay();
        }

        public void ToggleChallenge()
        {
            if (targetWeapon == null) return;

            if (challengeController == null)
            {
                challengeController = GetComponent<ArmorerChallengeController>();
                if (challengeController == null)
                    challengeController = gameObject.AddComponent<ArmorerChallengeController>();
                challengeController.onChallengeUpdated.RemoveListener(OnChallengeUpdated);
                challengeController.onChallengeUpdated.AddListener(OnChallengeUpdated);
                challengeController.onChallengeCompleted.RemoveListener(OnChallengeCompleted);
                challengeController.onChallengeCompleted.AddListener(OnChallengeCompleted);
            }

            var exploded = targetWeapon.GetComponent<WeaponExplodedView>();
            if (exploded != null && exploded.IsExploded)
                exploded.CancelExplodedView(false);

            if (tutorialController != null && tutorialController.IsActive)
                tutorialController.StopTutorial();

            challengeController.BindWeapon(targetWeapon);
            challengeController.ToggleChallenge();
            UpdateDisplay();
            UpdateTelemetryDisplay();
        }

        public void ToggleComfortPanel()
        {
            if (comfortPanel != null)
            {
                comfortPanel.SetActive(!comfortPanel.activeSelf);
                UpdateDisplay();
            }
            WeaponSoundManager.PlayFromProfile(targetWeapon != null ? targetWeapon.audioProfile : null, WeaponSoundType.Snap, transform.position, 0.55f);
        }

        public void AdjustMasterVolume(float delta)
        {
            if (comfortSettings == null) return;
            comfortSettings.SetMasterVolume(comfortSettings.MasterVolume + delta);
        }

        public void AdjustHapticsScale(float delta)
        {
            if (comfortSettings == null) return;
            comfortSettings.SetHapticsScale(comfortSettings.HapticsScale + delta);
        }

        public void ToggleSnapTurn()
        {
            if (comfortSettings == null) return;
            comfortSettings.ToggleSnapTurn();
        }

        public void AdjustHeightOffset(float delta)
        {
            if (comfortSettings == null) return;
            comfortSettings.AdjustHeightOffset(delta);
        }

        public void ResetComfortDefaults()
        {
            if (comfortSettings == null) return;
            comfortSettings.ResetDefaults();
        }

        public void ToggleXRay()
        {
            if (targetWeapon == null) return;

            var xray = targetWeapon.GetComponent<WeaponXRayController>();
            if (xray == null)
                xray = targetWeapon.gameObject.AddComponent<WeaponXRayController>();

            xray.ToggleXRay();
            UpdateDisplay();
        }

        public void ToggleSlowMotion()
        {
            if (targetWeapon == null) return;

            var xray = targetWeapon.GetComponent<WeaponXRayController>();
            if (xray == null)
                xray = targetWeapon.gameObject.AddComponent<WeaponXRayController>();

            xray.ToggleSlowMotion();
            UpdateDisplay();
        }

        public void ToggleMRMode()
        {
            if (mrModeController == null)
            {
                mrModeController = GetComponent<WeaponMRModeController>();
                if (mrModeController == null)
                    mrModeController = gameObject.AddComponent<WeaponMRModeController>();
            }

            mrModeController.ToggleMRMode();
            UpdateDisplay();
        }

        public void CycleGhostMode()
        {
            _currentGhostMode = (GhostDisplayMode)(((int)_currentGhostMode + 1) % 3);
            ApplyGhostMode();
            UpdateDisplay();
            WeaponSoundManager.PlayFromProfile(targetWeapon != null ? targetWeapon.audioProfile : null, WeaponSoundType.Snap, transform.position, 0.7f);
        }

        private void ApplyGhostMode()
        {
            if (targetWeapon == null) return;

            var ghostCtrl = targetWeapon.GetComponentInChildren<WeaponGhostVisualController>(true);
            if (ghostCtrl != null)
            {
                switch (_currentGhostMode)
                {
                    case GhostDisplayMode.Proximity:
                        ghostCtrl.SetGhostMode(true, true, false);
                        break;

                    case GhostDisplayMode.AlwaysOn:
                        ghostCtrl.SetGhostMode(true, false, true);
                        break;

                    case GhostDisplayMode.Disabled:
                        ghostCtrl.SetGhostMode(false, false, false);
                        break;
                }
            }
            else
            {
                Transform ghostRoot = targetWeapon.transform.Find("Ghost Visuals");
                if (ghostRoot != null)
                    ghostRoot.gameObject.SetActive(_currentGhostMode != GhostDisplayMode.Disabled);
            }
        }
    }
}
