# 🎯 Quick Setup: Ad-Unlock System

## ⚡ 5-Minute Setup Guide

### **Configure Track/Car (Inspector)**

1. Select your **TrackPreset** or **CarPreset** asset
2. In Inspector, find "Unlock logic" section (click to expand)
3. Change:
   - **Lock Type** → `UnlockByAds` ✅
   - **Ads Needed to Unlock** → `3` (or your number)

```
Track: "Desert"
├─ Lock Type: [UnlockByAds]
└─ Ads Needed: [3]
```

---

### **Add UI Elements**

Go to your **SelectTrackUI** or **SelectCarMenuUI** scene:

#### In Hierarchy:
```
Canvas/SelectionPanel/LockedHolder/
├─ [EXISTING] PriceHolder
├─ [EXISTING] CompleteTrackHolder
├─ [NEW] AdsUnlockHolder
│  ├─ Image (lock icon)
│  ├─ Text "Watch 3 Ads to Unlock"
│  └─ Button "WATCH AD"
```

#### In Inspector (WindowWithShopLogic component):
```
📌 Ads Unlock Holder → [Drag AdsUnlockHolder here]
📌 Ads Unlock Text   → [Drag Text component here]
📌 Watch Ad Button   → [Drag Button component here]
📌 Ads Lock State    → [Create new ButtonState or use existing]
```

---

### **Test It**

1. Play scene
2. Select track/car with `UnlockByAds`
3. Should see: "Watch 3 Ads to Unlock"
4. Click button → Ad shows
5. After ad → "Watch 2 Ads to Unlock"
6. After 3 ads → Fully unlocked ✅

---

## 📋 Code Quick Reference

### **Use in code:**
```csharp
// Get progress
int remaining = AdUnlockHelper.GetRemainingAds(myTrack);

// Log info (debugging)
AdUnlockHelper.LogDebugInfo(myTrack);

// Manually test (editor only)
#if UNITY_EDITOR
AdUnlockHelper.AddAdWatch(myTrack);
#endif
```

---

## 🎨 UI Button States

Create a `ButtonState` asset for ads (or reuse `TrackLockState`):

```
ButtonState: "AdsLockState"
├─ ButtonStr: "WATCH AD"
├─ ColorBlock: [Grey/Disabled colors]
```

---

## ✅ Checklist

- [ ] Opened TrackPreset/CarPreset in Inspector
- [ ] Changed Lock Type to `UnlockByAds`
- [ ] Set Ads Needed (e.g., 3)
- [ ] Created AdsUnlockHolder UI container
- [ ] Added AdsUnlockText
- [ ] Added WatchAdButton
- [ ] Linked UI elements in WindowWithShopLogic
- [ ] Created AdsLockState ButtonState
- [ ] Tested in play mode
- [ ] Verified GoogleAdsManager is in scene

---

## 🔗 Files Modified

✅ **LockedContent.cs** - Added `UnlockByAds` type  
✅ **PlayerProfile.cs** - Added ad tracking  
✅ **WindowWithShopLogic.cs** - Added ad UI  
✅ **AdUnlockHelper.cs** - Created (NEW)  

---

## 💡 Pro Tips

- **Multiple tracks/cars?** Set different `AdsNeededCount` values for variety
- **A/B testing?** Use `AdUnlockHelper` to track which unlock types work best
- **Testing fast?** Use `#if UNITY_EDITOR` wrapper with `AddAdWatch()` in debug menu
- **Monitor progress?** Add `AdUnlockHelper.LogDebugInfo()` to your debug console

---

**Questions?** See **AD_UNLOCK_SYSTEM_GUIDE.md** for complete documentation.
