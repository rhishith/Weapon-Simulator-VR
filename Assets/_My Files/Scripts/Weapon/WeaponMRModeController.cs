using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Toggles Mixed Reality (Passthrough) workbench mode for Meta Quest / Android XR OpenXR.
    /// Hides morgue room architecture/props and clears the camera with transparent black
    /// while keeping workbench weapons, tray, attachment rack, and HUD visible.
    /// </summary>
    public class WeaponMRModeController : MonoBehaviour
    {
        [Header("Camera")]
        [Tooltip("Optional override camera. Defaults to Camera.main when unassigned.")]
        public Camera targetCamera;

        [Header("Environment Filtering")]
        [Tooltip("GameObject name prefixes to hide when Mixed Reality mode is enabled.")]
        public string[] hiddenNamePrefixes = new[]
        {
            "wall_",
            "floor_",
            "ceiling_",
            "door_",
            "doubledoor_",
            "corpse_drawer",
            "drain_decal",
            "brain_jar",
            "trash_can"
        };

        [Header("Events")]
        public UnityEvent<bool> onMRModeChanged;

        private bool _isMREnabled;
        private Camera _cachedCamera;
        private CameraClearFlags _originalClearFlags;
        private Color _originalBackgroundColor;
        private bool _hasSavedCameraState;

        private readonly List<SavedObjectState> _savedObjects = new List<SavedObjectState>();

        private struct SavedObjectState
        {
            public GameObject gameObject;
            public bool wasActiveSelf;
        }

        public bool IsMREnabled => _isMREnabled;

        public void ToggleMRMode()
        {
            SetMRMode(!_isMREnabled);
        }

        public void SetMRMode(bool enabled)
        {
            if (_isMREnabled == enabled)
                return;

            if (enabled)
                EnableMRMode();
            else
                DisableMRMode();

            _isMREnabled = enabled;
            onMRModeChanged?.Invoke(_isMREnabled);
        }

        private void OnDisable()
        {
            if (_isMREnabled)
            {
                DisableMRMode();
                _isMREnabled = false;
            }
        }

        private void EnableMRMode()
        {
            _savedObjects.Clear();

            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                GameObject go = allTransforms[i].gameObject;
                if (go == null || !MatchesHiddenPrefix(go.name))
                    continue;

                _savedObjects.Add(new SavedObjectState
                {
                    gameObject = go,
                    wasActiveSelf = go.activeSelf
                });
                go.SetActive(false);
            }

            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam != null)
            {
                _cachedCamera = cam;
                _originalClearFlags = cam.clearFlags;
                _originalBackgroundColor = cam.backgroundColor;
                _hasSavedCameraState = true;

                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }
        }

        private void DisableMRMode()
        {
            for (int i = _savedObjects.Count - 1; i >= 0; i--)
            {
                SavedObjectState state = _savedObjects[i];
                if (state.gameObject != null)
                    state.gameObject.SetActive(state.wasActiveSelf);
            }
            _savedObjects.Clear();

            if (_hasSavedCameraState && _cachedCamera != null)
            {
                _cachedCamera.clearFlags = _originalClearFlags;
                _cachedCamera.backgroundColor = _originalBackgroundColor;
            }
            _hasSavedCameraState = false;
            _cachedCamera = null;
        }

        private bool MatchesHiddenPrefix(string objectName)
        {
            if (string.IsNullOrEmpty(objectName) || hiddenNamePrefixes == null)
                return false;

            for (int i = 0; i < hiddenNamePrefixes.Length; i++)
            {
                string prefix = hiddenNamePrefixes[i];
                if (!string.IsNullOrEmpty(prefix) && objectName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
