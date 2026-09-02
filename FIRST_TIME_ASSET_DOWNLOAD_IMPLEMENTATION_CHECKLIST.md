# First-Time Asset Download - Implementation Checklist

## Component Files

### ✅ FirstTimeAssetDownloader.cs
**Location:** `Assets/ACC_Multiplayer/Scripts/UI/Menu/FirstTimeAssetDownloader.cs`

**What it does:**
- Manages complete download lifecycle
- Plays background video while downloading
- Tracks progress and updates UI
- Detects network connectivity
- Handles offline scenario
- Enforces minimum video duration
- Manages "Tap to Start" button state

**Key Methods:**
```csharp
// Check if first download needed
FirstTimeAssetDownloader.IsFirstTimeDownloadNeeded() → bool

// Check if device online
FirstTimeAssetDownloader.IsOnline() → bool

// Initialize (call before showing UI)
downloader.Initialize()

// Start download sequence
downloader.StartDownloadSequence()

// Reset for testing
FirstTimeAssetDownloader.ResetDownloadFlag()

// Get current progress
downloader.GetCurrentProgress() → float (0-1)

// Check if downloading
downloader.IsCurrentlyDownloading() → bool
```

**Events:**
```csharp
event System.Action OnDownloadStarted
event System.Action<float> OnDownloadProgress  // 0 to 1
event System.Action OnDownloadCompleted
event System.Action<string> OnDownloadFailed
event System.Action OnVideoFinished
```

### ✅ AttentionUI.cs (Updated)
**Location:** `Assets/ACC_Multiplayer/Scripts/UI/Menu/AttentionUI.cs`

**What changed:**
- Added FirstTimeAssetDownloader integration
- Detects first download need on Awake
- Coordinates with downloader
- Pauses input during download
- Transitions to next scene after download completes

**New fields:**
```csharp
[SerializeField] bool enableFirstTimeAssetDownload = true;
[SerializeField] FirstTimeAssetDownloader assetDownloader;
```

**New methods:**
```csharp
// Called when download completes
private void OnAssetDownloadCompleted()

// Transitions to next scene
private void ProceedToNextScene()
```

---

## Scene Setup Checklist

### UI Hierarchy Structure

```
Canvas
├── AttentionPanel (or your splash panel)
│   ├── Image (splash screen background)
│   ├── Text (welcome text)
│   └── DownloadUIContainer [NEW] ← Must be created
│       ├── RawImage
│       │   Name: VideoDisplay
│       │   Size: Full screen or desired area
│       │   Texture: None (VideoPlayer sets it)
│       ├── ProgressPanel
│       │   ├── Slider
│       │   │   Name: ProgressSlider
│       │   │   Value: 0
│       │   │   Min: 0, Max: 1
│       │   ├── Text (TextMeshProUGUI)
│       │   │   Name: ProgressText
│       │   │   Text: "0%"
│       │   │   Position: Below or above slider
│       │   └── Text (TextMeshProUGUI)
│       │       Name: StatusText
│       │       Text: "Initializing..."
│       │       Position: Below progress area
│       └── Button
│           Name: TapToStartButton
│           Text: "Tap to Start"
│           State: Inactive (Hidden by default)
│           Canvas Group: Can add for fade effects
```

**UI Properties:**

| Element | Type | Canvas Render Mode | Rect Size | Anchors |
|---------|------|-------------------|-----------|---------|
| DownloadUIContainer | Panel | Overlay/Screen Space | 1920x1080 | Full |
| VideoDisplay | RawImage | Overlay | Full panel | Full |
| ProgressSlider | Slider | Overlay | 400x50 | Center |
| ProgressText | Text | Overlay | 200x40 | Center-right |
| StatusText | Text | Overlay | 400x40 | Center |
| TapToStartButton | Button | Overlay | 300x80 | Bottom-center |

---

## GameObject Component Setup

### AttentionUI GameObject

**Components Required:**
```
✓ RectTransform
✓ Canvas (or CanvasScaler)
✓ AttentionUI (Script)
✓ FirstTimeAssetDownloader (Script) ← Add New
✓ VideoPlayer (Component) ← Add New
```

**Component Configuration:**

**AttentionUI Script:**
```
Serialized Fields:
├── Click Clip: [Your UI Click Sound]
├── Next Scene Name: "MainMenuScene"
├── Enable Tutorial: false (or true)
├── Tutorial Scene Name: "Tutorial"
├── Reset First Time Flag On Start: false (set true for testing)
├── PC Text Object: [Reference to PC text]
├── Mobile Text Object: [Reference to mobile text]
├── Enable First Time Asset Download: ✓ true
├── Asset Downloader: [THIS SAME GAMEOBJECT]
├── Fade Image: [Reference to splash image]
├── Image Delay Before Fade: 10
├── Image Fade Duration: 1
├── Fade Text: [Reference to text]
├── Text Delay Before Fade: 11
└── Text Fade Duration: 1
```

**FirstTimeAssetDownloader Script:**
```
Download Settings:
├── Shared Assets Addressable Key: "SharedAssets"

Video Settings:
├── Download Background Video: [Drag .mp4 file] OR
├── Video URL: "https://cdn.example.com/video.mp4"

UI References:
├── Video Display: [Drag RawImage "VideoDisplay"]
├── Progress Slider: [Drag Slider "ProgressSlider"]
├── Progress Text: [Drag Text "ProgressText"]
├── Status Text: [Drag Text "StatusText"]
├── Tap to Start Button: [Drag Button "TapToStartButton"]
├── Download UI Container: [Drag Panel "DownloadUIContainer"]

Control Settings:
├── Minimum Video Duration: 8 (seconds)
└── Tap to Start Delay: 0.5 (seconds)
```

**VideoPlayer Component:**
```
Properties:
├── Source: Video Clip (will be set by FirstTimeAssetDownloader)
├── Playback Speed: 1.0
├── Play On Awake: false (disabled)
├── Render Mode: Render Texture (will be created)
├── Audio Output Mode: Direct
├── Skip On Drop: true
└── Loop: Off
```

---

## Addressables Setup

### Create SharedAssets Group

**Steps:**
1. Open: **Window** → **Addressables** → **Groups**
2. Click: **Create** → **Group** → **Packed Assets**
3. Name: `SharedAssets`
4. Select this group, then configure:

**Group Settings:**
```
Build Settings:
├── Build Path: ServerData/[BuildTarget]
├── Load Path: [UnityEngine.AddressableAssets.Addressables.RuntimePath]/[BuildTarget]

Content Packing:
├── Content Update Frequency: Once When New Asset Provider Created
├── Compress Assets: Enabled (optional)
└── Include InBuild: false (important for downloads)
```

**Add Assets to Group:**
1. Select asset in Project folder
2. In Inspector → Addressables section
3. Check: "Addressable"
4. Group: `SharedAssets`
5. Address: Unique name (e.g., "SharedAssets/UI/PauseMenuPrefab")

**Build Catalog:**
1. **Window** → **Addressables** → **Build** → **New Build** → **Default Build Script**
2. This generates in: `Assets/AddressableAssetsData/[Platform]`
3. Contents:
   - `catalog.json` (index)
   - `catalog.hash`
   - Asset bundle files (*.bundle)

**Important:** Upload entire **`ServerData`** folder to your CDN!

---

## Video Preparation

### Video File Requirements

**Format & Codec:**
```
Container: MP4
Video Codec: H.264 (AVC)
Audio Codec: AAC
Resolution: 1920x1080 (or lower if needed)
Frame Rate: 30 fps
Bitrate: 5-8 Mbps
Duration: 8-15 seconds
File Size: Under 20 MB
```

**Using FFmpeg (Command Line):**
```bash
# Compress to optimal quality for download video
ffmpeg -i input.mp4 -c:v libx264 -preset medium -crf 23 \
  -c:a aac -b:a 128k -vf scale=1920:1080 \
  -r 30 output.mp4

# For even smaller file:
ffmpeg -i input.mp4 -c:v libx264 -preset slow -crf 28 \
  -c:a aac -b:a 96k -vf scale=1280:720 \
  output_small.mp4
```

**Where to Get Videos:**
- Create loading animation (recommended)
- Use game trailer
- Use studio/brand intro
- Use gameplay highlight reel
- Commission from designer

**Import into Unity:**
1. Drag .mp4 into `Assets/` folder
2. Select in Project
3. Inspector → **Import Settings** → Click **Apply**
4. Video Codec: **H264** (if available)

---

## Code Integration Points

### How AttentionUI Connects to Downloader

```
AttentionUI.Awake()
    │
    ├─→ Check: enableTutorial, resetFirstTimeFlagOnStart
    ├─→ Initialize scene loading determination
    │
    ├─→ Check: enableFirstTimeAssetDownload
    │   If true:
    │   └─→ if (FirstTimeAssetDownloader.IsFirstTimeDownloadNeeded())
    │       └─→ assetDownloader.Initialize()
    │           ├─→ Setup VideoPlayer
    │           ├─→ Setup RenderTexture
    │           ├─→ Configure UI
    │           └─→ Hide UI (wait for input)
    │
    └─→ Start image/text fade coroutines

AttentionUI.Update()
    │
    ├─→ Check: isReadyForInput
    │
    ├─→ Check: User taps/presses key
    │
    ├─→ if (enableFirstTimeAssetDownload && 
    │       FirstTimeAssetDownloadNeeded())
    │   │
    │   └─→ assetDownloader.OnDownloadCompleted += callback
    │       assetDownloader.StartDownloadSequence()
    │       │
    │       └─→ FirstTimeAssetDownloader.StartDownloadSequence()
    │           ├─→ Check: IsOnline()
    │           │   ├─→ Yes: Download+Video sequence
    │           │   └─→ No: Skip immediately
    │           │
    │           ├─→ Show DownloadUIContainer
    │           ├─→ PlayBackgroundVideoCoroutine()
    │           ├─→ DownloadAssetsCoroutine()
    │           │   ├─→ Get download size
    │           │   ├─→ Download dependencies (DownloadDependenciesAsync)
    │           │   ├─→ Update progressSlider.value each frame
    │           │   ├─→ Check completion
    │           │   └─→ Mark PlayerPrefs["HasDownloadedSharedAssets"] = 1
    │           │
    │           ├─→ Wait for video to finish (at least once)
    │           ├─→ Show "Tap to Start" button
    │           ├─→ Wait for user tap or download completion
    │           │
    │           └─→ OnDownloadCompleted()
    │               └─→ AttentionUI.OnAssetDownloadCompleted()
    │                   └─→ AttentionUI.ProceedToNextScene()
    │                       ├─→ Destroy(AttentionUI)
    │                       ├─→ Play click sound
    │                       └─→ LoadingScreenUI.LoadScene(nextScene)
    │
    └─→ else (no download needed)
        └─→ AttentionUI.ProceedToNextScene()
            ├─→ Destroy(AttentionUI)
            ├─→ Play click sound
            └─→ LoadingScreenUI.LoadScene(nextScene)
```

---

## Data Flow Diagram

```
┌─────────────────────────────────────────────────────────┐
│              Game Startup                               │
└─────────────────┬───────────────────────────────────────┘
                  │
        ┌─────────▼──────────┐
        │  Load AttentionUI  │
        │  Scene             │
        └─────────┬──────────┘
                  │
        ┌─────────▼──────────────────────┐
        │ FirstTimeAssetDownloader        │
        │ .IsFirstTimeDownloadNeeded()    │ ← Checks PlayerPrefs
        └──┬─────────────────────────┬───┘
      true │                         │ false
          │                         │
    ┌─────▼─────────┐          ┌────▼──────────┐
    │ Init video    │          │ Show AttUI    │
    │ setup         │          │ normally      │
    └─────┬─────────┘          └────┬──────────┘
          │                         │
    ┌─────▼─────────────────────┐   │
    │ Wait for user tap         │   │
    │ (fade animation)          │   │
    └──┬──────────────────────┬─┘   │
       │ User taps            │     │
       │                      │     │
    ┌──▼─────────────────────┐│     │
    │ IsOnline()?            ││     │
    └──┬──────────────────┬──┘│     │
    yes│                  │no ││     │
       │                  │   ││     │
    ┌──▼─────────────────┐│┌──▼─────┐
    │ Show Download UI   │││ Skip   │
    │ Play video         │││ (mark  │
    │ Start download     │││ done)  │
    └──┬────────────────┐││└─┬──────┘
       │                │││  │
    ┌──▼────┐       ┌───▼▼──▼────┐
    │ Video │       │ Mark       │
    │ plays │       │ PlayerPrefs│
    │ 1x    │       │["Download..│
    └──┬────┘       │..."] = 1   │
       │            └────┬───────┘
    ┌──▼─────────────────┐│
    │ Download done?     ││
    └──┬──────────────┬──┘│
    yes│              │no ││
       │              │   ││
    ┌──▼──────┐   ┌───▼──▼────────┐
    │ Hide UI │   │ Show "Tap to  │
    │ Proceed │   │ Start" button │
    │ to      │   └───┬──────────┬─┘
    │ main    │   user│          │download
    │ menu    │  taps │  finishes│
    └─────────┘       │          │
                 ┌────▼──────────▼──┐
                 │ Mark PlayerPrefs  │
                 │ Hide UI           │
                 │ Proceed to scene  │
                 └───────────────────┘
```

---

## Testing Scenarios

### Scenario 1: First Launch + Online

**Setup:**
```
1. Enable "Reset First Time Flag On Start" in AttentionUI Inspector
2. Ensure internet connection
3. Run game
```

**Expected Flow:**
```
Splash image fades in
↓
Download UI appears
↓
Video plays (background)
↓
Progress slider fills (0% → 100%)
↓
Video finishes (after minimum duration)
↓
"Tap to Start" button appears
↓
User taps
↓
Main Menu loads
✓ PlayerPrefs["HasDownloadedSharedAssets"] = 1 saved
```

**Verify in Console:**
```
[FirstTimeDownloader] Starting download sequence
[FirstTimeDownloader] Starting video playback
[FirstTimeDownloader] Starting asset download: SharedAssets
[FirstTimeDownloader] ✅ Download succeeded
[FirstTimeDownloader] Background video finished
```

### Scenario 2: First Launch + Offline

**Setup:**
```
1. Enable "Reset First Time Flag On Start" in AttentionUI Inspector
2. Disconnect internet (Airplane mode)
3. Run game
```

**Expected Flow:**
```
Splash image fades in
↓
Download check → Offline detected
↓
Skip download, proceed directly
↓
Main Menu loads
✓ PlayerPrefs["HasDownloadedSharedAssets"] = 1 saved (marked as done)
```

**Verify in Console:**
```
[FirstTimeDownloader] Device is offline - skipping download
[FirstTimeDownloader] Download marked complete in PlayerPrefs
```

### Scenario 3: Subsequent Launch

**Setup:**
```
1. Disable "Reset First Time Flag On Start"
2. PlayerPrefs already has "HasDownloadedSharedAssets" = 1
3. Run game
```

**Expected Flow:**
```
Splash image fades in
↓
Check: IsFirstTimeDownloadNeeded() → false
↓
No download UI appears
↓
Main Menu loads immediately
```

**Verify in Console:**
```
[FirstTimeDownloader] Assets already downloaded
(No download messages)
```

### Scenario 4: Download Slow (Video Finishes First)

**Setup:**
```
1. Simulate slow connection (2G)
2. Video is 8 seconds
3. Download takes 15 seconds
```

**Expected Flow:**
```
Video plays and finishes
↓
Download still ongoing (in background)
↓
"Tap to Start" button appears
↓
Download continues to completion
↓
User can tap button to proceed OR wait for auto-completion
```

### Scenario 5: Download Fast (Completes Before Video)

**Setup:**
```
1. Fast connection (LTE/WiFi)
2. Download completes in 3 seconds
3. Video is 8 seconds (minimum)
```

**Expected Flow:**
```
Download completes (0% → 100%)
↓
Video still playing (enforced minimum)
↓
After video finishes, UI hides automatically
↓
Main Menu loads
```

---

## Debug Console Commands

**Check First-Time Status:**
```csharp
// In any script context:
Debug.Log(PlayerPrefs.GetInt("HasDownloadedSharedAssets", 0)); // 0 = needed, 1 = done
```

**Reset for Testing:**
```csharp
// In console or debug code:
FirstTimeAssetDownloader.ResetDownloadFlag();
// Resets: PlayerPrefs.DeleteKey("HasDownloadedSharedAssets");
```

**Check Online Status:**
```csharp
Debug.Log(FirstTimeAssetDownloader.IsOnline()); // true/false
Debug.Log(Application.internetReachability); // Reachable, ReachableViaLocalAreaNetwork, ReachableViaCarrierDataNetwork, NotReachable
```

**Check Download Progress (from any script):**
```csharp
FirstTimeAssetDownloader downloader = GetComponent<FirstTimeAssetDownloader>();
Debug.Log(downloader.GetCurrentProgress()); // 0 to 1
Debug.Log(downloader.IsCurrentlyDownloading()); // true/false
```

---

## Deployment Checklist

Before building for production:

- [ ] **Video File**
  - [ ] Optimized MP4 (under 20 MB)
  - [ ] Duration 8-15 seconds
  - [ ] H.264 codec
  - [ ] 1920x1080 or lower
  - [ ] Imported into project

- [ ] **Addressables**
  - [ ] "SharedAssets" group created
  - [ ] All shared assets added
  - [ ] Catalog built locally
  - [ ] ServerData folder ready to upload

- [ ] **Scene Setup**
  - [ ] VideoDisplay RawImage created
  - [ ] ProgressSlider created
  - [ ] ProgressText TextMeshProUGUI
  - [ ] StatusText TextMeshProUGUI
  - [ ] TapToStartButton Button
  - [ ] DownloadUIContainer Panel

- [ ] **Components**
  - [ ] FirstTimeAssetDownloader added
  - [ ] VideoPlayer component added
  - [ ] All UI references assigned
  - [ ] Shared Assets Key set correctly

- [ ] **Testing**
  - [ ] First launch + Online tested
  - [ ] First launch + Offline tested
  - [ ] Subsequent launch tested
  - [ ] Reset checkbox verified

- [ ] **CDN Deployment**
  - [ ] Upload ServerData folder to CDN
  - [ ] Update Addressables load path to CDN URL
  - [ ] Test download from production CDN
  - [ ] Verify bandwidth throttling works

- [ ] **Production Settings**
  - [ ] Disable "Reset First Time Flag On Start"
  - [ ] Enable "Enable First Time Asset Download"
  - [ ] Set proper scene name for next scene

---

## File Summary

### Created Files
1. **FirstTimeAssetDownloader.cs** - Main downloader component
2. **FIRST_TIME_ASSET_DOWNLOAD_SETUP.md** - Detailed setup guide
3. **FIRST_TIME_ASSET_DOWNLOAD_QUICK_START.md** - 5-minute quick start

### Modified Files
1. **AttentionUI.cs** - Integrated downloader

### Configuration Files
- None (all in scene/inspector)

### External Dependencies
- **Addressables** (already in project)
- **VideoPlayer** (Unity built-in)
- **UI** (Canvas, Image, Button, etc.)

---

## Validation Checklist

After implementation, verify:

- [ ] Game starts and doesn't crash
- [ ] First launch shows download UI
- [ ] Video plays in background
- [ ] Progress slider updates
- [ ] Network offline skips download
- [ ] "Tap to Start" appears after video
- [ ] Main menu loads after tap
- [ ] PlayerPrefs sets download flag
- [ ] Second launch skips download
- [ ] Console shows no errors
- [ ] Download completes successfully
- [ ] Assets are cached for next session

---

## Support Notes

**If you encounter issues:**

1. **Check Console** for error messages (look for [FirstTimeDownloader] prefix)
2. **Verify Connections** in Inspector (all UI references assigned)
3. **Test Reset** using FirstTimeAssetDownloader.ResetDownloadFlag()
4. **Check Addressables** group exists and is built
5. **Verify Video** plays in other contexts (confirm file integrity)
6. **Test Offline** by enabling airplane mode
7. **Check Addressables Log** in Window > Addressables > Hosting Services

