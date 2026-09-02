using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR
using GoogleMobileAds.Api;
#endif

[DefaultExecutionOrder(-1000)]
public class GoogleAdsManager : MonoBehaviour
{
    public static GoogleAdsManager instance { get; private set; }

    [Header("Scene Settings")]
    [Tooltip("Apne main menu scene ka naam yahan dalein (jahan first time ad dikhana hai)")]
    public string mainMenuSceneName = "MainMenuScene 1";

    [Header("Ad Gates")]
    [SerializeField] private int minCompletedOrUnlockedTracksForInterstitial = 4;

    // App launch ke baad pehli baar main menu aane par hi ad dikhao
    private bool _mainMenuAdShownThisSession = false;
    private bool _interstitialFullScreenOpen = false;

    // Race/Drift scene names — inme banner bilkul nahi dikhega
    private static readonly string[] RaceScenes = {
        "RaceRegimeScene", "DriftRegimeScene",
        "Race_Track_1", "Race_Track_2", "Race_Track_3"
    };
    private bool IsRaceScene(string sceneName)
    {
        foreach (var s in RaceScenes)
            if (s == sceneName) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstanceExists()
    {
        if (instance != null)
            return;

        var managerObject = new GameObject("GoogleAdsManager");
        managerObject.AddComponent<GoogleAdsManager>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Scene change pe: race scene = banner destroy, baaki = Top pe reload
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR
        if (IsRaceScene(scene.name))
        {
            // Race/Drift scene mein banner bilkul nahi chahiye
            if (_bannerView != null) { _bannerView.Destroy(); _bannerView = null; }
        }
        else
        {
            HideBanner();
            
            // Main menu scene mein first time interstitial ad dikhao (Inspector se set kiya gaya naam)
            if (!string.IsNullOrEmpty(mainMenuSceneName) && scene.name == mainMenuSceneName)
            {
                ShowInterstitialOnMainMenuFirstTime();
            }
        }
#endif
    }

    void Start()
    {
#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR
        MobileAds.RaiseAdEventsOnUnityMainThread = true;
        MobileAds.Initialize((InitializationStatus initStatus) =>
        {
            if (initStatus == null)
            {
                Debug.LogError("Google Mobile Ads initialization failed.");
                return;
            }
            Debug.Log("Google Mobile Ads SDK initialized.");
            HideBanner();
            LoadInterstitialAd();
            LoadRewardedAd();

            if (!string.IsNullOrEmpty(mainMenuSceneName) &&
                SceneManager.GetActiveScene().name == mainMenuSceneName)
            {
                ShowInterstitialOnMainMenuFirstTime();
            }
        });
#else
        Debug.Log("AdMob: Skipped on unsupported platform.");
#endif
    }

    /// <summary>
    /// Race_Manager.Finish_Race() ke andar yeh method call karo.
    /// PlayerPrefs "RacesCompleted" increment hoga aur interstitial dikhega.
    /// </summary>
    public void OnRaceFinished()
    {
        int completed = PlayerPrefs.GetInt("RacesCompleted", 0) + 1;
        PlayerPrefs.SetInt("RacesCompleted", completed);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Main menu scene mein first time interstitial ad dikhane ke liye.
    /// Start scene ke baad main menu open hone par automatically call hoga.
    /// </summary>
    private void ShowInterstitialOnMainMenuFirstTime()
    {
        // Sirf pehli baar main menu aane par (game launch ke baad) dikhao
        if (_mainMenuAdShownThisSession) return;
        if (!CanShowProgressGatedInterstitial()) return;

        _mainMenuAdShownThisSession = true;
        StartCoroutine(ShowInterstitialWhenReady());
    }

    private bool CanShowProgressGatedInterstitial()
    {
        int tracksPlayed = PlayerProfile.GetTracksPlayedCount();
        int completedTracks = PlayerProfile.GetCompletedTracksCount();
        int unlockedTracks = PlayerProfile.GetUnlockedTracksCount();
        bool canShow = tracksPlayed >= minCompletedOrUnlockedTracksForInterstitial ||
            completedTracks >= minCompletedOrUnlockedTracksForInterstitial ||
            unlockedTracks >= minCompletedOrUnlockedTracksForInterstitial;

        if (!canShow)
        {
            Debug.Log($"Interstitial locked: finish, complete, or unlock {minCompletedOrUnlockedTracksForInterstitial} tracks first. Played={tracksPlayed}, Completed={completedTracks}, Unlocked={unlockedTracks}");
        }

        return canShow;
    }

    private System.Collections.IEnumerator ShowInterstitialWhenReady()
    {
#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR
        // Ad ready hone ka wait karo — max 5 seconds
        float waited = 0f;
        while ((_interstitialAd == null || !_interstitialAd.CanShowAd()) && waited < 5f)
        {
            yield return new WaitForSeconds(0.5f);
            waited += 0.5f;
        }
        if (_interstitialAd != null && _interstitialAd.CanShowAd())
        {
            var ad = _interstitialAd;
            _interstitialAd = null;
            RegisterReloadHandler(ad, null, FirebaseAnalyticsManager.AD_PLACEMENT_MAIN_MENU);
            _interstitialFullScreenOpen = true;
            DriveZoneChatBootstrap.SetInteractionSuspended(true);
            FirebaseAnalyticsManager.instance?.LogAdShown(FirebaseAnalyticsManager.AD_TYPE_INTERSTITIAL, "admob", FirebaseAnalyticsManager.AD_PLACEMENT_MAIN_MENU);
            ad.Show();
        }
        else
        {
            #if UNITY_EDITOR
            Debug.Log("Interstitial: ad ready nahi tha, next race ke liye reload.");
            #endif
            LoadInterstitialAd();
        }
#else
        yield break;
#endif
    }

    #region Banner Ad

#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR

#if UNITY_ANDROID || UNITY_EDITOR
    private string _adUnitId = "ca-app-pub-7176866853728675/6345498871";
#elif UNITY_IOS || UNITY_IPHONE
    private string _adUnitId = "ca-app-pub-7176866853728675/9647864344";
#endif

    BannerView _bannerView;

    private void ReloadBannerAtPosition(AdPosition pos)
    {
        DestroyAd();
    }

    public void CreateBannerView()
    {
        ReloadBannerAtPosition(AdPosition.Top);
    }

    public void LoadBannerAd(AdPosition pos = AdPosition.Top)
    {
        DestroyAd();
    }

    public void ShowBanner(string placement = "")
    {
        DestroyAd();
    }

    public void HideBanner()
    {
        _bannerView?.Hide();
    }

    void DestroyAd()
    {
        if (_bannerView != null) { _bannerView.Destroy(); _bannerView = null; }
    }

#else
    public void LoadBannerAd(int pos = 0) { }
    public void ShowBanner(string placement = "") { }
    public void HideBanner() { }
#endif
    #endregion

    #region Interstitial Ad

#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR

#if UNITY_ANDROID || UNITY_EDITOR
    private string _adInterstitial = "ca-app-pub-7176866853728675/3551814574";
#elif UNITY_IOS || UNITY_IPHONE
    private string _adInterstitial = "ca-app-pub-7176866853728675/8334782677";
#endif

    InterstitialAd _interstitialAd;

    public void LoadInterstitialAd()
    {
        if (_interstitialAd != null) { _interstitialAd.Destroy(); _interstitialAd = null; }
        var adRequest = new AdRequest();
        FirebaseAnalyticsManager.instance?.LogAdLoading(FirebaseAnalyticsManager.AD_TYPE_INTERSTITIAL);
        InterstitialAd.Load(_adInterstitial, adRequest, (InterstitialAd ad, LoadAdError error) =>
        {
            if (error != null || ad == null)
            {
                Debug.LogError("Interstitial ad failed: " + error);
                FirebaseAnalyticsManager.instance?.LogAdLoadError(FirebaseAnalyticsManager.AD_TYPE_INTERSTITIAL, "admob", error != null ? error.GetMessage() : "null_ad");
                return;
            }
            Debug.Log($"Interstitial ad loaded: {_adInterstitial}");
            _interstitialAd = ad;
            FirebaseAnalyticsManager.instance?.LogAdLoaded(FirebaseAnalyticsManager.AD_TYPE_INTERSTITIAL, "admob");
            ad.OnAdPaid += (AdValue value) =>
            {
                double revenue = value.Value / 1_000_000.0;
                FirebaseAnalyticsManager.instance?.LogAdPaid(FirebaseAnalyticsManager.AD_PLACEMENT_INGAME, FirebaseAnalyticsManager.AD_TYPE_INTERSTITIAL, "admob", revenue, value.Precision.ToString().ToLower(), value.CurrencyCode);
            };
        });
    }

    public void ShowInterstitialAd(string placement = "")
    {
        ShowInterstitialAd(null, placement);
    }

    public void ShowInterstitialAd(System.Action onClosedOrUnavailable, string placement = "")
    {
        if (!CanShowProgressGatedInterstitial())
        {
            onClosedOrUnavailable?.Invoke();
            return;
        }

        if (_interstitialFullScreenOpen)
        {
            onClosedOrUnavailable?.Invoke();
        }
        else if (_interstitialAd != null && _interstitialAd.CanShowAd())
        {
            var ad = _interstitialAd;
            _interstitialAd = null;
            string usedPlacement = string.IsNullOrEmpty(placement) ? FirebaseAnalyticsManager.AD_PLACEMENT_INGAME : placement;
            RegisterReloadHandler(ad, onClosedOrUnavailable, usedPlacement);
            _interstitialFullScreenOpen = true;
            DriveZoneChatBootstrap.SetInteractionSuspended(true);
            FirebaseAnalyticsManager.instance?.LogAdShown(FirebaseAnalyticsManager.AD_TYPE_INTERSTITIAL, "admob", usedPlacement);
            ad.Show();
        }
        else
        {
            LoadInterstitialAd();
            onClosedOrUnavailable?.Invoke();
        }
    }

    public void ShowOpenWorldTimedInterstitialAd()
    {
        StartCoroutine(ShowOpenWorldTimedInterstitialWhenReady());
    }

    private System.Collections.IEnumerator ShowOpenWorldTimedInterstitialWhenReady()
    {
        if (_interstitialFullScreenOpen)
            yield break;

        float waited = 0f;
        if (_interstitialAd == null)
            LoadInterstitialAd();

        while ((_interstitialAd == null || !_interstitialAd.CanShowAd()) && waited < 5f)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            waited += 0.5f;
        }

        if (_interstitialAd != null && _interstitialAd.CanShowAd())
        {
            var ad = _interstitialAd;
            _interstitialAd = null;
            RegisterReloadHandler(ad, null, FirebaseAnalyticsManager.AD_PLACEMENT_INGAME);
            _interstitialFullScreenOpen = true;
            DriveZoneChatBootstrap.SetInteractionSuspended(true);
            Debug.Log("Showing Open World timed interstitial ad.");
            FirebaseAnalyticsManager.instance?.LogAdShown(FirebaseAnalyticsManager.AD_TYPE_INTERSTITIAL, "admob", FirebaseAnalyticsManager.AD_PLACEMENT_INGAME);
            ad.Show();
        }
        else
        {
            Debug.LogWarning("Open World timed interstitial was not ready. Retrying next interval.");
            LoadInterstitialAd();
        }
    }

    private void RegisterReloadHandler(InterstitialAd interstitialAd, System.Action onClosedOrUnavailable = null, string placement = "")
    {
        string fbPlacement = string.IsNullOrEmpty(placement) ? FirebaseAnalyticsManager.AD_PLACEMENT_INGAME : placement;
        interstitialAd.OnAdFullScreenContentClosed += () =>
        {
            _interstitialFullScreenOpen = false;
            DriveZoneChatBootstrap.SetInteractionSuspended(false);
            FirebaseAnalyticsManager.instance?.LogAdClosed(FirebaseAnalyticsManager.AD_TYPE_INTERSTITIAL, "admob", fbPlacement);
            LoadInterstitialAd();
            onClosedOrUnavailable?.Invoke();
        };
        interstitialAd.OnAdFullScreenContentFailed += (AdError error) =>
        {
            _interstitialFullScreenOpen = false;
            DriveZoneChatBootstrap.SetInteractionSuspended(false);
            FirebaseAnalyticsManager.instance?.LogAdViewError(FirebaseAnalyticsManager.AD_TYPE_INTERSTITIAL, "admob", error != null ? error.GetMessage() : "unknown");
            LoadInterstitialAd();
            onClosedOrUnavailable?.Invoke();
        };
    }

#else
    public void LoadInterstitialAd() { }
    public void ShowInterstitialAd(string placement = "") { }
    public void ShowInterstitialAd(System.Action onClosedOrUnavailable, string placement = "") { onClosedOrUnavailable?.Invoke(); }
    public void ShowOpenWorldTimedInterstitialAd() { }
#endif
    #endregion

    #region Rewarded Ad

#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR

#if UNITY_ANDROID || UNITY_EDITOR
    private string _adUnitIdrewarded = "ca-app-pub-7176866853728675/9925651238";
#elif UNITY_IOS || UNITY_IPHONE
    private string _adUnitIdrewarded = "ca-app-pub-7176866853728675/3513700832";
#endif

    private RewardedAd _rewardedAd;
    // Dedupe concurrent load requests — bina is flag ke ad close hone par ek load shuru hota hai
    // aur user ke turant click karne par doosra LoadRewardedAd call ho jata tha, jisme SDK confuse
    // hokar slow Android networks me load nahi hota tha. Ek time pe ek hi load active rahega.
    private bool _rewardedLoading;

    public void LoadRewardedAd()
    {
        if (_rewardedLoading) return;
        if (_rewardedAd != null) { _rewardedAd.Destroy(); _rewardedAd = null; }
        _rewardedLoading = true;
        var adRequest = new AdRequest();
        FirebaseAnalyticsManager.instance?.LogAdLoading(FirebaseAnalyticsManager.AD_TYPE_REWARDED);
        RewardedAd.Load(_adUnitIdrewarded, adRequest, (RewardedAd ad, LoadAdError error) =>
        {
            _rewardedLoading = false;
            if (error != null || ad == null)
            {
                Debug.LogError("Rewarded ad failed: " + error);
                FirebaseAnalyticsManager.instance?.LogAdLoadError(FirebaseAnalyticsManager.AD_TYPE_REWARDED, "admob", error != null ? error.GetMessage() : "null_ad");
                return;
            }
            Debug.Log($"Rewarded ad loaded: {_adUnitIdrewarded}");
            _rewardedAd = ad;
            FirebaseAnalyticsManager.instance?.LogAdLoaded(FirebaseAnalyticsManager.AD_TYPE_REWARDED, "admob");
            RegisterReloadHandler(_rewardedAd);
            ad.OnAdPaid += (AdValue value) =>
            {
                double revenue = value.Value / 1_000_000.0;
                FirebaseAnalyticsManager.instance?.LogAdPaid(FirebaseAnalyticsManager.AD_PLACEMENT_INGAME, FirebaseAnalyticsManager.AD_TYPE_REWARDED, "admob", revenue, value.Precision.ToString().ToLower(), value.CurrencyCode);
            };
            // Ad show hote hi (close ka wait kiye bina) next ad pre-load karo. User ke ad
            // dekhne ke 5-30s me next ad ready ho jata hai, to consecutive "watch 2-3 ads to
            // unlock" flow stuck nahi hota.
            ad.OnAdFullScreenContentOpened += () =>
            {
                LoadRewardedAd();
            };
        });
    }

    public void ShowRewardedAd(System.Action onRewarded = null, string placement = "")
    {
        string fbPlacement = string.IsNullOrEmpty(placement) ? FirebaseAnalyticsManager.AD_PLACEMENT_INGAME : placement;
        // Rewarded ad hamesha available hai — score bonus ya extra reward ke liye
        if (_rewardedAd != null && _rewardedAd.CanShowAd())
        {
            RewardedAd ad = _rewardedAd;
            _rewardedAd = null;
            DriveZoneChatBootstrap.SetInteractionSuspended(true);
            FirebaseAnalyticsManager.instance?.LogAdShown(FirebaseAnalyticsManager.AD_TYPE_REWARDED, "admob", fbPlacement);
            ad.Show((Reward reward) =>
            {
                Debug.Log($"Rewarded: {reward.Type}, {reward.Amount}");
                FirebaseAnalyticsManager.instance?.LogAdWatchedForReward((long)reward.Amount, reward.Type);
                onRewarded?.Invoke();
            });
        }
        else
        {
            LoadRewardedAd();
            StartCoroutine(ShowRewardedWhenReady(onRewarded, fbPlacement));
        }
    }

    private System.Collections.IEnumerator ShowRewardedWhenReady(System.Action onRewarded = null, string placement = "")
    {
        float waited = 0f;
        // 12s wait (pehle 5s tha) — Android slow networks me rewarded ad load me 6-10s
        // lag jaate hain. 5s timeout pe consecutive "watch 2-3 ads" flow me 2nd ad ka
        // load complete hone se pehle hi user ko fake reward mil jata tha aur stuck dikhta tha.
        while ((_rewardedAd == null || !_rewardedAd.CanShowAd()) && waited < 12f)
        {
            yield return new WaitForSeconds(0.5f);
            waited += 0.5f;
        }

        if (_rewardedAd != null && _rewardedAd.CanShowAd())
        {
            RewardedAd ad = _rewardedAd;
            _rewardedAd = null;
            DriveZoneChatBootstrap.SetInteractionSuspended(true);
            FirebaseAnalyticsManager.instance?.LogAdShown(FirebaseAnalyticsManager.AD_TYPE_REWARDED, "admob", placement);
            ad.Show((Reward reward) =>
            {
                Debug.Log($"Rewarded: {reward.Type}, {reward.Amount}");
                FirebaseAnalyticsManager.instance?.LogAdWatchedForReward((long)reward.Amount, reward.Type);
                onRewarded?.Invoke();
            });
        }
        else
        {
            Debug.LogWarning($"Rewarded ad was not ready for placement '{placement}'. Continuing flow.");
            FirebaseAnalyticsManager.instance?.LogAdViewError(FirebaseAnalyticsManager.AD_TYPE_REWARDED, "admob", "not_ready");
            onRewarded?.Invoke();
        }
    }

    private void RegisterReloadHandler(RewardedAd ad)
    {
        ad.OnAdFullScreenContentClosed += () =>
        {
            DriveZoneChatBootstrap.SetInteractionSuspended(false);
            FirebaseAnalyticsManager.instance?.LogAdClosed(FirebaseAnalyticsManager.AD_TYPE_REWARDED, "admob", FirebaseAnalyticsManager.AD_PLACEMENT_INGAME);
            LoadRewardedAd();
        };
        ad.OnAdFullScreenContentFailed += (AdError error) =>
        {
            DriveZoneChatBootstrap.SetInteractionSuspended(false);
            FirebaseAnalyticsManager.instance?.LogAdViewError(FirebaseAnalyticsManager.AD_TYPE_REWARDED, "admob", error != null ? error.GetMessage() : "unknown");
            LoadRewardedAd();
        };
    }

#else
    public void LoadRewardedAd() { }
    public void ShowRewardedAd(System.Action onRewarded = null, string placement = "") { onRewarded?.Invoke(); }
#endif
    #endregion
}
