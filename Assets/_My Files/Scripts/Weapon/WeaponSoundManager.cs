using UnityEngine;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Generates and manages procedural mechanical sound effects for weapon interactions.
    /// Used automatically when custom audio clips are not assigned in the Inspector.
    /// </summary>
    public static class WeaponSoundManager
    {
        private static AudioClip _snapClip;
        private static AudioClip _rackBackClip;
        private static AudioClip _rackForwardClip;
        private static AudioClip _magEjectClip;
        private static AudioClip _grabClip;
        private static AudioClip _buttonHoverClip;
        private static AudioClip _buttonClickClip;
        private static AudioClip _blockedClip;

        public static AudioClip SnapClip => _snapClip ??= GenerateSnapSound();
        public static AudioClip RackBackClip => _rackBackClip ??= GenerateRackBackSound();
        public static AudioClip RackForwardClip => _rackForwardClip ??= GenerateRackForwardSound();
        public static AudioClip MagEjectClip => _magEjectClip ??= GenerateMagEjectSound();
        public static AudioClip GrabClip => _grabClip ??= GenerateGrabSound();
        public static AudioClip ButtonHoverClip => _buttonHoverClip ??= GenerateButtonHoverSound();
        public static AudioClip ButtonClickClip => _buttonClickClip ??= GenerateButtonClickSound();
        public static AudioClip BlockedClip => _blockedClip ??= GenerateBlockedSound();

        private const int PoolSize = 8;
        private static GameObject _poolRoot;
        private static AudioSource[] _audioPool;
        private static int _poolIndex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _poolRoot = null;
            _audioPool = null;
            _poolIndex = 0;
        }

        public static void PlayAtPoint(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip == null) return;

            if (!Application.isPlaying)
            {
                AudioSource.PlayClipAtPoint(clip, position, volume);
                return;
            }

            EnsurePool();
            var src = _audioPool[_poolIndex];
            _poolIndex = (_poolIndex + 1) % _audioPool.Length;

            if (src == null) return;
            src.transform.position = position;
            src.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private static void EnsurePool()
        {
            if (_poolRoot != null && _audioPool != null && _audioPool.Length == PoolSize)
                return;

            _poolRoot = new GameObject("[WeaponSoundPool]");
            Object.DontDestroyOnLoad(_poolRoot);
            _audioPool = new AudioSource[PoolSize];

            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject($"PooledAudio_{i}");
                go.transform.SetParent(_poolRoot.transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.minDistance = 0.2f;
                src.maxDistance = 12f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                _audioPool[i] = src;
            }
            _poolIndex = 0;
        }

        private static AudioClip GenerateSnapSound()
        {
            int sampleRate = 44100;
            float duration = 0.08f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 60f);
                float noise = (Random.value * 2f - 1f) * 0.4f;
                float tone1 = Mathf.Sin(2f * Mathf.PI * 1800f * t) * 0.6f;
                float tone2 = Mathf.Sin(2f * Mathf.PI * 850f * t) * 0.4f;
                data[i] = (noise + tone1 + tone2) * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_Snap", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateRackBackSound()
        {
            int sampleRate = 44100;
            float duration = 0.12f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 30f);
                float friction = (Random.value * 2f - 1f) * 0.35f * Mathf.Sin(t * 120f);
                float click = (i > samples * 0.7f) ? Mathf.Sin(2f * Mathf.PI * 2200f * t) * 0.7f : 0f;
                data[i] = (friction + click) * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_RackBack", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateRackForwardSound()
        {
            int sampleRate = 44100;
            float duration = 0.10f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 45f);
                float impact = Mathf.Sin(2f * Mathf.PI * 650f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 1400f * t) * 0.5f;
                float noise = (Random.value * 2f - 1f) * 0.3f;
                data[i] = (impact + noise) * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_RackForward", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateMagEjectSound()
        {
            int sampleRate = 44100;
            float duration = 0.09f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 50f);
                float springPop = Mathf.Sin(2f * Mathf.PI * 420f * t) * 0.8f + Mathf.Sin(2f * Mathf.PI * 1900f * t) * 0.3f;
                data[i] = springPop * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_MagEject", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateGrabSound()
        {
            int sampleRate = 44100;
            float duration = 0.04f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 90f);
                float click = (Random.value * 2f - 1f) * 0.4f + Mathf.Sin(2f * Mathf.PI * 1200f * t) * 0.4f;
                data[i] = click * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_Grab", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateButtonHoverSound()
        {
            int sampleRate = 44100;
            float duration = 0.035f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 120f);
                float tone = Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.35f;
                data[i] = tone * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_UIHover", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateButtonClickSound()
        {
            int sampleRate = 44100;
            float duration = 0.05f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 90f);
                float click1 = Mathf.Sin(2f * Mathf.PI * 1850f * t) * 0.5f;
                float click2 = Mathf.Sin(2f * Mathf.PI * 720f * t) * 0.5f;
                float noise = (Random.value * 2f - 1f) * 0.2f;
                data[i] = (click1 + click2 + noise) * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_UIClick", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateBlockedSound()
        {
            int sampleRate = 44100;
            float duration = 0.14f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = (t < 0.05f) ? Mathf.Exp(-t * 45f) : (t >= 0.07f ? Mathf.Exp(-(t - 0.07f) * 45f) : 0f);
                float tone = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.35f;
                data[i] = tone * env;
            }

            AudioClip clip = AudioClip.Create("Procedural_Blocked", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
