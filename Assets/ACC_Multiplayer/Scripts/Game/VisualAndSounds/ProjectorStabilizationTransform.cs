using UnityEngine;

public class ProjectorStabilizationTransform : MonoBehaviour {

	CarController Car;
	Renderer CachedRenderer;

	// LateUpdate so we run after car movement (no one-frame lag on the projector).
	void Start () {
		Car = GetComponentInParent<CarController> ();
		if (Car == null)
		{
			Debug.LogError ("CarController not found in parent");
			Destroy (gameObject);
			return;
		}
		// Cache a renderer for visibility culling — projector for off-screen cars wastes work.
		CachedRenderer = GetComponentInParent<Renderer>();
	}

	void LateUpdate () {
		// Bail safely if the car was destroyed mid-race — Unity returns "fake null"
		// for destroyed UnityEngine.Object refs, so == null catches that.
		if (Car == null) return;

		// Skip the rotation work entirely when this car isn't on-screen.
		if (CachedRenderer != null && !CachedRenderer.isVisible) return;

		var carDirection = Car.transform.TransformDirection(Vector3.forward);
		carDirection.y = 0;

		// LookRotation throws if the input is exactly zero; guard against that.
		if (carDirection.sqrMagnitude < 0.0001f) return;

		transform.rotation = Quaternion.LookRotation (carDirection, Vector3.up);
	}
}
