using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

/// <summary>
/// Proximity-based traffic car spawner. Open World scene me drop karo, ek
/// <see cref="TrafficWaypointCircuit"/> reference do, baaki sab khud handle ho jaata hai:
/// - Player ke nearest main waypoint ke aas-paas (<see cref="activeWaypointRadius"/> tak)
///   ke har (segment, lane) me ek traffic car maintain karta hai.
/// - Range se bahar nikal jaane waale cars apne aap despawn ho jaate hain.
/// - Cars race regime ke <see cref="WorldLoading.AvailableCars"/> list se random pick hote hain,
///   color bhi random — matlab user ko alag se prefab list wire nahi karni padti.
/// </summary>
public class TrafficSpawner :MonoBehaviour
{
	[Header ("Circuit")]
	[Tooltip ("Wo TrafficWaypointCircuit jiske lanes par traffic spawn hoga.")]
	public TrafficWaypointCircuit circuit;

	[Header ("Proximity")]
	[Tooltip ("Player ke nearest main waypoint ke ±N waypoints tak segments active rahenge. " +
			  "Iske bahar wale cars despawn ho jaate hain.")]
	[Range (1, 10)] public int activeWaypointRadius = 2;
	[Tooltip ("Spawner kitne seconds me ek baar check kare. 0.5 = twice per second.")]
	public float checkInterval = 0.5f;

	[Header ("Player Reference")]
	[Tooltip ("Optional. Khali chhodne par GameController.PlayerCar.transform automatically use hota hai.")]
	public Transform playerOverride;

	[Header ("Spawn Tuning")]
	[Tooltip ("Spawn point ko thoda upar lift karke instantiate karta hai (ground-overlap se bachne ke liye).")]
	public float spawnHeightOffset = 0.5f;
	[Tooltip ("Har car ki cruise speed is range me se random pick hoti hai (km/h). Same speed se sab cars ek line me ek doosre ke saath nahi atki rehti.")]
	public Vector2 cruiseSpeedRangeKmh = new Vector2 (30f, 55f);
	[Tooltip ("Spawn position lane ke is fraction (0..1) me random kahin pe hota hai. Sab cars ek hi waypoint pe ek saath spawn nahi hoti.")]
	public Vector2 spawnAlongLaneFraction = new Vector2 (0f, 0.5f);

	[Header ("Despawn Buffer")]
	[Tooltip ("Active range ke bahar bhi car ko itne extra waypoints tak chalne deta hai — taaki suddenly gayab na ho jaaye, thoda 'continue' karke nikal jaaye.")]
	[Range (0, 5)] public int despawnExtraRadius = 2;

	[Header ("Visibility (No Pop-In / Pop-Out)")]
	[Tooltip ("Spawn/despawn skip ho jaate hain agar position is cone-angle (degrees) ke andar player ke samne hai aur visibility range ke andar hai. Stuck cars exception hain — woh dikhte hue bhi despawn ho jaati hain.")]
	[Range (30f, 180f)] public float playerViewConeAngle = 110f;
	[Tooltip ("Itni dur tak ki cheezein 'dikh rahi' maani jaati hain. Iske bahar wali positions me free spawn/despawn allowed hai.")]
	public float playerViewRange = 70f;
	[Tooltip ("Player ke itne paas traffic spawn nahi hoga, chahe camera ke edge par ho. Pop-in ko extra guard deta hai.")]
	public float minSpawnDistanceFromPlayer = 45f;
	[Tooltip ("Camera resolve na ho tab bhi player ke aage is distance tak spawn block rahega.")]
	public float playerForwardSpawnBlockRange = 120f;
	[Tooltip ("Player ke forward direction ka wide safety cone. Is cone me spawn nahi hoga, even if camera tag wrong ho.")]
	[Range (90f, 180f)] public float playerForwardSpawnBlockAngle = 160f;
	[Tooltip ("Ek lane me invisible spawn point dhundhne ke liye kitni random tries kare.")]
	[Range (1, 16)] public int spawnPositionAttempts = 8;
	[Tooltip ("Camera viewport ke edge ke bahar bhi thoda safety margin. 0.08 = screen se 8% bahar hone par hi visible nahi maana jayega.")]
	[Range (0f, 0.25f)] public float viewportSafetyMargin = 0.08f;

	private readonly List<TrafficAIControl> m_ActiveCars = new List<TrafficAIControl> ();
	private float m_NextCheckTime;
	private Camera m_CachedViewCamera;

	// Traffic sirf OFFLINE (single-player) Open World me spawn hoga. Online
	// sessions (regular MP race ya Open World MP) me traffic skip.
	// NOTE: IsConnected use mat karna — PUN app start pe master server se auto-connect
	// ho jata hai (lobby ke liye), to offline Open World me bhi IsConnected=true rehta
	// hai aur traffic gayab ho jata tha. InRoom + WorldLoading flags exact bataate hain
	// ki player actually multiplayer session me hai ya nahi.
	private void Update ()
	{
		if (WorldLoading.IsMultiplayer || WorldLoading.IsOpenWorldSession || PhotonNetwork.InRoom) return;

		if (Time.time < m_NextCheckTime)
		{
			return;
		}
		m_NextCheckTime = Time.time + Mathf.Max (0.05f, checkInterval);

		Tick ();
	}

	private void Tick ()
	{
		if (circuit == null || circuit.Waypoints == null || circuit.Waypoints.Count < 2)
		{
			return;
		}
		// Multiplayer: sirf master client traffic spawn/despawn karega. Master
		// PhotonNetwork.Instantiate use karega jo automatically clients pe replicate
		// hota hai (car prefab pe PhotonView + PhotonTransformView hone chahiye, jo
		// player cars ke prefabs me pehle se hai). Single-player me hamesha spawn.
		// InRoom check (not IsConnected) — PUN offline me bhi master server se
		// auto-connect rehta hai for lobby; IsConnected=true offline me bhi hota hai.
		if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
		{
			return;
		}
		Transform player = GetPlayerTransform ();
		if (player == null)
		{
			return;
		}

		int nearestWp = FindNearestMainWaypointIndex (player.position);
		if (nearestWp < 0)
		{
			return;
		}

		int minSeg = Mathf.Max (0, nearestWp - activeWaypointRadius);
		int maxSeg = Mathf.Min (circuit.SegmentCount - 1, nearestWp + activeWaypointRadius - 1);
		// Wider window — cars in this band stay alive even though we don't spawn
		// new ones here. Lets a car finish its current segment + a couple more
		// before despawning, instead of disappearing mid-road.
		int despawnMin = Mathf.Max (0, nearestWp - activeWaypointRadius - despawnExtraRadius);
		int despawnMax = Mathf.Min (circuit.SegmentCount - 1, nearestWp + activeWaypointRadius + despawnExtraRadius - 1);

		// 1) Despawn pass — stuck/end-of-chain cars (RequestedDespawn) hamesha
		//    remove ho jaate hain. Range ke bahar wali cars sirf tabhi remove
		//    hoti hain jab woh player ke view me nahi hain — pop-out na ho.
		for (int i = m_ActiveCars.Count - 1; i >= 0; i--)
		{
			TrafficAIControl ai = m_ActiveCars[i];
			if (ai == null)
			{
				m_ActiveCars.RemoveAt (i);
				continue;
			}
			bool outOfDespawnWindow = ai.SegmentIndex < despawnMin || ai.SegmentIndex > despawnMax;
			bool canDespawn = ai.RequestedDespawn
				|| (outOfDespawnWindow && !IsInPlayerView (ai.transform.position));
			if (canDespawn)
			{
				m_ActiveCars.RemoveAt (i);
				// Networked despawn — PhotonNetwork.Destroy replicates to all clients.
				// InRoom check (not IsConnected) — PUN offline me auto-connected rehta hai.
				if (PhotonNetwork.InRoom)
				{
					PhotonNetwork.Destroy (ai.gameObject);
				}
				else
				{
					Destroy (ai.gameObject);
				}
			}
		}

		// 2) Spawn pass — ensure exactly one car per (segment, lane) in the active
		//    range. Avoid re-spawning combos that already have a car.
		for (int seg = minSeg; seg <= maxSeg; seg++)
		{
			if (seg >= circuit.Segments.Count)
			{
				continue;
			}
			TrafficWaypointCircuit.TrafficSegment segment = circuit.Segments[seg];
			if (segment == null)
			{
				continue;
			}
			for (int lane = 0; lane < segment.lanes.Count; lane++)
			{
				if (IsComboOccupied (seg, lane))
				{
					continue;
				}
				SpawnCar (seg, lane, segment.lanes[lane]);
			}
		}
	}

	private bool IsComboOccupied (int seg, int lane)
	{
		for (int i = 0; i < m_ActiveCars.Count; i++)
		{
			TrafficAIControl ai = m_ActiveCars[i];
			if (ai != null && ai.SegmentIndex == seg && ai.LaneIndex == lane)
			{
				return true;
			}
		}
		return false;
	}

	private void SpawnCar (int segmentIndex, int laneIndex, TrafficWaypointCircuit.TrafficLane lane)
	{
		var cars = WorldLoading.AvailableCars;
		if (cars == null || cars.Count == 0)
		{
			return;
		}
		var preset = cars.RandomChoice ();
		if (preset == null || preset.CarPrefab == null)
		{
			return;
		}

		// Lane polyline in the car's travel order (Forward = as-is, Backward = reversed).
		List<Vector3> rawPath = circuit.BuildLanePoints (segmentIndex, laneIndex);
		if (rawPath == null || rawPath.Count < 2)
		{
			return;
		}
		List<Vector3> traversal = rawPath;
		if (lane.direction == TrafficWaypointCircuit.LaneDirection.Backward)
		{
			traversal = new List<Vector3> (rawPath.Count);
			for (int i = rawPath.Count - 1; i >= 0; i--)
			{
				traversal.Add (rawPath[i]);
			}
		}

		// Random fraction along the lane → breaks the "sab cars ek hi waypoint pe
		// ek saath" cluster. Pick only hidden/distant spots so pop-in is not visible.
		Vector3 spawnPos;
		Vector3 facingDir;
		int startNextIdx;
		if (!TryFindHiddenSpawnPose (traversal, out spawnPos, out facingDir, out startNextIdx))
		{
			return;
		}

		spawnPos += Vector3.up * spawnHeightOffset;
		Quaternion rot = facingDir.sqrMagnitude > 0.01f
			? Quaternion.LookRotation (facingDir.normalized, Vector3.up)
			: Quaternion.identity;

		// Networked spawn: PhotonNetwork.Instantiate prefab name use karta hai jo
		// CarPrefabPool (DefaultPool override) resolve karta hai. Saare clients par
		// car appear ho jaati hai aur PhotonView/Transform components transform sync
		// karte hain. Single-player me regular Instantiate fallback.
		// InRoom check (not IsConnected) — PhotonNetwork.Instantiate requires a room,
		// aur PUN offline me bhi master server se auto-connected rehta hai.
		CarController car;
		if (PhotonNetwork.InRoom)
		{
			GameObject go = PhotonNetwork.Instantiate (preset.CarPrefab.name, spawnPos, rot);
			if (go == null)
			{
				Debug.LogWarning ("[TrafficSpawner] PhotonNetwork.Instantiate returned null for '" + preset.CarPrefab.name +
					"' — make sure the prefab is registered in CarPrefabPool / available cars list.");
				return;
			}
			car = go.GetComponent<CarController> ();
			if (car == null)
			{
				return;
			}
		}
		else
		{
			car = Instantiate (preset.CarPrefab, spawnPos, rot);
		}

		// Strip user input so the AI is the sole controller.
		UserControl userControl = car.GetComponent<UserControl> ();
		if (userControl != null)
		{
			Destroy (userControl);
		}

		car.SetColor (preset.GetRandomColor ());

		// Race-regime physics force karo. Open World ya Drift regime me spawn hone par
		// car ka drift config low-grip wheels use karta tha aur cars drift maarti thi —
		// race regime ka high-grip drift config + wheel friction lagane se cars clean
		// chalti hain (TutorialManager.cs:1190-1197 same pattern follow karta hai).
		var raceRegime = B.GameSettings.RaceRegimeSettings;
		if (raceRegime != null)
		{
			car.SetCarDriftConfig (raceRegime.CarDriftConfig);
			car.GetFrontLeftWheel.UpdateFrictionConfig  (raceRegime.FrontWheelsConfig);
			car.GetFrontRightWheel.UpdateFrictionConfig (raceRegime.FrontWheelsConfig);
			car.GetRearLeftWheel.UpdateFrictionConfig   (raceRegime.RearWheelsConfig);
			car.GetRearRightWheel.UpdateFrictionConfig  (raceRegime.RearWheelsConfig);
		}

		TrafficAIControl ai = car.gameObject.AddComponent<TrafficAIControl> ();
		// Per-car speed randomization — sab cars same speed pe ek line me nahi atak'engi.
		ai.cruiseSpeedKmh = Random.Range (cruiseSpeedRangeKmh.x, cruiseSpeedRangeKmh.y);
		ai.Initialize (circuit, segmentIndex, laneIndex, lane.direction, startNextIdx);

		m_ActiveCars.Add (ai);
	}

	private bool TryFindHiddenSpawnPose (List<Vector3> traversal, out Vector3 spawnPos, out Vector3 facingDir, out int startNextIdx)
	{
		spawnPos = Vector3.zero;
		facingDir = Vector3.forward;
		startNextIdx = 1;

		float min = Mathf.Clamp01 (Mathf.Min (spawnAlongLaneFraction.x, spawnAlongLaneFraction.y));
		float max = Mathf.Clamp01 (Mathf.Max (spawnAlongLaneFraction.x, spawnAlongLaneFraction.y));
		if (Mathf.Approximately (min, max))
		{
			max = Mathf.Min (1f, min + 0.05f);
		}

		int attempts = Mathf.Max (1, spawnPositionAttempts);
		for (int i = 0; i < attempts; i++)
		{
			float t = Random.Range (min, max);
			ComputePoseAlongPath (traversal, t, out spawnPos, out facingDir, out startNextIdx);
			if (CanSpawnAt (spawnPos))
			{
				return true;
			}
		}

		for (int i = 0; i <= attempts; i++)
		{
			float t = Mathf.Lerp (min, max, (float)i / attempts);
			ComputePoseAlongPath (traversal, t, out spawnPos, out facingDir, out startNextIdx);
			if (CanSpawnAt (spawnPos))
			{
				return true;
			}
		}
		return false;
	}

	private bool CanSpawnAt (Vector3 worldPos)
	{
		Transform player = GetPlayerTransform ();
		if (player != null)
		{
			float minDist = Mathf.Max (0f, minSpawnDistanceFromPlayer);
			Vector3 fromPlayer = worldPos - player.position;
			if (fromPlayer.sqrMagnitude < minDist * minDist)
			{
				return false;
			}
			float forwardBlockRange = Mathf.Max (minDist, playerForwardSpawnBlockRange);
			float dist = fromPlayer.magnitude;
			if (dist <= forwardBlockRange && dist > 0.1f)
			{
				float dot = Vector3.Dot (player.forward, fromPlayer / dist);
				float coneCos = Mathf.Cos (playerForwardSpawnBlockAngle * 0.5f * Mathf.Deg2Rad);
				if (dot > coneCos)
				{
					return false;
				}
			}
		}
		return !IsInPlayerView (worldPos);
	}

	/// <summary>
	/// Walks a polyline by <paramref name="fraction"/> of its total length and
	/// returns the world position, the local forward direction at that point,
	/// and the index of the next polyline vertex (for the AI cursor).
	/// </summary>
	private static void ComputePoseAlongPath (List<Vector3> path, float fraction, out Vector3 pos, out Vector3 forward, out int nextIdx)
	{
		pos = path[0];
		forward = path[1] - path[0];
		nextIdx = 1;

		float totalLen = 0f;
		for (int i = 0; i < path.Count - 1; i++)
		{
			totalLen += Vector3.Distance (path[i], path[i + 1]);
		}
		float target = totalLen * Mathf.Clamp01 (fraction);
		if (target <= 0f)
		{
			return;
		}

		float acc = 0f;
		for (int i = 0; i < path.Count - 1; i++)
		{
			float segLen = Vector3.Distance (path[i], path[i + 1]);
			if (acc + segLen >= target)
			{
				float t = segLen > 1e-4f ? (target - acc) / segLen : 0f;
				pos = Vector3.Lerp (path[i], path[i + 1], t);
				forward = path[i + 1] - path[i];
				nextIdx = i + 1;
				return;
			}
			acc += segLen;
		}
	}

	/// <summary>
	/// True if <paramref name="worldPos"/> is inside the player's forward view
	/// cone AND within visibility range. Camera.main use karta hai accurate
	/// view direction ke liye — fallback player car transform.
	/// </summary>
	private bool IsInPlayerView (Vector3 worldPos)
	{
		Vector3 viewPos;
		Vector3 viewForward;
		float effectiveViewRange = Mathf.Max (playerViewRange, playerForwardSpawnBlockRange);
		Camera cam = GetViewCamera ();
		if (cam != null)
		{
			viewPos = cam.transform.position;
			viewForward = cam.transform.forward;
			Vector3 viewport = cam.WorldToViewportPoint (worldPos);
			if (viewport.z > 0f && viewport.z <= effectiveViewRange)
			{
				float margin = Mathf.Max (0f, viewportSafetyMargin);
				if (viewport.x >= -margin && viewport.x <= 1f + margin &&
					viewport.y >= -margin && viewport.y <= 1f + margin)
				{
					return true;
				}
			}
		}
		else
		{
			Transform p = GetPlayerTransform ();
			if (p == null)
			{
				return false;
			}
			viewPos = p.position;
			viewForward = p.forward;
		}

		Vector3 toPoint = worldPos - viewPos;
		float dist = toPoint.magnitude;
		if (dist > effectiveViewRange)
		{
			return false;
		}
		if (dist < 0.1f)
		{
			return true;
		}
		float dot = Vector3.Dot (viewForward, toPoint / dist);
		float coneCos = Mathf.Cos (playerViewConeAngle * 0.5f * Mathf.Deg2Rad);
		return dot > coneCos;
	}

	private Camera GetViewCamera ()
	{
		if (m_CachedViewCamera != null && m_CachedViewCamera.isActiveAndEnabled)
		{
			return m_CachedViewCamera;
		}

		if (CameraController.Instance != null)
		{
			Camera[] controllerCams = CameraController.Instance.GetComponentsInChildren<Camera> (false);
			for (int i = 0; i < controllerCams.Length; i++)
			{
				if (controllerCams[i] != null && controllerCams[i].isActiveAndEnabled)
				{
					m_CachedViewCamera = controllerCams[i];
					return m_CachedViewCamera;
				}
			}
		}

		Camera main = Camera.main;
		if (main != null && main.isActiveAndEnabled)
		{
			m_CachedViewCamera = main;
			return m_CachedViewCamera;
		}

		Camera[] allCameras = FindObjectsOfType<Camera> ();
		Transform player = GetPlayerTransform ();
		Camera best = null;
		float bestScore = float.PositiveInfinity;
		for (int i = 0; i < allCameras.Length; i++)
		{
			Camera cam = allCameras[i];
			if (cam == null || !cam.isActiveAndEnabled || cam.targetTexture != null)
			{
				continue;
			}
			float score = 0f;
			if (player != null)
			{
				Vector3 toPlayer = player.position - cam.transform.position;
				float dist = toPlayer.magnitude;
				float facingPenalty = dist > 0.1f ? 1f - Mathf.Max (0f, Vector3.Dot (cam.transform.forward, toPlayer / dist)) : 0f;
				score = dist + facingPenalty * 100f;
			}
			if (score < bestScore)
			{
				bestScore = score;
				best = cam;
			}
		}
		m_CachedViewCamera = best;
		return m_CachedViewCamera;
	}

	private int FindNearestMainWaypointIndex (Vector3 worldPos)
	{
		int bestIdx = -1;
		float bestDistSq = float.PositiveInfinity;
		List<Transform> wps = circuit.Waypoints;
		for (int i = 0; i < wps.Count; i++)
		{
			Transform wp = wps[i];
			if (wp == null)
			{
				continue;
			}
			float d = (wp.position - worldPos).sqrMagnitude;
			if (d < bestDistSq)
			{
				bestDistSq = d;
				bestIdx = i;
			}
		}
		return bestIdx;
	}

	private Transform m_CachedPlayer;

	private Transform GetPlayerTransform ()
	{
		if (playerOverride != null)
		{
			return playerOverride;
		}
		// Cached reference still alive? Use it.
		if (m_CachedPlayer != null)
		{
			return m_CachedPlayer;
		}
		// Game start hone ke baad UserControl waala car hi player hai. Scene me
		// dhoondh ke cache kar lete hain — agle frames pe linear search nahi.
		UserControl userControl = FindObjectOfType<UserControl> ();
		if (userControl != null)
		{
			m_CachedPlayer = userControl.transform;
			return m_CachedPlayer;
		}
		return null;
	}

	private void OnDrawGizmosSelected ()
	{
		if (circuit == null || circuit.Waypoints == null)
		{
			return;
		}
		Transform player = GetPlayerTransform ();
		if (player == null)
		{
			return;
		}
		int nearestWp = FindNearestMainWaypointIndex (player.position);
		if (nearestWp < 0)
		{
			return;
		}
		Gizmos.color = new Color (1f, 0.5f, 0f, 0.9f);
		int min = Mathf.Max (0, nearestWp - activeWaypointRadius);
		int max = Mathf.Min (circuit.Waypoints.Count - 1, nearestWp + activeWaypointRadius);
		for (int i = min; i <= max; i++)
		{
			Transform wp = circuit.Waypoints[i];
			if (wp == null)
			{
				continue;
			}
			Gizmos.DrawWireSphere (wp.position, 2f);
			Gizmos.DrawLine (player.position, wp.position);
		}
	}
}
