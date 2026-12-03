using UnityEngine;

/// <summary>
/// Фонарь-чырак героя (предмет «Чырак» из капчыка): клавиша F включает фонарь.
/// Модель собирается из кода: кованый каркас, тёплое стекло с огоньком внутри, золотой пояс-оюу и ручка-кольцо.
/// Фонарь висит в правой руке героя и покачивается при ходьбе (простой маятник).
/// Мягкий свет идёт от огонька, луч — вперёд по ходу. Когда стемнеет, игра один раз напомнит про F.
/// </summary>
public class PlayerLantern : MonoBehaviour
{
    public static PlayerLantern Instance { get; private set; }
    public static bool IsOn => Instance != null && Instance.on;

    public Material glowMaterial;
    public KeyCode key = KeyCode.F;
    public Color color = new Color(1f, 0.82f, 0.55f);

    const float HangLength = 0.13f;        // от ладони до верха фонаря, м

    private Light beam, aura;
    private Transform model, flame;
    private Material glassMat;
    private bool on;
    private bool hinted;
    private CharacterController cc;
    private Animator animator;
    private Transform hand;
    private float nextHandSearch;
    private Vector3 bob, bobVel;
    private bool bobInit;
    private float size = 1f;        // масштаб под рост героя
    private bool sized;

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; if (model != null) Destroy(model.gameObject); }

    void Start()
    {
        cc = GetComponent<CharacterController>();
        on = SaveData.Get("lantern_on") == 1 && Inventory.Count("lantern") > 0;
        Apply();
    }

    public static void Toggle()
    {
        if (Instance == null || Inventory.Count("lantern") == 0) return;
        Instance.on = !Instance.on;
        SaveData.Set("lantern_on", Instance.on ? 1 : 0);
        MurasUI.Play("reel_tick", 0.6f, Instance.on ? 1.2f : 0.9f);
        Instance.Apply();
        Inventory.Notify();
    }

    void Update()
    {
        if (DemoInput.Down(key) && !Modal.IsOpen && !PauseMenu.IsPaused && Inventory.Count("lantern") > 0) Toggle();

        if (!hinted && !on && DayNightCycle.IsNight && Inventory.Count("lantern") > 0)
        {
            hinted = true;
            MurasToast.Push(Loc.T("Стемнело", "It's getting dark"), Loc.T("Нажми <b>F</b>, чтобы включить чырак.", "Press <b>F</b> to light your lantern."), MurasUI.Gold, null);
        }
        if (on && aura != null)   // живой огонёк
        {
            float f = 1f + Mathf.Sin(Time.time * 9f) * 0.03f + Mathf.Sin(Time.time * 23f) * 0.02f;
            aura.intensity = 1.1f * f;
            beam.intensity = 3.2f * f;
            if (flame != null) flame.localScale = new Vector3(0.034f, 0.06f * (0.92f + (f - 1f) * 3f), 0.034f);
            if (glassMat != null) glassMat.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.25f) * (1.0f * f));
        }
    }

    // ------------------------------------------------------------------ рука и маятник
    Transform FindHand()
    {
        if (animator == null || !animator.isActiveAndEnabled) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            Transform h = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (h != null) return h;
        }
        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("hand") && (n.Contains("right") || n.EndsWith("_r") || n.EndsWith(".r"))) return t;
        }
        return null;
    }

    Vector3 Pivot()
    {
        if ((hand == null || !hand.gameObject.activeInHierarchy) && Time.time > nextHandSearch)
        {
            nextHandSearch = Time.time + 1f;          // скин мог смениться — ищем руку заново
            hand = FindHand();
        }
        if (hand != null) return hand.position - transform.up * 0.04f * size;
        float h = cc != null ? cc.height : 1.8f;
        return transform.position + transform.right * 0.32f + transform.up * h * 0.45f + transform.forward * 0.12f;
    }

    void LateUpdate()
    {
        if (!on || model == null) return;
        Vector3 pivot = Pivot();
        if (!sized && animator != null && animator.isHuman)
        {
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                Transform lf = animator.GetBoneTransform(HumanBodyBones.LeftFoot), rf = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                float foot = lf != null && rf != null ? Mathf.Min(lf.position.y, rf.position.y) : transform.position.y;
                float hh = head.position.y - foot;                       // у взрослого: от стопы до головы ≈ 1.5 м
                size = Mathf.Clamp(hh / 1.5f, 0.4f, 5f);
                model.localScale = Vector3.one * size;
                sized = true;
            }
        }
        float hang = HangLength * size;
        Vector3 rest = pivot - Vector3.up * hang;
        if (!bobInit) { bob = rest; bobVel = Vector3.zero; bobInit = true; }

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        // пружина к точке покоя + затухание: фонарь отстаёт и качается
        bobVel += (rest - bob) * (90f * dt);
        bobVel *= Mathf.Exp(-6f * dt);
        bob += bobVel * dt;
        Vector3 d = bob - pivot;
        if (d.sqrMagnitude < 1e-6f) d = -Vector3.up;
        bob = pivot + d.normalized * hang;      // длина подвеса не меняется
        if ((bob - rest).sqrMagnitude > 0.25f * size * size) { bob = rest; bobVel = Vector3.zero; }   // телепорт

        Vector3 up = (pivot - bob).normalized;
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, up);
        if (fwd.sqrMagnitude < 1e-4f) fwd = transform.forward;
        model.SetPositionAndRotation(bob, Quaternion.LookRotation(fwd, up));

        if (beam != null)
        {
            beam.transform.position = flame.position + transform.forward * 0.12f * size;
            beam.transform.rotation = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(14f, 0f, 0f);
        }
    }

    // ------------------------------------------------------------------ модель
    static Shader LitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    static Material Mat(Color baseColor, float metallic, float smooth, Color emission = default)
    {
        var m = new Material(LitShader());
        m.SetColor("_BaseColor", baseColor); m.color = baseColor;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        return m;
    }

    static void MakeTransparent(Material m)
    {
        // URP Lit: прозрачное стекло, чтобы был виден огонёк
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
    }

    static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        Object.Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = euler;
        g.transform.localScale = scale;
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return g.transform;
    }

    void BuildModel()
    {
        // корень модели — в мире (масштаб 1), начало координат = верх фонаря (точка подвеса)
        model = new GameObject("Chyrak (lantern)").transform;
        model.gameObject.layer = gameObject.layer;

        var iron = Mat(new Color32(46, 36, 30, 255), 0.55f, 0.35f);
        var bronze = Mat(new Color32(120, 78, 40, 255), 0.7f, 0.45f);
        var gold = Mat(new Color32(201, 161, 74, 255), 0.85f, 0.6f, new Color(0.12f, 0.08f, 0.02f));
        glassMat = Mat(new Color32(255, 196, 120, 110), 0f, 0.9f, new Color(1f, 0.62f, 0.25f) * 1.0f);
        MakeTransparent(glassMat);
        var flameMat = glowMaterial != null ? glowMaterial : Mat(new Color32(255, 230, 170, 255), 0f, 0f, new Color(1f, 0.8f, 0.45f) * 4f);

        Transform m = model;
        const PrimitiveType Cyl = PrimitiveType.Cylinder, Box = PrimitiveType.Cube, Sph = PrimitiveType.Sphere;
        // цилиндр Unity: высота 2 при scale.y = 1 → высота h даёт scale.y = h / 2

        // ручка-кольцо (дуга из коротких звеньев)
        for (int i = 0; i <= 8; i++)
        {
            float a = Mathf.Lerp(-80f, 80f, i / 8f) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Sin(a) * 0.035f, -0.058f + Mathf.Cos(a) * 0.04f, 0f);
            Part(Box, "Handle", m, p, new Vector3(0.012f, 0.009f, 0.009f), iron, new Vector3(0, 0, -a * Mathf.Rad2Deg));
        }
        Part(Sph, "Knob", m, new Vector3(0, -0.056f, 0), Vector3.one * 0.022f, bronze);

        // крыша: купол из двух «шайб» (как маленький түндүк)
        Part(Cyl, "RoofTop", m, new Vector3(0, -0.062f, 0), new Vector3(0.05f, 0.01f, 0.05f), bronze);
        Part(Cyl, "RoofMid", m, new Vector3(0, -0.078f, 0), new Vector3(0.09f, 0.008f, 0.09f), bronze);
        Part(Cyl, "RoofRim", m, new Vector3(0, -0.092f, 0), new Vector3(0.125f, 0.007f, 0.125f), iron);
        // золотой пояс с «оюу» — тонкое кольцо и четыре ромбика
        Part(Cyl, "GoldBand", m, new Vector3(0, -0.103f, 0), new Vector3(0.108f, 0.005f, 0.108f), gold);
        for (int i = 0; i < 4; i++)
        {
            float a = (45f + i * 90f) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Sin(a) * 0.056f, -0.103f, Mathf.Cos(a) * 0.056f);
            Part(Box, "Oyu", m, p, new Vector3(0.016f, 0.016f, 0.004f), gold, new Vector3(0, a * Mathf.Rad2Deg, 45f));
        }

        // стекло со светом
        Part(Cyl, "Glass", m, new Vector3(0, -0.18f, 0), new Vector3(0.096f, 0.072f, 0.096f), glassMat);
        // кованые стойки по углам
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Sin(a) * 0.054f, -0.18f, Mathf.Cos(a) * 0.054f);
            Part(Box, "Bar", m, p, new Vector3(0.011f, 0.15f, 0.011f), iron, new Vector3(0, a * Mathf.Rad2Deg, 0));
        }
        // огонёк внутри (виден сквозь тёплое стекло как яркое ядро)
        flame = Part(Sph, "Flame", m, new Vector3(0, -0.175f, 0), new Vector3(0.034f, 0.06f, 0.034f), flameMat);

        // основание
        Part(Cyl, "BaseRim", m, new Vector3(0, -0.258f, 0), new Vector3(0.12f, 0.008f, 0.12f), iron);
        Part(Cyl, "Base", m, new Vector3(0, -0.272f, 0), new Vector3(0.1f, 0.01f, 0.1f), bronze);
        Part(Sph, "Foot", m, new Vector3(0, -0.285f, 0), new Vector3(0.05f, 0.016f, 0.05f), iron);

        foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
    }

    void Build()
    {
        BuildModel();

        var b = new GameObject("LanternBeam");
        b.transform.SetParent(model, false);
        beam = b.AddComponent<Light>();
        beam.type = LightType.Spot; beam.spotAngle = 72f; beam.innerSpotAngle = 35f; beam.range = 22f;
        beam.color = color; beam.shadows = LightShadows.None;

        var a = new GameObject("LanternAura");
        a.transform.SetParent(flame, false);
        a.transform.localScale = Vector3.one;
        aura = a.AddComponent<Light>();
        aura.type = LightType.Point; aura.range = 5f; aura.color = color; aura.shadows = LightShadows.None;
    }

    void Apply()
    {
        if (on && model == null) Build();
        if (model != null) model.gameObject.SetActive(on);
        if (on) bobInit = false;
    }
}
