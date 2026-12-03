using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Общие детали нового интерфейса MURAS (главное меню, пауза, дневник, базар):
/// плашки цвета топлёного молока, бумажные кнопки, шрифты темы (Bitter / Fira Sans) с ожиданием загрузки.
/// </summary>
public static class MurasKit
{
    public static readonly Color Ink = new Color32(44, 34, 30, 255);
    public static readonly Color Milk = new Color32(245, 239, 230, 255);
    public static readonly Color Paper = new Color32(246, 238, 222, 255);
    public static readonly Color PaperDark = new Color32(232, 219, 194, 255);
    public static readonly Color Terracotta = new Color32(181, 69, 47, 255);
    public static readonly Color Gold = new Color32(201, 161, 74, 255);
    public static readonly Color Green = new Color32(94, 140, 58, 255);
    public static readonly Color Cream = new Color32(250, 244, 232, 255);

    public enum Font { Head, Body, Bold, Logo }

    static Material logoMat;

    /// <summary>Текст TMP; шрифт ставится сразу или, если тема ещё грузит шрифты, чуть позже (FontQueue на канвасе).</summary>
    public static TMP_Text Text(Transform parent, string s, float size, Color color, Font font, TextAlignmentOptions align)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = s; t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.richText = true;
        if (!ApplyFont(t, font))
        {
            var cv = parent.GetComponentInParent<Canvas>();
            MurasFontQueue q = null;
            if (cv != null) { q = cv.rootCanvas.GetComponent<MurasFontQueue>(); if (q == null) q = cv.rootCanvas.gameObject.AddComponent<MurasFontQueue>(); }
            if (q != null) q.Add(t, font);
        }
        return t;
    }

    /// <summary>Шрифт сразу, а если шрифты ещё не загружены — чуть позже через очередь.</summary>
    public static void SetFont(TMP_Text t, Font f)
    {
        if (t == null) return;
        if (ApplyFont(t, f)) return;
        var cv = t.GetComponentInParent<Canvas>();
        if (cv == null) return;
        var root = cv.rootCanvas.gameObject;
        var q = root.GetComponent<MurasFontQueue>();
        if (q == null) q = root.AddComponent<MurasFontQueue>();
        q.Add(t, f);
    }

    public static bool ApplyFont(TMP_Text t, Font font)
    {
        var head = MurasTheme.HeadingFont; var body = MurasTheme.BodyFont;
        if (head == null || body == null) return false;
        switch (font)
        {
            case Font.Head: t.font = head; break;
            case Font.Bold: t.font = MurasTheme.BodyBoldFont ?? body; break;
            case Font.Logo:
                t.font = head;
                if (logoMat == null)
                {
                    logoMat = new Material(head.material) { name = "MURAS Logo (shadow)" };
                    logoMat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                    logoMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.55f));
                    logoMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.4f);
                    logoMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
                    logoMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.6f);
                }
                t.fontSharedMaterial = logoMat;
                break;
            default: t.font = body; break;
        }
        return true;
    }

    public static Image Img(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        return img;
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    public static void Fill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    /// <summary>Плашка меню (как в главном меню): по-кыргызски слева, перевод справа, линия-орнамент при наведении.</summary>
    public static MenuPlate Plate(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string kg, string sub, Action click)
    {
        var box = Rect("Plate_" + kg, parent);
        Place(box, anchor, pos, size, new Vector2(0, 1));
        var body = Rect("Body", box); Fill(body);

        var line = Img("Line", body, MurasTheme.S("hover_line"), new Color(Gold.r, Gold.g, Gold.b, 0f));
        line.type = Image.Type.Filled; line.fillMethod = Image.FillMethod.Horizontal; line.fillAmount = 0f;
        Place(line.rectTransform, new Vector2(0, 0), new Vector2(-46, -22), new Vector2(600, 32), new Vector2(0, 0));

        var shadow = Img("Shadow", body, MurasTheme.S("shadow"), new Color(0, 0, 0, 0.32f));
        shadow.type = Image.Type.Sliced; Fill(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(-26, -32); shadow.rectTransform.offsetMax = new Vector2(26, 20);

        var plate = Img("Plate", body, MurasTheme.S("plate"), MenuPlate.Milk);
        plate.type = Image.Type.Sliced; plate.raycastTarget = true; Fill(plate.rectTransform);

        var label = Text(plate.transform, kg, 27, Ink, Font.Head, TextAlignmentOptions.MidlineLeft);
        Fill(label.rectTransform); label.rectTransform.offsetMin = new Vector2(30, 0); label.rectTransform.offsetMax = new Vector2(-20, 0);
        var s = Text(plate.transform, sub, 18, Ink, Font.Body, TextAlignmentOptions.MidlineRight);
        Fill(s.rectTransform); s.rectTransform.offsetMin = new Vector2(30, 0); s.rectTransform.offsetMax = new Vector2(-28, 0);
        s.enableAutoSizing = true; s.fontSizeMin = 13f; s.fontSizeMax = 18f;

        var mp = plate.gameObject.AddComponent<MenuPlate>();
        mp.body = body; mp.plate = plate; mp.line = line; mp.label = label; mp.sub = s; mp.onClick = click;
        return mp;
    }

    /// <summary>Бумажная кнопка (цветная скруглённая плашка).</summary>
    public static Button PaperButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, string label, Color bg, Color fg, Action click)
    {
        var img = Img("Btn", parent, MurasTheme.S("plate"), bg);
        img.type = Image.Type.Sliced; img.raycastTarget = true;
        Place(img.rectTransform, anchor, pos, size, pivot);
        var b = img.gameObject.AddComponent<Button>();
        var cols = b.colors; cols.highlightedColor = new Color(1.08f, 1.06f, 1.03f); cols.pressedColor = new Color(0.9f, 0.88f, 0.85f); cols.disabledColor = new Color(1, 1, 1, 0.55f); b.colors = cols;
        b.onClick.AddListener(() => { MenuSound.Click(); click?.Invoke(); });
        var t = Text(img.transform, label, 22, fg, Font.Bold, TextAlignmentOptions.Center); Fill(t.rectTransform);
        t.enableAutoSizing = true; t.fontSizeMin = 13; t.fontSizeMax = 22;
        return b;
    }
}

    /// <summary>Ставит шрифты темы текстам, созданным до того, как шрифты загрузились.</summary>
public class MurasFontQueue : MonoBehaviour
{
    readonly List<(TMP_Text t, MurasKit.Font f)> list = new List<(TMP_Text, MurasKit.Font)>();
    public void Add(TMP_Text t, MurasKit.Font f) { list.Add((t, f)); enabled = true; }
    void Update()
    {
        if (list.Count == 0) { enabled = false; return; }
        if (MurasTheme.HeadingFont == null) return;
        foreach (var (t, f) in list) if (t != null) MurasKit.ApplyFont(t, f);
        list.Clear();
    }
}

