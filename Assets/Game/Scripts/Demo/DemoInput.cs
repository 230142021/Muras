using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Подмена ввода для автоматической записи обзора (Tools → Diploma → Demo). Когда Active = false
/// (обычная игра), всё идёт напрямую в Input — поведение игры не меняется.
/// </summary>
public static class DemoInput
{
    public static bool Active;
    public static Vector2 Move;          // как оси Horizontal / Vertical
    public static bool Run;              // как зажатый Shift

    static readonly Dictionary<KeyCode, int> pressed = new Dictionary<KeyCode, int>();

    public static float Axis(string axis)
    {
        if (!Active) return Input.GetAxisRaw(axis);
        if (axis == "Horizontal") return Move.x;
        if (axis == "Vertical") return Move.y;
        return 0f;
    }

    public static bool Key(KeyCode k)
    {
        if (Active && Run && (k == KeyCode.LeftShift || k == KeyCode.RightShift)) return true;
        return Input.GetKey(k);
    }

    /// <summary>Нажатие срабатывает в следующем кадре (как настоящее GetKeyDown).</summary>
    public static bool Down(KeyCode k)
    {
        if (Active && pressed.TryGetValue(k, out int f) && Time.frameCount == f + 1) return true;
        return Input.GetKeyDown(k);
    }

    public static void Press(KeyCode k) => pressed[k] = Time.frameCount;

    public static void Reset() { Active = false; Move = Vector2.zero; Run = false; pressed.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Reset();
}

/// <summary>Пустой объект, на котором крутятся корутины записи обзора.</summary>
public class DemoHost : MonoBehaviour
{
    void Awake() => DontDestroyOnLoad(gameObject);
}
