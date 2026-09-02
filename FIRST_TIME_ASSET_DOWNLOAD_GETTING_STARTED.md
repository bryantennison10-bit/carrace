# First-Time Asset Download - Getting Started Guide

## 📚 Documentation Roadmap

There are 4 documentation files + 2 code files. Here's how to use them:

### Step 1: Understand What You Have (5 minutes)
**Read:** `FIRST_TIME_ASSET_DOWNLOAD_SUMMARY.md`
- Overview of entire system
- What was implemented
- Key features
- Why you need this

### Step 2: Quick Setup (5 minutes)  
**Read:** `FIRST_TIME_ASSET_DOWNLOAD_QUICK_START.md`
- 4-step implementation
- Common issues quick reference
- Copy-paste setup values

### Step 3: Detailed Implementation (30 minutes)
**Read:** `FIRST_TIME_ASSET_DOWNLOAD_SETUP.md`
- Complete UI hierarchy guide
- Component configuration
- Addressables setup
- Video preparation (with FFmpeg commands)
- Workflow explanations
- Performance tips

### Step 4: Reference During Implementation
**Read:** `FIRST_TIME_ASSET_DOWNLOAD_IMPLEMENTATION_CHECKLIST.md`
- Use as checklist
- Component details
- Configuration tables
- Testing scenarios
- Debug commands
- Deployment checklist

---

## 🎬 Quick Start - Right Now (5 Minutes)

If you want to get started immediately:

### Step 1: Create UI Container (2 minutes)

In your **AttentionScene**, create this hierarchy:

```
Canvas (already exists)
└── Create Panel: DownloadUIContainer
    ├── Create RawImage: VideoDisplay
    ├── Create Panel: ProgressPanel
    │   ├── Create Slider: ProgressSlider
    │   ├── Create Text (TextMeshProUGUI): ProgressText → text "0%"
    │   └── Create Text (TextMeshProUGUI): StatusText → text "Initializing..."
    └── Create Button: TapToStartButton → text "Tap to Start"
```

Make sure **DownloadUIContainer is HIDDEN** (deactivate it).

### Step 2: Add Components (1 minute)

Select **AttentionUI GameObject** in scene:

1. Click **Add Component**
2. Search: `FirstTimeAssetDownloader` → Add it
3. Click **Add Component** again
4. Search: `VideoPlayer` → Add it

### Step 3: Assign References (1 minute)

In Inspector for FirstTimeAssetDownloader:

```
Download Settings
└── Shared Assets Addressable Key: "SharedAssets"

Video Settings
└── Download Background Video: [Drag your .mp4 video file here]

UI References
├── Video Display: [Drag RawImage "VideoDisplay"]
├── Progress Slider: [Drag Slider "ProgressSlider"]
├── Progress Text: [Drag Text "ProgressText"]
├── Status Text: [Drag Text "StatusText"]
├── Tap to Start Button: [Drag Button "TapToStartButton"]
└── Download UI Container: [Drag Panel "DownloadUIContainer"]
```

In Inspector for AttentionUI:

```
First-Time Asset Download Settings
├── Enable First Time Asset Download: ✓ (checkbox ON)
└── Asset Downloader: [Drag the AttentionUI GameObject itself]
```

### Step 4: Setup Addressables (1 minute)

1. Open: **Window** → **Addressables** → **Groups**
2. Click: **Create** → **Group** → **Packed Assets**
3. Name it: `SharedAssets`
4. Right-click group → **Build** → **New Build** → **Default Build Script**

**That's it!** You're done.

---

## 🧪 Test It Right Now

### Option 1: Test First Download (First Time Online)

```
1. In AttentionUI Inspector → Check: "Reset First Time Flag On Start"
2. Ensure WiFi/internet is connected
3. Click Play in Unity
4. Expected:
   ✓ Video plays
   ✓ Progress slider fills
   ✓ "Tap to Start" button appears
   ✓ Click button → Main Menu loads
5. After testing, UNCHECK "Reset First Time Flag On Start"
```

### Option 2: Test Skip (First Time Offline)

```
1. In AttentionUI Inspector → Check: "Reset First Time Flag On Start"
2. Enable Airplane Mode or disconnect internet
3. Click Play in Unity
4. Expected:
   ✓ No download UI appears
   ✓ Goes straight to splash/main menu
5. After testing, UNCHECK "Reset First Time Flag On Start"
```

### Option 3: Test Subsequent Launch

```
1. In AttentionUI Inspector → UNCHECK "Reset First Time Flag On Start"
2. Click Play in Unity
3. Expected:
   ✓ No download UI appears
   ✓ Goes straight to splash/main menu
```

---

## 🎮 Next Steps After Basic Setup

### For Development
1. Prepare your video file (see SETUP.md for specs)
2. Create "SharedAssets" Addressables group (if not done)
3. Add your shared game assets to this group
4. Build Addressables catalog locally
5. Test download on device with real internet

### For Production  
1. Upload **ServerData** folder to your CDN (Firebase, AWS, etc.)
2. Update Addressables LoadPath to CDN URL
3. Test on production CDN
4. Disable "Reset First Time Flag On Start" 
5. Build and deploy

---

## ❓ Common Questions

### Q: Where do I get a video?
**A:** You have options:
- Create loading animation (recommended)
- Use game trailer
- Use studio intro
- Use gameplay clip
- Commission from designer
- See SETUP.md for video specs and FFmpeg compression commands

### Q: What if I don't have a video?
**A:** The system requires a video. You can:
- Create simple animated GIF converted to MP4
- Use Blender to create animation
- Use any existing video and compress it
- See FFmpeg commands in SETUP.md

### Q: How big can shared assets be?
**A:** Recommended 50-300 MB:
- Small: 50-100 MB (UI, effects, etc.)
- Medium: 100-300 MB (more assets)
- Larger: Split into multiple groups
- See SETUP.md Performance section

### Q: What if download fails?
**A:** System handles it:
- Auto-retries via Addressables
- Invokes OnDownloadFailed event
- You can implement retry UI
- Next app restart will retry

### Q: Can I test without re-downloading?
**A:** Yes:
- Use reset checkbox in AttentionUI Inspector
- OR call in console: `FirstTimeAssetDownloader.ResetDownloadFlag()`
- Then next launch will download again

### Q: How do I know it worked?
**A:** Check:
- Console logs (look for [FirstTimeDownloader])
- PlayerPrefs: `FirstTimeAssetDownloader.IsFirstTimeDownloadNeeded()` returns false
- Downloaded assets appear in Addressables cache

---

## 🐛 Troubleshooting Quick Reference

| Problem | Solution |
|---------|----------|
| UI doesn't show | Check DownloadUIContainer assigned in Inspector |
| Video doesn't play | Check video file is assigned, RawImage is assigned |
| Slider doesn't fill | Check ProgressSlider assigned, ensure download > 0 bytes |
| "Tap to Start" missing | Check TapToStartButton assigned |
| Always skips download | Check if offline (enable internet), or already downloaded (reset flag) |
| Download fails | Check Addressables group exists, catalog is built, has assets |

---

## 📱 Deploy to Device

### Before Building
- [ ] Video optimized (under 20 MB)
- [ ] Addressables built locally  
- [ ] ServerData folder ready
- [ ] Test on WiFi first
- [ ] Test on cellular data
- [ ] Test offline mode

### After Building
- [ ] Upload ServerData to CDN
- [ ] Update Addressables load path  
- [ ] Test download from CDN
- [ ] Monitor download speeds
- [ ] Check player feedback

---

## 📞 Need Help?

### Immediate Help
1. Read: `FIRST_TIME_ASSET_DOWNLOAD_SETUP.md` Troubleshooting section
2. Check: `FIRST_TIME_ASSET_DOWNLOAD_IMPLEMENTATION_CHECKLIST.md` for details
3. Review: Console logs with [FirstTimeDownloader] prefix

### Testing Issues
1. Enable "Reset First Time Flag On Start" checkbox
2. Check internet connection status
3. Verify video file exists and is accessible
4. Build Addressables catalog and verify ServerData folder created

### Performance Issues
1. Compress video more (see SETUP.md FFmpeg commands)
2. Reduce asset size (split into smaller groups)
3. Use CDN closer to users
4. Test on actual network speeds (not just WiFi)

---

## ✅ Implementation Checklist

Quick checklist to complete setup:

- [ ] Read SUMMARY.md (understand what this is)
- [ ] Read QUICK_START.md (see 5-minute overview)
- [ ] Create UI hierarchy (VideoDisplay, ProgressSlider, etc.)
- [ ] Add FirstTimeAssetDownloader component
- [ ] Add VideoPlayer component  
- [ ] Assign all UI references
- [ ] Prepare video file (MP4 recommended)
- [ ] Create "SharedAssets" Addressables group
- [ ] Add shared assets to group
- [ ] Build Addressables catalog
- [ ] Test first launch + online (enable reset checkbox)
- [ ] Test first launch + offline
- [ ] Test subsequent launch (disable reset checkbox)
- [ ] Prepare ServerData for CDN upload
- [ ] Read SETUP.md for detailed information

---

## 🚀 You're Ready!

**Start here:** Read `FIRST_TIME_ASSET_DOWNLOAD_QUICK_START.md` (3 pages, 5 minutes)

Then proceed to detailed setup in `FIRST_TIME_ASSET_DOWNLOAD_SETUP.md` as needed.

---

## 📊 File Guide

| File | Purpose | Time | When to Read |
|------|---------|------|--------------|
| SUMMARY.md | Overview of system | 5 min | First (understand what you have) |
| QUICK_START.md | 5-minute setup | 5 min | Second (get running fast) |
| SETUP.md | Detailed reference | 30 min | Third (detailed config) |
| CHECKLIST.md | Reference during setup | 20 min | During implementation |

**Code Files:**
- `FirstTimeAssetDownloader.cs` - Main component (500+ lines)
- `AttentionUI.cs` - Updated splash screen (already integrated)

---

**Status:** Ready to implement
**Difficulty:** Easy (5 minutes to basic setup)
**Estimated Time:** 30 minutes for complete setup
**Support:** All documentation included

🎉 **Happy implementing!**
