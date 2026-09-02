using UnityEngine;

/// <summary>
/// Auto-detects device performance tier on FIRST-EVER launch (before any scene loads).
/// Sets quality to Normal (0) on low-end devices, High (1) on high-end devices.
///
/// After first launch the saved PlayerPrefs value is used — this detector is skipped.
/// Player can still manually change quality in Settings and it will NOT be overridden.
///
/// Execution order: BeforeSceneLoad → this runs → AfterSceneLoad → GameOptions.OnLoadScene()
/// </summary>
public static class DeviceQualityDetector
{
    // PlayerPrefs key that marks "auto-detection already done once"
    private const string AutoDetectedKey = "QualityAutoDetected";

    // Bump this whenever quality-level config changes shape (e.g. tier mapping rewritten).
    // Stored alongside the AutoDetectedKey so installed users get re-detected on next launch.
    // v3: mobile auto-detect now caps at Medium — flagships are no longer auto-assigned Ultra.
    // v4: iOS gets its own thresholds — Apple chips have 6 cores even on flagships, so the
    //     Android core-count gate (>=8) was wrongly pushing every iPhone to Low.
    private const int    AutoDetectedVersion = 4;
    private const string AutoDetectedVersionKey = "QualityAutoDetectedVersion";

    // ─────────────────────────────────────────────────────────────────────────
    // Entry point — Unity calls this automatically, no GameObject needed.
    // ─────────────────────────────────────────────────────────────────────────
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AutoDetectOnFirstLaunch()
    {
        // Skip if already detected AT THIS VERSION. If the AutoDetectedVersion bumped (we re-shaped
        // the tier mapping), force re-detection so existing installs don't stay stuck on a stale value.
        bool alreadyDone = PlayerPrefs.GetInt(AutoDetectedKey, 0) == 1;
        bool sameVersion = PlayerPrefs.GetInt(AutoDetectedVersionKey, 0) == AutoDetectedVersion;
        if (alreadyDone && sameVersion)
        {
#if UNITY_EDITOR
            int saved = PlayerPrefs.GetInt(C.QualityPrefName, 1);
            Debug.Log($"[DeviceQualityDetector] Skipped (already detected at v{AutoDetectedVersion}). Saved quality = {QualityLevelName(saved)}");
#endif
            return;
        }

        // ── Detect ──────────────────────────────────────────────────────────
        int detectedQuality = DetectDeviceTier();

        // ── Persist ─────────────────────────────────────────────────────────
        // Single canonical key now: C.QualityPrefName ("Quality").
        // QualitySettingsManager.GetCurrentQualityLevel() reads the same key.
        PlayerPrefs.SetInt(C.QualityPrefName,        detectedQuality);
        PlayerPrefs.SetInt(AutoDetectedKey,          1);
        PlayerPrefs.SetInt(AutoDetectedVersionKey,   AutoDetectedVersion);
        PlayerPrefs.Save();

        // ── Apply immediately (before any MonoBehaviour Awake runs) ──────────
        QualitySettings.SetQualityLevel(detectedQuality, true);
        // Canonical cap: Low = 30 FPS, Medium/Ultra = 60 FPS on mobile (never panel Hz — that overheats).
        Application.targetFrameRate = GameOptions.GetTargetFrameRate(detectedQuality);
        Shader.globalMaximumLOD     = (detectedQuality + 2) * 100;

#if UNITY_EDITOR
        Debug.Log(
            $"[DeviceQualityDetector] FIRST LAUNCH — auto-detected quality: {QualityLevelName(detectedQuality)}\n" +
            $"  RAM            : {SystemInfo.systemMemorySize} MB\n"                                              +
            $"  GPU VRAM       : {SystemInfo.graphicsMemorySize} MB\n"                                            +
            $"  CPU Cores      : {SystemInfo.processorCount}\n"                                                   +
            $"  GPU Device     : {SystemInfo.graphicsDeviceName}\n"                                               +
            $"  Graphics Tier  : {Graphics.activeTier}\n"                                                         +
            $"  Target FPS     : {Application.targetFrameRate}"
        );
#endif
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 3-tier detection. Returns:
    //   0 (Low)    — budget / old phones, no realtime shadows
    //   1 (Medium) — mid-range / older flagships, hard shadows @ 25m
    //   2 (Ultra)  — flagships, soft shadows @ 80m + premium effects
    //
    // NOTE: on MOBILE this auto-detector now CAPS AT MEDIUM (1) — it never auto-assigns Ultra (2).
    // Even Ultra-capable flagships get Medium by default; sustained Ultra overheats phones.
    // Ultra stays available — the player just opts into it manually from in-game quality settings.
    // Desktop is unaffected and still defaults to Ultra.
    //
    // Tier examples:
    //   Samsung M31  (6GB, Exynos 9611, Mali-G72 MP3)      → Medium  (just barely)
    //   Redmi Note 10 (4GB, Snapdragon 678)                → Low
    //   OnePlus 9    (8GB, Snapdragon 888, Adreno 660)     → Ultra
    //   Samsung S21  (8GB, Exynos 2100, Mali-G78)          → Ultra
    //   Z Fold 4     (12GB, Snapdragon 8+ Gen 1, Adreno 730) → Ultra
    //   iPhone 14 Pro/15+ (6/8GB, A16/A17 Pro)             → Ultra
    //   S22 Ultra+   (12GB, Snapdragon 8 Gen1+)            → Ultra
    // ─────────────────────────────────────────────────────────────────────────
    private static int DetectDeviceTier()
    {
        // Desktop / standalone: assume GPU headroom — pick Ultra by default.
        if (!Application.isMobilePlatform)
        {
#if UNITY_EDITOR
            Debug.Log("[DeviceQualityDetector] Desktop platform — defaulting to Ultra (2)");
#endif
            return 2;
        }

        int ram         = SystemInfo.systemMemorySize;
        int cores       = SystemInfo.processorCount;
        int vram        = SystemInfo.graphicsMemorySize;
        int shaderLevel = SystemInfo.graphicsShaderLevel;

#if UNITY_IOS
        // iOS has its own gate. Apple's per-core perf is ~2x Android's, and even
        // flagships ship with 6 cores (2 perf + 4 efficiency), so the Android
        // `cores >= 8` check wrongly drops every iPhone to Low. Unified memory
        // also means VRAM is reported as shared system RAM — gating on it is noise.
        //
        //   iPhone 8 / X      (A11, 2-3 GB)   → Low
        //   iPhone XR / 11    (A12/A13, 4 GB) → Medium (A12 ≈ Snapdragon 855)
        //   iPhone 12 / 13    (A14/A15, 4 GB) → Medium
        //   iPhone 13/14 Pro  (A15/A16, 6 GB) → Medium  ← target
        //   iPhone 15/16 Pro  (A17/A18, 8 GB) → Ultra-capable (capped to Medium)
        bool iosMedium = ram >= 3500 && shaderLevel >= 45;
        bool iosUltra  = ram >= 7000 && shaderLevel >= 50;

#if UNITY_EDITOR
        Debug.Log(
            $"[DeviceQualityDetector] iOS spec check:\n" +
            $"  RAM    {ram} MB     → Ultra:{(iosUltra?"PASS":"FAIL")}  Medium:{(iosMedium?"PASS":"FAIL")}\n" +
            $"  Cores  {cores} (not gated on iOS)\n" +
            $"  Shader lvl {shaderLevel}\n" +
            $"  → Resolved tier: {(iosUltra ? "Ultra-capable (capped to Medium)" : iosMedium ? "Medium" : "Low")}"
        );
#endif

        if (iosUltra || iosMedium) return 1;
        return 0;
#else
        // --- Android Ultra (flagship 2021+) ---
        // Lowered threshold so Z Fold 4 / S22 / OnePlus 9 Pro all qualify.
        bool ultraRam    = ram         >= 7000;  // 8GB+ phones (~7500 MB reported)
        bool ultraVram   = vram        >= 2500;  // Adreno 660+, Mali-G78+
        bool ultraCores  = cores       >= 8;
        bool ultraShader = shaderLevel >= 50;
        bool isUltra     = ultraRam && ultraVram && ultraCores && ultraShader;

        // --- Android Medium (capable mid-range — Snapdragon 7-series, Adreno 619+, Mali-G77+) ---
        // Threshold lifted so weak GPUs (Mali-G72 MP3 in M31) fall to Low automatically.
        // M31 reports ~5800 MB RAM and ~1800 MB VRAM but its 3-core Mali-G72 can't sustain
        // soft shadows + 45m + 2 cascades. Better to ship Low with no shadows than stutter.
        bool medRam      = ram         >= 6800;  // 8GB+ phones (~7200 MB+ reported)
        bool medVram     = vram        >= 2000;  // Adreno 619+, Mali-G77+
        bool medCores    = cores       >= 8;
        bool isMedium    = medRam && medVram && medCores && shaderLevel >= 50;

#if UNITY_EDITOR
        Debug.Log(
            $"[DeviceQualityDetector] Android spec check:\n" +
            $"  RAM    {ram} MB     → Ultra:{(ultraRam?"PASS":"FAIL")}  Medium:{(medRam?"PASS":"FAIL")}\n" +
            $"  VRAM   {vram} MB    → Ultra:{(ultraVram?"PASS":"FAIL")}  Medium:{(medVram?"PASS":"FAIL")}\n" +
            $"  Cores  {cores}\n" +
            $"  Shader lvl {shaderLevel}\n" +
            $"  → Resolved tier: {(isUltra ? "Ultra-capable (capped to Medium)" : isMedium ? "Medium" : "Low")}"
        );
#endif

        // Auto-detection deliberately caps at Medium on mobile — it never assigns Ultra.
        // Even Ultra-capable flagships are given Medium by default: sustained Ultra
        // (realtime reflection probes, 4 shadow cascades, 80 m shadows, 3 pixel lights)
        // overheats phones. Players who specifically want Ultra opt in from in-game settings.
        if (isUltra || isMedium) return 1; // Ultra-capable OR mid-range → Medium
        return 0;                          // Low → stays Low
#endif
    }

#if UNITY_EDITOR
    private static string QualityLevelName(int level)
    {
        switch (level)
        {
            case 0: return "Low (Budget / old)";
            case 1: return "Medium (Mid-range / older flagship)";
            case 2: return "Ultra (Top-tier flagship)";
            default: return $"Custom ({level})";
        }
    }
#endif
}
