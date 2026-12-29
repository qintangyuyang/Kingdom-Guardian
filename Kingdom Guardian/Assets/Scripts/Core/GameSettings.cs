using UnityEngine;

namespace KingdomGuardian.Core
{
    /// <summary>跨局保留的本机偏好。音量以整数百分比保存，供后续音频系统读取。</summary>
    public readonly struct GameSettings
    {
        private const string MusicKey = "KingdomGuardian.MusicVolume";
        private const string SoundKey = "KingdomGuardian.SoundVolume";
        private const string FlashKey = "KingdomGuardian.HitFlash";
        private const string NumbersKey = "KingdomGuardian.DamageNumbers";

        public static readonly GameSettings Defaults = new GameSettings(70, 85, true, false);
        public static GameSettings Current { get; private set; } = Defaults;

        public int MusicVolume { get; }
        public int SoundVolume { get; }
        public bool HitFlash { get; }
        public bool DamageNumbers { get; }

        public GameSettings(int musicVolume, int soundVolume, bool hitFlash, bool damageNumbers)
        {
            MusicVolume = Mathf.Clamp(musicVolume, 0, 100);
            SoundVolume = Mathf.Clamp(soundVolume, 0, 100);
            HitFlash = hitFlash;
            DamageNumbers = damageNumbers;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            Current = new GameSettings(
                PlayerPrefs.GetInt(MusicKey, Defaults.MusicVolume),
                PlayerPrefs.GetInt(SoundKey, Defaults.SoundVolume),
                PlayerPrefs.GetInt(FlashKey, Defaults.HitFlash ? 1 : 0) != 0,
                PlayerPrefs.GetInt(NumbersKey, Defaults.DamageNumbers ? 1 : 0) != 0);
        }

        public void Save()
        {
            PlayerPrefs.SetInt(MusicKey, MusicVolume);
            PlayerPrefs.SetInt(SoundKey, SoundVolume);
            PlayerPrefs.SetInt(FlashKey, HitFlash ? 1 : 0);
            PlayerPrefs.SetInt(NumbersKey, DamageNumbers ? 1 : 0);
            PlayerPrefs.Save();
            Current = this;
        }
    }
}
