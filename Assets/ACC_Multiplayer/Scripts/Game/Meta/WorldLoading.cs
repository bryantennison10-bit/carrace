using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GameBalance;

/// <summary>
/// To select boot options from the main menu
/// </summary>
public class WorldLoading :MonoBehaviour
{
	public static string BotName = "Bot";						//TODO Add bots names.
	public static CarPreset PlayerCar;
	public static TrackPreset LoadingTrack;
	public static bool IsMultiplayer = false;

	// One-shot flag: when true, GameController skips pre-race cinematic + 3-2-1
	// countdown and starts the race instantly. Auto-resets after consumption.
	public static bool SkipCountdown = false;

	// Persistent flag for the duration of an Open World multiplayer session.
	// While true: GameController will not force-leave when only 1 player remains,
	// and the OpenWorldHud overlay (room name) is shown.
	public static bool IsOpenWorldSession = false;

	public static string PlayerName { get { return PlayerProfile.NickName; } }
	public static bool HasLoadingParams { get { return PlayerCar != null; } }
	public static int LapsCount { get { return HasLoadingParams ? LoadingTrack.LapsCount: 3; } }
	public static int AIsCount { get { return GameOptions.EnableAI ? LoadingTrack.AIsCount : 0; } }
	public static List<CarPreset> AvailableCars { get { return RegimeSettings.AvailableCars; } }
	public static RegimeSettings RegimeSettings { get { return LoadingTrack != null ? LoadingTrack.RegimeSettings: RegimeForDebug?? B.GameSettings.DefaultRegimeSettings; } }
	public static CarColorPreset SelectedColor { get { return PlayerProfile.GetCarColor (PlayerCar); } }

	public static RegimeSettings RegimeForDebug { get; set; }

}
