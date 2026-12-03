using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Контекстный HUD (как в Zelda BotW / Ghost of Tsushima): на экране почти ничего нет.
///  • слева вверху — солнце/луна, время суток и ОДНА строка текущего задания;
///  • справа вверху — выученные слова, мурас упайы (очки) и быстрые кнопки [J] Сөздүк / [I] Капчык;
///  • в центре — кыргызское название предмета под мышкой или рядом, и аккуратная кнопка «[E] Кирүү · войти».
/// Во время прогулки углы тускнеют, чтобы смотреть на горы; при остановке или новостях — снова видны.
/// Старые плашки (часы, XP, «Подсказка [H]», нижняя подсказка E) прячутся, их логика продолжает работать.
/// </summary>
public class MurasHud : MonoBehaviour
{
    static MurasHud inst;
    static bool hooked;

    // для проверки из редактора
    public static Transform DebugHover;
    public static bool DebugWalk;
    public static string DebugPrompt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; hooked = false; DebugHover = null; DebugWalk = false; DebugPrompt = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!hooked) { SceneManager.sceneLoaded += (s, m) => Ensure(); hooked = true; }
        Ensure();
    }

    static void Ensure()
    {
        if (inst != null) return;
        if (FindAnyObjectByType<PlayerMovement>() == null) return;     // только там, где гуляет игрок
        inst = new GameObject("MurasHud").AddComponent<MurasHud>();
    }

    const string CollapsedPref = "MURAS_QuestCardCollapsed";
    static readonly Color Milk = new Color32(245, 239, 230, 255);
    static readonly Color InkGlass = new Color32(28, 22, 19, 150);
    static readonly Color GoldC = new Color32(232, 176, 74, 255);

    Transform player;
    CanvasGroup left, right, center, prompt;
    Image sun, moon;
    TMP_Text timeText, phaseText, questText, wordsNum, wordsCap, xpNum, xpCap, nameText, nameSub, keyText, promptText;
    RectTransform questPill, namePill, promptPill, wordsPill, xpPill, keyCap;

    // старые элементы
    readonly List<Transform> hidden = new List<Transform>();
    RectTransform questCard, leftHud;
    bool cardStyled;
    Vector2 leftHudHome;
    bool leftHudMoved;
    readonly List<GameObject> dialogPanels = new List<GameObject>();
    float nextScan;
    int scans;

    // состояние
    float attentionUntil, movingTime, idleTime, nextQuest, nextHover, hoverDwell;
    Vector3 lastPos;
    int lastXp = -1, lastWords = -1;
    string lastPhase, lastQuest;
    readonly Dictionary<TMP_Text, string> questSeen = new Dictionary<TMP_Text, string>();
    readonly Dictionary<TMP_Text, float> questChanged = new Dictionary<TMP_Text, float>();
    float xpPop, wordsPop;
    Transform hoverT;
    string hoverKy, hoverSub, hoverId;
    bool collapsedCache = true;
    float nextPref;

    void Start()
    {
        var pm = FindAnyObjectByType<PlayerMovement>();
        if (pm != null) { player = pm.transform; lastPos = player.position; }
        if (PlayerPrefs.GetInt("MURAS_HudV2", 0) == 0)
        {
            PlayerPrefs.SetInt(CollapsedPref, 1);              // полный список заданий — только по K
            PlayerPrefs.SetInt("MURAS_HudV2", 1);
        }
        Build();
        Vocab.Changed += OnWords;
        attentionUntil = Time.unscaledTime + 7f;
        ScanOld();
    }

    void OnDestroy()
    {
        Vocab.Changed -= OnWords;
        if (inst == this) inst = null;
        if (leftHud != null && leftHudMoved) leftHud.anchoredPosition = leftHudHome;
    }

    void OnWords() => Attention(4f);

    void Attention(float sec) => attentionUntil = Mathf.Max(attentionUntil, Time.unscaledTime + sec);

    // ------------------------------------------------------------------ сборка
    void Build()
    {
        var cgo = new GameObject("HudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        var c = cgo.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 15;
        var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        new GameObject("__MurasStyled").transform.SetParent(cgo.transform, false);
        Transform root = cgo.transform;

        // ---- слева вверху: время и задание
        left = Group("Left", root);
        var timePill = Pill("TimePill", left.transform, new Vector2(0, 1), new Vector2(36, -30), new Vector2(232, 70), new Vector2(0, 1));
        sun = MurasKit.Img("Sun", timePill, MurasTheme.S("hud_sun"), Color.white);
        MurasKit.Place(sun.rectTransform, new Vector2(0, 0.5f), new Vector2(37, 0), new Vector2(46, 46), new Vector2(0.5f, 0.5f));
        moon = MurasKit.Img("Moon", timePill, MurasTheme.S("hud_moon"), Color.white);
        MurasKit.Place(moon.rectTransform, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(40, 40), new Vector2(0, 0.5f));
        timeText = MurasKit.Text(timePill, "12:00", 30, Milk, MurasKit.Font.Head, TextAlignmentOptions.BottomLeft);
        MurasKit.Place(timeText.rectTransform, new Vector2(0, 0.5f), new Vector2(72, -2), new Vector2(150, 36), new Vector2(0, 0));
        phaseText = MurasKit.Text(timePill, "", 17, new Color(Milk.r, Milk.g, Milk.b, 0.78f), MurasKit.Font.Body, TextAlignmentOptions.TopLeft);
        MurasKit.Place(phaseText.rectTransform, new Vector2(0, 0.5f), new Vector2(73, -2), new Vector2(150, 24), new Vector2(0, 1));

        questPill = Pill("QuestPill", left.transform, new Vector2(0, 1), new Vector2(36, -110), new Vector2(420, 46), new Vector2(0, 1));
        var qi = MurasKit.Img("Diamond", questPill, MurasTheme.S("hud_quest"), Color.white);
        MurasKit.Place(qi.rectTransform, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(22, 22), new Vector2(0, 0.5f));
        questText = MurasKit.Text(questPill, "", 20, Milk, MurasKit.Font.Body, TextAlignmentOptions.MidlineLeft);
        questText.overflowMode = TextOverflowModes.Ellipsis;
        MurasKit.Place(questText.rectTransform, new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(560, 40), new Vector2(0, 0.5f));

        // ---- справа вверху: слова, очки, быстрые кнопки
        right = Group("Right", root);
        xpPill = Stat("XpPill", right.transform, new Vector2(-36, -30), "hud_tumar", out xpNum, out xpCap);
        wordsPill = Stat("WordsPill", right.transform, new Vector2(-36 - 196, -30), "hud_book", out wordsNum, out wordsCap);
        xpCap.text = Loc.T("мурас упайы", "heritage points");
        wordsCap.text = Loc.T("сөз · слов", "сөз · words");
        KeyChip(right.transform, new Vector2(-36, -110), "I", Loc.T("Капчык", "Капчык"), () => MurasNotebook.Open(MurasNotebook.Tab.Bag));
        KeyChip(right.transform, new Vector2(-36 - 160, -110), "J", Loc.T("Сөздүк", "Сөздүк"), () => MurasNotebook.Open(MurasNotebook.Tab.Words));

        // ---- центр: название предмета и кнопка действия
        center = Group("Center", root);
        namePill = Pill("NamePill", center.transform, new Vector2(0.5f, 0), new Vector2(0, 212), new Vector2(300, 84), new Vector2(0.5f, 0));
        nameText = MurasKit.Text(namePill, "", 38, Milk, MurasKit.Font.Logo, TextAlignmentOptions.Bottom);
        MurasKit.Place(nameText.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(600, 46), new Vector2(0.5f, 1));
        nameSub = MurasKit.Text(namePill, "", 18, new Color(Milk.r, Milk.g, Milk.b, 0.82f), MurasKit.Font.Body, TextAlignmentOptions.Top);
        nameSub.fontStyle = FontStyles.Italic;
        MurasKit.Place(nameSub.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(600, 26), new Vector2(0.5f, 0));

        prompt = Group("Prompt", root);
        promptPill = Pill("PromptPill", prompt.transform, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(300, 54), new Vector2(0.5f, 0));
        var cap = MurasKit.Img("Key", promptPill, MurasTheme.S("plate"), Milk);
        cap.type = Image.Type.Sliced;
        keyCap = cap.rectTransform;
        MurasKit.Place(keyCap, new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(40, 40), new Vector2(0, 0.5f));
        keyText = MurasKit.Text(cap.transform, "E", 22, MurasKit.Ink, MurasKit.Font.Head, TextAlignmentOptions.Center);
        MurasKit.Fill(keyText.rectTransform);
        promptText = MurasKit.Text(promptPill, "", 21, Milk, MurasKit.Font.Body, TextAlignmentOptions.MidlineLeft);
        MurasKit.Place(promptText.rectTransform, new Vector2(0, 0.5f), new Vector2(60, 0), new Vector2(700, 44), new Vector2(0, 0.5f));

        left.alpha = right.alpha = center.alpha = prompt.alpha = 0f;
    }

    static CanvasGroup Group(string name, Transform parent)
    {
        var rt = MurasKit.Rect(name, parent); MurasKit.Fill(rt);
        var g = rt.gameObject.AddComponent<CanvasGroup>(); g.blocksRaycasts = false; g.interactable = false;
        return g;
    }

    static RectTransform Pill(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        var img = MurasKit.Img(name, parent, MurasTheme.S("plate"), InkGlass);
        img.type = Image.Type.Sliced;
        MurasKit.Place(img.rectTransform, anchor, pos, size, pivot);
        return img.rectTransform;
    }

    RectTransform Stat(string name, Transform parent, Vector2 pos, string icon, out TMP_Text num, out TMP_Text cap)
    {
        var p = Pill(name, parent, new Vector2(1, 1), pos, new Vector2(184, 64), new Vector2(1, 1));
        var ic = MurasKit.Img("Icon", p, MurasTheme.S(icon), Color.white);
        MurasKit.Place(ic.rectTransform, new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(40, 40), new Vector2(0, 0.5f));
        num = MurasKit.Text(p, "0", 27, Milk, MurasKit.Font.Head, TextAlignmentOptions.BottomLeft);
        MurasKit.Place(num.rectTransform, new Vector2(0, 0.5f), new Vector2(62, -2), new Vector2(120, 32), new Vector2(0, 0));
        cap = MurasKit.Text(p, "", 15, new Color(Milk.r, Milk.g, Milk.b, 0.72f), MurasKit.Font.Body, TextAlignmentOptions.TopLeft);
        MurasKit.Place(cap.rectTransform, new Vector2(0, 0.5f), new Vector2(63, -2), new Vector2(120, 22), new Vector2(0, 1));
        return p;
    }

    void KeyChip(Transform parent, Vector2 pos, string key, string label, System.Action click)
    {
        var p = Pill("Chip_" + key, parent, new Vector2(1, 1), pos, new Vector2(148, 44), new Vector2(1, 1));
        var bg = p.GetComponent<Image>(); bg.raycastTarget = true;
        var b = p.gameObject.AddComponent<Button>();
        var cols = b.colors; cols.highlightedColor = new Color(1.25f, 1.2f, 1.15f); cols.pressedColor = new Color(0.8f, 0.8f, 0.8f); b.colors = cols;
        b.onClick.AddListener(() => { GameAudio.Interact(); click(); });
        var kc = MurasKit.Img("Key", p, MurasTheme.S("plate"), Milk); kc.type = Image.Type.Sliced;
        MurasKit.Place(kc.rectTransform, new Vector2(0, 0.5f), new Vector2(7, 0), new Vector2(32, 32), new Vector2(0, 0.5f));
        var kt = MurasKit.Text(kc.transform, key, 18, MurasKit.Ink, MurasKit.Font.Head, TextAlignmentOptions.Center);
        MurasKit.Fill(kt.rectTransform);
        var lt = MurasKit.Text(p, label, 19, Milk, MurasKit.Font.Body, TextAlignmentOptions.MidlineLeft);
        MurasKit.Place(lt.rectTransform, new Vector2(0, 0.5f), new Vector2(48, 0), new Vector2(96, 36), new Vector2(0, 0.5f));
    }

    // ------------------------------------------------------------------ старые плашки
    void ScanOld()
    {
        scans++;
        nextScan = Time.unscaledTime + 1.5f;
        foreach (Canvas cv in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!cv.isRootCanvas || cv.transform.IsChildOf(transform)) continue;
            foreach (Transform t in cv.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Clock": case "XPBadge": case "HintButton": case "InteractionHintPanel":
                        if (!hidden.Contains(t)) hidden.Add(t);
                        break;
                    case "QuestCard": questCard = (RectTransform)t; break;
                    case "LeftHud":
                        if (leftHud == null) { leftHud = (RectTransform)t; leftHudHome = leftHud.anchoredPosition; }
                        break;
                    case "DialoguePanel": case "QuizPanel": case "QuizPanel_Games": case "QuizPanel_Food":
                        if (!dialogPanels.Contains(t.gameObject)) dialogPanels.Add(t.gameObject);
                        break;
                }
            }
        }
    }

    void HideOld()
    {
        foreach (Transform t in hidden) if (t != null && t.localScale != Vector3.zero) t.localScale = Vector3.zero;
        if (leftHud != null && !leftHudMoved) { leftHud.anchoredPosition = leftHudHome + new Vector2(0, -86); leftHudMoved = true; }
        if (questCard != null && !cardStyled && questCard.TryGetComponent(out Image ci))
        {
            ci.sprite = MurasTheme.S("plate"); ci.type = Image.Type.Sliced; ci.color = InkGlass;   // в стиле остальных плашек
            cardStyled = true;
        }
        if (questCard != null)
        {
            Vector3 want = collapsedCache ? Vector3.zero : Vector3.one;
            if (questCard.localScale != want) questCard.localScale = want;
        }
    }

    // ------------------------------------------------------------------ кадр
    bool Hidden()
    {
        if (VillageMenu.Active || PauseMenu.IsPaused || !Modal.Free || MurasNotebook.IsOpenNow || KnowledgeTest.IsOpen) return true;
        if (SpeechPanel.Instance != null && SpeechPanel.Instance.IsShowing) return true;
        foreach (var p in dialogPanels) if (p != null && p.activeInHierarchy) return true;
        return false;
    }

    void LateUpdate()
    {
        float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        if (scans < 6 && now > nextScan) ScanOld();
        if (now > nextPref) { nextPref = now + 0.2f; collapsedCache = PlayerPrefs.GetInt(CollapsedPref, 1) == 1; }
        HideOld();

        // движение игрока: долго идёшь — углы тускнеют
        if (player != null && dt > 0f)
        {
            Vector3 d = player.position - lastPos; d.y = 0f; lastPos = player.position;
            bool moving = d.magnitude / dt > 0.6f || DebugWalk;
            if (moving) { movingTime += dt; idleTime = 0f; } else { idleTime += dt; if (idleTime > 0.6f) movingTime = 0f; }
        }
        if (DemoInput.Down(KeyCode.H) || DemoInput.Down(KeyCode.K) || Input.GetKeyDown(KeyCode.LeftAlt)) Attention(4f);

        UpdateClock();
        UpdateStats(dt);
        if (now > nextQuest) { nextQuest = now + 0.4f; UpdateQuest(); }

        bool hide = Hidden();
        bool calm = movingTime > 3.5f && now > attentionUntil && idleTime < 1.2f;
        float cornerTarget = hide ? 0f : (calm ? 0.22f : 1f);
        float speed = calm ? 0.9f : 4f;
        left.alpha = Mathf.MoveTowards(left.alpha, cornerTarget, dt * (hide ? 8f : speed));
        right.alpha = Mathf.MoveTowards(right.alpha, cornerTarget, dt * (hide ? 8f : speed));
        right.blocksRaycasts = right.interactable = right.alpha > 0.5f;
        questPill.gameObject.SetActive(collapsedCache && !string.IsNullOrEmpty(questText.text));

        UpdateCenter(hide, now, dt);
    }

    void UpdateClock()
    {
        float h = DayNightCycle.Hour;
        int hh = Mathf.FloorToInt(h) % 24, mm = Mathf.FloorToInt((h - Mathf.Floor(h)) * 60f);
        timeText.text = hh.ToString("00") + ":" + mm.ToString("00");
        string phase = DayNightCycle.PhaseName();
        if (phase != lastPhase) { if (lastPhase != null) Attention(4f); lastPhase = phase; phaseText.text = phase; }
        float night = Mathf.Clamp01(DayNightCycle.NightFactor);
        sun.color = new Color(1, 1, 1, 1f - night);
        moon.color = new Color(1, 1, 1, night);
        sun.rectTransform.localEulerAngles = new Vector3(0, 0, -h * 15f);   // лучи медленно поворачиваются
    }

    void UpdateStats(float dt)
    {
        int xp = GameManager.Instance != null ? GameManager.Instance.CurrentXP : 0;
        if (xp != lastXp) { if (lastXp >= 0) { xpPop = 1f; Attention(4f); } lastXp = xp; xpNum.text = xp.ToString(); }
        int words = Vocab.KnownCount;
        if (words != lastWords) { if (lastWords >= 0) { wordsPop = 1f; Attention(4f); } lastWords = words; wordsNum.text = words + "<size=60%><alpha=#99>/" + Vocab.Words.Count; }
        xpPop = Mathf.MoveTowards(xpPop, 0f, dt * 1.6f);
        wordsPop = Mathf.MoveTowards(wordsPop, 0f, dt * 1.6f);
        float px = Mathf.Sin(xpPop * Mathf.PI) * 0.12f, pw = Mathf.Sin(wordsPop * Mathf.PI) * 0.12f;
        xpPill.localScale = Vector3.one * (1f + px);
        wordsPill.localScale = Vector3.one * (1f + pw);
        xpNum.color = Color.Lerp(Milk, GoldC, xpPop);
        wordsNum.color = Color.Lerp(Milk, GoldC, wordsPop);
    }

    // ------------------------------------------------------------------ одна строка задания
    static readonly Regex Tags = new Regex("<[^>]+>");
    static string Plain(string s) => Tags.Replace(s ?? "", "").Trim();

    void UpdateQuest()
    {
        if (questCard == null) { questText.text = ""; return; }
        TMP_Text best = null, daily = null; float bestT = float.MinValue;
        int order = 0;
        foreach (Transform c in questCard)
        {
            if (c.name == "QuestHeader" || !c.gameObject.activeSelf) continue;
            var t = c.GetComponent<TMP_Text>();
            if (t == null || string.IsNullOrWhiteSpace(t.text)) continue;
            order++;
            string raw = t.text;
            if (!questSeen.TryGetValue(t, out string seen) || seen != raw)
            {
                questChanged[t] = seen == null ? -order : Time.unscaledTime;   // при первом взгляде — по порядку
                questSeen[t] = raw;
            }
            string[] lines = raw.Split('\n');
            string first = lines[0];
            string low = raw.ToLowerInvariant();
            bool done = first.Contains("#5FC873") || low.Contains("выполнен") || low.Contains("complete") || raw.Contains("✓");
            if (done) continue;
            if (lines.Length > 2) { if (daily == null) daily = t; continue; }       // «Күнүмдүк иштер» — список, в крайнем случае
            float when = questChanged[t];
            if (when > bestT) { bestT = when; best = t; }
        }
        if (best == null) best = daily;
        string line = "";
        if (best != null)
        {
            string[] ls = best.text.Split('\n');
            string title = Plain(ls[0]);
            string sub = ls.Length > 1 ? Plain(ls[1]).TrimStart('•', ' ') : "";
            line = "<b>" + title + "</b>" + (sub.Length > 0 ? "  <alpha=#C8>·  " + sub : "") + "   <size=80%><alpha=#80>[K]";
        }
        if (line != lastQuest)
        {
            if (lastQuest != null && line.Length > 0) Attention(5f);
            lastQuest = line; questText.text = line;
            float w = line.Length == 0 ? 0f : Mathf.Min(640f, questText.GetPreferredValues(line).x);
            questText.rectTransform.sizeDelta = new Vector2(w + 4f, 40f);
            questPill.sizeDelta = new Vector2(w + 66f, 46f);
        }
    }

    // ------------------------------------------------------------------ центр
    void UpdateCenter(bool hide, float now, float dt)
    {
        // 1) подсказка действия («E — поговорить …») — рядом с объектом
        string req = DebugPrompt ?? InteractionHint.Current;
        bool hasPrompt = !hide && !string.IsNullOrEmpty(req);
        string pKy = null, pSub = null, pId = null;
        if (hasPrompt)
        {
            string plain = Plain(req).Replace("\n", "  ");
            var m = Regex.Match(plain, @"^([A-Za-zА-Яа-я0-9]{1,5})\s*[—–-]\s*(.+)$");
            string key = m.Success ? m.Groups[1].Value : null;
            string action = m.Success ? m.Groups[2].Value.Trim() : plain;
            string verb = KyVerb(action);
            string txt = verb != null ? "<b>" + verb + "</b>  <alpha=#C8>·  " + action : action;
            keyCap.gameObject.SetActive(key != null);
            keyText.text = key ?? "";
            if (promptText.text != txt)
            {
                promptText.text = txt;
                float w = Mathf.Min(760f, promptText.GetPreferredValues(txt).x);
                promptText.rectTransform.anchoredPosition = new Vector2(key != null ? 60f : 20f, 0f);
                promptText.rectTransform.sizeDelta = new Vector2(w + 4f, 44f);
                promptPill.sizeDelta = new Vector2(w + (key != null ? 80f : 40f), 54f);
            }
            FromPrompt(action, out pKy, out pSub, out pId);
        }
        prompt.alpha = Mathf.MoveTowards(prompt.alpha, hasPrompt ? 1f : 0f, dt * 8f);

        // 2) предмет под мышкой
        if (!hide && now > nextHover) { nextHover = now + 0.08f; Hover(); }
        string ky = pKy ?? (hide ? null : hoverKy), sub = pKy != null ? pSub : hoverSub, id = pKy != null ? pId : hoverId;
        if (pKy == null && hoverKy != null && hoverId != null && !Vocab.Known(hoverId))
        {
            hoverDwell += dt;                                // подержал мышь на предмете — слово открылось
            if (hoverDwell > 1.1f) { Vocab.Unlock(hoverId); hoverDwell = -999f; }
        }
        else if (pKy == null && hoverKy == null) hoverDwell = 0f;

        bool showName = ky != null;
        if (showName)
        {
            string s = sub ?? "";
            if (nameText.text != ky || nameSub.text != s)
            {
                nameText.text = ky; nameSub.text = s;
                float w = Mathf.Max(nameText.GetPreferredValues(ky).x, nameSub.GetPreferredValues(s).x);
                namePill.sizeDelta = new Vector2(Mathf.Clamp(w + 56f, 160f, 640f), string.IsNullOrEmpty(s) ? 58f : 84f);
            }
            namePill.anchoredPosition = new Vector2(0f, hasPrompt ? 212f : 170f);
        }
        center.alpha = Mathf.MoveTowards(center.alpha, showName ? 1f : 0f, dt * 7f);
    }

    void Hover()
    {
        Transform t = DebugHover;
        if (t == null)
        {
            Camera cam = Camera.main;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Vector3 mp = Input.mousePosition;
            bool inside = mp.x >= 0 && mp.y >= 0 && mp.x <= Screen.width && mp.y <= Screen.height;
            if (cam != null && !overUi && inside && !Input.GetMouseButton(1))
            {
                var hits = Physics.RaycastAll(cam.ScreenPointToRay(mp), 70f, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits)
                {
                    if (player != null && h.transform.IsChildOf(player)) continue;
                    t = h.transform; break;
                }
                if (t != null && player != null && (t.position - player.position).sqrMagnitude > 30f * 30f && !IsBig(t)) t = null;
            }
        }
        if (t == hoverT) return;
        hoverT = t; hoverDwell = 0f;
        hoverKy = hoverSub = hoverId = null;
        if (t != null) Resolve(t, out hoverKy, out hoverSub, out hoverId);
    }

    static bool IsBig(Transform t)
    {
        string n = t.name.ToLowerInvariant();
        return n.Contains("mountain") || n.Contains("river") || n.Contains("peak");
    }

    // ------------------------------------------------------------------ словарь названий
    static void FromWord(string id, out string ky, out string sub, out string vid)
    {
        var w = Vocab.Get(id);
        if (w == null) { ky = sub = vid = null; return; }
        ky = w.ky; vid = id;
        string tr = Loc.T(w.ru, w.en);
        int cut = tr.IndexOfAny(new[] { ';', '(', '—' });
        if (cut > 0) tr = tr.Substring(0, cut).Trim();
        sub = "[" + w.latin + "]  ·  " + tr.ToLowerInvariant();
    }

    static void Named(string kyName, string ru, string en, out string ky, out string sub, out string vid)
    { ky = kyName; sub = Loc.T(ru, en); vid = null; }

    // объект → название (компоненты, затем имя объекта и родителей)
    static readonly (string pattern, string id, string ky, string ru, string en)[] NameMap =
    {
        ("yurt|boz_?uy|bozuy", "boz_uy", null, null, null),
        ("tunduk", "tunduk", null, null, null),
        ("kerege", "kerege", null, null, null),
        ("house|home|cottage|building", null, "Үй", "дом", "house"),
        ("door", null, "Эшик", "дверь", "door"),
        ("apple", "alma", null, null, null),
        ("sheep|ram\\b|lamb", "koy", null, null, null),
        ("goat", "echki", null, null, null),
        ("cow|bull|calf", "uy", null, null, null),
        ("horse|pony", "at", null, null, null),
        ("dog|puppy", "it", null, null, null),
        ("eagle", "burkut", null, null, null),
        ("magpie", "sagyzgan", null, null, null),
        ("campfire|bonfire|fire", null, "Коломто", "очаг, костёр", "hearth, campfire"),
        ("kazan|cauldron", "kazan", null, null, null),
        ("komuz", "komuz", null, null, null),
        ("shyrdak|carpet|rug", "shyrdak", null, null, null),
        ("stall|bazaar|market|shop", "bazar", null, null, null),
        ("bucket", "chaka", null, null, null),
        ("firewood|woodpile|logpile", "otun", null, null, null),
        ("chuko|knuckle", "chuko", null, null, null),
        ("dastorkon|table", "dastorkon", null, null, null),
        ("bread|nan\\b", "nan", null, null, null),
        ("fish", "balyk", null, null, null),
        ("river|stream|water", "dariya", null, null, null),
        ("mountain|peak|cliff", "too", null, null, null),
        ("lamp|lantern|light_?pole", null, "Чырак", "фонарь", "lamp"),
        ("bench", null, "Отургуч", "скамейка", "bench"),
        ("well\\b|well_", null, "Кудук", "колодец", "well"),
        ("cart|wagon|araba", null, "Араба", "телега", "cart"),
        ("bridge", null, "Көпүрө", "мост", "bridge"),
        ("fence|gate", null, "Тосмо", "забор", "fence"),
        ("flag", null, "Желек", "флаг", "flag"),
        ("hay|haystack", null, "Чөп", "сено", "hay"),
        ("birch", null, "Кайың", "берёза", "birch"),
        ("tree|pine|spruce|poplar|oak|willow", null, "Дарак", "дерево", "tree"),
        ("flower", null, "Гүл", "цветок", "flower"),
        ("bush|shrub", null, "Бадал", "куст", "bush"),
        ("rock|stone|boulder", null, "Таш", "камень", "stone"),
        ("bird", null, "Куш", "птица", "bird"),
    };

    static readonly Regex Ignore = new Regex("ground|terrain|plane|grass|road|path|floor|trail|zone|portal|player|wall_?collider|invisible|bounds|water_?plane_?bottom", RegexOptions.IgnoreCase);

    static void Resolve(Transform t, out string ky, out string sub, out string id)
    {
        ky = sub = id = null;
        for (Transform x = t; x != null; x = x.parent)
        {
            if (x.TryGetComponent(out VillagerTalk vt)) { Named(vt.speakerKey, Loc.T("житель айыла", "villager"), "villager", out ky, out sub, out id); return; }
            if (x.GetComponent<NPCInteraction>() != null) { Named("Айбек", "друг · гид", "friend · guide", out ky, out sub, out id); return; }
            if (x.GetComponent<ApplePickup>() != null) { FromWord("alma", out ky, out sub, out id); return; }
            if (x.GetComponent<ShopTrader>() != null) { FromWord("soodager", out ky, out sub, out id); return; }
            if (x.GetComponent<KomuzMusician>() != null) { FromWord("komuzchu", out ky, out sub, out id); return; }
            if (x.GetComponent<EagleHunter>() != null) { FromWord("burkutchu", out ky, out sub, out id); return; }
            if (x.GetComponent<ShyrdakStation>() != null) { FromWord("shyrdak", out ky, out sub, out id); return; }
            if (x.GetComponent<FishingSpot>() != null) { FromWord("dariya", out ky, out sub, out id); return; }
            if (x.GetComponent<HouseDoor>() != null) { Named("Эшик", "дверь", "door", out ky, out sub, out id); return; }
        }
        int depth = 0;
        for (Transform x = t; x != null && depth < 6; x = x.parent, depth++)
        {
            string n = x.name;
            if (depth == 0 && Ignore.IsMatch(n)) return;                 // земля, дорога — без подписи
            foreach (var e in NameMap)
            {
                if (!Regex.IsMatch(n, e.pattern, RegexOptions.IgnoreCase)) continue;
                if (e.id != null) FromWord(e.id, out ky, out sub, out id);
                else Named(e.ky, e.ru, e.en, out ky, out sub, out id);
                if (ky != null) return;
            }
        }
    }

    // текст подсказки → объект
    static readonly (string pattern, string id, string ky, string ru, string en)[] PromptMap =
    {
        ("айбек|aibek", null, "Айбек", "друг · гид", "friend · guide"),
        ("манас", "manaschy", null, null, null),
        ("нурлан|комуз|komuz", "komuz", null, null, null),
        ("шырдак|shyrdak", "shyrdak", null, null, null),
        ("беркут|eagle|болот", "burkut", null, null, null),
        ("бешбармак|beshbarmak|казан", "kazan", null, null, null),
        ("продукт|groceries", null, "Азык-түлүк", "продукты", "groceries"),
        ("рыбач|fishing", "balyk", null, null, null),
        ("гнезд|сорок|magpie", "sagyzgan", null, null, null),
        ("ордо|ordo", "ordo", null, null, null),
        ("көк бөрү|kök|кок-бору", "kok_boru", null, null, null),
        ("ат чабыш|скачк|at chabysh", "at_chabysh", null, null, null),
        ("яблок|apple", "alma", null, null, null),
        ("юрт|yurt|кереге|уук|түндүк", "boz_uy", null, null, null),
        ("овц|кой|sheep", "koy", null, null, null),
        ("дров|firewood|отун", "otun", null, null, null),
        ("вод|ведр|water|bucket", "chaka", null, null, null),
        ("чүкө|чуко|chuko", "chuko", null, null, null),
        ("товар|купить|базар|bazaar|buy|asan|асан", "soodager", null, null, null),
        ("дом|house|войти|зайти", null, "Үй", "дом", "house"),
    };

    void FromPrompt(string action, out string ky, out string sub, out string id)
    {
        ky = sub = id = null;
        string low = action.ToLowerInvariant();
        if (low.StartsWith("поговорить с") || low.StartsWith("talk to"))
        {
            // житель рядом — берём его имя
            VillagerTalk best = null; float bd = 25f;
            if (player != null)
                foreach (var v in FindObjectsByType<VillagerTalk>(FindObjectsSortMode.None))
                {
                    float d = (v.transform.position - player.position).sqrMagnitude;
                    if (d < bd) { bd = d; best = v; }
                }
            if (best != null && !low.Contains("айбек") && !low.Contains("aibek")) { Named(best.speakerKey, "житель айыла", "villager", out ky, out sub, out id); return; }
        }
        foreach (var e in PromptMap)
        {
            if (!Regex.IsMatch(low, e.pattern)) continue;
            if (e.id != null) FromWord(e.id, out ky, out sub, out id);
            else Named(e.ky, e.ru, e.en, out ky, out sub, out id);
            if (ky != null) return;
        }
    }

    static readonly (string ru, string ky)[] Verbs =
    {
        ("поговорить", "Сүйлөшүү"), ("talk", "Сүйлөшүү"),
        ("сорвать", "Үзүү"), ("pick", "Үзүү"),
        ("взять", "Алуу"), ("take", "Алуу"), ("подобрать", "Алуу"),
        ("сыграть", "Ойноо"), ("play", "Ойноо"),
        ("порыбачить", "Балык кармоо"), ("go fishing", "Балык кармоо"),
        ("готовить", "Тамак бышыруу"), ("cook", "Тамак бышыруу"),
        ("украсить", "Кооздоо"), ("decorate", "Кооздоо"),
        ("пересчитать", "Саноо"), ("count", "Саноо"),
        ("послушать", "Угуу"), ("listen", "Угуу"),
        ("помочь", "Жардам берүү"), ("help", "Жардам берүү"),
        ("заглянуть", "Кароо"), ("look", "Кароо"), ("посмотреть", "Кароо"),
        ("попросить", "Суроо"), ("ask", "Суроо"),
        ("войти", "Кирүү"), ("зайти", "Кирүү"), ("enter", "Кирүү"),
        ("выйти", "Чыгуу"), ("exit", "Чыгуу"),
        ("открыть", "Ачуу"), ("open", "Ачуу"),
        ("купить", "Сатып алуу"), ("buy", "Сатып алуу"),
        ("собрать", "Чогултуу"), ("collect", "Чогултуу"),
        ("отнести", "Алып баруу"), ("принести", "Алып келүү"),
        ("поставить", "Коюу"), ("положить", "Коюу"), ("place", "Коюу"),
        ("ат чабыш", "Чабышуу"), ("скачки", "Чабышуу"),
        ("казан", "Казан"),
    };

    static string KyVerb(string action)
    {
        string low = action.ToLowerInvariant();
        foreach (var v in Verbs) if (low.StartsWith(v.ru)) return v.ky;
        return null;
    }

    // ------------------------------------------------------------------ для редактора
    public static string DebugHoverNearest()
    {
        if (inst == null || inst.player == null) return "HUD нет";
        Transform best = null; float bd = 30f * 30f; string name = null;
        foreach (var col in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (col.isTrigger || col.transform.IsChildOf(inst.player)) continue;
            float d = (col.transform.position - inst.player.position).sqrMagnitude;
            if (d > bd || d < 4f) continue;
            Resolve(col.transform, out string ky, out _, out _);
            if (ky == null) continue;
            bd = d; best = col.transform; name = ky;
        }
        DebugHover = best;
        return best != null ? best.name + " → " + name : "ничего рядом";
    }
}
