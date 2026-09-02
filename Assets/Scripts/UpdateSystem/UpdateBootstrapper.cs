using UnityEngine;

namespace ICR.UpdateSystem
{
    public static class UpdateBootstrapper
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (UpdateChecker.Instance != null) return;

            var go = new GameObject("[UpdateChecker]");
            Object.DontDestroyOnLoad(go);
            var checker = go.AddComponent<UpdateChecker>();

            UpdatePromptUI.Create();

            checker.CheckForUpdates();
        }
    }
}
