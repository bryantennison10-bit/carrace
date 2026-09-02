using UnityEngine;

/// <summary>
/// Forza-style racing line. Lays a row of arrow prefabs on the road ahead of the
/// player car, scrolling forward along the active <see cref="WaypointCircuit"/>.
/// Each arrow is coloured by the LATERAL acceleration the upcoming corner demands
/// at the car's current speed (a = v² · curvature):
///   low  -> blue (straight / safe)
///   mid  -> yellow (tightening / lift)
///   high -> red (brake — too fast for this corner)
///
/// Because the colour uses v², the SAME corner turns red when you're fast and
/// stays blue when you're slow — exactly the Forza behaviour.
///
/// Setup: drop this on one empty GameObject in the race scene, assign an arrow
/// prefab (authored pointing along +Z, lying flat in the XZ plane), and set the
/// Road Mask to the "Road" layer. The system finds the player car and circuit on
/// its own each frame.
/// </summary>
public class RacingLineArrows : MonoBehaviour
{
    [Header("Arrow Prefab")]
    [Tooltip("Your arrow prefab. Author it pointing along +Z and lying flat (facing up).")]
    [SerializeField] private GameObject arrowPrefab;
    [Tooltip("Extra rotation applied to every arrow, in case the prefab's forward/up isn't +Z/up.")]
    [SerializeField] private Vector3 prefabRotationOffset = Vector3.zero;

    [Header("Layout")]
    [Tooltip("How many arrows are shown ahead of the car.")]
    [SerializeField] private int arrowCount = 12;
    [Tooltip("Distance between arrows, in meters.")]
    [SerializeField] private float spacing = 8f;
    [Tooltip("How far ahead of the car the first arrow sits, in meters.")]
    [SerializeField] private float startAhead = 6f;
    [Tooltip("Forward scroll speed of the arrows (m/s). 0 = match the car's own speed.")]
    [SerializeField] private float scrollSpeed = 0f;

    [Header("Ground Fit")]
    [SerializeField] private LayerMask roadMask = ~0;
    [Tooltip("Raycast starts this far above the sampled route point.")]
    [SerializeField] private float rayUp = 3f;
    [Tooltip("Raycast travels this far downward looking for the road.")]
    [SerializeField] private float rayDown = 8f;
    [Tooltip("Sit this far above the road surface to avoid z-fighting.")]
    [SerializeField] private float heightOffset = 0.05f;
    [Tooltip("Tilt arrows to match road banking / slope using the surface normal.")]
    [SerializeField] private bool alignToSurface = true;

    [Header("Colour (Lateral-G thresholds)")]
    [SerializeField] private Color straightColor = new Color (0.15f, 0.5f, 1f, 1f);
    [SerializeField] private Color curveColor = new Color (1f, 0.85f, 0.1f, 1f);
    [SerializeField] private Color steepColor = new Color (1f, 0.15f, 0.1f, 1f);
    [Tooltip("Below this lateral-g the line is fully blue.")]
    [SerializeField] private float blueG = 0.25f;
    [Tooltip("Around this lateral-g the line is fully yellow.")]
    [SerializeField] private float yellowG = 0.55f;
    [Tooltip("At/above this lateral-g the line is fully red.")]
    [SerializeField] private float redG = 0.9f;
    [Tooltip("Half-window (meters) used to estimate corner curvature.")]
    [SerializeField] private float curvatureSampleStep = 3f;

    [Header("Activation")]
    [Tooltip("Only show the line once the race has started.")]
    [SerializeField] private bool onlyDuringRace = true;

    private const float Gravity = 9.81f;
    private static readonly int ColorId = Shader.PropertyToID ("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID ("_BaseColor");

    private struct Arrow
    {
        public Transform t;
        public SpriteRenderer sprite;     // set if the prefab colours via a SpriteRenderer
        public Renderer meshRenderer;     // otherwise colour via MaterialPropertyBlock
    }

    private Arrow[] arrows;
    private MaterialPropertyBlock mpb;
    private float scrollOffset;
    private bool visible = true;

    private void Awake ()
    {
        if (arrowPrefab == null)
        {
            Debug.LogWarning ("[RacingLineArrows] No arrow prefab assigned — disabling.", this);
            enabled = false;
            return;
        }

        mpb = new MaterialPropertyBlock ();
        arrows = new Arrow[Mathf.Max (1, arrowCount)];

        for (int i = 0; i < arrows.Length; i++)
        {
            GameObject go = Instantiate (arrowPrefab, transform);

            arrows[i] = new Arrow
            {
                t = go.transform,
                sprite = go.GetComponentInChildren<SpriteRenderer> (),
                meshRenderer = go.GetComponentInChildren<Renderer> ()
            };
        }
    }

    private void LateUpdate ()
    {
        CarController car = GameController.PlayerCar;

        bool shouldShow =
            car != null &&
            (!onlyDuringRace || (GameController.Instance != null && GameController.RaceIsStarted));

        WaypointCircuit circuit = car != null ? car.PositioningCar.Circuit : null;

        // Race tracks only — skip open-world (discrete waypoints) and missing circuits.
        if (!shouldShow || circuit == null || circuit.IsOpenWorld)
        {
            SetVisible (false);
            return;
        }

        SetVisible (true);

        float baseDist = car.PositioningCar.ProgressDistance;
        float speed = car.CurrentSpeed; // m/s

        // Scroll the whole row forward, wrapping within one spacing so arrows recycle seamlessly.
        float flow = scrollSpeed > 0f ? scrollSpeed : speed;
        scrollOffset = Mathf.Repeat (scrollOffset + flow * Time.deltaTime, spacing);

        for (int i = 0; i < arrows.Length; i++)
        {
            float dist = baseDist + startAhead + scrollOffset + i * spacing;
            WaypointCircuit.RoutePoint rp = circuit.GetRoutePoint (dist);

            Vector3 pos = rp.position;
            Vector3 normal = Vector3.up;

            if (Physics.Raycast (pos + Vector3.up * rayUp, Vector3.down, out RaycastHit hit, rayUp + rayDown, roadMask, QueryTriggerInteraction.Ignore))
            {
                pos = hit.point;
                if (alignToSurface)
                    normal = hit.normal;
            }
            pos += normal * heightOffset;

            Transform t = arrows[i].t;
            t.position = pos;

            Vector3 forward = rp.direction;
            if (forward.sqrMagnitude < 1e-4f)
                forward = t.forward;
            t.rotation = Quaternion.LookRotation (forward, normal) * Quaternion.Euler (prefabRotationOffset);

            // Lateral-g demanded by the corner at the current speed.
            float curvature = CurvatureAt (circuit, dist);   // 1/R (rad per meter)
            float lateralG = (speed * speed * curvature) / Gravity;
            SetArrowColor (i, ColorFromG (lateralG));
        }
    }

    /// <summary>Approximate curvature (1/radius) at a distance by comparing route direction either side.</summary>
    private float CurvatureAt (WaypointCircuit circuit, float dist)
    {
        Vector3 dBefore = circuit.GetRoutePoint (dist - curvatureSampleStep).direction;
        Vector3 dAfter = circuit.GetRoutePoint (dist + curvatureSampleStep).direction;
        float angleRad = Vector3.Angle (dBefore, dAfter) * Mathf.Deg2Rad;
        return angleRad / (2f * curvatureSampleStep);
    }

    private Color ColorFromG (float g)
    {
        if (g <= blueG)
            return straightColor;
        if (g <= yellowG)
            return Color.Lerp (straightColor, curveColor, Mathf.InverseLerp (blueG, yellowG, g));
        return Color.Lerp (curveColor, steepColor, Mathf.InverseLerp (yellowG, redG, g));
    }

    private void SetArrowColor (int i, Color c)
    {
        if (arrows[i].sprite != null)
        {
            arrows[i].sprite.color = c;
            return;
        }

        Renderer r = arrows[i].meshRenderer;
        if (r != null)
        {
            r.GetPropertyBlock (mpb);
            mpb.SetColor (ColorId, c);       // Built-in / legacy shaders
            mpb.SetColor (BaseColorId, c);   // URP/HDRP Lit
            r.SetPropertyBlock (mpb);
        }
    }

    private void SetVisible (bool show)
    {
        if (show == visible || arrows == null)
            return;

        visible = show;
        for (int i = 0; i < arrows.Length; i++)
        {
            if (arrows[i].t != null)
                arrows[i].t.gameObject.SetActive (show);
        }
    }
}
