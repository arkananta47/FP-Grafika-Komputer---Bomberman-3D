using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Status tiap karakter dan sisa waktu selama bermain.</summary>
public class HUD : MonoBehaviour
{
    [System.Serializable]
    public class Slot
    {
        public Character character;
        public Image portrait;
        public GameObject deadMark;
        public TMP_Text nameText;
        public TMP_Text bombText;
        public TMP_Text fireText;
        public TMP_Text speedText;
        [HideInInspector] public float baseSpeed;
    }

    public Slot[] slots;
    public TMP_Text timerText;
    public Color timerNormal = Color.white;
    public Color timerWarning = new Color(1f, 0.35f, 0.3f);
    public float speedStep = 0.75f; // sama dengan PowerUp.speedStep

    void Start()
    {
        foreach (var s in slots)
        {
            if (s.character == null) continue;
            s.baseSpeed = s.character.Mover.moveSpeed;
            s.nameText.text = s.character.displayName.ToUpper();
            if (s.character.portrait != null) s.portrait.sprite = s.character.portrait;
        }
        AudioManager.PlayMusic(false);
    }

    void Update()
    {
        foreach (var s in slots)
        {
            if (s.character == null) continue;
            var c = s.character;
            s.bombText.text = c.Placer.maxBombs.ToString();
            s.fireText.text = c.Placer.fireRange.ToString();
            s.speedText.text = Mathf.RoundToInt((c.Mover.moveSpeed - s.baseSpeed) / speedStep).ToString();

            s.portrait.color = c.IsAlive ? Color.white : new Color(0.35f, 0.35f, 0.35f);
            s.deadMark.SetActive(!c.IsAlive);
        }

        var gm = GameManager.Instance;
        if (gm != null && timerText != null)
        {
            int secs = Mathf.CeilToInt(gm.TimeLeft);
            timerText.text = (secs / 60) + ":" + (secs % 60).ToString("00");
            timerText.color = gm.TimeLeft <= 10f ? timerWarning : timerNormal;
        }
    }
}
