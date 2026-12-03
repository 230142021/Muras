using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Главное меню MURAS на живой сцене села (в духе Alba, Firewatch и Kena).
/// Игра загружает Village сразу, а меню лежит поверх: камера плавно облетает айыл, юрту с костром и горы,
/// время суток идёт быстрее, а слева — логотип и 4–5 плашек цвета топлёного молока.
/// «Улантуу / Жаңы оюн» — затемнение, и игрок оказывается в том же селе, без второй загрузки.
///
/// Пока меню открыто (Active): ввод игрока заблокирован (DemoInput.Block), HUD и окна сцены спрятаны,
/// тест знаний, обучение и подарки «первого входа» ждут закрытия меню.
/// </summary>
public class VillageMenu : MonoBehaviour
{
    public const string GameScene = "Village";

    /// <summary>Показать меню при следующей загрузке села (ставит сцена MainMenu).</summary>
    public static bool Pending;
    public static bool Active { get; private set; }

    static readonly Color Cream = new Color32(245, 239, 230, 255);
    static readonly Color Gold = new Color32(201, 161, 74, 255);
    static readonly Color Terracotta = new Color32(181, 69, 47, 255);
    static readonly Color Ink = new Color32(44, 34, 30, 255);

    // ------------------------------------------------------------------ запуск
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Pending = false; Active = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        if (s.name != GameScene) return;
        bool show = Pending;
#if UNITY_EDITOR
        // в редакторе: Play прямо в Village показывает меню, если включено Tools → Diploma → Main Menu
        if (!show && !GameManager.LaunchedFromMenu && PlayerPrefs.GetInt("MURAS_MenuInEditor", 0) == 1) show = true;
#endif
        Pending = false;
        if (show) OpenNow();
    }

    /// <summary>Открыть меню прямо сейчас (в селе).</summary>
    public static void OpenNow()
    {
        if (Active || FindAnyObjectByType<VillageMenu>() != null) return;
        Active = true;
        DemoInput.Block = true;      // сразу, чтобы Start() других скриптов уже видели блокировку
        new GameObject("VillageMenu").AddComponent<VillageMenu>();
    }

    // ------------------------------------------------------------------ состояние
    Camera cam;
    CameraFollow follow;
    DayNightCycle dn;
    float savedHour, savedLen; bool savedRun, haveDn;
    readonly Dictionary<Canvas, bool> hidden = new Dictionary<Canvas, bool>();
    Canvas canvas;
    CanvasGroup fade, bgFade, content, confirm, info;
    AudioSource music;
    bool busy;
    float hideTimer;
    readonly List<(TMP_Text t, int kind)> fontQueue = new List<(TMP_Text, int)>();   // 0 — Bitter, 1 — Fira, 2 — Fira SemiBold, 3 — логотип
    Material logoMat;
    readonly List<Action> relabel = new List<Action>();
    readonly List<(RectTransform rt, CanvasGroup g, float delay)> intro = new List<(RectTransform, CanvasGroup, float)>();

    // ------------------------------------------------------------------ камера
    Vector3 center, fire;
    float extent = 60f;
    int shot; float shotTime;
    const float ShotLength = 16f, ShotFade = 0.8f;
    float smoothY = float.NaN, yVel, camDist = -1f;
    float shotSeed;

    IEnumerator Start()
    {
        cam = Camera.main;
        follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
        if (follow == null) follow = FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.enabled = false;

        dn = DayNightCycle.Instance;
        if (dn != null)
        {
            haveDn = true;
            savedHour = dn.hour; savedLen = dn.dayLengthMinutes; savedRun = dn.running;
            dn.hour = 17.3f;               // золотой час, дальше закат, фонари и ночь
            dn.dayLengthMinutes = 4f;      // сутки за 4 минуты
            dn.running = true;
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        Time.timeScale = 1f;

        FindPlaces();
        HideOthers();
        Build();
        StartMusic();
        Loc.Changed += Relabel;

        // ждём шрифты темы (первый кадр после загрузки сцены их иногда не даёт), экран пока чёрный
        for (float t = 0f; t < 2f && MurasTheme.HeadingFont == null; t += Time.unscaledDeltaTime) yield return null;
        ApplyFonts();

        introStart = Time.unscaledTime + 0.5f;
        yield return FadeGroup(fade, 1f, 0f, 1.4f);
        fade.blocksRaycasts = false;
        introDone = true;
    }

    void OnDestroy()
    {
        Loc.Changed -= Relabel;
        if (logoMat != null) Destroy(logoMat);
        if (Active) { Active = false; DemoInput.Block = false; }
    }

    void Update()
    {
        if (fontQueue.Count > 0 && MurasTheme.HeadingFont != null) ApplyFonts();

        hideTimer -= Time.unscaledDeltaTime;
        if (hideTimer <= 0f && !busy) { hideTimer = 0.4f; HideOthers(); }   // окна, появившиеся позже (тосты и т.п.)

        // анимация появления: логотип и плашки выезжают по очереди
        float since = Time.unscaledTime - introStart;
        foreach (var it in intro)
        {
            float k = Mathf.Clamp01((since - it.delay) / 0.55f);
            float e = 1f - Mathf.Pow(1f - k, 3f);
            it.g.alpha = e;
            it.rt.anchoredPosition = new Vector2(-28f * (1f - e), 0f);
        }

        if (!busy && !PauseMenu.IsPaused && Input.GetKeyDown(KeyCode.Escape))
        {
            if (confirm.gameObject.activeSelf) CloseConfirm();
            else if (info.gameObject.activeSelf) CloseInfo();
        }
    }

    void LateUpdate()
    {
        if (cam == null || cameraReleased) return;
        shotTime += Time.deltaTime;
        if (shotTime >= ShotLength) { shotTime = 0f; shot = (shot + 1) % 3; camDist = -1f; smoothY = float.NaN; shotSeed = UnityEngine.Random.value; cycled = true; }

        // затемнение между планами (если не идёт выход в игру)
        if (!busy && introDone)
        {
            float a = 0f;
            if (shotTime > ShotLength - ShotFade) a = (shotTime - (ShotLength - ShotFade)) / ShotFade;
            else if (shotTime < ShotFade && cycled) a = 1f - shotTime / ShotFade;
            bgFade.alpha = Mathf.SmoothStep(0f, 1f, a);
        }

        Pose(shot, shotTime / ShotLength, out Vector3 pos, out Vector3 focus, out float shift);
        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up) * Quaternion.Euler(0f, -shift, 0f);
    }

    bool cycled, introDone, cameraReleased;
    float introStart = 1e9f;

    // ------------------------------------------------------------------ планы камеры
    void FindPlaces()
    {
        var player = FindAnyObjectByType<PlayerMovement>();
        Vector3 p0 = player != null ? player.transform.position : Vector3.zero;
        var b = new Bounds(p0, Vector3.one * 10f);
        foreach (string n in new[] { "Village_Houses", "Houses", "Yurt", "Bazaar", "Farm" })
        {
            var go = GameObject.Find(n);
            if (go == null) continue;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        }
        center = b.center; center.y = Ground(center, center.y);
        extent = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), 30f, 140f);

        // костёр манасчы у юрты; если его нет — сама юрта
        var camp = GameObject.Find("Campfire");
        var yurt = GameObject.Find("Zone_Yurt") ?? GameObject.Find("Yurt");
        fire = camp != null ? camp.transform.position : yurt != null ? yurt.transform.position : center;
        fire.y = Ground(fire, fire.y);
        shotSeed = UnityEngine.Random.value;
    }

    void Pose(int s, float t, out Vector3 pos, out Vector3 focus, out float shift)
    {
        shift = 11f;   // объект плана — правее центра, слева место для меню
        switch (s)
        {
            default:   // 0 — общий план: медленный облёт айыла
            {
                float R = Mathf.Clamp(extent * 0.95f, 40f, 130f);
                float a = (shotSeed * 360f + t * 34f) * Mathf.Deg2Rad;
                pos = center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * R;
                pos.y = center.y + R * 0.38f + Mathf.Sin(t * Mathf.PI) * 3f;
                focus = center + Vector3.up * 2f;
                break;
            }
            case 1:    // 1 — юрта и костёр вблизи
            {
                float a = (shotSeed * 360f + t * 28f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                focus = fire + Vector3.up * 1.4f;
                float want = 9.5f - t * 1.5f;
                if (Physics.SphereCast(focus, 0.5f, (dir + Vector3.up * 0.32f).normalized, out RaycastHit hit, want, ~0, QueryTriggerInteraction.Ignore))
                    want = Mathf.Max(3.5f, hit.distance - 0.4f);
                camDist = camDist < 0f ? want : Mathf.Lerp(camDist, want, 1f - Mathf.Exp(-3f * Time.deltaTime));
                pos = focus + (dir + Vector3.up * 0.32f).normalized * camDist;
                shift = 13f;
                break;
            }
            case 2:    // 2 — горы: от края села медленная панорама наружу
            {
                float a0 = shotSeed * 360f;
                float a = (a0 + t * 14f) * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Sin(a0 * Mathf.Deg2Rad), 0f, Mathf.Cos(a0 * Mathf.Deg2Rad));
                pos = center + outward * extent * 0.35f;
                pos.y = center.y + 10f;
                Vector3 look = new Vector3(Mathf.Sin(a), 0.06f, Mathf.Cos(a));
                focus = pos + look * 50f;
                shift = 6f;
                break;
            }
        }

        float g = Ground(pos, pos.y + 50f);
        float y = Mathf.Max(pos.y, g + 2.5f);
        smoothY = float.IsNaN(smoothY) ? y : Mathf.SmoothDamp(smoothY, y, ref yVel, 0.8f, Mathf.Infinity, Time.deltaTime);
        pos.y = smoothY;
    }

    static float Ground(Vector3 p, float fallback)
    {
        if (Physics.Raycast(new Vector3(p.x, p.y + 300f, p.z), Vector3.down, out RaycastHit hit, 800f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return fallback;
    }

    // ------------------------------------------------------------------ прячем HUD
    void HideOthers()
    {
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (c == null || !c.isRootCanvas || c == canvas) continue;
            if (c.GetComponentInParent<PauseMenu>() != null) continue;     // настройки открываются поверх меню
            if (!c.enabled) continue;
            if (!hidden.ContainsKey(c)) hidden[c] = true;
            c.enabled = false;
        }
    }

    void RestoreOthers()
    {
        foreach (var kv in hidden) if (kv.Key != null) kv.Key.enabled = kv.Value;
        hidden.Clear();
    }


    // ------------------------------------------------------------------ музыка
    void StartMusic()
    {
        var clip = Resources.Load<AudioClip>("MURAS/Audio/muras_menu_theme");
        if (clip == null) return;
        music = gameObject.AddComponent<AudioSource>();
        music.clip = clip; music.loop = true; music.spatialBlend = 0f; music.volume = 0f; music.ignoreListenerPause = true;
        music.Play();
        StartCoroutine(Volume(music, 0.5f, 3f));
    }

    static IEnumerator Volume(AudioSource s, float to, float time)
    {
        if (s == null) yield break;
        float from = s.volume;
        for (float t = 0f; t < time && s != null; t += Time.unscaledDeltaTime) { s.volume = Mathf.Lerp(from, to, t / time); yield return null; }
        if (s != null) s.volume = to;
    }

    // ------------------------------------------------------------------ кнопки
    /// <summary>Для проверки из редактора: нажать «Жаңы оюн» / «Оюн жөнүндө» / «Орнотуулар».</summary>
    public static void DebugPress(string which)
    {
        var m = FindAnyObjectByType<VillageMenu>();
        if (m == null) return;
        if (which == "new") m.NewGame(); else if (which == "about") m.OpenInfo(); else if (which == "settings") m.Settings(); else if (which == "continue") m.Continue();
    }

    void Continue() { if (!busy) StartCoroutine(EnterGame()); }

    void NewGame()
    {
        if (busy) return;
        if (GameManager.HasSave) OpenConfirm();
        else StartCoroutine(EnterGame());
    }

    void ConfirmNew()
    {
        if (busy) return;
        StartCoroutine(RestartFresh());
    }

    void Settings()
    {
        if (busy) return;
        PauseMenu.OpenSettingsFromMenu();
    }

    void Quit()
    {
        if (busy) return;
        GameSettings.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    IEnumerator EnterGame()
    {
        busy = true;
        fade.blocksRaycasts = true;
        if (music != null) StartCoroutine(Volume(music, 0f, 1.2f));
        yield return FadeGroup(fade, fade.alpha, 1f, 0.7f);

        if (haveDn && dn != null) { dn.hour = savedHour; dn.dayLengthMinutes = savedLen; dn.running = savedRun; }
        content.alpha = 0f;
        RestoreOthers();
        cameraReleased = true;
        if (follow != null) follow.enabled = true;
        Active = false;
        DemoInput.Block = false;
        yield return null; yield return null;    // камера встаёт за героя, пока экран чёрный

        yield return FadeGroup(fade, 1f, 0f, 0.9f);
        Destroy(gameObject);
    }

    IEnumerator RestartFresh()
    {
        busy = true;
        fade.blocksRaycasts = true;
        if (music != null) StartCoroutine(Volume(music, 0f, 0.8f));
        yield return FadeGroup(fade, fade.alpha, 1f, 0.6f);
        GameManager.ClearSavedProgress();
        GameSettings.Save();
        Active = false;
        DemoInput.Block = false;
        SceneManager.LoadScene(GameScene);   // Pending = false — село загрузится сразу в игру
    }

    void OpenConfirm()
    {
        relabelConfirm?.Invoke();
        confirm.gameObject.SetActive(true);
        StartCoroutine(FadeGroup(confirm, 0f, 1f, 0.18f));
    }

    void CloseConfirm() => confirm.gameObject.SetActive(false);

    void OpenInfo()
    {
        if (busy) return;
        info.gameObject.SetActive(true);
        StartCoroutine(FadeGroup(info, 0f, 1f, 0.2f));
    }

    void CloseInfo() => info.gameObject.SetActive(false);

    static IEnumerator FadeGroup(CanvasGroup g, float from, float to, float time)
    {
        if (g == null) yield break;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            g.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time));
            yield return null;
        }
        g.alpha = to;
    }

    // ------------------------------------------------------------------ интерфейс
    Action relabelConfirm;

    void Build()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var cgo = new GameObject("VillageMenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450;                 // пауза/настройки (500) открываются поверх
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        new GameObject("__MurasStyled").transform.SetParent(cgo.transform, false);   // сканер темы не трогает

        Transform root = cgo.transform;

        // мягкое затемнение слева — для читаемости, без рамок
        var grad = Img("Gradient", root, MurasTheme.S("menu_gradient"), new Color(1, 1, 1, 1));
        Stretch(grad.rectTransform, new Vector2(0, 0), new Vector2(0.6f, 1));

        // затемнение только фона при смене кадра — кнопки остаются видны
        bgFade = Group("BgFade", root);
        Stretch((RectTransform)bgFade.transform, Vector2.zero, Vector2.one);
        var bgBlack = bgFade.gameObject.AddComponent<Image>(); bgBlack.color = Color.black; bgBlack.raycastTarget = false;
        bgFade.alpha = 0f; bgFade.blocksRaycasts = false; bgFade.interactable = false;

        content = Group("Content", root);
        Stretch((RectTransform)content.transform, Vector2.zero, Vector2.one);
        Transform col = content.transform;

        // ---- логотип
        var logoBox = Item(col, new Vector2(150, -170), new Vector2(900, 170), 0.15f);
        var logo = Txt(logoBox, "MURAS", 148, Cream, 3, TextAlignmentOptions.BottomLeft);
        logo.characterSpacing = 4f;
        Fill(logo.rectTransform);

        var divBox = Item(col, new Vector2(146, -352), new Vector2(560, 32), 0.3f);
        var div = Img("Ornament", divBox, MurasTheme.S("hover_line"), Gold);
        Fill(div.rectTransform);

        var tagBox = Item(col, new Vector2(152, -392), new Vector2(900, 80), 0.4f);
        var tag = Txt(tagBox, "", 26, new Color(Cream.r, Cream.g, Cream.b, 0.92f), 1, TextAlignmentOptions.TopLeft);
        Fill(tag.rectTransform);
        relabel.Add(() => tag.text = "Ата-бабанын мурасы — сенин колуңда\n<size=78%><alpha=#B0>" +
                                      Loc.T("Наследие предков — в твоих руках", "Our ancestors' heritage is in your hands") + "</size>");

        // ---- плашки
        float y = -560f, step = 82f, delay = 0.55f;
        bool hasSave = GameManager.HasSave;
        if (hasSave)
        {
            Plate(col, y, delay, "Улантуу", () => Loc.T("Продолжить", "Continue") + "  ·  " + GameManager.SavedXP + " XP", Continue);
            y -= step; delay += 0.08f;
        }
        Plate(col, y, delay, "Жаңы оюн", () => Loc.T("Новая игра", "New game"), NewGame); y -= step; delay += 0.08f;
        Plate(col, y, delay, "Оюн жөнүндө", () => Loc.T("Как играть", "How to play"), OpenInfo); y -= step; delay += 0.08f;
        Plate(col, y, delay, "Орнотуулар", () => Loc.T("Настройки", "Settings"), Settings); y -= step; delay += 0.08f;
        Plate(col, y, delay, "Чыгуу", () => Loc.T("Выход", "Quit"), Quit);

        // ---- подвал
        var footBox = Item(col, new Vector2(152, 40), new Vector2(1200, 30), delay + 0.2f, new Vector2(0, 0));
        var foot = Txt(footBox, "", 16, new Color(Cream.r, Cream.g, Cream.b, 0.6f), 1, TextAlignmentOptions.BottomLeft);
        Fill(foot.rectTransform);
        relabel.Add(() => foot.text = Loc.T("Дипломный проект  ·  Ala-Too International University", "Diploma project  ·  Ala-Too International University"));

        BuildConfirm(root);
        BuildInfo(root);

        // ---- затемнение (вход, смена планов, выход в игру)
        fade = Group("Fade", root);
        Stretch((RectTransform)fade.transform, Vector2.zero, Vector2.one);
        var black = fade.gameObject.AddComponent<Image>(); black.color = Color.black; black.raycastTarget = true;
        fade.alpha = 1f; fade.blocksRaycasts = true;

        Relabel();
    }

    void Plate(Transform parent, float y, float delay, string kg, Func<string> tr, Action click)
    {
        var box = Item(parent, new Vector2(150, y), new Vector2(460, 66), delay);

        var go = new GameObject("Plate_" + kg, typeof(RectTransform));
        go.transform.SetParent(box, false);
        var bodyRt = (RectTransform)go.transform; Fill(bodyRt);

        var line = Img("Line", bodyRt, MurasTheme.S("hover_line"), new Color(Gold.r, Gold.g, Gold.b, 0f));
        line.type = Image.Type.Filled; line.fillMethod = Image.FillMethod.Horizontal; line.fillOrigin = 0; line.fillAmount = 0f;
        var lrt = line.rectTransform;
        lrt.anchorMin = lrt.anchorMax = new Vector2(0, 0); lrt.pivot = new Vector2(0, 0);
        lrt.anchoredPosition = new Vector2(-46, -22); lrt.sizeDelta = new Vector2(600, 32);

        var shadow = Img("Shadow", bodyRt, MurasTheme.S("shadow"), new Color(0, 0, 0, 0.32f));
        shadow.type = Image.Type.Sliced;
        var srt = shadow.rectTransform; Fill(srt); srt.offsetMin = new Vector2(-26, -32); srt.offsetMax = new Vector2(26, 20);

        var plate = Img("Plate", bodyRt, MurasTheme.S("plate"), MenuPlate.Milk);
        plate.type = Image.Type.Sliced; plate.raycastTarget = true;
        Fill(plate.rectTransform);

        var label = Txt(plate.transform, kg, 27, Ink, 0, TextAlignmentOptions.MidlineLeft);
        Fill(label.rectTransform); label.rectTransform.offsetMin = new Vector2(30, 0); label.rectTransform.offsetMax = new Vector2(-20, 0);

        var sub = Txt(plate.transform, "", 18, Ink, 1, TextAlignmentOptions.MidlineRight);
        Fill(sub.rectTransform); sub.rectTransform.offsetMin = new Vector2(30, 0); sub.rectTransform.offsetMax = new Vector2(-28, 0);
        relabel.Add(() => sub.text = tr());

        var mp = plate.gameObject.AddComponent<MenuPlate>();
        mp.body = bodyRt; mp.plate = plate; mp.line = line; mp.label = label; mp.sub = sub; mp.onClick = click;
    }

    void BuildConfirm(Transform root)
    {
        confirm = Group("Confirm", root);
        Stretch((RectTransform)confirm.transform, Vector2.zero, Vector2.one);
        var dim = confirm.gameObject.AddComponent<Image>(); dim.color = new Color(0.05f, 0.03f, 0.02f, 0.55f); dim.raycastTarget = true;

        var panel = Img("Panel", confirm.transform, MurasTheme.S("plate"), MenuPlate.Milk);
        panel.type = Image.Type.Sliced; panel.color = new Color32(245, 239, 230, 255);
        var prt = panel.rectTransform; prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f); prt.sizeDelta = new Vector2(620, 300);
        var sh = Img("Shadow", confirm.transform, MurasTheme.S("shadow"), new Color(0, 0, 0, 0.45f));
        sh.type = Image.Type.Sliced; sh.rectTransform.anchorMin = sh.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        sh.rectTransform.sizeDelta = new Vector2(690, 380); sh.rectTransform.anchoredPosition = new Vector2(0, -8);
        sh.transform.SetSiblingIndex(panel.transform.GetSiblingIndex());

        var orn = Img("Ornament", panel.transform, MurasTheme.S("hover_line"), Gold);
        var ort = orn.rectTransform; ort.anchorMin = ort.anchorMax = new Vector2(0.5f, 1f); ort.pivot = new Vector2(0.5f, 1f);
        ort.anchoredPosition = new Vector2(150, -34); ort.sizeDelta = new Vector2(520, 28);

        var title = Txt(panel.transform, "", 34, Ink, 0, TextAlignmentOptions.Center);
        var trt = title.rectTransform; trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
        trt.anchoredPosition = new Vector2(0, -78); trt.sizeDelta = new Vector2(-60, 50);

        var info = Txt(panel.transform, "", 20, new Color(Ink.r, Ink.g, Ink.b, 0.75f), 1, TextAlignmentOptions.Center);
        var irt = info.rectTransform; irt.anchorMin = new Vector2(0, 1); irt.anchorMax = new Vector2(1, 1); irt.pivot = new Vector2(0.5f, 1);
        irt.anchoredPosition = new Vector2(0, -132); irt.sizeDelta = new Vector2(-70, 60);

        var yes = SmallButton(panel.transform, new Vector2(-130, 56), Terracotta, Cream, ConfirmNew, out TMP_Text yesT);
        var no = SmallButton(panel.transform, new Vector2(130, 56), new Color32(232, 222, 206, 255), Ink, CloseConfirm, out TMP_Text noT);

        relabelConfirm = () =>
        {
            title.text = "Жаңыдан баштайлыбы?";
            info.text = Loc.T("Начать заново? Прогресс будет удалён: квесты ", "Start over? Your progress will be deleted: quests ") +
                        GameManager.SavedQuestCount + "/" + GameManager.TotalQuests + ", " + GameManager.SavedXP + " XP.";
            yesT.text = "Ооба  <size=80%><alpha=#C0>" + Loc.T("Да", "Yes");
            noT.text = "Жок  <size=80%><alpha=#A0>" + Loc.T("Нет", "No");
        };
        relabel.Add(relabelConfirm);
        confirm.gameObject.SetActive(false);
    }

    // «Оюн жөнүндө»: об игре слева, управление справа
    void BuildInfo(Transform root)
    {
        info = Group("Info", root);
        Stretch((RectTransform)info.transform, Vector2.zero, Vector2.one);
        var dim = info.gameObject.AddComponent<Image>(); dim.color = new Color(0.05f, 0.03f, 0.02f, 0.6f); dim.raycastTarget = true;

        var sh = Img("Shadow", info.transform, MurasTheme.S("shadow"), new Color(0, 0, 0, 0.45f));
        sh.type = Image.Type.Sliced; sh.rectTransform.anchorMin = sh.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        sh.rectTransform.sizeDelta = new Vector2(1380, 860); sh.rectTransform.anchoredPosition = new Vector2(0, -10);
        var panel = Img("Panel", info.transform, MurasTheme.S("plate"), new Color32(245, 239, 230, 255));
        panel.type = Image.Type.Sliced;
        var prt = panel.rectTransform; prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f); prt.sizeDelta = new Vector2(1300, 780);

        var title = Txt(panel.transform, "", 44, Ink, 0, TextAlignmentOptions.TopLeft);
        var trt = title.rectTransform; trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0, 1);
        trt.anchoredPosition = new Vector2(64, -44); trt.sizeDelta = new Vector2(-128, 60);
        var orn = Img("Ornament", panel.transform, MurasTheme.S("hover_line"), Gold);
        var ort = orn.rectTransform; ort.anchorMin = ort.anchorMax = new Vector2(0, 1); ort.pivot = new Vector2(0, 1);
        ort.anchoredPosition = new Vector2(58, -108); ort.sizeDelta = new Vector2(1180, 32);

        var about = Txt(panel.transform, "", 21, Ink, 1, TextAlignmentOptions.TopLeft);
        about.textWrappingMode = TextWrappingModes.Normal; about.lineSpacing = 6f; about.enableAutoSizing = true; about.fontSizeMin = 17f; about.fontSizeMax = 22f;
        var art = about.rectTransform; art.anchorMin = art.anchorMax = new Vector2(0, 1); art.pivot = new Vector2(0, 1);
        art.anchoredPosition = new Vector2(70, -160); art.sizeDelta = new Vector2(630, 480);

        var keys = Txt(panel.transform, "", 20, Ink, 1, TextAlignmentOptions.TopLeft);
        keys.textWrappingMode = TextWrappingModes.Normal; keys.lineSpacing = 4f; keys.enableAutoSizing = true; keys.fontSizeMin = 16f; keys.fontSizeMax = 21f;
        var krt = keys.rectTransform; krt.anchorMin = krt.anchorMax = new Vector2(0, 1); krt.pivot = new Vector2(0, 1);
        krt.anchoredPosition = new Vector2(770, -160); krt.sizeDelta = new Vector2(470, 480);

        var line = Img("Divider", panel.transform, null, new Color(Ink.r, Ink.g, Ink.b, 0.12f));
        var lrt = line.rectTransform; lrt.anchorMin = lrt.anchorMax = new Vector2(0, 1); lrt.pivot = new Vector2(0, 1);
        lrt.anchoredPosition = new Vector2(735, -164); lrt.sizeDelta = new Vector2(2, 460);

        SmallButton(panel.transform, new Vector2(0, 64), Terracotta, Cream, CloseInfo, out TMP_Text closeT);

        relabel.Add(() =>
        {
            title.text = "Оюн жөнүндө  <size=55%><alpha=#90>" + Loc.T("Об игре", "About the game");
            string h(string kg, string tr) => "<b>" + kg + "</b>\n<size=82%><alpha=#B0>" + tr + "<alpha=#FF></size>\n";
            about.text =
                "<size=110%>" + h("Сен — айылдын коногу", Loc.T("Ты — гость кыргызского айыла", "You are a guest in a Kyrgyz village")) + "</size>" +
                Loc.T("Гуляй по селу, знакомься с жителями и помогай им. Каждый разговор, задание и мини-игра — это маленький урок кыргызского языка и обычаев.\n\n",
                      "Walk around, meet the villagers and help them. Every talk, quest and mini-game is a small lesson of the Kyrgyz language and customs.\n\n") +
                "<color=#B5452F>●</color>  " + Loc.T("Задания жителей и квесты — за них дают опыт (XP)", "Villagers' tasks and quests give you XP") + "\n" +
                "<color=#B5452F>●</color>  " + Loc.T("Комуз, ат чабыш, көк бөрү, ордо, шырдак и другие игры", "Komuz, at chabysh, kok-boru, ordo, shyrdak and more") + "\n" +
                "<color=#B5452F>●</color>  " + Loc.T("Новые слова сами попадают в словарь «Сөздүк» с озвучкой", "New words go to the «Sözdük» dictionary, with audio") + "\n" +
                "<color=#B5452F>●</color>  " + Loc.T("Вечером у костра манасчы рассказывает «Манас»", "In the evening the manaschy tells «Manas» by the fire") + "\n" +
                "<color=#B5452F>●</color>  " + Loc.T("На базаре опыт меняется на национальную одежду", "At the bazaar, spend XP on national clothes") + "\n\n" +
                "<alpha=#A0><size=90%>" + Loc.T("В начале и в конце — короткий тест из 10 вопросов: так видно, сколько ты узнал.",
                                                "A short 10-question test at the start and at the end shows how much you learned.") + "</size>";
            string k(string key, string what) => "<color=#B5452F><b>" + key + "</b></color><pos=36%>" + what + "\n";
            keys.text =
                "<size=110%>" + h("Башкаруу", Loc.T("Управление", "Controls")) + "</size>" +
                                k("W A S D", Loc.T("ходить", "walk")) +
                k("Shift", Loc.T("бежать", "run")) +
                k("E", Loc.T("говорить, действие", "talk, interact")) +
                k("ПКМ · RMB", Loc.T("вращать камеру", "rotate camera")) +
                k(Loc.T("Колесо", "Wheel"), Loc.T("приблизить камеру", "zoom")) +
                k("K", Loc.T("список заданий", "quest list")) +
                k("J", Loc.T("словарь «Сөздүк»", "«Sözdük» dictionary")) +
                k("I · Tab", Loc.T("капчык (инвентарь)", "kapchyk (inventory)")) +
                k("C", Loc.T("гардероб", "wardrobe")) +
                k("F", Loc.T("фонарь «Чырак»", "«Chyrak» lantern")) +
                k("H", Loc.T("подсказка", "hint")) +
                k("Esc", Loc.T("пауза", "pause"));
            closeT.text = "Жабуу  <size=80%><alpha=#C0>" + Loc.T("Закрыть", "Close");
        });
        info.gameObject.SetActive(false);
    }

    GameObject SmallButton(Transform parent, Vector2 pos, Color bg, Color fg, Action click, out TMP_Text text)
    {
        var img = Img("Btn", parent, MurasTheme.S("plate"), bg);
        img.type = Image.Type.Sliced; img.raycastTarget = true;
        var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(220, 58);
        var b = img.gameObject.AddComponent<Button>();
        var cols = b.colors; cols.highlightedColor = new Color(1.08f, 1.06f, 1.03f); cols.pressedColor = new Color(0.9f, 0.88f, 0.85f); b.colors = cols;
        b.onClick.AddListener(() => { MenuSound.Click(); click(); });
        text = Txt(img.transform, "", 24, fg, 0, TextAlignmentOptions.Center);
        Fill(text.rectTransform);
        return img.gameObject;
    }

    void Relabel()
    {
        foreach (var a in relabel) a();
    }

    // ------------------------------------------------------------------ помощники UI
    RectTransform Item(Transform parent, Vector2 pos, Vector2 size, float delay, Vector2? anchor = null)
    {
        var holder = new GameObject("Item", typeof(RectTransform), typeof(CanvasGroup));
        holder.transform.SetParent(parent, false);
        var hrt = (RectTransform)holder.transform;
        Vector2 a = anchor ?? new Vector2(0, 1);
        hrt.anchorMin = hrt.anchorMax = a; hrt.pivot = new Vector2(0, a.y > 0.5f ? 1 : 0);
        hrt.anchoredPosition = pos; hrt.sizeDelta = size;

        var inner = new GameObject("In", typeof(RectTransform), typeof(CanvasGroup));
        inner.transform.SetParent(holder.transform, false);
        var irt = (RectTransform)inner.transform; Fill(irt);
        var g = inner.GetComponent<CanvasGroup>(); g.alpha = 0f;
        intro.Add((irt, g, delay));
        return irt;
    }

    static CanvasGroup Group(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(parent, false);
        return go.GetComponent<CanvasGroup>();
    }

    static Image Img(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        return img;
    }

    TMP_Text Txt(Transform parent, string s, float size, Color color, int kind, TextAlignmentOptions align)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = s; t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.richText = true;
        fontQueue.Add((t, kind));
        return t;
    }

    void ApplyFonts()
    {
        var head = MurasTheme.HeadingFont;
        var body = MurasTheme.BodyFont;
        if (head == null || body == null) return;
        var bold = MurasTheme.BodyBoldFont ?? body;
        if (logoMat == null)
        {
            logoMat = new Material(head.material) { name = "MURAS Menu Logo" };
            logoMat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            logoMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.55f));
            logoMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.4f);
            logoMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
            logoMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.6f);
        }
        foreach (var (t, kind) in fontQueue)
        {
            if (t == null) continue;
            if (kind == 0) { t.font = head; t.fontStyle = FontStyles.Normal; }
            else if (kind == 3) { t.font = head; t.fontStyle = FontStyles.Normal; t.fontSharedMaterial = logoMat; }
            else if (kind == 2) t.font = bold;
            else t.font = body;
        }
        fontQueue.Clear();
    }

    static void Fill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }
}
