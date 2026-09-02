using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

#if AJ_FIREBASE_CLOUD_SAVE
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
#endif

[DefaultExecutionOrder(-2000)]
public sealed class FirebaseCloudSaveManager : MonoBehaviour
{
    const string LocalSaveFileName = "player-cloud-save-cache.json";
    const float AutoSaveIntervalSeconds = 45f;

    public static FirebaseCloudSaveManager Instance { get; private set; }
    public static bool RestoreCompleted { get; private set; }

    bool initialized;
    bool syncInProgress;
    bool uploadQueued;
    string localSavePath;

#if AJ_FIREBASE_CLOUD_SAVE
    FirebaseAuth auth;
    DatabaseReference saveReference;
#endif

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        localSavePath = Path.Combine(Application.persistentDataPath, LocalSaveFileName);
    }

    void Start()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        StartCoroutine(InitializeAndSync());
        StartCoroutine(AutoSaveLoop());
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
            SaveNow();
    }

    void OnApplicationQuit()
    {
        SaveNow();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        QueueUpload();
    }

    public void SaveNow()
    {
        var data = Capture();
        WriteLocal(data);
        Upload(data);
    }

    public void QueueUpload()
    {
        uploadQueued = true;
    }

    IEnumerator InitializeAndSync()
    {
        RestoreCompleted = false;

        var local = ReadLocal();

#if AJ_FIREBASE_CLOUD_SAVE
        var dependencyTask = FirebaseApp.CheckAndFixDependenciesAsync();
        yield return new WaitUntil(() => dependencyTask.IsCompleted);

        if (dependencyTask.Result != DependencyStatus.Available)
        {
            Debug.LogError("[CloudSave] Firebase dependencies unavailable: " + dependencyTask.Result);
            ApplyLocal(local);
            initialized = true;
            RestoreCompleted = true;
            yield break;
        }

        auth = FirebaseAuth.DefaultInstance;

        if (auth.CurrentUser == null)
        {
            var signInTask = auth.SignInAnonymouslyAsync();
            yield return new WaitUntil(() => signInTask.IsCompleted);

            if (signInTask.Exception != null)
            {
                Debug.LogError("[CloudSave] Firebase sign-in failed: " + signInTask.Exception);
                ApplyLocal(local);
                initialized = true;
                RestoreCompleted = true;
                yield break;
            }

            Debug.LogWarning("[CloudSave] Signed in anonymously. Reinstall recovery needs Google/Play Games/email auth with the same Firebase user.");
        }

        saveReference = FirebaseDatabase.DefaultInstance
            .RootReference
            .Child("playerSaves")
            .Child(auth.CurrentUser.UserId)
            .Child("main");

        PlayerPrefsCloudSaveData remote = null;
        var getTask = saveReference.GetValueAsync();
        yield return new WaitUntil(() => getTask.IsCompleted);

        if (getTask.Exception == null && getTask.Result != null && getTask.Result.Exists)
        {
            remote = PlayerPrefsCloudSaveData.FromJson(getTask.Result.GetRawJsonValue());
        }
        else if (getTask.Exception != null)
        {
            Debug.LogWarning("[CloudSave] Remote load failed, using local cache: " + getTask.Exception.Message);
        }

        var winner = PickNewest(local, remote);
        if (winner != null)
        {
            PlayerPrefsCloudSaveCatalog.Apply(winner);
            WriteLocal(winner);
        }

        initialized = true;
        RestoreCompleted = true;

        if (remote == null && winner != null)
            Upload(winner);
        else if (remote == null)
            SaveNow();
#else
        ApplyLocal(local);
        initialized = true;
        RestoreCompleted = true;
        Debug.Log("[CloudSave] Local save cache enabled. Add AJ_FIREBASE_CLOUD_SAVE after installing Firebase Auth + Realtime Database.");
        yield break;
#endif
    }

    IEnumerator AutoSaveLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(AutoSaveIntervalSeconds);

            if (uploadQueued)
            {
                uploadQueued = false;
                SaveNow();
            }
        }
    }

    PlayerPrefsCloudSaveData Capture()
    {
        var data = new PlayerPrefsCloudSaveData
        {
            appVersion = Application.version,
            unityVersion = Application.unityVersion,
            entries = PlayerPrefsCloudSaveCatalog.CaptureCurrent()
        };
        data.UpdatedUtc = DateTime.UtcNow;
        return data;
    }

    void ApplyLocal(PlayerPrefsCloudSaveData local)
    {
        if (local == null)
            return;

        PlayerPrefsCloudSaveCatalog.Apply(local);
    }

    PlayerPrefsCloudSaveData PickNewest(PlayerPrefsCloudSaveData local, PlayerPrefsCloudSaveData remote)
    {
        if (local == null)
            return remote;

        if (remote == null)
            return local;

        return remote.updatedUtcTicks >= local.updatedUtcTicks ? remote : local;
    }

    PlayerPrefsCloudSaveData ReadLocal()
    {
        if (string.IsNullOrEmpty(localSavePath) || !File.Exists(localSavePath))
            return null;

        try
        {
            return PlayerPrefsCloudSaveData.FromJson(File.ReadAllText(localSavePath));
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[CloudSave] Local cache read failed: " + ex.Message);
            return null;
        }
    }

    void WriteLocal(PlayerPrefsCloudSaveData data)
    {
        if (data == null)
            return;

        try
        {
            File.WriteAllText(localSavePath, data.ToJson());
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[CloudSave] Local cache write failed: " + ex.Message);
        }
    }

    void Upload(PlayerPrefsCloudSaveData data)
    {
        if (data == null || !initialized || syncInProgress)
            return;

#if AJ_FIREBASE_CLOUD_SAVE
        if (saveReference == null)
            return;

        syncInProgress = true;
        saveReference.SetRawJsonValueAsync(data.ToJson()).ContinueWithOnMainThread(task =>
        {
            syncInProgress = false;
            if (task.Exception != null)
                Debug.LogWarning("[CloudSave] Remote upload failed: " + task.Exception.Message);
        });
#endif
    }

#if UNITY_EDITOR
    [ContextMenu("DEV: Wipe ALL save data (PlayerPrefs + local cache + cloud)")]
    void DevWipeAll()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();

        if (!string.IsNullOrEmpty(localSavePath) && File.Exists(localSavePath))
        {
            File.Delete(localSavePath);
            Debug.Log("[CloudSave] Deleted local cache: " + localSavePath);
        }

#if AJ_FIREBASE_CLOUD_SAVE
        if (saveReference != null)
        {
            saveReference.RemoveValueAsync().ContinueWithOnMainThread(task =>
            {
                if (task.Exception != null)
                    Debug.LogWarning("[CloudSave] DEV wipe: cloud delete failed: " + task.Exception.Message);
                else
                    Debug.Log("[CloudSave] DEV wipe: cloud save deleted.");
            });
        }
#endif

        Debug.Log("[CloudSave] DEV wipe complete. Restart Play mode for a clean run.");
    }
#endif
}
