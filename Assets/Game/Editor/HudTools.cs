using UnityEditor;
using UnityEngine;

/// <summary>Проверка контекстного HUD в Play Mode.</summary>
public static class HudTools
{
    [MenuItem("Tools/Diploma/HUD/Test: hover nearest labeled object")]
    static void Hover() { if (Application.isPlaying) Debug.Log("[HUD] " + MurasHud.DebugHoverNearest()); }

    [MenuItem("Tools/Diploma/HUD/Test: stop hover")]
    static void StopHover() => MurasHud.DebugHover = null;

    [MenuItem("Tools/Diploma/HUD/Test: walking fade (toggle)")]
    static void Walk() { MurasHud.DebugWalk = !MurasHud.DebugWalk; Debug.Log("[HUD] walk = " + MurasHud.DebugWalk); }

    [MenuItem("Tools/Diploma/HUD/Test: prompt [E] near yurt (toggle)")]
    static void Prompt()
    {
        MurasHud.DebugPrompt = MurasHud.DebugPrompt == null ? "<b><color=#E8B04A>E</color></b>  —  " + "войти в юрту" : null;
    }

    [MenuItem("Tools/Diploma/HUD/Test: full quest list (K)")]
    static void List()
    {
        const string k = "MURAS_QuestCardCollapsed";
        PlayerPrefs.SetInt(k, PlayerPrefs.GetInt(k, 1) == 1 ? 0 : 1);
    }
}
