using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Runtime safety net for the India open-world scene on mobile.
/// The real long-term fix is scene streaming/LOD authoring, but this trims the
/// biggest runtime costs without requiring manual scene rework.
/// </summary>
public static class IndiaSceneMobileOptimizer
{
	const float MobileShadowDistance = 18f;
	const float MobileTreeDistance = 90f;
	const float MobileDetailDistance = 18f;
	const float MobileBasemapDistance = 120f;
	const float MobileTerrainPixelError = 14f;
	const float MobileDetailDensity = 0.35f;
	const int MobileMaxMeshTrees = 30;

	[RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.AfterSceneLoad)]
	static void Register ()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;

		Scene active = SceneManager.GetActiveScene ();
		if (active.IsValid ())
			OnSceneLoaded (active, LoadSceneMode.Single);
	}

	static void OnSceneLoaded (Scene scene, LoadSceneMode mode)
	{
		if (!Application.isMobilePlatform || !IsIndiaScene (scene.name))
			return;

		GameObject runner = new GameObject ("IndiaSceneMobileOptimizer");
		Object.DontDestroyOnLoad (runner);
		runner.hideFlags = HideFlags.HideAndDontSave;
		runner.AddComponent<Runner> ().StartOptimization ();
	}

	static bool IsIndiaScene (string sceneName)
	{
		if (string.IsNullOrEmpty (sceneName))
			return false;

		string lower = sceneName.ToLowerInvariant ();
		return lower == "india" || lower.Contains ("indiaopenworld");
	}

	class Runner : MonoBehaviour
	{
		public void StartOptimization ()
		{
			StartCoroutine (OptimizeAfterActivation ());
		}

		IEnumerator OptimizeAfterActivation ()
		{
			yield return null;
			yield return null;

			ApplyQualityEnvelope ();

			int terrains = OptimizeTerrains ();
			int renderers = OptimizeRenderers ();
			int colliders = DisableDecorativeMeshColliders ();

			var unload = Resources.UnloadUnusedAssets ();
			while (!unload.isDone)
				yield return null;

			System.GC.Collect ();

			Debug.Log ($"[IndiaSceneMobileOptimizer] Mobile trims applied. Terrains:{terrains}, Renderers:{renderers}, DecorativeMeshCollidersDisabled:{colliders}");
			Destroy (gameObject);
		}

		static void ApplyQualityEnvelope ()
		{
			QualitySettings.globalTextureMipmapLimit = Mathf.Max (QualitySettings.globalTextureMipmapLimit, 1);
			QualitySettings.shadowDistance = Mathf.Min (QualitySettings.shadowDistance, MobileShadowDistance);
			QualitySettings.shadowCascades = Mathf.Min (QualitySettings.shadowCascades, 1);
			QualitySettings.lodBias = Mathf.Min (QualitySettings.lodBias, 0.75f);
			Shader.globalMaximumLOD = Mathf.Min (Shader.globalMaximumLOD, 300);
		}

		static int OptimizeTerrains ()
		{
			int count = 0;
			Terrain[] terrains = Object.FindObjectsOfType<Terrain> ();
			foreach (Terrain terrain in terrains)
			{
				if (terrain == null)
					continue;

				terrain.heightmapPixelError = Mathf.Max (terrain.heightmapPixelError, MobileTerrainPixelError);
				terrain.basemapDistance = Mathf.Min (terrain.basemapDistance, MobileBasemapDistance);
				terrain.detailObjectDistance = Mathf.Min (terrain.detailObjectDistance, MobileDetailDistance);
				terrain.detailObjectDensity = Mathf.Min (terrain.detailObjectDensity, MobileDetailDensity);
				terrain.treeDistance = Mathf.Min (terrain.treeDistance, MobileTreeDistance);
				terrain.treeBillboardDistance = Mathf.Min (terrain.treeBillboardDistance, MobileTreeDistance);
				terrain.treeCrossFadeLength = Mathf.Min (terrain.treeCrossFadeLength, 8f);
				terrain.treeMaximumFullLODCount = Mathf.Min (terrain.treeMaximumFullLODCount, MobileMaxMeshTrees);
				terrain.drawInstanced = true;
				terrain.shadowCastingMode = ShadowCastingMode.Off;
				terrain.reflectionProbeUsage = ReflectionProbeUsage.Off;
				count++;
			}
			return count;
		}

		static int OptimizeRenderers ()
		{
			int count = 0;
			Renderer[] renderers = Object.FindObjectsOfType<Renderer> ();
			foreach (Renderer renderer in renderers)
			{
				if (renderer == null)
					continue;

				renderer.shadowCastingMode = ShadowCastingMode.Off;
				renderer.receiveShadows = false;
				renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
				renderer.lightProbeUsage = LightProbeUsage.Off;
				renderer.allowOcclusionWhenDynamic = true;
				count++;
			}
			return count;
		}

		static int DisableDecorativeMeshColliders ()
		{
			int count = 0;
			MeshCollider[] colliders = Object.FindObjectsOfType<MeshCollider> ();
			foreach (MeshCollider collider in colliders)
			{
				if (collider == null || !collider.enabled || collider.isTrigger)
					continue;

				GameObject owner = collider.gameObject;
				if (!LooksDecorative (owner))
					continue;

				collider.enabled = false;
				count++;
			}
			return count;
		}

		static bool LooksDecorative (GameObject obj)
		{
			string name = GetHierarchyName (obj).ToLowerInvariant ();

			if (name.Contains ("road") || name.Contains ("lane") || name.Contains ("track") ||
				name.Contains ("terrain") || name.Contains ("ground") || name.Contains ("bridge") ||
				name.Contains ("tunnel") || name.Contains ("collider") || name.Contains ("worldcollider") ||
				name.Contains ("checkpoint") || name.Contains ("spawn"))
				return false;

			return name.Contains ("tree") || name.Contains ("plant") || name.Contains ("pflanze") ||
				name.Contains ("grass") || name.Contains ("bush") || name.Contains ("fence") ||
				name.Contains ("barrier") || name.Contains ("barricade") || name.Contains ("box") ||
				name.Contains ("sphere") || name.Contains ("cylinder") || name.Contains ("polysurface") ||
				name.Contains ("wood") || name.Contains ("hay") || name.Contains ("object");
		}

		static string GetHierarchyName (GameObject obj)
		{
			if (obj == null)
				return string.Empty;

			string value = obj.name;
			Transform parent = obj.transform.parent;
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
}
