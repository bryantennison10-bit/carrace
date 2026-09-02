using UnityEngine;
using TMPro;

/// <summary>
/// Displays current FPS and target FPS on screen.
/// Attach to Main Camera.
/// </summary>
public class FPSCounter : MonoBehaviour
{
    [Header("UI")]
    [Tooltip("Assign a TMP Text element, or leave empty to use built-in OnGUI display")]
    [SerializeField] private TextMeshProUGUI fpsText;

    [Header("Settings")]
    [SerializeField] private float updateInterval = 0.5f;
    [SerializeField] private KeyCode toggleKey = KeyCode.F1;

    private float elapsed;
    private int frameCount;
    private float currentFPS;
    private bool visible = false;  // default hidden; cheat code or PlayerPrefs enables it

    private void Start()
    {
        // Restore state saved by cheat code (works even if GameObject was inactive before)
        visible = PlayerPrefs.GetInt("FPSCounterEnabled", 0) == 1;
        if (fpsText != null) fpsText.gameObject.SetActive(visible);
    }

    /// <summary>Called by CheatCodeManager to toggle visibility immediately.</summary>
    public void SetVisible(bool state)
    {
        visible = state;
        if (fpsText != null) fpsText.gameObject.SetActive(state);
    }

    // OnGUI style (used when no TMP text assigned)
    private GUIStyle guiStyle;

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        frameCount++;

        if (elapsed >= updateInterval)
        {
            currentFPS = frameCount / elapsed;
            elapsed = 0f;
            frameCount = 0;

            if (fpsText != null)
                UpdateTMPText();
        }

        if (Input.GetKeyDown(toggleKey))
        {
            visible = !visible;
            if (fpsText != null) fpsText.gameObject.SetActive(visible);
        }
    }

    private void UpdateTMPText()
    {
        if (!visible) return;
        int target = Application.targetFrameRate;
        string targetStr = target <= 0 ? "VSync" : target.ToString();
        string color = GetFPSColor(currentFPS, target);

        fpsText.text = $"<color={color}>{currentFPS:F0} FPS</color> / <color=white>Target: {targetStr}</color>";
    }

    private void OnGUI()
    {
        if (!visible || fpsText != null) return;

        if (guiStyle == null)
        {
            guiStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold
            };
            guiStyle.normal.textColor = Color.white;
        }

        int target = Application.targetFrameRate;
        string targetStr = target <= 0 ? "VSync" : target.ToString();

        // Shadow
        guiStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(11, 11, 300, 40), $"{currentFPS:F0} FPS  |  Target: {targetStr}", guiStyle);

        // Main text with color
        guiStyle.normal.textColor = GetFPSColorGUI(currentFPS, target);
        GUI.Label(new Rect(10, 10, 300, 40), $"{currentFPS:F0} FPS  |  Target: {targetStr}", guiStyle);
    }

    // Returns hex color string for TMP
    private string GetFPSColor(float fps, int target)
    {
        float ratio = target > 0 ? fps / target : fps / 60f;
        if (ratio >= 0.9f) return "#00FF00";  // Green
        if (ratio >= 0.6f) return "#FFAA00";  // Orange
        return "#FF3333";                      // Red
    }

    // Returns Color for OnGUI
    private Color GetFPSColorGUI(float fps, int target)
    {
        float ratio = target > 0 ? fps / target : fps / 60f;
        if (ratio >= 0.9f) return Color.green;
        if (ratio >= 0.6f) return new Color(1f, 0.67f, 0f);
        return Color.red;
    }
}
