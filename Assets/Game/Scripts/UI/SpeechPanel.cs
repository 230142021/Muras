using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Панель реплик NPC (стиль Animal Crossing + Hades): крупный портрет в полроста слева,
/// кремовое «облачко» с хвостиком, цветная табличка с именем и текст, который печатается по буквам.
/// Кыргызские слова подсвечиваются (KyrgyzText): терракотовые — из словаря, с подсказкой-переводом при наведении.
/// Портрет «живёт»: покачивается, пока говорит, и показывает эмоции (сердечко, «?», «!», «…»).
/// Квесты пишут в текст как раньше: «Аксакал: ...», «Эже: ...» — панель сама узнаёт, кто говорит.
/// Картинки NPC — Resources/MURAS/Busts/*.png.
/// </summary>
public class SpeechPanel : MonoBehaviour
{
    [System.Serializable]
    public class Speaker
    {
        public string key = "Аксакал";
        public string displayName = "Аксакал";
        public string role = "старейшина";
        public string roleEn = "elder";
        public Sprite portrait;
        [Range(0.5f, 2f)] public float voicePitch = 1f;
        [Tooltip("NPC в полроста (если пусто — берётся из Resources/MURAS/Busts)")]
        public Sprite bust;
    }

    public TMP_Text text;
    public Image portrait;            // NPC в полроста
    public GameObject nameTag;
    public TMP_Text nameText;
    public TMP_Text roleText;
    public float charactersPerSecond = 45f;
    public float textLeftWithPortrait = 200f;   // не используется, оставлено для совместимости
    public float textLeftWithout = 36f;
    public List<Speaker> speakers = new List<Speaker>();

    public static SpeechPanel Instance { get; private set; }

    /// <summary>Сейчас на экране есть реплика.</summary>
    public bool IsShowing => text != null && !string.IsNullOrEmpty(text.text) && gameObject.activeInHierarchy;

    /// <summary>Закрыть реплику (кнопка ✕ или Esc).</summary>
    public void Close()
    {
        if (text != null) text.text = "";
        GameAudio.StopBabble();
    }

    // имя говорящего → картинка в Resources/MURAS/Busts
    private static readonly Dictionary<string, string> BustFiles = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "Аксакал", "aksakal" }, { "Эже", "ezhe" }, { "Бала", "bala" }, { "Кыз", "kyz" },
        { "Айбек", "aibek" }, { "Aibek", "aibek" }, { "Апа", "apa" }, { "Байке", "baike" },
        { "Чабан", "chaban" }, { "Болот", "bolot" }, { "Bolot", "bolot" },
        { "Асан", "asan" }, { "Нурлан", "nurlan" }, { "Эрмек", "ermek" }, { "Актан", "aktan" }, { "Бунтарь", "buntar" }, { "Анас", "buntar" }, { "Манасчы", "manaschy" },
    };

    // цвет таблички с именем — у каждого свой
    static readonly Color[] TagColors =
    {
        new Color32(181, 69, 47, 255), new Color32(62, 90, 140, 255), new Color32(86, 130, 58, 255),
        new Color32(170, 120, 40, 255), new Color32(122, 74, 126, 255), new Color32(46, 125, 116, 255),
    };

    public static Color TagColor(string name)
    {
        int h = 0; foreach (char ch in name ?? "") h = h * 31 + ch;
        return TagColors[Mathf.Abs(h) % TagColors.Length];
    }

    static readonly Color Milk = new Color32(250, 246, 238, 250);
    static readonly Color Ink = new Color32(44, 34, 30, 255);

    private string shown;
    private float reveal;
    private bool typing;

    private RectTransform panelRt, bustRt, tagRt, roleRt, textRt, chevronRt, bubbleRt, tailRt, closeRt;
    private Image chevron, tagImg;
    private TMP_Text hint;
    private BustEmote emote;
    private Speaker lastSpeaker;
    private float lastLineTime = -100f;
    private float bustAnim, bustIn = 1f;

    private void Awake()
    {
        Instance = this;
        AddMissingSpeakers();
        BuildLayout();
    }

    // ------------------------------------------------------------------ оформление

    static Sprite Load(string path)
    {
        Texture2D t = Resources.Load<Texture2D>(path);
        if (t == null) return null;
        t.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0f), 100f);
    }

    void AddMissingSpeakers()
    {
        void Add(string key, string role, string roleEn, float pitch, string display = null)
        {
            if (speakers.Exists(s => string.Equals(s.key, key, System.StringComparison.OrdinalIgnoreCase))) return;
            speakers.Add(new Speaker { key = key, displayName = display ?? key, role = role, roleEn = roleEn, voicePitch = pitch });
        }
        Add("Асан", "торговец", "trader", 0.9f);
        Add("Нурлан", "комузчу", "komuz player", 0.95f);
        Add("Эрмек", "чабандес", "horse rider", 1.0f);
        Add("Болот", "бүркүтчү", "eagle hunter", 0.85f);
        Add("Апа", "мастерица шырдака", "shyrdak master", 0.85f);
        Add("Актан", "участковый", "district officer", 0.82f, "Актан Турдакунович");
        Add("Бунтарь", "местный бунтарь", "local rebel", 1.05f, "Анас");
        Add("Манасчы", "сказитель «Манаса»", "Manas storyteller", 0.72f);

        foreach (Speaker s in speakers)
            if (s.bust == null && BustFiles.TryGetValue(s.key, out string file))
                s.bust = Load("MURAS/Busts/" + file);
    }

    void BuildLayout()
    {
        panelRt = (RectTransform)transform;
        panelRt.anchorMin = new Vector2(0f, 0f);
        panelRt.anchorMax = new Vector2(1f, 0f);
        panelRt.pivot = new Vector2(0.5f, 0f);
        panelRt.offsetMin = Vector2.zero; panelRt.offsetMax = Vector2.zero;
        panelRt.anchoredPosition = new Vector2(0f, 26f);
        panelRt.sizeDelta = new Vector2(0f, 236f);

        // сама панель прозрачная — видно только облачко
        Image bg = GetComponent<Image>();
        if (bg != null) { bg.sprite = null; bg.color = new Color(0, 0, 0, 0); bg.raycastTarget = false; }
        foreach (Outline o in GetComponents<Outline>()) o.enabled = false;
        foreach (Shadow s in GetComponents<Shadow>()) s.enabled = false;
        foreach (Transform c in transform) if (c.name == "TopLine") c.gameObject.SetActive(false);

        // облачко: тень, кремовая плашка и хвостик к портрету
        var shadow = MurasKit.Img("BubbleShadow", transform, MurasTheme.S("shadow"), new Color(0, 0, 0, 0.35f));
        shadow.type = Image.Type.Sliced;
        shadowRt = shadow.rectTransform;
        var bubble = MurasKit.Img("Bubble", transform, MurasTheme.S("plate"), Milk);
        bubble.type = Image.Type.Sliced;
        bubbleRt = bubble.rectTransform;
        bubbleRt.anchorMin = Vector2.zero; bubbleRt.anchorMax = Vector2.one;
        var tail = MurasKit.Img("Tail", bubbleRt, MurasTheme.S("bubble_tail"), Milk);
        tailRt = tail.rectTransform; tailRt.anchorMin = tailRt.anchorMax = new Vector2(0f, 0f); tailRt.pivot = new Vector2(1f, 0.5f);
        tailRt.anchoredPosition = new Vector2(4f, 120f); tailRt.sizeDelta = new Vector2(30f, 46f);

        // NPC в полроста — слева, крупно
        if (portrait != null)
        {
            bustRt = portrait.rectTransform;
            bustRt.anchorMin = bustRt.anchorMax = new Vector2(0f, 0f);
            bustRt.pivot = new Vector2(0.5f, 0f);
            bustRt.sizeDelta = new Vector2(540f, 720f);
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            foreach (Outline o in portrait.GetComponents<Outline>()) o.enabled = false;
            foreach (Transform c in portrait.transform) c.gameObject.SetActive(false);
            emote = portrait.GetComponent<BustEmote>() ?? portrait.gameObject.AddComponent<BustEmote>();
            portrait.transform.SetAsFirstSibling();   // портрет за облачком
        }

        // табличка с именем (как в Animal Crossing — цветная, чуть наклонена)
        if (nameTag != null)
        {
            tagRt = (RectTransform)nameTag.transform;
            tagRt.SetParent(bubbleRt, false);
            tagRt.anchorMin = tagRt.anchorMax = new Vector2(0f, 1f); tagRt.pivot = new Vector2(0f, 0.5f);
            tagRt.anchoredPosition = new Vector2(34f, 4f); tagRt.sizeDelta = new Vector2(220f, 54f);
            tagRt.localRotation = Quaternion.Euler(0, 0, 2.5f);
            tagImg = nameTag.GetComponent<Image>();
            if (tagImg != null) { tagImg.sprite = MurasTheme.S("plate"); tagImg.type = Image.Type.Sliced; tagImg.color = TagColors[0]; tagImg.preserveAspect = false; }
            foreach (Outline o in nameTag.GetComponents<Outline>()) o.enabled = false;
            if (nameText != null)
            {
                RectTransform nr = nameText.rectTransform;
                nr.anchorMin = Vector2.zero; nr.anchorMax = Vector2.one;
                nr.offsetMin = new Vector2(20f, 0f); nr.offsetMax = new Vector2(-20f, 0f);
                nameText.alignment = TextAlignmentOptions.Center;
                nameText.fontSize = 30; nameText.fontStyle = FontStyles.Normal;
                nameText.color = new Color32(250, 244, 232, 255);
                nameText.enableAutoSizing = false;
                MurasKit.SetFont(nameText, MurasKit.Font.Head);
            }
        }
        if (roleText != null)
        {
            roleRt = roleText.rectTransform;
            roleRt.SetParent(bubbleRt, false);
            roleRt.anchorMin = roleRt.anchorMax = new Vector2(1f, 1f); roleRt.pivot = new Vector2(1f, 1f);
            roleRt.anchoredPosition = new Vector2(-76f, -16f); roleRt.sizeDelta = new Vector2(420f, 28f);
            roleText.fontSize = 19; roleText.fontStyle = FontStyles.Italic;
            roleText.color = new Color(Ink.r, Ink.g, Ink.b, 0.55f);
            roleText.alignment = TextAlignmentOptions.TopRight;
            MurasKit.SetFont(roleText, MurasKit.Font.Body);
        }

        // текст
        if (text != null)
        {
            textRt = text.rectTransform;
            textRt.SetParent(bubbleRt, false);
            textRt.anchorMin = Vector2.zero; textRt.anchorMax = Vector2.one;
            textRt.pivot = new Vector2(0.5f, 0.5f);
            textRt.offsetMin = new Vector2(50f, 44f); textRt.offsetMax = new Vector2(-70f, -50f);
            text.fontSize = 30;
            text.color = Ink;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.richText = true;
            text.enableAutoSizing = true; text.fontSizeMin = 22; text.fontSizeMax = 30;
            MurasKit.SetFont(text, MurasKit.Font.Body);
            KyrgyzTooltip.Register(text);
        }

        // стрелка «дальше» и подсказка
        var chev = MurasKit.Img("NextArrow", bubbleRt, Load("MURAS/Dialog/chevron") ?? MurasTheme.S("bubble_tail"), new Color32(181, 69, 47, 255));
        chevron = chev; chevronRt = chev.rectTransform;
        chevronRt.anchorMin = chevronRt.anchorMax = new Vector2(1f, 0f); chevronRt.pivot = new Vector2(0.5f, 0.5f);
        chevronRt.sizeDelta = new Vector2(30f, 18f);

        hint = MurasKit.Text(bubbleRt, "", 16, new Color(Ink.r, Ink.g, Ink.b, 0.45f), MurasKit.Font.Body, TextAlignmentOptions.BottomLeft);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0f, 0f);
        hint.rectTransform.pivot = new Vector2(0f, 0f);
        hint.rectTransform.anchoredPosition = new Vector2(50f, 12f);
        hint.rectTransform.sizeDelta = new Vector2(700f, 24f);

        // крестик — правый верхний угол облачка
        Transform close = transform.Find("CloseButton");
        if (close != null)
        {
            closeRt = (RectTransform)close;
            closeRt.SetParent(bubbleRt, false);
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f); closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-14f, -12f); closeRt.sizeDelta = new Vector2(44f, 44f);
            foreach (var img in close.GetComponentsInChildren<Image>(true)) { if (img.transform == close) { img.sprite = MurasTheme.S("circle"); img.color = new Color32(232, 219, 194, 255); } }
            foreach (var t in close.GetComponentsInChildren<TMP_Text>(true)) t.color = Ink;
        }

        ApplyLayout(false);
    }

    RectTransform shadowRt;

    const float BustCenter = 300f;

    void ApplyLayout(bool hasSpeaker)
    {
        float left = hasSpeaker ? 560f : 300f, right = hasSpeaker ? 120f : 300f;
        if (bubbleRt != null) { bubbleRt.offsetMin = new Vector2(left, 0f); bubbleRt.offsetMax = new Vector2(-right, 0f); }
        if (shadowRt != null)
        {
            shadowRt.anchorMin = Vector2.zero; shadowRt.anchorMax = Vector2.one;
            shadowRt.offsetMin = new Vector2(left - 34f, -44f); shadowRt.offsetMax = new Vector2(-right + 34f, 26f);
        }
        if (tailRt != null) tailRt.gameObject.SetActive(hasSpeaker);
        if (textRt != null) textRt.offsetMax = new Vector2(-70f, hasSpeaker ? -50f : -34f);
    }

    // ------------------------------------------------------------------ работа

    private void LateUpdate()
    {
        if (text == null) return;

        if (text.text != shown)
            OnNewText(text.text);

        bool visible = IsShowing;
        if (bubbleRt != null && bubbleRt.gameObject.activeSelf != visible) { bubbleRt.gameObject.SetActive(visible); if (shadowRt != null) shadowRt.gameObject.SetActive(visible); }
        if (!visible && portrait != null && portrait.enabled) portrait.enabled = false;

        if (typing)
        {
            reveal += charactersPerSecond * Time.deltaTime;
            int total = text.textInfo != null ? text.textInfo.characterCount : shown.Length;
            if (reveal >= total && total > 0)
            {
                typing = false;
                text.maxVisibleCharacters = 99999;
            }
            else text.maxVisibleCharacters = Mathf.FloorToInt(reveal);
        }

        // портрет: появляется слева, покачивается, пока говорит, «дышит», когда молчит, и прыгает/качается от эмоций
        if (bustRt != null && portrait.enabled)
        {
            bustAnim += Time.deltaTime;
            bustIn = Mathf.MoveTowards(bustIn, 1f, Time.deltaTime * 5f);
            float ease = 1f - (1f - bustIn) * (1f - bustIn);
            float bob = typing ? Mathf.Abs(Mathf.Sin(bustAnim * 9f)) * 6f : Mathf.Sin(bustAnim * 2f) * 1.5f;
            float tilt = typing ? Mathf.Sin(bustAnim * 4.5f) * 1.2f : 0f;
            Vector2 em = emote != null ? emote.Offset : Vector2.zero;
            bustRt.anchoredPosition = new Vector2(BustCenter - (1f - ease) * 70f + em.x, -26f + bob + em.y);
            bustRt.localRotation = Quaternion.Euler(0f, 0f, tilt);
            float breathe = 1f + Mathf.Sin(bustAnim * 2f) * 0.006f;
            bustRt.localScale = new Vector3(breathe, breathe, 1f);
            Color c = portrait.color; c.a = ease; portrait.color = c;
        }

        if (chevron != null)
        {
            chevron.enabled = !typing && visible;
            if (chevron.enabled) chevronRt.anchoredPosition = new Vector2(-40f, 26f + Mathf.Abs(Mathf.Sin(Time.time * 3f)) * 5f);
        }
        if (hint != null) hint.text = visible ? Loc.T("Esc — закрыть   ·   наведи на <color=#B5452F><b>слово</b></color> — перевод", "Esc — close   ·   hover a <color=#B5452F><b>word</b></color> — translation") : "";
    }

    private void OnNewText(string raw)
    {
        Speaker speaker = null;
        string body = raw ?? "";
        int colon = body.IndexOf(':');
        if (colon > 0 && colon < 18)
        {
            string key = body.Substring(0, colon).Trim();
            speaker = speakers.Find(s => string.Equals(s.key, key, System.StringComparison.OrdinalIgnoreCase));
            if (speaker != null) body = body.Substring(colon + 1).TrimStart();
        }

        string plain = body;
        string pretty = KyrgyzText.Highlight(body);
        shown = pretty;
        text.text = pretty;

        bool hasSpeaker = speaker != null && !string.IsNullOrEmpty(body);

        if (string.IsNullOrEmpty(body))
        {
            typing = false;
            GameAudio.StopBabble();
            return;
        }

        if (hasSpeaker)
        {
            bool sameTalk = lastSpeaker != null && Time.time - lastLineTime < 25f;
            bool newFace = lastSpeaker == null || lastSpeaker.displayName != speaker.displayName;
            if (newFace || !sameTalk) bustIn = 0f;
            lastSpeaker = speaker;
            lastLineTime = Time.time;
        }

        Sprite bust = hasSpeaker ? (speaker.bust != null ? speaker.bust : speaker.portrait) : null;
        if (portrait != null)
        {
            portrait.enabled = bust != null;
            if (bust != null) portrait.sprite = bust;
        }
        if (nameTag != null) nameTag.SetActive(hasSpeaker);
        if (hasSpeaker)
        {
            if (nameText != null)
            {
                nameText.text = speaker.displayName;
                float w = Mathf.Max(180f, nameText.GetPreferredValues(speaker.displayName).x + 48f);
                if (tagRt != null) tagRt.sizeDelta = new Vector2(w, 54f);
            }
            if (tagImg != null) tagImg.color = TagColor(speaker.displayName);
            if (roleText != null) roleText.text = Loc.T(speaker.role, speaker.roleEn);
            var k = BustEmote.FromText(plain);
            if (k.HasValue && emote != null && portrait.enabled) emote.Play(k.Value);
        }
        else if (roleText != null) roleText.text = "";

        ApplyLayout(hasSpeaker && portrait != null && portrait.enabled);

        reveal = 0f;
        typing = true;
        text.maxVisibleCharacters = 0;
        if (hasSpeaker) GameAudio.Babble(plain, speaker.voicePitch, speaker.key);
    }
}
