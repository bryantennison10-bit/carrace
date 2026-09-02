using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Simple traffic-car AI for the Open World. Bahut light-weight hai —
/// DriftAIControl jaisi rubber-banding / overtaking / race logic nahi karta.
/// Just lane follow karta hai (TrafficWaypointCircuit.TrafficLane ke according),
/// ek constant cruise speed maintain karta hai, segment khatam hone par
/// direction ke according next/prev segment me advance ho jaata hai.
/// Jab chain end aata hai → <see cref="RequestedDespawn"/> true ho jaata hai
/// taaki TrafficSpawner is car ko cleanup kar de.
/// </summary>
[RequireComponent (typeof (CarController))]
public class TrafficAIControl :AIControlBase
{
	[Header ("Lane Following")]
	[Tooltip ("Look-ahead distance ke meters — car is point tak ka path target karke steer karta hai.")]
	public float lookAheadDistance = 6f;
	[Tooltip ("Lane endpoint se itni dur aate hi car next segment me jump kar jaata hai.")]
	public float waypointSnapDistance = 3f;
	[Tooltip ("Steering smoothing — kitna jaldi steering target tak pohnche.")]
	public float steerSensitivity = 4f;

	[Header ("Speed")]
	[Tooltip ("Traffic car ka cruise speed (km/h). Spawner ne set kiya to ye override ho jata hai.")]
	public float cruiseSpeedKmh = 40f;
	[Tooltip ("Acceleration responsiveness (jitna zyada, utni jaldi cruise speed tak pohnche).")]
	public float throttleSensitivity = 0.05f;

	[Header ("Stuck Detection")]
	[Tooltip ("Itne seconds tak car barely move kare to stuck maan ke despawn request ho jaata hai.")]
	public float stuckTimeThreshold = 4f;
	[Tooltip ("Stuck check window me itni dur se kam chala = stuck.")]
	public float stuckDistanceThreshold = 1.5f;
	[Tooltip ("Stuck hone par pehle itne seconds reverse karke nikalne ki koshish kare.")]
	public float unstuckReverseDuration = 1.4f;
	[Tooltip ("Reverse se nahi nikla to lane par itne meters aage clean pose par rakhe.")]
	public float unstuckRepositionAdvance = 25f;
	[Tooltip ("Itni recovery attempts ke baad spawner ko invisible respawn/despawn ke liye signal de.")]
	[Range (1, 5)] public int maxUnstuckAttempts = 2;
	[Tooltip ("Reverse recovery me steering ko itna clamp rakhe, taaki car zyada left-right na mare.")]
	[Range (0f, 1f)] public float reverseSteerLimit = 0.25f;

	[Header ("Traffic Awareness")]
	[Tooltip ("Aage wali car ko detect karne ki distance.")]
	public float obstacleLookAheadDistance = 18f;
	[Tooltip ("Obstacle detect ray/sphere ki width.")]
	public float obstacleDetectRadius = 1.8f;
	[Tooltip ("Overtake lane me switch karne se pehle itni distance clear honi chahiye.")]
	public float laneClearCheckDistance = 14f;
	[Tooltip ("Lane change attempts ke beech cooldown.")]
	public float laneChangeCooldown = 2f;
	[Tooltip ("Car ya obstacle ahead ho aur overtake possible na ho to speed itni multiply hogi.")]
	[Range (0.1f, 1f)] public float blockedSpeedMultiplier = 0.35f;
	[Tooltip ("Traffic obstacle detection layers. Default = Everything.")]
	public LayerMask trafficObstacleMask = ~0;
	[Tooltip ("Saamne stopped player car ho to traffic is distance par full stop karega.")]
	public float stoppedPlayerLookAheadDistance = 22f;
	[Tooltip ("Player car is speed se kam ho to stopped/blocking maani jayegi.")]
	public float stoppedPlayerSpeedThresholdKmh = 4f;

	[Header ("Pass-Through Obstacles")]
	[Tooltip ("Is tag wale objects traffic cars ke liye physical collider block nahi karenge.")]
	public string trafficPassThroughObstacleTag = "TrafficObstacle";
	[Tooltip ("Traffic car ke aas-paas itni radius me tagged colliders ke saath collision ignore set hota rahega.")]
	public float passThroughObstacleScanRadius = 80f;
	[Tooltip ("Tagged obstacle colliders ko kitne seconds me ek baar scan kare.")]
	public float passThroughObstacleScanInterval = 1f;

	// Path state — current segment + lane + direction. Spawner ye set karta hai.
	private TrafficWaypointCircuit m_Circuit;
	private int m_SegmentIndex;
	private int m_LaneIndex;
	private TrafficWaypointCircuit.LaneDirection m_Direction;

	private List<Vector3> m_PathPoints = new List<Vector3> ();
	private int m_NextPointIndex = 1;

	private CarController m_Car;
	private Collider[] m_OwnColliders;
	private readonly List<Collider> m_IgnoredPassThroughColliders = new List<Collider> ();

	// Stuck-detection state.
	private float m_StuckCheckTime;
	private Vector3 m_StuckCheckPos;
	private float m_UnstuckReverseUntil;
	private int m_UnstuckAttempts;
	private float m_NextLaneChangeTime;
	private float m_NextPassThroughScanTime;

	public bool RequestedDespawn { get; private set; }
	public int SegmentIndex { get { return m_SegmentIndex; } }
	public int LaneIndex { get { return m_LaneIndex; } }
	public TrafficWaypointCircuit.LaneDirection Direction { get { return m_Direction; } }

	/// <summary>
	/// Spawner is car ke spawn ke turant baad bulata hai. Path build karta hai.
	/// <paramref name="startNextPointIndex"/> = path me wo index jisko car target karega
	/// (spawner ne car ko jis location pe rakha hai uske aage wala point) — spawn-spread
	/// randomization ke liye useful.
	/// </summary>
	public void Initialize (TrafficWaypointCircuit circuit, int segmentIndex, int laneIndex, TrafficWaypointCircuit.LaneDirection direction, int startNextPointIndex = 1)
	{
		m_Circuit = circuit;
		m_SegmentIndex = segmentIndex;
		m_LaneIndex = laneIndex;
		m_Direction = direction;
		RequestedDespawn = false;
		RebuildPathForCurrentSegment ();
		if (startNextPointIndex >= 1 && startNextPointIndex < m_PathPoints.Count)
		{
			m_NextPointIndex = startNextPointIndex;
		}
		m_StuckCheckTime = Time.time;
		m_StuckCheckPos = transform.position;
		m_UnstuckReverseUntil = 0f;
		m_UnstuckAttempts = 0;
	}

	private void Awake ()
	{
		m_Car = GetComponent<CarController> ();
		m_OwnColliders = GetComponentsInChildren<Collider> ();
	}

	private void FixedUpdate ()
	{
		if (m_Circuit == null || m_PathPoints.Count < 2 || RequestedDespawn)
		{
			return;
		}

		UpdatePassThroughObstacleIgnores ();

		if (Time.time < m_UnstuckReverseUntil)
		{
			RunReverseRecovery ();
			return;
		}

		// Stuck check — agar window me car barely move kiya to despawn signal.
		if (Time.time - m_StuckCheckTime >= stuckTimeThreshold)
		{
			float moved = Vector3.Distance (transform.position, m_StuckCheckPos);
			if (moved < stuckDistanceThreshold)
			{
				HandleStuck ();
				return;
			}
			m_UnstuckAttempts = 0;
			m_StuckCheckTime = Time.time;
			m_StuckCheckPos = transform.position;
		}

		// Have we reached the end of the current segment? If so, advance.
		Vector3 finalPoint = m_PathPoints[m_PathPoints.Count - 1];
		if (Vector3.Distance (transform.position, finalPoint) <= waypointSnapDistance && m_NextPointIndex >= m_PathPoints.Count - 1)
		{
			if (!AdvanceToNextSegment ())
			{
				// Chain khatam — spawner ko despawn ka signal de do.
				RequestedDespawn = true;
				m_Car.UpdateControls (0f, 0f, true);
				return;
			}
		}

		// Skip path points that are already behind us.
		while (m_NextPointIndex < m_PathPoints.Count - 1)
		{
			Vector3 toNext = m_PathPoints[m_NextPointIndex] - transform.position;
			if (toNext.sqrMagnitude < waypointSnapDistance * waypointSnapDistance)
			{
				m_NextPointIndex++;
			}
			else
			{
				break;
			}
		}

		bool stoppedPlayerAhead = IsStoppedPlayerCarBlockingAhead ();
		bool blockedAhead = false;
		if (!stoppedPlayerAhead)
		{
			blockedAhead = IsTrafficBlockedAhead ();
			if (blockedAhead && TrySwitchToOvertakeLane ())
			{
				blockedAhead = false;
			}
		}

		// Steering target: point along the polyline ~ lookAheadDistance away.
		Vector3 target = PickLookAheadPoint ();
		Vector3 localTarget = transform.InverseTransformPoint (target);
		float steerAngleDeg = Mathf.Atan2 (localTarget.x, localTarget.z) * Mathf.Rad2Deg;
		float maxSteer = m_Car.GetCarConfig != null ? m_Car.GetCarConfig.MaxSteerAngle : 30f;
		float steerTarget = Mathf.Clamp (steerAngleDeg / maxSteer, -1f, 1f);
		Horizontal = Mathf.MoveTowards (Horizontal, steerTarget, Time.fixedDeltaTime * steerSensitivity);

		// Throttle: chase cruise speed. Speed limit zone enter hua to wahi.
		float desiredSpeed = HasLimit ? SpeedLimit : cruiseSpeedKmh;
		if (stoppedPlayerAhead)
		{
			desiredSpeed = 0f;
		}
		else if (blockedAhead)
		{
			desiredSpeed *= blockedSpeedMultiplier;
		}
		Vertical = stoppedPlayerAhead
			? (m_Car.SpeedInHour > 1f ? -1f : 0f)
			: Mathf.Clamp ((desiredSpeed - m_Car.SpeedInHour) * throttleSensitivity, -1f, 1f);

		Brake = stoppedPlayerAhead;
		m_Car.UpdateControls (Horizontal, Vertical, Brake);
	}

	private void RunReverseRecovery ()
	{
		Vector3 target = PickLookAheadPoint ();
		Vector3 localTarget = transform.InverseTransformPoint (target);
		float steerAngleDeg = Mathf.Atan2 (localTarget.x, localTarget.z) * Mathf.Rad2Deg;
		float maxSteer = m_Car.GetCarConfig != null ? m_Car.GetCarConfig.MaxSteerAngle : 30f;
		float steerTarget = Mathf.Clamp (-steerAngleDeg / maxSteer, -reverseSteerLimit, reverseSteerLimit);

		Horizontal = Mathf.MoveTowards (Horizontal, steerTarget, Time.fixedDeltaTime * steerSensitivity);
		Vertical = -0.45f;
		Brake = false;
		m_Car.UpdateControls (Horizontal, Vertical, Brake);

		if (Time.time + Time.fixedDeltaTime >= m_UnstuckReverseUntil)
		{
			ResetStuckWindow ();
		}
	}

	private void HandleStuck ()
	{
		m_UnstuckAttempts++;
		if (m_UnstuckAttempts == 1)
		{
			m_UnstuckReverseUntil = Time.time + Mathf.Max (0.1f, unstuckReverseDuration);
			RunReverseRecovery ();
			return;
		}

		if (m_UnstuckAttempts <= Mathf.Max (1, maxUnstuckAttempts) && TryRepositionOnLane ())
		{
			return;
		}

		RequestedDespawn = true;
		m_Car.UpdateControls (0f, 0f, true);
	}

	private void ResetStuckWindow ()
	{
		m_StuckCheckTime = Time.time;
		m_StuckCheckPos = transform.position;
	}

	private bool TryRepositionOnLane ()
	{
		float currentDistance;
		if (!TryGetClosestDistanceAlongPath (transform.position, out currentDistance))
		{
			return false;
		}

		Vector3 pos;
		Vector3 forward;
		int nextIdx;
		if (!TryGetPoseAtDistance (currentDistance + Mathf.Max (15f, unstuckRepositionAdvance), out pos, out forward, out nextIdx))
		{
			if (!AdvanceToNextSegment ())
			{
				return false;
			}
			if (!TryGetPoseAtDistance (Mathf.Min (2f, unstuckRepositionAdvance), out pos, out forward, out nextIdx))
			{
				return false;
			}
		}

		if (forward.sqrMagnitude < 0.01f)
		{
			return false;
		}

		forward.Normalize ();
		Quaternion rotation = Quaternion.LookRotation (forward, Vector3.up);
		Vector3 velocity = forward * Mathf.Min (cruiseSpeedKmh / 3.6f * 0.35f, 8f);

		m_Car.RB.velocity = Vector3.zero;
		m_Car.RB.angularVelocity = Vector3.zero;
		m_Car.RB.position = pos + Vector3.up * 0.35f;
		m_Car.RB.rotation = rotation;
		m_Car.RB.velocity = velocity;
		transform.SetPositionAndRotation (m_Car.RB.position, m_Car.RB.rotation);

		m_NextPointIndex = Mathf.Clamp (nextIdx, 1, m_PathPoints.Count - 1);
		Horizontal = 0f;
		Vertical = 0f;
		Brake = false;
		ResetStuckWindow ();
		return true;
	}

	private bool IsTrafficBlockedAhead ()
	{
		Vector3 origin = transform.position + Vector3.up * 0.8f;
		RaycastHit[] hits = Physics.SphereCastAll (
			origin,
			Mathf.Max (0.2f, obstacleDetectRadius),
			transform.forward,
			Mathf.Max (2f, obstacleLookAheadDistance),
			trafficObstacleMask,
			QueryTriggerInteraction.Ignore);

		for (int i = 0; i < hits.Length; i++)
		{
			Collider hitCollider = hits[i].collider;
			if (hitCollider == null || IsOwnCollider (hitCollider) || IsPassThroughObstacle (hitCollider))
			{
				continue;
			}
			CarController otherCar = hitCollider.GetComponentInParent<CarController> ();
			if (otherCar == null || otherCar == m_Car)
			{
				continue;
			}
			Vector3 toOther = otherCar.transform.position - transform.position;
			if (Vector3.Dot (transform.forward, toOther.normalized) < 0.35f)
			{
				continue;
			}
			return true;
		}
		return false;
	}

	private bool IsStoppedPlayerCarBlockingAhead ()
	{
		Vector3 origin = transform.position + Vector3.up * 0.8f;
		RaycastHit[] hits = Physics.SphereCastAll (
			origin,
			Mathf.Max (0.2f, obstacleDetectRadius),
			transform.forward,
			Mathf.Max (2f, stoppedPlayerLookAheadDistance),
			trafficObstacleMask,
			QueryTriggerInteraction.Ignore);

		for (int i = 0; i < hits.Length; i++)
		{
			Collider hitCollider = hits[i].collider;
			if (hitCollider == null || IsOwnCollider (hitCollider) || IsPassThroughObstacle (hitCollider))
			{
				continue;
			}
			CarController otherCar = hitCollider.GetComponentInParent<CarController> ();
			if (otherCar == null || otherCar == m_Car || otherCar.GetComponent<TrafficAIControl> () != null)
			{
				continue;
			}
			Vector3 toOther = otherCar.transform.position - transform.position;
			if (toOther.sqrMagnitude < 0.01f || Vector3.Dot (transform.forward, toOther.normalized) < 0.35f)
			{
				continue;
			}
			if (otherCar.SpeedInHour <= stoppedPlayerSpeedThresholdKmh)
			{
				return true;
			}
		}
		return false;
	}

	private bool TrySwitchToOvertakeLane ()
	{
		if (Time.time < m_NextLaneChangeTime || m_Circuit == null || m_SegmentIndex < 0 || m_SegmentIndex >= m_Circuit.Segments.Count)
		{
			return false;
		}

		TrafficWaypointCircuit.TrafficSegment segment = m_Circuit.Segments[m_SegmentIndex];
		if (segment == null || segment.lanes.Count < 2)
		{
			return false;
		}

		int left = m_LaneIndex - 1;
		int right = m_LaneIndex + 1;
		if (TrySwitchToLane (left) || TrySwitchToLane (right))
		{
			m_NextLaneChangeTime = Time.time + Mathf.Max (0.1f, laneChangeCooldown);
			ResetStuckWindow ();
			return true;
		}

		m_NextLaneChangeTime = Time.time + Mathf.Max (0.25f, laneChangeCooldown * 0.5f);
		return false;
	}

	private bool TrySwitchToLane (int candidateLane)
	{
		TrafficWaypointCircuit.TrafficLane lane;
		if (!m_Circuit.TryGetLane (m_SegmentIndex, candidateLane, out lane) || lane.direction != m_Direction)
		{
			return false;
		}

		List<Vector3> candidatePath = BuildTraversalForLane (m_SegmentIndex, candidateLane, lane);
		if (candidatePath == null || candidatePath.Count < 2)
		{
			return false;
		}

		float currentDistance;
		if (!TryGetClosestDistanceAlongPath (candidatePath, transform.position, out currentDistance))
		{
			return false;
		}

		Vector3 checkPos;
		Vector3 checkForward;
		int nextIdx;
		float checkDistance = currentDistance + Mathf.Max (4f, laneClearCheckDistance);
		if (!TryGetPoseAtDistance (candidatePath, checkDistance, out checkPos, out checkForward, out nextIdx))
		{
			return false;
		}
		if (!IsPathDirectionSafeForCurrentHeading (candidatePath, currentDistance))
		{
			return false;
		}

		if (!IsLanePointClear (checkPos))
		{
			return false;
		}

		m_LaneIndex = candidateLane;
		m_PathPoints = candidatePath;
		m_NextPointIndex = Mathf.Clamp (nextIdx, 1, m_PathPoints.Count - 1);
		return true;
	}

	private List<Vector3> BuildTraversalForLane (int segmentIndex, int laneIndex, TrafficWaypointCircuit.TrafficLane lane)
	{
		List<Vector3> raw = m_Circuit.BuildLanePoints (segmentIndex, laneIndex);
		if (raw == null || raw.Count < 2)
		{
			return raw;
		}
		if (lane.direction != TrafficWaypointCircuit.LaneDirection.Backward)
		{
			return raw;
		}

		List<Vector3> reversed = new List<Vector3> (raw.Count);
		for (int i = raw.Count - 1; i >= 0; i--)
		{
			reversed.Add (raw[i]);
		}
		return reversed;
	}

	private bool IsPathDirectionSafeForCurrentHeading (List<Vector3> path, float distanceAlongPath)
	{
		if (path == null || path.Count < 2)
		{
			return false;
		}

		Vector3 pos;
		Vector3 forward;
		int nextIdx;
		if (!TryGetPoseAtDistance (path, distanceAlongPath + 2f, out pos, out forward, out nextIdx))
		{
			forward = path[1] - path[0];
		}
		if (forward.sqrMagnitude < 0.01f)
		{
			return false;
		}

		float alignment = Vector3.Dot (transform.forward, forward.normalized);
		return alignment > 0.15f;
	}

	private bool IsLanePointClear (Vector3 worldPos)
	{
		Collider[] hits = Physics.OverlapSphere (
			worldPos + Vector3.up * 0.8f,
			Mathf.Max (2f, obstacleDetectRadius * 1.3f),
			trafficObstacleMask,
			QueryTriggerInteraction.Ignore);

		for (int i = 0; i < hits.Length; i++)
		{
			Collider hitCollider = hits[i];
			if (hitCollider == null || IsOwnCollider (hitCollider) || IsPassThroughObstacle (hitCollider))
			{
				continue;
			}
			CarController otherCar = hitCollider.GetComponentInParent<CarController> ();
			if (otherCar != null && otherCar != m_Car)
			{
				return false;
			}
		}
		return true;
	}

	private bool IsOwnCollider (Collider col)
	{
		if (m_OwnColliders == null)
		{
			return false;
		}
		for (int i = 0; i < m_OwnColliders.Length; i++)
		{
			if (m_OwnColliders[i] == col)
			{
				return true;
			}
		}
		return false;
	}

	private void UpdatePassThroughObstacleIgnores ()
	{
		if (Time.time < m_NextPassThroughScanTime || m_OwnColliders == null || string.IsNullOrEmpty (trafficPassThroughObstacleTag))
		{
			return;
		}
		m_NextPassThroughScanTime = Time.time + Mathf.Max (0.1f, passThroughObstacleScanInterval);

		Collider[] nearby = Physics.OverlapSphere (
			transform.position,
			Mathf.Max (1f, passThroughObstacleScanRadius),
			~0,
			QueryTriggerInteraction.Ignore);

		for (int i = 0; i < nearby.Length; i++)
		{
			Collider obstacle = nearby[i];
			if (obstacle == null || IsOwnCollider (obstacle) || !IsPassThroughObstacle (obstacle) ||
				m_IgnoredPassThroughColliders.Contains (obstacle))
			{
				continue;
			}

			for (int c = 0; c < m_OwnColliders.Length; c++)
			{
				Collider own = m_OwnColliders[c];
				if (own != null)
				{
					Physics.IgnoreCollision (own, obstacle, true);
				}
			}
			m_IgnoredPassThroughColliders.Add (obstacle);
		}
	}

	private bool IsPassThroughObstacle (Collider col)
	{
		if (col == null || string.IsNullOrEmpty (trafficPassThroughObstacleTag))
		{
			return false;
		}
		Transform t = col.transform;
		while (t != null)
		{
			if (t.gameObject.tag == trafficPassThroughObstacleTag)
			{
				return true;
			}
			t = t.parent;
		}
		return false;
	}

	private Vector3 PickLookAheadPoint ()
	{
		// Walk forward from the current cursor until we accumulate lookAheadDistance,
		// or hit the end of the path. Returns interpolated position.
		Vector3 cursor = transform.position;
		float remaining = lookAheadDistance;
		int i = m_NextPointIndex;
		while (i < m_PathPoints.Count)
		{
			Vector3 seg = m_PathPoints[i] - cursor;
			float segLen = seg.magnitude;
			if (segLen >= remaining)
			{
				return cursor + (seg / segLen) * remaining;
			}
			remaining -= segLen;
			cursor = m_PathPoints[i];
			i++;
		}
		return m_PathPoints[m_PathPoints.Count - 1];
	}

	private bool TryGetClosestDistanceAlongPath (Vector3 worldPos, out float distanceAlongPath)
	{
		return TryGetClosestDistanceAlongPath (m_PathPoints, worldPos, out distanceAlongPath);
	}

	private bool TryGetClosestDistanceAlongPath (List<Vector3> path, Vector3 worldPos, out float distanceAlongPath)
	{
		distanceAlongPath = 0f;
		if (path == null || path.Count < 2)
		{
			return false;
		}

		float bestDistSq = float.PositiveInfinity;
		float accumulated = 0f;
		float bestAlong = 0f;
		for (int i = 0; i < path.Count - 1; i++)
		{
			Vector3 a = path[i];
			Vector3 b = path[i + 1];
			Vector3 ab = b - a;
			float lenSq = ab.sqrMagnitude;
			if (lenSq < 0.0001f)
			{
				continue;
			}
			float t = Mathf.Clamp01 (Vector3.Dot (worldPos - a, ab) / lenSq);
			Vector3 closest = a + ab * t;
			float distSq = (worldPos - closest).sqrMagnitude;
			float len = Mathf.Sqrt (lenSq);
			if (distSq < bestDistSq)
			{
				bestDistSq = distSq;
				bestAlong = accumulated + len * t;
			}
			accumulated += len;
		}

		if (float.IsInfinity (bestDistSq))
		{
			return false;
		}
		distanceAlongPath = bestAlong;
		return true;
	}

	private bool TryGetPoseAtDistance (float targetDistance, out Vector3 pos, out Vector3 forward, out int nextIdx)
	{
		return TryGetPoseAtDistance (m_PathPoints, targetDistance, out pos, out forward, out nextIdx);
	}

	private bool TryGetPoseAtDistance (List<Vector3> path, float targetDistance, out Vector3 pos, out Vector3 forward, out int nextIdx)
	{
		pos = Vector3.zero;
		forward = Vector3.forward;
		nextIdx = 1;
		if (path == null || path.Count < 2)
		{
			return false;
		}

		float target = Mathf.Max (0f, targetDistance);
		float accumulated = 0f;
		for (int i = 0; i < path.Count - 1; i++)
		{
			Vector3 a = path[i];
			Vector3 b = path[i + 1];
			Vector3 ab = b - a;
			float len = ab.magnitude;
			if (len < 0.0001f)
			{
				continue;
			}
			if (accumulated + len >= target)
			{
				float t = Mathf.Clamp01 ((target - accumulated) / len);
				pos = Vector3.Lerp (a, b, t);
				forward = ab;
				nextIdx = i + 1;
				return true;
			}
			accumulated += len;
		}
		return false;
	}

	private bool AdvanceToNextSegment ()
	{
		int nextSegment = (m_Direction == TrafficWaypointCircuit.LaneDirection.Forward)
			? m_SegmentIndex + 1
			: m_SegmentIndex - 1;

		if (nextSegment < 0 || nextSegment >= m_Circuit.SegmentCount)
		{
			return false;
		}
		TrafficWaypointCircuit.TrafficSegment nextSeg = m_Circuit.Segments[nextSegment];
		if (nextSeg == null || nextSeg.lanes.Count == 0)
		{
			return false;
		}

		// Pick the lane in the NEW segment whose entry point is nearest to where we
		// currently are — handles cases where lane counts differ across segments OR
		// where the user wants the car to smoothly slide into the closest available
		// lane instead of teleporting to the matching index.
		int bestLane = 0;
		float bestDistSq = float.PositiveInfinity;
		for (int l = 0; l < nextSeg.lanes.Count; l++)
		{
			TrafficWaypointCircuit.TrafficLane laneL = nextSeg.lanes[l];
			if (laneL == null || laneL.direction != m_Direction)
			{
				continue;
			}
			List<Vector3> candidatePath = BuildTraversalForLane (nextSegment, l, laneL);
			if (!IsPathDirectionSafeForCurrentHeading (candidatePath, 0f))
			{
				continue;
			}
			Vector3 entry = (m_Direction == TrafficWaypointCircuit.LaneDirection.Forward)
				? m_Circuit.GetMainConnectionPoint (nextSegment, laneL.startT)
				: m_Circuit.GetMainConnectionPoint (nextSegment + 1, laneL.endT);
			float d = (entry - transform.position).sqrMagnitude;
			if (d < bestDistSq)
			{
				bestDistSq = d;
				bestLane = l;
			}
		}
		if (float.IsInfinity (bestDistSq))
		{
			return false;
		}

		m_SegmentIndex = nextSegment;
		m_LaneIndex = bestLane;
		RebuildPathForCurrentSegment ();
		return true;
	}

	private void RebuildPathForCurrentSegment ()
	{
		m_PathPoints.Clear ();
		if (m_Circuit == null)
		{
			return;
		}
		List<Vector3> raw = m_Circuit.BuildLanePoints (m_SegmentIndex, m_LaneIndex);
		if (raw == null || raw.Count == 0)
		{
			return;
		}
		// Backward direction = traverse the polyline in reverse.
		if (m_Direction == TrafficWaypointCircuit.LaneDirection.Backward)
		{
			for (int i = raw.Count - 1; i >= 0; i--)
			{
				m_PathPoints.Add (raw[i]);
			}
		}
		else
		{
			m_PathPoints.AddRange (raw);
		}
		m_NextPointIndex = 1;
	}

	private void OnDrawGizmosSelected ()
	{
		if (m_PathPoints == null || m_PathPoints.Count < 2)
		{
			return;
		}
		Gizmos.color = Color.cyan;
		for (int i = 0; i < m_PathPoints.Count - 1; i++)
		{
			Gizmos.DrawLine (m_PathPoints[i], m_PathPoints[i + 1]);
		}
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere (PickLookAheadPoint (), 0.4f);
	}
}
