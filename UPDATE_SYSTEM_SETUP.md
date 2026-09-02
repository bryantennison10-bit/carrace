# Update System — Setup Guide (Hindi)

Ek hi system 3 cheezein handle karta hai:
1. **Force update** — Play Store pe naya version, purana chalne nahi dega
2. **Optional update** — Play Store pe naya version, user "Later" kar sakta hai
3. **Addressables content update** — sirf naye bundles, app version same → silent download

---

## ✅ Tujhe sirf 1 kaam karna hai

**Firebase Console → Storage → Upload `update_config.json` at bucket root.**

File project ke root me banayi hai → [update_config.json](update_config.json) — direct upload kar de.

URL banta hai:
```
https://firebasestorage.googleapis.com/v0/b/icr---multiplayer-car-racing.firebasestorage.app/o/update_config.json?alt=media
```

**Storage Rules** (Firebase Console → Storage → Rules) me ye add kar:

```js
rules_version = '2';
service firebase.storage {
  match /b/{bucket}/o {
    match /update_config.json {
      allow read: if true;
    }
    match /AddressableAssets/{allPaths=**} {
      allow read: if true;
    }
  }
}
```

Bas. **Scene me kuch karna nahi** — UI popup code se auto-create hoti hai.

---

## File ka content (`update_config.json`)

```json
{
  "latest_version_code": 60,
  "min_version_code": 1,
  "addressables_version": 60,

  "latest_version_code_ios": 60,
  "min_version_code_ios": 1,
  "addressables_version_ios": 60,

  "play_store_url": "market://details?id=com.ANSHJAINGLOBALNETWORS.ICR",
  "app_store_url": "",

  "update_title": "Update Available",
  "update_message": "A new version of ICR is available...",
  "force_update_message": "This version is no longer supported...",
  "addressables_update_message": "Downloading new content..."
}
```

### Android fields
| Field | Kya karta hai |
|---|---|
| `latest_version_code` | Play Store pe jo latest versionCode hai (Unity me `AndroidBundleVersionCode`). User ka isse kam hai → **optional** popup. |
| `min_version_code` | Isse kam wale users **force** update dekhenge. Usually 1 rakh, bahut zaroori update aaye to badha. |
| `addressables_version` | Naya Android Addressables build upload karne ke baad badha. Silent download trigger. |
| `play_store_url` | Optional. Blank to default `market://details?id=<bundleId>`. |

### iOS fields
| Field | Kya karta hai |
|---|---|
| `latest_version_code_ios` | iOS app ka latest version. Unity me Player Settings → iOS → "Version" field jo number set kar, wahi yahaan dal. |
| `min_version_code_ios` | iOS force update threshold. |
| `addressables_version_ios` | iOS Addressables ka catalog version. Android se alag track hota hai. |
| `app_store_url` | iOS App Store URL — format: `itms-apps://itunes.apple.com/app/idXXXXXXXX` (App Store Connect se app ID lo). Blank to default. |

> **iOS note:** Unity me Application.version (yaani PlayerSettings → iOS → Version field) ko numeric rakhna best hai (jaise "60"). Agar "1.0.5" format me hai to numeric scheme follow kar ("1005" matlab major.minor.patch — but easier to keep matching Android's int).

---

## Naya update ship karne ka flow

### A) Android — APK/AAB update
1. Unity: Player Settings → Android → `Bundle Version Code` badha (60 → 61).
2. AAB build kar, Play Console pe upload kar.
3. Firebase me `update_config.json`: `latest_version_code: 61`. Force karna ho to `min_version_code: 61` bhi.

### B) iOS — App Store update
1. Unity: Player Settings → iOS → `Version` badha (60 → 61).
2. iOS build kar, App Store Connect pe upload kar.
3. Firebase me `update_config.json`: `latest_version_code_ios: 61`. Force ke liye `min_version_code_ios: 61`.

### C) Android — Sirf content update (Addressables, no APK)
1. Unity: Window → Asset Management → Addressables → Build → **New Build → Default Build Script** (Android platform pe).
2. `ServerData/Android/` ka content Firebase Storage → `AddressableAssets/Android/` me upload kar.
3. `update_config.json`: `addressables_version` badha.

### D) iOS — Sirf content update (Addressables, no IPA)
1. Unity: Switch platform to iOS → Window → Asset Management → Addressables → Build → New Build.
2. `ServerData/iOS/` ka content Firebase Storage → `AddressableAssets/iOS/` me upload kar.
3. `update_config.json`: `addressables_version_ios` badha.

### E) Dono platforms update
- Dono platform-specific numbers update kar. User jis platform pe hai uska wahi prompt aayega.

---

## Test kaise karein

Unity Editor me top menu me **ICR → Update System** ka menu hai:

| Menu | Kya karta hai |
|---|---|
| **Reset Local Versions (test)** | `AddressablesCatalogVersion` + `SkippedAppVersionCode` PlayerPrefs delete. Next launch pe re-check. |
| **Open update_config.json** | Project root me Finder me file dikhata hai (edit/upload ke liye). |
| **Print Installed Version Info** | Console me Unity ka current bundleVersionCode print karta hai. |

**Test optional update:**
- `update_config.json` me `latest_version_code` Unity ke bundleVersionCode (abhi 60) se zyada set kar — e.g. 99.
- Firebase pe upload kar → Editor me play press kar → popup aayega.

**Test force update:**
- `min_version_code: 99` set kar (installed se zyada) → popup me "Later" button nahi aayega.

**Test addressables update:**
- `addressables_version: 2` set kar → menu se "Reset Local Versions" chala → play press kar → progress bar dikhega.

---

## Architecture (samajhne ke liye)

```
[App start]
   ↓
UpdateBootstrapper (auto, RuntimeInitializeOnLoad)
   ↓
UpdateChecker spawn + UpdatePromptUI canvas spawn (DontDestroyOnLoad)
   ↓
GET update_config.json from Firebase Storage
   ↓
Compare:
  • min_version_code  > installed → FORCE app update popup
  • latest_version_code > installed → OPTIONAL app update popup
  • addressables_version > local → silent Addressables update
  • else → no popup
   ↓
User taps "Update":
  • App update → Play Core In-App Update (fallback: market:// URL)
  • Addressables → CheckForCatalogUpdates + UpdateCatalogs with progress bar
```

---

## Files

| File | Role |
|---|---|
| [Assets/Scripts/UpdateSystem/UpdateChecker.cs](Assets/Scripts/UpdateSystem/UpdateChecker.cs) | Singleton — config fetch + version compare + addressables refresh |
| [Assets/Scripts/UpdateSystem/UpdatePromptUI.cs](Assets/Scripts/UpdateSystem/UpdatePromptUI.cs) | Popup UI — pura code se generate hota hai, scene wiring zero |
| [Assets/Scripts/UpdateSystem/UpdateBootstrapper.cs](Assets/Scripts/UpdateSystem/UpdateBootstrapper.cs) | App start pe checker + UI auto-spawns |
| [Assets/Scripts/UpdateSystem/AndroidPlayUpdate.cs](Assets/Scripts/UpdateSystem/AndroidPlayUpdate.cs) | Play Core In-App Update JNI bridge |
| [Assets/Scripts/UpdateSystem/Editor/UpdateSystemMenu.cs](Assets/Scripts/UpdateSystem/Editor/UpdateSystemMenu.cs) | Editor menu (Reset/Open/Print) |
| [Assets/Plugins/Android/mainTemplate.gradle](Assets/Plugins/Android/mainTemplate.gradle) | `com.google.android.play:app-update:2.1.0` added |
| [update_config.json](update_config.json) | Template — Firebase pe upload karne ke liye |

---

## PlayerPrefs keys

| Key | Purpose |
|---|---|
| `AddressablesCatalogVersion` | Android: last applied content version |
| `SkippedAppVersionCode` | Android: "Later" tapped version |
| `AddressablesCatalogVersion_iOS` | iOS: last applied content version |
| `SkippedAppVersionCode_iOS` | iOS: "Later" tapped version |

---

## Android build pe kaam karega kya?

**Haan, fully works on Android.** Lekin ye 2 cheez **ek baar verify kar lena**:

### Player Settings checks
1. **Edit → Project Settings → Player → Android tab**
2. **Other Settings:**
   - `Internet Access` = **Required** (UnityWebRequest ke liye)
   - `Bundle Version Code` = number jo Play Console pe match kare
3. **Publishing Settings:**
   - ✅ `Custom Main Gradle Template` — must be **ticked** (humne `mainTemplate.gradle` me Play Core dependency add ki hai)
   - File path: [Assets/Plugins/Android/mainTemplate.gradle](Assets/Plugins/Android/mainTemplate.gradle)

Agar `Custom Main Gradle Template` ticked nahi hai to tick kar de — warna Play Core In-App Update kaam nahi karega (lekin `market://` URL fallback fir bhi chalega).

### Tested behaviors on Android build
| Feature | Status |
|---|---|
| Firebase Storage se JSON fetch | ✅ Works (just UnityWebRequest) |
| Installed versionCode lookup (JNI) | ✅ Works on Android device |
| Force/Optional popup UI | ✅ Auto-generated on any scene |
| Open Play Store via `market://` URL | ✅ Works |
| Play Core In-App Update | ✅ Works (only if app installed from Play Store; sideload falls back to URL) |
| Addressables silent download | ✅ Works (uses existing TrackDownloadManager hooks) |
| iOS — all of above | ✅ Works (uses iOS-specific JSON fields) |

---

## Game pe click pass-through ka issue (IMPORTANT)

**Problem:** Popup dikhne ke baad bhi background ka "TAP TO START" / tutorial gameplay clicks register ho jate hain.

**Reason:** Unity me popup ka dim panel **UI clicks** to block karta hai (raycastTarget=true), lekin agar koi script **raw `Input.GetMouseButtonDown(0)` ya `Input.touches`** use kar rahi hai (jaise "TAP TO START"), to wo UI system bypass karke direct check karti hai.

**Solution (built-in):**
- Force update + Optional update popup show hote hi system **`Time.timeScale = 0`** kar deta hai — tutorial gameplay, car movement, animations, physics sab pause ho jate hain.
- "Later" click karne pe ya popup band hone pe `Time.timeScale` restore ho jata hai.

**Agar fir bhi koi raw-input script chal rahi ho** (e.g. AttentionScene ka "TAP TO START"), to us script ke top me 1 line add kar:

```csharp
using ICR.UpdateSystem;

void Update()
{
    if (UpdateChecker.IsBlockingGame) return;  // ← skip when popup is showing
    
    // existing logic...
    if (Input.GetMouseButtonDown(0)) { /* TAP TO START */ }
}
```

`IsBlockingGame` static property hai, koi instance lookup nahi chahiye. Ye `true` return karta hai jab force/optional/addressables popup live ho.

---

## Troubleshooting

| Problem | Solution |
|---|---|
| Popup nahi aata | Firebase pe `update_config.json` upload hua kya? Storage rules public-read hai kya? Console log me "[UpdateChecker] Config fetch failed" dekho. |
| `latest_version_code` zyada hai but kuch nahi hota | Tu pehle "Later" press kar chuka hai. Editor menu se "Reset Local Versions" chala. |
| Addressables download fail hota hai | `TrackDownloadManager` ke URL hooks active hain ya nahi check kar (already wire hain). Catalog file (`catalog_*.json` + `.hash`) Firebase pe upload hui kya? |
| Play Core in-app update kaam nahi karta | Sirf Play Store se installed apps pe kaam karta hai. Sideload pe `market://` URL khulta hai — ye correct fallback hai. |

---

**Summary: Tujhe sirf [update_config.json](update_config.json) Firebase Storage pe upload karna hai. Baaki sab automatic hai.**
