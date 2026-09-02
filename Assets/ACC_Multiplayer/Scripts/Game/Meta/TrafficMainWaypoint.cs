using UnityEngine;

/// <summary>
/// Lamba cuboid jaisa main waypoint. Pehle main waypoint sirf ek point tha aur
/// saari lanes uss ek hi point par mil ke connect hoti thi. Ab waypoint ek
/// line-segment ban gaya hai — local X axis ke along "length" tak — aur har
/// TrafficLane apna 0..1 t-value rakh ke is line par kahin bhi connect ho sakti
/// hai. Cuboid visual sirf authoring ke liye hai; actual connection math
/// line-segment par chalti hai (X axis ke along).
/// </summary>
[ExecuteAlways]
public class TrafficMainWaypoint :MonoBehaviour
{
	[Tooltip ("Connection line ki lambai (local X axis ke along). Lanes is line par kahin bhi attach ho sakti hain. 0 = pure single-point waypoint (legacy).")]
	public float length = 5f;

	[Tooltip ("Cuboid ka visual width (local Z). Sirf scene gizmo ke liye, AI math par koi farak nahi.")]
	public float visualWidth = 0.8f;

	[Tooltip ("Cuboid ka visual height (local Y). Sirf scene gizmo ke liye.")]
	public float visualHeight = 0.5f;

	[Tooltip ("Gizmo color (cuboid + endpoints).")]
	public Color gizmoColor = new Color (0.2f, 1f, 0.4f, 0.45f);

	public Vector3 LocalAxis { get { return transform.right; } }

	public float HalfLength { get { return Mathf.Max (0f, length) * 0.5f; } }

	public Vector3 LineStart { get { return transform.position - LocalAxis * HalfLength; } }

	public Vector3 LineEnd { get { return transform.position + LocalAxis * HalfLength; } }

	/// <summary>t = 0..1 → world position on the cuboid's central connection line.</summary>
	public Vector3 GetPointAt (float t)
	{
		t = Mathf.Clamp01 (t);
		return Vector3.Lerp (LineStart, LineEnd, t);
	}

	private void OnDrawGizmos ()
	{
		DrawCuboid (false);
	}

	private void OnDrawGizmosSelected ()
	{
		DrawCuboid (true);
	}

	private void DrawCuboid (bool selected)
	{
		// Circuit khud bhi main waypoints draw karta hai. Yahan se ek thin wireframe
		// draw karte hain taaki single waypoint select karne par bhi cuboid dikhe.
		// Selected = solid + wire, unselected = bas wire (kam clutter).
		Color c = gizmoColor;
		if (!selected)
		{
			c.a *= 0.5f;
		}

		Matrix4x4 prev = Gizmos.matrix;
		Gizmos.matrix = Matrix4x4.TRS (transform.position, transform.rotation, Vector3.one);

		Vector3 size = new Vector3 (
			Mathf.Max (0.01f, length),
			Mathf.Max (0.01f, visualHeight),
			Mathf.Max (0.01f, visualWidth)
		);

		if (selected)
		{
			Gizmos.color = c;
			Gizmos.DrawCube (Vector3.zero, size);
		}

		Color wire = c;
		wire.a = Mathf.Min (1f, c.a + 0.35f);
		Gizmos.color = wire;
		Gizmos.DrawWireCube (Vector3.zero, size);

		Gizmos.matrix = prev;
	}
}
