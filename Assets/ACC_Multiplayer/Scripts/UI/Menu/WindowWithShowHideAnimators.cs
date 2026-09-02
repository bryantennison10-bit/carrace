using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Window with animation and play sounds when open or close. 
/// </summary>
public class WindowWithShowHideAnimators :Window
{

	[SerializeField] float DellayFirstShow = 0f;
	[SerializeField] float DellayToDesableGO = 0f;
	[SerializeField] AudioClip ShowClip;
	[SerializeField] AudioClip HideClip;
	
	[Header("Animation Control")]
	[Tooltip("If true, disables automatic animator control - allows manual animation setup")]
	[SerializeField] bool useManualAnimations = false;

	Coroutine ShowHideCoroutine;

	bool IsInitialized;

	Animator _Animator;
	Animator Animator
	{
		get
		{
			if (_Animator == null)
			{
				_Animator = GetComponent<Animator> ();
			}
			return _Animator;
		}
	}

	public override void Open ()
	{
		// If managed externally (e.g., by FooterTabManager), skip WindowsController integration
		if (IsManagedExternally)
		{
			gameObject.SetActive (true);
			
			// Disable any animators to make it instant
			if (Animator != null)
			{
				Animator.enabled = false;
			}
			return;
		}

		// Activate GameObject FIRST before starting coroutine
		gameObject.SetActive (true);
		
		StopCoroutine ();
		ShowHideCoroutine = StartCoroutine (DoShowAnimation ());
	}

	IEnumerator DoShowAnimation ()
	{

		if (!IsInitialized)
		{
			yield return new WaitForSecondsRealtime (DellayFirstShow);
			IsInitialized = true;
		}

		if (Animator && !useManualAnimations)
		{
			Animator.SetTrigger (C.ShowTrigger);
		}

		SoundControllerInUI.PlayAudioClip (ShowClip);

		ShowHideCoroutine = null;
	}

	public override void Close ()
	{
		// If managed externally (e.g., by FooterTabManager), just deactivate
		if (IsManagedExternally)
		{
			gameObject.SetActive (false);
			
			// Re-enable animator for next time
			if (Animator != null)
			{
				Animator.enabled = true;
			}
			return;
		}

		// Only start coroutine if GameObject is active
		if (!gameObject.activeInHierarchy)
		{
			// If already inactive, no need to animate
			return;
		}

		StopCoroutine ();
		ShowHideCoroutine = StartCoroutine (DoHideAnimation ());
	}

	IEnumerator DoHideAnimation ()
	{
		SoundControllerInUI.PlayAudioClip (HideClip);

		if (Animator && !useManualAnimations)
		{
			Animator.SetTrigger (C.HideTrigger);
		}

		yield return new WaitForSecondsRealtime (DellayToDesableGO);

		ShowHideCoroutine = null;
		gameObject.SetActive (false);
}

void StopCoroutine ()
{
	// Only stop if GameObject is active (can't stop coroutine on inactive GO)
	if (gameObject.activeInHierarchy && ShowHideCoroutine != null)
	{
		base.StopCoroutine (ShowHideCoroutine);
		ShowHideCoroutine = null;
	}
}}