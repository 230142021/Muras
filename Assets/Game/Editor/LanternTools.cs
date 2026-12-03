using UnityEditor;
using UnityEngine;

/// <summary>Проверка фонаря-чырака в Play Mode.</summary>
public static class LanternTools
{
    [MenuItem("Tools/Diploma/Lantern/Test: give lantern + turn on")]
    static void On()
    {
        if (!Application.isPlaying) return;
        if (Inventory.Count("lantern") == 0) Inventory.Add("lantern", 1, false);
        if (!PlayerLantern.IsOn) PlayerLantern.Toggle();
    }

    static Behaviour follow;

    [MenuItem("Tools/Diploma/Lantern/Test: close-up camera (toggle)")]
    static void CloseUp()
    {
        if (!Application.isPlaying || PlayerLantern.Instance == null || Camera.main == null) return;
        var cam = Camera.main;
        var f = cam.GetComponent<CameraFollow>();
        if (f != null && f.enabled)
        {
            f.enabled = false; follow = f;
            Transform p = PlayerLantern.Instance.transform;
            var lan = GameObject.Find("Chyrak (lantern)");
            float s = lan != null ? lan.transform.lossyScale.y : 1f;
            Vector3 target = lan != null ? lan.transform.position - Vector3.up * 0.15f * s : p.position + Vector3.up;
            cam.transform.position = target + (p.forward * 0.9f + p.right * 0.45f + Vector3.up * 0.12f) * s;
            cam.transform.LookAt(target);
            Debug.Log("[Lantern] scale " + s);
        }
        else if (follow != null) { follow.enabled = true; follow = null; }
    }
}
