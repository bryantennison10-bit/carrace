using UnityEngine;
using TMPro;
using UnityEngine.UI;

/// <summary>
/// Debug tool to diagnose shadow visibility issues at runtime
/// Attach to any GameObject in your scene
/// </summary>
public class ShadowDiagnostics : MonoBehaviour
{
    [Header("UI Display (Optional)")]
    [SerializeField] private TextMeshProUGUI debugText;
    [SerializeField] private bool showOnScreenDebug = true;
    [SerializeField] private KeyCode toggleKey = KeyCode.F9;
    
    [Header("Auto-Fix Options")]
    [Tooltip("Auto-fix shadows on Start (respects current quality level settings)")]
    [SerializeField] private bool autoFixShadowsOnStart = true;
    [SerializeField] private bool continuousMonitoring = true;
    
    private Light directionalLight;
    private Camera mainCamera;
    private GameObject debugPanel;
    private float checkInterval = 1f;
    private float lastCheckTime = 0f;
    
    private void Start()
    {
        // Find main light
        foreach (Light light in FindObjectsOfType<Light>())
        {
            if (light.type == LightType.Directional)
            {
                directionalLight = light;
                break;
            }
        }
        
        mainCamera = Camera.main;
        
        if (autoFixShadowsOnStart)
        {
            ForceShadowsEnabled();
        }
        
        if (showOnScreenDebug && debugText == null)
        {
            CreateDebugUI();
        }
        
        LogDiagnostics();
    }
    
    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            if (debugPanel != null)
            {
                debugPanel.SetActive(!debugPanel.activeSelf);
            }
        }
        
        if (continuousMonitoring && Time.time - lastCheckTime >= checkInterval)
        {
            lastCheckTime = Time.time;
            CheckAndFixShadows();
        }
        
        if (showOnScreenDebug && debugText != null)
        {
            UpdateDebugDisplay();
        }
    }
    
    private void CheckAndFixShadows()
    {
        // Check if directional light got disabled
        if (directionalLight != null && !directionalLight.enabled)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[ShadowDiagnostics] ⚠️ DIRECTIONAL LIGHT WAS DISABLED! Enabling...");
            #endif
            directionalLight.enabled = true;
        }
        
        // Check if light shadows are completely off
        if (directionalLight != null && directionalLight.shadows == LightShadows.None)
        {
            #if UNITY_EDITOR
            Debug.LogWarning("[ShadowDiagnostics] ⚠️ LIGHT SHADOWS WERE SET TO NONE! Fixing...");
            #endif
            directionalLight.shadows = LightShadows.Soft;
        }
    }
    
    [ContextMenu("Force Enable Shadows")]
    public void ForceShadowsEnabled()
    {
        // Fix directional light
        if (directionalLight != null)
        {
            if (!directionalLight.enabled)
            {
                directionalLight.enabled = true;
                #if UNITY_EDITOR
                Debug.LogWarning("[ShadowDiagnostics] ✅ Directional Light was disabled - ENABLED it");
                #endif
            }

            if (directionalLight.shadows == LightShadows.None)
            {
                directionalLight.shadows = LightShadows.Soft;
                #if UNITY_EDITOR
                Debug.LogWarning("[ShadowDiagnostics] ✅ Light shadows were NONE - set to Soft");
                #endif
            }

            directionalLight.shadowStrength = 1.0f;
            directionalLight.intensity = Mathf.Max(directionalLight.intensity, 1.0f);
        }
        else
        {
            Debug.LogError("[ShadowDiagnostics] ❌ NO DIRECTIONAL LIGHT FOUND! Add a Directional Light to your scene!");
        }

        LogDiagnostics();
    }

    [ContextMenu("Log Full Diagnostics")]
    public void LogDiagnostics()
    {
        #if UNITY_EDITOR
        Debug.LogWarning("========== SHADOW DIAGNOSTICS (ALL YELLOW FOR EASY FIND) ==========");
        
        // Quality Settings
        Debug.LogWarning($"Quality Level: {QualitySettings.GetQualityLevel()} ({QualitySettings.names[QualitySettings.GetQualityLevel()]})");
        Debug.LogWarning($"Shadow Quality: {QualitySettings.shadows}");
        Debug.LogWarning($"Shadow Resolution: {QualitySettings.shadowResolution}");
        Debug.LogWarning($"Shadow Distance: {QualitySettings.shadowDistance}");
        Debug.LogWarning($"Shadow Cascades: {QualitySettings.shadowCascades}");
        Debug.LogWarning($"Shadow Near Plane Offset: {QualitySettings.shadowNearPlaneOffset}");
        #endif
        
        // Directional Light
        if (directionalLight != null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning($"Directional Light: FOUND");
            Debug.LogWarning($"  - Enabled: {directionalLight.enabled}");
            Debug.LogWarning($"  - Intensity: {directionalLight.intensity}");
            Debug.LogWarning($"  - Shadows: {directionalLight.shadows}");
            Debug.LogWarning($"  - Shadow Strength: {directionalLight.shadowStrength}");
            Debug.LogWarning($"  - Shadow Bias: {directionalLight.shadowBias}");
            Debug.LogWarning($"  - Shadow Normal Bias: {directionalLight.shadowNormalBias}");
            Debug.LogWarning($"  - GameObject: {directionalLight.gameObject.name}");
            Debug.LogWarning($"  - GameObject Active: {directionalLight.gameObject.activeInHierarchy}");
            #endif
        }
        else
        {
            Debug.LogError("Directional Light: NOT FOUND");
        }
        
        // Main Camera
        if (mainCamera != null)
        {
            #if UNITY_EDITOR
            Debug.LogWarning($"Main Camera: {mainCamera.name}");
            Debug.LogWarning($"  - Rendering Path: {mainCamera.actualRenderingPath}");
            Debug.LogWarning($"  - Allow HDR: {mainCamera.allowHDR}");
            Debug.LogWarning($"  - Allow MSAA: {mainCamera.allowMSAA}");
            Debug.LogWarning($"  - Depth: {mainCamera.depth}");
            #endif
        }
        
        // All Lights in scene
        Light[] allLights = FindObjectsOfType<Light>();
        #if UNITY_EDITOR
        Debug.LogWarning($"Total Lights in Scene: {allLights.Length}");
        #endif
        foreach (Light light in allLights)
        {
            #if UNITY_EDITOR
            Debug.LogWarning($"  - {light.name}: Type={light.type}, Enabled={light.enabled}, Intensity={light.intensity}, Shadows={light.shadows}");
            #endif
        }
        
        #if UNITY_EDITOR
        Debug.LogWarning("====================================================================");
        #endif
    }
    
    private void UpdateDebugDisplay()
    {
        if (debugText == null) return;
        
        string status = "";
        status += $"<b>SHADOW DEBUG (Press {toggleKey} to toggle)</b>\n";
        status += $"Quality: {QualitySettings.names[QualitySettings.GetQualityLevel()]}\n";
        status += $"Shadows: {QualitySettings.shadows}\n";
        status += $"Shadow Distance: {QualitySettings.shadowDistance}m\n";
        
        if (directionalLight != null)
        {
            Color lightColor = directionalLight.enabled ? Color.green : Color.red;
            string lightStatus = directionalLight.enabled ? "ON" : "OFF";
            status += $"<color=#{ColorUtility.ToHtmlStringRGB(lightColor)}>Light: {lightStatus}</color>\n";
            status += $"Intensity: {directionalLight.intensity:F2}\n";
            status += $"Light Shadows: {directionalLight.shadows}\n";
        }
        else
        {
            status += "<color=red>NO DIRECTIONAL LIGHT!</color>\n";
        }
        
        debugText.text = status;
    }
    
    private void CreateDebugUI()
    {
        // Create Canvas if needed
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("ShadowDebugCanvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
        }
        
        // Create panel
        debugPanel = new GameObject("ShadowDebugPanel");
        debugPanel.transform.SetParent(canvas.transform, false);
        
        RectTransform panelRect = debugPanel.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0, 1);
        panelRect.anchorMax = new Vector2(0, 1);
        panelRect.pivot = new Vector2(0, 1);
        panelRect.anchoredPosition = new Vector2(10, -10);
        panelRect.sizeDelta = new Vector2(400, 200);
        
        Image panelImage = debugPanel.AddComponent<Image>();
        panelImage.color = new Color(0, 0, 0, 0.8f);
        
        // Create text
        GameObject textObj = new GameObject("DebugText");
        textObj.transform.SetParent(debugPanel.transform, false);
        
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(10, 10);
        textRect.offsetMax = new Vector2(-10, -10);
        
        debugText = textObj.AddComponent<TextMeshProUGUI>();
        debugText.fontSize = 14;
        debugText.color = Color.white;
        debugText.alignment = TextAlignmentOptions.TopLeft;
    }
}
