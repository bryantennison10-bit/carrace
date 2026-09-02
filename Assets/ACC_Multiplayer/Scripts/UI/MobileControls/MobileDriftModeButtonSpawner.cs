using TMPro;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public class MobileDriftModeButtonSpawner : MonoBehaviour
{
    [SerializeField] bool showOnlyOnMobile = true;
    [SerializeField] Vector2 anchoredPosition = new Vector2(-410f, 360f);
    [SerializeField] Vector2 size = new Vector2(170f, 170f);
    [SerializeField] string label = "DRIFT";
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
        if (ShouldHideForNonMobileRuntime())
        {
            SetExistingCanvasActive(false);
            created = false;
            return;
        }

        var existingButton = GetComponentInChildren<DriftModeToggleButton>(true);
        if (existingButton != null)
        {
            ApplyButtonSettings(existingButton.gameObject, false);
            SetExistingCanvasActive(true);
            created = true;
            return;
        }

        CreateButton();
        created = true;
    }

    bool ShouldHideForNonMobileRuntime()
    {
        return showOnlyOnMobile && Application.isPlaying && !Application.isMobilePlatform;
    }

    void CreateButton()
    {
        var canvasObject = new GameObject(
            "DriftModeCanvas",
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

        var buttonObject = new GameObject("DriftModeButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(DriftModeToggleButton));
        buttonObject.transform.SetParent(canvasObject.transform, false);
        ApplyButtonSettings(buttonObject, true);
    }

    void SetExistingCanvasActive(bool active)
    {
        var child = transform.Find("DriftModeCanvas");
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
        image.color = new Color(0f, 0f, 0f, 0.75f);
        image.raycastTarget = true;

        TMP_Text text = buttonObject.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            var textObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(buttonObject.transform, false);
            text = textObject.GetComponent<TMP_Text>();
        }

        var textRect = text.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        text.text = label;
        text.fontSize = 34f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        text.gameObject.SetActive(showLabel || iconSprite == null);
    }
}
