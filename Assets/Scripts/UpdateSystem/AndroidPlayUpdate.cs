using UnityEngine;

namespace ICR.UpdateSystem
{
    public static class AndroidPlayUpdate
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        const int APP_UPDATE_IMMEDIATE = 1;
        const int APP_UPDATE_FLEXIBLE  = 0;
        const int REQUEST_CODE = 5000;

        public static bool TryStartInAppUpdate(bool forceImmediate)
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var factory = new AndroidJavaClass("com.google.android.play.core.appupdate.AppUpdateManagerFactory"))
                using (var manager = factory.CallStatic<AndroidJavaObject>("create", activity))
                using (var infoTask = manager.Call<AndroidJavaObject>("getAppUpdateInfo"))
                {
                    var listener = new UpdateInfoListener(manager, activity, forceImmediate);
                    infoTask.Call<AndroidJavaObject>("addOnSuccessListener", listener);
                    return true;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[AndroidPlayUpdate] In-app update unavailable, falling back to store URL: {e.Message}");
                return false;
            }
        }

        class UpdateInfoListener : AndroidJavaProxy
        {
            readonly AndroidJavaObject manager;
            readonly AndroidJavaObject activity;
            readonly bool forceImmediate;

            public UpdateInfoListener(AndroidJavaObject manager, AndroidJavaObject activity, bool forceImmediate)
                : base("com.google.android.gms.tasks.OnSuccessListener")
            {
                this.manager = manager;
                this.activity = activity;
                this.forceImmediate = forceImmediate;
            }

            public void onSuccess(AndroidJavaObject appUpdateInfo)
            {
                try
                {
                    int availability = appUpdateInfo.Call<int>("updateAvailability");
                    if (availability != 2)
                    {
                        Debug.Log($"[AndroidPlayUpdate] availability={availability}, nothing to do");
                        return;
                    }

                    int type = forceImmediate ? APP_UPDATE_IMMEDIATE : APP_UPDATE_FLEXIBLE;
                    bool allowed = appUpdateInfo.Call<bool>("isUpdateTypeAllowed", type);
                    if (!allowed)
                    {
                        type = type == APP_UPDATE_IMMEDIATE ? APP_UPDATE_FLEXIBLE : APP_UPDATE_IMMEDIATE;
                        if (!appUpdateInfo.Call<bool>("isUpdateTypeAllowed", type))
                        {
                            Debug.LogWarning("[AndroidPlayUpdate] no allowed update type");
                            return;
                        }
                    }

                    manager.Call<bool>("startUpdateFlowForResult", appUpdateInfo, type, activity, REQUEST_CODE);
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[AndroidPlayUpdate] startUpdateFlow failed: {e.Message}");
                }
            }
        }
#else
        public static bool TryStartInAppUpdate(bool forceImmediate) { return false; }
#endif
    }
}
