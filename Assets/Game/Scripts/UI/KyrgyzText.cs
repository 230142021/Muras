using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Подсветка кыргызских слов в репликах (как в Animal Crossing — цветные ключевые слова):
///  • слова из словаря «Сөздүк» — терракотовые, при наведении мыши всплывает подсказка с переводом,
///    по клику звучит озвучка (если записана);
///  • прочие кыргызские слова (с буквами ң, ө, ү) — бирюзовые.
/// </summary>
public static class KyrgyzText
{
    public const string WordColor = "#B5452F";
    public const string KyColor = "#2E7D74";

    static List<(Regex re, Vocab.Word w)> patterns;
    static readonly Regex KyLetters = new Regex(@"(?<!\p{L})\p{L}*[ңөүҢӨҮ]\p{L}*", RegexOptions.Compiled);
    static readonly Regex Tags = new Regex(@"<[^>]*>", RegexOptions.Compiled);

    static void Build()
    {
        patterns = new List<(Regex, Vocab.Word)>();
        var words = new List<Vocab.Word>(Vocab.Words);
        words.Sort((a, b) => b.ky.Length.CompareTo(a.ky.Length));   // сначала длинные: «боз үй» раньше «үй»
        foreach (var w in words)
        {
            string ky = w.ky.Replace("?", "").Trim();
            if (ky.Length < 2) continue;
            // короткие слова (ат, эл, кар…) — только целиком; длинные — с кыргызскими окончаниями
            string tail = ky.Length <= 3 ? "" : @"\p{L}{0,5}";
            var re = new Regex(@"(?<!\p{L})" + Regex.Escape(ky) + tail + @"(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            patterns.Add((re, w));
        }
    }

    /// <summary>Строка с тегами &lt;link&gt; и цветом для кыргызских слов. Существующие теги не трогаются.</summary>
    public static string Highlight(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        if (s.Contains("<link=\"w:")) return s;   // уже подсвечено
        if (patterns == null) Build();

        // разбиваем на теги и текст, подсвечиваем только текст
        var parts = new List<(bool tag, string s)>();
        int pos = 0;
        foreach (Match m in Tags.Matches(s))
        {
            if (m.Index > pos) parts.Add((false, s.Substring(pos, m.Index - pos)));
            parts.Add((true, m.Value));
            pos = m.Index + m.Length;
        }
        if (pos < s.Length) parts.Add((false, s.Substring(pos)));

        var sb = new StringBuilder();
        var tokens = new List<string>();
        foreach (var p in parts)
        {
            if (p.tag) { sb.Append(p.s); continue; }
            string t = p.s;
            foreach (var (re, w) in patterns)
            {
                t = re.Replace(t, m =>
                {
                    tokens.Add("<link=\"w:" + w.id + "\"><color=" + WordColor + "><b>" + m.Value + "</b></color></link>");
                    return "\u0001" + (tokens.Count - 1) + "\u0002";
                });
            }
            t = KyLetters.Replace(t, m =>
            {
                tokens.Add("<color=" + KyColor + ">" + m.Value + "</color>");
                return "\u0001" + (tokens.Count - 1) + "\u0002";
            });
            sb.Append(t);
        }
        string res = sb.ToString();
        if (tokens.Count == 0) return res;
        return Regex.Replace(res, "\u0001(\\d+)\u0002", m => tokens[int.Parse(m.Groups[1].Value)]);
    }
}

/// <summary>Подсказка с переводом при наведении на подсвеченное слово (и озвучка по клику).</summary>
public class KyrgyzTooltip : MonoBehaviour
{
    static readonly List<TMP_Text> texts = new List<TMP_Text>();
    static KyrgyzTooltip instance;

    public static void Register(TMP_Text t)
    {
        if (t == null || texts.Contains(t)) return;
        texts.Add(t);
        Ensure();
    }

    static void Ensure()
    {
        if (instance != null) return;
        instance = new GameObject("KyrgyzTooltip").AddComponent<KyrgyzTooltip>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { texts.Clear(); instance = null; }

    /// <summary>Для проверки из редактора: «наводит» мышь на первое подсвеченное слово.</summary>
    public static bool DebugPin;

    static Vector3 DebugPoint(Vector3 fallback)
    {
        foreach (var t in texts)
        {
            if (t == null || !t.isActiveAndEnabled || t.textInfo == null || t.textInfo.linkCount == 0) continue;
            var li = t.textInfo.linkInfo[0];
            var ci = t.textInfo.characterInfo[li.linkTextfirstCharacterIndex];
            Vector3 wp = t.transform.TransformPoint((ci.bottomLeft + ci.topRight) * 0.5f);
            Camera cam = t.canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : t.canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(cam, wp);
        }
        return fallback;
    }

    RectTransform box;
    TMP_Text label;
    CanvasGroup group;
    string shownId;

    void Awake()
    {
        var cgo = new GameObject("TooltipCanvas", typeof(Canvas), typeof(CanvasScaler));
        cgo.transform.SetParent(transform, false);
        var c = cgo.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 650;
        var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        new GameObject("__MurasStyled").transform.SetParent(cgo.transform, false);
        var img = MurasKit.Img("Tooltip", cgo.transform, MurasTheme.S("plate"), new Color32(44, 34, 30, 242));
        img.type = Image.Type.Sliced;
        box = img.rectTransform; box.anchorMin = box.anchorMax = Vector2.zero; box.pivot = new Vector2(0.5f, 0f);
        group = img.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false;
        label = MurasKit.Text(img.transform, "", 22, new Color32(250, 244, 232, 255), MurasKit.Font.Body, TextAlignmentOptions.Center);
        MurasKit.Fill(label.rectTransform); label.rectTransform.offsetMin = new Vector2(18, 10); label.rectTransform.offsetMax = new Vector2(-18, -10);
        DontDestroyOnLoad(gameObject);
    }

    void LateUpdate()
    {
        string id = null;
        TMP_Text over = null;
        Vector3 mouse = Input.mousePosition;
        texts.RemoveAll(t => t == null);
        if (DebugPin) mouse = DebugPoint(mouse);
        foreach (var t in texts)
        {
            if (!t.isActiveAndEnabled || t.canvas == null || !t.canvas.enabled) continue;
            Camera cam = t.canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : t.canvas.worldCamera;
            int li = TMP_TextUtilities.FindIntersectingLink(t, mouse, cam);
            if (li < 0) continue;
            var info = t.textInfo.linkInfo[li];
            // невидимые ещё буквы (печатается) не считаются
            if (info.linkTextfirstCharacterIndex >= t.maxVisibleCharacters) continue;
            string lid = info.GetLinkID();
            if (lid.StartsWith("w:")) { id = lid.Substring(2); over = t; break; }
        }

        if (id != null)
        {
            var w = Vocab.Get(id);
            if (w != null)
            {
                if (id != shownId)
                {
                    shownId = id;
                    bool audio = WordAudio.Has(id);
                    label.text = "<b><color=#E8B04A>" + w.ky + "</color></b>  <size=80%><alpha=#B0>[" + w.latin + "]</size><alpha=#FF>\n" + Loc.T(w.ru, w.en) +
                                 (audio ? "\n<size=70%><alpha=#90>" + Loc.T("клик — послушать", "click — listen") : "");
                    Vector2 pref = label.GetPreferredValues(label.text, 520, 400);
                    box.sizeDelta = new Vector2(Mathf.Min(560, pref.x + 40), pref.y + 24);
                    label.textWrappingMode = TextWrappingModes.Normal;
                }
                var canvasRt = (RectTransform)box.parent;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, mouse, null, out Vector2 local);
                Vector2 p = local + canvasRt.rect.size * 0.5f + new Vector2(0, 28);
                float hw = box.sizeDelta.x * 0.5f;
                p.x = Mathf.Clamp(p.x, hw + 10, canvasRt.rect.width - hw - 10);
                box.anchoredPosition = p;
                group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime * 10f);
                if (Input.GetMouseButtonDown(0)) WordAudio.Play(id);
                return;
            }
        }
        shownId = null;
        group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime * 10f);
    }
}

/// <summary>Подсвечивает кыргызские слова в тексте, который меняют другие скрипты (вопросы викторин).</summary>
public class KyrgyzHighlight : MonoBehaviour
{
    TMP_Text t;
    string last;
    void Awake() { t = GetComponent<TMP_Text>(); KyrgyzTooltip.Register(t); }
    void LateUpdate()
    {
        if (t == null || t.text == last) return;
        last = KyrgyzText.Highlight(t.text);
        if (last != t.text) t.text = last;
    }
}

/// <summary>Эмоции портрета (как в Hades): облачко над головой и движение — прыжок от радости, покачивание при ошибке.</summary>
public class BustEmote : MonoBehaviour
{
    public enum Kind { Heart, Question, Excl, Dots }

    Image bubble;
    float shown = -10f, hopT = -10f, shakeT = -10f;
    RectTransform rt;

    public Vector2 Offset
    {
        get
        {
            float now = Time.unscaledTime, y = 0f, x = 0f;
            float h = now - hopT; if (h < 0.5f) y = Mathf.Sin(h / 0.5f * Mathf.PI) * 26f;
            float s = now - shakeT; if (s < 0.45f) x = Mathf.Sin(s * 55f) * 9f * (1f - s / 0.45f);
            return new Vector2(x, y);
        }
    }

    void Awake() => rt = (RectTransform)transform;

    public void Play(Kind k)
    {
        if (bubble == null)
        {
            bubble = MurasKit.Img("Emote", transform, null, Color.white);
            var b = bubble.rectTransform; b.anchorMin = b.anchorMax = new Vector2(0.64f, 0.7f); b.pivot = new Vector2(0f, 0f); b.sizeDelta = new Vector2(96, 96);
        }
        string file = k == Kind.Heart ? "emote_heart" : k == Kind.Question ? "emote_question" : k == Kind.Excl ? "emote_excl" : "emote_dots";
        bubble.sprite = MurasTheme.S(file);
        shown = Time.unscaledTime;
        if (k == Kind.Heart || k == Kind.Excl) hopT = Time.unscaledTime;
        if (k == Kind.Dots) shakeT = Time.unscaledTime;
    }

    void LateUpdate()
    {
        if (bubble == null) return;
        float a = Time.unscaledTime - shown;
        float scale = a < 0.18f ? Mathf.Lerp(0.2f, 1.12f, a / 0.18f) : a < 0.3f ? Mathf.Lerp(1.12f, 1f, (a - 0.18f) / 0.12f) : 1f;
        float alpha = a < 1.6f ? 1f : Mathf.Clamp01(1f - (a - 1.6f) / 0.35f);
        bubble.rectTransform.localScale = new Vector3(Mathf.Sign(transform.lossyScale.x), 1f, 1f) * scale;
        bubble.color = new Color(1, 1, 1, alpha);
        bubble.enabled = alpha > 0.01f;
    }

    /// <summary>Эмоция по тексту реплики: похвала — сердечко, вопрос — «?», приветствие — «!», ошибка — «…».</summary>
    public static Kind? FromText(string s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        string l = s.ToLowerInvariant();
        if (l.Contains("туура эмес") || l.Contains("неправильно") || l.Contains("wrong") || l.Contains("not quite")) return Kind.Dots;
        if (Regex.IsMatch(l, @"туура!|жакшы|молодец|рахмат|мыкты|азамат|отлично|well done|great|correct|thank|браво")) return Kind.Heart;
        if (Regex.IsMatch(l, @"^(салам|кош келиң|кел,|саламатсыз|ассалому|hello|привет)")) return Kind.Excl;
        if (l.TrimEnd().EndsWith("?")) return Kind.Question;
        return null;
    }
}
