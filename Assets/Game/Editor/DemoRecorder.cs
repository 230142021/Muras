using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

/// <summary>
/// Запись видео обзора прямо из Play Mode: 1920×1080, 30 к/с, H.264 + звук игры (AAC) в один mp4.
/// Время игры идёт ровно по кадрам (Time.captureFramerate), поэтому запись плавная даже если редактор
/// рисует медленно. Звук берётся через AudioRenderer — синхронно с кадрами.
/// </summary>
public static class DemoRecorder
{
    public const int W = 1920, H = 1080, Fps = 30;
    public static bool Recording { get; private set; }
    public static int Frames { get; private set; }
    public static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "Demo"));

    static MediaEncoder encoder;
    static RenderTexture grab, flip;
    static Texture2D tex;
    static NativeArray<float> audioBuf;
    static Coroutine loop;
    static MonoBehaviour host;
    static float savedVolume = -1f;

    public static void Prepare()
    {
        // Game view рендерит ровно 1920×1080 (окно может быть любым — картинка масштабируется)
        if (EditorUtility.audioMasterMute) { EditorUtility.audioMasterMute = false; Debug.Log("[Demo] звук редактора был выключен — включил"); }
        AudioListener.pause = false;
        Debug.Log("[Demo] AudioListener.volume=" + AudioListener.volume + " sampleRate=" + AudioSettings.outputSampleRate);
        try { PlayModeWindow.SetCustomRenderingResolution(W, H, "MURAS Demo 1080p"); }
        catch (System.Exception e) { Debug.LogWarning("[Demo] не удалось задать 1080p в Game view: " + e.Message); }
    }

    public static void Start(MonoBehaviour runner, string name)
    {
        if (Recording) Stop();
        Directory.CreateDirectory(Dir);
        string path = Path.Combine(Dir, name + ".mp4");
        if (File.Exists(path)) File.Delete(path);

        var v = new VideoTrackAttributes
        {
            frameRate = new MediaRational(Fps),
            width = W, height = H,
            includeAlpha = false,
            bitRateMode = VideoBitrateMode.High,
        };
        var a = new AudioTrackAttributes
        {
            sampleRate = new MediaRational(AudioSettings.outputSampleRate),
            channelCount = 2,
            language = "ru",
        };
        encoder = new MediaEncoder(path, v, a);
        grab = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32);
        flip = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32);
        tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        Time.captureFramerate = Fps;
        if (savedVolume < 0f) savedVolume = AudioListener.volume;   // громкость из настроек игрока не трогаем — только на время записи
        AudioListener.volume = 1f;
        AudioRenderer.Start();
        Frames = 0;
        Recording = true;
        host = runner;
        loop = runner.StartCoroutine(Loop());
        Debug.Log("[Demo] запись: " + path);
    }

    static IEnumerator Loop()
    {
        var eof = new WaitForEndOfFrame();
        while (Recording)
        {
            yield return eof;
            if (!Recording) break;
            AudioListener.volume = 1f;                           // настройки могут переприменить громкость при смене сцены
            ScreenCapture.CaptureScreenshotIntoRenderTexture(grab);
            // на Metal/DirectX картинка из экрана перевёрнута по вертикали
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(grab, flip, new Vector2(1, -1), new Vector2(0, 1));
            else Graphics.Blit(grab, flip);
            var prev = RenderTexture.active;
            RenderTexture.active = flip;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
            tex.Apply(false);
            RenderTexture.active = prev;
            encoder.AddFrame(tex);

            int n = AudioRenderer.GetSampleCountForCaptureFrame();
            if (n > 0)
            {
                int len = n * 2;
                if (!audioBuf.IsCreated || audioBuf.Length != len)
                {
                    if (audioBuf.IsCreated) audioBuf.Dispose();
                    audioBuf = new NativeArray<float>(len, Allocator.Persistent);
                }
                AudioRenderer.Render(audioBuf);
                encoder.AddSamples(audioBuf);
            }
            Frames++;
        }
    }

    public static void Stop()
    {
        if (!Recording) return;
        Recording = false;
        if (host != null && loop != null) host.StopCoroutine(loop);
        AudioRenderer.Stop();
        Time.captureFramerate = 0;
        if (savedVolume >= 0f) { AudioListener.volume = savedVolume; savedVolume = -1f; }
        encoder?.Dispose(); encoder = null;
        if (audioBuf.IsCreated) audioBuf.Dispose();
        if (grab != null) { grab.Release(); Object.DestroyImmediate(grab); }
        if (flip != null) { flip.Release(); Object.DestroyImmediate(flip); }
        if (tex != null) Object.DestroyImmediate(tex);
        Debug.Log("[Demo] запись остановлена, кадров: " + Frames);
    }

    // ---------------- быстрая проверка пайплайна
    [MenuItem("Tools/Diploma/Demo/Test: record 4 seconds")]
    static void TestRecord()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[Demo] запусти Play"); return; }
        Prepare();
        var go = new GameObject("DemoTestHost");
        var h = go.AddComponent<DemoHost>();
        h.StartCoroutine(TestRoutine(h));
    }

    static IEnumerator TestRoutine(MonoBehaviour h)
    {
        yield return null;
        Start(h, "test");
        float t0 = Time.time;
        while (Time.time - t0 < 4f) yield return null;
        Stop();
    }
}
