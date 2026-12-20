using UnityEngine;
using UnityEngine.UI;

/// <summary>Memutar suara klik saat tombol ditekan.</summary>
[RequireComponent(typeof(Button))]
public class ButtonClickSound : MonoBehaviour
{
    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() => AudioManager.Play(AudioManager.Sfx.Click));
    }
}
