using UnityEngine;

/// <summary>
/// Scene-level settings for the open-world route arrows drawn by MinimapSystem.
/// Add this to one GameObject in an open-world scene, then tune these values per scene.
/// </summary>
public class OpenWorldRouteArrowsConfig : MonoBehaviour
{
    [Header("Activation")]
    [SerializeField] private bool showArrows = true;
    [SerializeField] private bool applyAutomatically = true;

    [Header("Look")]
    [SerializeField] private Color arrowColor = new Color(0.18f, 1f, 0.92f, 1f);
    [SerializeField] private float arrowWidth = 2.2f;

    [Header("Prefab Arrows")]
    [Tooltip("Optional arrow prefab. If assigned, open-world route uses prefab arrows instead of the line-texture chevrons.")]
    [SerializeField] private GameObject arrowPrefab;
    [SerializeField] private Vector3 prefabRotationOffset = Vector3.zero;
    [SerializeField] private int arrowCount = 12;
    [Tooltip("Gap between prefab arrows in metres.")]
    [SerializeField] private float spacing = 8f;

    [Header("Position")]
    [Tooltip("Snap arrows to the road/ground by raycast.")]
    [SerializeField] private bool snapToGround = true;
    [Tooltip("Height above the road to prevent flicker/z-fighting.")]
    [SerializeField] private float heightOffset = 0.06f;
    [Tooltip("When fade is off, arrows begin this many metres in front of the car.")]
    [SerializeField] private float startAheadDistance = 12f;

    [Header("Motion")]
    [Tooltip("How fast the arrow texture flows toward the destination.")]
    [SerializeField] private float scrollSpeed = 1.2f;

    [Header("Fade Near Car")]
    [Tooltip("Fade arrows near the car instead of hard-cutting them.")]
    [SerializeField] private bool fadeNearCar = true;
    [Tooltip("Distance over which near-car arrows fade in. Bigger = smoother and farther from car.")]
    [SerializeField] private float fadeDistance = 18f;
    [Tooltip("How gently the fade ramps in. Higher = softer/smoother.")]
    [Range(0.5f, 3f)]
    [SerializeField] private float fadeSoftness = 1.6f;

    [Header("Wrong Way")]
    [Tooltip("If car forward dot route forward is below this, hide route arrows behind the car and show direction hint.")]
    [SerializeField] private float oppositeDirectionDot = 0.15f;

    public bool ShowArrows => showArrows;
    public Color ArrowColor => arrowColor;
    public float ArrowWidth => arrowWidth;
    public GameObject ArrowPrefab => arrowPrefab;
    public Vector3 PrefabRotationOffset => prefabRotationOffset;
    public int ArrowCount => arrowCount;
    public float Spacing => spacing;
    public bool SnapToGround => snapToGround;
    public float HeightOffset => heightOffset;
    public float StartAheadDistance => startAheadDistance;
    public float ScrollSpeed => scrollSpeed;
    public bool FadeNearCar => fadeNearCar;
    public float FadeDistance => fadeDistance;
    public float FadeSoftness => fadeSoftness;
    public float OppositeDirectionDot => oppositeDirectionDot;

    private void OnEnable()
    {
        ApplyToSceneMinimaps();
    }

    private void Start()
    {
        ApplyToSceneMinimaps();
    }

    private void OnValidate()
    {
        arrowWidth = Mathf.Max(0.05f, arrowWidth);
        arrowCount = Mathf.Max(1, arrowCount);
        spacing = Mathf.Max(0.5f, spacing);
        heightOffset = Mathf.Max(0f, heightOffset);
        startAheadDistance = Mathf.Max(0f, startAheadDistance);
        fadeDistance = Mathf.Max(0f, fadeDistance);
        scrollSpeed = Mathf.Max(0f, scrollSpeed);

        if (Application.isPlaying)
        {
            ApplyToSceneMinimaps();
        }
    }

    public void ApplyToSceneMinimaps()
    {
        if (!applyAutomatically)
        {
            return;
        }

        MinimapSystem[] minimaps = FindObjectsOfType<MinimapSystem>();
        for (int i = 0; i < minimaps.Length; i++)
        {
            if (minimaps[i] != null)
            {
                minimaps[i].ApplyOpenWorldRouteArrowsConfig(this);
            }
        }
    }
}
