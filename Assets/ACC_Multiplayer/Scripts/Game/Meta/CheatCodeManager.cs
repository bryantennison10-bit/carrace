using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GameBalance;

/// <summary>
/// Cheat code system — type any cheat code on the keyboard and it activates instantly.
///
/// Available cheat codes (case-insensitive):
///   UNLOCKALLCARS    - Unlocks all cars
///   UNLOCKALLTRACKS  - Unlocks all tracks
///   MAXMONEY         - Sets money to 999999
///   UNLOCKALL        - Unlocks all cars, all tracks, sets max money, +10 Boost Tokens & +10 Free Powerups
///   SKIP             - Marks the tutorial as completed (skips it on next launch)
///
/// Usage: Attach this component to a persistent GameObject in your main menu scene
///        (or any scene). It will survive scene loads via DontDestroyOnLoad.
/// </summary>
public class CheatCodeManager : MonoBehaviour
{
    // ── Inspector ──────────────────────────────────────────────────────────────────
    [Header("Notification Settings")]
    [SerializeField] float notificationDuration = 3f;
    [SerializeField] string notificationPrefix   = "CHEAT: ";

    // ── Private State ──────────────────────────────────────────────────────────────
    public static CheatCodeManager Instance => _instance;
    private static CheatCodeManager _instance;

    // Circular input buffer — we only need to keep as many chars as the longest code
    private const int BufferSize = 20;
    private char[] _buffer = new char[BufferSize];
    private int    _bufferHead = 0; // index where the next char is written

    // Notification display
    private string  _notificationMessage = "";
    private float   _notificationTimer   = 0f;

    // Cheat code definitions (stored upper-case so we can compare easily)
    private static readonly (string code, string label)[] CheatCodes = new[]
    {
        ("UNLOCKALLCARS",   "All Cars Unlocked!"),
        ("UNLOCKALLTRACKS", "All Tracks Unlocked!"),
        ("MAXMONEY",        "Money Maxed Out!"),
        ("SPECIALEVENT",    "Special Event Unlocked!"),
        ("UNLOCKALL",       "Everything Unlocked! +10 Boosters & Powerups"),
        ("FPS",             "FPS Counter Toggled!"),
        ("SKIP",            "Tutorial Skipped!"),
    };

    // ── Auto-Bootstrap ─────────────────────────────────────────────────────────────
    // Ensures a singleton exists in EVERY scene from the moment the game starts,
    // not just in scenes where the manager has been hand-placed. Without this,
    // codes like SKIP cannot be triggered in the Tutorial scene because that scene
    // boots before MainMenuScene (the only scene with the manager in its hierarchy).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoBootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("CheatCodeManager (Auto)");
        go.AddComponent<CheatCodeManager>();
        // Awake will run, set _instance, and DontDestroyOnLoad it.
    }

    // ── Unity Lifecycle ────────────────────────────────────────────────────────────
    private void Awake()
    {
        // Singleton — one instance persists across all scenes
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        // Input.inputString contains all characters typed this frame (handles shift, etc.)
        foreach (char c in Input.inputString)
        {
            // Ignore non-printable characters except letters, digits
            if (c < 32) continue;

            // Store upper-case to allow case-insensitive matching
            _buffer[_bufferHead] = char.ToUpper(c);
            _bufferHead = (_bufferHead + 1) % BufferSize;

            CheckCheats();
        }

        // Count down notification timer
        if (_notificationTimer > 0f)
            _notificationTimer -= Time.deltaTime;
    }

    // ── Cheat Detection ────────────────────────────────────────────────────────────
    private void CheckCheats()
    {
        foreach (var (code, label) in CheatCodes)
        {
            if (BufferEndsWith(code))
            {
                ActivateCheat(code, label);
                // Clear buffer after a successful activation to avoid re-triggering
                System.Array.Clear(_buffer, 0, BufferSize);
                _bufferHead = 0;
                break;
            }
        }
    }

    /// <summary>Returns true if the circular input buffer ends with <paramref name="code"/>.</summary>
    private bool BufferEndsWith(string code)
    {
        if (code.Length > BufferSize) return false;

        for (int i = 0; i < code.Length; i++)
        {
            // Walk backwards from _bufferHead
            int idx = (_bufferHead - 1 - i + BufferSize) % BufferSize;
            if (_buffer[idx] != code[code.Length - 1 - i])
                return false;
        }
        return true;
    }

    // ── Cheat Actions ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Checks if <paramref name="text"/> is an exact cheat code and activates it.
    /// Returns true if a cheat was triggered (so callers can suppress normal behaviour).
    /// </summary>
    public bool TryActivateExact(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string upper = text.Trim().ToUpper();
        foreach (var (code, label) in CheatCodes)
        {
            if (upper == code)
            {
                ActivateCheat(code, label);
                PlayerPrefs.Save();
                return true;
            }
        }
        return false;
    }

    private void ActivateCheat(string code, string label)
    {
        switch (code)
        {
            case "UNLOCKALLCARS":
                UnlockAllCars();
                break;
            case "UNLOCKALLTRACKS":
                UnlockAllTracks();
                break;
            case "MAXMONEY":
                SetMaxMoney();
                break;
            case "SPECIALEVENT":
                UnlockSpecialEvent();
                break;
            case "UNLOCKALL":
                UnlockAllCars();
                UnlockAllTracks();
                SetMaxMoney();
                UnlockSpecialEvent();
                PlayerPrefs.SetInt(DailyMissionManager.KEY_BOOST_TOKENS,  PlayerPrefs.GetInt(DailyMissionManager.KEY_BOOST_TOKENS,  0) + 10);
                PlayerPrefs.SetInt(DailyMissionManager.KEY_FREE_POWERUPS, PlayerPrefs.GetInt(DailyMissionManager.KEY_FREE_POWERUPS, 0) + 10);
                DailyMissionManager.NotifyUpdated();
                break;
            case "FPS":
                ToggleFPSCounter();
                break;
            case "SKIP":
                SkipTutorial();
                break;
        }

        PlayerPrefs.Save();
        ShowNotification(notificationPrefix + label);
        Debug.Log($"[CheatCode] Activated: {code}");
    }

    // ── Individual Cheat Implementations ──────────────────────────────────────────

    private static void UnlockAllCars()
    {
        // Unlock cars from both singleplayer and multiplayer lists
        var seen = new HashSet<string>();

        foreach (var car in B.GameSettings.DefaultRegimeSettings.AvailableCars)
        {
            if (car != null && seen.Add(car.name))
                PlayerProfile.SetObjectAsBought(car);
        }

        foreach (var car in B.MultiplayerSettings.AvailableCarsForMultiplayer)
        {
            if (car != null && seen.Add(car.name))
                PlayerProfile.SetObjectAsBought(car);
        }

        // Also cover any cars referenced inside each track's RegimeSettings
        foreach (var track in B.GameSettings.Tracks)
        {
            if (track == null || track.RegimeSettings == null) continue;
            foreach (var car in track.RegimeSettings.AvailableCars)
            {
                if (car != null && seen.Add(car.name))
                    PlayerProfile.SetObjectAsBought(car);
            }
        }

        Debug.Log($"[CheatCode] Unlocked {seen.Count} car(s).");
    }

    private static void UnlockAllTracks()
    {
        var tracks = B.GameSettings.Tracks;

        // First pass: mark every track as bought, completed(1st), and top-3.
        // This satisfies all unlock condition types in one sweep.
        foreach (var track in tracks)
        {
            if (track == null) continue;
            PlayerProfile.SetObjectAsBought(track);       // covers UnlockByMoney
            PlayerProfile.SetTrackAsComplited(track);     // covers UnlockByTrackComleted
            PlayerProfile.SetTrackAsTop3Completed(track); // covers UnlockByTrackTop3
        }

        // Second pass: for tracks that require completing a DIFFERENT track,
        // the first pass already set that prerequisite track as completed, so no extra work needed.

        Debug.Log($"[CheatCode] Unlocked {tracks.Count} track(s).");
    }

    private static void SetMaxMoney()
    {
        PlayerProfile.Money = 999999;
        Debug.Log("[CheatCode] Money set to 999999.");
    }

    private static void UnlockSpecialEvent()
    {
        // ── 1. Ensure TracksPlayedTotal is high enough so FooterTabManager
        //       always unlocks the Special Events tab (regardless of its threshold)
        int current = PlayerPrefs.GetInt("TracksPlayedTotal", 0);
        if (current < 999)
            PlayerPrefs.SetInt("TracksPlayedTotal", 999);

        // ── 2. Ensure event is started and all races are completed
        if (!PlayerPrefs.HasKey("SpecialEvent_StartDate"))
            PlayerPrefs.SetString("SpecialEvent_StartDate", System.DateTime.UtcNow.ToString("o"));

        var mgr = SpecialEventManager.Instance;
        int totalRaces = mgr != null ? mgr.GetTotalRaces() : 3;
        for (int i = 0; i < totalRaces; i++)
        {
            if (mgr != null)
                mgr.MarkRaceCompleted(i);
            else
                PlayerPrefs.SetInt(string.Format("SpecialEvent_Race{0}_Completed", i), 1);
        }

        PlayerPrefs.SetInt("SpecialEvent_RewardClaimed", 1);
        PlayerPrefs.Save();

        // ── 3. Immediately refresh the footer tab UI if it is in scene
        var footerMgr = Object.FindObjectOfType<FooterTabManager>();
        if (footerMgr != null)
            footerMgr.RefreshTabLockStates();

        Debug.Log("[CheatCode] Special event unlocked and footer tabs refreshed.");
    }

    private static void SkipTutorial()
    {
        // In-flight skip: if the tutorial is actually running right now, hand off
        // to TutorialManager so it can stop its coroutines and run the same
        // completion path as a natural finish (PlayerPrefs, UI, scene load).
        if (TutorialManager.IsTutorialMode && TutorialManager.Instance != null)
        {
            TutorialManager.Instance.SkipTutorial();
            return;
        }

        // Fallback (typed from menu / outside the tutorial scene): just mark it
        // done so the tutorial scene early-outs on next launch.
        PlayerPrefs.SetInt(TutorialManager.KEY_TUTORIAL_COMPLETED, 1);
        PlayerPrefs.SetInt(TutorialManager.KEY_TUTORIAL_STARTED, 0);
        PlayerPrefs.Save();
        Debug.Log("[CheatCode] Tutorial marked as completed (will skip on next launch).");
    }

    private static void ToggleFPSCounter()
    {
        // Toggle saved preference (works even if FPSCounter isn't in the current scene)
        int current = PlayerPrefs.GetInt("FPSCounterEnabled", 0);
        int newState = current == 1 ? 0 : 1;
        PlayerPrefs.SetInt("FPSCounterEnabled", newState);
        PlayerPrefs.Save();

        // If FPSCounter is already in the scene (e.g. in race), apply immediately
        var fpsCounter = Object.FindObjectOfType<FPSCounter>(true);
        if (fpsCounter != null)
            fpsCounter.SetVisible(newState == 1);

        Debug.Log($"[CheatCode] FPS Counter {(newState == 1 ? "enabled" : "disabled")} (saved for next scene too)");
    }

    // ── Notification (OnGUI) ───────────────────────────────────────────────────────
    public static void ShowToast(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        if (_instance == null) AutoBootstrap();
        if (_instance != null)
            _instance.ShowNotification(message);
    }

    private void ShowNotification(string message)
    {
        _notificationMessage = message;
        _notificationTimer   = notificationDuration;
    }

    private void OnGUI()
    {
        if (_notificationTimer <= 0f) return;

        // Fade out in the last 0.5 seconds
        float alpha = Mathf.Clamp01(_notificationTimer / Mathf.Min(0.5f, notificationDuration));

        // Build a simple centered label style
        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize  = 28,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        style.normal.textColor = new Color(0.2f, 1f, 0.2f, alpha); // bright green

        // Draw a dark shadow first, then the bright text on top
        float w = 600f, h = 60f;
        float x = (Screen.width  - w) * 0.5f;
        float y = Screen.height  * 0.85f;

        var shadowStyle = new GUIStyle(style);
        shadowStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.6f);
        GUI.Label(new Rect(x + 2, y + 2, w, h), _notificationMessage, shadowStyle);
        GUI.Label(new Rect(x,     y,     w, h), _notificationMessage, style);
    }
}
