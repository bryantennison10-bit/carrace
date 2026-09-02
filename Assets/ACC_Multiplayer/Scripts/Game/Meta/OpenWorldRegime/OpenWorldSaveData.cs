using UnityEngine;

/// <summary>
/// Per-scene PlayerPrefs persistence for the open-world free-roam regime.
/// Stores the player's last WORLD position + rotation so the next session resumes
/// at the exact spot. Pehle circuit-distance save hota tha jo OpenWorld par
/// reliable reconstruct nahi hota tha (kabhi kabhi last waypoint pe land kar
/// deta tha). Position-based save deterministic hai.
/// Keyed by scene name so multiple open-world maps (e.g. Mumbai-OW, Amritsar-OW)
/// keep independent saves.
/// </summary>
public static class OpenWorldSaveData
{
	const string PREFIX = "OpenWorld_Last_";
	const string KEY_HAS = "_Has";
	const string KEY_PX  = "_PX";
	const string KEY_PY  = "_PY";
	const string KEY_PZ  = "_PZ";
	const string KEY_RX  = "_RX";
	const string KEY_RY  = "_RY";
	const string KEY_RZ  = "_RZ";
	const string KEY_RW  = "_RW";

	public static void Save (string sceneName, Vector3 position, Quaternion rotation)
	{
		if (string.IsNullOrEmpty (sceneName)) return;
		string baseKey = PREFIX + sceneName;
		PlayerPrefs.SetInt   (baseKey + KEY_HAS, 1);
		PlayerPrefs.SetFloat (baseKey + KEY_PX,  position.x);
		PlayerPrefs.SetFloat (baseKey + KEY_PY,  position.y);
		PlayerPrefs.SetFloat (baseKey + KEY_PZ,  position.z);
		PlayerPrefs.SetFloat (baseKey + KEY_RX,  rotation.x);
		PlayerPrefs.SetFloat (baseKey + KEY_RY,  rotation.y);
		PlayerPrefs.SetFloat (baseKey + KEY_RZ,  rotation.z);
		PlayerPrefs.SetFloat (baseKey + KEY_RW,  rotation.w);
		PlayerPrefs.Save ();
	}

	public static bool TryLoad (string sceneName, out Vector3 position, out Quaternion rotation)
	{
		position = Vector3.zero;
		rotation = Quaternion.identity;
		if (string.IsNullOrEmpty (sceneName)) return false;
		string baseKey = PREFIX + sceneName;
		if (PlayerPrefs.GetInt (baseKey + KEY_HAS, 0) != 1) return false;
		position = new Vector3 (
			PlayerPrefs.GetFloat (baseKey + KEY_PX),
			PlayerPrefs.GetFloat (baseKey + KEY_PY),
			PlayerPrefs.GetFloat (baseKey + KEY_PZ)
		);
		rotation = new Quaternion (
			PlayerPrefs.GetFloat (baseKey + KEY_RX),
			PlayerPrefs.GetFloat (baseKey + KEY_RY),
			PlayerPrefs.GetFloat (baseKey + KEY_RZ),
			PlayerPrefs.GetFloat (baseKey + KEY_RW, 1f)
		);
		return true;
	}

	public static void Clear (string sceneName)
	{
		if (string.IsNullOrEmpty (sceneName)) return;
		string baseKey = PREFIX + sceneName;
		PlayerPrefs.DeleteKey (baseKey + KEY_HAS);
		PlayerPrefs.DeleteKey (baseKey + KEY_PX);
		PlayerPrefs.DeleteKey (baseKey + KEY_PY);
		PlayerPrefs.DeleteKey (baseKey + KEY_PZ);
		PlayerPrefs.DeleteKey (baseKey + KEY_RX);
		PlayerPrefs.DeleteKey (baseKey + KEY_RY);
		PlayerPrefs.DeleteKey (baseKey + KEY_RZ);
		PlayerPrefs.DeleteKey (baseKey + KEY_RW);
		PlayerPrefs.Save ();
	}
}
