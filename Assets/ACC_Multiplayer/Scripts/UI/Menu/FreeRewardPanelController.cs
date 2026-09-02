using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameBalance
{
	/// <summary>
	/// Video-reward popup for the Main Menu.
	///
	/// Flow:
	///   1. First popup is scheduled once and survives scene changes.
	///   2. Player clicks Claim, rewarded video plays, coins are added, panel hides.
	///   3. Or timer expires and the panel hides without reward.
	///   4. After dismiss, wait the configured cooldown using real UTC time.
	///   5. Cooldown keeps counting while the player is in a race or another scene.
	/// </summary>
	public class FreeRewardPanelController :MonoBehaviour
	{
		const string FirstRaceCompletedKey = "FreeReward.FirstRaceCompleted";
		const string NextPopupUtcTicksKey = "FreeReward.NextPopupUtcTicks";

		[Header("Panel References")]
		[Tooltip("Root GameObject of the popup — gets enabled / disabled.")]
		[SerializeField] GameObject m_PanelRoot;
		[Tooltip("Claim button — when clicked, rewarded video plays.")]
		[SerializeField] Button m_ClaimButton;
		[Tooltip("Countdown text shown as 1:00 → 0:00")]
		[SerializeField] TextMeshProUGUI m_TimerText;

		[Header("Reward Settings")]
		[SerializeField] int m_CoinReward = 1000;
		[Tooltip("How long the panel stays visible if the player ignores it (seconds).")]
		[SerializeField] float m_PanelVisibleDuration = 60f;

		[Header("Trigger Timing (persistent across scenes)")]
		[Tooltip("Short delay (seconds) after main menu loads before the FIRST popup appears.")]
		[SerializeField] float m_DelayAfterMenuLoad = 2f;
		[Tooltip("Random cooldown range (minutes) between subsequent popups. This persists through races and scene loads.")]
		[SerializeField] Vector2 m_CooldownMinutes = new Vector2 (30f, 30f);

		[Header("Debug")]
		[SerializeField] bool m_DebugLogs = true;

		Coroutine m_LoopCoroutine;
		bool m_PanelActive;

		void OnEnable ()
		{
			if (m_PanelRoot != null) m_PanelRoot.SetActive (false);
			if (m_ClaimButton != null)
			{
				m_ClaimButton.onClick.RemoveListener (OnClaimClicked);
				m_ClaimButton.onClick.AddListener (OnClaimClicked);
			}

			if (!IsUnlockedAfterFirstRace ())
			{
				if (m_DebugLogs) Debug.Log ("[FreeReward] Disabled until first race is completed");
				return;
			}

			m_LoopCoroutine = StartCoroutine (TriggerLoop ());
		}

		void OnDisable ()
		{
			if (m_LoopCoroutine != null) StopCoroutine (m_LoopCoroutine);
			m_LoopCoroutine = null;
			if (m_ClaimButton != null) m_ClaimButton.onClick.RemoveListener (OnClaimClicked);

			if (m_PanelActive)
			{
				ScheduleNextPopupFromCooldown ("scene unloaded while panel was visible");
			}

			HidePanel ();
		}

		IEnumerator TriggerLoop ()
		{
			if (!PlayerPrefs.HasKey (NextPopupUtcTicksKey))
			{
				ScheduleNextPopupSeconds (m_DelayAfterMenuLoad, "first popup");
			}

			while (true)
			{
				yield return WaitUntilNextPopupTime ();
				yield return ShowPanelAndWait ();
			}
		}

		IEnumerator WaitUntilNextPopupTime ()
		{
			while (true)
			{
				double secondsRemaining = GetSecondsUntilNextPopup ();
				if (secondsRemaining <= 0d)
				{
					yield break;
				}

				if (m_DebugLogs) Debug.Log ($"[FreeReward] Next popup in {secondsRemaining / 60d:F1} min");
				yield return new WaitForSecondsRealtime ((float)Math.Min (secondsRemaining, 60d));
			}
		}

		IEnumerator ShowPanelAndWait ()
		{
			ShowPanel ();
			float remaining = m_PanelVisibleDuration;
			while (remaining > 0f && m_PanelActive)
			{
				UpdateTimerText (remaining);
				yield return null;
				remaining -= Time.deltaTime;
			}
			if (m_PanelActive)
			{
				if (m_DebugLogs) Debug.Log ("[FreeReward] Timer expired — panel hidden");
				ScheduleNextPopupFromCooldown ("timer expired");
				HidePanel ();
			}
		}

		void ShowPanel ()
		{
			if (m_PanelRoot != null)
			{
				m_PanelRoot.SetActive (true);
				var animators = m_PanelRoot.GetComponentsInChildren<Animator> (includeInactive: true);
				foreach (var animator in animators)
				{
					animator.enabled = true;
				}
			}
			m_PanelActive = true;
			UpdateTimerText (m_PanelVisibleDuration);
			if (m_DebugLogs) Debug.Log ("[FreeReward] Panel shown");
		}

		void HidePanel ()
		{
			if (m_PanelRoot != null) m_PanelRoot.SetActive (false);
			m_PanelActive = false;
		}

		void UpdateTimerText (float secondsRemaining)
		{
			if (m_TimerText == null) return;
			int total = Mathf.CeilToInt (Mathf.Max (0f, secondsRemaining));
			int min = total / 60;
			int sec = total % 60;
			m_TimerText.text = string.Format ("{0}:{1:00}", min, sec);
		}

		void OnClaimClicked ()
		{
			if (!m_PanelActive) return;
			ScheduleNextPopupFromCooldown ("claim clicked");
			HidePanel ();   // Hide popup immediately so player can't double-claim while ad loads.
			if (m_DebugLogs) Debug.Log ("[FreeReward] Claim clicked — showing rewarded ad");

			var ads = GoogleAdsManager.instance;
			if (ads != null)
			{
				ads.ShowRewardedAd (GrantReward, "FreeRewardPopup");
			}
			else
			{
				// Editor / no-ads fallback — just give the reward.
				GrantReward ();
			}
		}

		void GrantReward ()
		{
			PlayerProfile.Money += m_CoinReward;
			if (m_DebugLogs) Debug.Log ($"[FreeReward] Reward granted: +{m_CoinReward} coins");
		}

		public static void MarkFirstRaceCompleted ()
		{
			if (PlayerPrefs.GetInt (FirstRaceCompletedKey, 0) == 1)
			{
				return;
			}

			PlayerPrefs.SetInt (FirstRaceCompletedKey, 1);
			PlayerPrefs.DeleteKey (NextPopupUtcTicksKey);
			PlayerPrefs.Save ();
		}

		static bool IsUnlockedAfterFirstRace ()
		{
			return PlayerPrefs.GetInt (FirstRaceCompletedKey, 0) == 1 || PlayerProfile.GetTracksPlayedCount () > 0;
		}

		void ScheduleNextPopupFromCooldown (string reason)
		{
			float min = Mathf.Min (m_CooldownMinutes.x, m_CooldownMinutes.y);
			float max = Mathf.Max (m_CooldownMinutes.x, m_CooldownMinutes.y);
			float minutes = Mathf.Approximately (min, max) ? min : UnityEngine.Random.Range (min, max);
			ScheduleNextPopupSeconds (minutes * 60f, reason);
		}

		void ScheduleNextPopupSeconds (float seconds, string reason)
		{
			DateTime nextPopupUtc = DateTime.UtcNow.AddSeconds (Mathf.Max (0f, seconds));
			PlayerPrefs.SetString (NextPopupUtcTicksKey, nextPopupUtc.Ticks.ToString ());
			PlayerPrefs.Save ();

			if (m_DebugLogs) Debug.Log ($"[FreeReward] Scheduled next popup in {seconds / 60f:F1} min ({reason})");
		}

		double GetSecondsUntilNextPopup ()
		{
			if (!long.TryParse (PlayerPrefs.GetString (NextPopupUtcTicksKey, string.Empty), out long ticks) ||
				ticks < DateTime.MinValue.Ticks ||
				ticks > DateTime.MaxValue.Ticks)
			{
				ScheduleNextPopupSeconds (m_DelayAfterMenuLoad, "missing schedule");
				return m_DelayAfterMenuLoad;
			}

			return (new DateTime (ticks, DateTimeKind.Utc) - DateTime.UtcNow).TotalSeconds;
		}
	}
}
