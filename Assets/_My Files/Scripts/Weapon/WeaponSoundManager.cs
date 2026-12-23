using UnityEngine;

namespace VRWeaponSimulator
{
    /// <summary>
    /// Generates and manages pooled procedural mechanical sound effects for weapon interactions,
    /// with optional WeaponAudioProfile overrides for real firearm foley assets.
    /// </summary>
    public static class WeaponSoundManager
    {
        private static AudioClip _snapClip;
        private static AudioClip _rackBackClip;
        private static AudioClip _rackForwardClip;
        private static AudioClip _magEjectClip;
        private static AudioClip _grabClip;
        private static AudioClip _dropClip;
        private static AudioClip _buttonHoverClip;
        private static AudioClip _buttonClickClip;
        private static AudioClip _blockedClip;
        private static AudioClip _stepCompleteClip;
        private static AudioClip _tutorialCompleteClip;

        public static AudioClip SnapClip => _snapClip ??= GenerateSnapSound();
        public static AudioClip RackBackClip => _rackBackClip ??= GenerateRackBackSound();
        public static AudioClip RackForwardClip => _rackForwardClip ??= GenerateRackForwardSound();
        public static AudioClip MagEjectClip => _magEjectClip ??= GenerateMagEjectSound();
        public static AudioClip GrabClip => _grabClip ??= GenerateGrabSound();
        public static AudioClip DropClip => _dropClip ??= GenerateDropSound();
        public static AudioClip ButtonHoverClip => _buttonHoverClip ??= GenerateButtonHoverSound();
        public static AudioClip ButtonClickClip => _buttonClickClip ??= GenerateButtonClickSound();
        public static AudioClip BlockedClip => _blockedClip ??= GenerateBlockedSound();
        public static AudioClip StepCompleteClip => _stepCompleteClip ??= GenerateStepCompleteSound();
        public static AudioClip TutorialCompleteClip => _tutorialCompleteClip ??= GenerateTutorialCompleteSound();

        private const int PoolSize = 10;
        private static GameObject _poolRoot;
        private static AudioSource[] _audioPool;
        private static int _poolIndex;

        public static float MasterVolume { get; set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _poolRoot = null;
            _audioPool = null;
            _poolIndex = 0;
            MasterVolume = 1f;
        }

        public static AudioClip GetDefaultClip(WeaponSoundType type)
        {
            return type switch
            {
                WeaponSoundType.Grab => GrabClip,
                WeaponSoundType.Drop => DropClip,
                WeaponSoundType.Snap => SnapClip,
                WeaponSoundType.Blocked => BlockedClip,
                WeaponSoundType.MagInsert => SnapClip,
                WeaponSoundType.MagEject => MagEjectClip,
                WeaponSoundType.RackBack => RackBackClip,
                WeaponSoundType.RackForward => RackForwardClip,
                WeaponSoundType.BoltLock => RackBackClip,
                WeaponSoundType.BoltRelease => RackForwardClip,
                WeaponSoundType.StepComplete => StepCompleteClip,
                WeaponSoundType.TutorialComplete => TutorialCompleteClip,
                _ => SnapClip
            };
        }

        public static void PlayFromProfile(WeaponAudioProfile profile, WeaponSoundType type, Vector3 position, float volume = 1f)
        {
            AudioClip clip = profile != null ? profile.GetRandomClip(type) : null;
            if (clip == null)
                clip = GetDefaultClip(type);

            float vol = profile != null ? volume * profile.masterVolume : volume;
            float pitch = profile != null
                ? 1f + Random.Range(-profile.pitchVariance, profile.pitchVariance)
                : 1f + Random.Range(-0.04f, 0.04f);

            PlayAtPoint(clip, position, vol, pitch);
        }

        public static void PlayAtPoint(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;

            float finalVolume = Mathf.Clamp01(volume * Mathf.Clamp01(MasterVolume));
            if (finalVolume <= 0.0001f) return;

            if (!Application.isPlaying)
            {
                AudioSource.PlayClipAtPoint(clip, position, finalVolume);
                return;
            }

            var src = GetAvailableSource();
            if (src == null) return;
            src.transform.position = position;
            src.pitch = Mathf.Clamp(pitch, 0.5f, 1.8f);
            src.PlayOneShot(clip, finalVolume);
        }

        private static AudioSource GetAvailableSource()
        {
            EnsurePool();

            for (int i = 0; i < _audioPool.Length; i++)
            {
                int idx = (_poolIndex + i) % _audioPool.Length;
                var candidate = _audioPool[idx];
                if (candidate != null && !candidate.isPlaying)
                {
                    _poolIndex = (idx + 1) % _audioPool.Length;
                    return candidate;
                }
            }

            // Fallback to round-robin if every source is actively playing
            var src = _audioPool[_poolIndex];
            _poolIndex = (_poolIndex + 1) % _audioPool.Length;
            return src;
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
                src.minDistance = 0.25f;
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
            float duration = 0.13f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 28f);
                float friction = (Random.value * 2f - 1f) * 0.35f * Mathf.Sin(t * 120f);
                float click = (i > samples * 0.68f) ? Mathf.Sin(2f * Mathf.PI * 2200f * t) * 0.7f : 0f;
                data[i] = (friction + click) * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_RackBack", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateRackForwardSound()
        {
            int sampleRate = 44100;
            float duration = 0.11f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 42f);
                float impact = Mathf.Sin(2f * Mathf.PI * 620f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 1450f * t) * 0.5f;
                float noise = (Random.value * 2f - 1f) * 0.35f;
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

        private static AudioClip GenerateDropSound()
        {
            int sampleRate = 44100;
            float duration = 0.09f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float decay = Mathf.Exp(-t * 48f);
                float clank = Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 1380f * t) * 0.3f;
                float thud = (Random.value * 2f - 1f) * 0.25f;
                data[i] = (clank + thud) * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_Drop", samples, 1, sampleRate, false);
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

        private static AudioClip GenerateStepCompleteSound()
        {
            int sampleRate = 44100;
            float duration = 0.16f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float freq = t < 0.07f ? 660f : 990f;
                float decay = t < 0.07f ? Mathf.Exp(-t * 28f) : Mathf.Exp(-(t - 0.07f) * 26f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.45f * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_StepComplete", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateTutorialCompleteSound()
        {
            int sampleRate = 44100;
            float duration = 0.36f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float freq = t < 0.10f ? 523.25f : (t < 0.20f ? 659.25f : 783.99f);
                float localT = t < 0.10f ? t : (t < 0.20f ? t - 0.10f : t - 0.20f);
                float decay = Mathf.Exp(-localT * 16f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.45f * decay;
            }

            AudioClip clip = AudioClip.Create("Procedural_TutorialComplete", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
