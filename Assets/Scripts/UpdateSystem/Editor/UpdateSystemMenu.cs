using UnityEditor;
using UnityEngine;

namespace ICR.UpdateSystem.EditorTools
{
    public static class UpdateSystemMenu
    {
        const string AddressablesVersionPrefsKey = "AddressablesCatalogVersion";
        const string SkippedVersionPrefsKey = "SkippedAppVersionCode";

        [MenuItem("ICR/Update System/Reset Local Versions (test)")]
        static void ResetLocal()
        {
            PlayerPrefs.DeleteKey(AddressablesVersionPrefsKey);
            PlayerPrefs.DeleteKey(SkippedVersionPrefsKey);
            PlayerPrefs.Save();
            Debug.Log("[UpdateSystem] Cleared AddressablesCatalogVersion + SkippedAppVersionCode. Next launch will re-check.");
        }

        [MenuItem("ICR/Update System/Open update_config.json (project root)")]
        static void OpenConfig()
        {
            string path = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "update_config.json");
            if (System.IO.File.Exists(path))
                EditorUtility.RevealInFinder(path);
            else
                Debug.LogWarning("update_config.json not found at project root. Create one first.");
        }

        [MenuItem("ICR/Update System/Print Installed Version Info")]
        static void PrintVersion()
        {
            Debug.Log($"[UpdateSystem] Player Settings: bundleVersion={PlayerSettings.bundleVersion}, AndroidBundleVersionCode={PlayerSettings.Android.bundleVersionCode}");
            Debug.Log("[UpdateSystem] Set update_config.json -> latest_version_code GREATER than the bundleVersionCode above to trigger an optional update prompt.");
        }
    }
}
