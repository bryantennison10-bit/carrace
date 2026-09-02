using UnityEngine;

/// <summary>
/// Makes the sprite always face the camera
/// </summary>
public class Billboard : MonoBehaviour
{
    [SerializeField] private bool keepUpright = true;

    private Camera mainCamera;

    void Start()
    {
        mainCamera = Camera.main;
    }

    void LateUpdate()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera != null)
        {
            if (keepUpright)
            {
                Vector3 directionToCamera = mainCamera.transform.position - transform.position;
                directionToCamera.y = 0f;

                if (directionToCamera.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(-directionToCamera.normalized, Vector3.up);
                }
            }
            else
            {
                // Make the sprite face the camera
                transform.LookAt(transform.position + mainCamera.transform.rotation * Vector3.forward,
                               mainCamera.transform.rotation * Vector3.up);
            }
        }
    }
}
