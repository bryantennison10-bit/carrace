using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pre-race shader & asset warmup. Eliminates the countdown-time hitch (3-2-1)
/// that happens when Unity compiles shader variants for car / track / particle
/// materials the first time they appear in the camera frustum.
///
/// Approach:
///   1. As soon as a race scene loads, find every Renderer in the scene.
///   2. Collect each unique material's shader.
///   3. Call Material.SetPass(0) on each — that triggers shader compilation +
///      uploads constant buffers without actually drawing pixels. The cost is
///      paid silently behind the loading screen instead of during countdown.
///   4. Drop menu-scene assets and run a single GC so race starts on a clean heap.
///
/// Auto-installer: a single static instance is created on the first scene load.
/// No manual setup required — works in every race scene automatically.
/// </summary>
public static class RaceSceneWarmup
{
    // Match against scene name. Lowercased contains-check so "Kashi", "kota_track", etc. all work.
    private static readonly string[] RaceSceneHints =
    {
        "race", "drift", "track", "kashi", "delhi", "kota", "marina", "iceland", "jaipur"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsRaceScene(scene.name)) return;

        var host = WarmupHost.Instance;
        host.StartCoroutine(WarmupRoutine());
    }

    private static bool IsRaceScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;
        string lower = sceneName.ToLowerInvariant();
        if (lower.Contains("menu") || lower.Contains("lobby") || lower.Contains("garage"))
            return false;
        for (int i = 0; i < RaceSceneHints.Length; i++)
            if (lower.Contains(RaceSceneHints[i])) return true;
        return false;
    }

    private static IEnumerator WarmupRoutine()
    {
        // Wait two frames so all Awake/Start lifecycles + camera spawning settle.
        yield return null;
        yield return null;

        // ── Material / shader pre-warm ──────────────────────────────────────
        // For every renderer in the scene, force-bind each unique shared material's
        // first pass. Unity compiles the shader variant + uploads textures here
        // instead of during the visible 3-2-1 countdown. SetPass on a broken material
        // can throw — wrapped in a small try/catch around the single call, so the loop
        // (which contains the yield) stays outside any try/catch.
        HashSet<Material> seen = new HashSet<Material>();
        Renderer[] renderers = Object.FindObjectsOfType<Renderer>();
        int passes = 0;
        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null) continue;
            var mats = r.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                var mat = mats[m];
                if (mat == null || mat.shader == null) continue;
                if (!seen.Add(mat)) continue;
                try { mat.SetPass(0); }
                catch { /* skip materials whose shader fails to compile */ }
                passes++;
                // Yield every 64 materials so the loading-screen UI keeps updating.
                if ((passes & 0x3F) == 0)
                    yield return null;
            }
        }
#if UNITY_EDITOR
        Debug.Log($"[RaceSceneWarmup] Pre-warmed {passes} unique materials.");
#endif

        // ── Heap cleanup so race starts on a clean GC state ─────────────────
        bool unloadStarted = false;
        try
        {
            var op = Resources.UnloadUnusedAssets();
            unloadStarted = op != null;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[RaceSceneWarmup] UnloadUnusedAssets failed: {e.Message}");
        }

        if (unloadStarted)
            yield return null;

        // Single GC pass — double-pass + WaitForPendingFinalizers blocked too long on Z Fold 4.
        try
        {
            System.GC.Collect();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[RaceSceneWarmup] GC pass failed: {e.Message}");
        }

#if UNITY_EDITOR
        Debug.Log("[RaceSceneWarmup] Race scene fully warmed (materials + heap clean).");
#endif
    }

    /// <summary>Hidden DontDestroyOnLoad host so RaceSceneWarmup can run coroutines.</summary>
    private class WarmupHost : MonoBehaviour
    {
        private static WarmupHost _instance;
        public static WarmupHost Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[RaceSceneWarmup]");
                    go.hideFlags = HideFlags.HideAndDontSave;
                    _instance = go.AddComponent<WarmupHost>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }
    }
}
