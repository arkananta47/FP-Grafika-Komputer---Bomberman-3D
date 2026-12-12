using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Animasi tombol kartun: membesar saat disorot/dipilih (mouse atau keyboard), mengecil saat ditekan,
/// dan bunyi klik saat diklik. Berjalan dengan waktu unscaled (tetap jalan walau game dijeda).
/// </summary>
[RequireComponent(typeof(Button))]
public class UIButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
                             IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    [Tooltip("Objek yang diskalakan. Kosong = tombol ini.")]
    public RectTransform target;
    public float hoverScale = 1.08f;
    public float pressScale = 0.94f;
    [Min(0.01f)] public float speed = 18f;
    [Tooltip("Sudut goyang kecil saat disorot (derajat).")]
    public float hoverTilt = 2f;
    public bool clickSound = true;

    Button btn;
    bool hovered, selected, pressed;
    float wobble;

    void Awake()
    {
        btn = GetComponent<Button>();
        if (target == null) target = (RectTransform)transform;
        if (clickSound) btn.onClick.AddListener(AudioManager.Click);
    }

    void OnDisable()
    {
        hovered = selected = pressed = false;
        if (target != null) { target.localScale = Vector3.one; target.localRotation = Quaternion.identity; }
    }

    public void OnPointerEnter(PointerEventData e) { hovered = true; if (btn == null || btn.interactable) wobble = 1f; }
    public void OnPointerExit(PointerEventData e) => hovered = false;
    public void OnPointerDown(PointerEventData e) => pressed = true;
    public void OnPointerUp(PointerEventData e) => pressed = false;
    public void OnSelect(BaseEventData e) { selected = true; if (btn == null || btn.interactable) wobble = 1f; }
    public void OnDeselect(BaseEventData e) => selected = false;

    void Update()
    {
        bool canInteract = btn == null || btn.interactable;
        float goal = !canInteract ? 1f : pressed ? pressScale : hovered || selected ? hoverScale : 1f;
        float dt = Time.unscaledDeltaTime;
        float s = Mathf.Lerp(target.localScale.x, goal, 1f - Mathf.Exp(-speed * dt));
        target.localScale = new Vector3(s, s, 1f);

        // Goyang singkat yang meredam saat mulai disorot.
        wobble = Mathf.Max(0f, wobble - dt * 3f);
        float angle = hoverTilt * Mathf.Sin(Time.unscaledTime * 30f) * wobble;
        target.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}
