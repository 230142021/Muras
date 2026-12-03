using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Кнопка главного меню в стиле «плашки цвета топлёного молока»: мягко скруглённая, с лёгкой тенью.
/// При наведении плашка чуть выезжает вправо, а под ней прорисовывается тонкая золотая линия
/// с орнаментом «кочкор мүйүз» (рога барана).
/// </summary>
public class MenuPlate : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public RectTransform body;        // двигается целиком: тень + плашка + текст
    public Image plate;
    public Image line;                // орнаментальная линия (Image.Type.Filled)
    public TMP_Text label;            // по-кыргызски
    public TMP_Text sub;              // перевод / подсказка
    public Action onClick;
    public bool interactable = true;

    public static readonly Color Milk = new Color32(245, 239, 230, 240);
    public static readonly Color MilkHover = new Color32(255, 250, 242, 252);
    public static readonly Color Ink = new Color32(44, 34, 30, 255);

    bool hover, down;
    float h, d;
    Vector2 basePos;
    bool baseSet;

    void OnEnable() { hover = down = false; }

    public void OnPointerEnter(PointerEventData e)
    {
        if (!interactable) return;
        hover = true;
        MenuSound.Hover();
    }

    public void OnPointerExit(PointerEventData e) { hover = false; down = false; }
    public void OnPointerDown(PointerEventData e) { if (interactable) down = true; }
    public void OnPointerUp(PointerEventData e) { down = false; }

    public void OnPointerClick(PointerEventData e)
    {
        if (!interactable || e.button != PointerEventData.InputButton.Left) return;
        MenuSound.Click();
        onClick?.Invoke();
    }

    void Update()
    {
        if (body == null) return;
        if (!baseSet) { basePos = body.anchoredPosition; baseSet = true; }
        float dt = Time.unscaledDeltaTime;
        h = Mathf.MoveTowards(h, hover && interactable ? 1f : 0f, dt * 6f);
        d = Mathf.MoveTowards(d, down ? 1f : 0f, dt * 14f);
        float e = h * h * (3f - 2f * h);

        body.anchoredPosition = basePos + new Vector2(14f * e, 0f);
        body.localScale = Vector3.one * (1f - 0.025f * d);
        if (plate != null)
        {
            Color c = Color.Lerp(Milk, MilkHover, e);
            if (!interactable) c.a *= 0.45f;
            plate.color = c;
        }
        if (line != null)
        {
            line.fillAmount = e;
            var lc = line.color; lc.a = e; line.color = lc;
        }
        if (label != null) label.alpha = interactable ? 1f : 0.45f;
        if (sub != null) sub.alpha = (interactable ? 0.72f : 0.35f) + 0.2f * e;
    }
}
