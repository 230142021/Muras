using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// Единый стиль всплывающих окон MURAS: войлочные панели с золотым орнаментом «кочкор мүйүз» (рога барана),
/// лента-медальон «тумар» на верхней кромке, объёмные кнопки с подсветкой при наведении, мягкая тень,
/// виньетка вместо плоского затемнения и свои шрифты (заголовки — Bitter, текст — Fira Sans; оба OFL).
///
/// Стиль накладывается автоматически: окна MurasUI получают его при создании, а остальные
/// (пауза, базар, мини-игры) — сканер раз в 0.3 с. HUD и диалоги сцены (помечены QuestUIStyle) не трогаются.
/// Спрайты — Resources/MURAS/UI (рисует скрипт gen_ui.py), шрифты — Resources/MURAS/Fonts.
/// </summary>
public static class MurasTheme
{
    public const string UiPath = "MURAS/UI/";
    public static bool Enabled = true;

    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    static TMP_FontAsset heading, body, bodyBold, bodyItalic;
    static Material headingMat;
    static bool fontsTried;

    public static TMP_FontAsset HeadingFont { get { if (Enabled) LoadFonts(); return heading; } }
    public static TMP_FontAsset BodyFont { get { if (Enabled) LoadFonts(); return body; } }
    public static TMP_FontAsset BodyBoldFont { get { if (Enabled) LoadFonts(); return bodyBold; } }

    // окна, где обычные прямоугольники (карточки слов, ячейки, плашки) можно скруглять;
    // в мини-играх (поле ордо, ноты комуза, плитки шырдака) — нельзя, там форма важна
    static readonly string[] CardCanvases = { "Journal", "Inventory", "Quiz", "Tutorial", "Toast", "Account", "Leaderboard", "Pause",
                                              "RaceMenu", "Manas", "YurtDecor", "Shop", "Village" };

    public static Sprite S(string name)
    {
        if (!sprites.TryGetValue(name, out Sprite s)) { s = Resources.Load<Sprite>(UiPath + name); sprites[name] = s; }
        return s;
    }

    public static bool Ready => Enabled && S("panel") != null;

    // ------------------------------------------------------------------ шрифты
    static float nextFontTry;
    public static bool FontsReady => body != null;

    static void LoadFonts()
    {
        if (body != null && heading != null) return;
        // при самом первом вызове (идёт загрузка сцены) создание шрифта может не получиться — пробуем снова раз в секунду
        if (Time.realtimeSinceStartup < nextFontTry) return;
        nextFontTry = Time.realtimeSinceStartup + 1f;
        if (!fontsTried) fontsTried = true;
        if (heading == null) heading = Make("Heading");
        if (bodyBold == null) bodyBold = Make("Body-Bold");
        if (bodyItalic == null) bodyItalic = Make("Body-Italic");
        bool fresh = body == null;
        if (body == null) body = Make("Body");
        if (fresh && body != null)
        {
            var table = body.fontWeightTable;
            if (table != null && table.Length > 7)
            {
                if (bodyBold != null) table[7].regularTypeface = bodyBold;     // жирный — настоящий SemiBold, не «раздутый»
                if (bodyItalic != null) table[4].italicTypeface = bodyItalic;  // курсив — настоящий Italic (массив меняется на месте)
            }
        }
        if (heading != null && headingMat == null)
        {
            headingMat = new Material(heading.material) { name = "MURAS Heading (shadow)" };
            headingMat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            headingMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.6f));
            headingMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
            headingMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.8f);
            headingMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.35f);
        }
    }

    static TMP_FontAsset Make(string file)
    {
        Font f = Resources.Load<Font>("MURAS/Fonts/" + file);
        if (f == null) return null;
        TMP_FontAsset fa = null;
        try { fa = TMP_FontAsset.CreateFontAsset(f, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true); }
        catch (System.Exception e) { Debug.LogWarning("MURAS theme: шрифт " + file + " пока не создан: " + e.Message); }
        if (fa == null) return null;
        fa.name = "MURAS " + file;
        if (TMP_Settings.defaultFontAsset != null)
        {
            fa.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };   // ★ ► и прочие символы
        }
        return fa;
    }

    static bool IsDefaultFont(TMP_Text t) =>
        t.font == null || t.font == TMP_Settings.defaultFontAsset || t.font.name.StartsWith("LiberationSans");

    /// <summary>Шрифт темы для текста. false — шрифты ещё не готовы (сканер попробует позже).</summary>
    public static bool StyleText(TMP_Text t)
    {
        if (!Enabled || t == null) return true;
        LoadFonts();
        if (body == null) return false;
        if (!IsDefaultFont(t)) return true;
        bool bold = (t.fontStyle & FontStyles.Bold) != 0;
        bool isHeading = heading != null && (t.fontSize >= 40 || (t.fontSize >= 30 && bold));
        if (isHeading)
        {
            t.font = heading;
            t.fontSharedMaterial = headingMat != null ? headingMat : heading.material;
            t.fontStyle &= ~FontStyles.Bold;                  // Bitter Bold уже жирный
            t.characterSpacing = 1f;
            // заголовок, прижатый к левому краю окна, не должен залезать на угловой орнамент
            if ((t.alignment & (TextAlignmentOptions)0x1) != 0 && NearWindowLeft(t)) t.margin = new Vector4(t.margin.x + 36f, t.margin.y, t.margin.z, t.margin.w);
        }
        else t.font = body;
        if (!t.enableAutoSizing && t.textWrappingMode != TextWrappingModes.NoWrap)
        {
            // новые шрифты чуть шире — пусть текст ужмётся, а не вылезет за рамку
            float size = t.fontSize;
            t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(10f, size * 0.72f); t.enableAutoSizing = true;
        }
        return true;
    }

    static bool NearWindowLeft(TMP_Text t)
    {
        var parent = t.rectTransform.parent as RectTransform;
        if (parent == null || parent.name != "Window") return false;
        float left = t.rectTransform.anchoredPosition.x - t.rectTransform.sizeDelta.x * 0.5f;
        return left < -parent.sizeDelta.x * 0.5f + 70f;
    }

    // ------------------------------------------------------------------ элементы
    static Image Child(Transform parent, string name, Sprite sprite, Image.Type type, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite; img.type = type; img.color = color; img.raycastTarget = false;
        return img;
    }

    static void Place(Image img, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var rt = img.rectTransform;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    /// <summary>Окно: войлочная панель, тень, орнамент по углам, лента с медальоном на верхней кромке.</summary>
    public static void StyleWindow(Image win)
    {
        if (!Ready || win == null || win.transform.Find("__Theme") != null) return;
        new GameObject("__Theme", typeof(RectTransform)).transform.SetParent(win.transform, false);
        var t = win.transform;
        var size = win.rectTransform.rect.size;
        if (size.x < 1f) size = win.rectTransform.sizeDelta;

        win.sprite = S("panel"); win.type = Image.Type.Sliced; win.color = new Color(1f, 1f, 1f, 0.985f);

        // тень — отдельный объект перед окном в том же родителе
        if (t.parent != null && S("shadow") != null)
        {
            var sh = Child(t.parent, "WindowShadow", S("shadow"), Image.Type.Sliced, new Color(1f, 1f, 1f, 0.9f));
            var rt = sh.rectTransform; var w = win.rectTransform;
            rt.anchorMin = w.anchorMin; rt.anchorMax = w.anchorMax; rt.pivot = w.pivot;
            rt.anchoredPosition = w.anchoredPosition + new Vector2(0, -10); rt.sizeDelta = w.sizeDelta + new Vector2(110, 110);
            sh.transform.SetSiblingIndex(t.GetSiblingIndex());
            var follow = sh.gameObject.AddComponent<ThemeFollow>(); follow.target = w; follow.extra = new Vector2(110, 110); follow.offset = new Vector2(0, -10);
        }

        var felt = Child(t, "Felt", S("felt"), Image.Type.Tiled, Color.white);
        Place(felt, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20, -20));
        felt.transform.SetAsFirstSibling();

        // старая золотая полоска сверху больше не нужна
        Transform top = t.Find("TopLine");
        if (top != null) top.gameObject.SetActive(false);

        float c = Mathf.Clamp(Mathf.Min(size.x, size.y) * 0.1f, 52f, 78f);
        string[] names = { "Corner_TL", "Corner_TR", "Corner_BL", "Corner_BR" };
        Vector2[] anchors = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) };
        Vector3[] scales = { new Vector3(1, 1, 1), new Vector3(-1, 1, 1), new Vector3(1, -1, 1), new Vector3(-1, -1, 1) };
        for (int i = 0; i < 4; i++)
        {
            var corner = Child(t, names[i], S("corner"), Image.Type.Simple, new Color(1f, 1f, 1f, 0.85f));
            Place(corner, anchors[i], anchors[i], new Vector2(anchors[i].x > 0 ? -4 : 4, anchors[i].y > 0 ? -4 : 4), new Vector2(c, c), new Vector2(0, 1));
            corner.rectTransform.localScale = scales[i];
            corner.transform.SetSiblingIndex(1);
        }
        if (t.Find("Close") != null) HideCorner(t);

        if (size.x >= 420f && S("band") != null)
        {
            var band = Child(t, "Ribbon", S("band"), Image.Type.Tiled, Color.white);
            Place(band, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, 0), new Vector2(Mathf.Round(size.x * 0.6f / 68f) * 68f + 56f, 26));
            var med = Child(t, "Medallion", S("medallion"), Image.Type.Simple, Color.white);
            Place(med, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, 0), new Vector2(72, 48));
        }
    }

    public static void HideCorner(Transform window)
    {
        Transform tr = window.Find("Corner_TR");
        if (tr != null) tr.gameObject.SetActive(false);
    }

    /// <summary>Небольшая панель (всплывающая плашка, карточка обучения): войлок с золотой каймой, углы помельче.</summary>
    public static void StyleMiniPanel(Image img)
    {
        if (!Ready || img == null || img.sprite != null) return;
        float a = img.color.a;
        img.sprite = S("panel"); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.6f;
        img.color = new Color(1f, 1f, 1f, Mathf.Max(0.9f, a));
        foreach (Transform c in img.transform)
            if (c.name == "Strip" || c.name == "Accent") { var r = (RectTransform)c; r.anchoredPosition = new Vector2(10, 0); r.sizeDelta = new Vector2(5, -26); }
    }

    static readonly string[] MiniPanels = { "Toast", "QuestToast", "Card", "BuffHud", "Balance" };

    public static void StyleOverlay(Image img)
    {
        if (!Ready || img == null || S("vignette") == null || img.sprite != null) return;
        float a = img.color.a;
        img.sprite = S("vignette"); img.type = Image.Type.Simple;
        img.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a * 1.25f));
    }

    public static void StyleButton(Button b)
    {
        if (!Ready || b == null) return;
        var img = b.targetGraphic as Image ?? b.GetComponent<Image>();
        if (img == null || (img.sprite != null && img.sprite != S("card"))) return;
        if (b.name == "Close" || b.name.StartsWith("Close")) { StyleClose(img); return; }
        img.sprite = S("button"); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f;
        if (b.GetComponent<MenuButtonFX>() == null && b.GetComponent<ThemeButton>() == null)
        {
            var fx = b.gameObject.AddComponent<ThemeButton>();
            var rim = Child(b.transform, "HoverRim", S("button_rim"), Image.Type.Sliced, new Color(1f, 1f, 1f, 0f));
            Place(rim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rim.transform.SetAsFirstSibling();
            fx.rim = rim;
        }
    }

    public static void StyleClose(Image img)
    {
        if (!Ready || img == null || S("circle") == null) return;
        img.sprite = S("circle"); img.type = Image.Type.Simple; img.preserveAspect = true;
        var label = img.GetComponentInChildren<TMP_Text>(true);
        if (label != null && label.text == "X") { label.text = "×"; label.fontSize = 34; }
        if (img.transform.parent != null) HideCorner(img.transform.parent);
        if (img.GetComponent<ThemeButton>() == null) img.gameObject.AddComponent<ThemeButton>();
    }

    /// <summary>Скруглённая плашка (карточка слова, ячейка, панель) — только в окнах, где форма не важна.</summary>
    public static void StyleCard(Image img)
    {
        if (!Ready || img == null || img.sprite != null || img.type != Image.Type.Simple) return;
        var rt = img.rectTransform;
        Vector2 size = rt.rect.size; if (size.x < 1f) size = rt.sizeDelta;
        if (size.x < 26f || size.y < 26f) return;
        if (rt.anchorMin != rt.anchorMax && (rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one)) return;    // растянутые на всё — фон/оверлей
        img.sprite = S("card"); img.type = Image.Type.Sliced;
    }

    static readonly string[] NoCard = { "Fill", "Strip", "Track", "Accent", "TopLine", "Line", "Felt", "Ribbon", "Medallion", "Corner", "WindowShadow",
                                        "HoverRim", "Bar", "Progress", "Zone", "Needle", "Flash", "Note", "Lane", "Tile", "Board", "Pic", "Preview", "Portrait" };

    /// <summary>Для MurasUI.Box: скруглить, если окно это допускает.</summary>
    public static void MaybeCard(Image img)
    {
        if (!Ready || img == null || NameBlocked(img.name)) return;
        var c = img.GetComponentInParent<Canvas>(true);
        if (CardAllowed(c != null ? c.rootCanvas : null)) StyleCard(img);
    }

    static bool CardAllowed(Canvas canvas)
    {
        if (canvas == null) return false;
        string n = canvas.name;
        foreach (string c in CardCanvases) if (n.Contains(c)) return true;
        return false;
    }

    static bool NameBlocked(string n)
    {
        foreach (string b in NoCard) if (n.StartsWith(b)) return true;
        return false;
    }

    static bool LooksLikeWindow(Image img)
    {
        if (img.sprite != null) return false;
        if (img.name == "Window") return true;
        var rt = img.rectTransform;
        Vector2 s = rt.sizeDelta;
        Color c = img.color;
        return s.x >= 400f && s.y >= 300f && rt.anchorMin == rt.anchorMax && c.a > 0.85f && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 0.2f;
    }

    /// <summary>Применить стиль ко всему дереву (вызывает сканер). Уже оформленные элементы не трогаются.</summary>
    public static void ApplyTree(Transform root, HashSet<Graphic> seen)
    {
        if (!Ready || root == null) return;
        var canvas = root.GetComponentInParent<Canvas>();
        bool cards = CardAllowed(canvas ? canvas.rootCanvas : null);
        foreach (var g in root.GetComponentsInChildren<Graphic>(true))
        {
            if (g == null || !seen.Add(g)) continue;
            if (g is TMP_Text txt) { if (!StyleText(txt)) seen.Remove(g); continue; }
            if (!(g is Image img) || img.sprite != null) continue;
            if (img.name == "Overlay") { StyleOverlay(img); continue; }
            if (LooksLikeWindow(img)) { StyleWindow(img); continue; }
            if (System.Array.IndexOf(MiniPanels, img.name) >= 0) { StyleMiniPanel(img); continue; }
            var b = img.GetComponent<Button>();
            if (b != null) { if (img.GetComponentInChildren<TMP_Text>(true) != null || img.name.StartsWith("Close")) StyleButton(b); continue; }
            if (cards && !NameBlocked(img.name)) StyleCard(img);
        }
    }
}

/// <summary>Мягкая реакция кнопок: подсветка рамки и лёгкое увеличение при наведении, «нажатие» при клике.</summary>
public class ThemeButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public Image rim;
    bool hover, down;
    float k;
    Selectable sel;

    void Awake() { sel = GetComponent<Selectable>(); }

    public void OnPointerEnter(PointerEventData e) { hover = true; }
    public void OnPointerExit(PointerEventData e) { hover = false; down = false; }
    public void OnPointerDown(PointerEventData e) { down = true; }
    public void OnPointerUp(PointerEventData e) { down = false; }
    void OnDisable() { hover = down = false; k = 0f; transform.localScale = Vector3.one; if (rim != null) rim.color = new Color(1, 1, 1, 0); }

    void Update()
    {
        bool active = sel == null || sel.interactable;
        float target = active && hover ? 1f : 0f;
        k = Mathf.MoveTowards(k, target, Time.unscaledDeltaTime * 8f);
        float s = 1f + 0.025f * k - (down && active ? 0.03f : 0f);
        transform.localScale = new Vector3(s, s, 1f);
        if (rim != null) rim.color = new Color(1f, 1f, 1f, 0.9f * k);
    }
}

/// <summary>Тень окна повторяет его размер и положение (окна иногда меняют размер после создания).</summary>
public class ThemeFollow : MonoBehaviour
{
    public RectTransform target;
    public Vector2 extra, offset;
    void LateUpdate()
    {
        if (target == null) { Destroy(gameObject); return; }
        var rt = (RectTransform)transform;
        bool on = target.gameObject.activeInHierarchy;
        rt.anchoredPosition = target.anchoredPosition + offset;
        rt.sizeDelta = target.sizeDelta + extra;
        var img = GetComponent<Image>();
        if (img != null) img.enabled = on;
    }
}

/// <summary>Сканер: раз в 0.3 с оформляет новые всплывающие окна (порядок отрисовки ≥ 300), включая
/// построенные своими функциями (пауза, базар). Сцены с HUD/диалогами (метка __MurasStyled) пропускаются.</summary>
public class MurasThemeScanner : MonoBehaviour
{
    readonly HashSet<Graphic> seen = new HashSet<Graphic>();
    float next, nextPrune;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<MurasThemeScanner>() != null) return;
        var go = new GameObject("MurasThemeScanner");
        DontDestroyOnLoad(go);
        go.AddComponent<MurasThemeScanner>();
    }

    void Awake() => SceneManager.sceneLoaded += (s, m) => seen.Clear();

    void LateUpdate()
    {
        if (Time.unscaledTime < next || !MurasTheme.Ready) return;
        next = Time.unscaledTime + 0.3f;
        if (Time.unscaledTime > nextPrune) { nextPrune = Time.unscaledTime + 60f; seen.Clear(); }   // id удалённых объектов не копим
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay || c.sortingOrder < 300) continue;
            if (c.transform.Find("__MurasStyled") != null) continue;
            MurasTheme.ApplyTree(c.transform, seen);
        }
    }
}
