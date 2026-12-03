using UnityEditor;
using UnityEngine;

/// <summary>Главное меню на живой сцене села: проверка из редактора.</summary>
public static class VillageMenuTools
{
    const string Key = "MURAS_MenuInEditor";
    const string Toggle = "Tools/Diploma/Main Menu/Show live menu on Play in Village";

    [MenuItem(Toggle)]
    static void ToggleMenu() => PlayerPrefs.SetInt(Key, PlayerPrefs.GetInt(Key, 0) == 1 ? 0 : 1);

    [MenuItem(Toggle, true)]
    static bool ToggleMenuCheck() { Menu.SetChecked(Toggle, PlayerPrefs.GetInt(Key, 0) == 1); return true; }

    [MenuItem("Tools/Diploma/Main Menu/Test: press New game")] static void PNew() => VillageMenu.DebugPress("new");
    [MenuItem("Tools/Diploma/Main Menu/Test: press Language")] static void PLang() => VillageMenu.DebugPress("lang");
    [MenuItem("Tools/Diploma/Main Menu/Test: press Settings")] static void PSet() => VillageMenu.DebugPress("settings");

    [MenuItem("Tools/Diploma/Main Menu/Open live menu now (Play Mode)")]
    static void OpenNow() { if (Application.isPlaying) VillageMenu.OpenNow(); else Debug.Log("MURAS: сначала нажми Play в сцене Village."); }
}
