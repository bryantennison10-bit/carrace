using System.Collections;
using UnityEngine;

/// <summary>
/// Attach this to a UI panel to make it usable as a Window and play a helper object whenever it becomes active.
/// </summary>
public class PanelWindow : WindowWithShowHideAnimators
{
	[Header("Panel Enable Object")]
	[Tooltip("Enabled when this panel becomes active, then disabled after the duration.")]
	[SerializeField] GameObject WindowOpenObject;
	[SerializeField] float DisableWindowOpenObjectAfter = 1f;

	Coroutine WindowOpenObjectCoroutine;

	protected override void Awake()
	{
		base.Awake();

		OnEnableAction += PlayWindowOpenObject;
		OnDisableAction += StopWindowOpenObjectRoutine;
	}

	private void StopWindowOpenObjectRoutine()
	{
		if (WindowOpenObjectCoroutine == null)
		{
			return;
		}

		StopCoroutine(WindowOpenObjectCoroutine);
		WindowOpenObjectCoroutine = null;
	}

	private void PlayWindowOpenObject()
	{
		if (WindowOpenObject == null)
		{
			return;
		}

		if (WindowOpenObjectCoroutine != null)
		{
			StopCoroutine(WindowOpenObjectCoroutine);
			WindowOpenObjectCoroutine = null;
		}

		WindowOpenObjectCoroutine = StartCoroutine(PlayWindowOpenObjectRoutine());
	}

	private IEnumerator PlayWindowOpenObjectRoutine()
	{
		WindowOpenObject.SetActive(true);

		Animator animator = WindowOpenObject.GetComponent<Animator>();
		if (animator != null)
		{
			animator.Rebind();
			animator.Update(0f);
		}

		yield return new WaitForSecondsRealtime(Mathf.Max(0f, DisableWindowOpenObjectAfter));

		WindowOpenObject.SetActive(false);
		WindowOpenObjectCoroutine = null;
	}
}
