using UnityEngine;

namespace GameBalance
{
	/// <summary>
	/// Free-roam regime. Inherits driving feel (drift + wheel configs) and AvailableCars
	/// from RegimeSettings, but the runtime treats it as no-laps / no-finish / no-warning:
	/// waypoints are used only to provide a respawn anchor when the player gets stuck.
	/// </summary>
	[CreateAssetMenu (fileName = "OpenWorldRegimeSettings", menuName = "GameBalance/Settings/OpenWorldRegimeSettings")]
	public class OpenWorldRegimeSettings :RegimeSettings
	{
	}
}
