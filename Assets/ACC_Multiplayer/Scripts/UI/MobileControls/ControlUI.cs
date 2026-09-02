using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Main mobile control class.
/// Can choose the type of control and display on the PC.
/// </summary>
public class ControlUI :MonoBehaviour
{

	[SerializeField] ControlType ShowControlType;
	[SerializeField] bool ShowOnlyOnMobile = true;

	protected CarController ControlledCar { get { return GameController.PlayerCar; } }

	protected virtual void Awake ()
	{
		GameOptions.OnControlChanged += OnControlChanged;
		OnControlChanged (GameOptions.CurrentControl);
	}

	private void OnEnable ()
	{
		// If mobile-only and we are not on mobile, always hide.
		if (ShowOnlyOnMobile && !Application.isMobilePlatform)
		{
			gameObject.SetActive (false);
			return;
		}

		// Re-sync visibility with the current control selection.
		// This handles cases where a parent object was deactivated then reactivated
		// (e.g. the settings panel opening/closing), which would otherwise re-show
		// a panel that was already hidden by OnControlChanged.
		if (ShowControlType != GameOptions.CurrentControl)
		{
			gameObject.SetActive (false);
		}
	}

	private void OnDestroy ()
	{
		GameOptions.OnControlChanged -= OnControlChanged;
	}

	void OnControlChanged (ControlType type)
	{
		gameObject.SetActive (ShowControlType == type);
		if (ShowControlType == type)
		{
			UserControl.CurrentUIControl = this as IUserControl;
		}
	}
}
