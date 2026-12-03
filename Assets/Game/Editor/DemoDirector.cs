using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Автоматическая съёмка сцен для видеообзора: игра сама ходит, разговаривает, играет на комузе, скачет,
/// а DemoRecorder пишет каждую сцену в отдельный mp4 (Temp/Demo/NN_name.mp4). Монтаж — потом, в ffmpeg.
/// Запуск: Play → Tools → Diploma → Demo → Record all scenes.
/// </summary>
public static class DemoDirector
{
    static DemoHost host;
    static Transform player;
    static CameraFollow follow;
    static Camera cam;
    static readonly BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    [MenuItem("Tools/Diploma/Demo/Record all scenes")]
    static void RecordAll() => Run(null);

    [MenuItem("Tools/Diploma/Demo/Record one scene (see console list)")]
    static void RecordOne()
    {
        string f = System.IO.Path.Combine(DemoRecorder.Dir, "only.txt");
        Run(System.IO.File.Exists(f) ? System.IO.File.ReadAllText(f).Trim() : "03");
    }

    [MenuItem("Tools/Diploma/Demo/Probe ground (log)")]
    static void Probe()
    {
        var pm = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        if (pm == null) return;
        player = pm.transform;
        var npc = GameObject.Find("NPC_Aibek");
        Debug.Log("[Probe v5] player=" + player.position.ToString("0.0") + " npc=" + (npc ? npc.transform.position.ToString("0.0") + " fwd=" + npc.transform.forward.ToString("0.00") + " scale=" + npc.transform.lossyScale.ToString("0.0") : "none"));
        foreach (var p in new[] { player.position, npc ? npc.transform.position + Flat(npc.transform.forward) * 8f : player.position })
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 40f, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
                Debug.Log("[Probe v5] at " + p.ToString("0.0") + " hit " + h.collider.name + " y=" + h.point.y.ToString("0.0") + " trigger=" + h.collider.isTrigger);
    }

    static void Run(string only)
    {
        if (!Application.isPlaying) { Debug.LogWarning("[Demo] сначала нажми Play"); return; }
        DemoRecorder.Prepare();
        footOffset = -1f; hasSpawn = false;
        host = new GameObject("DemoDirector").AddComponent<DemoHost>();
        host.StartCoroutine(All(only));
    }

    // ================================================================== сценарий
    static IEnumerator All(string only)
    {
        var scenes = new List<(string id, string name, Func<IEnumerator> body)>
        {
            ("01", "menu", Menu),
            ("02", "drone", Drone),
            ("03", "aibek", Aibek),
            ("04", "dictionary", Dictionary),
            ("05", "yurt", Yurt),
            ("06", "komuz", Komuz),
            ("07", "race", Race),
            ("08", "eagle", Eagle),
            ("09", "bazaar", Bazaar),
            ("10", "manas", Manas),
            ("11", "timelapse", Timelapse),
            ("12", "weather", Weather),
            ("13", "learning", Learning),
            ("14", "final", Final),
        };
        Debug.Log("[Demo] сцены: " + string.Join(", ", scenes.Select(s => s.id + " " + s.name)));
        foreach (var s in scenes)
        {
            if (only != null && !only.Split(',').Select(x => x.Trim()).Contains(s.id)) continue;
            Debug.Log("[Demo] ▶ " + s.id + " " + s.name);
            yield return Prepare();
            IEnumerator body = s.body();
            yield return Safe(body, s.id + "_" + s.name);
            DemoRecorder.Stop();
            Cleanup();
            yield return null;
        }
        DemoInput.Reset();
        Debug.Log("[Demo] готово: " + DemoRecorder.Dir);
        UnityEngine.Object.Destroy(host.gameObject);
    }

    /// <summary>Выполнить сцену, не падая целиком из-за ошибки: вложенные шаги (Wait, Over, WalkTo…) раскручиваем
    /// сами, чтобы исключение внутри них ловилось здесь, а не «вешало» корутину Unity.</summary>
    static IEnumerator Safe(IEnumerator body, string file)
    {
        current = file;
        var stack = new Stack<IEnumerator>();
        stack.Push(body);
        while (stack.Count > 0)
        {
            object cur;
            try
            {
                if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                cur = stack.Peek().Current;
            }
            catch (Exception e) { Debug.LogError("[Demo] сцена " + file + " упала: " + e); break; }
            if (cur is IEnumerator nested) { stack.Push(nested); continue; }
            yield return cur;
        }
    }

    static string current;
    /// <summary>Начать запись текущей сцены (после подготовки кадра, чтобы не было «склеек» в начале).</summary>
    static void Rec() => DemoRecorder.Start(host, current);

    static IEnumerator Prepare()
    {
        DemoInput.Active = true;
        DemoInput.Move = Vector2.zero; DemoInput.Run = false;
        Time.timeScale = 1f;
        var pm = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        player = pm != null ? pm.transform : null;
        CheckPlayer();
        follow = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();
        cam = Camera.main;
        if (follow != null) follow.enabled = true;
        CameraFollow.FollowBehind = null;
        HideHud(false);
        yield return null;
    }

    static void Cleanup()
    {
        DemoInput.Move = Vector2.zero; DemoInput.Run = false;
        CameraFollow.FollowBehind = null;
        if (follow != null) follow.enabled = true;
        while (Modal.IsOpen) { if (!Modal.TryClose()) break; }
        if (VillageShop.IsOpen && VillageShop.Instance != null) VillageShop.Instance.Close();
        if (SpeechPanel.Instance != null && SpeechPanel.Instance.text != null) SpeechPanel.Instance.text.text = "";
        var dm = UnityEngine.Object.FindAnyObjectByType<DialogueManager>();
        if (dm != null && dm.IsOpen) dm.CloseDialogue();
        foreach (var e in UnityEngine.Object.FindObjectsByType<EagleHunter>(FindObjectsSortMode.None)) e.StopAllCoroutines();   // беркутчи не договаривает в следующей сцене
        // панели вопросов квестов (юрта, игры, кухня) — просто прячем между сценами
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            foreach (Transform t in c.transform)
                if (t.name.StartsWith("QuizPanel") || t.name == "DialoguePanel") t.gameObject.SetActive(false);
        HideHud(false);
    }

    // ================================================================== 01 меню
    static IEnumerator Menu()
    {
        SceneManager.LoadScene(PauseMenu.MenuScene);
        yield return WaitReal(1.5f);
        Rec();
        yield return Wait(6.5f);
        DemoRecorder.Stop();
        SceneManager.LoadScene("Village");
        yield return WaitReal(3f);
        yield return Prepare();
    }

    // ================================================================== 02 облёт села
    static IEnumerator Drone()
    {
        SetHour(9.6f);
        HideHud(true);
        Bounds b = VillageBounds();
        Vector3 c = b.center; c.y = Ground(c, player.position.y) + 1f;
        float r = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * 0.95f, 28f, 70f);
        follow.enabled = false;
        float a0 = Yaw(player.position - c) - 150f, a1 = a0 + 55f;
        PlaceOrbit(c, r, a0, 26f);
        yield return null;
        Rec();
        yield return Over(8.5f, t =>
        {
            float e = Smooth(t);
            PlaceOrbit(c, Mathf.Lerp(r * 1.05f, r * 0.8f, e), Mathf.Lerp(a0, a1, e), Mathf.Lerp(26f, 15f, e));
        });
    }

    static void PlaceOrbit(Vector3 c, float r, float deg, float h)
    {
        Vector3 p = c + Quaternion.Euler(0, deg, 0) * Vector3.forward * r + Vector3.up * h;
        cam.transform.position = p;
        cam.transform.rotation = Quaternion.LookRotation(c + Vector3.up * 2f - p);
    }

    // ================================================================== 03 Айбек
    static IEnumerator Aibek()
    {
        SetHour(10f);
        GameObject npc = GameObject.Find("NPC_Aibek");
        if (npc == null) yield break;
        Vector3 n = npc.transform.position;
        Vector3 from = n + Flat(npc.transform.forward) * 8f + Flat(npc.transform.right) * 2f;
        Teleport(from, n - from);
        SetCam(Yaw(n - from), 14f, 5.5f);
        CameraFollow.FollowBehind = player;
        yield return Wait(0.6f);
        Rec();
        yield return WalkTo(n, 2.1f, 6f);
        yield return Wait(0.4f);
        DemoInput.Press(KeyCode.E);
        yield return Wait(3.2f);
        var dm = UnityEngine.Object.FindAnyObjectByType<DialogueManager>();
        int right = dm != null ? dm.correctAnswerIndex : 0;
        DemoInput.Press(KeyCode.Alpha1 + right);
        yield return Wait(3.4f);
    }

    // ================================================================== 04 словарь
    static IEnumerator Dictionary()
    {
        Vocab.Unlock("salam", "rahmat", "kosh", "ail", "too", "aksakal", "boz_uy", "kerege", "tunduk", "komuz");
        yield return Wait(4.5f);               // плашки «Жаңы сөз» отыграли (без записи)
        Vocab.Unlock("alma", "chay");
        Rec();
        yield return Wait(1.8f);
        if (JournalWindow.Instance != null) JournalWindow.Instance.Open();
        yield return Wait(2.2f);
        Call(JournalWindow.Instance, "Refresh");
        SetField(JournalWindow.Instance, "cat", Vocab.Cat.Yurt);
        Call(JournalWindow.Instance, "Refresh");
        yield return Wait(2.2f);
        if (JournalWindow.Instance != null) JournalWindow.Instance.Close();
        yield return Wait(0.4f);
    }

    // ================================================================== 05 юрта и аксакал
    static IEnumerator Yurt()
    {
        SetHour(11f);
        var yq = UnityEngine.Object.FindAnyObjectByType<YurtQuestManager>();
        if (yq == null) yield break;
        Transform ak = yq.aksakal != null ? yq.aksakal : yq.transform;
        Vector3 a = ak.position;
        Vector3 from = a + Flat(ak.forward) * 9f;
        Teleport(from, a - from);
        SetCam(Yaw(a - from) + 18f, 12f, 6.5f);
        CameraFollow.FollowBehind = player;
        yield return Wait(0.6f);
        Rec();
        yield return WalkTo(a, 2.2f, 6f);
        yield return Wait(0.3f);
        DemoInput.Press(KeyCode.E);
        yield return Wait(2.6f);
        DemoInput.Press(KeyCode.E);
        yield return Wait(2.6f);
    }

    // ================================================================== 06 комуз
    static IEnumerator Komuz()
    {
        var m = UnityEngine.Object.FindAnyObjectByType<KomuzMusician>();
        if (m != null)
        {
            Vector3 p = m.transform.position, from = p + Flat(m.transform.forward) * 3.2f;
            Teleport(from, p - from);
            SetCam(Yaw(p - from) - 25f, 12f, 4.5f);
        }
        yield return Wait(0.5f);
        Rec();
        yield return Wait(1.2f);
        KomuzGame.Ensure().Open();
        yield return Wait(1.6f);
        KomuzGame.Instance.StartSong(0);
        yield return Over(9f, t => AutoKomuz(0.9f));
    }

    static readonly System.Random rng = new System.Random(7);

    /// <summary>Нажимает ноты в момент удара — с редкими «человеческими» промахами.</summary>
    static void AutoKomuz(float accuracy)
    {
        var k = KomuzGame.Instance;
        if (k == null) return;
        var active = Get(k, "active") as IList;
        object song = Get(k, "song");
        if (active == null || song == null) return;
        double t = Convert.ToDouble(k.GetType().GetProperty("SongTime", Any).GetValue(k));
        var times = (float[])Get(song, "time");
        var lanes = (int[])Get(song, "lane");
        foreach (object note in active.Cast<object>().ToList())
        {
            int i = (int)Get(note, "i");
            if ((bool)Get(note, "done")) continue;
            if (times[i] - t <= 0.012 && times[i] - t > -0.05)
            {
                if (rng.NextDouble() < accuracy) Call(k, "Press", lanes[i], t);
                else SetField(note, "done", true);
            }
        }
    }

    // ================================================================== 07 скачки
    static IEnumerator Race()
    {
        SetHour(12.5f);
        var rm = RaceManager.Instance;
        if (rm == null) yield break;
        rm.StartRace(0);
        yield return Wait(0.3f);
        Rec();
        DemoInput.Move = new Vector2(0, 1);
        for (int i = 0; i < Frames(12f); i++)
        {
            SteerRace(rm);
            yield return null;
        }
        DemoInput.Move = Vector2.zero;
        DemoRecorder.Stop();
        Call(rm, "EndRace", false);
    }

    static void SteerRace(RaceManager rm)
    {
        var horse = Get(rm, "horse") as Component;
        var next = Get(rm, "next") as int[];
        if (horse == null || next == null) return;
        Transform g = rm.gates[next[0]];
        Vector3 to = Flat(g.position - horse.transform.position);
        float ang = Vector3.SignedAngle(Flat(horse.transform.forward), to, Vector3.up);
        DemoInput.Move = new Vector2(Mathf.Clamp(ang / 25f, -1f, 1f), 1f);
        DemoInput.Run = Mathf.Abs(ang) < 30f;
    }

    // ================================================================== 08 беркут
    static IEnumerator Eagle()
    {
        SetHour(13f);
        var e = UnityEngine.Object.FindAnyObjectByType<EagleHunter>();
        if (e == null) yield break;
        Vector3 p = e.transform.position, from = p + Flat(e.transform.forward) * 2.4f;
        Teleport(from, p - from);
        SetCam(Yaw(p - from) + 150f, 22f, 9f);
        yield return Wait(0.5f);
        Rec();
        yield return Wait(0.8f);
        DemoInput.Press(KeyCode.E);
        // камера медленно поднимается за полётом
        yield return Over(8.5f, t => SetCam(Yaw(p - from) + 150f - t * 40f, Mathf.Lerp(18f, 34f, Smooth(t)), Mathf.Lerp(9f, 13f, t)));
    }

    // ================================================================== 09 базар
    static IEnumerator Bazaar()
    {
        SetHour(14f);
        var shop = VillageShop.Instance;
        if (shop == null) yield break;
        if (GameManager.Instance != null && GameManager.Instance.CurrentXP < 400) GameManager.Instance.AddXP(400);
        Vector3 s = shop.transform.position;
        Vector3 from = s + Flat(shop.transform.forward) * 7f;
        Teleport(from, s - from);
        SetCam(Yaw(s - from), 12f, 5.5f);
        CameraFollow.FollowBehind = player;
        yield return Wait(0.6f);
        Rec();
        yield return WalkTo(s, 2.6f, 5f);
        shop.Open(true);
        yield return Wait(2.4f);
        ClickBuy("Чапан");
        yield return Wait(2.2f);
        shop.Close();
        CameraFollow.FollowBehind = null;
        SetCam(Yaw(s - player.position) + 180f, 10f, 3.8f);   // разворот камеры — показать обновку
        yield return Wait(2.6f);
    }

    static void ClickBuy(string itemName)
    {
        foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
        {
            if (t.text != itemName) continue;
            var card = t.transform.parent;
            foreach (var b in card.GetComponentsInChildren<Button>()) { b.onClick.Invoke(); return; }
        }
    }

    // ================================================================== 10 «Манас» у костра
    static IEnumerator Manas()
    {
        SetHour(20.6f);
        var m = UnityEngine.Object.FindAnyObjectByType<ManasStory>();
        if (m == null) yield break;
        Vector3 p = m.transform.position, from = p + Flat(m.transform.forward) * 3f;
        Teleport(from, p - from);
        SetCam(Yaw(p - from) + 30f, 10f, 4.5f);
        yield return Wait(0.8f);
        Rec();
        yield return Wait(2f);
        m.Open();
        yield return Wait(5.5f);
    }

    // ================================================================== 11 день → ночь
    static IEnumerator Timelapse()
    {
        HideHud(true);
        var lamp = UnityEngine.Object.FindObjectsByType<StreetLamp>(FindObjectsSortMode.None).OrderBy(l => (l.transform.position - player.position).sqrMagnitude).FirstOrDefault();
        Vector3 c = lamp != null ? lamp.transform.position : player.position;
        follow.enabled = false;
        float baseYaw = Yaw(VillageBounds().center - c);
        Vector3 Pos(float t) => c + Quaternion.Euler(0, baseYaw + 180f + t * 25f, 0) * Vector3.forward * 16f + Vector3.up * 6f;
        cam.transform.position = Pos(0); cam.transform.rotation = Quaternion.LookRotation(c + Flat(VillageBounds().center - c).normalized * 14f + Vector3.up * 2f - Pos(0));
        SetHour(17.6f);
        yield return null;
        Rec();
        yield return Over(9.5f, t =>
        {
            SetHour(Mathf.Lerp(17.6f, 22.8f, t));
            Vector3 p = Pos(t);
            cam.transform.position = p;
            cam.transform.rotation = Quaternion.LookRotation(c + Flat(VillageBounds().center - c).normalized * 14f + Vector3.up * 2f - p);
        });
    }

    // ================================================================== 12 погода
    static IEnumerator Weather()
    {
        SetHour(15.5f);
        GameObject npc = GameObject.Find("NPC_Aibek");
        Vector3 road = npc != null ? npc.transform.position + Flat(npc.transform.forward) * 5f : player.position;
        Teleport(road, npc != null ? Flat(npc.transform.right) : player.forward);
        SetCam(Yaw(player.forward) + 160f, 10f, 5f);
        WeatherSystem.Instance?.Set(WeatherSystem.Kind.Rain);
        yield return Wait(2f);
        Rec();
        yield return WalkDir(player.forward, 3.4f);
        WeatherSystem.Instance?.Set(WeatherSystem.Kind.Snow);
        yield return WalkDir(-player.forward, 3.4f);
        WeatherSystem.Instance?.Set(WeatherSystem.Kind.Clear);
    }

    // ================================================================== 13 тест знаний и самопроверка
    static IEnumerator Learning()
    {
        SetHour(11f);
        Rec();
        yield return Wait(0.6f);
        WordReview.Start();
        yield return Wait(1.6f);
        for (int i = 0; i < 3; i++)
        {
            var q = QuizWindow.Current;
            if (q == null) break;
            var order = Get(q, "order") as int[];
            int idx = (int)Get(q, "index");
            int pick = i == 1 ? (order[idx] + 1) % 4 : order[idx];      // одна ошибка — видно, как работает подсказка
            Call(q, "Answer", pick);
            yield return Wait(i == 1 ? 2.2f : 1.6f);
        }
        if (QuizWindow.Current != null) Call(QuizWindow.Current, "Close");
        yield return Wait(0.3f);
        KnowledgeTest.StartPost();
        yield return Wait(2.2f);
        if (QuizWindow.Current != null) Call(QuizWindow.Current, "Begin");
        yield return Wait(2.4f);
        if (QuizWindow.Current != null) Call(QuizWindow.Current, "Close");
    }

    // ================================================================== 14 финал на закате
    static IEnumerator Final()
    {
        SetHour(18.45f);
        HideHud(true);
        GameObject npc = GameObject.Find("NPC_Aibek");
        Vector3 start = npc != null ? npc.transform.position + Flat(npc.transform.forward) * 4f : player.position;
        Vector3 dir = Flat(VillageBounds().center - start).normalized;
        Teleport(start, dir);
        SetCam(Yaw(dir), 8f, 5f);
        CameraFollow.FollowBehind = player;
        yield return Wait(0.6f);
        Rec();
        var walk = host.StartCoroutine(WalkDir(dir, 8f));
        yield return Wait(3.5f);
        // камера отпускает героя и поднимается над селом
        follow.enabled = false;
        Vector3 p0 = cam.transform.position; Quaternion r0 = cam.transform.rotation;
        yield return Over(4.5f, t =>
        {
            float e = Smooth(t);
            Vector3 target = player.position + Vector3.up * 1.5f;
            cam.transform.position = p0 + Vector3.up * e * 9f - dir * e * 6f;
            cam.transform.rotation = Quaternion.Slerp(r0, Quaternion.LookRotation(target + dir * 25f - cam.transform.position), e);
        });
        DemoInput.Move = Vector2.zero;
    }

    // ================================================================== помощники
    // время считаем в кадрах записи (30 к/с): окна игры ставят паузу (timeScale = 0), а кадры идут всегда
    static int Frames(float s) => Mathf.Max(1, Mathf.RoundToInt(s * DemoRecorder.Fps));
    static IEnumerator Wait(float s) { int n = Frames(s); for (int i = 0; i < n; i++) yield return null; }
    static IEnumerator WaitReal(float s) { float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < s) yield return null; }

    static IEnumerator Over(float s, Action<float> step)
    {
        int n = Frames(s);
        for (int i = 0; i < n; i++) { step(i / (float)n); yield return null; }
        step(1f);
    }

    static float Smooth(float t) => t * t * (3f - 2f * t);
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

    /// <summary>Высота земли в точке (x, z): из всех поверхностей под точкой берём ближайшую по высоте к refY
    /// (refY — высота объекта рядом с которым ставим игрока: NPC, юрта… они стоят примерно на земле).</summary>
    static float Ground(Vector3 p, float refY)
    {
        float best = float.NaN, bestD = float.MaxValue;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, refY + 30f, p.z), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (player != null && h.collider.transform.IsChildOf(player)) continue;
            if (h.collider.GetComponent<CharacterController>() != null) continue;
            float d = Mathf.Abs(h.point.y - refY) + (h.point.y > refY + 2.5f ? 50f : 0f);   // крыши и кроны выше — в последнюю очередь
            if (d < bestD) { bestD = d; best = h.point.y; }
        }
        return float.IsNaN(best) ? refY : best;
    }

    static float Ground(Vector3 p) => Ground(p, player != null ? player.position.y : p.y);

    static float footOffset = -1f;
    static Vector3 spawn;
    static bool hasSpawn;

    /// <summary>Запомнить точку старта и высоту опоры игрока над землёй; если игрок провалился — вернуть на старт.</summary>
    static void CheckPlayer()
    {
        if (player == null) return;
        if (!hasSpawn) { spawn = player.position; hasSpawn = true; }
        if (footOffset < 0f) footOffset = Mathf.Clamp(player.position.y - Ground(player.position, player.position.y - 0.5f), 0f, 2f);
        if (player.position.y < spawn.y - 20f)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.position = spawn;
            if (cc != null) cc.enabled = true;
            Debug.LogWarning("[Demo] игрок провалился — вернул на старт");
        }
    }

    static Bounds VillageBounds()
    {
        var b = new Bounds(player.position, Vector3.one * 10f);
        foreach (string n in new[] { "Village_Houses", "Houses", "Yurt", "Bazaar", "Farm" })
        {
            var go = GameObject.Find(n);
            if (go == null) continue;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        }
        return b;
    }

    static void Teleport(Vector3 pos, Vector3 face)
    {
        if (player == null) return;
        CheckPlayer();
        float gy = Ground(pos, pos.y);
        Debug.Log("[Demo] teleport: ref.y=" + pos.y.ToString("0.0") + " ground=" + gy.ToString("0.0") + " foot=" + footOffset.ToString("0.00"));
        pos.y = gy + Mathf.Max(0f, footOffset) + 0.05f;
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.position = pos;
        face = Flat(face);
        if (face.sqrMagnitude > 0.01f) player.rotation = Quaternion.LookRotation(face);
        if (cc != null) cc.enabled = true;
    }

    static void SetCam(float yaw, float pitch, float distance)
    {
        if (follow == null) return;
        follow.enabled = true;
        SetField(follow, "yaw", yaw);
        SetField(follow, "pitch", pitch);
        follow.distance = distance;
        SetField(follow, "currentDistance", distance);
    }

    static IEnumerator WalkTo(Vector3 target, float stop, float timeout, bool run = false)
    {
        int n = Frames(timeout);
        DemoInput.Run = run;
        for (int i = 0; i < n; i++)
        {
            Vector3 d = Flat(target - player.position);
            if (d.magnitude <= stop) break;
            DemoInput.Move = CamInput(d);
            yield return null;
        }
        DemoInput.Move = Vector2.zero; DemoInput.Run = false;
        // лицом к цели
        Vector3 f = Flat(target - player.position);
        for (int i = 0; i < 10 && f.sqrMagnitude > 0.01f; i++)
        {
            player.rotation = Quaternion.Slerp(player.rotation, Quaternion.LookRotation(f), 0.25f);
            yield return null;
        }
    }

    static IEnumerator WalkDir(Vector3 dir, float seconds)
    {
        int n = Frames(seconds);
        for (int i = 0; i < n; i++) { DemoInput.Move = CamInput(Flat(dir)); yield return null; }
        DemoInput.Move = Vector2.zero;
    }

    static Vector2 CamInput(Vector3 worldDir)
    {
        Vector3 f = Flat(cam.transform.forward).normalized, r = Flat(cam.transform.right).normalized;
        Vector3 d = worldDir.normalized;
        return new Vector2(Vector3.Dot(d, r), Vector3.Dot(d, f)).normalized;
    }

    static void SetHour(float h) { if (DayNightCycle.Instance != null) DayNightCycle.Instance.hour = h; }

    static void HideHud(bool hide)
    {
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
            if (c.transform.Find("__MurasStyled") == null && c.sortingOrder >= 300) continue;   // всплывающие окна не трогаем
            if (c.name.StartsWith("Toast")) continue;
            c.enabled = !hide;
        }
    }

    static object Get(object o, string name)
    {
        if (o == null) return null;
        var t = o.GetType();
        var f = t.GetField(name, Any);
        if (f != null) return f.GetValue(o);
        var p = t.GetProperty(name, Any);
        return p != null ? p.GetValue(o) : null;
    }

    static void SetField(object o, string name, object v)
    {
        if (o == null) return;
        var f = o.GetType().GetField(name, Any);
        if (f != null) f.SetValue(o, v);
    }

    static object Call(object o, string name, params object[] args)
    {
        if (o == null) return null;
        var m = o.GetType().GetMethods(Any).FirstOrDefault(x => x.Name == name && x.GetParameters().Length == args.Length);
        return m?.Invoke(o, args);
    }
}
