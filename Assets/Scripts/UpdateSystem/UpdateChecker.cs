using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ICR.UpdateSystem
{
    public enum UpdateAction { None, AppUpdateOptional, AppUpdateForce, AddressablesUpdate }

    [Serializable]
    public class UpdateConfig
    {
        public int latest_version_code = 0;
        public int min_version_code = 0;
        public int latest_version_code_ios = 0;
        public int min_version_code_ios = 0;
        public int addressables_version = 0;
        public int addressables_version_ios = 0;
        public string play_store_url = "";
        public string app_store_url = "";
        public string update_title = "Update Available";
        public string update_message = "A new version is available. Please update to continue.";
        public string force_update_message = "An update is required to continue playing.";
        public string addressables_update_message = "New content is available. Downloading now...";

        public int LatestVersionCodeForPlatform()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return latest_version_code_ios > 0 ? latest_version_code_ios : latest_version_code;
#else
            return latest_version_code;
#endif
        }

        public int MinVersionCodeForPlatform()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return min_version_code_ios > 0 ? min_version_code_ios : min_version_code;
#else
            return min_version_code;
#endif
        }

        public int AddressablesVersionForPlatform()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return addressables_version_ios > 0 ? addressables_version_ios : addressables_version;
#else
            return addressables_version;
#endif
        }

        public string StoreUrlForPlatform()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return string.IsNullOrEmpty(app_store_url)
                ? "itms-apps://itunes.apple.com/app/id" + Application.identifier
                : app_store_url;
#else
            return string.IsNullOrEmpty(play_store_url)
                ? "market://details?id=" + Application.identifier
                : play_store_url;
#endif
        }
    }

    public class UpdateChecker : MonoBehaviour
    {
        public static UpdateChecker Instance { get; private set; }

        const string ConfigUrl =
            "https://firebasestorage.googleapis.com/v0/b/icr---multiplayer-car-racing.firebasestorage.app/o/update_config.json?alt=media";

#if UNITY_IOS && !UNITY_EDITOR
        const string AddressablesVersionPrefsKey = "AddressablesCatalogVersion_iOS";
        const string SkippedVersionPrefsKey = "SkippedAppVersionCode_iOS";
#else
        const string AddressablesVersionPrefsKey = "AddressablesCatalogVersion";
        const string SkippedVersionPrefsKey = "SkippedAppVersionCode";
#endif

        public UpdateConfig Config { get; private set; }
        public UpdateAction PendingAction { get; private set; } = UpdateAction.None;

        public static bool IsBlockingGame
        {
            get
            {
                if (Instance == null) return false;
                return Instance.PendingAction == UpdateAction.AppUpdateForce
                    || Instance.PendingAction == UpdateAction.AppUpdateOptional
                    || Instance.IsAddressablesUpdating;
            }
        }

        float savedTimeScale = 1f;
        bool timePaused;

        public void PauseGameForBlockingPopup()
        {
            if (timePaused) return;
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            timePaused = true;
        }

        public void ResumeGame()
        {
            if (!timePaused) return;
            Time.timeScale = savedTimeScale;
            timePaused = false;
        }

        public event Action<UpdateAction, UpdateConfig> OnUpdateRequired;
        public event Action<float> OnAddressablesProgress;
        public event Action OnAddressablesUpdateComplete;
        public event Action<string> OnAddressablesUpdateFailed;
        public event Action OnNoUpdate;

        public bool IsAddressablesUpdating { get; private set; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void CheckForUpdates()
        {
            StartCoroutine(CheckRoutine());
        }

        IEnumerator CheckRoutine()
        {
            string url = ConfigUrl + "&_t=" + DateTime.UtcNow.Ticks;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[UpdateChecker] Config fetch failed: {req.error} — skipping update check");
                    OnNoUpdate?.Invoke();
                    yield break;
                }

                try
                {
                    Config = JsonUtility.FromJson<UpdateConfig>(req.downloadHandler.text);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[UpdateChecker] Bad config JSON: {e.Message}");
                    OnNoUpdate?.Invoke();
                    yield break;
                }
            }

            int currentCode = GetInstalledVersionCode();
            int latest = Config.LatestVersionCodeForPlatform();
            int min = Config.MinVersionCodeForPlatform();
            int addrRemote = Config.AddressablesVersionForPlatform();
            Debug.Log($"[UpdateChecker] platform={Application.platform} installed={currentCode} latest={latest} min={min} addrLocal={GetLocalAddressablesVersion()} addrRemote={addrRemote}");

            if (min > currentCode)
            {
                PendingAction = UpdateAction.AppUpdateForce;
                OnUpdateRequired?.Invoke(PendingAction, Config);
                yield break;
            }

            if (latest > currentCode)
            {
                int skipped = PlayerPrefs.GetInt(SkippedVersionPrefsKey, 0);
                if (skipped < latest)
                {
                    PendingAction = UpdateAction.AppUpdateOptional;
                    OnUpdateRequired?.Invoke(PendingAction, Config);
                    yield break;
                }
            }

            if (addrRemote > GetLocalAddressablesVersion())
            {
                PendingAction = UpdateAction.AddressablesUpdate;
                OnUpdateRequired?.Invoke(PendingAction, Config);
                yield break;
            }

            PendingAction = UpdateAction.None;
            OnNoUpdate?.Invoke();
        }

        public void OpenStoreForUpdate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (AndroidPlayUpdate.TryStartInAppUpdate(PendingAction == UpdateAction.AppUpdateForce))
                return;
#endif
            Application.OpenURL(Config != null ? Config.StoreUrlForPlatform() : "");
        }

        public void SkipOptionalUpdate()
        {
            if (Config == null || PendingAction != UpdateAction.AppUpdateOptional) return;
            PlayerPrefs.SetInt(SkippedVersionPrefsKey, Config.LatestVersionCodeForPlatform());
            PlayerPrefs.Save();
            PendingAction = UpdateAction.None;
        }

        public void StartAddressablesUpdate()
        {
            if (IsAddressablesUpdating) return;
            StartCoroutine(AddressablesUpdateRoutine());
        }

        IEnumerator AddressablesUpdateRoutine()
        {
            IsAddressablesUpdating = true;
            OnAddressablesProgress?.Invoke(0f);

            var checkHandle = Addressables.CheckForCatalogUpdates(false);
            yield return checkHandle;

            if (checkHandle.Status != AsyncOperationStatus.Succeeded)
            {
                string err = checkHandle.OperationException?.Message ?? "CheckForCatalogUpdates failed";
                Addressables.Release(checkHandle);
                FinishAddressablesUpdate(false, err);
                yield break;
            }

            var catalogs = checkHandle.Result;
            Addressables.Release(checkHandle);

            if (catalogs == null || catalogs.Count == 0)
            {
                PlayerPrefs.SetInt(AddressablesVersionPrefsKey, Config.AddressablesVersionForPlatform());
                PlayerPrefs.Save();
                FinishAddressablesUpdate(true, null);
                yield break;
            }

            var updateHandle = Addressables.UpdateCatalogs(catalogs, false);

            while (!updateHandle.IsDone)
            {
                OnAddressablesProgress?.Invoke(updateHandle.PercentComplete);
                yield return new WaitForSeconds(0.1f);
            }

            bool ok = updateHandle.Status == AsyncOperationStatus.Succeeded;
            string failMsg = ok ? null : (updateHandle.OperationException?.Message ?? "UpdateCatalogs failed");
            Addressables.Release(updateHandle);

            if (ok)
            {
                PlayerPrefs.SetInt(AddressablesVersionPrefsKey, Config.AddressablesVersionForPlatform());
                PlayerPrefs.Save();
            }

            FinishAddressablesUpdate(ok, failMsg);
        }

        void FinishAddressablesUpdate(bool ok, string error)
        {
            IsAddressablesUpdating = false;
            if (ok)
            {
                OnAddressablesProgress?.Invoke(1f);
                PendingAction = UpdateAction.None;
                OnAddressablesUpdateComplete?.Invoke();
            }
            else
            {
                Debug.LogError($"[UpdateChecker] Addressables update failed: {error}");
                OnAddressablesUpdateFailed?.Invoke(error);
            }
        }

        int GetLocalAddressablesVersion()
        {
            return PlayerPrefs.GetInt(AddressablesVersionPrefsKey, 0);
        }

        int GetInstalledVersionCode()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var pm = activity.Call<AndroidJavaObject>("getPackageManager"))
                {
                    string pkg = activity.Call<string>("getPackageName");
                    using (var info = pm.Call<AndroidJavaObject>("getPackageInfo", pkg, 0))
                    {
                        return info.Get<int>("versionCode");
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[UpdateChecker] versionCode lookup failed: {e.Message}");
            }
#endif
            if (int.TryParse(Application.version, out int parsed)) return parsed;
            return 0;
        }
    }
}
