/// <summary>
/// Free-roam regime entity. No statistics, no rating, no finish handling —
/// players just drive around. RacePanelUI's `as RaceEntity` cast returns null
/// in this mode and the race HUD silently no-ops; OpenWorldHud handles overlays.
/// </summary>
public class OpenWorldRaceEntity :BaseRaceEntity
{
	public OpenWorldRaceEntity (GameController controller) : base (controller) { }
}
