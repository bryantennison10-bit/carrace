# Video Tutorial Setup Guide

This guide will help you set up the video tutorial button on your career page that plays a fullscreen video and returns to the main menu after finishing or skipping.

## Quick Setup (हिंदी में)

1. **नया Canvas बनाएं** - "VideoTutorialCanvas" नाम से एक अलग Canvas बनाएं
2. **Canvas को Disable करें** - Inspector में इस Canvas को uncheck/disable कर दें
3. **Video UI बनाएं** - RawImage, Skip Button आदि इस Canvas के अंदर बनाएं
4. **VideoTutorialManager Script** - Canvas में add करें और सभी references assign करें
5. **Career Page Button** - अपने existing button में VideoTutorialButton script add करें
6. **Done!** - Button click करने पर Canvas automatic enable/disable होगा

## Scripts Created

1. **VideoTutorialManager.cs** - Main script that handles video playback
2. **VideoTutorialButton.cs** - Helper script to attach to your button

## Setup Instructions

### Step 1: Prepare Your Video

1. Import or prepare your tutorial video file in Unity
   - Supported formats: .mp4, .mov, .webm, .avi
   - Place it in your `Assets/Resources` folder or any folder you prefer
   - Alternatively, you can use a video URL

### Step 2: Create Video Tutorial UI

1. **In your scene hierarchy**, create a **SEPARATE Canvas** for the video tutorial:
   ```
   VideoTutorialCanvas (New Canvas - IMPORTANT: Disable this GameObject initially!)
   └── VideoTutorialPanel (Panel)
       ├── VideoDisplay (RawImage) - This will show the video
       ├── Controls (Panel - Optional)
       │   ├── SkipButton (Button)
       │   ├── PlayPauseButton (Button - Optional)
       │   ├── ProgressBar (Slider - Optional)
       │   └── TimeText (TextMeshProUGUI - Optional)
       └── VideoTutorialManager (Empty GameObject with script)
   ```
   
   **IMPORTANT:** 
   - Create a **NEW Canvas** specifically for video tutorial (don't use your main canvas)
   - **Uncheck/Disable** the VideoTutorialCanvas GameObject in the Inspector
   - This canvas will automatically enable when button is clicked and disable when video ends
   - यह Canvas तब तक disable रहेगा जब तक आप Video Tutorial button पर click नहीं करते

2. **Configure VideoTutorialCanvas**:
   - Render Mode: Screen Space - Overlay
   - Sort Order: 100 (to appear above all other UI)
   - **UNCHECK the GameObject** to disable it initially
   
3. **Configure VideoDisplay (RawImage)**:
   - Set it to stretch to fill the entire screen
   - Anchor: Stretch-Stretch
   - Left, Top, Right, Bottom: 0
   - Color: White

4. **Configure SkipButton**:
   - Position it in top-right corner (or wherever you prefer)
   - Add text: "Skip" or "Close" or "बंद करें"

### Step 3: Add VideoTutorialManager Component

1. Select the VideoTutorialManager GameObject
2. In Inspector, add the **VideoTutorialManager** component
3. Configure the settings:

   **Video Settings:**
   - **Tutorial Video Clip**: Drag your video file here (if using VideoClip)
   - **Video URL**: Or enter a URL to stream video (alternative to VideoClip)

   **UI References:**
   - **Video Canvas**: Drag the VideoTutorialCanvas here (यह automatically on/off होगा)
   - **Video Player**: Will be auto-created, or drag an existing VideoPlayer component
   - **Video Display**: Drag the RawImage you created
   - **Video Panel**: Drag the VideoTutorialPanel GameObject
   - **Skip Button**: Drag your Skip button
   - **Play Pause Button**: (Optional) Drag if you created one
   - **Close Button**: (Optional) Alternative to skip button
   - **Progress Slider**: (Optional) Drag if you created one
   - **Time Text**: (Optional) Drag if you want to show time

   **Control Settings:**
   - **Show Controls**: Check if you want play/pause and progress controls
   - **Allow Skip**: Check to allow skipping (recommended: true)
   - **Auto Hide Controls Time**: Time in seconds before controls hide (0 = never)

   **Return Settings:**
   - **Return To Window**: Drag your Main Menu Window reference here
   - **Close Current Window**: Check to close the current window before playing

### Step 4: Setup Your Career Page Button

**Option A: Using VideoTutorialButton Component (Easiest)**

1. Select your existing "Video Tutorial" button on your career page
2. Add the **VideoTutorialButton** component to it
3. In the inspector:
   - **Tutorial Manager**: Drag the VideoTutorialManager GameObject here (or leave empty to auto-find)
4. Done! The button will automatically call the video manager when clicked

**Option B: Using Button OnClick Event (Manual)**

1. Select your "Video Tutorial" button
2. In the Inspector, find the Button component's **OnClick()** event
3. Click the **+** button to add a new event
4. Drag the **VideoTutorialManager** GameObject to the object field
5. From the dropdown, select **VideoTutorialManager > PlayVideoTutorial()**
6. Done!

### Step 5: Test Your Setup

1. Play your scene
2. Navigate to your career page
3. Click the "Video Tutorial" button
4. The video should play fullscreen
5. Test the skip button
6. Verify it returns to the main menu after finishing or skipping

## Advanced Features

### Custom Video Quality Settings

Edit the `SetupRenderTexture()` method in VideoTutorialManager.cs to change video resolution:

```csharp
renderTexture = new RenderTexture(1920, 1080, 0); // Change resolution here
```

### Add Fade In/Out Effects

You can add a CanvasGroup to the VideoTutorialPanel and animate it for smooth transitions.

### Multiple Videos

To support multiple tutorial videos, you can:
1. Create multiple VideoTutorialManager instances (one per video)
2. Or modify the PlayVideoTutorial() method to accept a VideoClip parameter
3. Or create a VideoClip array and index selection

### Keyboard Controls

Current keyboard controls:
- **ESC**: Skip video (if skip is enabled)

You can add more controls in the `Update()` method of VideoTutorialManager.cs

## Troubleshooting

### Video doesn't play
- Ensure your video file is in a supported format
- Check that VideoClip or URL is assigned in inspector
- Check Console for errors
- Verify VideoPlayer component is on the GameObject

### Video shows black screen
- Make sure RawImage's texture is set to the RenderTexture
- Check that VideoPlayer's targetTexture is set
- Verify the video file itself plays in a media player

### Skip button doesn't work
- Verify the button has the OnClick event set up
- Check that "Allow Skip" is enabled
- Look for errors in the Console

### Doesn't return to main menu
- Ensure "Return To Window" is assigned to your Main Menu Window
- Check that WindowsController exists in your scene
- Verify MainMenuUI component exists if using auto-find

### Video appears stretched
- Adjust VideoPlayer's **Aspect Ratio** setting (try FitVertically, FitHorizontally, or Stretch)
- Modify the RawImage scaling mode

## Example Scene Setup

Here's a minimal working example:

1. **VideoTutorialCanvas (NEW Canvas - DISABLED by default!)**
   - Canvas Scaler (Match Width Or Height = 0.5)
   - Graphic Raycaster
   - VideoTutorialPanel (Panel, full screen)
     - Background (Image, black, full screen)
     - VideoDisplay (RawImage, full screen)
     - SkipButton (Button, top-right, text: "Skip")
     - VideoManagerObject (Empty GameObject)
       - VideoTutorialManager (script)
       - VideoPlayer (auto-added by script)

2. Your existing Career Page Canvas
   - Your existing career page UI
   - TutorialButton (Button, text: "Watch Tutorial" / "वीडियो ट्यूटोरियल देखें")
     - VideoTutorialButton (script)

**महत्वपूर्ण नोट (Important Note):**
- VideoTutorialCanvas को Inspector में **DISABLE** रखें (checkbox uncheck करें)
- जब आप button पर click करेंगे, तब यह Canvas automatically enable हो जाएगा
- Video खत्म होने या skip करने पर, Canvas फिर से automatically disable हो जाएगा
- When you click the button, this Canvas will automatically enable
- When video finishes or is skipped, Canvas will automatically disable again

## Notes

- **Canvas Auto-Enable/Disable**: The VideoTutorialCanvas will automatically enable when button is clicked and disable when video ends or is skipped
- **Canvas को disable रखें**: Setup करते समय VideoTutorialCanvas GameObject को Inspector में disable (unchecked) रखना ज़रूरी है
- The video will automatically stop when finished
- ESC key can skip the video (if enabled)
- The system uses Unity's built-in VideoPlayer component
- The video panel is hidden when not in use
- Works with both local video files and streaming URLs

## Support

If you encounter issues:
1. Check the Console for error messages
2. Verify all references are properly assigned
3. Make sure your video file format is supported by Unity
4. Test with a simple .mp4 file first
