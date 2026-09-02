using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ICR.UpdateSystem
{
    public class UpdatePromptUI : MonoBehaviour
    {
        GameObject root;
        TMP_Text titleText;
        TMP_Text messageText;
        Button updateButton;
        Button laterButton;
        TMP_Text updateButtonLabel;
        GameObject progressGroup;
        Slider progressBar;
        TMP_Text progressPercentText;

        public static UpdatePromptUI Create()
        {
            var canvasGO = new GameObject("[UpdatePrompt Canvas]");
            DontDestroyOnLoad(canvasGO);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGO.AddComponent<GraphicRaycaster>();

            var ui = canvasGO.AddComponent<UpdatePromptUI>();
            ui.BuildPanel(canvasGO.transform);
            ui.root.SetActive(false);
            return ui;
        }

        void BuildPanel(Transform parent)
        {
            var dim = NewGO("Dim", parent);
            FillParent(dim);
            var dimImg = dim.AddComponent<Image>();
            dimImg.color = new Color(0, 0, 0, 0.7f);
            dimImg.raycastTarget = true;
            root = dim;

            var panel = NewGO("Panel", dim.transform);
            var panelRT = panel.GetComponent<RectTransform>();
            panelRT.anchorMin = new Vector2(0.5f, 0.5f);
            panelRT.anchorMax = new Vector2(0.5f, 0.5f);
            panelRT.pivot = new Vector2(0.5f, 0.5f);
            panelRT.sizeDelta = new Vector2(900, 700);
            panelRT.anchoredPosition = Vector2.zero;
            var panelImg = panel.AddComponent<Image>();
            panelImg.color = new Color(0.10f, 0.13f, 0.18f, 0.98f);

            var titleGO = NewGO("Title", panel.transform);
            var titleRT = titleGO.GetComponent<RectTransform>();
            titleRT.anchorMin = new Vector2(0, 1);
            titleRT.anchorMax = new Vector2(1, 1);
            titleRT.pivot = new Vector2(0.5f, 1);
            titleRT.anchoredPosition = new Vector2(0, -40);
            titleRT.sizeDelta = new Vector2(-80, 90);
            titleText = titleGO.AddComponent<TextMeshProUGUI>();
            titleText.text = "Update Available";
            titleText.fontSize = 56;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = Color.white;

            var msgGO = NewGO("Message", panel.transform);
            var msgRT = msgGO.GetComponent<RectTransform>();
            msgRT.anchorMin = new Vector2(0, 0.35f);
            msgRT.anchorMax = new Vector2(1, 0.75f);
            msgRT.offsetMin = new Vector2(50, 0);
            msgRT.offsetMax = new Vector2(-50, 0);
            messageText = msgGO.AddComponent<TextMeshProUGUI>();
            messageText.text = "A new version is available.";
            messageText.fontSize = 36;
            messageText.alignment = TextAlignmentOptions.Center;
            messageText.color = new Color(0.92f, 0.92f, 0.92f);
            messageText.enableWordWrapping = true;

            progressGroup = NewGO("ProgressGroup", panel.transform);
            var pgRT = progressGroup.GetComponent<RectTransform>();
            pgRT.anchorMin = new Vector2(0, 0.18f);
            pgRT.anchorMax = new Vector2(1, 0.32f);
            pgRT.offsetMin = new Vector2(80, 0);
            pgRT.offsetMax = new Vector2(-80, 0);

            var bg = NewGO("BarBG", progressGroup.transform);
            FillParent(bg);
            var bgRT = bg.GetComponent<RectTransform>();
            bgRT.anchorMin = new Vector2(0, 0.3f);
            bgRT.anchorMax = new Vector2(1, 0.7f);
            bgRT.offsetMin = bgRT.offsetMax = Vector2.zero;
            var bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(0.18f, 0.22f, 0.28f, 1f);

            var fill = NewGO("Fill", bg.transform);
            var fillRT = fill.GetComponent<RectTransform>();
            fillRT.anchorMin = new Vector2(0, 0);
            fillRT.anchorMax = new Vector2(1, 1);
            fillRT.offsetMin = fillRT.offsetMax = Vector2.zero;
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0.20f, 0.75f, 0.40f, 1f);

            progressBar = bg.AddComponent<Slider>();
            progressBar.fillRect = fillRT;
            progressBar.minValue = 0; progressBar.maxValue = 1; progressBar.value = 0;
            progressBar.interactable = false;
            progressBar.transition = Selectable.Transition.None;

            var pctGO = NewGO("Percent", progressGroup.transform);
            var pctRT = pctGO.GetComponent<RectTransform>();
            pctRT.anchorMin = new Vector2(0, 0);
            pctRT.anchorMax = new Vector2(1, 0.3f);
            pctRT.offsetMin = pctRT.offsetMax = Vector2.zero;
            progressPercentText = pctGO.AddComponent<TextMeshProUGUI>();
            progressPercentText.text = "0%";
            progressPercentText.fontSize = 30;
            progressPercentText.alignment = TextAlignmentOptions.Center;
            progressPercentText.color = Color.white;
            progressGroup.SetActive(false);

            updateButton = BuildButton("UpdateButton", panel.transform,
                new Vector2(0.05f, 0.04f), new Vector2(0.55f, 0.16f),
                new Color(0.20f, 0.65f, 0.95f), "Update", out updateButtonLabel);
            updateButton.onClick.AddListener(OnUpdateClicked);

            laterButton = BuildButton("LaterButton", panel.transform,
                new Vector2(0.60f, 0.04f), new Vector2(0.95f, 0.16f),
                new Color(0.35f, 0.35f, 0.38f), "Later", out _);
            laterButton.onClick.AddListener(OnLaterClicked);
        }

        Button BuildButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Color color, string label, out TMP_Text labelText)
        {
            var go = NewGO(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            var lblGO = NewGO("Label", go.transform);
            FillParent(lblGO);
            labelText = lblGO.AddComponent<TextMeshProUGUI>();
            labelText.text = label;
            labelText.fontSize = 40;
            labelText.fontStyle = FontStyles.Bold;
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.color = Color.white;
            return btn;
        }

        static GameObject NewGO(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        static void FillParent(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        void OnEnable()
        {
            if (UpdateChecker.Instance != null) Subscribe();
        }

        void Start()
        {
            if (UpdateChecker.Instance != null) Subscribe();
        }

        void OnDisable()
        {
            Unsubscribe();
        }

        void Subscribe()
        {
            UpdateChecker.Instance.OnUpdateRequired -= HandleUpdateRequired;
            UpdateChecker.Instance.OnAddressablesProgress -= HandleAddressablesProgress;
            UpdateChecker.Instance.OnAddressablesUpdateComplete -= HandleAddressablesComplete;
            UpdateChecker.Instance.OnAddressablesUpdateFailed -= HandleAddressablesFailed;

            UpdateChecker.Instance.OnUpdateRequired += HandleUpdateRequired;
            UpdateChecker.Instance.OnAddressablesProgress += HandleAddressablesProgress;
            UpdateChecker.Instance.OnAddressablesUpdateComplete += HandleAddressablesComplete;
            UpdateChecker.Instance.OnAddressablesUpdateFailed += HandleAddressablesFailed;
        }

        void Unsubscribe()
        {
            if (UpdateChecker.Instance == null) return;
            UpdateChecker.Instance.OnUpdateRequired -= HandleUpdateRequired;
            UpdateChecker.Instance.OnAddressablesProgress -= HandleAddressablesProgress;
            UpdateChecker.Instance.OnAddressablesUpdateComplete -= HandleAddressablesComplete;
            UpdateChecker.Instance.OnAddressablesUpdateFailed -= HandleAddressablesFailed;
        }

        void HandleUpdateRequired(UpdateAction action, UpdateConfig config)
        {
            root.SetActive(true);
            updateButton.gameObject.SetActive(true);
            progressGroup.SetActive(false);

            switch (action)
            {
                case UpdateAction.AppUpdateForce:
                    SetText(config.update_title, config.force_update_message);
                    SetUpdateLabel("Update");
                    laterButton.gameObject.SetActive(false);
                    UpdateChecker.Instance.PauseGameForBlockingPopup();
                    break;

                case UpdateAction.AppUpdateOptional:
                    SetText(config.update_title, config.update_message);
                    SetUpdateLabel("Update");
                    laterButton.gameObject.SetActive(true);
                    UpdateChecker.Instance.PauseGameForBlockingPopup();
                    break;

                case UpdateAction.AddressablesUpdate:
                    SetText(config.update_title, config.addressables_update_message);
                    laterButton.gameObject.SetActive(false);
                    updateButton.gameObject.SetActive(false);
                    progressGroup.SetActive(true);
                    UpdateChecker.Instance.StartAddressablesUpdate();
                    break;
            }
        }

        void HandleAddressablesProgress(float p)
        {
            if (progressBar != null) progressBar.value = p;
            if (progressPercentText != null) progressPercentText.text = Mathf.RoundToInt(p * 100f) + "%";
        }

        void HandleAddressablesComplete()
        {
            if (root != null) root.SetActive(false);
            UpdateChecker.Instance?.ResumeGame();
        }

        void HandleAddressablesFailed(string err)
        {
            SetText("Update Failed", "Could not download new content. Please check your internet and retry.\n\n" + err);
            progressGroup.SetActive(false);
            updateButton.gameObject.SetActive(true);
            SetUpdateLabel("Retry");
            laterButton.gameObject.SetActive(true);
        }

        void OnUpdateClicked()
        {
            var checker = UpdateChecker.Instance;
            if (checker == null) return;

            switch (checker.PendingAction)
            {
                case UpdateAction.AppUpdateForce:
                case UpdateAction.AppUpdateOptional:
                    checker.OpenStoreForUpdate();
                    break;
                case UpdateAction.AddressablesUpdate:
                    progressGroup.SetActive(true);
                    updateButton.gameObject.SetActive(false);
                    checker.StartAddressablesUpdate();
                    break;
            }
        }

        void OnLaterClicked()
        {
            var checker = UpdateChecker.Instance;
            if (checker != null)
            {
                checker.SkipOptionalUpdate();
                checker.ResumeGame();
            }
            if (root != null) root.SetActive(false);
        }

        void SetText(string title, string msg)
        {
            if (titleText != null) titleText.text = title;
            if (messageText != null) messageText.text = msg;
        }

        void SetUpdateLabel(string s)
        {
            if (updateButtonLabel != null) updateButtonLabel.text = s;
        }
    }
}
