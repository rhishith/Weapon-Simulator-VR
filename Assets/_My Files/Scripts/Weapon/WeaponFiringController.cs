using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.XR.InputDevice;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Adds VR/editor dry-fire and live-fire ballistic simulation to any assembled,
    /// chambered WeaponBase with pooled tracers, muzzle flash light, procedural gunshot
    /// synthesis, controller haptics, and ReactiveTarget hit detection.
    /// </summary>
    [RequireComponent(typeof(WeaponBase))]
    public class WeaponFiringController : MonoBehaviour
    {
        [Header("Firing Settings")]
        public bool isFiringEnabled = true;
        public bool autoSizeByWeaponType = true;
        public int maxMagazineCapacity = 30;
        public int currentAmmo = 30;
        public float fireRateCooldown = 0.14f;
        public float rangeMeters = 35f;
        public float recoilAngleDeg = 3.5f;

        [Header("Haptics & Audio")]
        [Range(0f, 1f)] public float recoilHapticAmplitude = 0.9f;
        public float recoilHapticDuration = 0.08f;
        public AudioClip gunshotClip;
        [Range(0f, 1f)] public float gunshotVolume = 0.92f;
        [Range(0f, 1f)] public float dryFireVolume = 0.55f;

        [Header("Visuals (Optional Auto-Created)")]
        public Transform muzzlePoint;
        public Light muzzleFlashLight;
        public float muzzleFlashIntensity = 4.5f;
        public float muzzleFlashDuration = 0.045f;
        public Color tracerColor = new Color(1f, 0.88f, 0.45f, 1f);
        public float tracerDuration = 0.08f;
        public float tracerWidth = 0.008f;

        [Header("Raycast")]
        public LayerMask hitLayers = ~0;

        [Header("Events")]
        public UnityEvent onShotFired;
        public UnityEvent onDryFire;

        private WeaponBase _weaponBase;
        private XRGrabInteractable _grab;
        private float _nextAllowedFireTime;
        private bool _wasLeftTriggerPressed;
        private bool _wasRightTriggerPressed;
        private float _flashRemaining;
        private float _currentRecoilKick;
        private Quaternion _recoilRestLocalRot;
        private bool _hasRecoilBaseline;

        private const int TracerPoolSize = 6;
        private LineRenderer[] _tracerPool;
        private Coroutine[] _tracerRoutines;
        private Material _tracerMaterial;
        private int _tracerIndex;

        private static AudioClip _proceduralGunshotClip;

        public int CurrentAmmo => currentAmmo;
        public int MaxAmmo => maxMagazineCapacity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _proceduralGunshotClip = null;
        }

        private void Awake()
        {
            _weaponBase = GetComponent<WeaponBase>();
            _grab = GetComponent<XRGrabInteractable>();

            if (autoSizeByWeaponType)
                maxMagazineCapacity = ResolveDefaultCapacity();

            currentAmmo = Mathf.Clamp(currentAmmo, 0, maxMagazineCapacity);
            if (currentAmmo == 0)
                currentAmmo = maxMagazineCapacity;

            ResolveOrCreateMuzzle();
            InitializeTracerPool();
        }

        private void OnEnable()
        {
            if (_weaponBase != null)
                _weaponBase.onPartAttached.AddListener(OnPartAttached);
        }

        private void OnDisable()
        {
            if (_weaponBase != null)
                _weaponBase.onPartAttached.RemoveListener(OnPartAttached);

            if (muzzleFlashLight != null)
                muzzleFlashLight.enabled = false;

            _flashRemaining = 0f;
            _wasLeftTriggerPressed = false;
            _wasRightTriggerPressed = false;
        }

        private void OnDestroy()
        {
            if (_tracerMaterial != null)
            {
                Destroy(_tracerMaterial);
                _tracerMaterial = null;
            }
        }

        private void Update()
        {
            UpdateMuzzleFlash();
            UpdateRecoilRecovery();

            if (!isFiringEnabled)
                return;

            if (PollHoldingHandTriggerPressed())
            {
                TryFire();
            }

#if UNITY_EDITOR || DEBUG
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                TryFire();
            }
#endif
        }

        /// <summary>
        /// Attempts to fire a single round. Checks assembly, chambered state, cooldown, and ammo.
        /// </summary>
        public void TryFire()
        {
            if (!isFiringEnabled || _weaponBase == null)
                return;

            if (Time.time < _nextAllowedFireTime)
                return;

            if (!_weaponBase.isFullyAssembled || !_weaponBase.isChambered || currentAmmo <= 0)
            {
                _nextAllowedFireTime = Time.time + Mathf.Max(0.12f, fireRateCooldown);
                PlayDryFire();
                return;
            }

            _nextAllowedFireTime = Time.time + Mathf.Max(0.03f, fireRateCooldown);
            currentAmmo = Mathf.Max(0, currentAmmo - 1);

            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : transform.position;
            Vector3 direction = muzzlePoint != null ? muzzlePoint.forward : transform.forward;
            Vector3 endPoint = origin + direction * rangeMeters;

            RaycastHit? closestHit = FindClosestValidHit(origin, direction, rangeMeters);
            if (closestHit.HasValue)
            {
                RaycastHit hit = closestHit.Value;
                endPoint = hit.point;

                ReactiveTarget target = hit.collider.GetComponentInParent<ReactiveTarget>();
                if (target != null)
                {
                    target.RegisterHit(hit.point, hit.normal);
                }
            }

            SpawnTracer(origin, endPoint);
            TriggerMuzzleFlash();
            TriggerGunshotAudio(origin);
            ApplyRecoilKick();

            if (_grab != null)
                WeaponHaptics.SendImpulseToHolders(_grab, recoilHapticAmplitude, recoilHapticDuration);

            onShotFired?.Invoke();
        }

        /// <summary>
        /// Refills currentAmmo to maxMagazineCapacity.
        /// </summary>
        public void ReloadMagazine()
        {
            currentAmmo = maxMagazineCapacity;
        }

        /// <summary>
        /// Computes the default magazine capacity from the weapon name or GameObject name.
        /// </summary>
        public int ResolveDefaultCapacity()
        {
            string label = _weaponBase != null && !string.IsNullOrEmpty(_weaponBase.weaponName)
                ? _weaponBase.weaponName
                : gameObject.name;

            if (string.IsNullOrEmpty(label))
                return 30;

            string lower = label.ToLowerInvariant();
            if (lower.Contains("pistol")) return 15;
            if (lower.Contains("shotgun")) return 8;
            if (lower.Contains("sniper") || lower.Contains("recon")) return 10;
            if (lower.Contains("smg")) return 30;
            if (lower.Contains("ar")) return 30;
            return 30;
        }

        private void OnPartAttached(WeaponPart part)
        {
            if (part == null) return;

            bool isMag = (part.data != null && part.data.type == PartType.Magazine)
                         || part.name.IndexOf("Mag", System.StringComparison.OrdinalIgnoreCase) >= 0;

            if (isMag)
            {
                ReloadMagazine();
            }
        }

        private bool PollHoldingHandTriggerPressed()
        {
            if (_grab == null || !_grab.isSelected)
            {
                _wasLeftTriggerPressed = false;
                _wasRightTriggerPressed = false;
                return false;
            }

            bool checkLeft = false;
            bool checkRight = false;

            var interactors = _grab.interactorsSelecting;
            for (int i = 0; i < interactors.Count; i++)
            {
                IXRSelectInteractor interactor = interactors[i];
                if (interactor == null || interactor is XRSocketInteractor)
                    continue;

                string interactorName = interactor.transform != null ? interactor.transform.name : string.Empty;
                if (interactorName.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    checkLeft = true;
                else if (interactorName.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    checkRight = true;
                else
                {
                    checkLeft = true;
                    checkRight = true;
                }
            }

            bool firePressed = false;

            if (checkLeft)
            {
                bool pressed = IsXRTriggerPressed(XRNode.LeftHand);
                if (pressed && !_wasLeftTriggerPressed)
                    firePressed = true;
                _wasLeftTriggerPressed = pressed;
            }
            else
            {
                _wasLeftTriggerPressed = false;
            }

            if (checkRight)
            {
                bool pressed = IsXRTriggerPressed(XRNode.RightHand);
                if (pressed && !_wasRightTriggerPressed)
                    firePressed = true;
                _wasRightTriggerPressed = pressed;
            }
            else
            {
                _wasRightTriggerPressed = false;
            }

            return firePressed;
        }

        private static bool IsXRTriggerPressed(XRNode node)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.isValid)
                return false;

            return device.TryGetFeatureValue(CommonUsages.triggerButton, out bool pressed) && pressed;
        }

        private RaycastHit? FindClosestValidHit(Vector3 origin, Vector3 direction, float maxDist)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, direction, maxDist, hitLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return null;

            float bestDist = float.MaxValue;
            RaycastHit bestHit = default;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit h = hits[i];
                if (h.collider == null) continue;
                if (h.collider.transform.IsChildOf(transform)) continue;

                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestHit = h;
                    found = true;
                }
            }

            return found ? bestHit : null;
        }

        private void PlayDryFire()
        {
            Vector3 pos = muzzlePoint != null ? muzzlePoint.position : transform.position;
            WeaponSoundManager.PlayAtPoint(WeaponSoundManager.BlockedClip, pos, dryFireVolume, 1.35f);
            onDryFire?.Invoke();
        }

        private void TriggerGunshotAudio(Vector3 position)
        {
            AudioClip clip = gunshotClip != null ? gunshotClip : GetOrCreateGunshotClip();
            WeaponSoundManager.PlayAtPoint(clip, position, gunshotVolume, Random.Range(0.95f, 1.05f));
        }

        private void TriggerMuzzleFlash()
        {
            if (muzzleFlashLight == null)
                return;

            muzzleFlashLight.intensity = muzzleFlashIntensity;
            muzzleFlashLight.enabled = true;
            _flashRemaining = Mathf.Max(0.01f, muzzleFlashDuration);
        }

        private void UpdateMuzzleFlash()
        {
            if (muzzleFlashLight == null || !muzzleFlashLight.enabled)
                return;

            _flashRemaining -= Time.deltaTime;
            if (_flashRemaining <= 0f)
            {
                muzzleFlashLight.enabled = false;
                _flashRemaining = 0f;
            }
            else
            {
                float ratio = _flashRemaining / Mathf.Max(0.01f, muzzleFlashDuration);
                muzzleFlashLight.intensity = muzzleFlashIntensity * ratio;
            }
        }

        private void ApplyRecoilKick()
        {
            if (_grab != null && _grab.isSelected)
                return;

            if (!_hasRecoilBaseline)
            {
                _recoilRestLocalRot = transform.localRotation;
                _hasRecoilBaseline = true;
            }

            _currentRecoilKick = Mathf.Clamp(_currentRecoilKick + recoilAngleDeg, 0f, recoilAngleDeg * 2.5f);
            transform.localRotation = _recoilRestLocalRot * Quaternion.Euler(-_currentRecoilKick, 0f, 0f);
        }

        private void UpdateRecoilRecovery()
        {
            if (_grab != null && _grab.isSelected)
            {
                _hasRecoilBaseline = false;
                _currentRecoilKick = 0f;
                return;
            }

            if (_currentRecoilKick <= 0.01f)
            {
                if (_hasRecoilBaseline)
                {
                    transform.localRotation = _recoilRestLocalRot;
                    _hasRecoilBaseline = false;
                }
                _currentRecoilKick = 0f;
                return;
            }

            _currentRecoilKick = Mathf.MoveTowards(_currentRecoilKick, 0f, recoilAngleDeg * 14f * Time.deltaTime);
            transform.localRotation = _recoilRestLocalRot * Quaternion.Euler(-_currentRecoilKick, 0f, 0f);
        }

        private void ResolveOrCreateMuzzle()
        {
            if (muzzlePoint == null)
            {
                Transform existing = transform.Find("MuzzlePoint");
                if (existing != null)
                {
                    muzzlePoint = existing;
                }
                else
                {
                    Vector3 localPos = EstimateLocalMuzzlePosition();
                    GameObject muzzleGo = new GameObject("MuzzlePoint");
                    muzzleGo.transform.SetParent(transform, false);
                    muzzleGo.transform.localPosition = localPos;
                    muzzleGo.transform.localRotation = Quaternion.identity;
                    muzzlePoint = muzzleGo.transform;
                }
            }

            if (muzzleFlashLight == null && muzzlePoint != null)
            {
                Light existingLight = muzzlePoint.GetComponentInChildren<Light>(true);
                if (existingLight != null)
                {
                    muzzleFlashLight = existingLight;
                }
                else
                {
                    GameObject lightGo = new GameObject("MuzzleFlashLight");
                    lightGo.transform.SetParent(muzzlePoint, false);
                    lightGo.transform.localPosition = Vector3.zero;
                    Light l = lightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.72f, 0.3f);
                    l.intensity = muzzleFlashIntensity;
                    l.range = 4.5f;
                    l.shadows = LightShadows.None;
                    l.enabled = false;
                    muzzleFlashLight = l;
                }
            }
        }

        private Vector3 EstimateLocalMuzzlePosition()
        {
            float maxZ = 0.25f;
            bool foundBarrel = false;
            float avgY = 0.04f;

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("ghost")) continue;

                Bounds b = r.bounds;
                Vector3 localMax = transform.InverseTransformPoint(b.center + transform.forward * b.extents.z);
                if (localMax.z > maxZ)
                {
                    maxZ = localMax.z;
                    avgY = transform.InverseTransformPoint(b.center).y;
                    foundBarrel = true;
                }
            }

            return foundBarrel ? new Vector3(0f, avgY, maxZ + 0.02f) : new Vector3(0f, 0.05f, 0.35f);
        }

        private void InitializeTracerPool()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            _tracerMaterial = new Material(shader);
            if (_tracerMaterial.HasProperty("_BaseColor"))
                _tracerMaterial.SetColor("_BaseColor", tracerColor);
            if (_tracerMaterial.HasProperty("_Color"))
                _tracerMaterial.SetColor("_Color", tracerColor);

            GameObject poolRoot = new GameObject("TracerPool");
            poolRoot.transform.SetParent(transform, false);

            _tracerPool = new LineRenderer[TracerPoolSize];
            _tracerRoutines = new Coroutine[TracerPoolSize];

            for (int i = 0; i < TracerPoolSize; i++)
            {
                GameObject go = new GameObject($"Tracer_{i}");
                go.transform.SetParent(poolRoot.transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                lr.startWidth = tracerWidth;
                lr.endWidth = tracerWidth * 0.35f;
                lr.sharedMaterial = _tracerMaterial;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                _tracerPool[i] = lr;
            }
        }

        private void SpawnTracer(Vector3 start, Vector3 end)
        {
            if (_tracerPool == null || _tracerPool.Length == 0)
                return;

            int idx = _tracerIndex;
            _tracerIndex = (_tracerIndex + 1) % _tracerPool.Length;

            LineRenderer lr = _tracerPool[idx];
            if (lr == null)
                return;

            if (_tracerRoutines[idx] != null)
                StopCoroutine(_tracerRoutines[idx]);

            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = tracerWidth;
            lr.endWidth = tracerWidth * 0.35f;
            lr.enabled = true;

            _tracerRoutines[idx] = StartCoroutine(FadeTracerRoutine(lr, idx));
        }

        private IEnumerator FadeTracerRoutine(LineRenderer lr, int idx)
        {
            float elapsed = 0f;
            float duration = Mathf.Max(0.02f, tracerDuration);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = 1f - Mathf.Clamp01(elapsed / duration);
                lr.startWidth = tracerWidth * t;
                lr.endWidth = tracerWidth * 0.35f * t;
                yield return null;
            }

            lr.enabled = false;
            _tracerRoutines[idx] = null;
        }

        private static AudioClip GetOrCreateGunshotClip()
        {
            if (_proceduralGunshotClip != null)
                return _proceduralGunshotClip;

            const int sampleRate = 44100;
            const float duration = 0.24f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float crackEnv = Mathf.Exp(-t * 58f);
                float bodyEnv = Mathf.Exp(-t * 20f);
                float tailEnv = Mathf.Exp(-t * 11f);

                float noise = Random.value * 2f - 1f;
                float crack = noise * crackEnv * 0.9f;
                float thump = Mathf.Sin(2f * Mathf.PI * (145f * Mathf.Exp(-t * 14f) + 52f) * t) * bodyEnv * 0.85f;
                float tail = noise * tailEnv * 0.22f;

                float sample = (crack + thump + tail) * 0.82f;
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("Procedural_Gunshot", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            _proceduralGunshotClip = clip;
            return clip;
        }
    }
}
