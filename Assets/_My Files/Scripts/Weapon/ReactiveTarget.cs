using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Steel target plate that reacts to raycast hits with a knockback tilt animation,
    /// brief hit-flash color via MaterialPropertyBlock, metallic ping audio, and auto-reset.
    /// </summary>
    public class ReactiveTarget : MonoBehaviour
    {
        [Header("Target Visuals")]
        [Tooltip("Optional pivot transform tilted on hit. Defaults to this transform.")]
        public Transform tiltPivot;

        [Tooltip("Optional renderers flashed on hit. Auto-collected from children if empty.")]
        public Renderer[] targetRenderers;

        public Color hitFlashColor = new Color(1f, 0.85f, 0.25f, 1f);
        public float flashDuration = 0.16f;

        [Header("Knockback & Reset")]
        [Tooltip("Local X-axis tilt angle (degrees) when struck.")]
        public float knockbackAngleDeg = 72f;
        public float knockbackDuration = 0.12f;
        public float resetDelay = 2.0f;
        public float resetDuration = 0.35f;

        [Header("Audio (Optional)")]
        public AudioClip hitPingClip;
        [Range(0f, 1f)] public float hitVolume = 0.85f;

        [Header("Events")]
        public UnityEvent onTargetHit;

        private int _hitCount;
        private Quaternion _restLocalRotation = Quaternion.identity;
        private Coroutine _reactionRoutine;
        private MaterialPropertyBlock _mpb;
        private bool _isKnockedBack;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static AudioClip _proceduralPingClip;

        public int HitCount => _hitCount;
        public bool IsKnockedBack => _isKnockedBack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _proceduralPingClip = null;
        }

        private void Awake()
        {
            if (tiltPivot == null)
                tiltPivot = transform;

            _restLocalRotation = tiltPivot.localRotation;

            if (targetRenderers == null || targetRenderers.Length == 0)
                targetRenderers = GetComponentsInChildren<Renderer>(true);

            _mpb = new MaterialPropertyBlock();
        }

        private void OnDisable()
        {
            if (_reactionRoutine != null)
            {
                StopCoroutine(_reactionRoutine);
                _reactionRoutine = null;
            }

            if (tiltPivot != null)
                tiltPivot.localRotation = _restLocalRotation;

            ClearFlashColor();
            _isKnockedBack = false;
        }

        /// <summary>
        /// Registers a ballistic hit against this target plate.
        /// </summary>
        public void RegisterHit(Vector3 hitPoint, Vector3 hitNormal)
        {
            _hitCount++;

            AudioClip clip = hitPingClip != null ? hitPingClip : GetOrCreatePingClip();
            WeaponSoundManager.PlayAtPoint(clip, hitPoint, hitVolume, Random.Range(0.95f, 1.07f));

            onTargetHit?.Invoke();

            if (!isActiveAndEnabled) return;

            if (_reactionRoutine != null)
                StopCoroutine(_reactionRoutine);

            _reactionRoutine = StartCoroutine(HitReactionRoutine());
        }

        /// <summary>
        /// Resets the accumulated hit counter back to zero.
        /// </summary>
        public void ResetHits()
        {
            _hitCount = 0;
        }

        private IEnumerator HitReactionRoutine()
        {
            _isKnockedBack = true;
            ApplyFlashColor(hitFlashColor);

            Quaternion knockedRotation = _restLocalRotation * Quaternion.Euler(knockbackAngleDeg, 0f, 0f);
            Quaternion startRotation = tiltPivot.localRotation;

            float elapsed = 0f;
            float kd = Mathf.Max(0.02f, knockbackDuration);
            float fd = Mathf.Max(0.01f, flashDuration);
            bool flashCleared = false;

            while (elapsed < kd)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / kd);
                float eased = 1f - (1f - t) * (1f - t);
                tiltPivot.localRotation = Quaternion.SlerpUnclamped(startRotation, knockedRotation, eased);

                if (!flashCleared && elapsed >= fd)
                {
                    ClearFlashColor();
                    flashCleared = true;
                }

                yield return null;
            }

            tiltPivot.localRotation = knockedRotation;

            if (!flashCleared)
            {
                float remainingFlash = fd - elapsed;
                if (remainingFlash > 0f)
                    yield return new WaitForSeconds(remainingFlash);
                ClearFlashColor();
            }

            float waitTime = Mathf.Max(0f, resetDelay - Mathf.Max(kd, fd));
            if (waitTime > 0f)
                yield return new WaitForSeconds(waitTime);

            elapsed = 0f;
            float rd = Mathf.Max(0.05f, resetDuration);
            while (elapsed < rd)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / rd);
                float eased = t * t * (3f - 2f * t);
                tiltPivot.localRotation = Quaternion.Slerp(knockedRotation, _restLocalRotation, eased);
                yield return null;
            }

            tiltPivot.localRotation = _restLocalRotation;
            _isKnockedBack = false;
            _reactionRoutine = null;
        }

        private void ApplyFlashColor(Color color)
        {
            if (targetRenderers == null) return;
            _mpb ??= new MaterialPropertyBlock();

            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer r = targetRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, color);
                _mpb.SetColor(ColorId, color);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void ClearFlashColor()
        {
            if (targetRenderers == null) return;
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer r = targetRenderers[i];
                if (r == null) continue;
                r.SetPropertyBlock(null);
            }
        }

        private static AudioClip GetOrCreatePingClip()
        {
            if (_proceduralPingClip != null)
                return _proceduralPingClip;

            const int sampleRate = 44100;
            const float duration = 0.28f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 14f);
                float clang = Mathf.Exp(-t * 70f) * (Random.value * 2f - 1f) * 0.4f;
                float overtone1 = Mathf.Sin(2f * Mathf.PI * 1680f * t) * 0.45f;
                float overtone2 = Mathf.Sin(2f * Mathf.PI * 2890f * t) * 0.30f;
                float overtone3 = Mathf.Sin(2f * Mathf.PI * 4120f * t) * 0.18f;
                data[i] = Mathf.Clamp((clang + (overtone1 + overtone2 + overtone3) * env), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("Procedural_SteelTargetPing", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            _proceduralPingClip = clip;
            return clip;
        }
    }
}
