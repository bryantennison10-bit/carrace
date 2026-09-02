using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

/// <summary>
/// Main car controller
/// </summary>

[RequireComponent (typeof (Rigidbody))]
public class CarController :MonoBehaviourPunCallbacks, ISetColor
{

	[SerializeField] Wheel FrontLeftWheel;
	[SerializeField] Wheel FrontRightWheel;
	[SerializeField] Wheel RearLeftWheel;
	[SerializeField] Wheel RearRightWheel;
	[SerializeField] Transform COM;
	[SerializeField] List<ParticleSystem> BackFireParticles = new List<ParticleSystem>();
	[SerializeField] Renderer BaseView;

	[Header("Spark Effect")]
	[SerializeField] ParticleSystem SparkEffect;                       //Assign your spark particle here. Auto-enabled on race start.

	[SerializeField] CarConfig CarConfig;
    [SerializeField] CarDriftConfig CarDriftConfig;

    #region Properties of car parameters

    float MaxMotorTorque;
	float MaxSteerAngle { get { return CarConfig.MaxSteerAngle; } }
	DriveType DriveType { get { return CarConfig.DriveType; } }
	bool AutomaticGearBox { get { return CarConfig.AutomaticGearBox; } }
	AnimationCurve MotorTorqueFromRpmCurve { get { return CarConfig.MotorTorqueFromRpmCurve; } }
	float MaxRPM { get { return CarConfig.MaxRPM; } }
	float MinRPM { get { return CarConfig.MinRPM; } }
	float CutOffRPM { get { return CarConfig.CutOffRPM; } }
	float CutOffOffsetRPM { get { return CarConfig.CutOffOffsetRPM; } }
	float RpmToNextGear { get { return CarConfig.RpmToNextGear; } }
	float RpmToPrevGear { get { return CarConfig.RpmToPrevGear; } }
	float MaxForwardSlipToBlockChangeGear { get { return CarConfig.MaxForwardSlipToBlockChangeGear; } }
	float RpmEngineToRpmWheelsLerpSpeed { get { return CarConfig.RpmEngineToRpmWheelsLerpSpeed; } }
	float[] GearsRatio { get { return CarConfig.GearsRatio; } }
	float MainRatio { get { return CarConfig.MainRatio; } }
	float ReversGearRatio { get { return CarConfig.ReversGearRatio; } }

	float MaxBrakeTorque { get { return CarConfig.MaxBrakeTorque; } }
	float TargetSpeedIfBrakingGround { get { return CarConfig.TargetSpeedIfBrakingGround; } }
	float BrakingSpeedOneWheelTime { get { return CarConfig.BrakingSpeedOneWheelTime; } }

	#endregion //Properties of car parameters

	#region Properties of drif Settings

	public bool EnableSteerAngleMultiplier { get { return CarDriftConfig.EnableSteerAngleMultiplier; } }
	float MinSteerAngleMultiplier { get { return CarDriftConfig.MinSteerAngleMultiplier; } }
	float MaxSteerAngleMultiplier { get { return CarDriftConfig.MaxSteerAngleMultiplier; } }
	float MaxSpeedForMinAngleMultiplier { get { return CarDriftConfig.MaxSpeedForMinAngleMultiplier; } }
	float SteerAngleChangeSpeed { get { return CarDriftConfig.SteerAngleChangeSpeed; } }
	float MinSpeedForSteerHelp { get { return CarDriftConfig.MinSpeedForSteerHelp; } }
	float HelpSteerPower { get { return CarDriftConfig.HelpSteerPower; } }
	float OppositeAngularVelocityHelpPower { get { return CarDriftConfig.OppositeAngularVelocityHelpPower; } }
	float PositiveAngularVelocityHelpPower { get { return CarDriftConfig.PositiveAngularVelocityHelpPower; } }
	float MaxAngularVelocityHelpAngle { get { return CarDriftConfig.MaxAngularVelocityHelpAngle; } }
	float AngularVelucityInMaxAngle { get { return CarDriftConfig.AngularVelucityInMaxAngle; } }
	float AngularVelucityInMinAngle { get { return CarDriftConfig.AngularVelucityInMinAngle; } }

	#endregion //Properties of drif Settings

	PositioningCar m_PositioningCar;
	public PositioningCar PositioningCar
	{
		get
		{
			if (m_PositioningCar == null)
			{
				m_PositioningCar = GetComponent<PositioningCar> ();
				if (m_PositioningCar == null)
				{
					m_PositioningCar = gameObject.AddComponent<PositioningCar> ();
				}
			}
			return m_PositioningCar;
		}
	}
    public Wheel GetFrontLeftWheel { get { return FrontLeftWheel; } }
    public Wheel GetFrontRightWheel { get { return FrontRightWheel; } }
    public Wheel GetRearLeftWheel { get { return RearLeftWheel; } }
    public Wheel GetRearRightWheel { get { return RearRightWheel; } }
    
    public CarConfig GetCarConfig { get { return CarConfig; } }
	public Wheel[] Wheels { get; private set; }										//All wheels, public link.			
	public System.Action<CarController, Collision> CollisionAction;                 //Action invoked in collision.
	public System.Action ResetCarAction;											//Action invoked in reset position.
	public System.Action BackFireAction;                                            //Backfire invoked when cut off (You can add a invoke when changing gears).

	float[] AllGearsRatio;															 //All gears (Reverce, neutral and all forward).

	Rigidbody _RB;
	public Rigidbody RB
	{
		get
		{
			if (!_RB)
			{
				_RB = GetComponent<Rigidbody> ();
			}
			return _RB;
		}
	}

	List <SetColorForMaskMaterial> m_SetColorMeshes;
	List<SetColorForMaskMaterial> SetColorMeshes
	{
		get
		{
			if (m_SetColorMeshes == null)
			{
				m_SetColorMeshes = (gameObject.GetComponentsInChildren<SetColorForMaskMaterial> (true)).ToList ();
			}
			return m_SetColorMeshes;
		}
	}

	public bool CarIsVisible { get { return BaseView.isVisible; } }

	/// <summary>
	/// Cached wheel-ground count — refreshed once at the top of each FixedUpdate.
	/// Use this instead of the property inside FixedUpdate to avoid re-iterating wheels.
	/// </summary>
	int _cachedGroundedCount;
	float _lastScrapeTime = -1f; // Tracks last physics frame with active side scraping

	/// <summary>Number of wheels currently touching the ground (cached, updated in FixedUpdate).</summary>
	public int GroundedWheelCount { get { return _cachedGroundedCount; } }

	/// <summary>Returns true if at least 2 wheels are touching the ground (used for air stabilisation).</summary>
	public bool IsGrounded { get { return _cachedGroundedCount >= 2; } }

	/// <summary>Returns true only when ALL wheels are on the ground (used for angular helpers and downforce).</summary>
	public bool IsFullyGrounded { get { return _cachedGroundedCount == Wheels.Length; } }

	/// <summary>Returns true when car is genuinely airborne (0–1 wheels on ground).</summary>
	public bool IsAirborne { get { return _cachedGroundedCount <= 1; } }

	public float CurrentMaxSlip { get; private set; }               //Max slip of all wheels.
	public int CurrentMaxSlipWheelIndex { get; private set; }       //Max slip wheel index.
	public float CurrentSpeed { get; private set; }                 //Speed, magnitude of velocity.
	public float SpeedInHour { get { return CurrentSpeed * C.KPHMult; } }
	public int CarDirection { get { return CurrentSpeed < 1 ? 0 : (VelocityAngle < 90 && VelocityAngle > -90 ? 1 : -1); } }
	public float GetCurrentAcceleration { get { return CurrentAcceleration; } }  //Current acceleration input value.
	public bool IsHandBrakeActive { get { return InHandBrake; } }

	float CurrentSteerAngle;
	float CurrentAcceleration;
	float CurrentBrake;
	bool InHandBrake;
	float BurnoutSmokePower;
	bool ForceDriftSmoke;
	float DriftSmokePower;

	const float DriftSmokeMinSpeedKph = 18f;
	const float DriftSmokeMinAngle = 8f;

	int FirstDriveWheel;
	int LastDriveWheel;

	private void Awake ()
	{
		//For load the prefab in the select car menu.
		if (GameController.InMainMenuScene)
		{
			var bodyTilt = GetComponent<BodyTilt>();

			bodyTilt.enabled = false;
			this.enabled = false;

			return;
		}

		// Auto-attach wall deflection helper so every car gets Asphalt/Forza-style
		// glancing-off behaviour without manually adding the component to each prefab.
		if (GetComponent<WallDeflectionHandler>() == null)
			gameObject.AddComponent<WallDeflectionHandler>();

		if (BaseView == null || !BaseView.gameObject.activeInHierarchy)
		{
			BaseView = gameObject.GetComponentInChildren<Renderer> ();
		}

		RB.centerOfMass = COM.localPosition;

		// Prevent tunneling through meshes at high speeds (200+ km/h).
		// ContinuousDynamic performs sweep-based collision detection every physics step.
		RB.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		RB.interpolation = RigidbodyInterpolation.Interpolate;

		// Limit depenetration impulse so car doesn't get violently launched or stuck
		// when it slightly overlaps a collider at high speed.
		RB.maxDepenetrationVelocity = 2f;

		//Copy wheels in public property
		Wheels = new Wheel[4] {
			FrontLeftWheel,
			FrontRightWheel,
			RearLeftWheel,
			RearRightWheel
		};

		// Substep config tuned per-platform AND per-quality.
		// Mid-range phones (M31, M52, Realme) can't sustain 6 substeps × 4 wheels × 4 cars at
		// 30 Hz physics — that was the source of in-race stutter on Low/Medium. Stepping down
		// to (3, 2) on Low cuts wheel work in half while keeping arcade racing playable.
#if UNITY_ANDROID || UNITY_IOS
		int q = QualitySettingsManager.GetCurrentQualityLevel();
		int speedThreshold;
		int substepsBelow;
		int substepsAbove;
		if (q <= 0)        { speedThreshold = 25; substepsBelow = 3; substepsAbove = 2; } // Low
		else if (q == 1)   { speedThreshold = 30; substepsBelow = 4; substepsAbove = 3; } // Medium
		else               { speedThreshold = 30; substepsBelow = 6; substepsAbove = 4; } // Ultra
		foreach (var wheel in Wheels)
		{
			wheel.WheelCollider.ConfigureVehicleSubsteps (speedThreshold, substepsBelow, substepsAbove);
		}
#else
		foreach (var wheel in Wheels)
		{
			wheel.WheelCollider.ConfigureVehicleSubsteps (40, 13, 8);
		}
#endif

		//Set drive wheel.
		switch (DriveType)
		{
			case DriveType.AWD:
			FirstDriveWheel = 0;
			LastDriveWheel = 3;
			break;
			case DriveType.FWD:
			FirstDriveWheel = 0;
			LastDriveWheel = 1;
			break;
			case DriveType.RWD:
			FirstDriveWheel = 2;
			LastDriveWheel = 3;
			break;
		}

		//Divide the motor torque by the count of driving wheels
		MaxMotorTorque = CarConfig.MaxMotorTorque / (LastDriveWheel - FirstDriveWheel + 1);


		//Calculated gears ratio with main ratio
		AllGearsRatio = new float[GearsRatio.Length + 2];
		AllGearsRatio[0] = ReversGearRatio * MainRatio;
		AllGearsRatio[1] = 0;
		for (int i = 0; i < GearsRatio.Length; i++)
		{
			AllGearsRatio[i + 2] = GearsRatio[i] * MainRatio;
		}

		foreach (var particles in BackFireParticles)
		{
			BackFireAction += () => particles.Emit (2);
		}

		//Spark effect disabled by default — enabled only on race start.
		if (SparkEffect != null)
			SparkEffect.gameObject.SetActive (false);
	}

	private void Start ()
	{
        //Subscribe to the sound and sparks in a collision.
        if (FXController.Instance != null)
        {
            CollisionAction += FXController.Instance.PlayCollisionSound;
            CollisionAction += FXController.Instance.PlaySparkEffect;
        }

		//Subscribe to race start to enable spark effect.
		if (SparkEffect != null && GameController.Instance != null)
			GameController.Instance.OnStartRaceAction += EnableSparkEffect;

		//Subscribe to race start to enable backfire particles.
		if (BackFireParticles.Count > 0 && GameController.Instance != null)
			GameController.Instance.OnStartRaceAction += EnableBackFireEffects;
	}

	private void OnDestroy ()
	{
		if (GameController.Instance != null)
		{
			GameController.Instance.OnStartRaceAction -= EnableSparkEffect;
			GameController.Instance.OnStartRaceAction -= EnableBackFireEffects;
		}
	}

	/// <summary>
	/// Called when race starts — activates backfire particles.
	/// </summary>
	private void EnableBackFireEffects ()
	{
		foreach (var p in BackFireParticles)
			if (p != null) p.gameObject.SetActive (true);
	}

	/// <summary>
	/// Called when race starts — activates the spark effect and wires it to collision.
	/// </summary>
	private void EnableSparkEffect ()
	{
		if (SparkEffect == null) return;
		SparkEffect.gameObject.SetActive (true);
		SparkEffect.Stop (true, ParticleSystemStopBehavior.StopEmittingAndClear); //Prevent Play On Awake from looping.
		CollisionAction += OnCollisionSparkEffect;
	}

	/// <summary>
	/// Emits spark particles only on side collisions (contact normal aligned with car's right axis).
	/// </summary>
	private void OnCollisionSparkEffect (CarController car, Collision collision)
	{
		if (SparkEffect == null || collision == null || !car.CarIsVisible) return;

		//Check if the hit is from the side — dot product of contact normal and car's right axis.
		var contact = collision.contacts[0];
		float sideDot = Mathf.Abs (Vector3.Dot (contact.normal, transform.right));
		if (sideDot < 0.5f) return; //Not a side collision, skip sparks.

		SparkEffect.transform.position = contact.point;
		int count = Mathf.RoundToInt (Mathf.Clamp (collision.relativeVelocity.magnitude * 5f, 8, 40));
		SparkEffect.Emit (count);
	}

    public void SetCarDriftConfig (CarDriftConfig config)
    {
        // Clone the regime config so we don't modify the shared ScriptableObject.
        // Then restore the per-car steer multiplier values set in the Inspector,
        // so RegimeSettings never overwrites them.
        float savedMin = CarDriftConfig.MinSteerAngleMultiplier;
        float savedMax = CarDriftConfig.MaxSteerAngleMultiplier;
        CarDriftConfig = config.Clone ();
        CarDriftConfig.MinSteerAngleMultiplier = savedMin;
        CarDriftConfig.MaxSteerAngleMultiplier = savedMax;
    }

	public void SetDriftModeSmokeActive (bool active)
	{
		ForceDriftSmoke = active;
		if (!active)
			DriftSmokePower = 0f;
	}

	/// <summary>
	/// Update controls of car, from user control (TODO AI control).
	/// </summary>
	/// <param name="horizontal">Turn direction</param>
	/// <param name="vertical">Acceleration</param>
	/// <param name="brake">Brake</param>
	public void UpdateControls (float horizontal, float vertical, bool brake)
	{
		float targetSteerAngle = horizontal * MaxSteerAngle;

		if (EnableSteerAngleMultiplier)
		{
			targetSteerAngle *= Mathf.Clamp (1 - SpeedInHour / MaxSpeedForMinAngleMultiplier, MinSteerAngleMultiplier, MaxSteerAngleMultiplier);
		}

		CurrentSteerAngle = Mathf.MoveTowards (CurrentSteerAngle, targetSteerAngle, Time.deltaTime * SteerAngleChangeSpeed);

		CurrentAcceleration = vertical;

		if (InHandBrake != brake)
		{
			float forwardStiffness = brake? CarDriftConfig.HandBrakeForwardStiffness: 1;
			float sidewaysStiffness = brake? CarDriftConfig.HandBrakeSidewaysStiffness: 1;
			RearLeftWheel.PG_WheelCollider.UpdateStiffness (forwardStiffness, sidewaysStiffness);
			RearRightWheel.PG_WheelCollider.UpdateStiffness (forwardStiffness, sidewaysStiffness);
		}

		InHandBrake = brake;
	}

	private void Update ()
	{
		bool isBurnoutInput = InHandBrake && CurrentAcceleration > 0.2f;
		float targetBurnoutSmoke = isBurnoutInput ? 1f : 0f;
		BurnoutSmokePower = Mathf.MoveTowards (BurnoutSmokePower, targetBurnoutSmoke, Time.deltaTime * (isBurnoutInput ? 0.65f : 2f));
		bool isDriftSmokeInput = ForceDriftSmoke && SpeedInHour > DriftSmokeMinSpeedKph && Mathf.Abs (VelocityAngle) > DriftSmokeMinAngle;
		float targetDriftSmoke = isDriftSmokeInput ? 1f : 0f;
		DriftSmokePower = Mathf.MoveTowards (DriftSmokePower, targetDriftSmoke, Time.deltaTime * (isDriftSmokeInput ? 3f : 4f));

		float rearSmokePower = Mathf.Max (BurnoutSmokePower, DriftSmokePower);
		float rearSmokeIntensity = Mathf.Lerp (1f, 2.6f, rearSmokePower);

		// Below this speed, treat any residual wheel slip as noise (not a real skid)
		// to stop the constant skid loop when the car is crawling at 1–2 KPH.
		const float MinSpeedForSkidFXKph = 5f;
		bool allowSkidFX = SpeedInHour > MinSpeedForSkidFXKph;

		for (int i = 0; i < Wheels.Length; i++)
		{
			Wheels[i].UpdateVisual (CarIsVisible, i >= 2, i >= 2 ? rearSmokeIntensity : 1f, allowSkidFX);
		}

		// Auto-stop scraping sparks if no side contact detected in last 0.1s.
		if (SparkEffect != null && _lastScrapeTime > 0f && Time.time - _lastScrapeTime > 0.1f)
		{
			_lastScrapeTime = -1f;
			SparkEffect.Stop (true, ParticleSystemStopBehavior.StopEmitting);
		}
	}

	private void FixedUpdate ()
	{
		CurrentSpeed = RB.velocity.magnitude;

		UpdateSteerAngleLogic ();
		UpdateRpmAndTorqueLogic ();

		// Single-pass wheel loop: cache grounded count, brake torque, slip max, braking-ground check
		// all in one iteration. Previously two separate loops did 8 wheel reads per FixedUpdate.
		if (InHandBrake)
		{
			RearLeftWheel.WheelCollider.brakeTorque = MaxBrakeTorque;
			RearRightWheel.WheelCollider.brakeTorque = MaxBrakeTorque;
			FrontLeftWheel.WheelCollider.brakeTorque = 0;
			FrontRightWheel.WheelCollider.brakeTorque = 0;
		}

		_cachedGroundedCount = 0;
		CurrentMaxSlip = 0;
		CurrentMaxSlipWheelIndex = 0;
		int wheelOnBrakingGroundCount = 0;

		for (int i = 0; i < Wheels.Length; i++)
		{
			var wc = Wheels[i].WheelCollider;
			bool grounded = wc.isGrounded;
			if (grounded) _cachedGroundedCount++;

			if (!InHandBrake)
				wc.brakeTorque = CurrentBrake;

			Wheels[i].FixedUpdate ();

			if (CurrentMaxSlip < Wheels[i].CurrentMaxSlip)
			{
				CurrentMaxSlip = Wheels[i].CurrentMaxSlip;
				CurrentMaxSlipWheelIndex = i;
			}

			if (grounded && B.LayerSettings.BrakingGroundMask.LayerInMask (Wheels[i].GetHit.collider.gameObject.layer))
				wheelOnBrakingGroundCount++;
		}

		if (wheelOnBrakingGroundCount > 0 && SpeedInHour > TargetSpeedIfBrakingGround)
		{
			RB.velocity = Vector3.MoveTowards (RB.velocity, Vector3.zero, wheelOnBrakingGroundCount * BrakingSpeedOneWheelTime * Time.deltaTime);
		}

	}

	private void OnCollisionEnter (Collision collision)
	{
		CollisionAction.SafeInvoke (this, collision);
	}

	/// <summary>
	/// Continuously emits sparks while car is dragging sideways against any object.
	/// </summary>
	private void OnCollisionStay (Collision collision)
	{
		if (SparkEffect == null || !CarIsVisible) return;

		var contact = collision.contacts[0];
		float sideDot = Mathf.Abs (Vector3.Dot (contact.normal, transform.right));
		if (sideDot < 0.5f) return; // Not a side collision — no scraping sparks.

		_lastScrapeTime = Time.time;
		SparkEffect.transform.position = contact.point;
		float speed = RB.velocity.magnitude;
		int count = Mathf.RoundToInt (Mathf.Clamp (speed * 3f, 5, 25));
		SparkEffect.Emit (count);
	}

	private void OnTriggerEnter (Collider trigger)
	{
		// Safe tag check - won't throw error if tag not defined in Unity
		if (trigger.gameObject.tag == C.ResetCarTriggerTag)
		{
			// In multiplayer, only the car's owner should respawn.
			// Remote cars are driven by network state — running ResetPosition
			// locally on observers makes their view of the car teleport to a
			// stale local LastCorrectPosition until the next packet arrives.
			if (WorldLoading.IsMultiplayer)
			{
				var mpCar = GetComponent<MultiplayerCarController> ();
				if (mpCar != null && !mpCar.IsMine) return;
			}
			ResetPosition ();
			CollisionAction.SafeInvoke (this, null);
		}
	}

	#region Steer help logic

	//Angle between forward point and velocity point.
	public float VelocityAngle { get; private set; }

	/// <summary>
	/// Update all helpers logic.
	/// </summary>
	void UpdateSteerAngleLogic ()
	{
		var needHelp = SpeedInHour > MinSpeedForSteerHelp && CarDirection > 0;
		float targetAngle = 0;
		VelocityAngle = -Vector3.SignedAngle (RB.velocity, transform.TransformDirection (Vector3.forward), Vector3.up);

		//Helpers run at full power during handbrake-drift, scaled down during normal driving so the car feels heavy.
		bool isDriftingIntent = InHandBrake || Mathf.Abs (VelocityAngle) > CarDriftConfig.DriftDetectAngle;
		float helperScale = isDriftingIntent ? 1f : CarDriftConfig.NormalDrivingHelperScale;

		if (needHelp)
		{
			//Wheel turning helper.
			targetAngle = Mathf.Clamp (VelocityAngle * HelpSteerPower * helperScale, -MaxSteerAngle, MaxSteerAngle);
		}

		//Wheel turn limitation.
		targetAngle = Mathf.Clamp (targetAngle + CurrentSteerAngle, -(MaxSteerAngle + 10), MaxSteerAngle + 10);

		//Front wheel turn.
		Wheels[0].WheelCollider.steerAngle = targetAngle;
		Wheels[1].WheelCollider.steerAngle = targetAngle;

		if (needHelp)
		{
			//Angular velocity helper.
			var absAngle = Mathf.Abs (VelocityAngle);

			//Get current procent help angle. Clamped so helper never inverts at angles beyond MaxAngularVelocityHelpAngle.
			float currentAngularProcent = Mathf.Clamp01 (absAngle / MaxAngularVelocityHelpAngle);

			var currAngle = RB.angularVelocity;

			if (VelocityAngle * CurrentSteerAngle > 0)
			{
				//Turn to the side opposite to the angle. To change the angular velocity.
				var angularVelocityMagnitudeHelp = OppositeAngularVelocityHelpPower * helperScale * CurrentSteerAngle * Time.fixedDeltaTime;
				currAngle.y += angularVelocityMagnitudeHelp * currentAngularProcent;
			}
			else if (!Mathf.Approximately (CurrentSteerAngle, 0))
			{
				//Counter-steer helper: floor scaling so deep-drift counter-steer still gets meaningful power (otherwise (1-procent) starves direction switches).
				var angularVelocityMagnitudeHelp = PositiveAngularVelocityHelpPower * helperScale * CurrentSteerAngle * Time.fixedDeltaTime;
				float counterSteerScale = Mathf.Max (CarDriftConfig.CounterSteerMinScale, 1 - currentAngularProcent);
				currAngle.y += angularVelocityMagnitudeHelp * counterSteerScale;
			}

			//Clamp and apply of angular velocity.
			var maxMagnitude = ((AngularVelucityInMaxAngle - AngularVelucityInMinAngle) * currentAngularProcent) + AngularVelucityInMinAngle;
			currAngle.y = Mathf.Clamp (currAngle.y, -maxMagnitude, maxMagnitude);
			RB.angularVelocity = currAngle;
		}
	}

	#endregion //Steer help logic

	#region Rpm and torque logic

	public int CurrentGear { get; private set; }
	public int CurrentGearIndex { get { return CurrentGear + 1; } }
	public float EngineRPM { get; private set; }
	public float GetMaxRPM { get { return MaxRPM; } }
	public float GetMinRPM { get { return MinRPM; } }
	public float GetInCutOffRPM { get { return CutOffRPM - CutOffOffsetRPM; } }

	float CutOffTimer;
	bool InCutOff;

	void UpdateRpmAndTorqueLogic ()
	{

		if (InCutOff)
		{
			if (CutOffTimer > 0)
			{
				CutOffTimer -= Time.fixedDeltaTime;
				EngineRPM = Mathf.Lerp (EngineRPM, GetInCutOffRPM, RpmEngineToRpmWheelsLerpSpeed * Time.fixedDeltaTime);
			}
			else
			{
				InCutOff = false;
			}
		}

		if (GameController.Instance != null && !GameController.RaceIsStarted)
		{
			if (InCutOff) return;

			// Apply full braking when not in a race
			CurrentBrake = MaxBrakeTorque;
			for (int i = FirstDriveWheel; i <= LastDriveWheel; i++)
			{
				Wheels[i].WheelCollider.motorTorque = 0;
			}

			float rpm = CurrentAcceleration > 0 ? MaxRPM : MinRPM;
			float speed = CurrentAcceleration > 0 ? RpmEngineToRpmWheelsLerpSpeed : RpmEngineToRpmWheelsLerpSpeed * 0.2f;
			EngineRPM = Mathf.Lerp (EngineRPM, rpm, speed * Time.fixedDeltaTime);
			if (EngineRPM >= CutOffRPM)
			{
				PlayBackfireWithProbability ();
				InCutOff = true;
				CutOffTimer = CarConfig.CutOffTime;
			}
			return;
		}

		//Get drive wheel with MinRPM.
		float minRPM = 0;
		for (int i = FirstDriveWheel + 1; i <= LastDriveWheel; i++)
		{
			minRPM += Wheels[i].WheelCollider.rpm;
		}

		minRPM /= LastDriveWheel - FirstDriveWheel + 1;

		if (!InCutOff)
		{
			//Calculate the rpm based on rpm of the wheel and current gear ratio.
			float targetRPM = ((minRPM + 20) * AllGearsRatio[CurrentGearIndex]).Abs ();              //+20 for normal work CutOffRPM
			targetRPM = Mathf.Clamp (targetRPM, MinRPM, MaxRPM);
			EngineRPM = Mathf.Lerp (EngineRPM, targetRPM, RpmEngineToRpmWheelsLerpSpeed * Time.fixedDeltaTime);
		}

		if (EngineRPM >= CutOffRPM)
		{
			PlayBackfireWithProbability ();
			InCutOff = true;
			CutOffTimer = CarConfig.CutOffTime;
			return;
		}

		if (!Mathf.Approximately (CurrentAcceleration, 0))
		{
			//If the direction of the car is the same as Current Acceleration.
			if (CarDirection * CurrentAcceleration >= 0)
			{
				CurrentBrake = 0;

				float motorTorqueFromRpm = MotorTorqueFromRpmCurve.Evaluate (EngineRPM * 0.001f);
				var motorTorque = CurrentAcceleration * (motorTorqueFromRpm * (MaxMotorTorque * AllGearsRatio[CurrentGearIndex]));
				if (Mathf.Abs (minRPM) * AllGearsRatio[CurrentGearIndex] > MaxRPM)
				{
					motorTorque = 0;
				}

				//If the rpm of the wheel is less than the max rpm engine * current ratio, then apply the current torque for wheel, else not torque for wheel.
				float maxWheelRPM = AllGearsRatio[CurrentGearIndex] * EngineRPM;
				for (int i = FirstDriveWheel; i <= LastDriveWheel; i++)
				{
					if (Wheels[i].WheelCollider.rpm <= maxWheelRPM)
					{
						Wheels[i].WheelCollider.motorTorque = motorTorque;
					}
					else
					{
						Wheels[i].WheelCollider.motorTorque = 0;
					}
				}
			}
			else
			{
				CurrentBrake = MaxBrakeTorque;
				for (int i = FirstDriveWheel; i <= LastDriveWheel; i++)
				{
					Wheels[i].WheelCollider.motorTorque = 0;
				}
			}
		}
		else
		{
            CurrentBrake = 0;

            for (int i = FirstDriveWheel; i <= LastDriveWheel; i++)
			{
				Wheels[i].WheelCollider.motorTorque = 0;
			}
		}

		//Automatic gearbox logic. 
		if (AutomaticGearBox)
		{

			bool forwardIsSlip = false;
			for (int i = FirstDriveWheel; i <= LastDriveWheel; i++)
			{
				if (Wheels[i].CurrentForwardSleep > MaxForwardSlipToBlockChangeGear)
				{
					forwardIsSlip = true;
					break;
				}
			}

			float prevRatio = 0;
			float newRatio = 0;

			if (!forwardIsSlip && EngineRPM > RpmToNextGear && CurrentGear >= 0 && CurrentGear < (AllGearsRatio.Length - 2))
			{
				prevRatio = AllGearsRatio[CurrentGearIndex];
				CurrentGear++;
				newRatio = AllGearsRatio[CurrentGearIndex];
				PlayBackfireWithProbability (0.6f); // Backfire on gear change
			}
			else if (EngineRPM < RpmToPrevGear && CurrentGear > 0 && (EngineRPM <= MinRPM || CurrentGear != 1))
			{
				prevRatio = AllGearsRatio[CurrentGearIndex];
				CurrentGear--;
				newRatio = AllGearsRatio[CurrentGearIndex];
			}

			if (!Mathf.Approximately (prevRatio, 0) && !Mathf.Approximately (newRatio, 0))
			{
				EngineRPM = Mathf.Lerp (EngineRPM, EngineRPM * (newRatio / prevRatio), RpmEngineToRpmWheelsLerpSpeed * Time.fixedDeltaTime); //EngineRPM * (prevRatio / newRatio);// 
			}

			if (CarDirection <= 0 && CurrentAcceleration < 0)
			{
				CurrentGear = -1;
			}
			else if (CurrentGear <= 0 && CarDirection >= 0 && CurrentAcceleration > 0)
			{
				CurrentGear = 1;
			}
			else if (CarDirection == 0 && CurrentAcceleration == 0)
			{
				CurrentGear = 0;
			}
		}

		//TODO manual gearbox logic.
	}
	void PlayBackfireWithProbability ()
	{
		PlayBackfireWithProbability (GetCarConfig.ProbabilityBackfire);
	}

	void PlayBackfireWithProbability (float probability)
	{
		if (Random.Range (0f, 1f) <= probability)
		{
			BackFireAction.SafeInvoke ();
		}
	}

	#endregion

	#region Visual

	public void SetColor (CarColorPreset color)
	{
		foreach (var c in SetColorMeshes)
		{
			c.SetColor (color);
		}
	}

	#endregion //Visual

	// Reset car position to prev checkpoint logic.
	float LastResetTime;
	Coroutine ResetPositionCoroutine;
	public void ResetPosition ()
	{
		if (ResetPositionCoroutine != null)
		{
			StopCoroutine (ResetPositionCoroutine);
		}
		ResetPositionCoroutine = StartCoroutine (DoResetPosition ());
	}

	/// <summary>
	/// A coroutine is used to wait for one FixedUpdate.
	/// </summary>
	IEnumerator DoResetPosition ()
	{
		// Free roam: dist == 0 is a legal nearest-waypoint value (not "haven't moved"),
		// so don't bail on it. Cooldown still applies.
		bool isFreeRoam = WorldLoading.RegimeSettings is GameBalance.OpenWorldRegimeSettings;
		if ((!isFreeRoam && PositioningCar.LastCorrectProgressDistance == 0) || (Time.time - LastResetTime) < 1)
		{
			yield break;
		}

		LastResetTime = Time.time;

		for (int i = 0; i < Wheels.Length; i++)
		{
			Wheels[i].StopEmitFX = true;
			Wheels[i].UpdateVisual (CarIsVisible, false);
		}

		CurrentGear = 0;
		EngineRPM = MinRPM;

		// Preserve partial forward momentum so player doesn't start from zero after respawn
		Vector3 respawnDir = PositioningCar.LastCorrectPosition.direction;
		float prevSpeed = Mathf.Max(0f, Vector3.Dot(RB.velocity, respawnDir));
		float respawnSpeed = Mathf.Clamp(prevSpeed * 0.5f, 5f, 15f);

		RB.velocity = Vector3.zero;
		RB.angularVelocity = Vector3.zero;
		RB.position = PositioningCar.LastCorrectPosition.position;
		RB.rotation = Quaternion.LookRotation (respawnDir, Vector3.up);
		RB.velocity = respawnDir * respawnSpeed;
		ResetCarAction.SafeInvoke ();

		if (WorldLoading.IsMultiplayer)
		{
			var mpCar = GetComponent<MultiplayerCarController> ();
			if (mpCar != null && mpCar.IsMine)
			{
				mpCar.NotifyRespawn (RB.position, RB.rotation);
			}
		}

		yield return new WaitForFixedUpdate ();

		for (int i = 0; i < Wheels.Length; i++)
		{
			Wheels[i].StopEmitFX = false;
		}

		ResetPositionCoroutine = null;
	}

	private void OnDrawGizmosSelected ()
	{
		var centerPos = transform.position;
		var velocity = transform.position + (Vector3.ClampMagnitude (RB.velocity, 4));
		var forwardPos = transform.TransformPoint (Vector3.forward * 4);

		Gizmos.color = Color.green;

		Gizmos.DrawWireSphere (centerPos, 0.2f);
		Gizmos.DrawLine (centerPos, velocity);
		Gizmos.DrawLine (centerPos, forwardPos);

		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere (forwardPos, 0.2f);

		Gizmos.color = Color.blue;
		Gizmos.DrawWireSphere (velocity, 0.2f);

		Gizmos.color = Color.white;
	}

}

public interface ICarControl
{
	float Horizontal { get; }
	float Vertical { get; }
	bool Brake { get; }
}

/// <summary>
/// For easy initialization and change of parameters in the future. TODO Add tuning.
/// </summary>
[System.Serializable]
public class CarConfig
{
	[Header("Steer Settings")]
	public float MaxSteerAngle = 25;

	[Header("Engine and power settings")]
	public DriveType DriveType = DriveType.RWD;				//Drive type AWD, FWD, RWD. With the current parameters of the car only RWD works well. TODO Add rally and offroad regime.
	public bool AutomaticGearBox = true;
	public float MaxMotorTorque = 150;						//Max motor torque engine (Without GearBox multiplier).
	public AnimationCurve MotorTorqueFromRpmCurve;			//Curve motor torque (Y(0-1) motor torque, X(0-7) motor RPM).
	public float MaxRPM = 7000;
	public float MinRPM = 700;
	public float CutOffRPM = 6800;							//The RPM at which the cutoff is triggered.
	public float CutOffOffsetRPM = 500;
	public float CutOffTime = 0.1f;
	[Range(0, 1)]public float ProbabilityBackfire = 0.2f;   //Probability backfire: 0 - off backfire, 1 always on backfire.
	public float RpmToNextGear = 6500;						//The speed at which there is an increase in gearbox.
	public float RpmToPrevGear = 4500;						//The speed at which there is an decrease in gearbox.
	public float MaxForwardSlipToBlockChangeGear = 0.5f;	//Maximum rear wheel slip for shifting gearbox.
	public float RpmEngineToRpmWheelsLerpSpeed = 15;		//Lerp Speed change of RPM.
	public float[] GearsRatio;								//Forward gears ratio.
	public float MainRatio;
	public float ReversGearRatio;							//Reverse gear ratio.

	[Header("Braking settings")]
	public float MaxBrakeTorque = 1000;
	public float TargetSpeedIfBrakingGround = 20;
	public float BrakingSpeedOneWheelTime = 2;
}

/// <summary>
/// For easy initialization and change of parameters in the future. TODO Add tuning.
/// </summary>
[System.Serializable]
public class CarDriftConfig
{
    public bool EnableSteerAngleMultiplier = true;
    [PG_Atributes.ShowInInspectorIf ("EnableSteerAngleMultiplier")] public float MinSteerAngleMultiplier = 0.05f;       //Min steer angle multiplayer to limit understeer at high speeds.
    [PG_Atributes.ShowInInspectorIf ("EnableSteerAngleMultiplier")] public float MaxSteerAngleMultiplier = 1f;          //Max steer angle multiplayer to limit understeer at high speeds.          
    [PG_Atributes.ShowInInspectorIf ("EnableSteerAngleMultiplier")] public float MaxSpeedForMinAngleMultiplier = 250;   //The maximum speed at which there will be a minimum steering angle multiplier.
    
    [Space(10)]
    public float SteerAngleChangeSpeed = 1f;                    //Wheel turn speed.
    public float MinSpeedForSteerHelp  = 20f;                   //Min speed at which helpers are enabled.
    [Range(0, 1)]public float HelpSteerPower = 0.1f;            //The power of turning the wheels in the direction of the drift.
    public float OppositeAngularVelocityHelpPower = 0.1f;       //The power of the helper to turn the rigidbody in the direction of the control turn.
    public float PositiveAngularVelocityHelpPower = 0.1f;       //The power of the helper to positive turn the rigidbody in the direction of the control turn.
    public float MaxAngularVelocityHelpAngle = 90f;             //The angle at which the assistant works 100%.
    public float AngularVelucityInMaxAngle = 0.5f;              //Min angular velocity, reached at max drift angles.
    public float AngularVelucityInMinAngle = 4f;                //Max angular velocity, reached at min drift angles.
    public float HandBrakeForwardStiffness = 0.5f;              //To change the friction of the rear wheels with a hand brake.
    public float HandBrakeSidewaysStiffness = 0.5f;             //To change the friction of the rear wheels with a hand brake.

    [Space(10)]
    [Range(0, 1)] public float NormalDrivingHelperScale = 0.15f;   //Helper strength during normal driving (no handbrake, no drift). 1 = full helpers, 0 = off. Keep low for heavy/stable feel.
    public float DriftDetectAngle = 15f;                           //If |VelocityAngle| exceeds this, car is treated as drifting and helpers go to full power even without handbrake.
    [Range(0, 1)] public float CounterSteerMinScale = 0.5f;        //Minimum strength of counter-steer helper at deep drift angles. Higher = easier left/right direction switch during heavy drift.

    /// <summary>Returns a shallow copy so car-specific overrides don't pollute the shared RegimeSettings asset.</summary>
    public CarDriftConfig Clone () { return (CarDriftConfig)MemberwiseClone (); }
}
