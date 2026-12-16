using UnityEngine;

namespace WorldBeneathTheMoss
{
    /// <summary>
    /// Master volume for the whole game (music, SFX, everything goes through the AudioListener).
    /// Saved in PlayerPrefs and applied as soon as the game starts.
    /// </summary>
    public static class GameAudio
    {
        const string VolumeKey = "MasterVolume";

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 1f);
            set
            {
                float v = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, v);
                AudioListener.volume = v;
            }
        }

        public static void Save() => PlayerPrefs.Save();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplySavedVolume() => AudioListener.volume = MasterVolume;
    }
}
