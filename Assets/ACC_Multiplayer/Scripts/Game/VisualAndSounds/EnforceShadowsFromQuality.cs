using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Forces every Directional Light in every loaded scene to actually cast shadows when
/// the active QualitySettings says it should. Without this:
///   • a per-light "Shadow Type = None" silently overrides QualitySettings → no shadows
///   • a Mixed/Baked light without baked lightmaps → no realtime shadows on dynamic objects
///   • a low intensity light → shadow looks invisible
///
/// Auto-installer: zero per-scene setup. RuntimeInitializeOnLoadMethod hooks SceneManager
/// and attaches this component to any directional light that doesn't have it yet.
/// </summary>
[RequireComponent(typeof(Light))]
public class EnforceShadowsFromQuality : MonoBehaviour
{
    [Tooltip("Minimum directional light intensity at runtime. Anything weaker can't cast visible shadows.")]
    [SerializeField] private float minIntensity = 1f;

    [Tooltip("Forced shadow strength (0..1).")]
    [Range(0f, 1f)]
    [SerializeField] private float shadowStrength = 1f;

    private Light _light;

    // ── Auto-installer ────────────────────────────────────────────────────────
    // [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    // DISABLED: Removed forced shadow application on directional lights
    private static void Install()
    {
        InstallOnAllDirectionalLights(SceneManager.GetActiveScene());
        SceneManager.sceneLoaded += (scene, mode) => InstallOnAllDirectionalLights(scene);
    }

    private static void InstallOnAllDirectionalLights(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;

        Light[] lights = FindObjectsOfType<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            var l = lights[i];
            if (l == null) continue;
            if (l.type != LightType.Directional) continue;
            if (l.GetComponent<EnforceShadowsFromQuality>() == null)
                l.gameObject.AddComponent<EnforceShadowsFromQuality>();
        }
    }
    // ──────────────────────────────────────────────────────────────────────────

    void Awake()
    {
        _light = GetComponent<Light>();
        Apply();
    }

    void OnEnable()
    {
        GameOptions.OnQualityChanged += Apply;
    }

    void OnDisable()
    {
        GameOptions.OnQualityChanged -= Apply;
    }

    /// <summary>Force the light into a state that actually casts shadows when quality allows.</summary>
    public void Apply()
    {
        if (_light == null) return;

        // 1. Per-light shadow type — match QualitySettings.shadows
        switch (QualitySettings.shadows)
        {
            case ShadowQuality.Disable:
                _light.shadows = LightShadows.None;
                break;
            case ShadowQuality.HardOnly:
                _light.shadows = LightShadows.Hard;
                break;
            case ShadowQuality.All:
            default:
                _light.shadows = LightShadows.Soft;
                break;
        }

        _light.shadowStrength = shadowStrength;

        // 2. lightmapBakeType is an editor-only API — it cannot be written from a runtime
        //    build. If a scene's directional light is Mixed/Baked, set it to Realtime in
        //    the Inspector once and save the scene; otherwise dynamic objects (cars) won't
        //    receive realtime shadows.

        // 3. Boost intensity if it was accidentally left at 0 — no light = no shadow.
        if (_light.intensity < minIntensity)
            _light.intensity = minIntensity;

        // 4. Light must be ENABLED to cast.
        if (!_light.enabled)
            _light.enabled = true;
    }
}
