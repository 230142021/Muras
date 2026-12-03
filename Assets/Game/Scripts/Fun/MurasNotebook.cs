using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// «Жол дептери» — путевой дневник путника: одна раскрытая кожаная книга вместо отдельных окон.
/// Закладки справа (как в Potion Craft): Капчык (I / Tab), Сөздүк (J), Айыл картасы (M), «Манас», Сыйлыктар.
/// Каждая вкладка устроена как этнографический альбом (Zelda / Genshin): слева сетка, справа — карточка изучения:
/// крупное слово по-кыргызски + озвучка, перевод и короткая культурная справка.
/// </summary>
public class MurasNotebook : MonoBehaviour, IModal
{
    public enum Tab { Bag, Words, Map, Epic, Awards }

    public static MurasNotebook Instance { get; private set; }
    public static bool IsOpenNow => Instance != null && Instance.open;

    // ------------------------------------------------------------------ цвета
    static readonly Color Ink = new Color32(44, 34, 30, 255);
    static readonly Color Paper = new Color32(246, 238, 222, 255);
    static readonly Color PaperDark = new Color32(232, 219, 194, 255);
    static readonly Color Terracotta = new Color32(181, 69, 47, 255);
    static readonly Color Gold = new Color32(201, 161, 74, 255);
    static readonly Color Green = new Color32(94, 140, 58, 255);
    static readonly Color Cream = new Color32(250, 244, 232, 255);

    static readonly Color[] TabColors =
    {
        new Color32(181, 69, 47, 255),   // Капчык — терракота
        new Color32(190, 146, 58, 255),  // Сөздүк — золото
        new Color32(86, 130, 58, 255),   // Карта — зелёный
        new Color32(62, 90, 140, 255),   // Манас — индиго
        new Color32(122, 74, 126, 255),  // Сыйлыктар — сливовый
    };

    // ------------------------------------------------------------------ культурные справки к предметам
    static readonly Dictionary<string, string[]> Notes = new Dictionary<string, string[]>
    {
        { "lantern", new[] { "В юртах и на стоянках раньше светили чыраком — маленьким масляным светильником из глины или металла.", "Yurts and camps used to be lit by a chyrak — a small oil lamp of clay or metal." } },
        { "alma", new[] { "Тянь-Шань — родина дикой яблони Сиверса, от которой произошли садовые яблоки всего мира.", "The Tian Shan is the home of the wild Sievers apple, the ancestor of the world's orchard apples." } },
        { "boorsok", new[] { "Боорсок жарят к каждому празднику и первым ставят на дасторкон: гостя всегда встречают с боорсоком.", "Boorsok is fried for every celebration and put on the dastorkon first: a guest is always met with boorsok." } },
        { "nan", new[] { "Хлеб у кыргызов священен: лепёшку не кладут вверх дном и не режут ножом, а ломают руками.", "Bread is sacred to the Kyrgyz: a flatbread is never put upside down and is broken by hand, not cut." } },
        { "kymyz", new[] { "Кымыз готовят летом на жайлоо: кобылье молоко бродит в кожаном сосуде — чаначе.", "Kymyz is made in summer on the jailoo: mare's milk ferments in a leather vessel — a chanach." } },
        { "monko", new[] { "Горная форель живёт только в чистых холодных реках — если она есть, значит, вода хорошая.", "Mountain trout live only in clean cold rivers — if there is trout, the water is good." } },
        { "chabak", new[] { "Чабак — рыба Иссык-Куля: на берегу озера его продают копчёным и сушёным.", "Chebak is the fish of Issyk-Kul: on the lake shore it is sold smoked and dried." } },
        { "altyn", new[] { "В айыле говорят: кто поймает золотую форель, к тому придёт удача.", "In the village they say: whoever catches a golden trout will be lucky." } },
        { "feather", new[] { "Бүркүтчү берегут своих беркутов как членов семьи, а искусство охоты передают от отца к сыну.", "Eagle hunters treat their eagles as family and pass the craft from father to son." } },
        { "chuko", new[] { "Чүкө — бараньи косточки. У каждой четыре стороны: алчы, таа, чик и бүк. В них играют веками.", "Chükö are sheep knucklebones with four sides: alchy, taa, chik and bük. They have been played for centuries." } },
        { "kulakchyn", new[] { "Новое слово из старых корней: «кулак» по-кыргызски — ухо.", "A new word from old roots: «kulak» means ear in Kyrgyz." } },
        { "chaka", new[] { "Вода для чая и казана нужна каждый день, поэтому к реке ходят с утра, пока вода самая чистая.", "Water for tea and the kazan is needed every day, so people go to the river in the morning while it is cleanest." } },
        { "otun", new[] { "В горах мало леса, поэтому в очаге юрты жгли и сухой навоз — тезек.", "Wood is scarce in the mountains, so dried dung — tezek — was also burned in the yurt hearth." } },
        { "felt", new[] { "Войлок (кийиз) валяют всей семьёй: раскладывают шерсть, поливают горячей водой и долго катают.", "Felt (kiyiz) is made by the whole family: wool is laid out, soaked with hot water and rolled for a long time." } },
        { "beshbarmak", new[] { "Главное праздничное блюдо: самому уважаемому гостю подают голову барана, а мясо едят руками.", "The main festive dish: the most honoured guest gets the sheep's head, and the meat is eaten by hand." } },
        { "et", new[] { "Барана на праздник режут с благословением — батой, и мясом делятся с соседями.", "A sheep for a feast is slaughtered with a blessing — bata — and the meat is shared with neighbours." } },
        { "un", new[] { "Из муки делают камыр — тесто для бешбармака, боорсоков и лепёшек.", "Flour becomes kamyr — the dough for beshbarmak, boorsok and flatbread." } },
        { "piyaz", new[] { "Лук тушат в бульоне — получается чык, которым поливают бешбармак.", "Onion is stewed in broth to make chyk, the sauce poured over beshbarmak." } },
        { "tush_kiyiz", new[] { "Түш кийиз вышивают годами, часто как часть приданого, и вешают на почётное место — төр.", "A tush kiyiz takes years to embroider, often as part of a dowry, and hangs on the place of honour — the tör." } },
        { "ala_kiyiz", new[] { "Цветную шерсть вкатывают прямо в войлок, поэтому узор и основа ала кийиза — одно целое.", "Coloured wool is rolled right into the felt, so the pattern and base of an ala kiyiz are one piece." } },
        { "shyrdak_big", new[] { "Шырдак сшивают из двух войлоков разного цвета так, что ни один кусок не пропадает. С 2012 года он в списке ЮНЕСКО.", "A shyrdak is sewn from two felts of different colours so no piece is wasted. It is on a UNESCO list since 2012." } },
    };

    // предмет → слово словаря (для озвучки и латиницы)
    static readonly Dictionary<string, string> ItemWord = new Dictionary<string, string>
    {
        { "felt", "kiyiz" }, { "tush_kiyiz", "tushkiyiz" }, { "shyrdak_big", "shyrdak" }, { "feather", "burkut" },
    };

    // ------------------------------------------------------------------ состояние
    GameObject canvas, root;
    RectTransform book, leftC, rightC, spreadC, tabsRoot;
    readonly List<(Image img, RectTransform rt, Tab tab)> tabs = new List<(Image, RectTransform, Tab)>();
    bool open, sellMode;
    Tab tab = Tab.Bag;
    string selItem, selWord;
    int selChapter;
    Inventory.Kind? bagFilter;
    Vocab.Cat wordCat = Vocab.Cat.Salam;
    RectTransform bobIcon;
    RenderTexture mapRT;
    TMP_Text buffLine;
    readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
    TMP_FontAsset fHead, fBody, fBold;

    // ------------------------------------------------------------------ запуск
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        if (s.name == PauseMenu.MenuScene || FindAnyObjectByType<MurasNotebook>() != null) return;
        new GameObject("MurasNotebook").AddComponent<MurasNotebook>();
    }

    void Awake() => Instance = this;

    void Start()
    {
        Build();
        Loc.Changed += Rebuild;
        Inventory.Changed += RefreshIfOpen;
        Vocab.Changed += RefreshIfOpen;
        Achievements.Changed += RefreshIfOpen;
    }

    void OnDestroy()
    {
        Loc.Changed -= Rebuild; Inventory.Changed -= RefreshIfOpen; Vocab.Changed -= RefreshIfOpen; Achievements.Changed -= RefreshIfOpen;
        if (open) { Modal.Close(this); if (!PauseMenu.IsPaused) Time.timeScale = 1f; }
        if (mapRT != null) { mapRT.Release(); Destroy(mapRT); }
    }

    /// <summary>Открыть дневник на нужной вкладке (sell — у торговца, можно продавать).</summary>
    public static void Open(Tab t, bool sell = false)
    {
        if (Instance == null) return;
        Instance.OpenTab(t, sell);
    }

    void Update()
    {
        if (bobIcon != null)
        {
            float t = Time.unscaledTime;
            bobIcon.anchoredPosition = new Vector2(0f, Mathf.Sin(t * 1.6f) * 6f);
            bobIcon.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.9f) * 3f);
        }
        if (buffLine != null)
        {
            float left = PlayerBuff.SecondsLeft;
            buffLine.text = left > 0.5f ? Loc.T("Бодрость: ", "Energy: ") + "<b>" + PlayerBuff.Source + "</b>  " + Mathf.CeilToInt(left) + Loc.T(" с", " s") : "";
        }

        if (VillageMenu.Active) return;
        Tab? want = null;
        if (DemoInput.Down(KeyCode.I) || DemoInput.Down(KeyCode.Tab)) want = Tab.Bag;
        else if (DemoInput.Down(KeyCode.J)) want = Tab.Words;
        else if (DemoInput.Down(KeyCode.M)) want = Tab.Map;
        if (want == null) return;
        if (open)
        {
            if (tab == want.Value) Close();
            else SwitchTab(want.Value);
        }
        else if (Modal.Free) OpenTab(want.Value, false);
    }

    void OpenTab(Tab t, bool sell)
    {
        sellMode = sell || ShopTrader.PlayerNear;
        if (!open)
        {
            open = true;
            Modal.Open(this);
            root.SetActive(true);
            Time.timeScale = 0f;
            MurasUI.Play("tile_turn", 0.6f, 0.9f);
        }
        SwitchTab(t);
    }

    void SwitchTab(Tab t)
    {
        if (tab != t) MurasUI.Play("tile_turn", 0.45f, 1.15f);
        tab = t;
        Refresh();
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        root.SetActive(false);
        Modal.Close(this);
        bobIcon = null;
        if (!PauseMenu.IsPaused) Time.timeScale = 1f;
    }

    public void CloseModal() => Close();

    void RefreshIfOpen() { if (open) Refresh(); }

    void Rebuild()
    {
        bool was = open;
        if (canvas != null) Destroy(canvas);
        Build();
        if (was) { root.SetActive(true); Refresh(); }
    }

    // ================================================================== каркас книги
    void Build()
    {
        fHead = MurasTheme.HeadingFont; fBody = MurasTheme.BodyFont; fBold = MurasTheme.BodyBoldFont ?? fBody;

        canvas = MurasUI.Canvas("NotebookCanvas", transform, 455);
        new GameObject("__MurasStyled").transform.SetParent(canvas.transform, false);

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        Fill((RectTransform)root.transform);
        var dim = Img("Dim", root.transform, null, new Color(0.04f, 0.03f, 0.02f, 0.62f)); Fill(dim.rectTransform); dim.raycastTarget = true;
        var vig = Img("Vignette", root.transform, MurasTheme.S("vignette"), new Color(0, 0, 0, 0.5f)); Fill(vig.rectTransform);

        book = Rect("Book", root.transform, new Vector2(0.5f, 0.5f), new Vector2(-40, 6), new Vector2(1600, 900));

        // закладки — под обложкой, торчат справа
        tabsRoot = Rect("Tabs", book, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 900));
        tabs.Clear();
        string[] kg = { "Капчык", "Сөздүк", "Карта", "Манас", "Сыйлык" };
        string[] tr = { Loc.T("Сумка", "Bag"), Loc.T("Словарь", "Words"), Loc.T("Карта айыла", "Village map"), Loc.T("Эпос", "Epic"), Loc.T("Награды", "Awards") };
        string[] keys = { "I", "J", "M", "", "" };
        for (int i = 0; i < 5; i++)
        {
            Tab t = (Tab)i;
            var tImg = Img("Tab_" + t, tabsRoot, MurasTheme.S("bookmark"), TabColors[i]);
            tImg.type = Image.Type.Sliced; tImg.raycastTarget = true;
            var trt = tImg.rectTransform; trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f); trt.pivot = new Vector2(0f, 0.5f);
            trt.anchoredPosition = new Vector2(740, 210 - i * 96); trt.sizeDelta = new Vector2(230, 76);
            var b = tImg.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { if (tab != t) SwitchTab(t); });
            var lab = Txt(trt, "<b>" + kg[i] + "</b>\n<size=70%><alpha=#D0>" + tr[i] + (keys[i] != "" ? "  ·  " + keys[i] : ""), 21, Cream, fHead, TextAlignmentOptions.MidlineLeft);
            Fill(lab.rectTransform); lab.rectTransform.offsetMin = new Vector2(78, 0); lab.rectTransform.offsetMax = new Vector2(-40, 0);
            lab.lineSpacing = -12f;
            tabs.Add((tImg, trt, t));
        }

        var cover = Img("Cover", book, MurasTheme.S("book_cover"), Color.white);
        cover.type = Image.Type.Tiled; cover.raycastTarget = true; Fill(cover.rectTransform);

        // страницы
        var lp = Page("LeftPage", new Vector2(-386, 0));
        var rp = Page("RightPage", new Vector2(386, 0));
        var g1 = Img("GutterL", lp, MurasTheme.S("page_gutter"), Color.white);
        g1.rectTransform.anchorMin = new Vector2(1, 0); g1.rectTransform.anchorMax = new Vector2(1, 1); g1.rectTransform.pivot = new Vector2(1, 0.5f);
        g1.rectTransform.sizeDelta = new Vector2(70, -16); g1.rectTransform.localScale = new Vector3(-1, 1, 1); g1.rectTransform.anchoredPosition = new Vector2(-70, 0);
        var g2 = Img("GutterR", rp, MurasTheme.S("page_gutter"), Color.white);
        g2.rectTransform.anchorMin = new Vector2(0, 0); g2.rectTransform.anchorMax = new Vector2(0, 1); g2.rectTransform.pivot = new Vector2(0, 0.5f);
        g2.rectTransform.sizeDelta = new Vector2(70, -16);

        leftC = Rect("LeftContent", lp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 780));
        rightC = Rect("RightContent", rp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 780));
        spreadC = Rect("SpreadContent", book, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1520, 820));

        // закрыть
        var close = Img("Close", book, MurasTheme.S("circle"), Terracotta);
        close.raycastTarget = true;
        var crt = close.rectTransform; crt.anchorMin = crt.anchorMax = new Vector2(1, 1); crt.anchoredPosition = new Vector2(-6, -6); crt.sizeDelta = new Vector2(56, 56);
        close.gameObject.AddComponent<Button>().onClick.AddListener(() => { MenuSound.Click(); Close(); });
        var x = Txt(crt, "×", 40, Cream, fBody, TextAlignmentOptions.Center); Fill(x.rectTransform); x.rectTransform.offsetMin = new Vector2(0, 3);

        var hint = Txt((RectTransform)root.transform, Loc.T("I · Tab — капчык   ·   J — сөздүк   ·   M — карта   ·   Esc — закрыть",
                                                           "I · Tab — bag   ·   J — words   ·   M — map   ·   Esc — close"), 17, new Color(1, 1, 1, 0.6f), fBody, TextAlignmentOptions.Center);
        var hrt = hint.rectTransform; hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0); hrt.anchoredPosition = new Vector2(-40, 38); hrt.sizeDelta = new Vector2(1400, 30);

        root.SetActive(false);
    }

    RectTransform Page(string name, Vector2 pos)
    {
        var p = Img(name, book, MurasTheme.S("book_page"), Paper);
        p.type = Image.Type.Tiled;
        var rt = p.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(770, 846);
        return rt;
    }

    // ================================================================== содержимое
    void Refresh()
    {
        if (leftC == null) return;
        Clear(leftC); Clear(rightC); Clear(spreadC);
        bobIcon = null; buffLine = null;
        for (int i = 0; i < tabs.Count; i++)
        {
            bool on = tabs[i].tab == tab;
            tabs[i].rt.sizeDelta = new Vector2(on ? 262 : 230, on ? 82 : 76);
            tabs[i].img.color = on ? TabColors[i] : Color.Lerp(TabColors[i], new Color(0.25f, 0.2f, 0.17f), 0.35f);
        }
        bool spread = tab == Tab.Map;
                leftC.gameObject.SetActive(!spread); rightC.gameObject.SetActive(!spread); spreadC.gameObject.SetActive(spread);

        switch (tab)
        {
            case Tab.Bag: BagTab(); break;
            case Tab.Words: WordsTab(); break;
            case Tab.Map: MapTab(); break;
            case Tab.Epic: EpicTab(); break;
            case Tab.Awards: AwardsTab(); break;
        }
    }

    // ------------------------------------------------------------------ Капчык
    void BagTab()
    {
        int found = 0; foreach (var it in Inventory.Items) if (Inventory.Count(it.id) > 0) found++;
        Header(leftC, "Капчык", Loc.T("Сумка путника", "The traveller's bag"), found + " / " + Inventory.Items.Count);

        // фильтры
        float cx = 0f;
        Chip(leftC, ref cx, Loc.T("Баары", "All"), bagFilter == null, () => { bagFilter = null; Refresh(); });
        Chip(leftC, ref cx, Loc.T("Тамак", "Food"), bagFilter == Inventory.Kind.Food, () => { bagFilter = Inventory.Kind.Food; Refresh(); });
        Chip(leftC, ref cx, Loc.T("Балык", "Fish"), bagFilter == Inventory.Kind.Fish, () => { bagFilter = Inventory.Kind.Fish; Refresh(); });
        Chip(leftC, ref cx, Loc.T("Буюмдар", "Things"), bagFilter == Inventory.Kind.Keepsake, () => { bagFilter = Inventory.Kind.Keepsake; Refresh(); });
        Chip(leftC, ref cx, Loc.T("Шайман", "Tools"), bagFilter == Inventory.Kind.Tool, () => { bagFilter = Inventory.Kind.Tool; Refresh(); });

        var list = new List<Inventory.Item>();
        foreach (var it in Inventory.Items) if (bagFilter == null || it.kind == bagFilter.Value) list.Add(it);
        // сначала найденные
        list.Sort((a, b) => (Inventory.Count(b.id) > 0).CompareTo(Inventory.Count(a.id) > 0));
        if (selItem == null || Inventory.Get(selItem) == null || !list.Exists(i => i.id == selItem))
            selItem = list.Count > 0 ? list[0].id : null;

        const int cols = 6; const float s = 102f, gap = 13f;
        for (int k = 0; k < list.Count; k++)
        {
            var it = list[k];
            int c = k % cols, r = k / cols;
            Vector2 pos = new Vector2(-340 + c * (s + gap), -206 - r * (s + gap));
            Slot(leftC, pos, s, it.id, Inventory.Count(it.id), it.id == selItem, () => { selItem = it.id; MurasUI.Play("tile_turn", 0.35f, 1.3f); Refresh(); });
        }

        buffLine = Txt(leftC, "", 18, Terracotta, fBody, TextAlignmentOptions.BottomLeft);
        Place(buffLine.rectTransform, new Vector2(0.5f, 0), new Vector2(-340, 4), new Vector2(680, 30), new Vector2(0, 0));

        // карточка
        var sel = selItem != null ? Inventory.Get(selItem) : null;
        if (sel == null) { Empty(rightC, Loc.T("Капчык пока пуст", "The bag is empty")); return; }
        int count = Inventory.Count(sel.id);
        bool have = count > 0;
        string wid = ItemWord.TryGetValue(sel.id, out string w) ? w : sel.id;
        var word = Vocab.Get(wid);

        StudyIcon(rightC, Icon(sel.id), have);
        string name = have ? sel.ky : "? ? ?";
        NameLine(rightC, name, have && WordAudio.Has(wid) ? wid : null, -300);
        float y = -378f;
        if (have)
        {
            if (word != null) { Line(rightC, "[ " + word.latin + " ]", 18, new Color(Ink.r, Ink.g, Ink.b, 0.55f), fBody, ref y, 28, FontStyles.Italic); }
            Line(rightC, Loc.T(sel.ru, sel.en), 26, Terracotta, fBold, ref y, 40);
        }
        else Line(rightC, Loc.T("Табыла элек · ещё не найдено", "Табыла элек · not found yet"), 22, new Color(Ink.r, Ink.g, Ink.b, 0.6f), fBody, ref y, 36, FontStyles.Italic);
        Ornament(rightC, ref y);

        if (Notes.TryGetValue(sel.id, out var note))
        {
            Line(rightC, "МАДАНИЯТ  ·  " + Loc.T("КУЛЬТУРА", "CULTURE"), 15, Gold, fBold, ref y, 26);
            Line(rightC, have ? Loc.T(note[0], note[1]) : Loc.T("Найди этот предмет в айыле, чтобы узнать о нём больше.", "Find this item in the village to learn more about it."),
                 21, Ink, fBody, ref y, 0, FontStyles.Normal, 640, true);
            y -= 18f;
        }
        if (have)
        {
            Line(rightC, "ПАЙДАСЫ  ·  " + Loc.T("ПОЛЬЗА", "USE"), 15, Gold, fBold, ref y, 26);
            Line(rightC, Loc.T(sel.descRu, sel.descEn), 19, new Color(Ink.r, Ink.g, Ink.b, 0.85f), fBody, ref y, 0, FontStyles.Normal, 640, true);

            var cnt = Txt(rightC, Loc.T("В капчыке: ", "In the bag: ") + "<b>" + count + "</b>", 19, Ink, fBody, TextAlignmentOptions.MidlineLeft);
            Place(cnt.rectTransform, new Vector2(0.5f, 0), new Vector2(-340, 26), new Vector2(300, 40), new Vector2(0, 0));

            float bx = 340f;
            if (sel.sell > 0)
            {
                string lbl = sellMode ? "Сат  <size=80%>+" + sel.sell + " XP" : "<size=80%>" + Loc.T("Продать — у Асана", "Sell at Asan's");
                var sb = PaperButton(rightC, new Vector2(bx, -370), new Vector2(sellMode ? 190 : 230, 54), lbl, sellMode ? Gold : PaperDark, sellMode ? Ink : new Color(Ink.r, Ink.g, Ink.b, 0.6f),
                                     () => { if (sellMode && Inventory.Sell(sel.id)) { MurasUI.Play("coin", 0.7f); Refresh(); } });
                sb.interactable = sellMode;
                bx -= (sellMode ? 190 : 230) + 14;
            }
            if (sel.kind == Inventory.Kind.Food)
                PaperButton(rightC, new Vector2(bx, -370), new Vector2(190, 54), "Жеп кой  <size=80%>" + Loc.T("Съесть", "Eat"), Terracotta, Cream,
                            () => { if (Inventory.Use(sel.id)) { MurasUI.Play("word_chime", 0.5f, 0.8f); Refresh(); } });
        }
    }

    // ------------------------------------------------------------------ Сөздүк
    void WordsTab()
    {
        Header(leftC, "Сөздүк", Loc.T("Словарь путника", "The traveller's dictionary"), Vocab.KnownCount + " / " + Vocab.Total);

        float cx = 0f, cy = -146f;
        foreach (Vocab.Cat c in Enum.GetValues(typeof(Vocab.Cat)))
        {
            int known = 0, total = 0;
            foreach (var wd in Vocab.Words) if (wd.cat == c) { total++; if (Vocab.Known(wd.id)) known++; }
            Vocab.Cat cap = c;
            string label = Vocab.CatName(c) + "  <size=80%><alpha=#90>" + known + "/" + total;
            if (cx > 470f) { cx = 0f; cy -= 50f; }
            ChipAt(leftC, ref cx, cy, label, c == wordCat, () => { wordCat = cap; selWord = null; Refresh(); });
        }

        var list = Vocab.Words.FindAll(wd => wd.cat == wordCat);
        if (selWord == null || !list.Exists(wd => wd.id == selWord))
        {
            var firstKnown = list.Find(wd => Vocab.Known(wd.id));
            selWord = (firstKnown ?? (list.Count > 0 ? list[0] : null))?.id;
        }

        const int cols = 3; const float tw = 218f, th = 56f, gx = 13f, gy = 10f;
        float top = cy - 58f;
        for (int k = 0; k < list.Count; k++)
        {
            var wd = list[k];
            int c = k % cols, r = k / cols;
            bool known = Vocab.Known(wd.id);
            bool sel = wd.id == selWord;
            var tile = Img("Word_" + wd.id, leftC, MurasTheme.S("plate"), sel ? Gold : known ? PaperDark : new Color(0.88f, 0.84f, 0.76f));
            tile.type = Image.Type.Sliced; tile.raycastTarget = true;
            Place(tile.rectTransform, new Vector2(0.5f, 1), new Vector2(-340 + c * (tw + gx), top - r * (th + gy)), new Vector2(tw, th), new Vector2(0, 1));
            string id = wd.id;
            tile.gameObject.AddComponent<Button>().onClick.AddListener(() => { selWord = id; MurasUI.Play("tile_turn", 0.3f, 1.4f); Refresh(); });
            var t = Txt(tile.rectTransform, known ? wd.ky : "? ? ?", 21, known ? Ink : new Color(Ink.r, Ink.g, Ink.b, 0.35f), known ? fHead : fBody, TextAlignmentOptions.MidlineLeft);
            Fill(t.rectTransform); t.rectTransform.offsetMin = new Vector2(16, 0); t.rectTransform.offsetMax = new Vector2(-30, 0);
            t.enableAutoSizing = true; t.fontSizeMin = 14; t.fontSizeMax = 21;
            if (known && WordAudio.Has(wd.id))
            {
                var dot = Img("Audio", tile.rectTransform, MurasTheme.S("speaker"), new Color(Ink.r, Ink.g, Ink.b, 0.45f));
                Place(dot.rectTransform, new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(20, 20), new Vector2(1, 0.5f));
            }
        }

        // карточка слова
        var w = selWord != null ? Vocab.Get(selWord) : null;
        if (w == null) { Empty(rightC, ""); return; }
        bool kn = Vocab.Known(w.id);
        var ic = Icon(w.id);
        float y;
        if (ic != null) { StudyIcon(rightC, ic, kn); NameLine(rightC, kn ? w.ky : "? ? ?", kn && WordAudio.Has(w.id) ? w.id : null, -300); y = -378f; }
        else
        {
            var cat = Txt(rightC, Vocab.CatName(w.cat).ToUpper(), 16, Gold, fBold, TextAlignmentOptions.TopLeft);
            Place(cat.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, -10), new Vector2(680, 26), new Vector2(0, 1));
            NameLine(rightC, kn ? w.ky : "? ? ?", kn && WordAudio.Has(w.id) ? w.id : null, -46);
            y = -126f;
        }
        if (kn)
        {
            Line(rightC, "[ " + w.latin + " ]", 19, new Color(Ink.r, Ink.g, Ink.b, 0.55f), fBody, ref y, 30, FontStyles.Italic);
            Line(rightC, Loc.T(w.ru, w.en), 26, Terracotta, fBold, ref y, 0, FontStyles.Normal, 640, true);
            y -= 14f;
            Ornament(rightC, ref y);
            Line(rightC, "КАЙДАН  ·  " + Loc.T("ГДЕ ВСТРЕТИЛОСЬ", "WHERE YOU MET IT"), 15, Gold, fBold, ref y, 26);
            Line(rightC, Loc.T(w.hintRu, w.hintEn), 20, Ink, fBody, ref y, 0, FontStyles.Normal, 640, true);
        }
        else
        {
            Ornament(rightC, ref y);
            Line(rightC, "КАЙДАН ТАБАМ  ·  " + Loc.T("ГДЕ НАЙТИ", "WHERE TO FIND"), 15, Gold, fBold, ref y, 26);
            Line(rightC, Loc.T(w.hintRu, w.hintEn), 21, Ink, fBody, ref y, 0, FontStyles.Normal, 640, true);
        }

        // прогресс и проверка себя
        float frac = Vocab.Total > 0 ? (float)Vocab.KnownCount / Vocab.Total : 0f;
        var bar = Img("Bar", rightC, MurasTheme.S("plate"), PaperDark); bar.type = Image.Type.Sliced;
        Place(bar.rectTransform, new Vector2(0.5f, 0), new Vector2(-340, 96), new Vector2(680, 14), new Vector2(0, 0));
        var fill = Img("Fill", bar.rectTransform, MurasTheme.S("plate"), Gold); fill.type = Image.Type.Sliced;
        fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, frac), 1); fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        string scores = KnowledgeTest.PreTaken ? Loc.T("Тест: до ", "Test: before ") + KnowledgeTest.PreScore + (KnowledgeTest.PostDone ? Loc.T(" → после ", " → after ") + KnowledgeTest.PostScore : "") + " / " + KnowledgeTest.Total + "   ·   " : "";
        var st = Txt(rightC, scores + Loc.T("Озвучено: ", "With audio: ") + WordAudio.RecordedCount + "/" + Vocab.Total, 16, new Color(Ink.r, Ink.g, Ink.b, 0.6f), fBody, TextAlignmentOptions.BottomLeft);
        Place(st.rectTransform, new Vector2(0.5f, 0), new Vector2(-340, 118), new Vector2(680, 24), new Vector2(0, 0));

        var rv = PaperButton(rightC, new Vector2(-340 + 165, -370), new Vector2(330, 56), "Өзүңдү текшер  <size=78%>" + Loc.T("Проверь себя", "Check yourself"), Green, Cream,
                             () => { Close(); WordReview.Start(); }, true);
        rv.interactable = WordReview.CanStart;
        string testLabel = !KnowledgeTest.PreDone ? Loc.T("Тест знаний", "Knowledge test") : KnowledgeTest.PostDone ? Loc.T("Тест ещё раз", "Retake test") : Loc.T("Тест после игры", "Test after playing");
        PaperButton(rightC, new Vector2(340 - 165, -370), new Vector2(330, 56), "Тест  <size=78%>" + testLabel, Terracotta, Cream,
                    () => { Close(); if (!KnowledgeTest.PreDone) KnowledgeTest.StartPre(); else KnowledgeTest.StartPost(); }, true);
    }

    // ------------------------------------------------------------------ Карта айыла
    static readonly (string obj, string ky, string ru, string en)[] Places =
    {
        ("Zone_Yurt", "Боз үй", "Юрта", "Yurt"),
        ("Zone_Food", "Ашкана", "Кухня", "Kitchen"),
        ("Zone_Games", "Оюн талаасы", "Луг игр", "Games meadow"),
        ("Bazaar", "Базар", "Базар", "Bazaar"),
        ("Farm", "Ферма", "Ферма", "Farm"),
        ("Campfire", "Манасчы", "Костёр манасчы", "Manaschy's fire"),
        ("Fishing_Pier", "Балык уулоо", "Рыбалка", "Fishing"),
        ("KokBoru", "Көк бөрү", "Көк бөрү", "Kok-boru"),
        ("Ordo_Circle", "Ордо", "Ордо", "Ordo"),
    };

    void MapTab()
    {
        var title = Txt(spreadC, "Айыл картасы  <size=55%><alpha=#90>" + Loc.T("Карта айыла", "Village map"), 40, Ink, fHead, TextAlignmentOptions.TopLeft);
        Place(title.rectTransform, new Vector2(0, 1), new Vector2(30, -6), new Vector2(900, 56), new Vector2(0, 1));

        Vector2 size = new Vector2(1460, 660);
        var frame = Img("Frame", spreadC, MurasTheme.S("plate"), new Color(0.55f, 0.43f, 0.3f)); frame.type = Image.Type.Sliced;
        Place(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -18), size + new Vector2(16, 16), new Vector2(0.5f, 0.5f));
        var mapImg = new GameObject("Map", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        mapImg.transform.SetParent(spreadC, false);
        Place(mapImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -18), size, new Vector2(0.5f, 0.5f));
        mapImg.color = new Color(1f, 0.97f, 0.9f); mapImg.raycastTarget = false;
        var pv = Img("PaperTone", mapImg.rectTransform, MurasTheme.S("vignette"), new Color(0.45f, 0.32f, 0.18f, 0.55f)); Fill(pv.rectTransform);

        if (!RenderMap(size, out Vector3 c, out float halfW, out float halfH, out Vector3 right, out Vector3 up)) return;
        mapImg.texture = mapRT;
        var markers = Rect("Markers", mapImg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, size);

        Vector2 ToMap(Vector3 p) { Vector3 d = p - c; return new Vector2(Vector3.Dot(d, right) / halfW * size.x * 0.5f, Vector3.Dot(d, up) / halfH * size.y * 0.5f); }
        bool Inside(Vector2 m) => Mathf.Abs(m.x) < size.x * 0.5f - 10 && Mathf.Abs(m.y) < size.y * 0.5f - 10;

        // места
        var placed = new List<Vector3>();
        foreach (var p in Places)
        {
            var go = GameObject.Find(p.obj);
            if (go == null) continue;
            AddPlace(markers, ToMap(go.transform.position), p.ky, Loc.T(p.ru, p.en), Inside, placed, go.transform.position);
        }
        var race = FindAnyObjectByType<RaceManager>();
        if (race != null) AddPlace(markers, ToMap(race.transform.position), "Ат чабыш", Loc.T("Скачки", "Horse race"), Inside, placed, race.transform.position);
        var komuz = FindAnyObjectByType<KomuzMusician>();
        if (komuz != null) AddPlace(markers, ToMap(komuz.transform.position), "Комуз", Loc.T("Музыкант", "Musician"), Inside, placed, komuz.transform.position);
        var eagle = FindAnyObjectByType<EagleHunter>();
        if (eagle != null) AddPlace(markers, ToMap(eagle.transform.position), "Бүркүтчү", Loc.T("Беркутчи", "Eagle hunter"), Inside, placed, eagle.transform.position);

        // жители
        foreach (var v in FindObjectsByType<VillagerTalk>(FindObjectsSortMode.None))
        {
            Vector2 m = ToMap(v.transform.position);
            if (!Inside(m)) continue;
            var dot = Img("NPC", markers, MurasTheme.S("circle"), Green);
            Place(dot.rectTransform, new Vector2(0.5f, 0.5f), m, new Vector2(16, 16), new Vector2(0.5f, 0.5f));
            string nmS = v.nameEn ?? "";
            if (nmS.Length > 10) nmS = nmS.Split(' ')[0];
            var nm = Txt(markers, nmS, 14, new Color(Ink.r, Ink.g, Ink.b, 0.85f), fBody, TextAlignmentOptions.MidlineLeft);
            Place(nm.rectTransform, new Vector2(0.5f, 0.5f), m + new Vector2(11, 0), new Vector2(160, 20), new Vector2(0, 0.5f));
            Halo(nm);
        }

        // цель задания
        var arrow = FindAnyObjectByType<QuestArrow>();
        if (arrow != null && arrow.target != null)
        {
            Vector2 m = ToMap(arrow.target.position);
            if (Inside(m))
            {
                var star = Img("Quest", markers, MurasTheme.S("pin_star"), Gold);
                Place(star.rectTransform, new Vector2(0.5f, 0.5f), m, new Vector2(40, 40), new Vector2(0.5f, 0.5f));
            }
        }

        // игрок
        var player = FindAnyObjectByType<PlayerMovement>();
        if (player != null)
        {
            Vector2 m = ToMap(player.transform.position);
            var me = Img("Player", markers, MurasTheme.S("pin_player"), Terracotta);
            Place(me.rectTransform, new Vector2(0.5f, 0.5f), m, new Vector2(46, 46), new Vector2(0.5f, 0.5f));
            Vector3 f = player.transform.forward; float ang = Mathf.Atan2(Vector3.Dot(f, right), Vector3.Dot(f, up)) * Mathf.Rad2Deg;
            me.rectTransform.localRotation = Quaternion.Euler(0, 0, -ang);
            var you = Txt(markers, "Сен", 17, Terracotta, fBold, TextAlignmentOptions.Center);
            Place(you.rectTransform, new Vector2(0.5f, 0.5f), m + new Vector2(0, -34), new Vector2(120, 24), new Vector2(0.5f, 0.5f));
            Halo(you);
        }

        // легенда
        var leg = Txt(spreadC, "<color=#B5452F>▲</color> " + Loc.T("ты", "you") + "     <color=#C9A14A>★</color> " + Loc.T("цель задания", "quest goal") +
                               "     ◆ " + Loc.T("места", "places") + "     <color=#5E8C3A>●</color> " + Loc.T("жители", "villagers"), 18, Ink, fBody, TextAlignmentOptions.BottomRight);
        Place(leg.rectTransform, new Vector2(1, 1), new Vector2(-30, -14), new Vector2(700, 40), new Vector2(1, 1));
    }

    void AddPlace(RectTransform parent, Vector2 m, string ky, string tr, Func<Vector2, bool> inside, List<Vector3> placed, Vector3 world)
    {
        if (!inside(m)) return;
        foreach (var p in placed) if ((p - world).sqrMagnitude < 100f) return;   // рядом уже есть подпись
        placed.Add(world);
        var pin = Img("Place", parent, MurasTheme.S("pin_place"), Cream);
        Place(pin.rectTransform, new Vector2(0.5f, 0.5f), m, new Vector2(30, 30), new Vector2(0.5f, 0.5f));
        var t = Txt(parent, "<b>" + ky + "</b>\n<size=86%>" + tr, 19, Ink, fBody, TextAlignmentOptions.TopLeft);
        t.lineSpacing = -18f;
        Place(t.rectTransform, new Vector2(0.5f, 0.5f), m + new Vector2(18, 12), new Vector2(260, 48), new Vector2(0, 1));
        Halo(t);
    }

    static void Halo(TMP_Text t)
    {
        t.outlineWidth = 0.3f;
        t.outlineColor = new Color32(250, 244, 230, 230);
    }

    bool RenderMap(Vector2 size, out Vector3 center, out float halfW, out float halfH, out Vector3 right, out Vector3 up)
    {
        center = Vector3.zero; halfW = halfH = 1f; right = Vector3.right; up = Vector3.forward;
        var player = FindAnyObjectByType<PlayerMovement>();
        var b = new Bounds(player != null ? player.transform.position : Vector3.zero, Vector3.one * 20f);
        foreach (string n in new[] { "Village_Houses", "Houses", "Yurt", "Bazaar", "Farm", "Zone_Games", "Zone_Food", "Zone_Yurt", "Village_Houses_More" })
        {
            var go = GameObject.Find(n);
            if (go == null) continue;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        }
        var race = FindAnyObjectByType<RaceManager>();
        if (race != null) b.Encapsulate(race.transform.position);
        float aspect = size.x / size.y;
        center = b.center;
        // долина вытянута — кладём её вдоль разворота книги
        float yaw = b.extents.z > b.extents.x ? 90f : 0f;
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        right = q * Vector3.right; up = q * Vector3.forward;
        float extR = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(right.x), 0f, Mathf.Abs(right.z))));
        float extU = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(up.x), 0f, Mathf.Abs(up.z))));
        halfH = Mathf.Max(extU, extR / aspect) * 1.06f + 4f;
        halfW = halfH * aspect;

        int w = 2048, h = Mathf.RoundToInt(2048f / aspect);
        if (mapRT == null || mapRT.width != w || mapRT.height != h)
        {
            if (mapRT != null) { mapRT.Release(); Destroy(mapRT); }
            mapRT = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "MURAS Map", antiAliasing = 4 };
        }

        var camGo = new GameObject("MapCamera");
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true; cam.orthographicSize = halfH; cam.aspect = aspect;
        cam.transform.position = new Vector3(center.x, b.max.y + 120f, center.z);
        cam.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
        cam.nearClipPlane = 1f; cam.farClipPlane = 600f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.86f, 0.8f, 0.68f);
        cam.targetTexture = mapRT;

        // дневной свет на время снимка — карта всегда читаемая, даже ночью
        bool fog = RenderSettings.fog;
        Color sky = RenderSettings.ambientSkyColor, eq = RenderSettings.ambientEquatorColor, gr = RenderSettings.ambientGroundColor;
        var dn = DayNightCycle.Instance;
        Light sun = dn != null ? dn.sun : null, moon = dn != null ? dn.moon : null;
        float sunI = sun != null ? sun.intensity : 0f, moonI = moon != null ? moon.intensity : 0f;
        Color sunC = sun != null ? sun.color : Color.white;
        Quaternion sunR = sun != null ? sun.transform.rotation : Quaternion.identity;
        // облака на снимке закрывают село — прячем их на время
        var hiddenR = new List<Renderer>();
        foreach (var cl in FindObjectsByType<CloudLayer>(FindObjectsSortMode.None))
            foreach (var r in cl.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hiddenR.Add(r); }
        try
        {
            RenderSettings.fog = false;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.8f, 0.84f);
            RenderSettings.ambientEquatorColor = new Color(0.66f, 0.64f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.38f, 0.32f);
            if (sun != null) { sun.intensity = 1.25f; sun.color = new Color(1f, 0.96f, 0.88f); sun.transform.rotation = Quaternion.Euler(58f, -30f, 0f); }
            if (moon != null) moon.intensity = 0f;
            cam.Render();
        }
        catch (Exception e) { Debug.LogWarning("MURAS: карта не отрисовалась: " + e.Message); }
        finally
        {
            RenderSettings.fog = fog;
            RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = eq; RenderSettings.ambientGroundColor = gr;
            if (sun != null) { sun.intensity = sunI; sun.color = sunC; sun.transform.rotation = sunR; }
            if (moon != null) moon.intensity = moonI;
            cam.targetTexture = null;
            Destroy(camGo);
            foreach (var r in hiddenR) if (r != null) r.enabled = true;
        }
        return true;
    }

    // ------------------------------------------------------------------ «Манас»
    void EpicTab()
    {
        int n = ManasStory.PageCount, heard = ManasStory.HeardCount;
        Header(leftC, "«Манас»", Loc.T("Эпос кыргызского народа", "The epic of the Kyrgyz people"), heard + " / " + n);
        selChapter = Mathf.Clamp(selChapter, 0, n - 1);

        for (int i = 0; i < n; i++)
        {
            ManasStory.GetPage(i, out _, out string title, out _, out _, out _);
            bool ok = i < heard, sel = i == selChapter;
            var row = Img("Chapter" + i, leftC, MurasTheme.S("plate"), sel ? Gold : ok ? PaperDark : new Color(0.88f, 0.84f, 0.76f));
            row.type = Image.Type.Sliced; row.raycastTarget = true;
            Place(row.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, -146 - i * 84), new Vector2(680, 72), new Vector2(0, 1));
            int idx = i;
            row.gameObject.AddComponent<Button>().onClick.AddListener(() => { selChapter = idx; MurasUI.Play("tile_turn", 0.35f, 1.2f); Refresh(); });
            var num = Img("Num", row.rectTransform, MurasTheme.S("circle"), ok ? Terracotta : new Color(Ink.r, Ink.g, Ink.b, 0.25f));
            Place(num.rectTransform, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(46, 46), new Vector2(0, 0.5f));
            var nt = Txt(num.rectTransform, (i + 1).ToString(), 22, Cream, fHead, TextAlignmentOptions.Center); Fill(nt.rectTransform);
            string[] parts = title.Split('·');
            string kgT = parts[0].Trim(), trT = parts.Length > 1 ? parts[1].Trim() : "";
            var tt = Txt(row.rectTransform, ok ? "<b>" + kgT + "</b>   <size=80%><alpha=#A0>" + trT : Loc.T("Угула элек · ещё не услышано", "Угула элек · not heard yet"),
                         21, ok ? Ink : new Color(Ink.r, Ink.g, Ink.b, 0.45f), ok ? fBody : fBody, TextAlignmentOptions.MidlineLeft);
            Fill(tt.rectTransform); tt.rectTransform.offsetMin = new Vector2(80, 0); tt.rectTransform.offsetMax = new Vector2(-50, 0);
            tt.enableAutoSizing = true; tt.fontSizeMin = 15; tt.fontSizeMax = 21;
            if (!ok)
            {
                var lk = Img("Lock", row.rectTransform, MurasTheme.S("lock"), new Color(Ink.r, Ink.g, Ink.b, 0.35f));
                Place(lk.rectTransform, new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(26, 26), new Vector2(1, 0.5f));
            }
        }
        var hint = Txt(leftC, Loc.T("Вечером (после 18:00) манасчы рассказывает «Манас» у костра возле юрты.",
                                    "In the evening (after 18:00) the manaschy tells Manas by the fire near the yurt."), 17, new Color(Ink.r, Ink.g, Ink.b, 0.6f), fBody, TextAlignmentOptions.BottomLeft);
        hint.textWrappingMode = TextWrappingModes.Normal;
        Place(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(-340, 4), new Vector2(680, 50), new Vector2(0, 0));

        // страница главы
        bool open = selChapter < heard;
        ManasStory.GetPage(selChapter, out string img, out string ttl, out string text, out string ky, out string kyTr);
        var frame = Img("PicFrame", rightC, MurasTheme.S("plate"), new Color(0.55f, 0.43f, 0.3f)); frame.type = Image.Type.Sliced;
        Place(frame.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(672, 340), new Vector2(0.5f, 1));
        var pic = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        pic.transform.SetParent(rightC, false);
        Place(pic.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(656, 324), new Vector2(0.5f, 1));
        pic.raycastTarget = false;
        if (open) { pic.texture = Resources.Load<Texture2D>("MURAS/Manas/" + img); pic.color = Color.white; }
        else { pic.texture = null; pic.color = new Color(0.82f, 0.77f, 0.68f); var lk = Img("Lock", pic.rectTransform, MurasTheme.S("lock"), new Color(Ink.r, Ink.g, Ink.b, 0.3f)); Place(lk.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70, 70), new Vector2(0.5f, 0.5f)); }

        float y = -364f;
        if (open)
        {
            Line(rightC, ttl.Split('·')[0].Trim(), 30, Ink, fHead, ref y, 40);
            Line(rightC, text, 20, Ink, fBody, ref y, 0, FontStyles.Normal, 660, true);
            y -= 10f;
            Line(rightC, "«" + ky + "»", 20, Terracotta, fBold, ref y, 0, FontStyles.Italic, 660, true);
            Line(rightC, kyTr, 18, new Color(Ink.r, Ink.g, Ink.b, 0.6f), fBody, ref y, 0, FontStyles.Italic, 660, true);
        }
        else Line(rightC, Loc.T("Эта глава откроется, когда ты услышишь её у костра.", "This chapter opens once you hear it by the fire."), 21, new Color(Ink.r, Ink.g, Ink.b, 0.6f), fBody, ref y, 0, FontStyles.Italic, 660, true);
    }

    // ------------------------------------------------------------------ Сыйлыктар
    void AwardsTab()
    {
        Header(leftC, "Сыйлыктар", Loc.T("Награды и достижения", "Awards and achievements"), Achievements.Count + " / " + Achievements.All.Count);
        int half = (Achievements.All.Count + 1) / 2;
        for (int i = 0; i < Achievements.All.Count; i++)
        {
            var a = Achievements.All[i];
            bool left = i < half;
            RectTransform page = left ? leftC : rightC;
            int r = left ? i : i - half;
            float top = left ? -146f : -10f;
            bool has = Achievements.Has(a.id);
            var row = Img("Ach_" + a.id, page, MurasTheme.S("plate"), has ? PaperDark : new Color(0.9f, 0.86f, 0.78f));
            row.type = Image.Type.Sliced;
            Place(row.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, top - r * 88), new Vector2(680, 78), new Vector2(0, 1));
            var medal = Img("Medal", row.rectTransform, MurasTheme.S("medallion"), has ? Color.white : new Color(0.5f, 0.45f, 0.4f, 0.5f));
            Place(medal.rectTransform, new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(72, 48), new Vector2(0, 0.5f));
            var t = Txt(row.rectTransform, "<b>" + a.ky + "</b>  <size=80%><alpha=#A0>" + Loc.T(a.ru, a.en) + "</size>\n<size=78%><alpha=#B8>" + Loc.T(a.descRu, a.descEn),
                        20, has ? Ink : new Color(Ink.r, Ink.g, Ink.b, 0.5f), fBody, TextAlignmentOptions.MidlineLeft);
            Fill(t.rectTransform); t.rectTransform.offsetMin = new Vector2(98, 4); t.rectTransform.offsetMax = new Vector2(-16, -4);
            t.enableAutoSizing = true; t.fontSizeMin = 13; t.fontSizeMax = 20; t.lineSpacing = -6f;
        }
    }

    // ================================================================== элементы страниц
    void Header(RectTransform page, string kg, string tr, string counter)
    {
        var t = Txt(page, kg, 46, Ink, fHead, TextAlignmentOptions.TopLeft);
        Place(t.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, -4), new Vector2(460, 60), new Vector2(0, 1));
        var s = Txt(page, tr, 19, new Color(Ink.r, Ink.g, Ink.b, 0.6f), fBody, TextAlignmentOptions.TopLeft);
        Place(s.rectTransform, new Vector2(0.5f, 1), new Vector2(-338, -60), new Vector2(460, 28), new Vector2(0, 1));
        var c = Txt(page, counter, 24, Terracotta, fHead, TextAlignmentOptions.TopRight);
        Place(c.rectTransform, new Vector2(1, 1), new Vector2(0, -14), new Vector2(220, 36), new Vector2(1, 1));
        var o = Img("Ornament", page, MurasTheme.S("hover_line"), Gold);
        Place(o.rectTransform, new Vector2(0.5f, 1), new Vector2(-344, -96), new Vector2(690, 30), new Vector2(0, 1));
    }

    void Chip(RectTransform page, ref float x, string label, bool on, Action click) => ChipAt(page, ref x, -146f, label, on, click);

    void ChipAt(RectTransform page, ref float x, float y, string label, bool on, Action click)
    {
        var t = Txt(page, label, 18, on ? Cream : Ink, fBody, TextAlignmentOptions.Center);
        float w = Mathf.Max(70f, t.GetPreferredValues(label, 1000, 40).x + 30f);
        var chip = Img("Chip", page, MurasTheme.S("plate"), on ? Terracotta : PaperDark);
        chip.type = Image.Type.Sliced; chip.raycastTarget = true;
        Place(chip.rectTransform, new Vector2(0.5f, 1), new Vector2(-340 + x, y + 0), new Vector2(w, 40), new Vector2(0, 1));
        chip.gameObject.AddComponent<Button>().onClick.AddListener(() => { MurasUI.Play("tile_turn", 0.3f, 1.4f); click(); });
        t.transform.SetParent(chip.transform, false); Fill(t.rectTransform);
        x += w + 10f;
    }

    void Slot(RectTransform page, Vector2 pos, float s, string id, int count, bool sel, Action click)
    {
        var slot = Img("Slot_" + id, page, MurasTheme.S("slot"), count > 0 ? PaperDark : new Color(0.9f, 0.86f, 0.78f));
        slot.type = Image.Type.Sliced; slot.raycastTarget = true;
        Place(slot.rectTransform, new Vector2(0.5f, 1), pos, new Vector2(s, s), new Vector2(0, 1));
        slot.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
        var ic = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        ic.transform.SetParent(slot.transform, false);
        Place(ic.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(s - 26, s - 26), new Vector2(0.5f, 0.5f));
        ic.texture = Icon(id); ic.raycastTarget = false;
        ic.color = count > 0 ? Color.white : new Color(0.2f, 0.15f, 0.1f, 0.22f);
        if (count > 1)
        {
            var badge = Img("Count", slot.rectTransform, MurasTheme.S("circle"), Terracotta);
            Place(badge.rectTransform, new Vector2(1, 0), new Vector2(-4, 4), new Vector2(34, 34), new Vector2(1, 0));
            var bt = Txt(badge.rectTransform, count.ToString(), 17, Cream, fBold, TextAlignmentOptions.Center); Fill(bt.rectTransform);
        }
        if (sel)
        {
            var ring = Img("Ring", slot.rectTransform, MurasTheme.S("slot_ring"), Gold); ring.type = Image.Type.Sliced;
            Fill(ring.rectTransform); ring.rectTransform.offsetMin = new Vector2(-5, -5); ring.rectTransform.offsetMax = new Vector2(5, 5);
        }
    }

    void StudyIcon(RectTransform page, Texture2D tex, bool have)
    {
        var ped = Img("Pedestal", page, MurasTheme.S("circle"), PaperDark);
        Place(ped.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(250, 250), new Vector2(0.5f, 1));
        var holder = Rect("IconHolder", page, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(250, 250));
        holder.pivot = new Vector2(0.5f, 1); holder.anchoredPosition = new Vector2(0, -24);
        var inner = Rect("Bob", holder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(214, 214));
        var ic = inner.gameObject.AddComponent<RawImage>();
        ic.texture = tex; ic.raycastTarget = false;
        ic.color = have ? Color.white : new Color(0.2f, 0.15f, 0.1f, 0.25f);
        if (tex == null) ic.color = new Color(0, 0, 0, 0);
        bobIcon = have ? inner : null;
    }

    void NameLine(RectTransform page, string name, string audioId, float y)
    {
        var t = Txt(page, name, 56, Ink, fHead, TextAlignmentOptions.TopLeft);
        t.enableAutoSizing = true; t.fontSizeMin = 30; t.fontSizeMax = 56;
        Place(t.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, y), new Vector2(audioId != null ? 600 : 680, 70), new Vector2(0, 1));
        if (audioId == null) return;
        float w = Mathf.Min(600f, t.GetPreferredValues(name, 600, 70).x);
        var btn = Img("Speak", page, MurasTheme.S("circle"), Terracotta); btn.raycastTarget = true;
        Place(btn.rectTransform, new Vector2(0.5f, 1), new Vector2(-340 + w + 18, y - 8), new Vector2(52, 52), new Vector2(0, 1));
        var sp = Img("Icon", btn.rectTransform, MurasTheme.S("speaker"), Cream);
        Place(sp.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(1, 0), new Vector2(30, 30), new Vector2(0.5f, 0.5f));
        string id = audioId;
        btn.gameObject.AddComponent<Button>().onClick.AddListener(() => WordAudio.Play(id));
    }

    void Line(RectTransform page, string s, float size, Color col, TMP_FontAsset font, ref float y, float height,
              FontStyles style = FontStyles.Normal, float width = 680f, bool wrap = false)
    {
        var t = Txt(page, s, size, col, font, TextAlignmentOptions.TopLeft);
        t.fontStyle = style;
        if (wrap)
        {
            t.textWrappingMode = TextWrappingModes.Normal;
            height = t.GetPreferredValues(s, width, 1000).y + 4f;
        }
        Place(t.rectTransform, new Vector2(0.5f, 1), new Vector2(-340, y), new Vector2(width, height), new Vector2(0, 1));
        y -= height;
    }

    void Ornament(RectTransform page, ref float y)
    {
        y -= 6f;
        var o = Img("Ornament", page, MurasTheme.S("hover_line"), Gold);
        Place(o.rectTransform, new Vector2(0.5f, 1), new Vector2(-344, y), new Vector2(560, 28), new Vector2(0, 1));
        y -= 40f;
    }

    void Empty(RectTransform page, string s)
    {
        var t = Txt(page, s, 24, new Color(Ink.r, Ink.g, Ink.b, 0.5f), fBody, TextAlignmentOptions.Center);
        Fill(t.rectTransform);
    }

    Button PaperButton(RectTransform page, Vector2 pos, Vector2 size, string label, Color bg, Color fg, Action click, bool center = false)
    {
        var img = Img("Btn", page, MurasTheme.S("plate"), bg);
        img.type = Image.Type.Sliced; img.raycastTarget = true;
        Place(img.rectTransform, new Vector2(0.5f, 0), new Vector2(pos.x, pos.y + 390), size, center ? new Vector2(0.5f, 0) : new Vector2(1, 0));
        var b = img.gameObject.AddComponent<Button>();
        var cols = b.colors; cols.highlightedColor = new Color(1.08f, 1.06f, 1.03f); cols.pressedColor = new Color(0.9f, 0.88f, 0.85f); cols.disabledColor = new Color(1, 1, 1, 0.6f); b.colors = cols;
        b.onClick.AddListener(() => { MenuSound.Click(); click(); });
        var t = Txt(img.rectTransform, label, 22, fg, fBold, TextAlignmentOptions.Center); Fill(t.rectTransform);
        t.enableAutoSizing = true; t.fontSizeMin = 14; t.fontSizeMax = 22;
        return b;
    }

    // ================================================================== помощники
    Texture2D Icon(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (!icons.TryGetValue(id, out Texture2D t)) { t = Resources.Load<Texture2D>("MURAS/Icons/" + id); icons[id] = t; }
        return t;
    }

    static void Clear(RectTransform rt) { foreach (Transform c in rt) Destroy(c.gameObject); }

    static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static Image Img(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        return img;
    }

    TMP_Text Txt(RectTransform parent, string s, float size, Color color, TMP_FontAsset font, TextAlignmentOptions align)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = s; t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.richText = true;
        return t;
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    static void Fill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }
}
