using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public class OpenWorldTerrainOptimizer : EditorWindow
{
	private enum TerrainPreset
	{
		MobileBalanced,
		MobileLowEnd,
		WindowsBalanced,
		Custom
	}

	private TerrainPreset preset = TerrainPreset.MobileBalanced;
	private bool includeInactive = true;
	private bool applyDrawInstanced = true;
	private bool applyTerrainDraw = true;
	private bool applyTreesAndDetails = true;
	private bool applyRenderingCost = true;
	private bool setupRuntimeStreamer = true;
	private bool setupObjectCulling = true;

	private float heightmapPixelError = 25f;
	private float basemapDistance = 140f;
	private float detailDistance = 70f;
	private float detailDensity = 0.45f;
	private float treeDistance = 250f;
	private float treeBillboardDistance = 80f;
	private float treeCrossFadeLength = 5f;
	private int maxMeshTrees = 50;
	private ShadowCastingMode terrainShadowCasting = ShadowCastingMode.Off;
	private ReflectionProbeUsage reflectionProbeUsage = ReflectionProbeUsage.Off;

	private int activeNeighborRadius = 1;
	private int colliderNeighborRadius = 1;
	private float refreshInterval = 0.15f;
	private int objectNeighborRadius = 1;
	private float smallObjectDistance = 80f;
	private float mediumObjectDistance = 180f;
	private float largeObjectDistance = 420f;
	private float largeObjectSize = 18f;

	private Vector2 scroll;
	private Terrain[] scannedTerrains = new Terrain[0];
	private Renderer[] scannedStreamableRenderers = new Renderer[0];

	[MenuItem("Tools/Open World Terrain Optimizer")]
	public static void Open()
	{
		GetWindow<OpenWorldTerrainOptimizer>("Terrain Optimizer");
	}

	private void OnEnable()
	{
		ApplyPreset(TerrainPreset.MobileBalanced);
		ScanTerrains();
	}

	private void OnGUI()
	{
		scroll = EditorGUILayout.BeginScrollView(scroll);

		EditorGUILayout.LabelField("Open World Terrain Optimizer", EditorStyles.boldLabel);
		EditorGUILayout.HelpBox(
			"Open the India scene, scan, then apply. This edits all Terrain components in the open scene and is undoable with Ctrl+Z.",
			MessageType.Info);

		includeInactive = EditorGUILayout.ToggleLeft("Include inactive terrains", includeInactive);

		EditorGUILayout.Space(6);
		if (GUILayout.Button("Scan Open Scene", GUILayout.Height(28)))
			ScanTerrains();

		EditorGUILayout.LabelField("Terrains found", scannedTerrains.Length.ToString());
		EditorGUILayout.LabelField("Streamable renderers found", scannedStreamableRenderers.Length.ToString());
		DrawScanSummary();

		EditorGUILayout.Space(10);
		EditorGUI.BeginChangeCheck();
		preset = (TerrainPreset)EditorGUILayout.EnumPopup("Preset", preset);
		if (EditorGUI.EndChangeCheck() && preset != TerrainPreset.Custom)
			ApplyPreset(preset);

		EditorGUILayout.Space(6);
		applyDrawInstanced = EditorGUILayout.ToggleLeft("Enable Draw Instanced", applyDrawInstanced);
		applyTerrainDraw = EditorGUILayout.ToggleLeft("Apply heightmap/base map distances", applyTerrainDraw);
		applyTreesAndDetails = EditorGUILayout.ToggleLeft("Apply trees/details distances and density", applyTreesAndDetails);
		applyRenderingCost = EditorGUILayout.ToggleLeft("Apply terrain shadow/reflection settings", applyRenderingCost);
		setupRuntimeStreamer = EditorGUILayout.ToggleLeft("Add/update TerrainChunkStreamer in scene", setupRuntimeStreamer);
		using (new EditorGUI.DisabledScope(!setupRuntimeStreamer))
			setupObjectCulling = EditorGUILayout.ToggleLeft("Enable distance culling for static/decorative scene objects", setupObjectCulling);

		EditorGUILayout.Space(8);
		using (new EditorGUI.DisabledScope(preset != TerrainPreset.Custom))
		{
			EditorGUILayout.LabelField("Terrain Draw", EditorStyles.boldLabel);
			heightmapPixelError = EditorGUILayout.Slider("Heightmap Pixel Error", heightmapPixelError, 1f, 60f);
			basemapDistance = EditorGUILayout.Slider("Base Map Distance", basemapDistance, 40f, 1000f);

			EditorGUILayout.Space(4);
			EditorGUILayout.LabelField("Trees And Details", EditorStyles.boldLabel);
			detailDistance = EditorGUILayout.Slider("Detail Distance", detailDistance, 0f, 250f);
			detailDensity = EditorGUILayout.Slider("Detail Density", detailDensity, 0f, 1f);
			treeDistance = EditorGUILayout.Slider("Tree Distance", treeDistance, 0f, 800f);
			treeBillboardDistance = EditorGUILayout.Slider("Tree Billboard Start", treeBillboardDistance, 0f, 250f);
			treeCrossFadeLength = EditorGUILayout.Slider("Tree Cross Fade Length", treeCrossFadeLength, 0f, 20f);
			maxMeshTrees = EditorGUILayout.IntSlider("Max Mesh Trees", maxMeshTrees, 0, 500);

			EditorGUILayout.Space(4);
			EditorGUILayout.LabelField("Rendering Cost", EditorStyles.boldLabel);
			terrainShadowCasting = (ShadowCastingMode)EditorGUILayout.EnumPopup("Shadow Casting", terrainShadowCasting);
			reflectionProbeUsage = (ReflectionProbeUsage)EditorGUILayout.EnumPopup("Reflection Probes", reflectionProbeUsage);

			EditorGUILayout.Space(4);
			EditorGUILayout.LabelField("Runtime Streaming", EditorStyles.boldLabel);
			activeNeighborRadius = EditorGUILayout.IntSlider("Active Neighbor Radius", activeNeighborRadius, 0, 3);
			colliderNeighborRadius = EditorGUILayout.IntSlider("Collider Neighbor Radius", colliderNeighborRadius, 0, activeNeighborRadius);
			refreshInterval = EditorGUILayout.Slider("Refresh Interval", refreshInterval, 0.1f, 1f);

			EditorGUILayout.Space(4);
			EditorGUILayout.LabelField("Object Distance Culling", EditorStyles.boldLabel);
			objectNeighborRadius = EditorGUILayout.IntSlider("Object Neighbor Radius", objectNeighborRadius, 0, 3);
			smallObjectDistance = EditorGUILayout.Slider("Small Object Distance", smallObjectDistance, 20f, 300f);
			mediumObjectDistance = EditorGUILayout.Slider("Medium Object Distance", mediumObjectDistance, 60f, 600f);
			largeObjectDistance = EditorGUILayout.Slider("Large Object Distance", largeObjectDistance, 120f, 1200f);
			largeObjectSize = EditorGUILayout.Slider("Large Object Size", largeObjectSize, 4f, 60f);
		}

		EditorGUILayout.Space(12);
		GUI.backgroundColor = new Color(0.65f, 1f, 0.65f);
		if (GUILayout.Button("Apply To All Terrains", GUILayout.Height(36)))
			ApplyToTerrains();
		GUI.backgroundColor = Color.white;

		EditorGUILayout.HelpBox(
			"Recommended for India: Mobile Balanced first. If FPS is still weak, try Mobile Low End. Save the scene after testing.",
			MessageType.None);

		EditorGUILayout.EndScrollView();
	}

	private void DrawScanSummary()
	{
		if (scannedTerrains.Length == 0)
			return;

		int instancingOff = scannedTerrains.Count(t => t != null && !t.drawInstanced);
		int shadowCasters = scannedTerrains.Count(t => t != null && t.shadowCastingMode != ShadowCastingMode.Off);
		int highDetails = scannedTerrains.Count(t => t != null && t.detailObjectDistance > 80f);
		int highTrees = scannedTerrains.Count(t => t != null && t.treeDistance > 300f);

		EditorGUILayout.LabelField("Draw Instanced OFF", instancingOff.ToString());
		EditorGUILayout.LabelField("Terrain shadows not OFF", shadowCasters.ToString());
		EditorGUILayout.LabelField("Detail distance > 80", highDetails.ToString());
		EditorGUILayout.LabelField("Tree distance > 300", highTrees.ToString());
	}

	private void ScanTerrains()
	{
		scannedTerrains = GetSceneTerrains(includeInactive)
			.OrderBy(t => t.name)
			.ToArray();
		scannedStreamableRenderers = GetSceneRenderers(includeInactive)
			.Where(IsLikelyStreamableRenderer)
			.OrderBy(r => r.name)
			.ToArray();
		Repaint();
	}

	private void ApplyToTerrains()
	{
		ScanTerrains();
		if (scannedTerrains.Length == 0)
		{
			EditorUtility.DisplayDialog("No terrains found", "Open the India scene first, then scan again.", "OK");
			return;
		}

		int changed = 0;
		foreach (Terrain terrain in scannedTerrains)
		{
			if (terrain == null)
				continue;

			Undo.RecordObject(terrain, "Optimize Open World Terrain");

			if (applyDrawInstanced)
				terrain.drawInstanced = true;

			if (applyTerrainDraw)
			{
				terrain.heightmapPixelError = heightmapPixelError;
				terrain.basemapDistance = basemapDistance;
			}

			if (applyTreesAndDetails)
			{
				terrain.detailObjectDistance = detailDistance;
				terrain.detailObjectDensity = detailDensity;
				terrain.treeDistance = treeDistance;
				terrain.treeBillboardDistance = treeBillboardDistance;
				terrain.treeCrossFadeLength = treeCrossFadeLength;
				terrain.treeMaximumFullLODCount = maxMeshTrees;
			}

			if (applyRenderingCost)
			{
				terrain.shadowCastingMode = terrainShadowCasting;
				terrain.reflectionProbeUsage = reflectionProbeUsage;
			}

			terrain.allowAutoConnect = true;
			terrain.groupingID = 0;

			EditorUtility.SetDirty(terrain);
			changed++;
		}

		int streamerCount = 0;
		if (setupRuntimeStreamer)
			streamerCount = AddOrUpdateRuntimeStreamer(scannedTerrains);

		EditorSceneManager.MarkAllScenesDirty();
		ScanTerrains();

		EditorUtility.DisplayDialog(
			"Terrain optimization applied",
			$"Terrains updated: {changed}\nTerrainChunkStreamer updated: {streamerCount}\n\nPress Ctrl+S to save the scene. Ctrl+Z can undo scene changes.",
			"OK");
	}

	private int AddOrUpdateRuntimeStreamer(Terrain[] terrains)
	{
		TerrainChunkStreamer streamer = FindObjectOfType<TerrainChunkStreamer>(true);
		if (streamer == null)
		{
			GameObject go = new GameObject("TerrainChunkStreamer");
			Undo.RegisterCreatedObjectUndo(go, "Create TerrainChunkStreamer");
			streamer = Undo.AddComponent<TerrainChunkStreamer>(go);
		}
		else
		{
			Undo.RecordObject(streamer, "Update TerrainChunkStreamer");
		}

		SerializedObject serialized = new SerializedObject(streamer);
		SetBool(serialized, "AutoCollectActiveTerrainsOnAwake", false);
		SetBool(serialized, "UseWindowsSettings", false);
		SetBool(serialized, "StreamSceneRenderers", setupObjectCulling);
		SetBool(serialized, "AutoCollectSceneRenderersOnAwake", true);
		SetBool(serialized, "DisableDecorativeCollidersWithRenderers", true);
		ApplyStreamingProfile(serialized.FindProperty("Mobile"));
		ApplyObjectStreamingProfile(serialized.FindProperty("MobileObjects"));
		AssignTerrainArray(serialized.FindProperty("TerrainChunks"), terrains);
		serialized.ApplyModifiedPropertiesWithoutUndo();

		EditorUtility.SetDirty(streamer);
		return 1;
	}

	private static void SetBool(SerializedObject serialized, string propertyName, bool value)
	{
		SerializedProperty property = serialized.FindProperty(propertyName);
		if (property != null)
			property.boolValue = value;
	}

	private void ApplyStreamingProfile(SerializedProperty profile)
	{
		if (profile == null)
			return;

		profile.FindPropertyRelative("ActiveNeighborRadius").intValue = activeNeighborRadius;
		profile.FindPropertyRelative("ColliderNeighborRadius").intValue = Mathf.Clamp(colliderNeighborRadius, 0, activeNeighborRadius);
		profile.FindPropertyRelative("RefreshInterval").floatValue = refreshInterval;
		profile.FindPropertyRelative("HeightmapPixelError").floatValue = heightmapPixelError;
		profile.FindPropertyRelative("BaseMapDistance").floatValue = basemapDistance;
		profile.FindPropertyRelative("DetailDistance").floatValue = detailDistance;
		profile.FindPropertyRelative("DetailDensity").floatValue = detailDensity;
		profile.FindPropertyRelative("TreeDistance").floatValue = treeDistance;
		profile.FindPropertyRelative("BillboardStart").floatValue = treeBillboardDistance;
		profile.FindPropertyRelative("MaxMeshTrees").intValue = maxMeshTrees;
	}

	private void ApplyObjectStreamingProfile(SerializedProperty profile)
	{
		if (profile == null)
			return;

		profile.FindPropertyRelative("ObjectNeighborRadius").intValue = objectNeighborRadius;
		profile.FindPropertyRelative("SmallObjectDistance").floatValue = smallObjectDistance;
		profile.FindPropertyRelative("MediumObjectDistance").floatValue = Mathf.Max(smallObjectDistance, mediumObjectDistance);
		profile.FindPropertyRelative("LargeObjectDistance").floatValue = Mathf.Max(mediumObjectDistance, largeObjectDistance);
		profile.FindPropertyRelative("LargeObjectSize").floatValue = largeObjectSize;
	}

	private static void AssignTerrainArray(SerializedProperty arrayProperty, Terrain[] terrains)
	{
		if (arrayProperty == null || !arrayProperty.isArray)
			return;

		arrayProperty.arraySize = terrains.Length;
		for (int i = 0; i < terrains.Length; i++)
			arrayProperty.GetArrayElementAtIndex(i).objectReferenceValue = terrains[i];
	}

	private void ApplyPreset(TerrainPreset targetPreset)
	{
		switch (targetPreset)
		{
			case TerrainPreset.MobileLowEnd:
				heightmapPixelError = 40f;
				basemapDistance = 100f;
				detailDistance = 35f;
				detailDensity = 0.25f;
				treeDistance = 140f;
				treeBillboardDistance = 45f;
				treeCrossFadeLength = 3f;
				maxMeshTrees = 20;
				activeNeighborRadius = 1;
				colliderNeighborRadius = 1;
				refreshInterval = 0.15f;
				objectNeighborRadius = 1;
				smallObjectDistance = 50f;
				mediumObjectDistance = 120f;
				largeObjectDistance = 280f;
				largeObjectSize = 18f;
				break;

			case TerrainPreset.WindowsBalanced:
				heightmapPixelError = 12f;
				basemapDistance = 400f;
				detailDistance = 120f;
				detailDensity = 0.8f;
				treeDistance = 500f;
				treeBillboardDistance = 120f;
				treeCrossFadeLength = 5f;
				maxMeshTrees = 150;
				activeNeighborRadius = 2;
				colliderNeighborRadius = 1;
				refreshInterval = 0.25f;
				objectNeighborRadius = 2;
				smallObjectDistance = 150f;
				mediumObjectDistance = 350f;
				largeObjectDistance = 800f;
				largeObjectSize = 18f;
				break;

			default:
				heightmapPixelError = 25f;
				basemapDistance = 140f;
				detailDistance = 70f;
				detailDensity = 0.45f;
				treeDistance = 250f;
				treeBillboardDistance = 80f;
				treeCrossFadeLength = 5f;
				maxMeshTrees = 50;
				activeNeighborRadius = 1;
				colliderNeighborRadius = 1;
				refreshInterval = 0.15f;
				objectNeighborRadius = 1;
				smallObjectDistance = 80f;
				mediumObjectDistance = 180f;
				largeObjectDistance = 420f;
				largeObjectSize = 18f;
				break;
		}

		terrainShadowCasting = ShadowCastingMode.Off;
		reflectionProbeUsage = ReflectionProbeUsage.Off;
	}

	private static IEnumerable<Terrain> GetSceneTerrains(bool includeInactiveObjects)
	{
#if UNITY_2023_1_OR_NEWER
		return Object.FindObjectsByType<Terrain>(
			includeInactiveObjects ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
			FindObjectsSortMode.None)
			.Where(IsEditableSceneObject);
#else
		if (!includeInactiveObjects)
			return Object.FindObjectsOfType<Terrain>().Where(IsEditableSceneObject);

		return Resources.FindObjectsOfTypeAll<Terrain>().Where(IsEditableSceneObject);
#endif
	}

	private static bool IsEditableSceneObject(Terrain terrain)
	{
		return terrain != null &&
			terrain.gameObject.scene.IsValid() &&
			!EditorUtility.IsPersistent(terrain) &&
			(terrain.hideFlags & HideFlags.NotEditable) == 0 &&
			(terrain.hideFlags & HideFlags.HideAndDontSave) == 0;
	}

	private static IEnumerable<Renderer> GetSceneRenderers(bool includeInactiveObjects)
	{
#if UNITY_2023_1_OR_NEWER
		return Object.FindObjectsByType<Renderer>(
			includeInactiveObjects ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
			FindObjectsSortMode.None)
			.Where(IsEditableSceneRenderer);
#else
		if (!includeInactiveObjects)
			return Object.FindObjectsOfType<Renderer>().Where(IsEditableSceneRenderer);

		return Resources.FindObjectsOfTypeAll<Renderer>().Where(IsEditableSceneRenderer);
#endif
	}

	private static bool IsEditableSceneRenderer(Renderer renderer)
	{
		return renderer != null &&
			renderer.gameObject.scene.IsValid() &&
			!EditorUtility.IsPersistent(renderer) &&
			(renderer.hideFlags & HideFlags.NotEditable) == 0 &&
			(renderer.hideFlags & HideFlags.HideAndDontSave) == 0;
	}

	private static bool IsLikelyStreamableRenderer(Renderer renderer)
	{
		if (renderer == null || renderer is ParticleSystemRenderer || renderer is SkinnedMeshRenderer)
			return false;

		if (renderer.GetComponent<Terrain>() != null || renderer.GetComponent<TerrainCollider>() != null)
			return false;

		string name = GetHierarchyName(renderer.transform).ToLowerInvariant();
		if (IsProtectedGameplayName(name))
			return false;

		return renderer.gameObject.isStatic || LooksStaticOrDecorative(name);
	}

	private static bool LooksStaticOrDecorative(string name)
	{
		return name.Contains("tree") || name.Contains("plant") || name.Contains("pflanze") ||
			name.Contains("grass") || name.Contains("bush") || name.Contains("fence") ||
			name.Contains("barrier") || name.Contains("barricade") || name.Contains("box") ||
			name.Contains("sphere") || name.Contains("cylinder") || name.Contains("polysurface") ||
			name.Contains("object") || name.Contains("group") || name.Contains("plane") ||
			name.Contains("building") || name.Contains("house") || name.Contains("shop") ||
			name.Contains("motel") || name.Contains("static");
	}

	private static bool IsProtectedGameplayName(string name)
	{
		return name.Contains("player") || name.Contains("car") || name.Contains("traffic") ||
			name.Contains("waypoint") || name.Contains("checkpoint") || name.Contains("spawn") ||
			name.Contains("gamecontroller") || name.Contains("camera") || name.Contains("canvas") ||
			name.Contains("ui") || name.Contains("minimap") || name.Contains("light") ||
			name.Contains("road") || name.Contains("lane") || name.Contains("track") ||
			name.Contains("bridge") || name.Contains("tunnel") || name.Contains("worldcollider");
	}

	private static string GetHierarchyName(Transform transform)
	{
		if (transform == null)
			return string.Empty;

		string value = transform.name;
		Transform parent = transform.parent;
		int depth = 0;
		while (parent != null && depth < 3)
		{
			value = parent.name + "/" + value;
			parent = parent.parent;
			depth++;
		}

		return value;
	}
}
