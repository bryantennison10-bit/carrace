using UnityEditor;
using UnityEditor.AddressableAssets;

/// <summary>
/// Forces Addressables to use "Use Asset Database (fastest)" play mode in the Editor.
/// Prevents the "Player content must be built before entering play mode" error.
/// </summary>
[InitializeOnLoad]
public static class AddressablesPlayModeSetup
{
    // Index 0 = BuildScriptFastMode ("Use Asset Database (fastest)")
    // Index 1 = BuildScriptVirtualMode ("Simulate Groups")
    // Index 2 = BuildScriptPackedPlayMode ("Use Existing Build") ← causes the error
    // Index 3 = BuildScriptPackedMode ("Build Player Content")
    private const int FastModeIndex = 0;

    static AddressablesPlayModeSetup()
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        if (settings == null)
            return;

        if (settings.ActivePlayModeDataBuilderIndex != FastModeIndex)
        {
            settings.ActivePlayModeDataBuilderIndex = FastModeIndex;
        }
    }
}
