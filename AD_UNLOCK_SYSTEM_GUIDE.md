# Ad-Unlock System Implementation Guide

## Overview
This document explains how to set up and use the new **Ad-Unlock System** for cars and tracks. Players can now unlock content by watching rewarded ads instead of paying money or completing challenges.

---

## ✅ What's New

### 1. **New Unlock Type: `UnlockByAds`**
- Added to `LockedContent.UnlockType` enum
- Allows cars and tracks to be unlocked by watching ads
- Configurable number of ads required per item

### 2. **Components Modified**

#### **LockedContent.cs**
- ✅ Added `AdsNeededCount` field (serialized, editable in Inspector)
- ✅ Added `GetAdsNeededCount` property
- ✅ Added `GetRemainingAdsNeeded()` method
- ✅ Added `OnAdWatched()` method (called when ad completes)
- ✅ Updated `IsUnlocked` property to handle `UnlockByAds`
- ✅ Updated `CanUnlock` property for ads

#### **PlayerProfile.cs**
- ✅ Added `GetAdsWatchedForItem(item)` - Get total ads watched for an item
- ✅ Added `AddAdWatchForItem(item)` - Increment ad counter
- ✅ Added `SetAdsWatchedForItem(item, count)` - Set ad count (testing)

#### **WindowWithShopLogic.cs**
- ✅ Added `AdsUnlockHolder` UI container
- ✅ Added `AdsUnlockText` for progress display
- ✅ Added `WatchAdButton` for showing ads
- ✅ Added `AdsLockState` button state
- ✅ Added `ShowAdForUnlock()` method
- ✅ Added `OnAdCompleted()` callback
- ✅ Updated `RefreshButtonState()` to show ad UI

#### **New: AdUnlockHelper.cs**
- Static helper class for easy ad-unlock operations
- Methods: `GetAdsWatched()`, `GetRemainingAds()`, `GetProgressString()`, etc.

---

## 🎮 How to Set Up

### **Step 1: Configure Track/Car for Ad Unlock**

In the Inspector for a `TrackPreset` or `CarPreset`:

1. Set **Lock Type** → `UnlockByAds`
2. Set **Ads Needed to Unlock** → `3` (or however many you want)

**Example:**
```
TrackPreset: "Desert Track"
  └─ Unlock Type: UnlockByAds
  └─ Ads Needed: 3  ← Player must watch 3 ads to unlock
```

### **Step 2: Add UI Elements to Selection Screens**

In **SelectTrackUI.cs** or **SelectCarMenuUI.cs**, make sure the `WindowWithShopLogic` inspector has these fields set:

```
Ads Unlock Holder       → UI Container for ads unlock UI
Ads Unlock Text         → TextMeshPro showing "Watch X Ads to Unlock"
Watch Ad Button         → Button player clicks to watch ad
Ads Lock State          → ButtonState (colors, text for locked state)
```

**UI Hierarchy Example:**
```
Canvas
├─ TrackSelectionPanel
│  ├─ LockedHolder (hidden by default)
│  │  ├─ PriceHolder (for money unlock)
│  │  ├─ AdsUnlockHolder (NEW - for ad unlock)
│  │  │  ├─ Image (lock icon)
│  │  │  ├─ Text "Watch 3 Ads to Unlock"
│  │  │  └─ Button "WATCH AD"
```

### **Step 3: Ensure GoogleAdsManager is Ready**

The system uses `GoogleAdsManager.instance.ShowRewardedAd()` to display ads.

**Make sure:**
- ✅ GoogleAdsManager is in the scene
- ✅ Rewarded ad unit IDs are configured
- ✅ Ad network (Google Mobile Ads) is initialized

---

## 💻 Usage Examples

### **Check if item is unlockable by ads:**
```csharp
if (AdUnlockHelper.IsUnlockableByAds(myTrack))
{
    Debug.Log("This track can be unlocked via ads!");
}
```

### **Get progress:**
```csharp
int remaining = AdUnlockHelper.GetRemainingAds(myCar);
Debug.Log($"Watch {remaining} more ads to unlock");

string progress = AdUnlockHelper.GetProgressString(myCar);
Debug.Log(progress);  // "2/3 ads watched"
```

### **Manually trigger ad completion (testing):**
```csharp
#if UNITY_EDITOR
// Only in editor
AdUnlockHelper.AddAdWatch(myTrack);
if (myTrack.IsUnlocked)
    Debug.Log("Track unlocked!");
#endif
```

### **Reset ads for testing:**
```csharp
AdUnlockHelper.ResetAdsWatched(myTrack);
```

### **Log debug info:**
```csharp
AdUnlockHelper.LogDebugInfo(myTrack);
// Output:
// ===== AD UNLOCK DEBUG INFO: Track01 =====
// Unlock Type: UnlockByAds
// Ads Watched: 1/3
// Is Unlocked: False
// Can Watch Ad: True
```

---

## 🔄 How It Works (Flow)

```
1. Player sees locked track/car
   ↓
2. Clicks "WATCH AD" button
   ↓
3. WindowWithShopLogic.ShowAdForUnlock() called
   ↓
4. GoogleAdsManager.ShowRewardedAd(callback) displays ad
   ↓
5. Player watches ad completely
   ↓
6. OnAdCompleted() callback triggered
   ↓
7. LockedContent.OnAdWatched() increments counter
   ↓
8. PlayerProfile stores: "TrackName_AdsWatched" = 1
   ↓
9. Check if ads >= needed:
   - YES → PlayerProfile.SetObjectAsBought() → Item unlocked ✓
   - NO → RefreshButtonState() → Show "Watch 2 more ads"
```

---

## 📊 Data Storage

Ad watch counts are stored in **PlayerPrefs** using the key:
```
"{ItemName}_AdsWatched"
```

**Example:**
- Key: `"Desert_Track_AdsWatched"` → Value: `2`
- Key: `"Ferrari_AdsWatched"` → Value: `0`

---

## ⚙️ API Reference

### **LockedContent.cs**
```csharp
public int GetAdsNeededCount { get; }
public int GetRemainingAdsNeeded()  // Returns remaining ads to watch
public void OnAdWatched()           // Call after ad completes
```

### **PlayerProfile.cs**
```csharp
public static int GetAdsWatchedForItem(LockedContent item)
public static void AddAdWatchForItem(LockedContent item)
public static void SetAdsWatchedForItem(LockedContent item, int count)
```

### **WindowWithShopLogic.cs**
```csharp
protected void ShowAdForUnlock()  // Shows rewarded ad
protected void OnAdCompleted()    // Callback when ad done
```

### **AdUnlockHelper.cs** (Static)
```csharp
static int GetAdsWatched(LockedContent item)
static int GetRemainingAds(LockedContent item)
static bool IsUnlockableByAds(LockedContent item)
static bool IsUnlockedByAds(LockedContent item)
static string GetProgressString(LockedContent item)
static void AddAdWatch(LockedContent item)
static void ResetAdsWatched(LockedContent item)
static void LogDebugInfo(LockedContent item)
```

---

## 🧪 Testing

### **In Inspector (Runtime Testing)**

1. Select a TrackPreset with `UnlockByAds`
2. Open the scene
3. Add to console:
   ```csharp
   AdUnlockHelper.LogDebugInfo(B.GameSettings.Tracks[0]);
   ```
4. Watch output:
   ```
   ===== AD UNLOCK DEBUG INFO: Track01 =====
   Unlock Type: UnlockByAds
   Ads Watched: 0/3
   Is Unlocked: False
   Can Watch Ad: True
   ```

### **Simulating Ad Completion**

```csharp
#if UNITY_EDITOR
// In any script with access to item
void TestAdUnlock()
{
    var item = B.GameSettings.Tracks[0];
    
    for (int i = 0; i < item.GetAdsNeededCount; i++)
    {
        AdUnlockHelper.AddAdWatch(item);
        Debug.Log($"Ad {i+1} watched - Unlocked: {item.IsUnlocked}");
    }
}
#endif
```

---

## 🎯 Next Steps

1. ✅ **Configure items** - Set `UnlockByAds` on desired tracks/cars
2. ✅ **Set up UI** - Add the new UI containers to your selection screens
3. ✅ **Test ads** - Verify GoogleAdsManager displays ads correctly
4. ✅ **Monitor data** - Check PlayerPrefs for ad watch tracking
5. ✅ **Tune difficulty** - Adjust `AdsNeededCount` based on monetization goals

---

## 📝 Example Configuration

### **Desert Track - Ad Unlock**
```
TrackPreset Asset: "Assets/GameBalance/Tracks/DesertTrack.asset"
  ├─ Lock Type: UnlockByAds
  ├─ Ads Needed: 3
  └─ Track Name: "Desert Track"
```

Player Journey:
- Sees track locked: "Watch 3 Ads to Unlock"
- Watches 1st ad → "Watch 2 Ads to Unlock"
- Watches 2nd ad → "Watch 1 Ad to Unlock"
- Watches 3rd ad → **UNLOCKED!** ✓

---

## 🐛 Troubleshooting

| Issue | Solution |
|-------|----------|
| "Watch Ad" button doesn't work | Verify `GoogleAdsManager.instance` exists in scene |
| Ads don't show up | Check ad unit IDs in GoogleAdsManager |
| Progress doesn't update | Verify `RefreshButtonState()` called after ad |
| Data not saving | Ensure `PlayerPrefs.Save()` called (done in PlayerProfile) |
| Item won't unlock | Check if `AdsNeededCount` matches current watch count |

---

## 📌 Summary

The ad-unlock system is now fully integrated:
- ✅ Add `UnlockByAds` type to any `TrackPreset` or `CarPreset`
- ✅ Set `Ads Needed to Unlock` (3, 5, etc.)
- ✅ Players watch ads from UI button
- ✅ Progress tracked automatically
- ✅ Item unlocks after watching required ads
- ✅ All data persists via PlayerPrefs
