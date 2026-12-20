using UnityEngine;

/// <summary>Panel "Cara Bermain" di menu utama dan menu pause.</summary>
public class HelpPanel : MonoBehaviour
{
    public void Show() { gameObject.SetActive(true); }
    public void Hide() { gameObject.SetActive(false); }
}
