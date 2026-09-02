using UnityEngine;
using TMPro;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class DriftModeToggleButton : MonoBehaviour
{
    [SerializeField] private DriftModeToggle driftModeToggle;
    [SerializeField] private Text label;
    [SerializeField] private TMP_Text tmpLabel;
    [SerializeField] private Image buttonImage;
    [SerializeField] private Color normalImageColor = new Color(0f, 0f, 0f, 0.75f);
    [SerializeField] private Color activeImageColor = new Color(1f, 0.55f, 0.1f, 0.85f);

    [SerializeField] private string normalText = "DRIFT";
    [SerializeField] private string activeText = "DRIFT ON";

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
        if (buttonImage == null)
            buttonImage = GetComponent<Image>();

        if (driftModeToggle == null)
            driftModeToggle = FindObjectOfType<DriftModeToggle>();
        if (label == null)
            label = GetComponentInChildren<Text>(true);
        if (tmpLabel == null)
            tmpLabel = GetComponentInChildren<TMP_Text>(true);

        button.onClick.AddListener(OnClick);
        Refresh();
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(OnClick);
    }

    private void Update()
    {
        Refresh();
    }

    private void OnValidate()
    {
        if (buttonImage == null)
            buttonImage = GetComponent<Image>();

        Refresh();
    }

    private void OnClick()
    {
        if (driftModeToggle == null)
            driftModeToggle = FindObjectOfType<DriftModeToggle>();

        if (driftModeToggle == null)
            return;

        driftModeToggle.ToggleDriftMode();
        Refresh();
    }

    private void Refresh()
    {
        bool isActive = driftModeToggle != null && driftModeToggle.IsDriftModeActive;
        string text = isActive ? activeText : normalText;

        if (label != null)
            label.text = text;
        if (tmpLabel != null)
            tmpLabel.text = text;

        if (buttonImage != null)
            buttonImage.color = isActive ? activeImageColor : normalImageColor;

        if (button != null)
            button.interactable = driftModeToggle != null;
    }
}
