using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Пауза по Esc в игровых сценах: Продолжить / Настройки / Главное меню / Выход.
/// Создаётся сама при загрузке любой сцены, кроме главного меню, — ничего настраивать не нужно.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    public const string MenuScene = "MainMenu";

    public static bool IsPaused { get; private set; }

    private GameObject root;
    private GameObject mainWindow;
    private GameObject settingsWindow;
    private GameObject canvasRoot;

    private static readonly Color Gold = new Color(0.84f, 0.66f, 0.29f);
    private static readonly Color Cream = new Color(0.96f, 0.93f, 0.85f);
    private static readonly Color Muted = new Color(0.79f, 0.75f, 0.65f);
    private static readonly Color Window = new Color(0.11f, 0.085f, 0.065f, 0.97f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        IsPaused = false;
        Time.timeScale = 1f;
        if (scene.name == MenuScene || FindAnyObjectByType<PauseMenu>() != null) return;
        new GameObject("PauseMenu").AddComponent<PauseMenu>();
    }

    void Start()
    {
        Build();
        Loc.Changed += Rebuild;
    }

    // Смена языка прямо в паузе: пересобираем окна на новом языке и остаёмся в настройках
    void Rebuild()
    {
        bool wasPaused = IsPaused;
        bool inSettings = settingsWindow != null && settingsWindow.activeSelf;
        if (canvasRoot != null) Destroy(canvasRoot);
        Build();
        if (wasPaused)
        {
            root.SetActive(true);
            if (inSettings) ShowSettings(); else ShowMain();
        }
    }

    void Update()
    {
        if (fromMenu) { if (Input.GetKeyDown(KeyCode.Escape)) BackFromSettings(); return; }
        if (VillageMenu.Active) return;          // главное меню на сцене села — паузы нет
        if (!DemoInput.Down(KeyCode.Escape)) return;
        if (AccountWindow.CloseIfOpen() || LeaderboardWindow.CloseIfOpen()) return;   // окна облака поверх паузы
        if (!IsPaused)
        {
            if (VillageShop.CloseIfOpen()) return;   // сначала закрываем окно базара
            if (Modal.TryClose()) return;            // словарь, комуз, шырдак, рыбалка
            // Esc сначала закрывает диалог или реплику, и только потом открывает паузу
            var dm = FindAnyObjectByType<DialogueManager>();
            if (dm != null && dm.IsOpen) { dm.CloseDialogue(); return; }
            if (SpeechPanel.Instance != null && SpeechPanel.Instance.IsShowing) { SpeechPanel.Instance.Close(); return; }
        }
        if (IsPaused && settingsWindow.activeSelf) ShowMain();
        else SetPaused(!IsPaused);
    }

    void OnDestroy()
    {
        Loc.Changed -= Rebuild;
        if (IsPaused) { IsPaused = false; Time.timeScale = 1f; AudioListener.pause = false; }
        fromMenu = false;
    }

    // HUD прячется под паузой — слева заголовок и плашки, справа чистая картинка игры
    readonly System.Collections.Generic.List<Canvas> hiddenHud = new System.Collections.Generic.List<Canvas>();
    void HideHud(bool hide)
    {
        if (hide)
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.isRootCanvas || !c.enabled || c.transform.IsChildOf(transform)) continue;
                if (c.renderMode == RenderMode.WorldSpace) continue;
                c.enabled = false; hiddenHud.Add(c);
            }
        }
        else
        {
            foreach (var c in hiddenHud) if (c != null) c.enabled = true;
            hiddenHud.Clear();
        }
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        AudioListener.pause = paused;
        root.SetActive(paused);
        if (paused && !fromMenu) HideHud(true); else if (!paused) HideHud(false);
        if (paused) ShowMain();
        MenuSound.Click();
    }

    void ShowMain() { mainWindow.SetActive(true); settingsWindow.SetActive(false); }
    void ShowSettings() { mainWindow.SetActive(false); settingsWindow.SetActive(true); }

    // настройки, открытые из главного меню села: «Назад» и Esc сразу возвращают в меню
    static bool fromMenu;

    public static void OpenSettingsFromMenu()
    {
        var pm = FindAnyObjectByType<PauseMenu>();
        if (pm == null || pm.root == null) return;
        fromMenu = true;
        pm.SetPaused(true);
        pm.ShowSettings();
    }

    void BackFromSettings()
    {
        if (fromMenu) { fromMenu = false; SetPaused(false); }
        else ShowMain();
    }

    void ToMenu()
    {
        HideHud(false);
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        GameSettings.Save();
        SceneManager.LoadScene(MenuScene);
    }

    void Quit()
    {
        GameSettings.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------- построение UI

    void Build()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var canvasGo = new GameObject("PauseCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        canvasRoot = canvasGo;
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        new GameObject("__MurasStyled").transform.SetParent(canvasGo.transform, false);   // сканер темы не трогает

        root = Rect("Overlay", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        root.AddComponent<Image>().color = new Color(0.03f, 0.02f, 0.015f, 0.42f);
        var grad = MurasKit.Img("Gradient", root.transform, MurasTheme.S("menu_gradient"), Color.white);
        grad.rectTransform.anchorMin = Vector2.zero; grad.rectTransform.anchorMax = new Vector2(0.62f, 1f);
        grad.rectTransform.offsetMin = grad.rectTransform.offsetMax = Vector2.zero;

        // Пауза — как главное меню: заголовок и плашки слева, игра видна справа
        mainWindow = Rect("Main", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var mt = mainWindow.transform;
        var title = MurasKit.Text(mt, "Тыныгуу", 112, MurasKit.Cream, MurasKit.Font.Logo, TextAlignmentOptions.BottomLeft);
        MurasKit.Place(title.rectTransform, new Vector2(0, 1), new Vector2(150, -150), new Vector2(900, 150), new Vector2(0, 1));
        var orn = MurasKit.Img("Ornament", mt, MurasTheme.S("hover_line"), MurasKit.Gold);
        MurasKit.Place(orn.rectTransform, new Vector2(0, 1), new Vector2(146, -312), new Vector2(560, 32), new Vector2(0, 1));
        var sub = MurasKit.Text(mt, Loc.T("Пауза  ·  Esc — вернуться в игру", "Pause  ·  Esc — back to the game"), 24,
                                new Color(MurasKit.Cream.r, MurasKit.Cream.g, MurasKit.Cream.b, 0.9f), MurasKit.Font.Body, TextAlignmentOptions.TopLeft);
        MurasKit.Place(sub.rectTransform, new Vector2(0, 1), new Vector2(152, -352), new Vector2(900, 40), new Vector2(0, 1));

        float y = -440f, step = 80f;
        Vector2 ps = new Vector2(480, 64);
        MurasKit.Plate(mt, new Vector2(0, 1), new Vector2(150, y), ps, "Улантуу", Loc.T("Продолжить", "Continue"), () => SetPaused(false)); y -= step;
        MurasKit.Plate(mt, new Vector2(0, 1), new Vector2(150, y), ps, "Аккаунт",
                       MurasCloud.LoggedIn ? Loc.T("Облако: ", "Cloud: ") + MurasCloud.DisplayName : Loc.T("Вход и облачное сохранение", "Log in, cloud save"), AccountWindow.Open); y -= step;
        MurasKit.Plate(mt, new Vector2(0, 1), new Vector2(150, y), ps, "Рекорддор", Loc.T("Рекорды мини-игр", "Mini-game records"), LeaderboardWindow.Open); y -= step;
        MurasKit.Plate(mt, new Vector2(0, 1), new Vector2(150, y), ps, "Жөндөөлөр", Loc.T("Настройки", "Settings"), ShowSettings); y -= step;
        MurasKit.Plate(mt, new Vector2(0, 1), new Vector2(150, y), ps, "Башкы меню", Loc.T("Прогресс сохранён", "Progress is saved"), ToMenu); y -= step;
        MurasKit.Plate(mt, new Vector2(0, 1), new Vector2(150, y), ps, "Чыгуу", Loc.T("Выйти из игры", "Quit the game"), Quit);

        // Окно настроек — кремовая карточка
        settingsWindow = Rect("Settings", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 640));
        var sw = settingsWindow.transform;
        var sh = MurasKit.Img("Shadow", sw, MurasTheme.S("shadow"), new Color(0, 0, 0, 0.45f)); sh.type = Image.Type.Sliced;
        MurasKit.Fill(sh.rectTransform); sh.rectTransform.offsetMin = new Vector2(-40, -48); sh.rectTransform.offsetMax = new Vector2(40, 32);
        var card = MurasKit.Img("Card", sw, MurasTheme.S("book_page"), MurasKit.Paper); card.type = Image.Type.Tiled; card.raycastTarget = true;
        MurasKit.Fill(card.rectTransform);
        var st = MurasKit.Text(sw, "Жөндөөлөр  <size=55%><alpha=#90>" + Loc.T("Настройки", "Settings"), 46, MurasKit.Ink, MurasKit.Font.Head, TextAlignmentOptions.TopLeft);
        MurasKit.Place(st.rectTransform, new Vector2(0, 1), new Vector2(56, -40), new Vector2(660, 64), new Vector2(0, 1));
        var so = MurasKit.Img("Ornament", sw, MurasTheme.S("hover_line"), MurasKit.Gold);
        MurasKit.Place(so.rectTransform, new Vector2(0, 1), new Vector2(50, -106), new Vector2(660, 30), new Vector2(0, 1));

        var panel = settingsWindow.AddComponent<SettingsPanel>();
        panel.volumeSlider = SliderRow(sw, "Үн", Loc.T("Громкость", "Volume"), -170, out panel.volumeValue);
        panel.sensitivitySlider = SliderRow(sw, "Чычкан", Loc.T("Мышь", "Mouse"), -250, out panel.sensitivityValue);
        ArrowRow(sw, "Графика", Loc.T("Качество", "Quality"), -330, out panel.qualityPrev, out panel.qualityValue, out panel.qualityNext);
        ArrowRow(sw, "Тил", Loc.T("Язык", "Language"), -410, out panel.languagePrev, out panel.languageValue, out panel.languageNext);
        panel.languageValue.text = Loc.LanguageName;
        MurasKit.PaperButton(sw, new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(300, 60), new Vector2(0.5f, 0),
                             "Артка  <size=80%>" + Loc.T("Назад", "Back"), MurasKit.Terracotta, MurasKit.Cream, BackFromSettings);

        settingsWindow.SetActive(false);
        root.SetActive(false);
    }

    static Slider SliderRow(Transform parent, string kg, string tr, float y, out TMP_Text value)
    {
        RowLabel(parent, kg, tr, y);
        var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        MurasKit.Place(rt, new Vector2(0, 1), new Vector2(330, y - 30), new Vector2(260, 20), new Vector2(0, 0.5f));
        StyleSlider(go);
        value = MurasKit.Text(parent, "", 24, MurasKit.Terracotta, MurasKit.Font.Head, TextAlignmentOptions.MidlineRight);
        MurasKit.Place(value.rectTransform, new Vector2(0, 1), new Vector2(704, y - 30), new Vector2(100, 40), new Vector2(1, 0.5f));
        return go.GetComponent<Slider>();
    }

    static void ArrowRow(Transform parent, string kg, string tr, float y, out Button prev, out TMP_Text value, out Button next)
    {
        RowLabel(parent, kg, tr, y);
        prev = Arrow(parent, "‹", new Vector2(330, y - 30));
        value = MurasKit.Text(parent, "", 24, MurasKit.Terracotta, MurasKit.Font.Head, TextAlignmentOptions.Center);
        MurasKit.Place(value.rectTransform, new Vector2(0, 1), new Vector2(480, y - 30), new Vector2(200, 40), new Vector2(0.5f, 0.5f));
        next = Arrow(parent, "›", new Vector2(630, y - 30));
    }

    static void RowLabel(Transform parent, string kg, string tr, float y)
    {
        var t = MurasKit.Text(parent, "<b>" + kg + "</b>  <size=80%><alpha=#90>" + tr, 26, MurasKit.Ink, MurasKit.Font.Body, TextAlignmentOptions.MidlineLeft);
        MurasKit.Place(t.rectTransform, new Vector2(0, 1), new Vector2(56, y - 30), new Vector2(280, 44), new Vector2(0, 0.5f));
    }

    static Button Arrow(Transform parent, string s, Vector2 pos)
    {
        var img = MurasKit.Img("Arrow", parent, MurasTheme.S("circle"), MurasKit.PaperDark); img.raycastTarget = true;
        MurasKit.Place(img.rectTransform, new Vector2(0, 1), pos, new Vector2(46, 46), new Vector2(0, 0.5f));
        var b = img.gameObject.AddComponent<Button>();
        var cols = b.colors; cols.highlightedColor = new Color(1.06f, 1.0f, 0.92f); cols.pressedColor = new Color(0.85f, 0.8f, 0.75f); b.colors = cols;
        var t = MurasKit.Text(img.transform, s, 34, MurasKit.Ink, MurasKit.Font.Head, TextAlignmentOptions.Center); MurasKit.Fill(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(0, 4);
        return b;
    }

    public static void StyleSlider(GameObject go)
    {
        foreach (Image img in go.GetComponentsInChildren<Image>(true))
        {
            if (img.name == "Background") { img.sprite = MurasTheme.S("plate"); img.type = Image.Type.Sliced; img.color = MurasKit.PaperDark; }
            else if (img.name == "Fill") { img.sprite = MurasTheme.S("plate"); img.type = Image.Type.Sliced; img.color = MurasKit.Gold; }
            else if (img.name == "Handle") { img.sprite = MurasTheme.S("circle"); img.color = MurasKit.Terracotta; }
        }
        var h = go.transform.Find("Handle Slide Area/Handle") as RectTransform;
        if (h != null) h.sizeDelta = new Vector2(26, 0);
    }


    static GameObject Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return go;
    }

    static GameObject WindowBox(Transform parent, Vector2 size)
    {
        var w = Rect("Window", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        w.AddComponent<Image>().color = Window;
        var top = Rect("TopLine", w.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -3), new Vector2(0, 6));
        top.AddComponent<Image>().color = Gold;
        return w;
    }

    static TMP_Text Text(Transform parent, string text, float size, Color color, Vector2 pos, Vector2 box, FontStyles style = FontStyles.Normal)
    {
        var go = Rect("Text", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, box);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = color; t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    static void Button(Transform parent, string title, string sub, Vector2 pos, UnityEngine.Events.UnityAction action)
    {
        var go = Rect("Button_" + title, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(420, 74));
        var bg = go.AddComponent<Image>();
        var b = go.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(action);

        var acc = Rect("Accent", go.transform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(3, 0), new Vector2(6, -14));
        var accImg = acc.AddComponent<Image>();
        accImg.color = new Color(Gold.r, Gold.g, Gold.b, 0f);
        accImg.raycastTarget = false;

        var label = Text(go.transform, title, 28, Cream, new Vector2(0, 11), new Vector2(400, 36), FontStyles.Bold);
        Text(go.transform, sub, 17, Muted, new Vector2(0, -18), new Vector2(400, 24));

        var fx = go.AddComponent<MenuButtonFX>();
        fx.accent = accImg; fx.label = label; fx.background = bg;
    }

    static Slider SliderRow(Transform parent, string title, Vector2 pos, out TMP_Text value)
    {
        var t = Text(parent, title, 24, Cream, pos + new Vector2(-150, 0), new Vector2(300, 40));
        t.alignment = TextAlignmentOptions.MidlineLeft;
        var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos + new Vector2(130, 0);
        rt.sizeDelta = new Vector2(240, 22);
        StyleSlider(go);
        value = Text(parent, "", 22, Gold, pos + new Vector2(300, 0), new Vector2(80, 40), FontStyles.Bold);
        return go.GetComponent<Slider>();
    }


    static void QualityRow(Transform parent, Vector2 pos, SettingsPanel panel)
    {
        var t = Text(parent, Loc.T("Графика", "Graphics"), 24, Cream, pos + new Vector2(-150, 0), new Vector2(300, 40));
        t.alignment = TextAlignmentOptions.MidlineLeft;
        panel.qualityPrev = SmallButton(parent, "<", pos + new Vector2(30, 0));
        panel.qualityValue = Text(parent, "", 22, Gold, pos + new Vector2(130, 0), new Vector2(160, 40), FontStyles.Bold);
        panel.qualityNext = SmallButton(parent, ">", pos + new Vector2(230, 0));
    }

    static void LanguageRow(Transform parent, Vector2 pos, SettingsPanel panel)
    {
        var t = Text(parent, Loc.T("Тил  ·  Язык", "Тил  ·  Language"), 24, Cream, pos + new Vector2(-150, 0), new Vector2(300, 40));
        t.alignment = TextAlignmentOptions.MidlineLeft;
        panel.languagePrev = SmallButton(parent, "<", pos + new Vector2(30, 0));
        panel.languageValue = Text(parent, Loc.LanguageName, 22, Gold, pos + new Vector2(130, 0), new Vector2(160, 40), FontStyles.Bold);
        panel.languageNext = SmallButton(parent, ">", pos + new Vector2(230, 0));
    }

    static Button SmallButton(Transform parent, string text, Vector2 pos)
    {
        var go = Rect("Btn" + text, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(46, 46));
        go.AddComponent<Image>().color = new Color(0.24f, 0.17f, 0.11f);
        var b = go.AddComponent<Button>();
        Text(go.transform, text, 28, Cream, Vector2.zero, new Vector2(46, 46), FontStyles.Bold);
        return b;
    }
}
