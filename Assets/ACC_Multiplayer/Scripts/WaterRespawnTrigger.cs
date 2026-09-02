using UnityEngine;

public class WaterRespawnTrigger : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        // Check if the object that entered is a car
        if (other.CompareTag("Car"))
        {
            // Try to get CarController from the object or its parents
            CarController car = other.GetComponentInParent<CarController>();

            if (car != null)
            {
                // In multiplayer, only the car's owner should respawn.
                // Otherwise every observer respawns the remote car locally,
                // which fights with the network sync and corrupts other players' view.
                if (WorldLoading.IsMultiplayer)
                {
                    var mpCar = car.GetComponent<MultiplayerCarController>();
                    if (mpCar != null && !mpCar.IsMine) return;
                }

                car.ResetPosition();
#if UNITY_EDITOR
                Debug.Log("🚗 Car fell into water → Respawned!");
#endif
            }
        }
    }
}
