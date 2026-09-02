using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ICR.UpdateSystem;

/// <summary>
/// AttentionScene controller — first scene the player sees on launch.
///
/// Flow:
///   1. Brand image fades in.
///   2. If a first-time download is needed, the FirstTimeAssetDownloader runs.
///      The "tap to play" text stays hidden until the download completes.
///   3. After the download (or immediately, if none is needed), the text fades
///      in and the player can tap to load the next scene.
/// </summary>
public class AttentionUI : MonoBehaviour
{
	[SerializeField] AudioClip ClickClip;
	[SerializeField] string NextSceneName = "MainMenuScene";

	[Header("Tutorial Settings")]
	[SerializeField] bool enableTutorial = false;
	[SerializeField] string TutorialSceneName = "Tutorial";
	[Tooltip("Reset 'HasPlayedBefore' AND the download flag every launch (for testing).")]
	[SerializeField] bool resetFirstTimeFlagOnStart = false;

	[SerializeField] GameObject PCTextObject;
	[SerializeField] GameObject MobileTextObject;

	[Header("Download")]
	[SerializeField] bool enableFirstTimeAssetDownload = true;
	[SerializeField] FirstTimeAssetDownloader assetDownloader;

	[Header("Image Fade Settings")]
	[SerializeField] Image fadeImage;
	[SerializeField] float imageDelayBeforeFade = 2f;
	[SerializeField] float imageFadeDuration = 1f;

	[Header("Text Fade Settings")]
	[Tooltip("\"Tap to play\" text — appears only after the image fade and (if needed) the download.")]
	[SerializeField] TextMeshProUGUI fadeText;
	[SerializeField] float textFadeDuration = 1f;

	[Header("Tap To Start Text")]
	[Tooltip("New \"Tap to Start\" text object. Stays hidden, then is enabled when the first-time "
	       + "download finishes OR when the attention text finishes fading in — whichever path the launch takes.")]
	[SerializeField] GameObject TapToStartTextObject;

	private const string FirstTimeLaunchKey = "HasPlayedBefore";

	// Cheat: typing this exact sequence on the AttentionScene marks the tutorial
	// as completed and routes the player to the main menu.
	private const string CheatCodeSkipTutorial = "tutorial";
	private const int CheatBufferMax = 32;
	private string cheatBuffer = "";

	private string sceneToLoad;
	private bool sceneResolved;
	private bool isReadyForInput;

	void Awake()
	{
		RequestEarlyPermissions();

		if (resetFirstTimeFlagOnStart)
		{
			PlayerPrefs.DeleteKey(FirstTimeLaunchKey);
			FirstTimeAssetDownloader.ResetFlag();
			PlayerPrefs.Save();
			Debug.Log("[AttentionUI] Reset flags for testing");
		}

		sceneToLoad = NextSceneName;
		StartCoroutine(ResolveSceneAfterCloudRestore());

		if (PCTextObject != null) PCTextObject.SetActive(!Application.isMobilePlatform);
		if (MobileTextObject != null) MobileTextObject.SetActive(Application.isMobilePlatform);

		// New "Tap to Start" text starts hidden — enabled later on download-finish or text-fade-complete.
		if (TapToStartTextObject != null) TapToStartTextObject.SetActive(false);

		// Start both elements hidden (alpha 0). FadeInImage runs immediately.
		// FadeInText is triggered later, only after the appropriate moment.
		SetImageAlpha(0f);
		SetTextAlpha(0f);

		if (fadeImage != null)
			StartCoroutine(FadeInImage());
		else
			OnImageReady();
	}

	private IEnumerator ResolveSceneAfterCloudRestore()
	{
		float timeoutAt = Time.realtimeSinceStartup + 5f;
		while (!FirebaseCloudSaveManager.RestoreCompleted && Time.realtimeSinceStartup < timeoutAt)
			yield return null;

		sceneToLoad = ResolveSceneToLoad();
		sceneResolved = true;
		Debug.Log($"[AttentionUI] sceneToLoad = {sceneToLoad}");
	}

	private string ResolveSceneToLoad()
	{
		if (!enableTutorial)
			return NextSceneName;

		bool tutorialCompleted = PlayerPrefs.GetInt(TutorialManager.KEY_TUTORIAL_COMPLETED, 0) == 1;
		bool tutorialStarted = PlayerPrefs.GetInt(TutorialManager.KEY_TUTORIAL_STARTED, 0) == 1;

		if (!tutorialCompleted && (!PlayerPrefs.HasKey(FirstTimeLaunchKey) || tutorialStarted))
		{
			PlayerPrefs.SetInt(TutorialManager.KEY_TUTORIAL_STARTED, 1);
			PlayerPrefs.SetInt(FirstTimeLaunchKey, 1);
			PlayerPrefs.Save();
			FirebaseCloudSaveManager.Instance?.QueueUpload();
			return TutorialSceneName;
		}

		return NextSceneName;
	}

	IEnumerator FadeInImage()
	{
		if (imageDelayBeforeFade > 0f)
			yield return new WaitForSeconds(imageDelayBeforeFade);

		float t = 0f;
		while (t < imageFadeDuration)
		{
			t += Time.deltaTime;
			SetImageAlpha(Mathf.Clamp01(t / imageFadeDuration));
			yield return null;
		}
		SetImageAlpha(1f);

		OnImageReady();
	}

	private void OnImageReady()
	{
		// First-time download path: run the downloader, then show the tap text.
		if (enableFirstTimeAssetDownload
		    && assetDownloader != null
		    && FirstTimeAssetDownloader.IsDownloadNeeded())
		{
			Debug.Log("[AttentionUI] Image done → starting download");
			assetDownloader.StartDownload(OnDownloadFinished);
			return;
		}

		// No download needed — show tap text immediately.
		Debug.Log("[AttentionUI] Image done → no download needed");
		ShowTapToPlay();
	}

	private void OnDownloadFinished()
	{
		Debug.Log("[AttentionUI] Download finished → revealing tap-to-play text");
		// Condition 1: download finished — enable the "Tap to Start" text.
		EnableTapToStartText();
		ShowTapToPlay();
	}

	private void ShowTapToPlay()
	{
		StartCoroutine(FadeInText());
		isReadyForInput = true;
	}

	IEnumerator FadeInText()
	{
		if (fadeText == null)
		{
			// No attention text to fade — treat the fade as instantly complete.
			EnableTapToStartText();
			yield break;
		}

		Color baseColor = fadeText.color;
		float t = 0f;
		while (t < textFadeDuration)
		{
			t += Time.deltaTime;
			float a = Mathf.Clamp01(t / textFadeDuration);
			fadeText.color = new Color(baseColor.r, baseColor.g, baseColor.b, a);
			yield return null;
		}
		fadeText.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f);

		// Condition 2: attention text finished fading in — enable the "Tap to Start" text.
		EnableTapToStartText();
	}

	/// <summary>
	/// Enables the new "Tap to Start" text object. Triggered both when the first-time
	/// download finishes and when the attention text finishes fading in — whichever
	/// path the launch flow takes. SetActive is idempotent, so calling it twice is safe.
	/// </summary>
	private void EnableTapToStartText()
	{
		if (TapToStartTextObject != null && !TapToStartTextObject.activeSelf)
			TapToStartTextObject.SetActive(true);
	}

	void Update()
	{
		if (UpdateChecker.IsBlockingGame) return;
		if (!sceneResolved) return;

		// Cheat detection runs every frame — works even before the tap is enabled,
		// so the player can type "tutorial" at any point during the AttentionScene.
		DetectCheatCodes();

		if (!isReadyForInput) return;
		if (assetDownloader != null && assetDownloader.IsCurrentlyDownloading) return;

		// Only tap / mouse / Space / Enter advance the scene. Letter keys are
		// reserved for cheat input — otherwise typing 't' would proceed instantly.
		if (Input.touchCount > 0
		    || Input.GetMouseButtonDown(0)
		    || Input.GetKeyDown(KeyCode.Space)
		    || Input.GetKeyDown(KeyCode.Return)
		    || Input.GetKeyDown(KeyCode.KeypadEnter))
		{
			ProceedToNextScene();
		}
	}

	private void DetectCheatCodes()
	{
		string typed = Input.inputString;
		if (string.IsNullOrEmpty(typed)) return;

		cheatBuffer += typed.ToLowerInvariant();
		if (cheatBuffer.Length > CheatBufferMax)
			cheatBuffer = cheatBuffer.Substring(cheatBuffer.Length - CheatBufferMax);

		if (cheatBuffer.EndsWith(CheatCodeSkipTutorial))
		{
			cheatBuffer = "";
			ApplySkipTutorialCheat();
		}
	}

	private void ApplySkipTutorialCheat()
	{
		Debug.Log("[AttentionUI] CHEAT 'tutorial' — marking tutorial complete and routing to MainMenu");

		PlayerPrefs.SetInt(TutorialManager.KEY_TUTORIAL_COMPLETED, 1);
		PlayerPrefs.SetInt(TutorialManager.KEY_TUTORIAL_STARTED, 0);
		PlayerPrefs.SetInt(FirstTimeLaunchKey, 1);
		PlayerPrefs.Save();
		FirebaseCloudSaveManager.Instance?.SaveNow();

		sceneToLoad = NextSceneName;
		sceneResolved = true;

		// If the tap-to-play text is already live, advance immediately. Otherwise
		// the player will land on MainMenu when they next tap.
		if (isReadyForInput)
			ProceedToNextScene();
	}

	private void ProceedToNextScene()
	{
		isReadyForInput = false;
		SoundControllerInUI.PlayAudioClip(ClickClip);
		LoadingScreenUI.LoadScene(sceneToLoad);
		Destroy(this);
	}

	private void SetImageAlpha(float a)
	{
		if (fadeImage == null) return;
		Color c = fadeImage.color;
		c.a = a;
		fadeImage.color = c;
	}

	private void SetTextAlpha(float a)
	{
		if (fadeText == null) return;
		Color c = fadeText.color;
		c.a = a;
		fadeText.color = c;
	}

	// Request mic permission here — before Photon Voice's Recorder initializes —
	// so Android shows the dialog on the logo screen instead of mid-game.
	private static void RequestEarlyPermissions()
	{
#if UNITY_ANDROID && !UNITY_EDITOR
		if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(
			    UnityEngine.Android.Permission.Microphone))
		{
			UnityEngine.Android.Permission.RequestUserPermission(
				UnityEngine.Android.Permission.Microphone);
		}
#endif
	}
}
