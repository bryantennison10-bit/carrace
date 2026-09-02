# 📊 Ad-Unlock System - Visual Architecture

## System Flow Diagram

```
┌─────────────────────────────────────────────────────────────────┐
│                     PLAYER INTERACTION                          │
└─────────────────────────────────────────────────────────────────┘
                              ↓
            ┌─────────────────────────────────┐
            │  Sees Locked Track/Car in UI    │
            │  Shows: "Watch 3 Ads to Unlock" │
            └──────────────┬──────────────────┘
                           ↓
            ┌─────────────────────────────────┐
            │  Clicks "WATCH AD" Button       │
            └──────────────┬──────────────────┘
                           ↓
┌──────────────────────────────────────────────────────────────────┐
│              WINDOWWITHSHOPLOGIC                                 │
│  ShowAdForUnlock()                                               │
│    ↓                                                             │
│    Calls: GoogleAdsManager.ShowRewardedAd(OnAdCompleted)        │
└──────────────┬───────────────────────────────────────────────────┘
               ↓
┌──────────────────────────────────────────────────────────────────┐
│              GOOGLEADSMANAGER                                    │
│  Shows Full-Screen Rewarded Ad                                   │
│                                                                  │
│  Player watches ad...                                            │
└──────────────┬───────────────────────────────────────────────────┘
               ↓
        ┌──────────────┐
        │ Ad Complete! │
        └──────┬───────┘
               ↓
┌──────────────────────────────────────────────────────────────────┐
│              WINDOWWITHSHOPLOGIC - CALLBACK                      │
│  OnAdCompleted() called                                          │
│    ↓                                                             │
│    Calls: CurrentLockedContent.OnAdWatched()                     │
└──────────────┬───────────────────────────────────────────────────┘
               ↓
┌──────────────────────────────────────────────────────────────────┐
│              LOCKEDCONTENT                                       │
│  OnAdWatched()                                                   │
│    ↓                                                             │
│    Calls: PlayerProfile.AddAdWatchForItem(this)                  │
│    ↓                                                             │
│    Checks: GetAdsWatchedForItem >= AdsNeededCount?               │
│      YES → SetObjectAsBought() [UNLOCK!]                         │
│      NO  → Keep locked, update counter                           │
└──────────────┬───────────────────────────────────────────────────┘
               ↓
┌──────────────────────────────────────────────────────────────────┐
│              PLAYERPROFILE                                       │
│  Stores in PlayerPrefs:                                          │
│  Key: "{ItemName}_AdsWatched" = 1 (or 2, 3, etc.)               │
│                                                                  │
│  Also if fully unlocked:                                         │
│  Key: "{ItemName}_Bought" = 0                                    │
└──────────────┬───────────────────────────────────────────────────┘
               ↓
        ┌──────────────────┐
        │ Data Persisted   │
        │ (Across sessions)│
        └──────┬───────────┘
               ↓
┌──────────────────────────────────────────────────────────────────┐
│              WINDOWWITHSHOPLOGIC                                 │
│  RefreshButtonState(CurrentLockedContent)                        │
│    ↓                                                             │
│    Calls: GetRemainingAdsNeeded()                                │
│    ↓                                                             │
│    Updates UI Text: "Watch 2 Ads to Unlock"                      │
└──────────────┬───────────────────────────────────────────────────┘
               ↓
            ┌─────────────────────────────────┐
            │  Player sees updated progress   │
            │  "Watch 2 Ads to Unlock"        │
            └──────────────┬──────────────────┘
                           ↓
                    ┌──────────────┐
                    │ User chooses:│
                    │ Watch more?  │
                    └──────┬───────┘
                    ╱──────────────╲
                   /                \
              Watch Ad           Skip for now
              (repeat)           (can unlock later)
                   \                /
                    ╲──────┬───────╱
                           ↓
                    (Process repeats or ends)
```

---

## Component Interaction Diagram

```
┌──────────────────────┐
│  Track/Car Assets    │
│  (TrackPreset)       │
│  ├─ Lock Type:       │
│  │  UnlockByAds      │
│  └─ Ads Needed: 3    │
└──────────┬───────────┘
           │
           ↓
┌──────────────────────┐         ┌──────────────────────┐
│  LockedContent.cs    │◄────────│  PlayerProfile.cs    │
│  ─────────────────   │         │  ──────────────────  │
│ • IsUnlocked (get)   │         │ • GetAdsWatched()    │
│ • OnAdWatched()      │         │ • AddAdWatch()       │
│ • GetRemainingAds()  │────────►│ • SetAdsWatched()    │
│ • CanUnlock (get)    │  stores  │                      │
└──────────┬───────────┘ in prefs │  (PlayerPrefs:      │
           │                      │   "{Name}_AdsWatc") │
           │                      └──────────────────────┘
           │
           ↓
┌──────────────────────────────────────────────────┐
│  WindowWithShopLogic.cs (UI Integration)         │
│  ────────────────────────────────────────────    │
│ • CurrentLockedContent (stores reference)        │
│ • ShowAdForUnlock()                              │
│   └─ Calls GoogleAdsManager.ShowRewardedAd()    │
│ • OnAdCompleted() [CALLBACK]                     │
│   └─ Calls CurrentLockedContent.OnAdWatched()   │
│ • RefreshButtonState()                           │
│   └─ Updates UI based on remaining ads           │
└──────────┬───────────────────────────────────────┘
           │
           ↓
┌──────────────────────────────────────────────────┐
│  Unity Scene (UI Hierarchy)                      │
│  ────────────────────────────────────────────    │
│  Canvas/SelectionPanel/LockedHolder              │
│  ├─ PriceHolder          [Money unlock UI]       │
│  ├─ CompleteTrackHolder  [Track unlock UI]       │
│  ├─ AdsUnlockHolder [NEW - Ads unlock UI]        │
│  │  ├─ Image (lock icon)                         │
│  │  ├─ Text "Watch 3 Ads to Unlock"              │
│  │  └─ Button "WATCH AD" [Linked callback]       │
│  └─ Complete5TracksHolder                        │
└──────────────────────────────────────────────────┘
```

---

## Data Flow Diagram

```
GAME START
    ↓
[PlayerPrefs] Contains: "{Track}_AdsWatched" = 0
    ↓
UI shows "Watch 3 Ads to Unlock"
    ↓
Player clicks "WATCH AD"
    ↓
[Ad Shows] ─→ [Ad Watched]
    ↓
PlayerProfile.AddAdWatchForItem(track)
    ↓
[PlayerPrefs] Now: "{Track}_AdsWatched" = 1
    ↓
IsUnlocked check: 1 < 3? → Still locked
    ↓
UI updates: "Watch 2 Ads to Unlock"
    ↓
    ├─→ Player watches ad #2
    │       ↓
    │   [PlayerPrefs] = 2
    │       ↓
    │   UI: "Watch 1 Ad to Unlock"
    │       ↓
    └─→ Player watches ad #3
            ↓
        [PlayerPrefs] = 3
            ↓
        SetObjectAsBought() ← UNLOCK!
            ↓
        [PlayerPrefs] "{Track}_Bought" = 0
            ↓
        IsUnlocked check: 3 >= 3? → UNLOCKED!
            ↓
        UI shows: "SELECT" button (no more ads)
```

---

## Inspector Configuration Visual

```
╔════════════════════════════════════════════════╗
║          TRACKPRESET INSPECTOR                 ║
╠════════════════════════════════════════════════╣
║ [+] Unlock logic                               ║
║     ┌────────────────────────────────────────┐ ║
║     │ Lock Type: [UnlockByAds] ▼              │ ║
║     │                                        │ ║
║     │ Ads Needed to Unlock: [3] ─────────┐  │ ║
║     │                                     │  │ ║
║     │ (Only shows when                    │  │ ║
║     │  UnlockByAds is selected)           │  │ ║
║     └────────────────────────────────────────┘ ║
║                                                ║
║ Track Name: Desert Track                      ║
║ Track Icon: [preview]                         ║
║ Scene Name: DesertScene                       ║
╚════════════════════════════════════════════════╝

UI SETUP:
╔════════════════════════════════════════════════╗
║   WINDOWWITHSHOPLOGIC INSPECTOR               ║
╠════════════════════════════════════════════════╣
║ Shop logic                                     ║
║ ─────────────────────────────────────────────  ║
║ Locked Holder              [UI Element]        ║
║ Price Holder               [UI Element]        ║
║ Price Text                 [TextMeshPro]       ║
║ Complete Track Holder      [UI Element]        ║
║ ─────────────────────────────────────────────  ║
║ Ads Unlock Holder    ✓ [UI Element] ← NEW     ║
║ Ads Unlock Text      ✓ [TextMeshPro] ← NEW    ║
║ Watch Ad Button      ✓ [Button] ← NEW         ║
║ ─────────────────────────────────────────────  ║
║ Unlocked State             [ButtonState]       ║
║ Money Lock State           [ButtonState]       ║
║ Track Lock State           [ButtonState]       ║
║ Ads Lock State      ✓ [ButtonState] ← NEW     ║
║ ─────────────────────────────────────────────  ║
║ Select Button              [Button]            ║
║ Button Text                [TextMeshPro]       ║
╚════════════════════════════════════════════════╝
```

---

## State Transitions

```
                    LOCKED STATE
                         │
        ┌────────────────┼────────────────┐
        │                │                │
        ↓                ↓                ↓
    ┌────────┐    ┌─────────────┐  ┌─────────────┐
    │ Money  │    │  Ad Unlock  │  │ Conditional │
    │ Unlock │    │   (THIS)    │  │  (Track Cmpl)│
    └────┬───┘    └────┬────────┘  └─────┬───────┘
         │             │                  │
    Has $ ← NO    Watch Ad ← YES   Complete Track ← ?
    │             │                      │
    YES           NO      MULTIPLE       YES
    │             │       WATCHERS        │
    │             ├─→ 1st Ad: 0/3        │
    │             │  2nd Ad: 1/3         │
    │             │  3rd Ad: 2/3         │
    │             │  4th Ad: 3/3 ←────────┘
    │             │           │
    └────┬────────┴───┬───────┘
         │            │
         ↓            ↓
    UNLOCKED ◄────────┘
         │
         ↓
    [UNLOCK STATE]
    └─ Item purchased/unlocked
    └─ PlayerPrefs: "{Item}_Bought" = 0
    └─ UI shows "SELECT" button
```

---

## Class Hierarchy

```
ScriptableObject
    │
    ├─ LockedContent (Abstract base)
    │  ├─ UnlockType enum
    │  │  ├─ Unlocked
    │  │  ├─ UnlockByMoney
    │  │  ├─ UnlockByTrackCompleted
    │  │  ├─ UnlockByTrackTop3
    │  │  ├─ UnlockAfter3TracksCompleted
    │  │  ├─ UnlockAfter5TracksCompleted
    │  │  ├─ UnlockAfterAllTracksCompleted
    │  │  └─ UnlockByAds ✓ (NEW)
    │  │
    │  ├─ TrackPreset (extends LockedContent)
    │  │  └─ Inherits all ad-unlock functionality
    │  │
    │  └─ CarPreset (extends LockedContent)
    │     └─ Inherits all ad-unlock functionality
    │
    ├─ PlayerProfile (Static utility)
    │  ├─ Money management
    │  ├─ Track completion tracking
    │  ├─ Ad watch tracking ✓ (NEW)
    │  └─ Persistence (PlayerPrefs)
    │
    ├─ WindowWithShopLogic (MonoBehaviour)
    │  ├─ UI Management
    │  ├─ Ad unlock UI ✓ (NEW)
    │  └─ Ad callbacks ✓ (NEW)
    │
    ├─ AdUnlockHelper (Static utility) ✓ (NEW)
    │  └─ Helper methods for easy access
    │
    └─ AdUnlockDebugTester (Static utility) ✓ (NEW)
       └─ Testing/debugging tools (editor only)
```

---

## PlayerPrefs Schema

```
EXISTING KEYS:
├─ "{ItemName}_Bought"           (int) → 0 = purchased/unlocked
├─ "{TrackName}_Completed"       (int) → 0 = completed 1st place
├─ "{TrackName}_Top3Completed"   (int) → 0 = completed top 3
├─ "Money"                       (int) → Player's money amount
├─ "CarColorIndex_{CarName}"     (int) → Selected color index
└─ "TracksPlayedTotal"           (int) → Total races played

NEW KEYS (Ad Unlock):
├─ "{ItemName}_AdsWatched"       (int) → Number of ads watched (0-N)
└─ "{ItemName}_Bought" (reused)  (int) → Set when ads >= needed
```

---

## Key Integrations

```
GoogleAdsManager
    │
    ├─ ShowRewardedAd(callback, placement)
    │  └─ callback = OnAdCompleted()
    │     └─ Triggers: CurrentLockedContent.OnAdWatched()
    │        └─ Updates PlayerPrefs via PlayerProfile
    │           └─ Refreshes UI
    │
    └─ Events (if used)
       └─ Can subscribe to ad completion

GameBalance / B class
    │
    ├─ Tracks (List<TrackPreset>)
    │  └─ Each can be UnlockByAds
    │
    ├─ Cars (List<CarPreset>)
    │  └─ Each can be UnlockByAds
    │
    └─ Settings
       └─ Defines all ad-unlockable items
```

---

This visual architecture shows how all components work together to provide a seamless ad-unlock experience!
