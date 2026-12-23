using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace VRWeaponSimulator.UI
{
    /// <summary>
    /// VR comfort and audio settings controller persisted via PlayerPrefs.
    /// Safe to use with or without wired UI widgets or turn providers present.
    /// </summary>
    public class ComfortSettingsPanel : MonoBehaviour
    {
        public const string MasterVolumePrefKey = "VRS_MasterVolume";
        public const string HapticsScalePrefKey = "VRS_HapticsScale";
        public const string SnapTurnPrefKey = "VRS_SnapTurnEnabled";
        public const string HeightOffsetPrefKey = "VRS_HeightOffsetMeters";

        public const float DefaultMasterVolume = 1f;
        public const float DefaultHapticsScale = 1f;
        public const bool DefaultSnapTurnEnabled = true;
        public const float DefaultHeightOffsetMeters = 0f;
        public const float MinHeightOffsetMeters = -0.5f;
        public const float MaxHeightOffsetMeters = 0.5f;

        [Header("XR Rig References (Auto-Resolved if Unassigned)")]
        public XROrigin xrOrigin;
        public SnapTurnProvider snapTurnProvider;
        public ContinuousTurnProvider continuousTurnProvider;

        [Header("Optional UI Bindings")]
        public Slider masterVolumeSlider;
        public Slider hapticsScaleSlider;
        public Toggle snapTurnToggle;
        public Slider heightOffsetSlider;
        public TMP_Text masterVolumeLabel;
        public TMP_Text hapticsScaleLabel;
        public TMP_Text snapTurnLabel;
        public TMP_Text heightOffsetLabel;

        [Header("Events")]
        public UnityEvent<float> onMasterVolumeChanged = new();
        public UnityEvent<float> onHapticsScaleChanged = new();
        public UnityEvent<bool> onSnapTurnChanged = new();
        public UnityEvent<float> onHeightOffsetChanged = new();

        public float MasterVolume { get; private set; } = DefaultMasterVolume;
        public float HapticsScale { get; private set; } = DefaultHapticsScale;
        public bool SnapTurnEnabled { get; private set; } = DefaultSnapTurnEnabled;
        public float HeightOffsetMeters { get; private set; } = DefaultHeightOffsetMeters;

        private float _baseCameraYOffset;
        private bool _capturedBaseHeight;
        private bool _suppressUiCallbacks;

        private void Awake()
        {
            ResolveReferences();
            CaptureBaseHeight();
            BindUiListeners();
            LoadAndApplySettings();
        }

        private void OnDestroy()
        {
            UnbindUiListeners();
        }

        public void SetMasterVolume(float volume)
        {
            MasterVolume = Mathf.Clamp01(volume);
            AudioListener.volume = MasterVolume;
            PlayerPrefs.SetFloat(MasterVolumePrefKey, MasterVolume);
            PlayerPrefs.Save();
            UpdateVolumeUi();
            onMasterVolumeChanged?.Invoke(MasterVolume);
        }

        public void SetHapticsScale(float scale)
        {
            HapticsScale = Mathf.Clamp01(scale);
            PlayerPrefs.SetFloat(HapticsScalePrefKey, HapticsScale);
            PlayerPrefs.Save();
            UpdateHapticsUi();
            onHapticsScaleChanged?.Invoke(HapticsScale);
        }

        public void SetSnapTurnEnabled(bool enabled)
        {
            SnapTurnEnabled = enabled;
            ApplyTurnProviders();
            PlayerPrefs.SetInt(SnapTurnPrefKey, SnapTurnEnabled ? 1 : 0);
            PlayerPrefs.Save();
            UpdateSnapTurnUi();
            onSnapTurnChanged?.Invoke(SnapTurnEnabled);
        }

        public void ToggleSnapTurn()
        {
            SetSnapTurnEnabled(!SnapTurnEnabled);
        }

        public void SetHeightOffset(float offsetMeters)
        {
            HeightOffsetMeters = Mathf.Clamp(offsetMeters, MinHeightOffsetMeters, MaxHeightOffsetMeters);
            ApplyHeightOffset();
            PlayerPrefs.SetFloat(HeightOffsetPrefKey, HeightOffsetMeters);
            PlayerPrefs.Save();
            UpdateHeightUi();
            onHeightOffsetChanged?.Invoke(HeightOffsetMeters);
        }

        public void AdjustHeightOffset(float deltaMeters)
        {
            SetHeightOffset(HeightOffsetMeters + deltaMeters);
        }

        public void ResetDefaults()
        {
            SetMasterVolume(DefaultMasterVolume);
            SetHapticsScale(DefaultHapticsScale);
            SetSnapTurnEnabled(DefaultSnapTurnEnabled);
            SetHeightOffset(DefaultHeightOffsetMeters);
        }

        public void LoadAndApplySettings()
        {
            ResolveReferences();
            CaptureBaseHeight();

            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumePrefKey, DefaultMasterVolume));
            HapticsScale = Mathf.Clamp01(PlayerPrefs.GetFloat(HapticsScalePrefKey, DefaultHapticsScale));
            SnapTurnEnabled = PlayerPrefs.GetInt(SnapTurnPrefKey, DefaultSnapTurnEnabled ? 1 : 0) != 0;
            HeightOffsetMeters = Mathf.Clamp(
                PlayerPrefs.GetFloat(HeightOffsetPrefKey, DefaultHeightOffsetMeters),
                MinHeightOffsetMeters,
                MaxHeightOffsetMeters);

            AudioListener.volume = MasterVolume;
            ApplyTurnProviders();
            ApplyHeightOffset();

            _suppressUiCallbacks = true;
            UpdateVolumeUi();
            UpdateHapticsUi();
            UpdateSnapTurnUi();
            UpdateHeightUi();
            _suppressUiCallbacks = false;

            onMasterVolumeChanged?.Invoke(MasterVolume);
            onHapticsScaleChanged?.Invoke(HapticsScale);
            onSnapTurnChanged?.Invoke(SnapTurnEnabled);
            onHeightOffsetChanged?.Invoke(HeightOffsetMeters);
        }

        private void ResolveReferences()
        {
            if (xrOrigin == null)
                xrOrigin = FindAnyObjectByType<XROrigin>();

            if (snapTurnProvider == null)
                snapTurnProvider = FindAnyObjectByType<SnapTurnProvider>(FindObjectsInactive.Include);

            if (continuousTurnProvider == null)
                continuousTurnProvider = FindAnyObjectByType<ContinuousTurnProvider>(FindObjectsInactive.Include);
        }

        private void CaptureBaseHeight()
        {
            if (_capturedBaseHeight || xrOrigin == null)
                return;

            _baseCameraYOffset = xrOrigin.CameraYOffset;
            _capturedBaseHeight = true;
        }

        private void ApplyTurnProviders()
        {
            if (snapTurnProvider != null)
                snapTurnProvider.enabled = SnapTurnEnabled;

            if (continuousTurnProvider != null)
                continuousTurnProvider.enabled = !SnapTurnEnabled;
        }

        private void ApplyHeightOffset()
        {
            if (xrOrigin == null)
                return;

            CaptureBaseHeight();
            xrOrigin.CameraYOffset = Mathf.Max(0f, _baseCameraYOffset + HeightOffsetMeters);
        }

        private void BindUiListeners()
        {
            if (masterVolumeSlider != null)
                masterVolumeSlider.onValueChanged.AddListener(HandleVolumeSliderChanged);
            if (hapticsScaleSlider != null)
                hapticsScaleSlider.onValueChanged.AddListener(HandleHapticsSliderChanged);
            if (snapTurnToggle != null)
                snapTurnToggle.onValueChanged.AddListener(HandleSnapTurnToggleChanged);
            if (heightOffsetSlider != null)
                heightOffsetSlider.onValueChanged.AddListener(HandleHeightSliderChanged);
        }

        private void UnbindUiListeners()
        {
            if (masterVolumeSlider != null)
                masterVolumeSlider.onValueChanged.RemoveListener(HandleVolumeSliderChanged);
            if (hapticsScaleSlider != null)
                hapticsScaleSlider.onValueChanged.RemoveListener(HandleHapticsSliderChanged);
            if (snapTurnToggle != null)
                snapTurnToggle.onValueChanged.RemoveListener(HandleSnapTurnToggleChanged);
            if (heightOffsetSlider != null)
                heightOffsetSlider.onValueChanged.RemoveListener(HandleHeightSliderChanged);
        }

        private void HandleVolumeSliderChanged(float value)
        {
            if (!_suppressUiCallbacks)
                SetMasterVolume(value);
        }

        private void HandleHapticsSliderChanged(float value)
        {
            if (!_suppressUiCallbacks)
                SetHapticsScale(value);
        }

        private void HandleSnapTurnToggleChanged(bool value)
        {
            if (!_suppressUiCallbacks)
                SetSnapTurnEnabled(value);
        }

        private void HandleHeightSliderChanged(float value)
        {
            if (!_suppressUiCallbacks)
                SetHeightOffset(value);
        }

        private void UpdateVolumeUi()
        {
            if (masterVolumeSlider != null)
                masterVolumeSlider.SetValueWithoutNotify(MasterVolume);
            if (masterVolumeLabel != null)
                masterVolumeLabel.text = $"{Mathf.RoundToInt(MasterVolume * 100f)}%";
        }

        private void UpdateHapticsUi()
        {
            if (hapticsScaleSlider != null)
                hapticsScaleSlider.SetValueWithoutNotify(HapticsScale);
            if (hapticsScaleLabel != null)
                hapticsScaleLabel.text = $"{Mathf.RoundToInt(HapticsScale * 100f)}%";
        }

        private void UpdateSnapTurnUi()
        {
            if (snapTurnToggle != null)
                snapTurnToggle.SetIsOnWithoutNotify(SnapTurnEnabled);
            if (snapTurnLabel != null)
                snapTurnLabel.text = SnapTurnEnabled ? "SNAP TURN" : "SMOOTH TURN";
        }

        private void UpdateHeightUi()
        {
            if (heightOffsetSlider != null)
                heightOffsetSlider.SetValueWithoutNotify(HeightOffsetMeters);
            if (heightOffsetLabel != null)
                heightOffsetLabel.text = $"{HeightOffsetMeters:+0.00;-0.00;0.00} m";
        }
    }
}
