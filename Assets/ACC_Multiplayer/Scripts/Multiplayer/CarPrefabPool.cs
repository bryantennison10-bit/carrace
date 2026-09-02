using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using GameBalance;

/// <summary>
/// Custom Photon prefab pool that resolves networked car prefabs from the game's
/// CarPreset assets instead of a "Resources" folder.
///
/// WHY THIS EXISTS
/// PUN's built-in DefaultPool does Resources.Load(prefabId) to find the prefab
/// for PhotonNetwork.Instantiate(). The car prefabs were moved out of Resources/
/// (so they can be Addressables), so DefaultPool can no longer find them —
/// PhotonNetwork.Instantiate() returns null and no car spawns in ANY multiplayer
/// mode (normal lobby race AND Open World), since both go through
/// GameController.InstantiateMultiplayerCar().
///
/// HOW IT WORKS
/// CarPreset.CarPrefab is a *direct* prefab reference, so the prefab is already
/// loaded in memory whenever its CarPreset ScriptableObject is loaded — no async
/// Addressables load is needed at spawn time (which matters: IPunPrefabPool is
/// synchronous and must return the instance immediately). We build a
/// name -> prefab registry from the CarPreset lists and Instantiate from it.
///
/// Registered sources:
///   - B.MultiplayerSettings.AvailableCarsForMultiplayer  (normal lobby races)
///   - extra lists pushed in via RegisterCars()           (e.g. Open World regime)
///
/// Any id not in the registry falls back to Resources.Load, so a non-car
/// networked prefab added later keeps behaving like PUN's DefaultPool.
///
/// Installed once at startup via [RuntimeInitializeOnLoadMethod]; the pool then
/// lives for the whole app session (PhotonNetwork.PrefabPool is static).
/// </summary>
public class CarPrefabPool : IPunPrefabPool
{
	static CarPrefabPool _active;

	readonly Dictionary<string, GameObject> _registry = new Dictionary<string, GameObject> ();
	readonly Dictionary<string, GameObject> _resourceCache = new Dictionary<string, GameObject> ();

	[RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.AfterSceneLoad)]
	static void AutoInstall ()
	{
		Install ();
	}

	/// <summary>
	/// Makes this pool the active PhotonNetwork.PrefabPool and seeds it with the
	/// multiplayer car list. Idempotent — safe to call from multiple entry points.
	/// </summary>
	public static void Install ()
	{
		if (_active != null && ReferenceEquals (PhotonNetwork.PrefabPool, _active))
		{
			return;
		}

		_active = new CarPrefabPool ();

		if (B.MultiplayerSettings != null)
		{
			_active.RegisterInternal (B.MultiplayerSettings.AvailableCarsForMultiplayer);
		}

		PhotonNetwork.PrefabPool = _active;
		Debug.Log ($"[CarPrefabPool] Installed — {_active._registry.Count} car prefab(s) registered.");
	}

	/// <summary>
	/// Adds extra car presets to the active pool's registry (e.g. an Open World
	/// regime's car list, which may differ from the lobby multiplayer list).
	/// Ensures the pool is installed first.
	/// </summary>
	public static void RegisterCars (IEnumerable<CarPreset> cars)
	{
		if (cars == null) return;
		Install ();
		int before = _active._registry.Count;
		_active.RegisterInternal (cars);
		if (_active._registry.Count != before)
		{
			Debug.Log ($"[CarPrefabPool] Registered {_active._registry.Count - before} extra car prefab(s) — {_active._registry.Count} total.");
		}
	}

	void RegisterInternal (IEnumerable<CarPreset> cars)
	{
		if (cars == null) return;
		foreach (var preset in cars)
		{
			if (preset == null || preset.CarPrefab == null) continue;
			GameObject go = preset.CarPrefab.gameObject;
			// Keyed by GameObject name — this is exactly what PhotonNetwork.Instantiate
			// receives (WorldLoading.PlayerCar.CarPrefab.name).
			_registry[go.name] = go;
		}
	}

	public GameObject Instantiate (string prefabId, Vector3 position, Quaternion rotation)
	{
		GameObject prefab;
		if (!_registry.TryGetValue (prefabId, out prefab))
		{
			// Unknown id — fall back to Resources.Load so any non-car networked
			// prefab keeps behaving like PUN's DefaultPool.
			if (!_resourceCache.TryGetValue (prefabId, out prefab))
			{
				prefab = Resources.Load<GameObject> (prefabId);
				if (prefab != null) _resourceCache[prefabId] = prefab;
			}
		}

		if (prefab == null)
		{
			Debug.LogError ($"[CarPrefabPool] No prefab for id '{prefabId}'. " +
				"Add its CarPreset to MultiplayerSettings.AvailableCarsForMultiplayer " +
				"(or the regime's car list), or keep the prefab in a Resources folder.");
			return null;
		}

		// PUN requires an INACTIVE instance back — instantiate while the source is
		// inactive so the clone is inactive and the PhotonView is set up before
		// Awake/OnEnable run. Mirrors PUN's DefaultPool.
		bool wasActive = prefab.activeSelf;
		if (wasActive) prefab.SetActive (false);
		GameObject instance = Object.Instantiate (prefab, position, rotation);
		if (wasActive) prefab.SetActive (true);
		return instance;
	}

	public void Destroy (GameObject gameObject)
	{
		Object.Destroy (gameObject);
	}
}
