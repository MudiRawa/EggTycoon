using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pengaturan volume: pasang di Slider (0..1) atau Toggle (mute).
/// Nilai tersimpan otomatis (PlayerPrefs) lewat AudioManager.
/// </summary>
public class AudioVolumeSlider : MonoBehaviour
{
    public enum Channel { Master, Music, Sfx, Mute }

    [SerializeField] private Channel channel = Channel.Master;
    [SerializeField] private Slider slider;
    [Tooltip("Hanya untuk Channel = Mute. Toggle aktif = suara mati.")]
    [SerializeField] private Toggle toggle;

    private void Awake()
    {
        if (slider == null) slider = GetComponent<Slider>();
        if (toggle == null) toggle = GetComponent<Toggle>();
    }

    private void OnEnable()
    {
        if (channel == Channel.Mute)
        {
            if (toggle == null) return;
            toggle.SetIsOnWithoutNotify(AudioManager.Muted);
            toggle.onValueChanged.AddListener(OnToggle);
            return;
        }

        if (slider == null) return;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(Read());
        slider.onValueChanged.AddListener(OnSlider);
    }

    private void OnDisable()
    {
        if (slider != null) slider.onValueChanged.RemoveListener(OnSlider);
        if (toggle != null) toggle.onValueChanged.RemoveListener(OnToggle);
    }

    private float Read()
    {
        return channel switch
        {
            Channel.Music => AudioManager.MusicVolume,
            Channel.Sfx => AudioManager.SfxVolume,
            _ => AudioManager.MasterVolume,
        };
    }

    private void OnSlider(float value)
    {
        switch (channel)
        {
            case Channel.Music: AudioManager.MusicVolume = value; break;
            case Channel.Sfx: AudioManager.SfxVolume = value; break;
            default: AudioManager.MasterVolume = value; break;
        }
    }

    private void OnToggle(bool muted)
    {
        AudioManager.Muted = muted;
    }
}
