using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameBalance;

public class CarParamsUI :MonoBehaviour
{

	[SerializeField] Slider PowerSlider;
	[SerializeField] Slider ControlSlider;
	[SerializeField] Slider MassSlider;
	[SerializeField] float ChangeParamsSpeed;
	[SerializeField] TextMeshProUGUI DescriptionText;

	float MinPower, MaxPower;
	float MinControl, MaxControl;
	float MinMass, MaxMass;
	Coroutine SelectCarCoroutine;
	List<CarPreset> CanSelectCars { get { return WorldLoading.AvailableCars; } }

	[Header("Slider visual range — per metric (no car ever drops to bottom)")]
	[SerializeField, Range(0f, 0.9f)] float PowerFloor = 0.20f;     // slowest car ~20% — clearly weak but not empty
	[SerializeField, Range(0.5f, 1f)] float PowerCeiling = 0.95f;
	[SerializeField, Range(0f, 0.9f)] float ControlFloor = 0.75f;   // every car keeps Control bar fairly high
	[SerializeField, Range(0.5f, 1f)] float ControlCeiling = 0.95f;
	[SerializeField, Range(0f, 0.9f)] float MassFloor = 0.65f;      // even lightest car keeps decent Mass bar
	[SerializeField, Range(0.5f, 1f)] float MassCeiling = 0.92f;

	void UpdateMaxValues ()
	{
		MaxPower = CanSelectCars.Max (c => c.GetPower);
		MaxControl = CanSelectCars.Max (c => c.GetControl);
		MaxMass = CanSelectCars.Max (c => c.GetMass);

		MinPower = CanSelectCars.Min (c => c.GetPower);
		MinControl = CanSelectCars.Min (c => c.GetControl);
		MinMass = CanSelectCars.Min (c => c.GetMass);
	}

	float Normalize (float value, float min, float max, float floor, float ceiling, bool inverted = false)
	{
		if (max - min < Mathf.Epsilon) return ceiling;
		float t = Mathf.Clamp01 ((value - min) / (max - min));
		if (inverted) t = 1f - t;
		return Mathf.Lerp (floor, ceiling, t);
	}

	public void SelectCar (CarPreset newCar)
	{

		if (Mathf.Approximately (MaxPower, 0))
		{
			UpdateMaxValues ();
		}

		DescriptionText.text = newCar.Description;

		if (SelectCarCoroutine != null)
		{
			StopCoroutine (SelectCarCoroutine);
		}
		if (gameObject.activeInHierarchy)
		{
			SelectCarCoroutine = StartCoroutine (DoSelectCar (newCar));
		}
		else
		{
			DoForseSelectCar (newCar);
		}
	}

	void DoForseSelectCar (CarPreset newCar)
	{
		float targetPower = Normalize (newCar.GetPower, MinPower, MaxPower, PowerFloor, PowerCeiling);
		// Control: lower MaxSteerAngle = sharper / more precise = higher Control bar (inverted)
		float targetControl = Normalize (newCar.GetControl, MinControl, MaxControl, ControlFloor, ControlCeiling, inverted: true);
		// Mass: heavier car = higher bar (intuitive — SUVs show high mass, supercars show lower mass)
		float targetMass = Normalize (newCar.GetMass, MinMass, MaxMass, MassFloor, MassCeiling);

		PowerSlider.value = targetPower;
		ControlSlider.value = targetControl;
		MassSlider.value = targetMass;
	}

	IEnumerator DoSelectCar (CarPreset newCar)
	{
		float targetPower = Normalize (newCar.GetPower, MinPower, MaxPower, PowerFloor, PowerCeiling);
		// Control: lower MaxSteerAngle = sharper / more precise = higher Control bar (inverted)
		float targetControl = Normalize (newCar.GetControl, MinControl, MaxControl, ControlFloor, ControlCeiling, inverted: true);
		// Mass: heavier car = higher bar (intuitive — SUVs show high mass, supercars show lower mass)
		float targetMass = Normalize (newCar.GetMass, MinMass, MaxMass, MassFloor, MassCeiling);

		float currentPower = PowerSlider.value;
		float currentControl = ControlSlider.value;
		float currentMass = MassSlider.value;

		while (!Mathf.Approximately (targetPower, PowerSlider.value)
			|| !Mathf.Approximately (targetControl, ControlSlider.value)
			|| !Mathf.Approximately (targetMass, MassSlider.value)
		)
		{
			currentPower = Mathf.MoveTowards (currentPower, targetPower, Time.deltaTime * ChangeParamsSpeed);
			currentControl = Mathf.MoveTowards (currentControl, targetControl, Time.deltaTime * ChangeParamsSpeed);
			currentMass = Mathf.MoveTowards (currentMass, targetMass, Time.deltaTime * ChangeParamsSpeed);

			PowerSlider.value = currentPower;
			ControlSlider.value = currentControl;
			MassSlider.value = currentMass;

			yield return null;
		}

		SelectCarCoroutine = null;
	}
}
