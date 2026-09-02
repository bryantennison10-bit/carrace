using UnityEngine;

/// <summary>
/// Keeps only nearby Terrain chunks active for mobile open-world scenes.
/// Add this to an always-active scene object and assign all terrain chunks.
/// </summary>
public class TerrainChunkStreamer : MonoBehaviour
{
	[SerializeField] Transform Player;
	[SerializeField] Terrain[] TerrainChunks;
	[SerializeField] bool AutoCollectActiveTerrainsOnAwake = true;
	[SerializeField] bool UseWindowsSettings = false;   //Unchecked = mobile, checked = Windows.
	[SerializeField] bool StreamSceneRenderers = true;
	[SerializeField] bool AutoCollectSceneRenderersOnAwake = true;
	[SerializeField] Renderer[] SceneRenderers;
	[SerializeField] bool DisableDecorativeCollidersWithRenderers = true;

	[Header("Mobile Profile")]
	[SerializeField] TerrainStreamingProfile Mobile = new TerrainStreamingProfile {
		ActiveNeighborRadius = 1,
		ColliderNeighborRadius = 1,   // neighbors pre-enabled → no fall-through on chunk transition
		RefreshInterval = 0.15f,      // faster collider response
		HeightmapPixelError = 25f,
		BaseMapDistance = 140f,
		DetailDistance = 90f,         // details visible from further
		DetailDensity = 0.45f,
		TreeDistance = 350f,
		BillboardStart = 80f,
		MaxMeshTrees = 50
	};

	[Header("Mobile Object Culling")]
	[SerializeField] ObjectStreamingProfile MobileObjects = new ObjectStreamingProfile {
		ObjectNeighborRadius = 1,
		SmallObjectDistance = 80f,
		MediumObjectDistance = 180f,
		LargeObjectDistance = 420f,
		LargeObjectSize = 18f
	};

	[Header("Windows Profile")]
	[SerializeField] TerrainStreamingProfile Windows = new TerrainStreamingProfile {
		ActiveNeighborRadius = 2,
		ColliderNeighborRadius = 1,
		RefreshInterval = 0.35f,
		HeightmapPixelError = 10f,
		BaseMapDistance = 400f,
		DetailDistance = 120f,
		DetailDensity = 1f,
		TreeDistance = 600f,
		BillboardStart = 120f,
		MaxMeshTrees = 250
	};

	[Header("Windows Object Culling")]
	[SerializeField] ObjectStreamingProfile WindowsObjects = new ObjectStreamingProfile {
		ObjectNeighborRadius = 2,
		SmallObjectDistance = 150f,
		MediumObjectDistance = 350f,
		LargeObjectDistance = 800f,
		LargeObjectSize = 18f
	};

	TerrainState[] States;
	ObjectState[] ObjectStates;
	float NextRefreshTime;
	int CurrentTerrainIndex = -1;
	bool PlayerResolved;   // true once we have the actual car, not just a camera fallback

	TerrainStreamingProfile ActiveProfile { get { return UseWindowsSettings ? Windows : Mobile; } }
	ObjectStreamingProfile ActiveObjectProfile { get { return UseWindowsSettings ? WindowsObjects : MobileObjects; } }

	void OnValidate ()
	{
		Mobile.Sanitize ();
		Windows.Sanitize ();
		MobileObjects.Sanitize ();
		WindowsObjects.Sanitize ();
	}

	void Awake ()
	{
		if (AutoCollectActiveTerrainsOnAwake || TerrainChunks == null || TerrainChunks.Length == 0)
		{
			TerrainChunks = FindObjectsOfType<Terrain> ();
		}

		BuildStateCache ();
		BuildObjectStateCache ();
		ResolvePlayer ();
		RefreshTerrainChunks (true);
	}

	void Update ()
	{
		if (Time.unscaledTime < NextRefreshTime)
			return;

		NextRefreshTime = Time.unscaledTime + ActiveProfile.RefreshInterval;
		ResolvePlayer ();
		RefreshTerrainChunks (false);
	}

	void ResolvePlayer ()
	{
		// Already locked onto the real player car — nothing to do
		if (PlayerResolved)
			return;

		// Try GameController first — set after Photon car spawns in multiplayer
		if (GameController.InGameScene && GameController.PlayerCar != null)
		{
			Player = GameController.PlayerCar.transform;
			PlayerResolved = true;
			return;
		}

		// Try any object with UserControl (single-player / debug scenes)
		var userControl = FindObjectOfType<UserControl> ();
		if (userControl != null)
		{
			Player = userControl.transform;
			PlayerResolved = true;
			return;
		}

		// Temporary fallback — camera keeps terrains alive while car is still spawning.
		// PlayerResolved stays false so we keep retrying every refresh tick.
		var mainCamera = Camera.main;
		if (mainCamera != null)
			Player = mainCamera.transform;
	}

	void BuildStateCache ()
	{
		if (TerrainChunks == null)
		{
			States = new TerrainState[0];
			return;
		}

		States = new TerrainState[TerrainChunks.Length];
		for (int i = 0; i < TerrainChunks.Length; i++)
		{
			var terrain = TerrainChunks[i];
			if (terrain == null || terrain.terrainData == null)
				continue;

			var size = terrain.terrainData.size;
			var position = terrain.transform.position;
			States[i] = new TerrainState {
				Terrain = terrain,
				Collider = terrain.GetComponent<TerrainCollider> (),
				Center = position + new Vector3 (size.x * 0.5f, 0f, size.z * 0.5f),
				Size = size
			};
		}
	}

	void BuildObjectStateCache ()
	{
		if (!StreamSceneRenderers)
		{
			ObjectStates = new ObjectState[0];
			return;
		}

		if (AutoCollectSceneRenderersOnAwake || SceneRenderers == null || SceneRenderers.Length == 0)
			SceneRenderers = FindObjectsOfType<Renderer> ();

		var states = new System.Collections.Generic.List<ObjectState> ();
		for (int i = 0; i < SceneRenderers.Length; i++)
		{
			var renderer = SceneRenderers[i];
			if (!ShouldStreamRenderer (renderer))
				continue;

			var bounds = renderer.bounds;
			var decorativeCollider = FindDecorativeCollider (renderer);
			var objectState = new ObjectState {
				Renderer = renderer,
				Collider = decorativeCollider,
				Center = bounds.center,
				Size = Mathf.Max (bounds.size.x, bounds.size.y, bounds.size.z),
				OriginalRendererEnabled = renderer.enabled,
				OriginalColliderEnabled = decorativeCollider != null && decorativeCollider.enabled,
				TerrainIndex = FindClosestTerrainIndex (bounds.center)
			};

			states.Add (objectState);
		}

		ObjectStates = states.ToArray ();
	}

	void RefreshTerrainChunks (bool force)
	{
		if (Player == null || States == null || States.Length == 0)
			return;

		int newCurrentTerrainIndex = FindCurrentTerrainIndex (Player.position);

		// When player steps onto a new chunk, instantly enable its collider before full refresh
		// to prevent the car falling through during the transition frame.
		if (!force && newCurrentTerrainIndex != CurrentTerrainIndex && newCurrentTerrainIndex >= 0)
		{
			var incoming = States[newCurrentTerrainIndex];
			if (incoming.Terrain != null)
			{
				if (!incoming.Terrain.gameObject.activeSelf)
					incoming.Terrain.gameObject.SetActive (true);
				if (incoming.Collider != null && !incoming.Collider.enabled)
					incoming.Collider.enabled = true;
			}
		}

		if (!force && newCurrentTerrainIndex == CurrentTerrainIndex)
		{
			if (CurrentTerrainIndex >= 0)
				RefreshSceneObjects (States[CurrentTerrainIndex]);
			return;
		}

		CurrentTerrainIndex = newCurrentTerrainIndex;
		if (CurrentTerrainIndex < 0)
			return;

		var current = States[CurrentTerrainIndex];
		var profile = ActiveProfile;
		for (int i = 0; i < States.Length; i++)
		{
			var state = States[i];
			if (state.Terrain == null)
				continue;

			int gridDistance = GetGridDistance (current, state);
			bool shouldBeActive = gridDistance <= profile.ActiveNeighborRadius;
			bool shouldUseCollider = shouldBeActive && gridDistance <= profile.ColliderNeighborRadius;

			if (state.Terrain.gameObject.activeSelf != shouldBeActive)
				state.Terrain.gameObject.SetActive (shouldBeActive);

			if (state.Collider != null && state.Collider.enabled != shouldUseCollider)
				state.Collider.enabled = shouldUseCollider;

			if (shouldBeActive)
				ApplyActiveTerrainSettings (state.Terrain, profile);
		}

		RefreshSceneObjects (current);
	}

	void RefreshSceneObjects (TerrainState current)
	{
		if (!StreamSceneRenderers || ObjectStates == null || ObjectStates.Length == 0 || Player == null)
			return;

		var objectProfile = ActiveObjectProfile;
		Vector3 playerPosition = Player.position;
		for (int i = 0; i < ObjectStates.Length; i++)
		{
			var state = ObjectStates[i];
			if (state.Renderer == null)
				continue;

			bool inActiveChunk = state.TerrainIndex < 0 ||
				GetGridDistance (current, States[state.TerrainIndex]) <= objectProfile.ObjectNeighborRadius;

			float allowedDistance = objectProfile.GetDistanceForSize (state.Size);
			bool inDistance = (state.Center - playerPosition).sqrMagnitude <= allowedDistance * allowedDistance;
			bool shouldRender = state.OriginalRendererEnabled && inActiveChunk && inDistance;

			if (state.Renderer.enabled != shouldRender)
				state.Renderer.enabled = shouldRender;

			if (DisableDecorativeCollidersWithRenderers && state.Collider != null && state.OriginalColliderEnabled)
				state.Collider.enabled = shouldRender;
		}
	}

	int FindCurrentTerrainIndex (Vector3 position)
	{
		for (int i = 0; i < States.Length; i++)
		{
			var state = States[i];
			if (state.Terrain == null)
				continue;

			var terrainPosition = state.Terrain.transform.position;
			if (position.x >= terrainPosition.x &&
				position.x <= terrainPosition.x + state.Size.x &&
				position.z >= terrainPosition.z &&
				position.z <= terrainPosition.z + state.Size.z)
			{
				return i;
			}
		}

		float closestDistance = float.MaxValue;
		int closestIndex = -1;
		for (int i = 0; i < States.Length; i++)
		{
			var state = States[i];
			if (state.Terrain == null)
				continue;

			float distance = (new Vector2 (position.x, position.z) - new Vector2 (state.Center.x, state.Center.z)).sqrMagnitude;
			if (distance < closestDistance)
			{
				closestDistance = distance;
				closestIndex = i;
			}
		}

		return closestIndex;
	}

	int GetGridDistance (TerrainState current, TerrainState other)
	{
		float width = Mathf.Max (1f, current.Size.x);
		float length = Mathf.Max (1f, current.Size.z);
		int x = Mathf.Abs (Mathf.RoundToInt ((other.Center.x - current.Center.x) / width));
		int z = Mathf.Abs (Mathf.RoundToInt ((other.Center.z - current.Center.z) / length));
		return Mathf.Max (x, z);
	}

	int FindClosestTerrainIndex (Vector3 position)
	{
		float closestDistance = float.MaxValue;
		int closestIndex = -1;
		for (int i = 0; i < States.Length; i++)
		{
			var state = States[i];
			if (state.Terrain == null)
				continue;

			float distance = (new Vector2 (position.x, position.z) - new Vector2 (state.Center.x, state.Center.z)).sqrMagnitude;
			if (distance < closestDistance)
			{
				closestDistance = distance;
				closestIndex = i;
			}
		}

		return closestIndex;
	}

	void ApplyActiveTerrainSettings (Terrain terrain, TerrainStreamingProfile profile)
	{
		terrain.drawInstanced = true;
		terrain.heightmapPixelError = profile.HeightmapPixelError;
		terrain.basemapDistance = profile.BaseMapDistance;
		terrain.detailObjectDistance = profile.DetailDistance;
		terrain.detailObjectDensity = profile.DetailDensity;
		terrain.treeDistance = profile.TreeDistance;
		terrain.treeBillboardDistance = profile.BillboardStart;
		terrain.treeMaximumFullLODCount = profile.MaxMeshTrees;
		terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		terrain.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
	}

	bool ShouldStreamRenderer (Renderer renderer)
	{
		if (renderer == null || renderer is ParticleSystemRenderer || renderer is SkinnedMeshRenderer)
			return false;

		if (renderer.GetComponent<Terrain> () != null || renderer.GetComponent<TerrainCollider> () != null)
			return false;

		string name = GetHierarchyName (renderer.transform).ToLowerInvariant ();
		if (IsProtectedGameplayName (name))
			return false;

		return renderer.gameObject.isStatic || LooksStaticOrDecorative (name);
	}

	Collider FindDecorativeCollider (Renderer renderer)
	{
		if (renderer == null)
			return null;

		var collider = renderer.GetComponent<Collider> ();
		if (collider == null || collider.isTrigger)
			return null;

		string name = GetHierarchyName (renderer.transform).ToLowerInvariant ();
		if (IsProtectedColliderName (name))
			return null;

		return collider;
	}

	static bool LooksStaticOrDecorative (string name)
	{
		return name.Contains ("tree") || name.Contains ("plant") || name.Contains ("pflanze") ||
			name.Contains ("grass") || name.Contains ("bush") || name.Contains ("fence") ||
			name.Contains ("barrier") || name.Contains ("barricade") || name.Contains ("box") ||
			name.Contains ("sphere") || name.Contains ("cylinder") || name.Contains ("polysurface") ||
			name.Contains ("object") || name.Contains ("group") || name.Contains ("plane") ||
			name.Contains ("building") || name.Contains ("house") || name.Contains ("shop") ||
			name.Contains ("motel") || name.Contains ("static");
	}

	static bool IsProtectedGameplayName (string name)
	{
		return name.Contains ("player") || name.Contains ("car") || name.Contains ("traffic") ||
			name.Contains ("waypoint") || name.Contains ("checkpoint") || name.Contains ("spawn") ||
			name.Contains ("gamecontroller") || name.Contains ("camera") || name.Contains ("canvas") ||
			name.Contains ("ui") || name.Contains ("minimap") || name.Contains ("light") ||
			name.Contains ("road") || name.Contains ("lane") || name.Contains ("track") ||
			name.Contains ("bridge") || name.Contains ("tunnel") || name.Contains ("worldcollider");
	}

	static bool IsProtectedColliderName (string name)
	{
		return name.Contains ("road") || name.Contains ("lane") || name.Contains ("track") ||
			name.Contains ("terrain") || name.Contains ("ground") || name.Contains ("bridge") ||
			name.Contains ("tunnel") || name.Contains ("collider") || name.Contains ("worldcollider") ||
			name.Contains ("checkpoint") || name.Contains ("spawn");
	}

	static string GetHierarchyName (Transform transform)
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

	struct TerrainState
	{
		public Terrain Terrain;
		public TerrainCollider Collider;
		public Vector3 Center;
		public Vector3 Size;
	}

	struct ObjectState
	{
		public Renderer Renderer;
		public Collider Collider;
		public Vector3 Center;
		public float Size;
		public bool OriginalRendererEnabled;
		public bool OriginalColliderEnabled;
		public int TerrainIndex;
	}

	[System.Serializable]
	struct TerrainStreamingProfile
	{
		[Header("Streaming")]
		[Min (0)] public int ActiveNeighborRadius;
		[Min (0)] public int ColliderNeighborRadius;
		[Min (0.1f)] public float RefreshInterval;

		[Header("Terrain Draw")]
		[Min (1f)] public float HeightmapPixelError;
		[Min (0f)] public float BaseMapDistance;
		[Min (0f)] public float DetailDistance;
		[Range (0f, 1f)] public float DetailDensity;
		[Min (0f)] public float TreeDistance;
		[Min (0f)] public float BillboardStart;
		[Min (0)] public int MaxMeshTrees;

		public void Sanitize ()
		{
			ActiveNeighborRadius = Mathf.Max (0, ActiveNeighborRadius);
			ColliderNeighborRadius = Mathf.Clamp (ColliderNeighborRadius, 0, ActiveNeighborRadius);
			RefreshInterval = Mathf.Max (0.1f, RefreshInterval);
			HeightmapPixelError = Mathf.Max (1f, HeightmapPixelError);
			BaseMapDistance = Mathf.Max (0f, BaseMapDistance);
			DetailDistance = Mathf.Max (0f, DetailDistance);
			DetailDensity = Mathf.Clamp01 (DetailDensity);
			TreeDistance = Mathf.Max (0f, TreeDistance);
			BillboardStart = Mathf.Max (0f, BillboardStart);
			MaxMeshTrees = Mathf.Max (0, MaxMeshTrees);
		}
	}

	[System.Serializable]
	struct ObjectStreamingProfile
	{
		[Min (0)] public int ObjectNeighborRadius;
		[Min (0f)] public float SmallObjectDistance;
		[Min (0f)] public float MediumObjectDistance;
		[Min (0f)] public float LargeObjectDistance;
		[Min (0.1f)] public float LargeObjectSize;

		public float GetDistanceForSize (float size)
		{
			if (size >= LargeObjectSize)
				return LargeObjectDistance;

			if (size >= LargeObjectSize * 0.35f)
				return MediumObjectDistance;

			return SmallObjectDistance;
		}

		public void Sanitize ()
		{
			ObjectNeighborRadius = Mathf.Max (0, ObjectNeighborRadius);
			SmallObjectDistance = Mathf.Max (0f, SmallObjectDistance);
			MediumObjectDistance = Mathf.Max (SmallObjectDistance, MediumObjectDistance);
			LargeObjectDistance = Mathf.Max (MediumObjectDistance, LargeObjectDistance);
			LargeObjectSize = Mathf.Max (0.1f, LargeObjectSize);
		}
	}
}
