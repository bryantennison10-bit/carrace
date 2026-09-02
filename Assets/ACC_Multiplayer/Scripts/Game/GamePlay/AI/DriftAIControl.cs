using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// AI for drift regime.
/// </summary>
public class DriftAIControl :AIControlBase
{
	[Header("AI Power-Up Settings")]
	[SerializeField] private float autoUsePowerUpDelay = 5f; // Auto-use power-up after this many seconds
	
	[Header("Individual Speed Profile")]
	[SerializeField] private float minSpeedMultiplier = 0.88f; // Slowest AI car speed factor
	[SerializeField] private float maxSpeedMultiplier = 1.15f; // Fastest AI car speed factor
	private float individualSpeedMultiplier = 1f;            // Assigned randomly in Start()

	[Header("AI Racing Line Variation")]
	[SerializeField] private float lateralOffset = 0f; // Offset from center: negative=left, 0=center, positive=right
	[SerializeField] private float maxLateralOffset = 8f; // Maximum offset range for randomization
	[SerializeField] private bool randomizeLateralOffset = true; // Randomize racing line on start
	
	[Header("AI Spacing Control")]
	[SerializeField] private bool maintainCarSpacing = true; // Keep distance from car ahead
	[SerializeField] private float minSpacingDistance = 15f; // Minimum distance to maintain
	[SerializeField] private float spacingCheckDistance = 30f; // How far ahead to check
	[SerializeField] private float spacingBrakeMultiplier = 0.5f; // How much to slow down when too close

	[Header("Overtaking")]
	[SerializeField] private bool enableOvertaking = true;
	[Tooltip("Sideways shift (track units) applied to steer around a car ahead")]
	[SerializeField] private float overtakeLateralShift = 5f;

	[Header("Race Start Behavior")]
	[Tooltip("Seconds after race start during which steering is blended from straight to normal")]
	[SerializeField] private float raceStartStraightDuration = 2.5f;

	[Header("Rubber Band - Behind Player (Boost)")]
	[SerializeField] private bool useRubberBanding = true;
	[SerializeField] private float rubberBandBoostStartGap = 12f;      // Car is this much BEHIND player → boost begins
	[SerializeField] private float rubberBandBoostMaxGap = 80f;        // Full boost at this distance behind
	[SerializeField] private float rubberBandBoostMultiplier = 1.55f;  // Max speed multiplier when far behind

	[Header("Rubber Band - Ahead of Player (Free Zone)")]
	[Tooltip("Cars can freely run ahead up to this distance - no slowdown at all")]
	[SerializeField] private float freeAheadZone = 160f;              // Cars ahead by less than this = FULL SPEED, no penalty
	[Tooltip("Slowdown ramps from freeAheadZone to slowdownMaxGap")]
	[SerializeField] private float slowdownMaxGap = 280f;             // Beyond this → max slowdown applied
	[SerializeField] private float rubberBandSlowdownMultiplier = 0.75f; // Min speed factor when excessively far ahead

	[Header("AI vs AI Rubber Banding")]
	[SerializeField] private bool useAIvsAIRubberBand = true;
	[SerializeField] private float aiBoostStartGap = 15f;             // AI is this much behind leader → boost
	[SerializeField] private float aiRubberBandMaxGap = 100f;         // Full boost at this gap
	[SerializeField] private float aiRubberBandBoost = 1.28f;         // Max boost for lagging AI
	[SerializeField] private float aiFreeAheadZone = 120f;            // Leader free zone - no AI-vs-AI slowdown
	[SerializeField] private float aiSlowdownMaxGap = 220f;           // Beyond this leader eases off fully
	[SerializeField] private float aiRubberBandSlow = 0.84f;          // Leader min speed factor

	[Header("Curve Braking")]
	[SerializeField] private bool enableCurveBraking = true;
	[Tooltip("How far ahead (track units) to sample upcoming direction for curve detection")]
	[SerializeField] private float curveLookAheadDistance = 25f;
	[Tooltip("Curve angle (degrees) below which no braking is applied")]
	[SerializeField] private float curveAngleThreshold = 12f;
	[Tooltip("Curve angle (degrees) at which maximum braking is applied")]
	[SerializeField] private float curveMaxAngle = 55f;
	[Tooltip("Speed multiplier at the tightest curves (0 = stop, 1 = no effect)")]
	[Range(0.3f, 1.0f)]
	[SerializeField] private float curveMinSpeedFactor = 0.55f;

	[Header("AI Brake Light Visuals")]
	[SerializeField] private bool enableAiBrakeLights = true;
	[Tooltip("AI brake lights turn on when desired speed is this many KPH below current speed")]
	[SerializeField] private float brakeLightSpeedGap = 3f;
	[Tooltip("Curve/spacing slowdown factor below this value can trigger brake lights")]
	[SerializeField] [Range(0.3f, 1f)] private float brakeLightSlowdownFactor = 0.92f;
	[SerializeField] private Vector2 brakeLightOnTimeRange = new Vector2(0.25f, 0.75f);
	[SerializeField] private Vector2 brakeLightOffTimeRange = new Vector2(0.15f, 0.45f);

	[Header("End Race Slowdown (Finish Line Approach)")]
	[Tooltip("Gradually slow AI cars as they near the finish line on the last lap - full speed at start, max slowdown at line")]
	[SerializeField] private bool enableEndRaceSlowdown = true;
	[SerializeField] [Range(0.5f, 1.0f)] private float endRaceSpeedMultiplier = 0.78f;  // AI speed factor right at the finish line
	[Tooltip("Distance from finish line at which slowdown begins (track distance units)")]
	[SerializeField] private float endRaceSlowdownStartDistance = 180f;
	
	private PowerUpSystem powerUpSystem;
	private CarController[] allCars;

	// --- Cached per-interval values to avoid per-FixedUpdate work ---
	private CarController cachedLeader = null;
	private float leaderCacheTime = -999f;
	private const float LeaderCacheInterval = 0.5f;   // Refresh leader every 0.5 s

	private float cachedSpacingFactor = 1f;
	private float spacingCacheTime = -999f;
	private const float SpacingCacheInterval = 0.1f;  // Refresh raycast every 0.1 s

	private float raceStartTime = -1f;        // Time when race first started (for straight-start logic)
	private float overtakeTargetOffset = 0f;  // Desired lateral offset to steer around car ahead
	private float overtakeSideOffset = 0f;    // Smoothly interpolated value applied to TargetPoint
	private float brakeLightUntilTime = -1f;
	private float nextBrakeLightDecisionTime = -1f;
	
	GameBalance.RegimeSettings.AiConfig AiConfig;
	float MaxSpeed { get { return AiConfig.MaxSpeed; } }
	float MinSpeed { get { return AiConfig.MinSpeed; } }
	private float AccelSensitivity { get { return AiConfig.AccelSensitivity; } }
	private float BrakeSensitivity { get { return AiConfig.BrakeSensitivity; } }
	private float ReverceWaitTime { get { return AiConfig.ReverceWaitTime; } }
	private float ReverceTime { get { return AiConfig.ReverceTime; } }
	private float BetweenReverceTimeForReset { get { return AiConfig.BetweenReverceTimeForReset; } }

	float LookAheadForTargetOffset1 { get { return AiConfig.OffsetToFirstTargetPoint; } }
	float LookAheadForTargetFactor1 { get { return AiConfig.SpeedFactorToFirstTargetPoint; } }
	float LookAheadForTargetOffset2 { get { return AiConfig.OffsetToSecondTargetPoint; } } 
	float LookAheadForTargetFactor2 { get { return AiConfig.SpeedFactorToSecondTargetPoint; } }
	float LookAngleSppedFactor { get { return AiConfig.LookAngleSppedFactor; } }
	float SetSteerAngleSensitivity { get { return AiConfig.SetSteerAngleSensitivity; } }

	private CarController Car;
	private bool Reverse;
	private float ReverseTimer = 0;
	private float PrevSpeed = 0;
	private float LastReverceTime;

	public float TargetDist { get; private set; }
	public Vector3 TargetPoint { get; private set; }
	public WaypointCircuit.RoutePoint TargetPoint1 { get; private set; }
	public WaypointCircuit.RoutePoint TargetPoint2 { get; private set; }

	private PositioningCar PositioningCar { get { return Car.PositioningCar; } }
	private Rigidbody RB { get { return Car.RB; } }
	// Use the circuit this car is physically on (supports dual-route tracks)
	private WaypointCircuit Circuit { get { return PositioningCar != null ? PositioningCar.ActiveCircuit : PositioningSystem.PositioningAndAiPath; } }

	// Static counter so AI cars are distributed evenly across routes at spawn
	private static int s_aiRouteCounter = 0;
	public static void ResetRouteCounter () { s_aiRouteCounter = 0; }

	private void Start ()
	{
		Car = GetComponent<CarController> ();
		AiConfig = WorldLoading.RegimeSettings.GetAiConfig;

		// Distribute AI cars across routes: odd-numbered AIs go to the alternate route
		var altCircuit = PositioningSystem.AlternatePositioningRoute;
		if (altCircuit != null)
		{
			int myIndex = s_aiRouteCounter++;
			if (myIndex % 2 == 1)   // every other AI → alternate route
			{
				Car.PositioningCar.SetInitialCircuit (altCircuit);
				Debug.Log ($"[DriftAI] {name} assigned to ALTERNATE route");
			}
		}

		// Assign unique speed profile so cars naturally spread out
		individualSpeedMultiplier = Random.Range(minSpeedMultiplier, maxSpeedMultiplier);

		// Cache all car references (used for AI-vs-AI rubber banding)
		// Delay this slightly so all cars are spawned first
		StartCoroutine(CacheAllCarsDelayed());
		
		// Randomize racing line for variety - some AI go left, some right, some center
		if (randomizeLateralOffset)
		{
			lateralOffset = Random.Range(-maxLateralOffset, maxLateralOffset);
		}
		
		// Get PowerUpSystem component
		powerUpSystem = GetComponent<PowerUpSystem>();
		
		if (powerUpSystem != null)
		{
			// Subscribe to power-up collection event
			powerUpSystem.PowerUpCollectedEvent += OnPowerUpCollected;
		}
		else
		{
			Debug.LogWarning($"[DriftAIControl {name}] PowerUpSystem not found!");
		}
	}
	
	private IEnumerator CacheAllCarsDelayed()
	{
		// Wait one frame so all cars are initialised
		yield return null;
		allCars = FindObjectsOfType<CarController>();
	}

	private void OnDestroy()
	{
		// Unsubscribe from events
		if (powerUpSystem != null)
		{
			powerUpSystem.PowerUpCollectedEvent -= OnPowerUpCollected;
		}
	}
	
	/// <summary>
	/// Called when AI collects a power-up - starts auto-use timer
	/// </summary>
	private void OnPowerUpCollected(PowerUpType type, int count)
	{
		StartCoroutine(AutoUsePowerUpAfterDelay());
	}
	
	/// <summary>
	/// Auto-use power-up after delay
	/// </summary>
	private IEnumerator AutoUsePowerUpAfterDelay()
	{
		yield return new WaitForSeconds(autoUsePowerUpDelay);
		
		if (powerUpSystem == null)
		{
			Debug.LogError($"[DriftAIControl {name}] PowerUpSystem is NULL!");
			yield break;
		}
		
		if (powerUpSystem.GetPowerUpCount() > 0)
		{
			powerUpSystem.UsePowerUp();
		}
	}

	private void FixedUpdate ()
	{
		if (!GameController.RaceIsStarted)
			return;
		if (Reverse)
		{
			ReverseMove ();
		}
		else
		{
			ForwardMove ();
		}
	}

	/// <summary>
	/// All behavior of bots is defined in this method.
	/// The target point is the point between two points calculated from the parameters from AIConfig.
	/// The acceleration is calculated from the angle of the car to the target point.
	/// </summary>
	private void ForwardMove ()
	{
		// Capture exact race start time on the very first frame
		if (raceStartTime < 0f)
			raceStartTime = Time.time;

		var angleFactor = (Car.VelocityAngle.Abs () / 55).Clamp ();
		// Use raw active-circuit distance scaled back from ProgressDistance so look-ahead works
		// on the correct circuit (main or alternate).
		float mainLen = PositioningSystem.PositioningAndAiPath.Length;
		float activeLen = Circuit.Length;
		float activeDistNow = PositioningCar.ProgressDistance * (activeLen / mainLen);
		TargetPoint1 = Circuit.GetRoutePoint (activeDistNow + LookAheadForTargetOffset1 + (LookAheadForTargetFactor1 * Car.CurrentSpeed));
		TargetPoint2 = Circuit.GetRoutePoint (activeDistNow + LookAheadForTargetOffset2 + (LookAheadForTargetFactor2 * Car.CurrentSpeed));
		TargetPoint = (TargetPoint1.position + TargetPoint2.position) * 0.5f;
		
		// Apply lateral offset to create different racing lines (left/center/right)
		if (lateralOffset != 0)
		{
			Vector3 trackDirection = (TargetPoint2.direction).normalized;
			Vector3 lateralDirection = Vector3.Cross(trackDirection, Vector3.up).normalized;
			TargetPoint += lateralDirection * lateralOffset;
		}

		// Smooth and apply overtaking lateral offset to steer around car ahead
		if (enableOvertaking)
		{
			overtakeSideOffset = Mathf.MoveTowards(overtakeSideOffset, overtakeTargetOffset, Time.fixedDeltaTime * 6f);
			if (Mathf.Abs(overtakeSideOffset) > 0.05f)
			{
				Vector3 trackDir = (TargetPoint2.direction).normalized;
				Vector3 latDir = Vector3.Cross(trackDir, Vector3.up).normalized;
				TargetPoint += latDir * overtakeSideOffset;
			}
		}

		var angleToTargetPoint = Vector3.SignedAngle (Vector3.forward,
													transform.InverseTransformPoint (TargetPoint),
													Vector3.up).AbsClamp (0, LookAngleSppedFactor);

		float desiredSpeed = 0;

		if (HasLimit)
		{
			desiredSpeed = SpeedLimit;
		}
		else
		{
			desiredSpeed = (1 - (angleToTargetPoint / LookAngleSppedFactor)).AbsClamp ();
			desiredSpeed = desiredSpeed * (MaxSpeed - MinSpeed) + MinSpeed;
			desiredSpeed = desiredSpeed.Clamp (MinSpeed, MaxSpeed);
		}

		desiredSpeed = ApplyRubberBanding (desiredSpeed);
		
		// Check for cars ahead and maintain spacing
		float spacingFactor = 1f;
		if (maintainCarSpacing)
		{
			spacingFactor = CheckCarSpacing();
			desiredSpeed *= spacingFactor;
		}

		// Slow down on upcoming curves to prevent wall crashes
		float curveFactor = 1f;
		if (enableCurveBraking)
		{
			curveFactor = GetCurveBrakingFactor();
			desiredSpeed *= curveFactor;
		}

		// Acceleration and brake logic
		float accelBrakeSensitivity = (desiredSpeed < Car.SpeedInHour) ? BrakeSensitivity : AccelSensitivity;

		if (NeedBrake)
		{
			Vertical = ((desiredSpeed - Car.SpeedInHour) * accelBrakeSensitivity).Clamp (-1, 1);
		} 
		else
		{
			Vertical = ((desiredSpeed - Car.SpeedInHour) * accelBrakeSensitivity).Clamp (0, 1);
		}

		UpdateBrakeLightState(desiredSpeed, spacingFactor, curveFactor);

		//Steer angle logic
		Vector3 localTarget = transform.InverseTransformPoint (TargetPoint);
		float targetAngle = Mathf.Atan2 (localTarget.x, localTarget.z) * Mathf.Rad2Deg;
		float steerTarget = (targetAngle / Car.GetCarConfig.MaxSteerAngle).Clamp (-1, 1);

		// At race start, blend from straight (0) to normal steering to prevent sudden sharp turns
		float timeSinceStart = Time.time - raceStartTime;
		if (raceStartTime >= 0f && timeSinceStart < raceStartStraightDuration)
		{
			float blendFactor = Mathf.SmoothStep(0f, 1f, timeSinceStart / raceStartStraightDuration);
			steerTarget = Mathf.Lerp(0f, steerTarget, blendFactor);
		}

		Horizontal = Mathf.MoveTowards (Horizontal, steerTarget, Time.deltaTime * SetSteerAngleSensitivity);

		//Apply controls to a controlled car
		Car.UpdateControls (Horizontal, Vertical, false);

		//Reverse logic
		var deltaSpeed = Mathf.Abs (Car.SpeedInHour - PrevSpeed);
		if (Vertical > 0.1f && deltaSpeed < 1 && Car.SpeedInHour < 10)
		{
			if (ReverseTimer < ReverceWaitTime)
			{
				ReverseTimer += Time.fixedDeltaTime;
			}
			else if (Time.time - LastReverceTime <= BetweenReverceTimeForReset)
			{
				Horizontal = 0;
				Vertical = 0;
				Car.ResetPosition ();
				ReverseTimer = 0;
			}
			else
			{
				Horizontal = -Horizontal;
				Vertical = -Vertical;
				ReverseTimer = 0;
				Reverse = true;
			}
		}
		else
		{
			ReverseTimer = 0;
		}
	}

	/// <summary>
	/// Returns the car with the highest ProgressDistance among all other cars.
	/// Cached every LeaderCacheInterval seconds to avoid per-FixedUpdate linear search.
	/// </summary>
	private CarController GetRaceLeader()
	{
		if (allCars == null || allCars.Length == 0)
			return null;

		// Return cached result unless the interval has elapsed
		if (Time.time - leaderCacheTime < LeaderCacheInterval)
			return cachedLeader;

		leaderCacheTime = Time.time;
		cachedLeader = null;
		float maxProgress = float.MinValue;
		foreach (var c in allCars)
		{
			if (c == null || c == Car) continue;
			float prog = c.PositioningCar.ProgressDistance;
			if (prog > maxProgress)
			{
				maxProgress = prog;
				cachedLeader = c;
			}
		}
		return cachedLeader;
	}

	private float ApplyRubberBanding (float desiredSpeed)
	{
		// Apply this car's individual speed multiplier first (creates natural spread)
		desiredSpeed *= individualSpeedMultiplier;

		if (!useRubberBanding && !useAIvsAIRubberBand)
			return desiredSpeed;

		float trackLength = PositioningSystem.PositioningAndAiPath.Length * PositioningSystem.LapsCount;
		if (trackLength <= 0.1f)
			return desiredSpeed;

		// ── 1. Rubber band vs player ─────────────────────────────────────────────
		// gap > 0  → this car is BEHIND player   → boost
		// gap < 0  → this car is AHEAD of player → free zone first, then gradual slowdown
		if (useRubberBanding)
		{
			var playerCar = GameController.PlayerCar;
			if (playerCar != null && playerCar != Car)
			{
				// positive gap = player is ahead (this car behind)
				// negative gap = this car is ahead of player
				float gap = playerCar.PositioningCar.ProgressDistance - PositioningCar.ProgressDistance;
				gap = Mathf.Repeat (gap + (trackLength * 0.5f), trackLength) - (trackLength * 0.5f);

				if (gap > rubberBandBoostStartGap)
				{
					// Car is BEHIND player → apply boost
					float t = Mathf.SmoothStep (0f, 1f, Mathf.Clamp01 (Mathf.InverseLerp (rubberBandBoostStartGap, rubberBandBoostMaxGap, gap)));
					desiredSpeed = Mathf.Clamp (desiredSpeed * Mathf.Lerp (1f, rubberBandBoostMultiplier, t),
						MinSpeed, MaxSpeed * rubberBandBoostMultiplier);
				}
				else if (gap < -freeAheadZone)
				{
					// Car is AHEAD of player and HAS exceeded the free zone → gradual slowdown
					// Within freeAheadZone: no penalty at all (cars can race freely ahead)
					float aheadDist = -gap; // positive distance ahead
					float t = Mathf.SmoothStep (0f, 1f, Mathf.Clamp01 (Mathf.InverseLerp (freeAheadZone, slowdownMaxGap, aheadDist)));
					desiredSpeed = Mathf.Clamp (desiredSpeed * Mathf.Lerp (1f, rubberBandSlowdownMultiplier, t),
						MinSpeed * rubberBandSlowdownMultiplier, MaxSpeed);
				}
				// else: car is within the free zone ([-freeAheadZone, +rubberBandBoostStartGap]) → no effect
			}
		}

		// ── 2. Rubber band vs race leader (AI vs AI) ─────────────────────────────
		// Same free-zone logic so leader can run freely before easing off
		if (useAIvsAIRubberBand)
		{
			CarController leader = GetRaceLeader();
			if (leader != null)
			{
				// positive = leader is ahead (this car behind) → boost
				// negative = this car is the leader / further ahead
				float gapToLeader = leader.PositioningCar.ProgressDistance - PositioningCar.ProgressDistance;
				gapToLeader = Mathf.Repeat (gapToLeader + (trackLength * 0.5f), trackLength) - (trackLength * 0.5f);

				if (gapToLeader > aiBoostStartGap)
				{
					// This car is behind leader → boost to close the gap
					float t = Mathf.SmoothStep (0f, 1f, Mathf.Clamp01 (Mathf.InverseLerp (aiBoostStartGap, aiRubberBandMaxGap, gapToLeader)));
					desiredSpeed = Mathf.Clamp (desiredSpeed * Mathf.Lerp (1f, aiRubberBandBoost, t),
						MinSpeed, MaxSpeed * aiRubberBandBoost);
				}
				else if (gapToLeader < -aiFreeAheadZone)
				{
					// This car IS the furthest ahead and has gone beyond free zone → ease off
					float aheadDist = -gapToLeader;
					float t = Mathf.SmoothStep (0f, 1f, Mathf.Clamp01 (Mathf.InverseLerp (aiFreeAheadZone, aiSlowdownMaxGap, aheadDist)));
					desiredSpeed = Mathf.Clamp (desiredSpeed * Mathf.Lerp (1f, aiRubberBandSlow, t),
						MinSpeed * aiRubberBandSlow, MaxSpeed);
				}
				// else: within free zone → no penalty
			}
		}

		// ── 3. End-race finish-line approach slowdown ────────────────────────────
		// AI cars run at full speed the whole last lap.
		// Slowdown kicks in only when THIS car is within endRaceSlowdownStartDistance
		// of the finish line, ramping smoothly from 1.0 → endRaceSpeedMultiplier.
		if (enableEndRaceSlowdown)
		{
			bool isLastLap = PositioningCar.CurrentLap >= PositioningSystem.LapsCount;
			if (isLastLap)
			{
				float lapLength    = PositioningSystem.PositioningAndAiPath.Length;
				float totalRaceDist = lapLength * PositioningSystem.LapsCount;
				float remaining    = totalRaceDist - PositioningCar.ProgressDistance;

				if (remaining <= endRaceSlowdownStartDistance && endRaceSlowdownStartDistance > 0f)
				{
					// t = 0 at slowdown start, t = 1 right at finish line
					float t = Mathf.SmoothStep (0f, 1f,
						1f - Mathf.Clamp01 (remaining / endRaceSlowdownStartDistance));
					float slowFactor = Mathf.Lerp (1f, endRaceSpeedMultiplier, t);
					desiredSpeed *= slowFactor;
				}
			}
		}

		return desiredSpeed;
	}

	/// <summary>
	/// Samples upcoming track direction to detect curve sharpness and returns a speed multiplier.
	/// Returns 1.0 on straights, down to curveMinSpeedFactor on tight curves.
	/// </summary>
	private float GetCurveBrakingFactor()
	{
		float mainLen = PositioningSystem.PositioningAndAiPath.Length;
		float activeLen = Circuit.Length;
		float activeDist = PositioningCar.ProgressDistance * (activeLen / mainLen);

		// Sample two direction vectors ahead to measure how sharply the road turns
		var ptNear = Circuit.GetRoutePoint(activeDist + curveLookAheadDistance);
		var ptFar  = Circuit.GetRoutePoint(activeDist + curveLookAheadDistance * 2f);

		float curveAngle = Vector3.Angle(ptNear.direction, ptFar.direction);

		if (curveAngle <= curveAngleThreshold)
			return 1f;

		float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
			Mathf.InverseLerp(curveAngleThreshold, curveMaxAngle, curveAngle)));
		return Mathf.Lerp(1f, curveMinSpeedFactor, t);
	}

	private void ReverseMove ()
	{
		Brake = false;

		var deltaSpeed = Mathf.Abs (Car.SpeedInHour - PrevSpeed);
		if (ReverseTimer < ReverceTime)
		{
			ReverseTimer += Time.fixedDeltaTime;
			Car.UpdateControls (Horizontal, Vertical, false);
		}
		else
		{
			LastReverceTime = Time.time;
			ReverseTimer = 0;
			Reverse = false;
		}
	}

	private void UpdateBrakeLightState(float desiredSpeed, float spacingFactor, float curveFactor)
	{
		if (!enableAiBrakeLights)
		{
			Brake = false;
			return;
		}

		if (Time.time < brakeLightUntilTime)
		{
			Brake = true;
			return;
		}

		if (Time.time < nextBrakeLightDecisionTime)
		{
			Brake = false;
			return;
		}

		bool wantsToSlowDown = Car.SpeedInHour - desiredSpeed > brakeLightSpeedGap;
		bool slowdownZone = NeedBrake || spacingFactor < brakeLightSlowdownFactor || curveFactor < brakeLightSlowdownFactor;

		if (wantsToSlowDown && slowdownZone && Car.CarDirection >= 0)
		{
			Brake = true;
			brakeLightUntilTime = Time.time + Random.Range(brakeLightOnTimeRange.x, brakeLightOnTimeRange.y);
			nextBrakeLightDecisionTime = brakeLightUntilTime + Random.Range(brakeLightOffTimeRange.x, brakeLightOffTimeRange.y);
		}
		else
		{
			Brake = false;
			nextBrakeLightDecisionTime = Time.time + Random.Range(brakeLightOffTimeRange.x, brakeLightOffTimeRange.y);
		}
	}
	
	/// <summary>
	/// Check for cars ahead and return speed adjustment factor.
	/// Caches the raycast result for SpacingCacheInterval seconds to avoid per-FixedUpdate raycasts.
	/// </summary>
	private float CheckCarSpacing()
	{
		// Return cached result unless the interval has elapsed
		if (Time.time - spacingCacheTime < SpacingCacheInterval)
			return cachedSpacingFactor;

		spacingCacheTime = Time.time;

		// Raycast forward to detect cars ahead
		Vector3 rayOrigin = transform.position + Vector3.up * 0.5f;
		
		if (Physics.Raycast(rayOrigin, transform.forward, out RaycastHit hit, spacingCheckDistance))
		{
			CarController carAhead = hit.collider.GetComponent<CarController>()
			                      ?? hit.collider.GetComponentInParent<CarController>();
			
			if (carAhead != null && carAhead != Car)
			{
				float dist = Vector3.Distance(transform.position, hit.point);

				// Determine which side is clear to overtake
				if (enableOvertaking)
				{
					Vector3 leftDir  = Quaternion.Euler(0, -40f, 0) * transform.forward;
					Vector3 rightDir = Quaternion.Euler(0,  40f, 0) * transform.forward;
					bool leftBlocked  = Physics.Raycast(rayOrigin, leftDir,  spacingCheckDistance * 0.8f);
					bool rightBlocked = Physics.Raycast(rayOrigin, rightDir, spacingCheckDistance * 0.8f);

					if (!rightBlocked && leftBlocked)
						overtakeTargetOffset = overtakeLateralShift;
					else if (!leftBlocked && rightBlocked)
						overtakeTargetOffset = -overtakeLateralShift;
					else if (!rightBlocked && !leftBlocked)
						overtakeTargetOffset = (overtakeTargetOffset >= 0f) ? overtakeLateralShift : -overtakeLateralShift;
					// else both sides blocked — hold current offset, just slow down
				}

				if (dist < minSpacingDistance)
				{
					cachedSpacingFactor = Mathf.Clamp(dist / minSpacingDistance * spacingBrakeMultiplier, 0.3f, 1f);
					return cachedSpacingFactor;
				}
				else if (dist < spacingCheckDistance)
				{
					float t = (dist - minSpacingDistance) / (spacingCheckDistance - minSpacingDistance);
					cachedSpacingFactor = Mathf.Lerp(0.8f, 1f, t);
					return cachedSpacingFactor;
				}
			}
		}

		// No car ahead — reset overtake offset back to center
		if (enableOvertaking)
			overtakeTargetOffset = 0f;

		cachedSpacingFactor = 1f;
		return cachedSpacingFactor;
	}

	private void OnDrawGizmosSelected ()
	{
		if (Application.isPlaying && this.enabled)
		{

			Gizmos.color = Color.green;
			Gizmos.DrawLine (transform.position, TargetPoint);
			Gizmos.DrawWireSphere (TargetPoint, 0.5f);

			Gizmos.color = Color.yellow;
			Gizmos.DrawWireSphere (TargetPoint1.position, 0.5f);
			Gizmos.DrawWireSphere (TargetPoint2.position, 0.5f);
		}
	}
}

