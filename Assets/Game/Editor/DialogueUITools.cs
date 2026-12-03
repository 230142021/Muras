using UnityEditor;
using UnityEngine;

/// <summary>Проверка нового окна диалога: подсказка к слову и эмоции портрета.</summary>
public static class DialogueUITools
{
    [MenuItem("Tools/Diploma/Dialogue/Test: pin tooltip on first word (toggle)")]
    static void Pin() { KyrgyzTooltip.DebugPin = !KyrgyzTooltip.DebugPin; Debug.Log("[Dialogue] tooltip pin = " + KyrgyzTooltip.DebugPin); }

    static void Emote(BustEmote.Kind k)
    {
        if (!Application.isPlaying) return;
        foreach (var e in Object.FindObjectsByType<BustEmote>(FindObjectsSortMode.None))
            if (e.isActiveAndEnabled) e.Play(k);
    }

    [MenuItem("Tools/Diploma/Dialogue/Test: emote heart")] static void H() => Emote(BustEmote.Kind.Heart);
    [MenuItem("Tools/Diploma/Dialogue/Test: emote dots (wrong)")] static void D() => Emote(BustEmote.Kind.Dots);
    [MenuItem("Tools/Diploma/Dialogue/Test: emote question")] static void Q() => Emote(BustEmote.Kind.Question);
    [MenuItem("Tools/Diploma/Dialogue/Test: emote excl")] static void E() => Emote(BustEmote.Kind.Excl);
}
