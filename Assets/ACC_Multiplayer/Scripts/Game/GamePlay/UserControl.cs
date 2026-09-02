using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// For user multiplatform control.
/// </summary>
[RequireComponent (typeof (CarController))]
public class UserControl :MonoBehaviour, ICarControl
{
	public float Horizontal { get; private set; }
	public float Vertical { get; private set; }
	public bool Brake { get; private set; }

CarController ControlledCar;

	public static IUserControl CurrentUIControl { get; set; }

	private void Awake ()
	{
		ControlledCar = GetComponent<CarController> ();
	}

	private void Start ()
	{
		//Add AiControl after finish race.
		ControlledCar.PositioningCar.OnFinishRaceAction += () =>
		{
			gameObject.AddComponent<DriftAIControl> ();
			enabled = false;
		};
	}

	void Update ()
	{
		Horizontal = 0;
		Vertical = 0;
		Brake = false;

		if (!GameController.InPause && !DriveZoneChatBootstrap.IsChatPanelOpen)
		{
			if (CurrentUIControl != null && CurrentUIControl.ControlInUse)
			{
				//Mobile control.
				Horizontal = CurrentUIControl.GetHorizontalAxis;
				Vertical = CurrentUIControl.GetVerticalAxis;
				Brake = CurrentUIControl.GetHandbrake;
			}
			else
			{
				//Standart input control (Keyboard or gamepad).
				Horizontal = Input.GetAxis ("Horizontal");

				// Xbox Controller: RT for accelerate, LT for reverse
				float rightTrigger = Input.GetAxis("RightTrigger"); // RT
				float leftTrigger = Input.GetAxis("LeftTrigger");   // LT

				// Use triggers if detected, otherwise use keyboard/default axis
				if (rightTrigger > 0.1f || leftTrigger > 0.1f)
				{
					// RT accelerates forward, LT reverses (negative throttle)
					Vertical = rightTrigger - leftTrigger;
				}
				else
				{
					Vertical = Input.GetAxis ("Vertical");
				}

				// Brake: Space / Jump key, plus Fire1 (left mouse / Xbox A) on desktop only.
				// Mobile par Unity touch ko mouse-button-0 / Fire1 ki tarah expose karta hai —
				// agar yahan Fire1 padha to har screen-tap brake laga deta hai. Mobile pe
				// brake sirf on-screen UI button (CurrentUIControl) se aana chahiye.
				bool fire1Allowed = !Application.isMobilePlatform;
				Brake = Input.GetButton ("Jump") || (fire1Allowed && Input.GetButton("Fire1"));
			}

			// Respawn: R key or Y/Triangle button (cross-platform)
			if (Input.GetKeyDown(KeyCode.R) || CrossPlatformInput.GetButtonNorth())
			{
				#if UNITY_EDITOR
				Debug.Log("Y BUTTON PRESSED - Respawn");
				#endif
				ControlledCar.ResetPosition ();
			}
		}

		// Apply brake when not in a race (to show brake lights)
		if (GameController.Instance != null && !GameController.RaceIsStarted)
		{
			Brake = true;
		}

		//Apply control for controlled car.
		ControlledCar.UpdateControls (Horizontal, Vertical, Brake);
	}

	void OnDestroy ()
	{
		CurrentUIControl = null;
	}
}

/// <summary>
/// Interface for different types of control.
/// </summary>
public interface IUserControl
{
	float GetHorizontalAxis { get; }
	float GetVerticalAxis { get; }
	bool ControlInUse { get; }
	bool GetHandbrake { get; }
}
