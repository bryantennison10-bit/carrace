# Scrollable Race Results Setup Guide

This guide explains how to set up a scrollable view for 8 players' race statistics, where only 5 are visible at a time.

## Unity Editor Setup

### Step 1: Create the Scroll View Structure

1. **Locate your Race End Game Statistics Canvas/Panel**
   - Find the GameObject that has the `RaceEndGameStatisticsUI` component

2. **Create Scroll View Hierarchy:**
   ```
   EndGameStatisticsPanel
   └── PlayersScrollView (ScrollRect)
       └── Viewport (Image + Mask)
           └── Content (RectTransform - Vertical Layout Group)
               └── PlayerEntryPrefab (RaceRatingPlayerUI)
   ```

### Step 2: Detailed Setup Instructions

#### A. Create ScrollRect GameObject

1. Right-click on your EndGameStatistics panel
2. Select **UI > Scroll View**
3. Rename it to `PlayersScrollView`
4. **Configure ScrollRect Component:**
   - Movement Type: `Elastic` or `Clamped`
   - Vertical: ✓ (checked)
   - Horizontal: ☐ (unchecked)
   - Scroll Sensitivity: `10-20`

5. **Delete unnecessary children:**
   - Delete `Scrollbar Horizontal` (we don't need horizontal scrolling)
   - Keep `Viewport` and `Scrollbar Vertical`

#### B. Configure Viewport

1. Select the `Viewport` GameObject
2. **RectTransform Settings:**
   - Anchors: Stretch-Stretch
   - Left: 0, Right: 0, Top: 0, Bottom: 0
   
3. **Add/Configure Components:**
   - **Image Component:** 
     - Color: Transparent or desired background color
   - **Mask Component:** ✓ (ensure it's checked)
     - Show Mask Graphic: ☐ (unchecked if you don't want to see background)

#### C. Configure Content Panel

1. Select the `Content` GameObject (child of Viewport)
2. **RectTransform Settings:**
   - Anchor Preset: **Top-Stretch**
   - Pivot: X: 0.5, Y: 1
   - Left: 0, Right: 0, Top: 0
   - Height: Will be auto-calculated (leave as is initially)

3. **Add Vertical Layout Group Component:**
   - Child Alignment: Upper Center
   - Child Force Expand Width: ✓
   - Child Force Expand Height: ☐
   - Spacing: `10` (spacing between player entries)

4. **Add Content Size Fitter Component (Optional):**
   - Vertical Fit: `Preferred Size`
   - This will auto-size based on children

#### D. Setup Player Entry Prefab

1. **Take one of your existing player UI entries** or create new one:
   - Should have the `RaceRatingPlayerUI` component
   - Should display: Position, Player Name, Race Time

2. **Configure as follows:**
   - **RectTransform:**
     - Width: Match parent (set in Layout Element)
     - Height: `80` (or your preferred height)
   
3. **Add Layout Element Component:**
   - Min Height: `80`
   - Preferred Height: `80`
   - Flexible Width: 1

4. **Turn it into a Prefab:**
   - Drag the configured player entry into your Project folder (e.g., `Assets/Prefabs/`)
   - Name it: `PlayerEntryPrefab`
   - Delete the instance from the hierarchy (or keep one for reference and disable it)

#### E. Configure ScrollRect References

1. Select `PlayersScrollView` GameObject
2. In the **ScrollRect Component**, set references:
   - Content: Drag the `Content` GameObject
   - Viewport: Drag the `Viewport` GameObject
   - Vertical Scrollbar: Drag the `Scrollbar Vertical` GameObject
   - Scrollbar Spacing: `-3` (optional, for visual spacing)

#### F. Configure the Script

1. Select the GameObject with `RaceEndGameStatisticsUI` component
2. In the Inspector, you'll now see new fields:
   - **Players Content Parent:** Drag the `Content` GameObject (from Viewport)
   - **Player UI Prefab:** Drag your `PlayerEntryPrefab` from the Project folder
   - **Player Entry Height:** `80` (should match your prefab height)
   - **Player Entry Spacing:** `10` (should match Vertical Layout Group spacing)

### Step 3: Configure Scroll View Size

To show exactly 5 players visible:

1. Select `PlayersScrollView`
2. Calculate the height needed:
   ```
   Total Height = (Player Entry Height × 5) + (Spacing × 4)
   Example: (80 × 5) + (10 × 4) = 440 pixels
   ```
3. Set RectTransform Height to this value (e.g., `440`)

### Step 4: Optional - Customize Scrollbar

1. Select `Scrollbar Vertical`
2. Position it on the right side of the scroll view
3. Style the scrollbar:
   - Background: Set desired color
   - Handle: Set desired color
   - Direction: `Bottom To Top`

---

## How It Works

1. **Script automatically creates player entries** as the race ends
2. **Content panel height adjusts** based on the number of players (8 in your case)
3. **First 5 players are visible** in the viewport
4. **User can scroll** to see the remaining 3 players
5. **Scrollbar indicates** there are more entries below

---

## Testing

1. Enter Play Mode
2. Complete a race with 8 players
3. Verify that:
   - Only 5 players are visible initially
   - You can scroll down to see players 6, 7, and 8
   - The scrollbar appears when needed

---

## Troubleshooting

### Issue: All players are visible (no scrolling)
**Solution:** 
- Reduce the height of `PlayersScrollView` RectTransform
- Check that Viewport has a **Mask** component

### Issue: Content doesn't scroll
**Solution:**
- Verify Content is larger than Viewport
- Check ScrollRect's Vertical checkbox is enabled
- Ensure Content is assigned in ScrollRect component

### Issue: Players are cut off
**Solution:**
- Increase height of `PlayersScrollView`
- Verify Player Entry Height matches prefab's actual height

### Issue: Layout looks wrong
**Solution:**
- Check Vertical Layout Group settings on Content
- Verify anchor settings on all elements
- Ensure Layout Element component is on player prefab

---

## Alternative: Fixed Layout (No Prefab)

If you prefer to keep your existing Player UI structure without prefabs:

1. Keep the ScrollView setup the same
2. Leave `PlayerUIPrefab` field **empty** in the script
3. Manually place 8+ `RaceRatingPlayerUI` objects under Content
4. Assign them to the `Players` list in the inspector
5. The script will use the existing list instead of instantiating

---

## Example Hierarchy Visual

```
Canvas
└── EndGameStatisticsPanel
    ├── PositionText
    ├── RaceTimeText
    ├── BestLapText
    ├── RestartButton
    ├── ExitButton
    └── PlayersScrollView [ScrollRect]
        ├── Viewport [Image, Mask]
        │   └── Content [Vertical Layout Group]
        │       (Player entries instantiated here at runtime)
        └── Scrollbar Vertical
```

---

## Tips

- **Test with different player counts** (2, 5, 8, 12) to ensure it works properly
- **Adjust spacing** to your visual preference
- **Consider adding padding** to the Vertical Layout Group (top/bottom padding)
- **Style the scrollbar** to match your game's theme
- **Add smooth scrolling** by adjusting ScrollRect's Deceleration Rate (0.135 is good)

---

## Summary

You now have a scrollable race results view that:
- ✅ Shows only 5 players at a time
- ✅ Allows scrolling to see all 8 players
- ✅ Automatically adjusts for any number of players
- ✅ Maintains clean, organized UI
