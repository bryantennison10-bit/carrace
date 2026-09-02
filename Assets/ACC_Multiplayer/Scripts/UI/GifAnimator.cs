using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cycles through a list of sprites to simulate a GIF animation on a UI Image.
/// Attach to the same GameObject as the pointer Image.
/// Populate 'frames' with the individual PNG frames extracted from your GIF.
/// </summary>
public class GifAnimator : MonoBehaviour
{
    [Tooltip("Individual frames of your GIF, in order. Export each frame as a PNG from your GIF editor.")]
    public Sprite[] frames;

    [Tooltip("How many frames to display per second (e.g. 12 for a normal tap animation).")]
    public float framesPerSecond = 12f;

    private Image _image;
    private Coroutine _animationCoroutine;

    private void Awake()
    {
        _image = GetComponent<Image>();
    }

    private void OnEnable()
    {
        if (frames != null && frames.Length > 0)
            _animationCoroutine = StartCoroutine(Animate());
    }

    private void OnDisable()
    {
        if (_animationCoroutine != null)
        {
            StopCoroutine(_animationCoroutine);
            _animationCoroutine = null;
        }
    }

    private IEnumerator Animate()
    {
        int index = 0;
        float delay = 1f / Mathf.Max(framesPerSecond, 0.1f);

        while (true)
        {
            if (_image != null && frames[index] != null)
                _image.sprite = frames[index];

            index = (index + 1) % frames.Length;
            yield return new WaitForSeconds(delay);
        }
    }
}
