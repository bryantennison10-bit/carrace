using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click cleanup for orphaned MonoBehaviour entries left behind by deleting
/// a third-party script package (e.g. removing Assets/Gley/ leaves "Missing
/// (Mono Script)" components on every TrafficComponent / VehicleComponent in
/// India.unity). Unity's built-in GameObjectUtility safely strips the component
/// entry, fixes the GameObject's m_Component list, and leaves every other
/// component on that GameObject intact.
///
/// How to use:
///   1. File → Open Scene → India.unity
///   2. Tools → Clean Missing Scripts In Open Scene
///   3. Ctrl/Cmd+S to save the scene
///   Repeat for any other scenes that had Gley components.
/// </summary>
public static class MissingScriptCleaner
{
	[MenuItem("Tools/Clean Missing Scripts In Open Scene")]
	public static void CleanCurrentScene ()
	{
		var scene = SceneManager.GetActiveScene ();
		if (!scene.isLoaded)
		{
			Debug.LogWarning ("[MissingScriptCleaner] No active scene loaded.");
			return;
		}

		int removed = 0;
		int touched = 0;
		foreach (var root in scene.GetRootGameObjects ())
		{
			CleanRecursive (root, ref removed, ref touched);
		}

		if (removed > 0)
		{
			EditorSceneManager.MarkSceneDirty (scene);
			Debug.Log ($"[MissingScriptCleaner] Removed {removed} missing-script entries across {touched} GameObjects in '{scene.name}'. Save the scene (Ctrl/Cmd+S) to persist.");
		}
		else
		{
			Debug.Log ($"[MissingScriptCleaner] No missing scripts found in '{scene.name}'.");
		}
	}

	static void CleanRecursive (GameObject go, ref int removed, ref int touched)
	{
		int n = GameObjectUtility.RemoveMonoBehavioursWithMissingScript (go);
		if (n > 0)
		{
			removed += n;
			touched++;
		}
		foreach (Transform child in go.transform)
			CleanRecursive (child.gameObject, ref removed, ref touched);
	}
}
