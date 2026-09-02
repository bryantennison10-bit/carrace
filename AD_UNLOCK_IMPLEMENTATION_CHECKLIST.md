# ✅ Ad-Unlock Implementation Checklist

**Project:** ICR_22Jan_V1  
**Date:** April 22, 2026  
**Version:** 1.0  

---

## 📋 Pre-Implementation Verification

- [ ] All source files backup completed
- [ ] Unity project compiles successfully (before changes)
- [ ] GoogleAdsManager is functional in scene
- [ ] PlayerProfile system working correctly
- [ ] WindowWithShopLogic UI structure intact

---

## 🔧 Code Changes Verification

### Core Files Modified

- [ ] **LockedContent.cs**
  - [ ] `UnlockByAds` added to enum
  - [ ] `AdsNeededCount` field added
  - [ ] `GetAdsNeededCount` property added
  - [ ] `IsUnlocked` property updated
  - [ ] `CanUnlock` property updated
  - [ ] `OnAdWatched()` method added
  - [ ] `GetRemainingAdsNeeded()` method added
  - [ ] Editor script updated for UI display
  - [ ] No compilation errors

- [ ] **PlayerProfile.cs**
  - [ ] `GetAdsWatchedForItem()` method added
  - [ ] `AddAdWatchForItem()` method added
  - [ ] `SetAdsWatchedForItem()` method added
  - [ ] Methods use correct PlayerPrefs keys
  - [ ] PlayerPrefs.Save() called after updates
  - [ ] No compilation errors

- [ ] **WindowWithShopLogic.cs**
  - [ ] `AdsUnlockHolder` field added
  - [ ] `AdsUnlockText` field added
  - [ ] `WatchAdButton` field added
  - [ ] `AdsLockState` field added
  - [ ] `CurrentLockedContent` field added
  - [ ] `_adsManager` field added
  - [ ] `RefreshButtonState()` updated with ads case
  - [ ] `ShowAdForUnlock()` method added
  - [ ] `OnAdCompleted()` method added
  - [ ] No compilation errors

### New Files Created

- [ ] **AdUnlockHelper.cs**
  - [ ] Created in `Assets/ACC_Multiplayer/Scripts/Ads/`
  - [ ] All methods implemented
  - [ ] Static class correctly set up
  - [ ] No compilation errors

- [ ] **AdUnlockDebugTester.cs**
  - [ ] Created in `Assets/ACC_Multiplayer/Scripts/Ads/`
  - [ ] Wrapped in `#if UNITY_EDITOR`
  - [ ] All test methods implemented
  - [ ] No compilation errors

### Documentation Files

- [ ] **AD_UNLOCK_SYSTEM_GUIDE.md** - Created
- [ ] **AD_UNLOCK_QUICK_START.md** - Created
- [ ] **AD_UNLOCK_IMPLEMENTATION_SUMMARY.md** - Created
- [ ] **AD_UNLOCK_ARCHITECTURE.md** - Created
- [ ] **AD_UNLOCK_IMPLEMENTATION_CHECKLIST.md** - This file

---

## 🎮 Scene Setup

### For Each Track/Car Selection Screen:

- [ ] **Hierarchy Structure Created:**
  - [ ] `Canvas` exists
  - [ ] `LockedHolder` (parent container) exists
  - [ ] `PriceHolder` (existing) present
  - [ ] `CompleteTrackHolder` (existing) present
  - [ ] `AdsUnlockHolder` created (NEW)
    - [ ] Child: Image (lock icon)
    - [ ] Child: Text (progress message)
    - [ ] Child: Button (WATCH AD button)

- [ ] **WindowWithShopLogic Inspector Setup:**
  - [ ] `Locked Holder` → Linked to LockedHolder GameObject
  - [ ] `Price Holder` → Linked (existing)
  - [ ] `Price Text` → Linked (existing)
  - [ ] `Complete Track Holder` → Linked (existing)
  - [ ] `Complete Track Text` → Linked (existing)
  - [ ] `Ads Unlock Holder` → Linked to AdsUnlockHolder
  - [ ] `Ads Unlock Text` → Linked to Text child
  - [ ] `Watch Ad Button` → Linked to Button child
  - [ ] `Unlocked State` → Existing ButtonState asset
  - [ ] `Money Lock State` → Existing ButtonState asset
  - [ ] `Track Lock State` → Existing ButtonState asset
  - [ ] `Ads Lock State` → NEW ButtonState asset (or reuse)
  - [ ] `Select Button` → Existing Select button
  - [ ] `Button Text` → Existing button text

---

## 🎨 Asset Setup

### ButtonState Asset Creation (if new)

- [ ] Create `AdsLockState` ButtonState asset in GameBalance folder
  - [ ] `ButtonStr` = "WATCH AD"
  - [ ] `ColorBlock` configured (normal, hover, pressed, disabled)
  - [ ] Asset saved and linked in inspector

---

## 🧪 Testing Phase 1: Basic Functionality

### In-Editor Testing

- [ ] Project compiles without errors
- [ ] No warnings about missing components
- [ ] GoogleAdsManager present in scene
- [ ] PlayerProfile accessible
- [ ] Can create TrackPreset with `UnlockByAds` type

### Configure Test Item

- [ ] Select a TrackPreset asset
- [ ] Set Lock Type → `UnlockByAds`
- [ ] Set Ads Needed → `3`
- [ ] Save asset

### Run Scene

- [ ] Play scene
- [ ] Navigate to track selection
- [ ] Select the test track
- [ ] Should see: "Watch 3 Ads to Unlock" message
- [ ] "WATCH AD" button visible and clickable
- [ ] Button has correct styling

---

## 🧪 Testing Phase 2: Ad Integration

### Ad Display Test

- [ ] Click "WATCH AD" button
- [ ] Ad should display (full-screen rewarded ad)
- [ ] No errors in console
- [ ] Ad video plays
- [ ] Close button visible if ad is skippable

### Callback Test (Simulated)

- [ ] After ad completes (or skip)
- [ ] `OnAdCompleted()` should be triggered
- [ ] UI should refresh
- [ ] Should show: "Watch 2 Ads to Unlock"
- [ ] Counter incremented

### PlayerPrefs Verification

- [ ] Open Editor Preferences
- [ ] Search PlayerPrefs
- [ ] Find key: `"TrackName_AdsWatched"` = 1
- [ ] Value increases with each ad
- [ ] Data persists across play sessions

---

## 🧪 Testing Phase 3: Full Unlock Flow

### Complete Unlock Sequence

- [ ] Watch 1st ad → Shows "Watch 2 Ads"
- [ ] Watch 2nd ad → Shows "Watch 1 Ad"
- [ ] Watch 3rd ad → Shows "SELECT" button (UNLOCKED!)
- [ ] Click SELECT → Should work normally
- [ ] Verify `"{TrackName}_Bought"` key created in PlayerPrefs

### Multiple Items Test

- [ ] Set 2-3 different tracks with `UnlockByAds`
- [ ] Give each different `AdsNeededCount` (3, 5, 2)
- [ ] Test progression on multiple items
- [ ] Verify each tracks own ad counter independently
- [ ] Check PlayerPrefs has separate keys for each

---

## 🧪 Testing Phase 4: Edge Cases

- [ ] Click "WATCH AD" repeatedly (should not over-increment)
- [ ] Close app and reopen (data persists)
- [ ] Set AdsNeededCount to 1 (unlock with single ad)
- [ ] Set AdsNeededCount to 0 (edge case)
- [ ] Mix unlock types: one item money, another ads

### Error Handling

- [ ] No GoogleAdsManager in scene → Graceful fallback
- [ ] Ad fails to load → Button remains clickable
- [ ] Corrupt PlayerPrefs key → Falls back to 0

---

## 🐛 Debug Testing

### Using Debug Methods

- [ ] Run: `AdUnlockDebugTester.PrintAllAdUnlockItems()`
- [ ] Output shows all ad-unlock items with progress
- [ ] Run: `AdUnlockDebugTester.PrintAdStats()`
- [ ] Shows total ad watches and unlocked count
- [ ] Run: `AdUnlockHelper.LogDebugInfo(track)`
- [ ] Shows detailed info for specific item

### Manual Ad Simulation

```csharp
#if UNITY_EDITOR
// Add to a debug button or console
AdUnlockDebugTester.UnlockFirstTrackFast();
// Simulates watching all required ads instantly
#endif
```

- [ ] Method works without errors
- [ ] Item properly unlocked
- [ ] UI updates correctly

---

## 📊 Performance Testing

- [ ] No frame rate drops when clicking "WATCH AD"
- [ ] No memory leaks when watching multiple ads
- [ ] UI responsive after ad completion
- [ ] PlayerPrefs access is fast (< 1ms)
- [ ] No excessive garbage collection

---

## 🚀 Pre-Deployment Checklist

### Code Quality

- [ ] All warnings resolved
- [ ] No unused variables
- [ ] No Debug.Log spam (use #if UNITY_EDITOR)
- [ ] Proper null checking in place
- [ ] Comments documenting complex logic

### Data Integrity

- [ ] PlayerPrefs keys don't conflict with existing
- [ ] Ad watch data properly persisted
- [ ] No duplicate entries created
- [ ] Fallback values work correctly

### UI/UX

- [ ] Button text clear and readable
- [ ] Progress message is understandable
- [ ] Lock icon clearly indicates locked state
- [ ] Unlocked state distinct from locked
- [ ] No visual glitches on state transitions

### Integration

- [ ] GoogleAdsManager fully functional
- [ ] Ad callbacks properly wired
- [ ] No race conditions in async operations
- [ ] Works on all target platforms (iOS/Android)

### Documentation

- [ ] AD_UNLOCK_SYSTEM_GUIDE.md complete
- [ ] AD_UNLOCK_QUICK_START.md has examples
- [ ] Architecture doc accurate
- [ ] Code comments sufficient

---

## ✅ Sign-Off

### Developer Testing Complete

- [ ] Developer Name: _________________
- [ ] Date: _________________
- [ ] All above items checked and verified: ☐

### QA Testing (if applicable)

- [ ] QA Tester Name: _________________
- [ ] Date: _________________
- [ ] All above items re-verified: ☐
- [ ] Additional issues found: ☐ None ☐ Yes

If yes, list:
- Issue #1: _________________________
- Issue #2: _________________________

### Final Approval

- [ ] Project Lead approval: ☐
- [ ] Ready for production: ☐ YES ☐ NO

**Approval Signature:** _________________  
**Date:** _________________

---

## 📝 Notes Section

### Known Limitations

- Ad-unlock data stored in unencrypted PlayerPrefs (same as game)
- No server-side sync (local only)
- Ads must complete for counter to increment

### Future Enhancements

- [ ] Server-side ad tracking
- [ ] Anti-cheat for ad validation
- [ ] A/B testing different ad counts
- [ ] Analytics integration
- [ ] Localization for UI text

### Issues Encountered

_Leave empty if none:_

1. Issue: _________________________
   Resolution: ____________________

2. Issue: _________________________
   Resolution: ____________________

---

## 📞 Support Contact

For issues or questions about the ad-unlock system:

1. Check **AD_UNLOCK_SYSTEM_GUIDE.md** - Comprehensive reference
2. Check **AD_UNLOCK_QUICK_START.md** - Quick setup guide
3. Check **AD_UNLOCK_ARCHITECTURE.md** - Technical diagrams
4. Run `AdUnlockDebugTester.PrintAllAdUnlockItems()` - Debug output
5. Contact: [Your contact info]

---

**Checklist Version: 1.0**  
**Last Updated: April 22, 2026**  
**Status:** ✅ Ready for Implementation
