using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Toggle button for mobile camera orbit. When enabled, MouseLookCamera accepts
/// swipes from the non-UI screen area.
/// </summary>
public class MobileCameraLookPad : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] Image buttonImage;
    [SerializeField] Text label;
    [SerializeField] TMP_Text tmpLabel;
    [SerializeField] Color normalImageColor = new Color(0.16f, 0.16f, 0.16f, 0.48f);
    [SerializeField] Color activeImageColor = new Color(1f, 0.55f, 0.1f, 0.85f);
    [SerializeField] string normalText = "CAM";
    [SerializeField] string activeText = "CAM ON";
    [SerializeField] string enabledToast = "Camera look activated.";
    [SerializeField] string disabledToast = "Camera look off.";

    MouseLookCamera mouseLookCamera;

    void Awake()
    {
        CacheUI();
        FindMouseLookCamera();
        Refresh();
    }

    void OnDisable()
    {
        if (mouseLookCamera != null)
            mouseLookCamera.SetMobileLookEnabled(false);
    }

    void Update()
    {
        Refresh();
    }

    void OnValidate()
    {
        CacheUI();
        Refresh();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        FindMouseLookCamera();
        if (mouseLookCamera != null)
        {
            mouseLookCamera.ToggleMobileLookEnabled();
            CheatCodeManager.ShowToast(mouseLookCamera.IsMobileLookEnabled() ? enabledToast : disabledToast);
        }

        Refresh();
    }

    void CacheUI()
    {
        if (buttonImage == null)
            buttonImage = GetComponent<Image>();
        if (label == null)
            label = GetComponentInChildren<Text>(true);
        if (tmpLabel == null)
            tmpLabel = GetComponentInChildren<TMP_Text>(true);
    }

    void Refresh()
    {
        bool active = mouseLookCamera != null && mouseLookCamera.IsMobileLookEnabled();
        string text = active ? activeText : normalText;

        if (buttonImage != null)
            buttonImage.color = active ? activeImageColor : normalImageColor;
        if (label != null)
            label.text = text;
        if (tmpLabel != null)
            tmpLabel.text = text;
    }

    void FindMouseLookCamera()
    {
        if (mouseLookCamera != null)
            return;

        if (CameraController.Instance != null)
            mouseLookCamera = CameraController.Instance.GetComponent<MouseLookCamera>();

        if (mouseLookCamera == null)
            mouseLookCamera = FindObjectOfType<MouseLookCamera>();
    }
}
