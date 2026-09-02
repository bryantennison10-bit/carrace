# Firebase Cloud Save Setup

This project has a local PlayerPrefs snapshot cache enabled by default. Firebase sync is compiled only after the Firebase Auth and Realtime Database SDKs are installed and the `AJ_FIREBASE_CLOUD_SAVE` scripting define is enabled.

## Unity packages to import

Import these Firebase Unity SDK packages:

- `FirebaseAuth.unitypackage`
- `FirebaseDatabase.unitypackage`

The project already has Firebase App, Analytics, and Messaging artifacts, but cloud save needs Auth plus Realtime Database.

## Firebase Console

1. Create or open the Firebase project for this game.
2. Add the Android app using the same Unity bundle id.
3. Download `google-services.json` and place it in the Unity `Assets` folder.
4. Enable Authentication.
5. Enable at least one real sign-in provider for reinstall recovery: Google, Play Games, phone, email/password, or another provider players can use again after reinstall.
6. Enable Realtime Database.
7. Start in locked mode, then use rules similar to:

```json
{
  "rules": {
    "playerSaves": {
      "$uid": {
        ".read": "auth != null && auth.uid == $uid",
        ".write": "auth != null && auth.uid == $uid"
      }
    }
  }
}
```

## Unity project setting

After importing Auth + Database:

1. Open `Edit > Project Settings > Player`.
2. In `Other Settings > Scripting Define Symbols`, add:

```text
AJ_FIREBASE_CLOUD_SAVE
```

3. Let External Dependency Manager resolve Android dependencies.

## Important identity note

Anonymous Firebase Auth can upload a save, but it cannot reliably restore after uninstall because the anonymous user id is stored locally. True uninstall/reinstall recovery needs the player to sign into the same Firebase account provider again.
