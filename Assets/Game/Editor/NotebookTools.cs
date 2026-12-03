using UnityEditor;
using UnityEngine;

/// <summary>Проверка дневника путника из редактора (Play Mode).</summary>
public static class NotebookTools
{
    const string P = "Tools/Diploma/Notebook/";
    static bool Ok() { if (Application.isPlaying && MurasNotebook.Instance != null) return true; Debug.Log("MURAS: сначала нажми Play в сцене Village."); return false; }

    [MenuItem(P + "Open: Bag (Капчык)")] static void Bag() { if (Ok()) MurasNotebook.Open(MurasNotebook.Tab.Bag); }
    [MenuItem(P + "Open: Words (Сөздүк)")] static void Words() { if (Ok()) MurasNotebook.Open(MurasNotebook.Tab.Words); }
    [MenuItem(P + "Open: Map (Карта)")] static void Map() { if (Ok()) MurasNotebook.Open(MurasNotebook.Tab.Map); }
    [MenuItem(P + "Open: Epic (Манас)")] static void Epic() { if (Ok()) MurasNotebook.Open(MurasNotebook.Tab.Epic); }
    [MenuItem(P + "Open: Awards (Сыйлык)")] static void Awards() { if (Ok()) MurasNotebook.Open(MurasNotebook.Tab.Awards); }
    [MenuItem(P + "Close")] static void Close() { if (Ok()) MurasNotebook.Instance.Close(); }

    [MenuItem(P + "Test: open Pause")] static void Pause() { if (!Application.isPlaying) return; var pm = Object.FindAnyObjectByType<PauseMenu>(); if (pm != null) pm.SetPaused(!PauseMenu.IsPaused); }
    [MenuItem(P + "Test: open Pause → Settings")] static void PauseSettings() { if (!Application.isPlaying) return; var pm = Object.FindAnyObjectByType<PauseMenu>(); if (pm == null) return; if (!PauseMenu.IsPaused) pm.SetPaused(true); typeof(PauseMenu).GetMethod("ShowSettings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(pm, null); }
    [MenuItem(P + "Test: open Bazaar (trader)")] static void Bazaar() { if (Application.isPlaying && VillageShop.Instance != null) { if (VillageShop.IsOpen) VillageShop.Instance.Close(); else VillageShop.Instance.Open(true); } }
    [MenuItem(P + "Test: open Wardrobe")] static void Wardrobe() { if (Application.isPlaying && VillageShop.Instance != null) { if (VillageShop.IsOpen) VillageShop.Instance.Close(); else VillageShop.Instance.Open(false); } }

    [MenuItem(P + "Test: give sample items and words")]
    static void Give()
    {
        if (!Ok()) return;
        Inventory.Add("boorsok", 3, false); Inventory.Add("alma", 2, false); Inventory.Add("kymyz", 1, false); Inventory.Add("monko", 1, false);
        Inventory.Add("chuko", 1, false); Inventory.Add("felt", 1, false); Inventory.Add("lantern", 1, false); Inventory.Add("shyrdak_big", 1, false);
        Vocab.Unlock("boz_uy", "kerege", "tunduk", "kiyiz", "salam", "rahmat", "apa", "aksakal", "boorsok", "alma", "kymyz", "shyrdak", "komuz", "manaschy");
    }
}
