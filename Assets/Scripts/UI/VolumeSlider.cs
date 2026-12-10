using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Menghubungkan satu Slider (0..1) ke salah satu volume di GameAudio dan menampilkan persennya.
/// Slider SFX memutar bunyi contoh saat dilepas supaya pemain bisa mendengar hasilnya.
/// </summary>
[RequireComponent(typeof(Slider))]
public class VolumeSlider : MonoBehaviour, IPointerUpHandler
{
    public enum Channel { Master, Music, Sfx }

    public Channel channel;
    public TMP_Text valueText;

    Slider slider;

    void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.onValueChanged.AddListener(OnChanged);
    }

    void OnEnable() => Refresh();

    /// <summary>Samakan slider dengan nilai tersimpan.</summary>
    public void Refresh()
    {
        if (slider == null) slider = GetComponent<Slider>();
        slider.SetValueWithoutNotify(Get());
        UpdateLabel(slider.value);
    }

    float Get() => channel switch
    {
        Channel.Master => GameAudio.Master,
        Channel.Music => GameAudio.Music,
        _ => GameAudio.Sfx,
    };

    void OnChanged(float v)
    {
        switch (channel)
        {
            case Channel.Master: GameAudio.Master = v; break;
            case Channel.Music: GameAudio.Music = v; break;
            default: GameAudio.Sfx = v; break;
        }
        UpdateLabel(v);
    }

    void UpdateLabel(float v)
    {
        if (valueText != null) valueText.text = Mathf.RoundToInt(v * 100f) + "%";
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (channel != Channel.Music) AudioManager.Click();
    }
}
