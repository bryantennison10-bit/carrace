using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Adds a shared camera look toggle button to the mobile control prefab at runtime.
/// </summary>
[ExecuteAlways]
public class MobileCameraLookButtonSpawner : MonoBehaviour
{
    [SerializeField] bool showOnlyOnMobile = true;
    [SerializeField] Vector2 anchoredPosition = new Vector2(-220f, 360f);
    [SerializeField] Vector2 size = new Vector2(170f, 170f);
    [SerializeField] string label = "CAM";
    [SerializeField] Sprite iconSprite;
    [SerializeField] bool showLabel = false;

    bool created;

    void Awake()
    {
        EnsureButton();
    }

    void OnEnable()
    {
        EnsureButton();
    }

    void Start()
    {
        EnsureButton();
    }

    void Update()
    {
        if (!created)
            EnsureButton();
    }

    void OnValidate()
    {
        EnsureButton();
    }

    void EnsureButton()
    {
        if (showOnlyOnMobile && Application.isPlaying && !Application.isMobilePlatform)
        {
            SetExistingCanvasActive(false);
            return;
        }

        var existingPad = GetComponentInChildren<MobileCameraLookPad>(true);
        if (existingPad != null)
        {
            ApplyButtonSettings(existingPad.gameObject, false);
            SetExistingCanvasActive(true);
            created = true;
            return;
        }

        CreateButton();
        created = true;
    }

    void CreateButton()
    {
        var canvasObject = new GameObject(
            "CameraLookCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                                          AdditionalCanvasShaderChannels.Normal |
                                          AdditionalCanvasShaderChannels.Tangent;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.anchorMin = Vector2.zero;
        canvasRect.anchorMax = Vector2.one;
        canvasRect.offsetMin = Vector2.zero;
        canvasRect.offsetMax = Vector2.zero;

        var buttonObject = new GameObject("CameraLookToggleButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(MobileCameraLookPad));
        buttonObject.transform.SetParent(canvasObject.transform, false);
        ApplyButtonSettings(buttonObject, true);
    }

    void SetExistingCanvasActive(bool active)
    {
        var child = transform.Find("CameraLookCanvas");
        if (child != null)
            child.gameObject.SetActive(active);
    }

    void ApplyButtonSettings(GameObject buttonObject, bool applyLayout)
    {
        var rect = buttonObject.GetComponent<RectTransform>();
        if (applyLayout)
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        var image = buttonObject.GetComponent<Image>();
        image.sprite = iconSprite;
        image.preserveAspect = true;
        image.color = new Color(0.16f, 0.16f, 0.16f, 0.48f);
        image.raycastTarget = true;

        TextMeshProUGUI text = buttonObject.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text == null)
        {
            var textObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(buttonObject.transform, false);
            text = textObject.GetComponent<TextMeshProUGUI>();
        }

        var textRect = text.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        text.text = label;
        text.fontSize = 28f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 1f, 1f, 0.9f);
        text.raycastTarget = false;
        text.gameObject.SetActive(showLabel || iconSprite == null);
    }
}
