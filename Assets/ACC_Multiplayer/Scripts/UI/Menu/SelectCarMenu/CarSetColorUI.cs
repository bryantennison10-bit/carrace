using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GameBalance;

/// <summary>
/// Set car color ui.
/// TODO Add more costum parameters.
/// </summary>
public class CarSetColorUI :MonoBehaviour
{

	[SerializeField] ColorPresentUI ColorPresentRef;
	[SerializeField] float OffsetBetweenPresets = 40;
	[SerializeField] int MaxColors = 7;
	[SerializeField] int MaxColorsPerColumn = 4; // How many colors before wrapping to next column

	CarPreset CurrentCar;
	ISetColor CarOnScene;

	List<ColorPresentUI> Colors = new List<ColorPresentUI>();
	private int currentColorIndex = 0;

	// Public accessor for color navigation
	public int ColorCount { get { return Colors.Count(c => c.gameObject.activeSelf); } }
	public int CurrentColorIndex { get { return currentColorIndex; } }
	
	/// <summary>
	/// Navigate to next color with controller
	/// </summary>
	public void SelectNextColor()
	{
		int activeColors = ColorCount;
		if (activeColors == 0) return;
		
		currentColorIndex = (currentColorIndex + 1) % activeColors;
		SelectColorAtIndex(currentColorIndex);
		Debug.Log($"[CarSetColorUI] Next color - Index: {currentColorIndex}");
	}
	
	/// <summary>
	/// Navigate to previous color with controller
	/// </summary>
	public void SelectPreviousColor()
	{
		int activeColors = ColorCount;
		if (activeColors == 0) return;
		
		currentColorIndex--;
		if (currentColorIndex < 0) currentColorIndex = activeColors - 1;
		SelectColorAtIndex(currentColorIndex);
		Debug.Log($"[CarSetColorUI] Previous color - Index: {currentColorIndex}");
	}
	
	/// <summary>
	/// Select color at specific index
	/// </summary>
	private void SelectColorAtIndex(int index)
	{
		if (index < 0 || index >= Colors.Count) return;
		if (!Colors[index].gameObject.activeSelf) return;
		
		// Trigger the button click
		Colors[index].GetButton.onClick.Invoke();
	}

	void Awake ()
	{
		ColorPresentRef.SetActive (false);
		
		// Disable any layout group on the parent to allow manual horizontal positioning
		var layoutGroup = ColorPresentRef.transform.parent.GetComponent<UnityEngine.UI.LayoutGroup>();
		if (layoutGroup != null)
		{
			layoutGroup.enabled = false;
		}
	}

	public void SelectCar (CarPreset newCar, ISetColor carOnScene)
	{
		CurrentCar = newCar;
		CarOnScene = carOnScene;
		UpdateColorForCurrentCar ();
	}

	void UpdateColorForCurrentCar ()
	{
		// Disable any layout groups to ensure manual positioning works
		var layoutGroups = ColorPresentRef.transform.parent.GetComponents<UnityEngine.UI.LayoutGroup>();
		foreach (var lg in layoutGroups)
		{
			if (lg != null) lg.enabled = false;
		}

		foreach (var color in Colors)
		{
			color.SelectColor (false);
			color.SetActive (false);
		}
		for (int i = 0; i < CurrentCar.AvailibleColors.Count; i++)
		{
			if (i + 1 > MaxColors)
			{
				Debug.LogErrorFormat ("In carPreset({0}) Available colors are greater than the maximum count (Max count is {1})", CurrentCar, MaxColors);   //TODO Add infinity select wheel.
				break;
			}
			ColorPresentUI color;
			if (Colors.Count <= i)
			{
				color = Instantiate (ColorPresentRef, ColorPresentRef.transform.parent);
				var rect = color.transform as RectTransform;
				var newPos = rect.anchoredPosition;
				
				// Calculate column and row for grid layout
				int column = i / MaxColorsPerColumn;
				int row = i % MaxColorsPerColumn;
				
				// Position in grid: columns go right (X), rows go down (Y)
				newPos.x = ColorPresentRef.GetComponent<RectTransform>().anchoredPosition.x + (OffsetBetweenPresets + rect.sizeDelta.x) * column;
				newPos.y = ColorPresentRef.GetComponent<RectTransform>().anchoredPosition.y - (OffsetBetweenPresets + rect.sizeDelta.y) * row;
				
				rect.anchoredPosition = newPos;
				Colors.Add (color);
			}
			else
			{
				color = Colors[i];
			}
			color.SetActive (true);
			color.SelectColor (false);

			var newColor = CurrentCar.AvailibleColors[i];

			color.InitColor (newColor);

			var button = color.GetButton;
			button.onClick.RemoveAllListeners ();
			int colorIndex = i; // Capture index for closure
			button.onClick.AddListener (() =>
			{
				Colors.ForEach (c => c.SelectColor (false));
				PlayerProfile.SetCarColor (CurrentCar, newColor);
				color.SelectColor (true);
				CarOnScene.SetColor (newColor);
				currentColorIndex = colorIndex; // Track current color index
				Debug.Log($"[CarSetColorUI] Color selected - Index: {currentColorIndex}");
			});
		}
		int index = PlayerProfile.GetCarColorIndex (CurrentCar);
		currentColorIndex = index; // Set current color index
		Colors[index].SelectColor (true);
		CarOnScene.SetColor (CurrentCar.AvailibleColors[index]);
		Debug.Log($"[CarSetColorUI] Initial color set - Index: {currentColorIndex}");
	}
}
