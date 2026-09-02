# 🔧 Addressables Catalog Issue - Complete Fix

## ❌ Current Problem

**Root Cause:** Build Remote Catalog is DISABLED (`m_BuildRemoteCatalog: 0`)

**What's happening:**
- Bundles are being built correctly ✅
- Catalog.json is NOT being copied to ServerData/Android ❌
- App can't find catalog on Firebase = Bundle loading fails ❌

**Error Chain:**
```
1. App starts → Tries to download catalog from Firebase
2. Catalog NOT found → RemoteProviderException
3. Can't resolve addressable keys → OperationException
4. SelectTrackUI tries to access track.GameController → NullReferenceException
```

---

## ✅ Complete Fix Steps

### Step 1: Enable Remote Catalog (CRITICAL)

1. Open Unity: `Window > Asset Management > Addressables > Settings`
2. In Inspector, find **"Build Remote Catalog"** checkbox
3. ✅ **Check it** (enable it)
4. Two new fields will appear:
   - **Build Path:** Keep as default `ServerData/[BuildTarget]`
   - **Load Path:** Set to your Firebase catalog URL (see below)

---

### Step 2: Configure Catalog Load Path

**Your Firebase Catalog URL format:**
```
https://firebasestorage.googleapis.com/v0/b/icr---multiplayer-car-racing.firebasestorage.app/o/AddressableAssets%2FAndroid%2Fcatalog.json?alt=media
```

**OR simpler (works too):**
```
https://firebasestorage.googleapis.com/v0/b/icr---multiplayer-car-racing.firebasestorage.app/o/AddressableAssets%2FAndroid
```

**In Unity:**
1. In Addressables Settings, under **"Remote Catalog Load Path"**
2. Click dropdown → Select `RemoteLoadPath` profile variable
3. Or enter URL directly if you want fixed path

---

### Step 3: Rebuild Content

**IMPORTANT:** After changing settings, you MUST rebuild:

```
Unity Menu:
Addressables > Build > Clean Build > All
Addressables > Build > New Build > Default Build Script
```

This will now generate in `ServerData/Android/`:
- ✅ `remotetracks_scenes_all_XXXXX.bundle`
- ✅ `catalog_XXXXX.json` ← THIS WAS MISSING!
- ✅ `catalog_XXXXX.hash` ← THIS WAS MISSING!

---

### Step 4: Upload to Firebase Storage

**Upload these files from `ServerData/Android/` to Firebase:**

1. Go to Firebase Console > Storage
2. Navigate to (or create): `AddressableAssets/Android/`
3. Upload ALL files:
   - All `.bundle` files
   - `catalog_*.json` ← MUST UPLOAD
   - `catalog_*.hash` ← MUST UPLOAD

**File structure on Firebase:**
```
gs://your-bucket/
└── AddressableAssets/
    └── Android/
        ├── remotetracks_scenes_all_99aa762b2841fa565f8323eb0595e51d.bundle
        ├── catalog_XXXXX.json  ← NEW!
        └── catalog_XXXXX.hash  ← NEW!
```

---

### Step 5: Verify Firebase Storage Rules

Make sure catalog files are publicly readable:

```javascript
rules_version = '2';
service firebase.storage {
  match /b/{bucket}/o {
    match /AddressableAssets/{allPaths=**} {
      allow read: if true;   // Public read access
      allow write: if false; // Only you can upload
    }
  }
}
```

---

## 🧪 Test Checklist

After fixing and uploading:

- [ ] Rebuild Addressables content (catalog files should appear in ServerData)
- [ ] Upload catalog.json + catalog.hash to Firebase
- [ ] Build and run app on Android device
- [ ] Check Unity logs - should see catalog download first
- [ ] Then bundle download starts
- [ ] Track preview loads without NullReferenceException

---

## 📝 Why This Happened

**Remote Catalog Off:**
- Unity only creates catalog in Library folder (for local testing)
- Catalog not copied to ServerData for upload
- App expects catalog on Firebase but it's not there

**Remote Catalog On:**
- Catalog gets built in ServerData along with bundles
- App downloads catalog first
- Catalog tells app where each bundle is located
- Everything loads correctly

---

## 🔍 Verification Commands (Terminal)

After rebuild, check if catalog exists:

```bash
# Check if catalog was created
ls -la /Users/anshjain/Desktop/Github/ICR_22Jan_V1/ServerData/Android/catalog*

# Should show:
# catalog_XXXXX.json
# catalog_XXXXX.hash
```

If these files DON'T appear, Remote Catalog is still disabled!

---

## 💡 Pro Tips

1. **Always enable "Build Remote Catalog"** when using Firebase/Remote hosting
2. **Never manually edit catalog files** - always rebuild through Unity
3. **Upload catalog + bundles together** - they're linked by hash
4. **Clear app data after updating** - old cached catalogs can cause issues

---

## 🆘 Still Having Issues?

If errors persist after following all steps:

1. **Clear app data** on Android device
2. **Check Firebase Storage URL** - test in browser
3. **Verify Internet permission** in Player Settings > Android
4. **Check Unity logs** for specific catalog download errors

```
Expected log sequence:
[Addressables] Initializing...
[Addressables] Downloading catalog from Firebase...
[Addressables] Catalog loaded successfully
[TrackDownload] Starting download: remotetracks
[TrackDownload] Progress: 0.1%
...
```

If you see "Failed to load catalog" - URL is wrong or file not uploaded

---

## Current Settings Summary

**Your Firebase Project:** `icr---multiplayer-car-racing`

**Required Settings:**
- ✅ Remote Group Load Path: `https://firebasestorage.googleapis.com/.../AddressableAssets/Android`
- ❌ Build Remote Catalog: **CURRENTLY DISABLED** ← FIX THIS!
- ✅ Internet Access: Required (check Player Settings)

**After Fix:**
- ✅ Build Remote Catalog: **ENABLED**
- ✅ Catalog Load Path: Firebase URL
- ✅ Rebuild & Upload catalog files
