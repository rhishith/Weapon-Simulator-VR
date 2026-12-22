using UnityEngine;

namespace VRWeaponSimulator
{
    public enum WeaponSoundType
    {
        Grab,
        Drop,
        Snap,
        Blocked,
        MagInsert,
        MagEject,
        RackBack,
        RackForward,
        BoltLock,
        BoltRelease,
        StepComplete,
        TutorialComplete
    }

    /// <summary>
    /// Optional clip bank per weapon class for real foley .wav/.ogg assets.
    /// Any empty bank automatically falls back to WeaponSoundManager's procedural audio.
    /// </summary>
    [CreateAssetMenu(fileName = "NewWeaponAudioProfile", menuName = "Weapon Simulator/Audio Profile")]
    public class WeaponAudioProfile : ScriptableObject
    {
        [Header("Pitch / Volume Variation")]
        [Range(0f, 0.25f)] public float pitchVariance = 0.06f;
        [Range(0.1f, 1.5f)] public float masterVolume = 1f;

        [Header("Interaction Clips (Optional)")]
        public AudioClip[] grabClips;
        public AudioClip[] dropClips;
        public AudioClip[] snapClips;
        public AudioClip[] blockedClips;

        [Header("Magazine Clips (Optional)")]
        public AudioClip[] magInsertClips;
        public AudioClip[] magEjectClips;

        [Header("Action / Bolt Clips (Optional)")]
        public AudioClip[] rackBackClips;
        public AudioClip[] rackForwardClips;
        public AudioClip[] boltLockClips;
        public AudioClip[] boltReleaseClips;

        public AudioClip GetRandomClip(WeaponSoundType type)
        {
            AudioClip[] bank = type switch
            {
                WeaponSoundType.Grab => grabClips,
                WeaponSoundType.Drop => dropClips,
                WeaponSoundType.Snap => snapClips,
                WeaponSoundType.Blocked => blockedClips,
                WeaponSoundType.MagInsert => magInsertClips,
                WeaponSoundType.MagEject => magEjectClips,
                WeaponSoundType.RackBack => rackBackClips,
                WeaponSoundType.RackForward => rackForwardClips,
                WeaponSoundType.BoltLock => boltLockClips,
                WeaponSoundType.BoltRelease => boltReleaseClips,
                _ => null
            };

            if (bank == null || bank.Length == 0)
                return null;

            return bank[Random.Range(0, bank.Length)];
        }
    }
}
