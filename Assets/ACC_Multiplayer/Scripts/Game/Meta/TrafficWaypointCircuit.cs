using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Open multi-lane waypoint graph for traffic AI.
///
/// Structure:
/// - <see cref="m_WaypointList"/> holds an open chain of "main" waypoints (intersections / nodes).
/// - Between every consecutive pair of main waypoints there is one <see cref="TrafficSegment"/>.
/// - A segment may contain any number of <see cref="TrafficLane"/>s (e.g. left lane, right lane, overtake lane).
/// - A lane is a polyline that goes from the start main waypoint through any number of mini-waypoints
///   to the end main waypoint. Mini-waypoints are Transforms so they can be dragged in the scene to
///   shape the lane to match the actual road.
/// </summary>
public class TrafficWaypointCircuit : MonoBehaviour
{
	public TrafficWaypointList m_WaypointList = new TrafficWaypointList ();
	[SerializeField] private List<TrafficSegment> m_Segments = new List<TrafficSegment> ();
	[SerializeField] private bool m_ShowGizmo = true;
	[SerializeField] private bool m_SmoothLanes = true;
	[SerializeField] private float m_MainWaypointGizmoRadius = 0.8f;
	[SerializeField] private float m_MiniWaypointGizmoRadius = 0.25f;
	[SerializeField, Range (2, 64)] private int m_LaneGizmoResolution = 16;
	[SerializeField] private Color m_MainWaypointColor = new Color (0.2f, 1f, 0.4f, 0.95f);

	[Header ("Auto-Distribute Lanes")]
	[Tooltip ("Auto-Distribute Lanes ko apply karne par har segment me kitni lanes banengi (evenly spaced t-values).")]
	[SerializeField, Range (1, 8)] private int m_DefaultLaneCount = 2;

	public List<Transform> Waypoints { get { return m_WaypointList.items; } }
	public List<TrafficSegment> Segments { get { return m_Segments; } }
	public bool ShowGizmo { get { return m_ShowGizmo; } }
	public bool SmoothLanes { get { return m_SmoothLanes; } }
	public int SegmentCount { get { return Mathf.Max (0, Waypoints.Count - 1); } }
	public int DefaultLaneCount { get { return Mathf.Max (1, m_DefaultLaneCount); } }

	public void EnsureSegments ()
	{
		int needed = SegmentCount;
		if (m_Segments == null)
		{
			m_Segments = new List<TrafficSegment> ();
		}
		while (m_Segments.Count < needed)
		{
			TrafficSegment seg = new TrafficSegment ();
			seg.lanes.Add (new TrafficLane ());
			m_Segments.Add (seg);
		}
		if (m_Segments.Count > needed)
		{
			m_Segments.RemoveRange (needed, m_Segments.Count - needed);
		}
	}

	/// <summary>Returns true if (segmentIndex, laneIndex) refers to a valid lane.</summary>
	public bool TryGetLane (int segmentIndex, int laneIndex, out TrafficLane lane)
	{
		lane = null;
		if (segmentIndex < 0 || segmentIndex >= SegmentCount)
		{
			return false;
		}
		if (m_Segments == null || segmentIndex >= m_Segments.Count)
		{
			return false;
		}
		TrafficSegment seg = m_Segments[segmentIndex];
		if (seg == null || laneIndex < 0 || laneIndex >= seg.lanes.Count)
		{
			return false;
		}
		lane = seg.lanes[laneIndex];
		return lane != null;
	}

	/// <summary>
	/// Returns the ordered world-space points of a lane:
	/// [ connectionPoint(start, lane.startT), lane.miniWaypoints..., connectionPoint(end, lane.endT) ]
	/// Skips null mini-waypoints. Connection points slide along the main waypoint's
	/// cuboid line (if it has a TrafficMainWaypoint with length > 0); otherwise
	/// falls back to the transform position — legacy single-point behaviour.
	/// </summary>
	public List<Vector3> BuildLanePoints (int segmentIndex, int laneIndex)
	{
		List<Vector3> points = new List<Vector3> ();
		if (!TryGetLane (segmentIndex, laneIndex, out TrafficLane lane))
		{
			return points;
		}
		Transform a = Waypoints[segmentIndex];
		Transform b = Waypoints[segmentIndex + 1];
		if (a != null)
		{
			points.Add (GetMainConnectionPoint (segmentIndex, lane.startT));
		}
		for (int i = 0; i < lane.miniWaypoints.Count; i++)
		{
			Transform m = lane.miniWaypoints[i];
			if (m != null)
			{
				points.Add (m.position);
			}
		}
		if (b != null)
		{
			points.Add (GetMainConnectionPoint (segmentIndex + 1, lane.endT));
		}
		return points;
	}

	/// <summary>
	/// Returns the world position where a lane should attach to main waypoint
	/// <paramref name="waypointIndex"/>. If the waypoint has a TrafficMainWaypoint
	/// (cuboid mode), <paramref name="t"/> 0..1 slides the connection along its
	/// line. Otherwise returns the transform position (legacy point mode).
	/// </summary>
	public Vector3 GetMainConnectionPoint (int waypointIndex, float t)
	{
		if (waypointIndex < 0 || waypointIndex >= Waypoints.Count)
		{
			return Vector3.zero;
		}
		Transform wp = Waypoints[waypointIndex];
		if (wp == null)
		{
			return Vector3.zero;
		}
		TrafficMainWaypoint tmw = wp.GetComponent<TrafficMainWaypoint> ();
		if (tmw == null || tmw.length <= 0.0001f)
		{
			return wp.position;
		}
		return tmw.GetPointAt (t);
	}

	private void OnDrawGizmos ()
	{
		DrawGizmos (false);
	}

	private void OnDrawGizmosSelected ()
	{
		DrawGizmos (true);
	}

	private void DrawGizmos (bool selected)
	{
		if (!m_ShowGizmo)
		{
			return;
		}
		m_WaypointList.circuit = this;
		EnsureSegments ();

		float mainR = Mathf.Max (0.05f, m_MainWaypointGizmoRadius);
		float miniR = Mathf.Max (0.02f, m_MiniWaypointGizmoRadius);
		int res = Mathf.Max (2, m_LaneGizmoResolution);

		// Lanes (drawn first so spheres render on top visually)
		for (int s = 0; s < SegmentCount; s++)
		{
			if (s >= m_Segments.Count)
			{
				break;
			}
			TrafficSegment seg = m_Segments[s];
			if (seg == null)
			{
				continue;
			}
			for (int l = 0; l < seg.lanes.Count; l++)
			{
				TrafficLane lane = seg.lanes[l];
				if (lane == null)
				{
					continue;
				}
				Color laneCol = lane.laneColor;
				if (!selected)
				{
					laneCol.a *= 0.55f;
				}

				List<Vector3> pts = BuildLanePoints (s, l);
				if (pts.Count >= 2)
				{
					Gizmos.color = laneCol;
					if (m_SmoothLanes && pts.Count >= 2)
					{
						DrawCatmullRomPolyline (pts, res);
					}
					else
					{
						for (int i = 0; i < pts.Count - 1; i++)
						{
							Gizmos.DrawLine (pts[i], pts[i + 1]);
						}
					}
				}

				// Mini-waypoint spheres
				Gizmos.color = laneCol;
				for (int m = 0; m < lane.miniWaypoints.Count; m++)
				{
					Transform mini = lane.miniWaypoints[m];
					if (mini == null)
					{
						continue;
					}
					Gizmos.DrawSphere (mini.position, miniR);
				}
			}
		}

		// Main waypoints — cuboid (with TrafficMainWaypoint) or fallback sphere.
		Color mainCol = m_MainWaypointColor;
		if (!selected)
		{
			mainCol.a *= 0.55f;
		}
		for (int i = 0; i < Waypoints.Count; i++)
		{
			Transform wp = Waypoints[i];
			if (wp == null)
			{
				continue;
			}
			TrafficMainWaypoint tmw = wp.GetComponent<TrafficMainWaypoint> ();
			if (tmw != null && tmw.length > 0.0001f)
			{
				// Cuboid mode — TrafficMainWaypoint draws its own cuboid via OnDrawGizmos.
				// We only stamp the centre + endpoints so the user knows where the line is.
				Gizmos.color = mainCol;
				Gizmos.DrawSphere (tmw.LineStart, mainR * 0.6f);
				Gizmos.DrawSphere (tmw.LineEnd, mainR * 0.6f);
				Gizmos.DrawLine (tmw.LineStart, tmw.LineEnd);
			}
			else
			{
				Gizmos.color = mainCol;
				Gizmos.DrawSphere (wp.position, mainR);
				Gizmos.DrawWireSphere (wp.position, mainR * 1.35f);
			}
		}

#if UNITY_EDITOR
		if (selected)
		{
			for (int i = 0; i < Waypoints.Count; i++)
			{
				Transform wp = Waypoints[i];
				if (wp == null)
				{
					continue;
				}
				Handles.Label (wp.position + Vector3.up * mainR * 2.0f, "M" + (i + 1).ToString ("000"));
			}
		}
#endif
	}

	private static void DrawCatmullRomPolyline (List<Vector3> pts, int res)
	{
		int n = pts.Count;
		if (n < 2)
		{
			return;
		}
		Vector3 prev = pts[0];
		for (int i = 0; i < n - 1; i++)
		{
			Vector3 p0 = (i > 0) ? pts[i - 1] : pts[0] - (pts[1] - pts[0]);
			Vector3 p1 = pts[i];
			Vector3 p2 = pts[i + 1];
			Vector3 p3 = (i + 2 < n) ? pts[i + 2] : pts[n - 1] + (pts[n - 1] - pts[n - 2]);

			for (int step = 1; step <= res; step++)
			{
				float t = step / (float)res;
				Vector3 next = CatmullRom (p0, p1, p2, p3, t);
				Gizmos.DrawLine (prev, next);
				prev = next;
			}
		}
	}

	private static Vector3 CatmullRom (Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
	{
		return 0.5f *
			   ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
				(-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
	}

	public enum LaneDirection
	{
		Forward,   // traverses segment S waypoint[S] → waypoint[S+1] (and chain ahead)
		Backward,  // traverses segment S waypoint[S+1] → waypoint[S] (and chain behind)
	}

	[Serializable]
	public class TrafficLane
	{
		public string laneName = "Lane";
		public Color laneColor = new Color (0.95f, 0.85f, 0.2f, 0.95f);
		public List<Transform> miniWaypoints = new List<Transform> ();
		// Where on the START main waypoint's cuboid line this lane attaches (0..1).
		// 0 = LineStart, 0.5 = center (legacy point), 1 = LineEnd. Center is default
		// so old scenes — where main waypoints had no cuboid — keep their look.
		[Range (0f, 1f)] public float startT = 0.5f;
		[Range (0f, 1f)] public float endT = 0.5f;
		// Travel direction along this lane. TrafficSpawner spawns the car at this
		// lane's "entry" end (start for Forward, end for Backward) and TrafficAIControl
		// follows the polyline accordingly.
		public LaneDirection direction = LaneDirection.Forward;
	}

	[Serializable]
	public class TrafficSegment
	{
		public List<TrafficLane> lanes = new List<TrafficLane> ();
	}

	[Serializable]
	public class TrafficWaypointList
	{
		public TrafficWaypointCircuit circuit;
		public List<Transform> items = new List<Transform> ();
	}
}

#if UNITY_EDITOR
[CustomEditor (typeof (TrafficWaypointCircuit))]
public class TrafficWaypointCircuitEditor :Editor
{
	private const string MainWaypointPrefix = "Main_";
	private const string SegmentContainerPrefix = "Segment_";
	private const string LaneContainerPrefix = "Lane_";
	private const string MiniWaypointPrefix = "Mini_";

	private bool m_ShowMainList = true;
	private List<bool> m_SegmentFoldouts = new List<bool> ();
	// Bulk mini-waypoint add count — shared across lanes; persists for the editor
	// session. User types it once, then clicks "Add xN" on any lane.
	private static int s_BulkMiniCount = 2;

	public override void OnInspectorGUI ()
	{
		DrawDefaultInspectorExcept ("m_WaypointList", "m_Segments");

		TrafficWaypointCircuit circuit = (TrafficWaypointCircuit)target;
		if (circuit == null)
		{
			return;
		}

		serializedObject.Update ();
		circuit.EnsureSegments ();

		EditorGUILayout.Space (8);
		DrawMainWaypoints (circuit);

		EditorGUILayout.Space (8);
		DrawSegments (circuit);

		serializedObject.ApplyModifiedProperties ();
	}

	private void DrawDefaultInspectorExcept (params string[] propsToHide)
	{
		serializedObject.Update ();
		SerializedProperty prop = serializedObject.GetIterator ();
		bool enterChildren = true;
		while (prop.NextVisible (enterChildren))
		{
			enterChildren = false;
			if (prop.name == "m_Script")
			{
				GUI.enabled = false;
				EditorGUILayout.PropertyField (prop);
				GUI.enabled = true;
				continue;
			}
			bool skip = false;
			for (int i = 0; i < propsToHide.Length; i++)
			{
				if (prop.name == propsToHide[i])
				{
					skip = true;
					break;
				}
			}
			if (!skip)
			{
				EditorGUILayout.PropertyField (prop, true);
			}
		}
		serializedObject.ApplyModifiedProperties ();
	}

	private void DrawMainWaypoints (TrafficWaypointCircuit circuit)
	{
		m_ShowMainList = EditorGUILayout.Foldout (m_ShowMainList, "Main Waypoints (" + circuit.Waypoints.Count + ")", true, EditorStyles.foldoutHeader);
		if (!m_ShowMainList)
		{
			return;
		}

		EditorGUI.indentLevel++;
		for (int i = 0; i < circuit.Waypoints.Count; i++)
		{
			EditorGUILayout.BeginHorizontal ();
			Transform current = circuit.Waypoints[i];
			Transform updated = (Transform)EditorGUILayout.ObjectField ("M" + (i + 1).ToString ("000"), current, typeof (Transform), true);
			if (updated != current)
			{
				Undo.RecordObject (circuit, "Change Main Waypoint");
				circuit.Waypoints[i] = updated;
				EditorUtility.SetDirty (circuit);
			}

			if (GUILayout.Button ("+", GUILayout.Width (22)))
			{
				AddMainWaypoint (circuit, i + 1);
				GUIUtility.ExitGUI ();
			}
			if (GUILayout.Button ("-", GUILayout.Width (22)))
			{
				RemoveMainWaypoint (circuit, i);
				GUIUtility.ExitGUI ();
			}
			EditorGUILayout.EndHorizontal ();
		}

		EditorGUILayout.BeginHorizontal ();
		if (GUILayout.Button ("Add Main Waypoint"))
		{
			AddMainWaypoint (circuit, circuit.Waypoints.Count);
		}
		if (GUILayout.Button ("Rebuild From Children"))
		{
			RebuildMainListFromChildren (circuit);
		}
		EditorGUILayout.EndHorizontal ();

		// Retrofit: legacy scenes had main waypoints as plain Transforms (point mode).
		// One click attaches a TrafficMainWaypoint to any waypoint missing one so
		// the cuboid line-attach feature works on old data too.
		if (GUILayout.Button ("Convert All Main Waypoints To Cuboid"))
		{
			ConvertMainWaypointsToCuboid (circuit);
		}

		// Auto-distribute lanes evenly across every cuboid (clears old mini-waypoints
		// so each lane is a clean straight line cuboid→cuboid).
		if (GUILayout.Button ("Auto-Distribute Lanes"))
		{
			AutoDistributeLanes (circuit);
		}
		EditorGUI.indentLevel--;
	}

	private static void ClearMiniWaypoints (TrafficWaypointCircuit.TrafficLane lane)
	{
		if (lane == null || lane.miniWaypoints == null)
		{
			return;
		}
		for (int i = 0; i < lane.miniWaypoints.Count; i++)
		{
			Transform m = lane.miniWaypoints[i];
			if (m != null)
			{
				Undo.DestroyObjectImmediate (m.gameObject);
			}
		}
		lane.miniWaypoints.Clear ();
	}

	private void AutoDistributeLanes (TrafficWaypointCircuit circuit)
	{
		int N = circuit.DefaultLaneCount;
		Undo.RegisterCompleteObjectUndo (circuit, "Auto-Distribute Lanes");
		circuit.EnsureSegments ();
		for (int s = 0; s < circuit.SegmentCount; s++)
		{
			if (s >= circuit.Segments.Count)
			{
				break;
			}
			TrafficWaypointCircuit.TrafficSegment seg = circuit.Segments[s];
			// Trim extra lanes (and tear down their authoring transforms).
			while (seg.lanes.Count > N)
			{
				int last = seg.lanes.Count - 1;
				DestroyLaneTransforms (circuit, s, seg.lanes[last]);
				seg.lanes.RemoveAt (last);
			}
			// Pad to N lanes.
			while (seg.lanes.Count < N)
			{
				TrafficWaypointCircuit.TrafficLane newLane = new TrafficWaypointCircuit.TrafficLane ();
				newLane.laneName = "Lane " + (char)('A' + seg.lanes.Count);
				newLane.laneColor = ColorForLaneIndex (seg.lanes.Count);
				seg.lanes.Add (newLane);
			}
			// Spread t-values evenly across the cuboid: lane k of N → (k + 0.5) / N.
			// 2 lanes → 0.25 / 0.75; 3 lanes → 0.166 / 0.5 / 0.833 — etc.
			// Mini-waypoints clear bhi karte hain — warna purane curved mini-waypoints
			// ki wajah se lanes "tedhi-medhi" reh jati hain even after the t-values
			// are reset. Auto-Distribute = "start fresh, straight cuboid-to-cuboid".
			for (int k = 0; k < N; k++)
			{
				float t = (k + 0.5f) / N;
				seg.lanes[k].startT = t;
				seg.lanes[k].endT = t;
				ClearMiniWaypoints (seg.lanes[k]);
			}
		}
		EditorUtility.SetDirty (circuit);
		Debug.Log ("[TrafficWaypointCircuit] Distributed " + N + " lanes across " + circuit.SegmentCount + " segments.");
	}

	private void ConvertMainWaypointsToCuboid (TrafficWaypointCircuit circuit)
	{
		int added = 0;
		for (int i = 0; i < circuit.Waypoints.Count; i++)
		{
			Transform wp = circuit.Waypoints[i];
			if (wp == null)
			{
				continue;
			}
			if (wp.GetComponent<TrafficMainWaypoint> () != null)
			{
				continue;
			}
			Undo.AddComponent<TrafficMainWaypoint> (wp.gameObject);
			added++;
		}
		EditorUtility.SetDirty (circuit);
		Debug.Log ("[TrafficWaypointCircuit] Added TrafficMainWaypoint to " + added + " waypoint(s).");
	}

	private void DrawSegments (TrafficWaypointCircuit circuit)
	{
		while (m_SegmentFoldouts.Count < circuit.Segments.Count)
		{
			m_SegmentFoldouts.Add (true);
		}

		EditorGUILayout.LabelField ("Segments (" + circuit.SegmentCount + ")", EditorStyles.boldLabel);

		for (int s = 0; s < circuit.SegmentCount; s++)
		{
			if (s >= circuit.Segments.Count)
			{
				break;
			}
			TrafficWaypointCircuit.TrafficSegment seg = circuit.Segments[s];

			EditorGUILayout.BeginVertical (EditorStyles.helpBox);

			string segLabel = "Segment " + (s + 1) + " : M" + (s + 1).ToString ("000") + " → M" + (s + 2).ToString ("000") + "  (" + seg.lanes.Count + " lane" + (seg.lanes.Count == 1 ? "" : "s") + ")";
			m_SegmentFoldouts[s] = EditorGUILayout.Foldout (m_SegmentFoldouts[s], segLabel, true);

			if (m_SegmentFoldouts[s])
			{
				EditorGUI.indentLevel++;
				for (int l = 0; l < seg.lanes.Count; l++)
				{
					DrawLane (circuit, s, l, seg.lanes[l]);
				}

				EditorGUILayout.BeginHorizontal ();
				if (GUILayout.Button ("Add Lane"))
				{
					Undo.RecordObject (circuit, "Add Traffic Lane");
					TrafficWaypointCircuit.TrafficLane newLane = new TrafficWaypointCircuit.TrafficLane ();
					newLane.laneName = "Lane " + (char)('A' + seg.lanes.Count);
					newLane.laneColor = ColorForLaneIndex (seg.lanes.Count);
					seg.lanes.Add (newLane);
					EditorUtility.SetDirty (circuit);
				}
				EditorGUILayout.EndHorizontal ();
				EditorGUI.indentLevel--;
			}

			EditorGUILayout.EndVertical ();
		}
	}

	private void DrawLane (TrafficWaypointCircuit circuit, int segmentIndex, int laneIndex, TrafficWaypointCircuit.TrafficLane lane)
	{
		EditorGUILayout.BeginVertical (EditorStyles.helpBox);
		EditorGUILayout.BeginHorizontal ();
		lane.laneName = EditorGUILayout.TextField ("Lane " + (laneIndex + 1), lane.laneName);
		lane.laneColor = EditorGUILayout.ColorField (GUIContent.none, lane.laneColor, true, true, false, GUILayout.Width (60));
		if (GUILayout.Button ("X", GUILayout.Width (22)))
		{
			Undo.RecordObject (circuit, "Remove Traffic Lane");
			DestroyLaneTransforms (circuit, segmentIndex, lane);
			circuit.Segments[segmentIndex].lanes.RemoveAt (laneIndex);
			EditorUtility.SetDirty (circuit);
			GUIUtility.ExitGUI ();
		}
		EditorGUILayout.EndHorizontal ();

		EditorGUI.indentLevel++;

		// Cuboid attach points — where on the start/end main waypoint's line this
		// lane connects. 0 = LineStart, 0.5 = centre (legacy point), 1 = LineEnd.
		EditorGUI.BeginChangeCheck ();
		float newStartT = EditorGUILayout.Slider ("Start Attach (t)", lane.startT, 0f, 1f);
		float newEndT   = EditorGUILayout.Slider ("End Attach (t)",   lane.endT,   0f, 1f);
		TrafficWaypointCircuit.LaneDirection newDir = (TrafficWaypointCircuit.LaneDirection)
			EditorGUILayout.EnumPopup ("Direction", lane.direction);
		if (EditorGUI.EndChangeCheck ())
		{
			Undo.RecordObject (circuit, "Edit Lane");
			lane.startT = newStartT;
			lane.endT   = newEndT;
			lane.direction = newDir;
			EditorUtility.SetDirty (circuit);
		}

		for (int i = 0; i < lane.miniWaypoints.Count; i++)
		{
			EditorGUILayout.BeginHorizontal ();
			Transform current = lane.miniWaypoints[i];
			Transform updated = (Transform)EditorGUILayout.ObjectField ("Mini " + (i + 1).ToString ("00"), current, typeof (Transform), true);
			if (updated != current)
			{
				Undo.RecordObject (circuit, "Change Mini Waypoint");
				lane.miniWaypoints[i] = updated;
				EditorUtility.SetDirty (circuit);
			}
			if (GUILayout.Button ("+", GUILayout.Width (22)))
			{
				AddMiniWaypoint (circuit, segmentIndex, lane, i + 1);
				GUIUtility.ExitGUI ();
			}
			if (GUILayout.Button ("-", GUILayout.Width (22)))
			{
				RemoveMiniWaypoint (circuit, lane, i);
				GUIUtility.ExitGUI ();
			}
			EditorGUILayout.EndHorizontal ();
		}

		EditorGUILayout.BeginHorizontal ();
		if (GUILayout.Button ("Add Mini Waypoint"))
		{
			AddMiniWaypoint (circuit, segmentIndex, lane, lane.miniWaypoints.Count);
		}
		// Bulk: count field + "Add xN" button. N minis ek hi click me create ho jaate
		// hain, last existing mini (ya start cuboid) aur end cuboid ke beech evenly
		// spaced. User ko har baar inspector ke through wapas aana nahi padta.
		s_BulkMiniCount = Mathf.Max (1, EditorGUILayout.IntField (s_BulkMiniCount, GUILayout.Width (40)));
		if (GUILayout.Button ("Add x" + s_BulkMiniCount, GUILayout.Width (80)))
		{
			AddMultipleMiniWaypoints (circuit, segmentIndex, lane, s_BulkMiniCount);
		}
		EditorGUILayout.EndHorizontal ();
		EditorGUI.indentLevel--;
		EditorGUILayout.EndVertical ();
	}

	private void AddMultipleMiniWaypoints (TrafficWaypointCircuit circuit, int segmentIndex, TrafficWaypointCircuit.TrafficLane lane, int count)
	{
		if (count <= 0)
		{
			return;
		}
		Undo.RegisterCompleteObjectUndo (circuit, "Add Multiple Mini Waypoints");

		Transform parent = EnsureLaneContainer (circuit, segmentIndex, lane);
		Vector3 a = circuit.GetMainConnectionPoint (segmentIndex, lane.startT);
		Vector3 b = circuit.GetMainConnectionPoint (segmentIndex + 1, lane.endT);

		// Anchor = last existing mini (if any) else the start cuboid t-point. New
		// minis fill the gap between anchor and the end cuboid t-point — evenly.
		Vector3 anchor = a;
		for (int i = lane.miniWaypoints.Count - 1; i >= 0; i--)
		{
			Transform m = lane.miniWaypoints[i];
			if (m != null)
			{
				anchor = m.position;
				break;
			}
		}

		for (int k = 1; k <= count; k++)
		{
			float t = (float)k / (count + 1);
			Vector3 pos = Vector3.Lerp (anchor, b, t);
			GameObject go = new GameObject (MiniWaypointPrefix + "tmp");
			Undo.RegisterCreatedObjectUndo (go, "Add Mini Waypoint");
			go.transform.SetParent (parent);
			go.transform.position = pos;
			lane.miniWaypoints.Add (go.transform);
		}
		RenumberMiniWaypoints (lane);
		EditorUtility.SetDirty (circuit);
	}

	// ---------- Authoring helpers ----------

	private void AddMainWaypoint (TrafficWaypointCircuit circuit, int insertIndex)
	{
		Undo.RegisterCompleteObjectUndo (circuit, "Add Main Waypoint");
		Vector3 pos = SuggestMainWaypointPosition (circuit, insertIndex);
		GameObject go = new GameObject (MainWaypointPrefix + "tmp");
		Undo.RegisterCreatedObjectUndo (go, "Add Main Waypoint");
		go.transform.SetParent (circuit.transform);
		go.transform.position = pos;
		// Cuboid main waypoint — lanes can attach anywhere along its X-axis line.
		Undo.AddComponent<TrafficMainWaypoint> (go);

		insertIndex = Mathf.Clamp (insertIndex, 0, circuit.Waypoints.Count);
		circuit.Waypoints.Insert (insertIndex, go.transform);
		RenumberMainWaypoints (circuit);
		circuit.EnsureSegments ();
		EditorUtility.SetDirty (circuit);

		Selection.activeTransform = go.transform;
		if (SceneView.lastActiveSceneView != null)
		{
			SceneView.lastActiveSceneView.pivot = pos + new Vector3 (0, 10, 0);
			SceneView.lastActiveSceneView.Repaint ();
		}
	}

	private void RemoveMainWaypoint (TrafficWaypointCircuit circuit, int index)
	{
		if (index < 0 || index >= circuit.Waypoints.Count)
		{
			return;
		}
		Undo.RegisterCompleteObjectUndo (circuit, "Remove Main Waypoint");
		Transform wp = circuit.Waypoints[index];
		circuit.Waypoints.RemoveAt (index);
		if (wp != null)
		{
			Undo.DestroyObjectImmediate (wp.gameObject);
		}
		RenumberMainWaypoints (circuit);
		circuit.EnsureSegments ();
		EditorUtility.SetDirty (circuit);
	}

	private void AddMiniWaypoint (TrafficWaypointCircuit circuit, int segmentIndex, TrafficWaypointCircuit.TrafficLane lane, int insertIndex)
	{
		Undo.RegisterCompleteObjectUndo (circuit, "Add Mini Waypoint");

		Transform parent = EnsureLaneContainer (circuit, segmentIndex, lane);
		Vector3 pos = SuggestMiniWaypointPosition (circuit, segmentIndex, lane, insertIndex);
		GameObject go = new GameObject (MiniWaypointPrefix + (lane.miniWaypoints.Count + 1).ToString ("00"));
		Undo.RegisterCreatedObjectUndo (go, "Add Mini Waypoint");
		go.transform.SetParent (parent);
		go.transform.position = pos;

		insertIndex = Mathf.Clamp (insertIndex, 0, lane.miniWaypoints.Count);
		lane.miniWaypoints.Insert (insertIndex, go.transform);
		RenumberMiniWaypoints (lane);
		EditorUtility.SetDirty (circuit);

		Selection.activeTransform = go.transform;
	}

	private void RemoveMiniWaypoint (TrafficWaypointCircuit circuit, TrafficWaypointCircuit.TrafficLane lane, int index)
	{
		if (index < 0 || index >= lane.miniWaypoints.Count)
		{
			return;
		}
		Undo.RegisterCompleteObjectUndo (circuit, "Remove Mini Waypoint");
		Transform mini = lane.miniWaypoints[index];
		lane.miniWaypoints.RemoveAt (index);
		if (mini != null)
		{
			Undo.DestroyObjectImmediate (mini.gameObject);
		}
		RenumberMiniWaypoints (lane);
		EditorUtility.SetDirty (circuit);
	}

	private void DestroyLaneTransforms (TrafficWaypointCircuit circuit, int segmentIndex, TrafficWaypointCircuit.TrafficLane lane)
	{
		// Destroy the lane container (if any) along with all mini-waypoint children.
		// Mini-waypoints that live outside the container are left alone (user-managed).
		Transform segmentContainer = FindChildByName (circuit.transform, SegmentContainerPrefix + (segmentIndex + 1).ToString ("000"));
		if (segmentContainer == null)
		{
			return;
		}
		Transform laneContainer = FindChildByName (segmentContainer, LaneContainerPrefix + SafeLaneId (lane));
		if (laneContainer != null)
		{
			Undo.DestroyObjectImmediate (laneContainer.gameObject);
		}
	}

	private Transform EnsureLaneContainer (TrafficWaypointCircuit circuit, int segmentIndex, TrafficWaypointCircuit.TrafficLane lane)
	{
		string segName = SegmentContainerPrefix + (segmentIndex + 1).ToString ("000");
		Transform segContainer = FindChildByName (circuit.transform, segName);
		if (segContainer == null)
		{
			GameObject sgo = new GameObject (segName);
			Undo.RegisterCreatedObjectUndo (sgo, "Create Segment Container");
			sgo.transform.SetParent (circuit.transform);
			sgo.transform.localPosition = Vector3.zero;
			segContainer = sgo.transform;
		}
		string laneName = LaneContainerPrefix + SafeLaneId (lane);
		Transform laneContainer = FindChildByName (segContainer, laneName);
		if (laneContainer == null)
		{
			GameObject lgo = new GameObject (laneName);
			Undo.RegisterCreatedObjectUndo (lgo, "Create Lane Container");
			lgo.transform.SetParent (segContainer);
			lgo.transform.localPosition = Vector3.zero;
			laneContainer = lgo.transform;
		}
		return laneContainer;
	}

	private static string SafeLaneId (TrafficWaypointCircuit.TrafficLane lane)
	{
		if (lane == null || string.IsNullOrEmpty (lane.laneName))
		{
			return "X";
		}
		return lane.laneName.Replace (' ', '_');
	}

	private static Transform FindChildByName (Transform parent, string name)
	{
		for (int i = 0; i < parent.childCount; i++)
		{
			Transform c = parent.GetChild (i);
			if (c.name == name)
			{
				return c;
			}
		}
		return null;
	}

	private void RenumberMainWaypoints (TrafficWaypointCircuit circuit)
	{
		for (int i = 0; i < circuit.Waypoints.Count; i++)
		{
			Transform wp = circuit.Waypoints[i];
			if (wp == null)
			{
				continue;
			}
			wp.name = MainWaypointPrefix + (i + 1).ToString ("000");
			wp.SetSiblingIndex (i);
		}
	}

	private void RenumberMiniWaypoints (TrafficWaypointCircuit.TrafficLane lane)
	{
		for (int i = 0; i < lane.miniWaypoints.Count; i++)
		{
			Transform m = lane.miniWaypoints[i];
			if (m == null)
			{
				continue;
			}
			m.name = MiniWaypointPrefix + (i + 1).ToString ("00");
			m.SetSiblingIndex (i);
		}
	}

	private Vector3 SuggestMainWaypointPosition (TrafficWaypointCircuit circuit, int insertIndex)
	{
		int count = circuit.Waypoints.Count;
		if (count == 0)
		{
			return circuit.transform.position;
		}
		if (insertIndex <= 0)
		{
			Transform first = circuit.Waypoints[0];
			return first != null ? first.position + first.forward * -5f : circuit.transform.position;
		}
		if (insertIndex >= count)
		{
			Transform last = circuit.Waypoints[count - 1];
			return last != null ? last.position + last.forward * 5f : circuit.transform.position;
		}
		Transform a = circuit.Waypoints[insertIndex - 1];
		Transform b = circuit.Waypoints[insertIndex];
		if (a != null && b != null)
		{
			return (a.position + b.position) * 0.5f;
		}
		return circuit.transform.position;
	}

	private Vector3 SuggestMiniWaypointPosition (TrafficWaypointCircuit circuit, int segmentIndex, TrafficWaypointCircuit.TrafficLane lane, int insertIndex)
	{
		List<Vector3> pts = new List<Vector3> ();
		Transform a = circuit.Waypoints[segmentIndex];
		Transform b = circuit.Waypoints[segmentIndex + 1];
		if (a != null)
		{
			pts.Add (a.position);
		}
		for (int i = 0; i < lane.miniWaypoints.Count; i++)
		{
			if (lane.miniWaypoints[i] != null)
			{
				pts.Add (lane.miniWaypoints[i].position);
			}
		}
		if (b != null)
		{
			pts.Add (b.position);
		}
		if (pts.Count == 0)
		{
			return circuit.transform.position;
		}
		int idx = Mathf.Clamp (insertIndex + 1, 1, pts.Count - 1);
		if (pts.Count == 1)
		{
			return pts[0];
		}
		return (pts[idx - 1] + pts[Mathf.Min (idx, pts.Count - 1)]) * 0.5f;
	}

	private void RebuildMainListFromChildren (TrafficWaypointCircuit circuit)
	{
		Undo.RegisterCompleteObjectUndo (circuit, "Rebuild Main Waypoint List");
		circuit.Waypoints.Clear ();
		for (int i = 0; i < circuit.transform.childCount; i++)
		{
			Transform child = circuit.transform.GetChild (i);
			if (child.name.StartsWith (MainWaypointPrefix))
			{
				circuit.Waypoints.Add (child);
			}
		}
		RenumberMainWaypoints (circuit);
		circuit.EnsureSegments ();
		EditorUtility.SetDirty (circuit);
	}

	private static Color ColorForLaneIndex (int laneIndex)
	{
		Color[] palette = new Color[]
		{
			new Color (0.95f, 0.85f, 0.2f, 0.95f),  // yellow
			new Color (0.2f, 0.7f, 1f, 0.95f),      // cyan
			new Color (1f, 0.4f, 0.4f, 0.95f),      // red
			new Color (0.6f, 1f, 0.4f, 0.95f),      // green
			new Color (1f, 0.5f, 1f, 0.95f),        // magenta
			new Color (1f, 0.7f, 0.2f, 0.95f),      // orange
		};
		return palette[laneIndex % palette.Length];
	}
}
#endif
