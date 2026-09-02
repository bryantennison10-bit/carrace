# Free Look Car Showcase - Setup Guide

This guide explains how to add and configure the free look car showcase feature in your main menu career page.

## Overview

The free look car showcase system consists of three main components:

1. **FreeLookCarShowcase.cs** - Camera controller that enables free rotation around the car
2. **CarShowcaseManager.cs** - Manager that toggles between cinematic and free look modes
3. **CinematicCarShowcase.cs** - Existing cinematic camera (already in project)

## Setup Instructions

### Step 1: Add Components to Your Showcase Camera

1. Open your main menu scene in Unity
2. Find the camera that shows the car showcase (likely in the career page area)
3. Add the following components to this camera:
   - Add **FreeLookCarShowcase** component
   - Ensure **CinematicCarShowcase** component is already attached (should exist)
   - Add **CarShowcaseManager** component

### Step 2: Configure FreeLookCarShowcase

In the FreeLookCarShowcase component inspector:

**Target Settings:**
- `Car Target`: Assign the car transform you want to showcase (or enable Auto Find Car)
- `Auto Find Car`: Check this to automatically find the car

**Camera Settings:**
- `Distance`: 4 (default viewing distance)
- `Height`: 1 (height offset for look-at point)
- `Field Of View`: 60

**Rotation Settings:**
- `Rotation Speed`: 5 (horizontal rotation sensitivity)
- `Vertical Rotation Speed`: 3 (vertical rotation sensitivity)
- `Min Vertical Angle`: -20 (how far down user can look)
- `Max Vertical Angle`: 60 (how far up user can look)

**Zoom Settings:**
- `Enable Zoom`: Check to enable mouse wheel/pinch zoom
- `Zoom Speed`: 2
- `Min Distance`: 2 (closest zoom)
- `Max Distance`: 8 (farthest zoom)

**Smoothing:**
- `Position Smooth Time`: 0.1 (camera movement smoothness)
- `Rotation Smooth Time`: 0.1 (rotation smoothness)

**Touch Settings:**
- `Min Drag Threshold`: 5 (minimum pixels to register as drag, not tap)

### Step 3: Configure CarShowcaseManager

In the CarShowcaseManager component inspector:

**References:**
- `Cinematic Showcase`: Drag the CinematicCarShowcase component here
- `Free Look Showcase`: Drag the FreeLookCarShowcase component here
- `Showcase Camera`: Drag the Camera component here

**Mode Settings:**
- `Initial Mode`: Choose Cinematic (starts in cinematic mode) or FreeLook

**Toggle Settings:**
- `Enable Tap To Toggle`: Check this
- `Career Page Panel`: (Optional) Drag your career page panel GameObject here for restricted activation
- `Tap Threshold`: 10 (pixels - distinguishes tap from drag)

**UI Feedback (Optional):**
- `Mode Indicator Text`: (Optional) Text element to show "Cinematic Mode" / "Free Look Mode"
- `Toggle Button`: (Optional) Button to manually toggle modes
- `Free Look Icon`: (Optional) Icon to show when in free look mode
- `Cinematic Icon`: (Optional) Icon to show when in cinematic mode

### Step 4: Test the System

1. **Play the scene** in Unity Editor
2. **Navigate to the career page** in your main menu
3. **Tap/Click anywhere** on the screen (outside of buttons)
4. The mode should toggle between:
   - **Cinematic Mode**: Camera automatically rotates with preset shots
   - **Free Look Mode**: Drag to rotate, scroll to zoom

## How It Works

### User Interaction

**Desktop (Mouse):**
- **Tap (short click)**: Toggle between modes
- **Click and drag**: Rotate camera (in Free Look mode)
- **Mouse wheel**: Zoom in/out (in Free Look mode)

**Mobile (Touch):**
- **Tap**: Toggle between modes
- **Drag**: Rotate camera (in Free Look mode)
- **Pinch**: Zoom in/out (in Free Look mode)

### Mode Switching Logic

- The system detects **short taps** (quick press and release)
- **Drags** are ignored for mode switching (to avoid accidental toggles during rotation)
- Taps on **interactive UI elements** (buttons, sliders) are ignored
- Only works when **career page is active** (if career page panel is assigned)

## Customization

### Changing Initial View

To set a specific starting angle in Free Look mode:

```csharp
// In FreeLookCarShowcase.cs Start() method, after line 80:
currentHorizontalAngle = 45f; // Start at 45 degrees
currentVerticalAngle = 25f; // Start looking slightly down
```

### Disable Auto-Toggle

If you want manual toggle only (via button):

1. In CarShowcaseManager inspector
2. Uncheck `Enable Tap To Toggle`
3. Assign a UI Button to `Toggle Button`

### Change Rotation Sensitivity

Adjust these values in FreeLookCarShowcase:
- Increase `Rotation Speed` for faster rotation
- Increase `Vertical Rotation Speed` for more vertical control

### Restrict Tap Area

To only allow taps on specific area:

1. Create a UI Panel covering the showcase area
2. Assign it to `Career Page Panel` in CarShowcaseManager
3. Taps will only work when that panel is active

## Troubleshooting

**Problem: Camera doesn't rotate when dragging**
- Check that FreeLookCarShowcase is enabled
- Check that you're in Free Look mode (tap to toggle)
- Verify Car Target is assigned

**Problem: Tap doesn't toggle modes**
- Ensure `Enable Tap To Toggle` is checked
- Check that you're not tapping on a button or UI element
- If Career Page Panel is assigned, ensure it's active

**Problem: Camera rotates while in Cinematic mode**
- Check that CarShowcaseManager properly disables FreeLookCarShowcase
- Verify both components are assigned in CarShowcaseManager

**Problem: Car not found automatically**
- Manually assign Car Target in FreeLookCarShowcase
- Or ensure your car has the "Player" tag
- Or ensure car has RCC_CarControllerV3 component

## Advanced Configuration

### Add Mode Indicator UI

1. Create a UI Text element (e.g., bottom-right corner)
2. Assign it to `Mode Indicator Text` in CarShowcaseManager
3. It will display "Cinematic Mode" or "Free Look Mode"

### Add Mode Icons

1. Create two UI Images for icons
2. Assign them to `Free Look Icon` and `Cinematic Icon`
3. The manager will show/hide them based on current mode

### Custom Toggle Button

1. Create a UI Button (e.g., "Toggle Camera Mode")
2. Assign it to `Toggle Button` in CarShowcaseManager
3. The button will work in addition to tap toggle

## Integration with Existing UI

The system is designed to work with your existing FooterTabManager:

1. When career tab (tab index 4) is selected, showcase is visible
2. Tap anywhere on the career page to toggle modes
3. Taps on tabs and other UI elements are ignored
4. Works seamlessly with existing tab navigation

## Performance Notes

- Free look camera is lightweight and optimized for mobile
- Smooth damping is used for fluid camera movement
- Input handling is platform-specific (mouse vs touch)
- No physics or raycasting used for camera control

---

**Created:** January 24, 2026
**Version:** 1.0
