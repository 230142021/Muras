using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using K = MurasKit;

/// <summary>
/// Базар: окно, где заработанный опыт (XP) тратится на одежду, шапки, умения и спутников.
/// Открывается у торговца Асана (E) — там можно покупать; клавиша C открывает «гардероб»
/// в любом месте — там можно надеть уже купленное. Esc закрывает окно.
/// Оформлено как каталог в кожаной книге (как дневник путника): слева товары, справа — карточка
/// с кыргызским названием, переводом, описанием и культурной справкой.
/// </summary>
public class VillageShop : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    public static VillageShop Instance { get; private set; }

    public KeyCode wardrobeKey = KeyCode.C;

    private GameObject canvasRoot, root;
    private RectTransform leftC, rightC;
    private TMP_Text toastText, hudToast;
    private CanvasGroup hudToastGroup;
    private float hudToastUntil = -1f, toastUntil = -1f;
    private bool traderMode;
    private string greeting, selected;
    private ShopCatalog.Kind? filter;
    private RectTransform medal;

    static readonly Color[] KindColors =
    {
        new Color32(181, 69, 47, 255),   // кийим
        new Color32(190, 146, 58, 255),  // баш кийим
        new Color32(86, 130, 58, 255),   // жөндөм
        new Color32(62, 90, 140, 255),   // дос
    };

    static readonly string[] GreetRu =
    {
        "Кош келиңиз! Заходи, смотри — всё сделано руками мастеров нашего села.",
        "Салам, досум! За честный опыт отдам лучший товар.",
        "Калпак, чапан, конь — у Асана есть всё, что нужно джигиту!"
    };
    static readonly string[] GreetEn =
    {
        "Кош келиңиз! Come in and look — everything is made by our village craftsmen.",
        "Салам, досум! For honest experience I'll give you the best goods.",
        "A kalpak, a chapan, a horse — Asan has all a young jigit needs!"
    };

    // культурные справки к товарам
    static readonly Dictionary<string, string[]> Notes = new Dictionary<string, string[]>
    {
        { "traveler", new[] { "Гостя в кыргызском айыле встречают чаем и боорсоками — даже если видят его впервые.", "A guest in a Kyrgyz village is met with tea and boorsok — even a stranger." } },
        { "shepherd", new[] { "Летом чабаны откочёвывают со стадами на жайлоо — высокогорные пастбища — и живут там в юртах до осени.", "In summer shepherds move their herds to the jailoo — high pastures — and live there in yurts until autumn." } },
        { "chapan", new[] { "Чапан дарят почётному гостю: его надевают человеку на плечи в знак уважения.", "A chapan is a gift for an honoured guest: it is put on their shoulders as a sign of respect." } },
        { "batyr", new[] { "Баатыр — богатырь-защитник народа. Главный баатыр кыргызов — Манас, герой эпоса.", "A baatyr is a hero who defends the people. The greatest Kyrgyz baatyr is Manas, hero of the epic." } },
        { "kalpak", new[] { "Ак калпак шьют из белого войлока и никогда не кладут на пол. 5 марта в Кыргызстане — День ак калпака.", "The ak kalpak is made of white felt and is never put on the floor. March 5 is Ak Kalpak Day in Kyrgyzstan." } },
        { "tebetey", new[] { "Тебетей носят зимой: верх у него бархатный, а околыш — из меха лисы или куницы.", "The tebetey is worn in winter: velvet on top, with a brim of fox or marten fur." } },
        { "cap", new[] { "В горах солнце особенно сильное, поэтому летом без головного убора в поле не выходят.", "The mountain sun is strong, so in summer nobody goes out to the fields without a hat." } },
        { "boots", new[] { "Өтүк — кожаные сапоги наездника: с каблуком, чтобы нога крепко держалась в стремени.", "Ötük are a rider's leather boots, with a heel so the foot holds firmly in the stirrup." } },
        { "jump", new[] { "Горный козёл — тоо теке — легко скачет по скалам. Его чаще всего рисовали на древних петроглифах.", "The mountain ibex — too teke — leaps easily over rocks. It is the most common figure in ancient petroglyphs." } },
        { "dog", new[] { "Тайган — древняя кыргызская борзая. Тайганы охотятся вместе с беркутом.", "The taigan is an ancient Kyrgyz sighthound. Taigans hunt together with golden eagles." } },
        { "horse", new[] { "Кыргызы говорят: «Ат — эр канаты» — конь — крылья джигита.", "The Kyrgyz say: «Ат — эр канаты» — a horse is a rider's wings." } },
    };

    // товар → слово словаря (для озвучки)
    static readonly Dictionary<string, string> ItemWord = new Dictionary<string, string>
    {
        { "kalpak", "kalpak" }, { "tebetey", "tebetey" }, { "chapan", "chapan" }, { "boots", "otuk" },
        { "horse", "at" }, { "dog", "it" }, { "shepherd", "chaban" }, { "batyr", "baatyr" },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        IsOpen = false;
        if (scene.name == PauseMenu.MenuScene || FindAnyObjectByType<VillageShop>() != null) return;
        new GameObject("VillageShop").AddComponent<VillageShop>();
    }

    void Awake() => Instance = this;

    void Start()
    {
        Build();
        Loc.Changed += Rebuild;
        ShopCatalog.Changed += Refresh;
        GameManager.QuestCompleted += OnQuestCompleted;
    }

    void OnDestroy()
    {
        Loc.Changed -= Rebuild;
        ShopCatalog.Changed -= Refresh;
        GameManager.QuestCompleted -= OnQuestCompleted;
        if (IsOpen) { IsOpen = false; if (!PauseMenu.IsPaused) Time.timeScale = 1f; }
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!VillageMenu.Active && DemoInput.Down(wardrobeKey) && !PauseMenu.IsPaused)
        {
            if (IsOpen) Close();
            else if (!InDialogue() && !Modal.IsOpen && !RaceManager.Active) Open(false);
        }

        if (toastText != null && toastUntil > 0f && Time.unscaledTime > toastUntil) { toastText.text = ""; toastUntil = -1f; }

        if (medal != null)
        {
            float t = Time.unscaledTime;
            medal.anchoredPosition = new Vector2(0f, Mathf.Sin(t * 1.6f) * 5f);
            medal.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.9f) * 2.5f);
        }

        if (hudToastGroup != null)
        {
            float a = Time.unscaledTime < hudToastUntil ? 1f : 0f;
            if (Time.unscaledTime < hudToastUntil - 6f) a = 0f;   // ждём, пока уйдёт плашка «Квест выполнен»
            hudToastGroup.alpha = Mathf.MoveTowards(hudToastGroup.alpha, IsOpen ? 0f : a, Time.unscaledDeltaTime * 3f);
        }
    }

    static bool InDialogue()
    {
        var dm = FindAnyObjectByType<DialogueManager>();
        return dm != null && dm.IsOpen;
    }

    // ------------------------------------------------------------------ открыть / закрыть

    /// <summary>trader = true — у торговца (можно покупать), false — гардероб.</summary>
    public void Open(bool trader)
    {
        if (root == null) return;
        traderMode = trader;
        greeting = Loc.IsEnglish ? GreetEn[Random.Range(0, GreetEn.Length)] : GreetRu[Random.Range(0, GreetRu.Length)];
        IsOpen = true;
        root.SetActive(true);
        Time.timeScale = 0f;
        GameAudio.Interact();
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        root.SetActive(false);
        medal = null;
        if (!PauseMenu.IsPaused) Time.timeScale = 1f;
        GameAudio.Interact();
    }

    /// <summary>Закрыть, если открыто (для Esc в PauseMenu).</summary>
    public static bool CloseIfOpen()
    {
        if (!IsOpen || Instance == null) return false;
        Instance.Close();
        return true;
    }

    void OnQuestCompleted(string id, int xp)
    {
        if (hudToast == null) return;
        hudToast.text = Loc.T("Опыт можно потратить на <b><color=#E8B04A>базаре</color></b> у торговца Асана  ·  <b><color=#E8B04A>C</color></b> — гардероб",
                              "Spend your XP at the <b><color=#E8B04A>bazaar</color></b> with trader Asan  ·  <b><color=#E8B04A>C</color></b> — wardrobe");
        hudToastUntil = Time.unscaledTime + 3.6f + 6f;
    }

    // ------------------------------------------------------------------ действия

    void Click(ShopCatalog.Item it)
    {
        if (ShopCatalog.Owns(it.id))
        {
            ShopCatalog.Use(it.id);
            GameAudio.Interact();
            Toast(it.kind == ShopCatalog.Kind.Outfit || it.kind == ShopCatalog.Kind.Hat
                ? Loc.T("Надето: ", "Equipped: ") + it.nameKy
                : (ShopCatalog.IsActive(it.id) ? Loc.T("Включено: ", "On: ") : Loc.T("Выключено: ", "Off: ")) + it.nameKy, K.Ink);
            return;
        }

        if (!traderMode)
        {
            GameAudio.Wrong();
            Toast(Loc.T("Купить можно только у торговца Асана на базаре.", "You can only buy from trader Asan at the bazaar."), K.Terracotta);
            return;
        }

        if (ShopCatalog.Balance < it.price)
        {
            GameAudio.Wrong();
            Toast(Loc.T("Не хватает опыта: нужно ещё ", "Not enough XP: you need ") + (it.price - ShopCatalog.Balance) + " XP" +
                  Loc.T(". Выполняй задания!", " more. Complete quests!"), K.Terracotta);
            return;
        }

        if (ShopCatalog.Buy(it.id))
        {
            GameAudio.Correct();
            Toast(Loc.T("Куплено: ", "Bought: ") + it.nameKy + "  −" + it.price + " XP", K.Green);
        }
    }

    void Toast(string msg, Color c)
    {
        if (toastText == null) return;
        toastText.text = msg; toastText.color = c;
        toastUntil = Time.unscaledTime + 3.5f;
    }

    // ------------------------------------------------------------------ интерфейс

    void Rebuild()
    {
        bool was = IsOpen;
        if (canvasRoot != null) Destroy(canvasRoot);
        Build();
        if (was) { root.SetActive(true); Refresh(); }
    }

    void Build()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        canvasRoot = new GameObject("ShopCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasRoot.transform.SetParent(transform, false);
        var canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450;
        var scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        new GameObject("__MurasStyled").transform.SetParent(canvasRoot.transform, false);

        // Подсказка после квеста (видна и при закрытом окне) — кремовая плашка
        var toast = K.Img("QuestToast", canvasRoot.transform, MurasTheme.S("plate"), new Color32(245, 239, 230, 235));
        toast.type = Image.Type.Sliced;
        K.Place(toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 190), new Vector2(1000, 56), new Vector2(0.5f, 0.5f));
        hudToastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        hudToastGroup.alpha = 0f; hudToastGroup.blocksRaycasts = false;
        hudToast = K.Text(toast.transform, "", 21, K.Ink, K.Font.Body, TextAlignmentOptions.Center); K.Fill(hudToast.rectTransform);

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasRoot.transform, false);
        K.Fill((RectTransform)root.transform);
        var dim = K.Img("Dim", root.transform, null, new Color(0.04f, 0.03f, 0.02f, 0.62f)); K.Fill(dim.rectTransform); dim.raycastTarget = true;
        var vig = K.Img("Vignette", root.transform, MurasTheme.S("vignette"), new Color(0, 0, 0, 0.5f)); K.Fill(vig.rectTransform);

        var book = K.Rect("Book", root.transform);
        K.Place(book, new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(1600, 900), new Vector2(0.5f, 0.5f));
        var cover = K.Img("Cover", book, MurasTheme.S("book_cover"), Color.white); cover.type = Image.Type.Tiled; cover.raycastTarget = true; K.Fill(cover.rectTransform);
        var lp = Page(book, -386f); var rp = Page(book, 386f);
        var g1 = K.Img("GutterL", lp, MurasTheme.S("page_gutter"), Color.white);
        g1.rectTransform.anchorMin = new Vector2(1, 0); g1.rectTransform.anchorMax = new Vector2(1, 1); g1.rectTransform.pivot = new Vector2(1, 0.5f);
        g1.rectTransform.sizeDelta = new Vector2(70, -16); g1.rectTransform.localScale = new Vector3(-1, 1, 1); g1.rectTransform.anchoredPosition = new Vector2(-70, 0);
        var g2 = K.Img("GutterR", rp, MurasTheme.S("page_gutter"), Color.white);
        g2.rectTransform.anchorMin = new Vector2(0, 0); g2.rectTransform.anchorMax = new Vector2(0, 1); g2.rectTransform.pivot = new Vector2(0, 0.5f);
        g2.rectTransform.sizeDelta = new Vector2(70, -16);

        leftC = K.Rect("LeftContent", lp); K.Place(leftC, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 780), new Vector2(0.5f, 0.5f));
        rightC = K.Rect("RightContent", rp); K.Place(rightC, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 780), new Vector2(0.5f, 0.5f));

        var close = K.Img("Close", book, MurasTheme.S("circle"), K.Terracotta); close.raycastTarget = true;
        K.Place(close.rectTransform, new Vector2(1, 1), new Vector2(-6, -6), new Vector2(56, 56), new Vector2(0.5f, 0.5f));
        close.gameObject.AddComponent<Button>().onClick.AddListener(() => { MenuSound.Click(); Close(); });
        var x = K.Text(close.transform, "×", 40, K.Cream, K.Font.Body, TextAlignmentOptions.Center); K.Fill(x.rectTransform); x.rectTransform.offsetMin = new Vector2(0, 3);

        var foot = K.Text(root.transform, Loc.T("Esc — закрыть   ·   C — гардероб: купленное можно надеть где угодно", "Esc — close   ·   C — wardrobe: wear what you bought anywhere"),
                          17, new Color(1, 1, 1, 0.6f), K.Font.Body, TextAlignmentOptions.Center);
        K.Place(foot.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 38), new Vector2(1400, 30), new Vector2(0.5f, 0.5f));

        root.SetActive(false);
    }

    static RectTransform Page(RectTransform book, float x)
    {
        var p = K.Img("Page", book, MurasTheme.S("book_page"), K.Paper); p.type = Image.Type.Tiled;
        K.Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, 0), new Vector2(770, 846), new Vector2(0.5f, 0.5f));
        return p.rectTransform;
    }

    void Refresh()
    {
        if (leftC == null) return;
        foreach (Transform c in leftC) Destroy(c.gameObject);
        foreach (Transform c in rightC) Destroy(c.gameObject);
        medal = null;

        // ---- левая страница: шапка
        var title = K.Text(leftC, traderMode ? "Базар" : "Гардероб", 46, K.Ink, K.Font.Head, TextAlignmentOptions.TopLeft);
        K.Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, -4), new Vector2(420, 60), new Vector2(0, 1));
        var sub = K.Text(leftC, traderMode ? Loc.T("Лавка торговца Асана", "Trader Asan's stall") : Loc.T("Надевай то, что купил", "Wear what you own"),
                         19, new Color(K.Ink.r, K.Ink.g, K.Ink.b, 0.6f), K.Font.Body, TextAlignmentOptions.TopLeft);
        K.Place(sub.rectTransform, new Vector2(0.5f, 1), new Vector2(-338, -60), new Vector2(420, 28), new Vector2(0, 1));

        // баланс опыта
        var bal = K.Img("Balance", leftC, MurasTheme.S("plate"), K.Gold); bal.type = Image.Type.Sliced;
        K.Place(bal.rectTransform, new Vector2(0.5f, 1), new Vector2(340, -8), new Vector2(200, 66), new Vector2(1, 1));
        var bt = K.Text(bal.transform, "<size=60%>" + Loc.T("ТАЖРЫЙБА · ОПЫТ", "ТАЖРЫЙБА · XP") + "</size>\n<b>" + ShopCatalog.Balance + " XP</b>", 28, K.Ink, K.Font.Head, TextAlignmentOptions.Center);
        K.Fill(bt.rectTransform); bt.lineSpacing = -14f;

        var orn = K.Img("Ornament", leftC, MurasTheme.S("hover_line"), K.Gold);
        K.Place(orn.rectTransform, new Vector2(0.5f, 1), new Vector2(-344, -96), new Vector2(690, 30), new Vector2(0, 1));

        // Асан и его приветствие
        float top = -140f;
        if (traderMode)
        {
            var ring = K.Img("PortraitRing", leftC, MurasTheme.S("circle"), K.PaperDark);
            K.Place(ring.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, top), new Vector2(72, 72), new Vector2(0, 1));
            var spr = Resources.Load<Sprite>("MURAS/ui_portrait_asan");
            if (spr != null)
            {
                var pic = K.Img("Portrait", ring.transform, spr, Color.white); pic.preserveAspect = true;
                K.Fill(pic.rectTransform); pic.rectTransform.offsetMin = new Vector2(4, 4); pic.rectTransform.offsetMax = new Vector2(-4, -4);
            }
            var g = K.Text(leftC, "<b>Асан:</b> «" + greeting + "»", 18, K.Ink, K.Font.Body, TextAlignmentOptions.MidlineLeft);
            g.textWrappingMode = TextWrappingModes.Normal; g.fontStyle = FontStyles.Italic;
            K.Place(g.rectTransform, new Vector2(0.5f, 1), new Vector2(-254, top), new Vector2(594, 72), new Vector2(0, 1));
            top -= 88f;
        }

        // фильтры
        float cx = 0f;
        Chip(ref cx, top, Loc.T("Баары", "All"), filter == null, null);
        Chip(ref cx, top, "Кийим", filter == ShopCatalog.Kind.Outfit, ShopCatalog.Kind.Outfit);
        Chip(ref cx, top, "Баш кийим", filter == ShopCatalog.Kind.Hat, ShopCatalog.Kind.Hat);
        Chip(ref cx, top, "Жөндөм", filter == ShopCatalog.Kind.Perk, ShopCatalog.Kind.Perk);
        Chip(ref cx, top, "Дос", filter == ShopCatalog.Kind.Companion, ShopCatalog.Kind.Companion);
        top -= 56f;

        var list = ShopCatalog.Items.FindAll(i => filter == null || i.kind == filter.Value);
        if (selected == null || !list.Exists(i => i.id == selected)) selected = list.Count > 0 ? list[0].id : null;

        // товары: 2 столбца строк-карточек
        const float rw = 334f, rh = 62f, gx = 12f, gy = 8f;
        int maxRows = Mathf.FloorToInt((780f + top - (traderMode ? 70f : 0f)) / (rh + gy));
        for (int k = 0; k < list.Count; k++)
        {
            var it = list[k];
            int c = k % 2, r = k / 2;
            if (r >= maxRows) break;
            Row(it, new Vector2(-340 + c * (rw + gx), top - r * (rh + gy)), new Vector2(rw, rh));
        }

        if (traderMode)
            K.PaperButton(leftC, new Vector2(0.5f, 0), new Vector2(-340, 6), new Vector2(330, 54), new Vector2(0, 0),
                          "Сатуу  <size=80%>" + Loc.T("продать из капчыка", "sell from the bag"), K.Green, K.Cream,
                          () => { Close(); MurasNotebook.Open(MurasNotebook.Tab.Bag, true); });

        // ---- правая страница: карточка товара
        var sel = selected != null ? ShopCatalog.Get(selected) : null;
        if (sel != null) Card(sel);
    }

    void Chip(ref float x, float y, string label, bool on, ShopCatalog.Kind? kind)
    {
        var chip = K.Img("Chip", leftC, MurasTheme.S("plate"), on ? K.Terracotta : K.PaperDark);
        chip.type = Image.Type.Sliced; chip.raycastTarget = true;
        var t = K.Text(chip.transform, label, 18, on ? K.Cream : K.Ink, K.Font.Body, TextAlignmentOptions.Center);
        float w = Mathf.Max(70f, t.GetPreferredValues(label, 1000, 40).x + 30f);
        K.Place(chip.rectTransform, new Vector2(0.5f, 1), new Vector2(-340 + x, y), new Vector2(w, 40), new Vector2(0, 1));
        K.Fill(t.rectTransform);
        chip.gameObject.AddComponent<Button>().onClick.AddListener(() => { MurasUI.Play("tile_turn", 0.3f, 1.4f); filter = kind; Refresh(); });
        x += w + 10f;
    }

    void Row(ShopCatalog.Item it, Vector2 pos, Vector2 size)
    {
        bool owned = ShopCatalog.Owns(it.id), equipped = owned && ShopCatalog.IsEquipped(it), sel = it.id == selected;
        var row = K.Img("Row_" + it.id, leftC, MurasTheme.S("plate"), sel ? K.Gold : K.PaperDark);
        row.type = Image.Type.Sliced; row.raycastTarget = true;
        K.Place(row.rectTransform, new Vector2(0.5f, 1), pos, size, new Vector2(0, 1));
        string id = it.id;
        row.gameObject.AddComponent<Button>().onClick.AddListener(() => { selected = id; MurasUI.Play("tile_turn", 0.3f, 1.3f); Refresh(); });

        var dot = K.Img("Swatch", row.transform, MurasTheme.S("circle"), it.swatch);
        K.Place(dot.rectTransform, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(36, 36), new Vector2(0, 0.5f));
        var name = K.Text(row.transform, it.nameKy, 22, K.Ink, K.Font.Head, TextAlignmentOptions.MidlineLeft);
        K.Place(name.rectTransform, new Vector2(0, 0.5f), new Vector2(64, 7), new Vector2(170, 28), new Vector2(0, 0.5f));
        name.enableAutoSizing = true; name.fontSizeMin = 15; name.fontSizeMax = 22;
        var kind = K.Text(row.transform, Loc.T(it.nameRu, it.nameEn), 14, new Color(K.Ink.r, K.Ink.g, K.Ink.b, 0.6f), K.Font.Body, TextAlignmentOptions.MidlineLeft);
        K.Place(kind.rectTransform, new Vector2(0, 0.5f), new Vector2(64, -13), new Vector2(170, 18), new Vector2(0, 0.5f));
        kind.enableAutoSizing = true; kind.fontSizeMin = 11; kind.fontSizeMax = 14;

        string st; Color sc;
        if (equipped) { st = Loc.T("надето", "worn"); sc = K.Green; }
        else if (owned) { st = Loc.T("твоё", "yours"); sc = new Color(K.Ink.r, K.Ink.g, K.Ink.b, 0.7f); }
        else { st = it.price + " XP"; sc = ShopCatalog.Balance >= it.price ? K.Terracotta : new Color(K.Ink.r, K.Ink.g, K.Ink.b, 0.45f); }
        var s = K.Text(row.transform, st, 19, sc, K.Font.Head, TextAlignmentOptions.MidlineRight);
        K.Place(s.rectTransform, new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(110, 30), new Vector2(1, 0.5f));
    }

    void Card(ShopCatalog.Item it)
    {
        bool owned = ShopCatalog.Owns(it.id), equipped = owned && ShopCatalog.IsEquipped(it);
        bool wearable = it.kind == ShopCatalog.Kind.Outfit || it.kind == ShopCatalog.Kind.Hat;
        Color kc = KindColors[(int)it.kind];

        // медальон: цвет товара + монограмма
        var holder = K.Rect("MedalHolder", rightC);
        K.Place(holder, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(240, 240), new Vector2(0.5f, 1));
        medal = K.Rect("Medal", holder); K.Place(medal, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 240), new Vector2(0.5f, 0.5f));
        var ringO = K.Img("Ring", medal, MurasTheme.S("circle"), K.Gold); K.Fill(ringO.rectTransform);
        var ringI = K.Img("Inner", medal, MurasTheme.S("circle"), it.swatch); K.Fill(ringI.rectTransform);
        ringI.rectTransform.offsetMin = new Vector2(12, 12); ringI.rectTransform.offsetMax = new Vector2(-12, -12);
        bool light = it.swatch.r * 0.3f + it.swatch.g * 0.59f + it.swatch.b * 0.11f > 0.6f;
        var mono = K.Text(medal, it.nameKy.Substring(0, 1), 120, light ? K.Ink : K.Cream, K.Font.Logo, TextAlignmentOptions.Center);
        K.Fill(mono.rectTransform); mono.rectTransform.offsetMin = new Vector2(0, 8);
        if (it.colors != null)
        {
            // палитра одежды под медальоном
            float px = -((it.colors.Length - 1) * 30f) / 2f;
            for (int i = 0; i < it.colors.Length; i++)
            {
                var d = K.Img("Color", rightC, MurasTheme.S("circle"), it.colors[i]);
                K.Place(d.rectTransform, new Vector2(0.5f, 1), new Vector2(px + i * 30f, -272), new Vector2(22, 22), new Vector2(0.5f, 0.5f));
            }
        }

        float y = -300f;
        var cat = K.Text(rightC, ShopCatalog.KindName(it.kind).ToUpper(), 15, kc, K.Font.Bold, TextAlignmentOptions.TopLeft);
        K.Place(cat.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, y), new Vector2(680, 24), new Vector2(0, 1)); y -= 26f;

        string wid = ItemWord.TryGetValue(it.id, out string w) ? w : null;
        bool audio = wid != null && Vocab.Known(wid) && WordAudio.Has(wid);
        var nm = K.Text(rightC, it.nameKy, 54, K.Ink, K.Font.Head, TextAlignmentOptions.TopLeft);
        nm.enableAutoSizing = true; nm.fontSizeMin = 30; nm.fontSizeMax = 54;
        K.Place(nm.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, y), new Vector2(600, 66), new Vector2(0, 1));
        if (audio)
        {
            float tw = Mathf.Min(600f, nm.GetPreferredValues(it.nameKy, 600, 66).x);
            var sp = K.Img("Speak", rightC, MurasTheme.S("circle"), K.Terracotta); sp.raycastTarget = true;
            K.Place(sp.rectTransform, new Vector2(0.5f, 1), new Vector2(-340 + tw + 16, y - 6), new Vector2(50, 50), new Vector2(0, 1));
            var ic = K.Img("Icon", sp.transform, MurasTheme.S("speaker"), K.Cream);
            K.Place(ic.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(1, 0), new Vector2(28, 28), new Vector2(0.5f, 0.5f));
            sp.gameObject.AddComponent<Button>().onClick.AddListener(() => WordAudio.Play(wid));
        }
        y -= 66f;
        var tr = K.Text(rightC, Loc.T(it.nameRu, it.nameEn), 25, K.Terracotta, K.Font.Bold, TextAlignmentOptions.TopLeft);
        K.Place(tr.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, y), new Vector2(680, 34), new Vector2(0, 1)); y -= 46f;

        var o = K.Img("Ornament", rightC, MurasTheme.S("hover_line"), K.Gold);
        K.Place(o.rectTransform, new Vector2(0.5f, 1), new Vector2(-344, y), new Vector2(560, 28), new Vector2(0, 1)); y -= 40f;

        y = Para(Loc.T(it.descRu, it.descEn), 21, K.Ink, y);
        if (Notes.TryGetValue(it.id, out var note))
        {
            y -= 14f;
            var h = K.Text(rightC, "МАДАНИЯТ  ·  " + Loc.T("КУЛЬТУРА", "CULTURE"), 15, K.Gold, K.Font.Bold, TextAlignmentOptions.TopLeft);
            K.Place(h.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, y), new Vector2(680, 24), new Vector2(0, 1)); y -= 26f;
            Para(Loc.T(note[0], note[1]), 19, new Color(K.Ink.r, K.Ink.g, K.Ink.b, 0.85f), y);
        }

        // ---- низ: сообщение, цена, кнопка
        toastText = K.Text(rightC, "", 19, K.Ink, K.Font.Bold, TextAlignmentOptions.BottomLeft);
        toastText.textWrappingMode = TextWrappingModes.Normal;
        K.Place(toastText.rectTransform, new Vector2(0.5f, 0), new Vector2(-340, 80), new Vector2(680, 50), new Vector2(0, 0));

        string status, btn; Color statusCol; bool interactable = true;
        if (!owned)
        {
            status = it.price + " XP";
            statusCol = ShopCatalog.Balance >= it.price ? K.Terracotta : new Color(K.Ink.r, K.Ink.g, K.Ink.b, 0.5f);
            btn = traderMode ? "Сатып ал  <size=80%>" + Loc.T("Купить", "Buy") : "<size=80%>" + Loc.T("Купить — у Асана", "Buy at Asan's");
            interactable = traderMode;
        }
        else if (wearable)
        {
            status = Loc.T("Твоё", "Yours"); statusCol = equipped ? K.Green : K.Ink;
            btn = equipped ? "Кийилген  <size=80%>" + Loc.T("Надето", "Worn") : "Кий  <size=80%>" + Loc.T("Надеть", "Wear");
            interactable = !equipped;
        }
        else
        {
            bool on = ShopCatalog.IsActive(it.id);
            status = on ? Loc.T("Активно", "Active") : Loc.T("Выключено", "Off");
            statusCol = on ? K.Green : new Color(K.Ink.r, K.Ink.g, K.Ink.b, 0.6f);
            btn = it.kind == ShopCatalog.Kind.Companion
                ? (on ? "Үйгө  <size=80%>" + Loc.T("Отпустить", "Send home") : "Чакыр  <size=80%>" + Loc.T("Позвать", "Call"))
                : (on ? "Өчүр  <size=80%>" + Loc.T("Выключить", "Turn off") : "Күйгүз  <size=80%>" + Loc.T("Включить", "Turn on"));
        }
        var stt = K.Text(rightC, status, 34, statusCol, K.Font.Head, TextAlignmentOptions.MidlineLeft);
        K.Place(stt.rectTransform, new Vector2(0.5f, 0), new Vector2(-340, 10), new Vector2(300, 56), new Vector2(0, 0));
        var b = K.PaperButton(rightC, new Vector2(0.5f, 0), new Vector2(340, 10), new Vector2(300, 58), new Vector2(1, 0), btn,
                              interactable ? K.Terracotta : K.PaperDark, interactable ? K.Cream : new Color(K.Ink.r, K.Ink.g, K.Ink.b, 0.6f), () => Click(it));
        b.interactable = interactable;
    }

    float Para(string s, float size, Color col, float y)
    {
        var t = K.Text(rightC, s, size, col, K.Font.Body, TextAlignmentOptions.TopLeft);
        t.textWrappingMode = TextWrappingModes.Normal;
        float h = t.GetPreferredValues(s, 660, 1000).y + 4f;
        K.Place(t.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, y), new Vector2(660, h), new Vector2(0, 1));
        return y - h;
    }
}
