# First-Time Asset Download - Quick Start (5 Minutes)

## TL;DR - What You Get

A system that on **first app launch**:
1. Checks if device is online
2. Downloads shared assets via Addressables (plays video in background)
3. Shows progress slider
4. After video finishes → shows "Tap to Start" button
5. Automatically marks as completed (doesn't repeat)
6. On offline → skips everything, goes straight to menu

---

## Setup in 5 Minutes

### Step 1: Create UI in Scene (2 min)

In your **AttentionScene**, add these UI elements (if not already there):

```
Canvas (exists already)
└── [Create new Panel] DownloadUIContainer (hidden by default)
    ├── RawImage (name: "VideoDisplay") - for video playback
    ├── Panel (for progress UI)
    │   ├── Slider (name: "ProgressSlider")
    │   ├── Text (name: "ProgressText") - shows "45%"
    │   └── Text (name: "StatusText") - shows "Downloading..."
    └── Button (name: "TapToStartButton") - hidden, appears after video
```

### Step 2: Configure GameObject (2 min)

1. Select **AttentionUI GameObject** (or wherever you want the downloader)
2. **Add Component** → Search → `FirstTimeAssetDownloader`
3. **Add Component** → Search → `VideoPlayer`

### Step 3: Assign References (1 min)

In the Inspector for the GameObject:

**FirstTimeAssetDownloader section:**
```
Download Settings
└── Shared Assets Addressable Key: "SharedAssets"

Video Settings
└── Download Background Video: [Drag your video file here]

UI References
├── Video Display: [Drag RawImage "VideoDisplay"]
├── Progress Slider: [Drag Slider "ProgressSlider"]
├── Progress Text: [Drag Text "ProgressText"]
├── Status Text: [Drag Text "StatusText"]
├── Tap to Start Button: [Drag Button "TapToStartButton"]
└── Download UI Container: [Drag Panel "DownloadUIContainer"]
```

**AttentionUI section:**
```
First-Time Asset Download Settings
├── Enable First Time Asset Download: ✓ (checkbox ON)
└── Asset Downloader: [Drag the same GameObject/FirstTimeAssetDownloader]
```

### Step 4: Setup Addressables (1 min minimum)

1. **Window** → **Addressables** → **Groups**
2. Create group named: `SharedAssets`
3. Drag shared assets into this group
4. **Addressables** → **Build** → **New Build** → **Default Build Script**
5. This creates a `ServerData` folder (upload to CDN later)

---

## That's It! 

Now when you play:
- **First time + Online**: Shows video + download progress
- **First time + Offline**: Skips everything
- **After that**: Goes straight to menu (no download)

---

## Testing

**Test First Download:**
```
1. In AttentionUI Inspector → Check "Reset First Time Flag On Start"
2. Play scene
3. Expected: Video plays, slider fills, "Tap to Start" appears
4. Uncheck after testing
```

**Reset for Re-testing:**
```csharp
// In console or debug code:
FirstTimeAssetDownloader.ResetDownloadFlag();
```

---

## Key Points

| Item | Value |
|------|-------|
| **Auto-detection** | Checks PlayerPrefs for "HasDownloadedSharedAssets" |
| **Offline check** | Uses `Application.internetReachability` |
| **Video minimum** | Plays at least once, even if download faster |
| **Progress updates** | Real-time slider updates during download |
| **Caching** | Downloaded assets cached locally (no re-download) |
| **Events** | Subscribe to OnDownloadStarted, OnDownloadProgress, OnDownloadCompleted, OnDownloadFailed |

---

## Important Notes

⚠️ **Must have:**
- VideoPlayer component on same GameObject as FirstTimeAssetDownloader
- RawImage (not Image) for VideoDisplay
- "SharedAssets" Addressables group created
- Video file (MP4 recommended, 8-15 seconds duration)

⚠️ **What it does:**
- ✅ Auto-detects first launch
- ✅ Skips if offline
- ✅ Plays video minimum once
- ✅ Shows "Tap to Start" if download incomplete
- ✅ Caches downloaded assets
- ✅ Never repeats download

---

## Common Issues

| Problem | Solution |
|---------|----------|
| UI doesn't appear | Check DownloadUIContainer assigned in inspector |
| Video doesn't play | Check video file assigned, RawImage assigned |
| Slider doesn't move | Check ProgressSlider assigned, has data |
| Button doesn't appear | Check TapToStartButton assigned |
| Always downloads | Check PlayerPrefs, enable "Reset First Time Flag" checkbox |
| Always skips | Check if offline mode enabled, or already downloaded (check PlayerPrefs) |

---

## Advanced: Custom Events

```csharp
FirstTimeAssetDownloader downloader = GetComponent<FirstTimeAssetDownloader>();

downloader.OnDownloadProgress += (progress) => {
    Debug.Log($"Download: {progress * 100}%");
};

downloader.OnDownloadCompleted += () => {
    Debug.Log("Done!");
};

downloader.OnDownloadFailed += (error) => {
    Debug.Log($"Error: {error}");
};
```

---

## Next Steps

1. ✅ Implement these 4 steps above
2. ✅ Test on real device (or simulate offline)
3. ✅ Upload Addressables to CDN (Firebase, S3, etc.)
4. ✅ Update Addressables load path to CDN URL
5. ✅ Done! Works in production

**For detailed guide:** See `FIRST_TIME_ASSET_DOWNLOAD_SETUP.md`

