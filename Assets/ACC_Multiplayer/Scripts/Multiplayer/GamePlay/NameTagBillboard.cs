using UnityEngine;

/// <summary>
/// Keeps the name tag always facing the main camera (billboard effect).
/// Attach this to the NickNameInWorld prefab.
/// </summary>
public class NameTagBillboard : MonoBehaviour
{
    private Camera mainCamera;

    void Start()
    {
        mainCamera = Camera.main;
    }

    void LateUpdate()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera != null)
        {
            transform.rotation = mainCamera.transform.rotation;
        }
    }
}
