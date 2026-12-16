using UnityEngine;
using UnityEngine.UI;

namespace WorldBeneathTheMoss.UI
{
    /// <summary>Connects a UI Slider (0..1) to the game's master volume.</summary>
    [RequireComponent(typeof(Slider))]
    public class VolumeSlider : MonoBehaviour
    {
        Slider _slider;

        void Awake()
        {
            _slider = GetComponent<Slider>();
            _slider.minValue = 0f;
            _slider.maxValue = 1f;
            _slider.onValueChanged.AddListener(OnChanged);
        }

        // refresh every time the panel opens, the other menu may have changed it
        void OnEnable() => _slider.SetValueWithoutNotify(GameAudio.MasterVolume);

        void OnDisable() => GameAudio.Save();

        void OnDestroy() => _slider.onValueChanged.RemoveListener(OnChanged);

        static void OnChanged(float value) => GameAudio.MasterVolume = value;
    }
}
