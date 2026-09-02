using UnityEngine;
using System.Collections;

/// <summary>
/// Simple camera shake utility for powerup impacts
/// </summary>
public static class CameraShakeUtility
{
    /// <summary>
    /// Shake the main camera with specified intensity and duration
    /// </summary>
    public static void ShakeCamera(float duration = 0.3f, float magnitude = 0.3f)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            CameraShaker shaker = mainCamera.GetComponent<CameraShaker>();
            if (shaker == null)
            {
                shaker = mainCamera.gameObject.AddComponent<CameraShaker>();
            }
            shaker.Shake(duration, magnitude);
        }
    }
}

/// <summary>
/// Component that actually performs the camera shake
/// </summary>
public class CameraShaker : MonoBehaviour
{
    private Vector3 originalPosition;
    private bool isShaking = false;
    
    public void Shake(float duration, float magnitude)
    {
        if (!isShaking)
        {
            StartCoroutine(ShakeCoroutine(duration, magnitude));
        }
    }
    
    private IEnumerator ShakeCoroutine(float duration, float magnitude)
    {
        isShaking = true;
        originalPosition = transform.localPosition;
        
        float elapsed = 0f;
        
        while (elapsed < duration)
        {
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;
            
            transform.localPosition = originalPosition + new Vector3(x, y, 0f);
            
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        transform.localPosition = originalPosition;
        isShaking = false;
    }
}
