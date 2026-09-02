# First-Time Asset Download System - Complete Setup Guide

## Overview
This system handles downloading shared assets on first game launch. It plays a background video during download, shows progress with a slider, and automatically skips if offline.

**Key Features:**
- ✅ Automatic first-time detection via PlayerPrefs
- ✅ Network connectivity check (skips if offline)
- ✅ Background video playback during download
- ✅ Progress slider showing download status
- ✅ "Tap to Start" button after video finishes
- ✅ Minimum video duration enforcement (video plays at least once)
- ✅ Addressables integration for efficient CDN-based downloads
- ✅ Seamless integration with existing AttentionUI flow

---

## System Components

### 1. **FirstTimeAssetDownloader.cs**
Main component managing:
- Download status tracking
- Video playback coordination
- Progress updates
- Network detection
- State management

**Location:** `Assets/ACC_Multiplayer/Scripts/UI/Menu/FirstTimeAssetDownloader.cs`

### 2. **AttentionUI.cs** (Updated)
Splash screen with integration for:
- Asset downloader initialization
- Download flow control
- Scene transition coordination

**Location:** `Assets/ACC_Multiplayer/Scripts/UI/Menu/AttentionUI.cs`

---

## Setup Instructions

### Step 1: Create UI Prefab or Hierarchy

Create the following in your Attention scene or as a prefab:

```
AttentionCanvas (Canvas)
├── AttentionPanel (Panel)
│   ├── Image (splash/background image)
│   ├── Text (any welcome text)
│   └── DownloadUIContainer (Panel) [NEW - hidden by default]
│       ├── VideoDisplay (RawImage)
│       │   └── Texture: None (set by VideoPlayer)
│       ├── ProgressPanel (Panel)
│       │   ├── ProgressSlider (Slider)
│       │   ├── ProgressText (TextMeshProUGUI) - shows percentage
│       │   └── StatusText (TextMeshProUGUI) - shows status message
│       └── TapToStartButton (Button)
│           └── Text: "Tap to Start"
```

**UI Hierarchy Details:**

| Element | Type | Purpose |
|---------|------|---------|
| DownloadUIContainer | Panel | Parent container, hidden by default |
| VideoDisplay | RawImage | Shows background video |
| ProgressSlider | Slider | Visual download progress (horizontal bar) |
| ProgressText | TextMeshProUGUI | Percentage text (e.g., "45%") |
| StatusText | TextMeshProUGUI | Status message (e.g., "Downloading: 150.5 MB") |
| TapToStartButton | Button | Appears after video finishes |

### Step 2: Configure FirstTimeAssetDownloader Component

1. Select the **AttentionUI GameObject**
2. Add the `FirstTimeAssetDownloader` component
3. Attach a `VideoPlayer` component to the same GameObject
4. Configure settings:

```
Download Settings
├── Shared Assets Addressable Key: "SharedAssets" ← Adjust to match your Addressables group name

Video Settings
├── Download Background Video: [Your Video Clip] ← Drag video here
├── Video URL: (optional, if using URL instead)

UI References
├── Video Display: [Drag RawImage from DownloadUIContainer]
├── Progress Slider: [Drag Slider component]
├── Progress Text: [Drag TextMeshProUGUI for percentage]
├── Status Text: [Drag TextMeshProUGUI for status]
├── Tap to Start Button: [Drag Button component]
├── Download UI Container: [Drag DownloadUIContainer Panel]

Control Settings
├── Minimum Video Duration: 8 (seconds - video plays at least this long)
├── Tap to Start Delay: 0.5 (seconds - delay before hiding UI)
```

### Step 3: Configure AttentionUI Component

1. Select the same **AttentionUI GameObject**
2. In AttentionUI inspector, find new settings:

```
First-Time Asset Download Settings
├── Enable First Time Asset Download: ✓ (checkbox)
└── Asset Downloader: [Drag the same GameObject/FirstTimeAssetDownloader]
```

### Step 4: Setup Addressables Group for Shared Assets

1. Open **Window > Addressables > Groups**
2. Create a new group: `SharedAssets`
3. Add all shared/common assets to this group:
   - Common UI prefabs
   - Global audio files
   - Shared visual effects
   - Common textures/materials
4. Set **Address** for each asset (e.g., `SharedAssets/UI/PauseMenuPrefab`)
5. In group settings:
   - **Build Path:** `ServerData/[BuildTarget]`
   - **Load Path:** `[UnityEngine.AddressableAssets.Addressables.RuntimePath]/[BuildTarget]`
6. Build the Addressables from **Addressables > Build > New Build > Default Build Script**

### Step 5: Video Setup (Important!)

**Choose ONE option:**

#### Option A: Using VideoClip (Local Video)
```
1. Import video file into Assets folder
2. In FirstTimeAssetDownloader inspector
   - Drag video into "Download Background Video" field
   - Leave "Video URL" empty
```

**Recommended video specs:**
- Duration: 8-15 seconds (users will watch at least once)
- Format: MP4 or WebM
- Resolution: 1920x1080
- Codec: H.264 (for maximum compatibility)

#### Option B: Using URL (Streaming Video)
```
1. Upload video to CDN/server
2. In FirstTimeAssetDownloader inspector
   - Leave "Download Background Video" empty
   - Enter video URL: "https://your-cdn.com/download-video.mp4"
```

**Example videos to use:**
- Game trailer explaining features
- "Downloading..." animation
- Loading sequence animation
- Brand/studio intro

---

## Workflow Explanation

### First Launch (New Player)

```
┌─────────────────────────────────────┐
│ Game Start                          │
│ AttentionUI loads                   │
└──────────────┬──────────────────────┘
               │
        ┌──────▼──────┐
        │ Is Online?  │
        └──┬────────┬─┘
      Yes  │        │ No
          │        │
          │    ┌───▼──────────┐
          │    │ Skip Download│
          │    │ Load Scene   │
          │    └───────┬──────┘
          │           │
    ┌─────▼──────────┐ │
    │ Show UI        │ │
    │ Start Video    │ │
    │ Start Download │ │
    └─────┬──────────┘ │
          │            │
    ┌─────▼──────────┐ │
    │ Video Playing  │ │
    │ Progress: 0%   │ │
    └─────┬──────────┘ │
          │            │
    [Download continues in background]
    Progress updates: 10%, 20%, 30%...
          │            │
    ┌─────▼──────────┐ │
    │ Video Finished │ │
    │ (minimum 1x)   │ │
    └─────┬──────────┘ │
          │            │
    ┌─────▼──────────┐ │
    │ Download Done? │ │
    └──┬─────────┬───┘ │
      Yes│       │No   │
        │   ┌───▼────────────┐
        │   │ Show "Tap..." │
        │   │ Wait for tap  │
        │   └───┬───────────┘
        │       │
        │   [User taps]
        │       │
    ┌───▼───────▼──────┐
    │ Mark Complete    │
    │ Hide Download UI │
    │ Load Next Scene  │
    └──────────────────┘
```

### Subsequent Launches

```
┌─────────────────────────────────────┐
│ Game Start                          │
│ AttentionUI loads                   │
│ FirstTimeDownloadNeeded() == false  │
└──────────────┬──────────────────────┘
               │
        ┌──────▼──────────┐
        │ Skip Download   │
        │ Load Main Menu  │
        └─────────────────┘
```

---

## How Download Detection Works

### Network Detection
```csharp
// Uses Application.internetReachability
// Returns true if: NetworkReachability.ReachableViaCarrierDataNetwork 
//              or NetworkReachability.ReachableViaLocalAreaNetwork

IsOnline() ←──┐
             ├─→ NetworkReachability.NotReachable = Offline
             ├─→ Reachable = Online
```

### First-Time Detection
```csharp
// Uses PlayerPrefs: "HasDownloadedSharedAssets"

First launch:  PlayerPrefs.HasKey() = false  ← Download needed
After download: PlayerPrefs.SetInt("HasDownloadedSharedAssets", 1)

Subsequent launches: PlayerPrefs.HasKey() = true  ← Skip download
```

### Progress Tracking
```
Download Handle (AsyncOperationHandle)
└─ PercentComplete (0 to 1)
   ├─ Gets updated every frame while downloading
   ├─ Updates UI Slider: progressSlider.value = progress
   └─ Shows text: progressText.text = "{(progress*100):F0}%"
```

---

## Events & Callbacks

You can subscribe to download events:

```csharp
// In your own script
FirstTimeAssetDownloader downloader = GetComponent<FirstTimeAssetDownloader>();

// Subscribe to events
downloader.OnDownloadStarted += () => {
    Debug.Log("Download started!");
};

downloader.OnDownloadProgress += (progress) => {
    Debug.Log($"Download: {progress * 100}%");
};

downloader.OnDownloadCompleted += () => {
    Debug.Log("Download finished!");
};

downloader.OnDownloadFailed += (error) => {
    Debug.LogError($"Download failed: {error}");
};

downloader.OnVideoFinished += () => {
    Debug.Log("Video finished!");
};
```

---

## Testing Instructions

### Test 1: First-Time Download (Online)

```
1. In AttentionUI inspector, enable: "Reset First Time Flag On Start"
2. Ensure device/build is ONLINE
3. Ensure Addressables catalog is built and uploaded
4. Play scene
5. Expected:
   ├─ Background video plays
   ├─ Progress slider fills (0→100%)
   ├─ After video finishes, "Tap to Start" appears
   ├─ Tap button → Main Menu loads
   └─ PlayerPrefs["HasDownloadedSharedAssets"] = 1
```

### Test 2: Skip Download (Offline)

```
1. In AttentionUI inspector, enable: "Reset First Time Flag On Start"
2. Disconnect internet or use offline mode
3. Play scene
4. Expected:
   ├─ No download UI appears
   ├─ Immediately proceeds to next scene
   └─ PlayerPrefs["HasDownloadedSharedAssets"] = 1 (skipped)
```

### Test 3: Subsequent Launch (Already Downloaded)

```
1. In AttentionUI inspector, disable: "Reset First Time Flag On Start"
2. Play scene (PlayerPrefs already has flag)
3. Expected:
   ├─ No download UI appears
   ├─ No video plays
   └─ Immediately proceeds to next scene
```

### Test 4: Reset for Testing

```csharp
// Call in console or debug UI:
FirstTimeAssetDownloader.ResetDownloadFlag();

// This resets: PlayerPrefs.DeleteKey("HasDownloadedSharedAssets")
// Next launch will download again
```

---

## Troubleshooting

### Issue: Download UI Doesn't Appear

**Causes & Solutions:**

1. **DownloadUIContainer not assigned**
   - Check: FirstTimeAssetDownloader > UI References > Download UI Container
   - Assign the correct Panel

2. **Asset Downloader not assigned to AttentionUI**
   - Check: AttentionUI > First-Time Asset Download Settings > Asset Downloader
   - Drag the same GameObject (with FirstTimeAssetDownloader component)

3. **Offline mode is active**
   - Check: Application.internetReachability
   - If NotReachable, system skips download automatically
   - Disable offline mode or ensure internet connection

4. **Already downloaded**
   - Check: PlayerPrefs.GetInt("HasDownloadedSharedAssets", 0)
   - If == 1, download was completed before
   - Enable "Reset First Time Flag On Start" in AttentionUI to retry

### Issue: Video Doesn't Play

**Causes & Solutions:**

1. **No video assigned**
   - Ensure ONE of these is set:
     - FirstTimeAssetDownloader > Video Settings > Download Background Video (VideoClip)
     - FirstTimeAssetDownloader > Video Settings > Video URL (string)

2. **VideoDisplay (RawImage) not assigned**
   - Check: FirstTimeAssetDownloader > UI References > Video Display
   - Must be a RawImage component, not Image

3. **Video fails to prepare**
   - Check console for: "[FirstTimeDownloader] Video failed to prepare"
   - Verify video format: MP4 or WebM with H.264 codec
   - If using URL, ensure URL is accessible and CORS enabled

4. **RenderTexture issues**
   - System auto-creates RenderTexture (1920x1080)
   - If seeing black screen, check GPU memory
   - Try different resolution in SetupRenderTexture()

### Issue: Progress Slider Doesn't Update

**Causes & Solutions:**

1. **Slider not assigned**
   - Check: FirstTimeAssetDownloader > UI References > Progress Slider
   - Drag the Slider component

2. **Slider is interactable**
   - FirstTimeAssetDownloader sets: progressSlider.interactable = false
   - This is correct - prevents user interaction during download

3. **Download size is 0**
   - This means assets are already cached
   - Slider fills immediately to 100%
   - This is normal behavior

### Issue: "Tap to Start" Button Doesn't Appear

**Causes & Solutions:**

1. **Button not assigned**
   - Check: FirstTimeAssetDownloader > UI References > Tap to Start Button
   - Drag the Button component

2. **Video finished before being referenced**
   - Ensure button is not destroyed
   - Check that videoHasFinishedOnce logic is working

3. **Download completed too quickly**
   - If asset download finishes before video, button appears after video
   - This is intentional - ensures minimum video duration

### Issue: Addressables Download Fails

**Causes & Solutions:**

1. **Wrong Addressable Key**
   - Check: FirstTimeAssetDownloader > Download Settings > Shared Assets Addressable Key
   - Must match exactly with Addressables group name
   - Default: "SharedAssets"

2. **Catalog not built**
   - Run: Window > Addressables > Build > New Build > Default Build Script
   - Upload RemoteGroupBuildPath to your CDN/server

3. **Catalog URL incorrect**
   - Check: Addressables > Manage Groups > Select SharedAssets
   - Verify LoadPath matches where you uploaded catalog
   - Format: `[UnityEngine.AddressableAssets.Addressables.RuntimePath]/[BuildTarget]`

4. **Network timeout**
   - Check: Available bandwidth, server response time
   - Increase timeout if needed in advanced Addressables settings

---

## Performance Considerations

### Memory Usage
- **RenderTexture**: ~8-10 MB (1920x1080, 24-bit depth)
- **Video Buffer**: Depends on video codec and resolution
- **UI**: Minimal (~1-2 MB)

### Bandwidth Optimization
- **Shared Assets Size**: Adjust based on your needs
  - Small: 50-100 MB (essential assets only)
  - Medium: 100-300 MB (common features)
  - Large: 300+ MB (most game content)

- **Video File Size**: Keep under 20 MB
  - 8-15 second duration
  - 1920x1080 resolution
  - H.264 codec at 5-8 Mbps bitrate

### Best Practices
1. **Prioritize shared assets**: Only include frequently-used assets
2. **Use asset bundles**: Split into smaller downloadable chunks if >200MB
3. **Compress video**: Use ffmpeg or similar for optimal compression
4. **CDN delivery**: Host on CDN for faster downloads (Firebase Storage, AWS CloudFront, etc.)
5. **Bandwidth throttling**: Test on 4G/LTE speeds (not just WiFi)

---

## Customization Examples

### Example 1: Custom Download Behavior

```csharp
public class MyDownloadUI : MonoBehaviour
{
    private FirstTimeAssetDownloader downloader;

    void Start()
    {
        downloader = GetComponent<FirstTimeAssetDownloader>();
        
        // Subscribe to events
        downloader.OnDownloadProgress += UpdateUI;
        downloader.OnDownloadFailed += HandleError;
    }

    void UpdateUI(float progress)
    {
        // Custom UI update
        Debug.Log($"Download: {progress:P1}");
    }

    void HandleError(string error)
    {
        // Custom error handling
        Debug.LogError($"Failed: {error}");
        // Maybe show retry dialog?
    }
}
```

### Example 2: Manual Download Triggering

```csharp
// Start download manually instead of on user input
FirstTimeAssetDownloader downloader = GetComponent<FirstTimeAssetDownloader>();

if (FirstTimeAssetDownloader.IsFirstTimeDownloadNeeded() && 
    FirstTimeAssetDownloader.IsOnline())
{
    downloader.OnDownloadCompleted += () => {
        LoadingScreenUI.LoadScene("MainMenuScene");
    };
    downloader.StartDownloadSequence();
}
```

### Example 3: Skip Download for Certain Players

```csharp
// Check subscription status before downloading
if (IsVIPSubscriber())
{
    // VIP players don't download, stream assets instead
    FirstTimeAssetDownloader.ResetDownloadFlag(); // Don't re-download
    LoadingScreenUI.LoadScene("MainMenuScene");
}
else
{
    // Regular players go through download
    downloader.StartDownloadSequence();
}
```

---

## FAQ

**Q: What if player closes app during download?**
- A: PlayerPrefs flag is only set after COMPLETE success
- On restart, download will resume/restart automatically
- Addressables handles re-downloading corrupted bundles

**Q: Can I change the minimum video duration?**
- A: Yes, in FirstTimeAssetDownloader Inspector > Control Settings > Minimum Video Duration

**Q: What if internet disconnects mid-download?**
- A: Download fails, event OnDownloadFailed is invoked
- User sees error (you can implement retry UI)
- Next restart will retry download

**Q: How do I test without re-downloading each time?**
- A: Use FirstTimeAssetDownloader.ResetDownloadFlag() in console
- Or enable "Reset First Time Flag On Start" in AttentionUI inspector

**Q: Can I use this for non-first-time scenarios?**
- A: Yes! You can call StartDownloadSequence() manually anytime
- System checks IsOnline() before starting
- Just manage your own PlayerPrefs flag for first-time detection

**Q: Is there a way to show download speeds/ETA?**
- A: Not built-in, but you can calculate:
  - Download speed: downloadedSize / timeElapsed
  - ETA: remainingSize / speed

---

## Integration Checklist

- [ ] Create UI hierarchy (VideoDisplay, ProgressSlider, ProgressText, StatusText, TapToStartButton)
- [ ] Add FirstTimeAssetDownloader component to AttentionUI GameObject
- [ ] Add VideoPlayer component to same GameObject
- [ ] Assign all UI references in FirstTimeAssetDownloader inspector
- [ ] Assign AssetDownloader reference in AttentionUI inspector
- [ ] Set "Shared Assets Addressable Key" to your group name
- [ ] Assign or set video (clip or URL)
- [ ] Enable "Enable First Time Asset Download" in AttentionUI
- [ ] Create "SharedAssets" group in Addressables
- [ ] Add shared assets to the group
- [ ] Build Addressables with "New Build > Default Build Script"
- [ ] Upload RemoteGroupBuildPath to CDN
- [ ] Test first-time download (online)
- [ ] Test offline skip
- [ ] Test subsequent launches (already downloaded)
- [ ] Verify video plays completely at least once
- [ ] Verify "Tap to Start" appears after video
- [ ] Verify progress slider updates during download

---

## Summary

This system provides a production-ready first-time asset download experience with:
- **Automatic detection** of first launch
- **Smart offline handling** (automatic skip)
- **Engaging video** during download
- **Clear progress feedback** with slider and percentage
- **Minimum video duration** enforcement (video plays completely)
- **Seamless integration** with existing Attention UI flow
- **Thorough error handling** and logging
- **Easy testing** with debug reset functions

All downloaded assets are cached locally, so subsequent launches skip the download entirely for optimal startup performance.
