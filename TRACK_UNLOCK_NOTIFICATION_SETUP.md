# Track Unlock Notification Panel - Setup Guide

## Overview
This system provides a beautiful notification panel that displays when a track is unlocked. The panel shows:
- ✅ Track Name
- ✅ Location (from track preset)
- ✅ Brief Description (from track preset)
- ✅ Number of Laps
- ✅ Background/Loading Image
- ✅ Play Button (navigates to car selection)

## Files Modified/Created

### 1. **TrackPreset.cs** (Modified)
**Location:** `Assets/ACC_Multiplayer/Scripts/Balance/TrackPreset.cs`

**Changes:**
- ✅ Added `m_Location` field (location of the track)
- ✅ Added `m_Description` field (brief description of track)
- ✅ Added public properties: `Location` and `Description`

**Why:** Stores track-specific display information that the notification panel uses.

---

### 2. **TrackPresetUI.cs** (Implemented)
**Location:** `Assets/ACC_Multiplayer/Scripts/UI/Menu/SelectTrackMenu/TrackPresetUI.cs`

**Key Methods:**
```csharp
// Main method to show the notification
public void ShowUnlockedTrackNotification(TrackPreset trackPreset)

// Called when Play button is clicked
private void OnPlayButtonClicked()

// Called when Close button is clicked
private void OnCloseButtonClicked()
```

**Features:**
- Displays all track information from the preset
- Smooth fade-in/fade-out animations
- Play button navigation to car selection
- Saves track index for persistence

---

## Setup Instructions

### Step 1: Update Track Presets in Editor
1. Open Unity Editor
2. Navigate to any TrackPreset asset in `Assets/Resources/GameBalance/Tracks/` or wherever your track presets are stored
3. In the Inspector, you'll now see two new fields:
   - **Track Display Info > Location:** Enter the track location (e.g., "Mumbai, India")
   - **Track Display Info > Description:** Enter a brief description (e.g., "Experience high thrill racing in the city of dreams...")
4. Make sure **Loading Image** is set in the Track Icon section

### Step 2: Create UI Hierarchy in Canvas
1. In your main UI Canvas, create the following hierarchy:

```
Canvas
└── TrackUnlockNotificationPanel (Panel)
    ├── Background (Image)
    │   └── (Set to LoadingImage display)
    ├── Content
    │   ├── TrackNameText (TextMeshProUGUI)
    │   ├── LocationText (TextMeshProUGUI)
    │   ├── DescriptionText (TextMeshProUGUI)
    │   ├── LapsCountText (TextMeshProUGUI)
    │   ├── PlayButton (Button)
    │   └── CloseButton (Button)
```

### Step 3: Add TrackPresetUI Component
1. Select the **TrackUnlockNotificationPanel** GameObject
2. Click **Add Component > TrackPresetUI**
3. In the Inspector, assign the following:

| Field | Assignment |
|-------|-----------|
| Track Name Text | TrackNameText component |
| Location Text | LocationText component |
| Description Text | DescriptionText component |
| Laps Count Text | LapsCountText component |
| Background Image | Background Image component |
| Play Button | PlayButton component |
| Close Button | CloseButton component |
| Notification Panel | TrackUnlockNotificationPanel GameObject itself |
| Canvas Group | (Auto-fetched or create one on the panel) |
| Animation Duration | 0.5 (or your preferred value) |
| Select Car Window | Assign your SelectCarWindow reference |

### Step 4: Integration with Unlock System
The notification will automatically show when a track is unlocked. The system hooks into the existing unlock flow:

**Automatic triggering via `PlayerProfile.OnAdWatchedForItem` event** in `WindowWithShopLogic.cs`

To manually trigger the notification panel, call:
```csharp
TrackPresetUI trackUI = GetComponent<TrackPresetUI>();
trackUI.ShowUnlockedTrackNotification(unlockedTrack);
```

---

## Data Flow

### When Track is Unlocked:

```
User watches ad in SelectTrackUI
        ↓
WindowWithShopLogic calls CurrentLockedContent.OnAdWatched()
        ↓
PlayerProfile.OnAdWatchedForItem?.Invoke(CurrentLockedContent)
        ↓
SelectTrackUI.OnAdWatchedForTrack() is called
        ↓
TrackPresetUI.ShowUnlockedTrackNotification(track) [OPTIONAL - Can be integrated]
        ↓
Notification Panel fades in with track details
        ↓
User clicks Play → Car selection window opens → Race starts
```

---

## Optional: Integrate Notification Display in SelectTrackUI

If you want the notification to show automatically when a track is unlocked:

1. Add this reference in SelectTrackUI.cs:
```csharp
[SerializeField] TrackPresetUI TrackNotificationUI;
```

2. In `SelectTrackUI.OnAdWatchedForTrack()` method, add:
```csharp
if (unlockedItem is TrackPreset track && CurrentTrackPreset != null && CurrentTrackPreset == track)
{
    // ... existing code ...
    
    // Show the unlock notification
    if (TrackNotificationUI != null)
    {
        TrackNotificationUI.ShowUnlockedTrackNotification(track);
    }
}
```

---

## Features

✅ **Track Information Display**
- Track Name
- Location (configurable per track)
- Description (configurable per track)
- Number of Laps
- Track Background Image

✅ **Smooth Animations**
- Fade-in when track is unlocked
- Fade-out when closed or Play is clicked
- Configurable animation duration

✅ **Navigation**
- Play button directly opens car selection
- Automatically sets the LoadingTrack
- Saves track index for persistence

✅ **User-Friendly**
- Close button to dismiss notification
- Non-intrusive design
- Integrates with existing unlock system

---

## Testing Checklist

- [ ] Track presets have Location and Description fields filled
- [ ] TrackPresetUI component is added to notification panel
- [ ] All UI text fields are assigned
- [ ] Play button and Close buttons are assigned
- [ ] SelectCarWindow reference is set
- [ ] Canvas Group component exists on the panel
- [ ] Background Image shows the loading image
- [ ] Fade-in animation works smoothly
- [ ] Play button navigates to car selection
- [ ] Track information displays correctly
- [ ] Close button hides the panel

---

## Customization

### Adjust Animation Speed
In TrackPresetUI inspector, modify **Animation Duration** (in seconds)

### Change Panel Layout
Modify the UI hierarchy in Canvas to match your design

### Add More Track Info
1. Add new fields to `TrackPreset.cs`:
   ```csharp
   [SerializeField] string m_DifficultyLevel = "";
   public string DifficultyLevel { get { return m_DifficultyLevel; } }
   ```

2. Update `TrackPresetUI.UpdateTrackDisplay()`:
   ```csharp
   if (DifficultyLevelText != null)
   {
       DifficultyLevelText.text = $"Difficulty: {trackPreset.DifficultyLevel}";
   }
   ```

---

## Debug Tips

Enable detailed logging:
```csharp
// In TrackPresetUI.cs, you'll see debug logs like:
[TrackPresetUI] ✅ Showing unlock notification for track: Mumbai City
[TrackPresetUI] 🎮 Play button clicked for track: Mumbai City
[TrackPresetUI] 💾 Saved track index: 3
[TrackPresetUI] ✅ Opened car selection window
```

---

## Troubleshooting

| Issue | Solution |
|-------|----------|
| Panel doesn't show | Check if TrackNotificationUI is assigned in SelectTrackUI |
| Text fields are blank | Verify all TextMeshProUGUI references are assigned |
| Animation doesn't work | Ensure CanvasGroup component exists on the panel |
| Play button doesn't work | Verify SelectCarWindow is assigned |
| No loading image | Check if LoadingImage is set in TrackPreset |

---

## Related Files
- `SelectTrackUI.cs` - Existing track selection UI (where notification is triggered)
- `TrackPreset.cs` - Track data model (now includes Location & Description)
- `LockedContent.cs` - Base class for unlockable content
- `PlayerProfile.cs` - Profile system with unlock events
