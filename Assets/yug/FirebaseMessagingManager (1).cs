using System.Collections;
using UnityEngine;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using Firebase;
using Firebase.Messaging;
#endif

public class FirebaseMessagingManager : MonoBehaviour
{
    public static FirebaseMessagingManager instance { get; private set; }

    void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        StartCoroutine(InitFirebase());
#else
#if UNITY_EDITOR
        Debug.Log("Firebase Messaging: Skipped in Editor.");
#endif
#endif
    }

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
    private IEnumerator InitFirebase()
    {
        var dependencyTask = FirebaseApp.CheckAndFixDependenciesAsync();
        yield return new WaitUntil(() => dependencyTask.IsCompleted);

        if (dependencyTask.Result == DependencyStatus.Available)
        {
#if UNITY_ANDROID
            yield return RequestAndroidNotificationPermission();
#endif
            FirebaseMessaging.TokenReceived   += OnTokenReceived;
            FirebaseMessaging.MessageReceived += OnMessageReceived;
            FirebaseMessaging.RequestPermissionAsync();
        }
        else
        {
            Debug.LogError("Firebase dependencies not available: " + dependencyTask.Result);
        }
    }
#endif

#if UNITY_ANDROID
    private IEnumerator RequestAndroidNotificationPermission()
    {
        if (UnityEngine.Android.Permission.HasUserAuthorizedPermission("android.permission.POST_NOTIFICATIONS"))
            yield break;

        UnityEngine.Android.Permission.RequestUserPermission("android.permission.POST_NOTIFICATIONS");
        yield return new WaitForSeconds(1f);
    }
#endif

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
    public const string FcmTokenPlayerPrefsKey = "FCM_Token";

    void OnTokenReceived(object sender, TokenReceivedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Token)) return;
        PlayerPrefs.SetString(FcmTokenPlayerPrefsKey, e.Token);
        PlayerPrefs.Save();
        Debug.Log("[Firebase] FCM token received and stored.");
    }

    void OnMessageReceived(object sender, MessageReceivedEventArgs e)
    {
        if (e.Message.Notification != null)
        {
            FirebaseAnalyticsManager.instance?.LogPushNotificationReceived(e.Message.Notification.Title ?? "");
        }
    }
#endif

    void OnDestroy()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        FirebaseMessaging.TokenReceived   -= OnTokenReceived;
        FirebaseMessaging.MessageReceived -= OnMessageReceived;
#endif
    }
}
