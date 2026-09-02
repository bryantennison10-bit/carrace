using GameBalance;
using UnityEngine;

/// <summary>
/// Shows an interstitial ad every fixed amount of active Open World driving time.
/// Counts only gameplay time: pauses and loading screens do not advance the timer.
/// </summary>
public class OpenWorldTimedInterstitialAd : MonoBehaviour
{
    const float IntervalSeconds = 15f * 60f;

    float elapsedGameplaySeconds;

    void Update()
    {
        if (!IsOpenWorldGameplayActive()) return;

        elapsedGameplaySeconds += Time.deltaTime;
        if (elapsedGameplaySeconds < IntervalSeconds) return;

        elapsedGameplaySeconds = 0f;

        if (GoogleAdsManager.instance != null)
        {
            GoogleAdsManager.instance.ShowOpenWorldTimedInterstitialAd();
        }
        else
        {
            Debug.LogWarning("[OpenWorldTimedInterstitialAd] GoogleAdsManager not found.");
        }
    }

    bool IsOpenWorldGameplayActive()
    {
        if (GameController.Instance == null) return false;
        if (GameController.RaceIsEnded) return false;
        if (GameController.InPause) return false;
        if (!LoadingScreenUI.IsLoaded) return false;
        if (GameController.PlayerCar == null) return false;

        return WorldLoading.IsOpenWorldSession ||
            WorldLoading.RegimeSettings is OpenWorldRegimeSettings;
    }
}
