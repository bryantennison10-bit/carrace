# Firebase Addressables Setup Guide

## Current Status: ✅ Ready for Firebase Deployment

---

## Steps Completed (Testing Phase):
- ✅ Addressables package installed
- ✅ Remote group created
- ✅ Content built successfully
- ✅ Local hosting tested

---

## Next Steps (Firebase Deployment):

### 1. Firebase Console Setup
- [ ] Create Firebase project (if not exists)
- [ ] Enable Storage
- [ ] Create folder: `AddressableAssets/Android/`

### 2. Get Your Firebase Storage URL

**Format:**
```
https://firebasestorage.googleapis.com/v0/b/YOUR-PROJECT-ID.appspot.com/o/AddressableAssets%2FAndroid?alt=media
```

**Get Project ID from:**
Firebase Console > Project Settings > Project ID

---

### 3. Unity Configuration

**A. Update Load Path:**
1. Window > Asset Management > Addressables > Groups
2. Select RemoteTracks group
3. Inspector > Advanced Settings
4. Change Load Path to Firebase URL (above)

**B. Rebuild Content:**
```
Addressables > Build > New Build > Default Build Script
```

**C. Upload to Firebase:**
- Upload entire `ServerData/Android/` folder contents
- To: Firebase Storage > `AddressableAssets/Android/`

---

### 4. Firebase Storage Rules

```javascript
rules_version = '2';
service firebase.storage {
  match /b/{bucket}/o {
    match /AddressableAssets/{allPaths=**} {
      allow read: if true;  // Public read for downloads
      allow write: if false; // Only admin can upload
    }
  }
}
```

---

### 5. Unity Player Settings

**Required:**
- Edit > Project Settings > Player
- Android Settings > Other Settings
- Configuration > Internet Access = **Required**

---

## Upload Locations:

**Local Build Output:**
```
d:\Yug\Game Development\AJ\ICR_22Jan_V1\ServerData\Android\
```

**Firebase Storage Destination:**
```
AddressableAssets/Android/
```

**Files to Upload:**
- All .bundle files
- catalog_*.json
- catalog_*.hash
- aa/ folder (complete)
- All subfolders

---

## Test Checklist:

- [ ] Editor Play mode - download works
- [ ] Android build - WiFi download works
- [ ] Offline mode - cached tracks play
- [ ] Multiple tracks - download individually works

---

## Troubleshooting:

**Download fails:**
- Check Firebase Storage Rules (read: true)
- Check Load Path URL is correct
- Check Internet Access = Required

**Wrong content loads:**
- Clear cache: `Caching.ClearCache()`
- Rebuild Addressables
- Re-upload to Firebase

---

## Important Files:

**Test Script:**
```
Assets/Scripts/AddressableTestScript.cs
```

**Addressables Data:**
```
Assets/AddressableAssetsData/
```

**Build Output:**
```
ServerData/Android/
```

---

## Firebase Project Info:

**Project ID:** *(Add after creating)*
**Storage Bucket:** *(Add after creating)*
**Region:** asia-south1 (recommended for India)

---

Last Updated: 2026-03-27
