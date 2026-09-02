# Track Download UI with Progress Bar - Setup Guide

## ✅ Code Files Created/Modified:

### 1. **TrackDownloadManager.cs** (NEW)
- Location: `Assets/Scripts/TrackDownloadManager.cs`
- Singleton manager for downloading tracks from Firebase
- Tracks download progress and shows updates

### 2. **TrackPreset.cs** (MODIFIED)
- Location: `Assets/ACC_Multiplayer/Scripts/Balance/TrackPreset.cs`
- Added fields:
  - `IsDownloadable` - Mark track as downloadable
  - `AddressableKey` - Addressable asset key (e.g., "Track1Scene")

### 3. **SelectTrackUI.cs** (MODIFIED)
- Location: `Assets/ACC_Multiplayer/Scripts/UI/Menu/SelectTrackMenu/SelectTrackUI.cs`
- Added download UI integration
- Shows progress bar during download
- Prevents playing undownloaded tracks

---

## 🎨 Unity Editor Setup (IMPORTANT!)

### Step 1: Configure Track Selection Scene UI

Open your **Track Selection Scene** in Unity Editor.

Find the **SelectTrackUI** object (should be in Canvas hierarchy).

#### Add these UI elements:

1. **DownloadPanel** (GameObject/Panel):
   ```
   - Position: Below track info
   - Contains all download-related UI
   ```

2. **DownloadButton** (UI Button):
   ```
   - Text: "Download Track"
   - Parent: DownloadPanel
   - OnClick: Will be auto-connected by code
   ```

3. **DownloadProgressBar** (UI Slider):
   ```
   - Min Value: 0
   - Max Value: 1
   - Fill: Green/Blue color
   - Parent: DownloadPanel
   - Initially Hidden
   ```

4. **DownloadStatusText** (TextMeshPro):
   ```
   - Text: "Download Required"
   - Font Size: 24
   - Alignment: Center
   - Parent: DownloadPanel
   ```

5. **DownloadSizeText** (TextMeshPro):
   ```
   - Text: "177.6 MB"
   - Font Size: 18
   - Color: Gray
   - Parent: DownloadPanel
   ```

#### Assign References in Inspector:

Select **SelectTrackUI** GameObject → Inspector:

**Download UI Section:**
- **Download Panel**: Drag the panel
- **Download Button**: Drag the button
- **Download Progress Bar**: Drag the slider
- **Download Status Text**: Drag the TMP text
- **Download Size Text**: Drag the TMP text

---

### Step 2: Configure Downloadable Tracks

For each **downloadable track**:

1. Open Track Asset:
   - Location: `Assets/Game Settings/Tracks/` (or similar)
   - Example: `Desert Track.asset`

2. In Inspector:
   ```
   Downloadable Track Settings:
   ✅ Is Downloadable: TRUE
   Addressable Key: "Track1Scene"  ← Must match Addressables group
   ```

3. Built-in tracks (already in app):
   ```
   ✅ Is Downloadable: FALSE
   Addressable Key: (leave empty)
   ```

---

### Step 3: Configure Addressables for Tracks

1. **Open Addressables Groups**:
   ```
   Window → Asset Management → Addressables → Groups
   ```

2. **Mark Track Scenes as Addressable**:
   ```
   - Find: Assets/Scenes/DesertTrack.unity (example)
   - Check: ✅ Addressable
   - Group: RemoteTracks
   - Address: "Track1Scene" ← MUST MATCH TrackPreset.AddressableKey
   ```

3. **Verify RemoteTracks Group Settings**:
   ```
   - Build Path: RemoteBuildPath
   - Load Path: https://firebasestorage.googleapis.com/v0/b/icr---multiplayer-car-racing.firebasestorage.app/o/AddressableAssets%2FAndroid?alt=media
   ```

---

## 🎮 How It Works (User Flow)

### User Experience:

1. **Select Downloadable Track**:
   - User navigates to track → sees "Download Required" + size
   - Download button visible

2. **Click Download Button**:
   - Button hides
   - Progress bar appears
   - Status shows "Downloading... 47%"
   - Progress updates smoothly

3. **Download Complete**:
   - Progress bar hides
   - Status shows "✓ Downloaded"
   - Play button now works

4. **Built-in Tracks**:
   - No download UI shown
   - Can play immediately

---

## 🔧 Testing Instructions

### In Unity Editor:

1. **Test Built-in Track**:
   ```
   - Select non-downloadable track
   - Download UI should be hidden
   - Play button works immediately
   ```

2. **Test Downloadable Track** (requires Firebase URL configured):
   ```
   - Select downloadable track
   - Should show "Download Required" + size
   - Click download button
   - Progress bar should fill 0→100%
   - On complete: "✓ Downloaded" shows
   ```

3. **Test Already Downloaded**:
   ```
   - Play again (restart scene)
   - Select same downloadable track
   - Should show "✓ Downloaded" immediately (cached)
   - No download needed
   ```

### On Android Device:

1. Build APK with Addressables configured
2. Install on device
3. Connect to WiFi
4. Select downloadable track → downloads from Firebase
5. Second run → loads from cache (instant)

---

## 📝 UI Customization

### Progress Bar Styling:

```
DownloadProgressBar:
- Background Color: Dark gray (#333333)
- Fill Color: Green (#00FF00) or Blue (#0080FF)
- Height: 30-40px
- Rounded corners (optional)
```

### Download Panel Layout Example:

```
┌─────────────────────────────┐
│   [TRACK INFO]              │
│                             │
│   Download Required         │ ← DownloadStatusText
│   177.6 MB                  │ ← DownloadSizeText
│                             │
│   [Download Track Button]   │ ← DownloadButton
│   OR                        │
│   ▓▓▓▓▓▓░░░░░░░ 47%        │ ← DownloadProgressBar
│   Downloading...            │
│   OR                        │
│   ✓ Downloaded              │ ← Success state
└─────────────────────────────┘
```

---

## ⚠️ Important Notes

### Firebase URL Configuration:

**Current Firebase URL** (already set):
```
https://firebasestorage.googleapis.com/v0/b/icr---multiplayer-car-racing.firebasestorage.app/o/AddressableAssets%2FAndroid?alt=media
```

### Addressable Keys Must Match:

```
TrackPreset.asset:
  AddressableKey: "Track1Scene"

Addressables Groups:
  Track1Scene.unity
    Address: "Track1Scene"  ← MUST BE SAME
```

### Download Size Calculation:

- Automatically calculated by Addressables
- Shows actual download size (not cached size)
- 177.6 MB example from your bundle

---

## 🐛 Troubleshooting

### Issue: Download UI not showing
**Fix**: Check `IsDownloadable = true` in TrackPreset

### Issue: "Download failed" error
**Fix**: 
1. Check Firebase URL is correct
2. Check internet connection
3. Verify files uploaded to Firebase Storage

### Issue: Progress bar stuck at 0%
**Fix**:
1. Check Addressable key matches exactly
2. Rebuild Addressables (Build → New Build)
3. Re-upload to Firebase

### Issue: Play button not working
**Fix**: Download must complete first, check `isTrackDownloaded` flag

---

## ✅ Setup Checklist

- [ ] TrackDownloadManager.cs created
- [ ] UI elements created (panel, button, progress bar, texts)
- [ ] References assigned in SelectTrackUI Inspector
- [ ] TrackPreset assets configured (IsDownloadable + AddressableKey)
- [ ] Addressables groups configured with matching keys
- [ ] Firebase URL set in RemoteTracks group
- [ ] Addressables rebuilt after changes
- [ ] Files uploaded to Firebase Storage
- [ ] Tested in Unity Editor
- [ ] Tested on Android device

---

**Status**: ✅ Ready to test once UI elements are created in scene!
