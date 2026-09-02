using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.AI;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;

/// <summary>
/// Minimap system that shows waypoints, player, and AI cars
/// Place this script on a GameObject with the minimap UI
/// </summary>
public class MinimapSystem : MonoBehaviourPunCallbacks
{
    [Header("Minimap Camera Settings")]
    [SerializeField] private Camera minimapCamera;
    [SerializeField] private float cameraHeight = 100f;
    [SerializeField] private float cameraZoom = 50f;
    [SerializeField] private bool followPlayer = true;

    [Header("Open World Map")]
    [Tooltip("Shows a real top-view camera map for open world scenes instead of drawing waypoint/road lines.")]
    [SerializeField] private bool openWorldMap = false;
    [Tooltip("Automatically enables open world map mode when the session or WaypointCircuit is marked as open world.")]
    [SerializeField] private bool autoEnableOpenWorldMap = true;
    [Tooltip("Layers visible to the open world minimap camera. Include terrain, buildings, roads, props, etc.")]
    [SerializeField] private LayerMask openWorldMapLayers = ~0;
    [Tooltip("Layers hidden from the open-world/full-map camera. Put Tree/Obstacle/Prop layers here so they never appear on the map.")]
    [SerializeField] private LayerMask openWorldMapExcludedLayers = 0;
    [SerializeField] private bool autoExcludeFoliageAndObstacleLayers = true;
    [Tooltip("Chhote (live) minimap par terrain ke trees/foliage chhupao, taaki player ke aas-paas ped 'spawn' hote na dikhe. Sirf minimap camera par asar, asli view me trees rahenge.")]
    [SerializeField] private bool hideTreesOnMinimap = true;
    [SerializeField] private float openWorldCameraHeight = 700f;
    [SerializeField] private float openWorldCameraZoom = 420f;
    [SerializeField] private bool openWorldMapNorthUp = true;
    [Tooltip("Small minimap par player arrow ko hamesha UP (front) rakho aur map/world ko car ke around ghumao (heading-up style, jaise race track me). Full map par lagu nahi hota. ON hone par open world ka North-Up override ho jata hai.")]
    [SerializeField] private bool minimapHeadingUp = true;
    [SerializeField] private Color openWorldMapBackgroundColor = new Color(0.08f, 0.1f, 0.12f, 1f);
    [SerializeField] private int openWorldRenderTextureSize = 2048;
    [SerializeField] private bool forceCircularMinimapInOpenWorld = true;

    [Header("Full Map")]
    [SerializeField] private bool enableFullMapOnClick = true;
    [SerializeField] private bool fullMapOnlyInOpenWorld = true;
    [SerializeField] private KeyCode fullMapToggleKey = KeyCode.M;
    [SerializeField] private float fullMapCameraZoom = 900f;
    [SerializeField] private Transform fullMapCenterOverride;
    [SerializeField] private Vector3 fullMapCenter = Vector3.zero;
    [SerializeField] private bool fullMapCenterFromTerrain = true;
    [SerializeField] private bool fullMapCenterFromWaypoints = true;
    [SerializeField] private bool fullMapFitTerrainOnOpen = true;
    [Tooltip("Open the full map zoomed in on the player (minimap-style) instead of fit-to-terrain. The player can still zoom out / pan to see the whole map.")]
    [SerializeField] private bool fullMapOpenAtPlayer = true;
    [Tooltip("Default zoom (orthographic half-size) when the full map opens on the player. Smaller = more zoomed in.")]
    [SerializeField] private float fullMapPlayerZoom = 300f;
    [Tooltip("Keep re-centring the full map on the car every frame while it's open. When OFF (default), the map centres on the car once on open and then stays put, so the destination pin stays fixed and the car drives across the map (instead of the pin sliding toward the car).")]
    [SerializeField] private bool fullMapFollowPlayer = false;
    [SerializeField] private bool fullMapUseRendererBoundsFallback = true;
    [SerializeField] private float fullMapTerrainPadding = 1.08f;
    [SerializeField] private float fullMapMinZoom = 120f;
    [SerializeField] private float fullMapMaxZoom = 2500f;
    [SerializeField] private float fullMapZoomStep = 0.12f;
    [SerializeField] private bool fullMapAllowPan = true;
    [Tooltip("Slack (in view half-sizes) the full map can be dragged past the terrain edge. 0 = strictly within terrain.")]
    [SerializeField] private float fullMapPanMargin = 0f;
    [SerializeField] private bool fullMapFillScreen = true;
    [SerializeField] private int fullMapSortingOrder = 32760;
    [Header("Full Map Close Button")]
    [SerializeField] private Sprite fullMapCloseSprite;
    [SerializeField] private Vector2 fullMapCloseButtonSize = new Vector2(64f, 64f);
    [SerializeField] private Vector2 fullMapCloseButtonPadding = new Vector2(24f, 24f);
    [SerializeField] private Color fullMapCloseButtonColor = Color.white;
    [Header("Optional UI Icon Overrides")]
    [Tooltip("Optional full-map player icon. None = use Player Icon Sprite above.")]
    [SerializeField] private Sprite fullMapPlayerIconSprite;
    [SerializeField] private float fullMapPlayerIconSize = 48f;
    [Tooltip("Optional full-map AI/opponent icon. None = use AI Icon Sprite above.")]
    [SerializeField] private Sprite fullMapAiIconSprite;
    [SerializeField] private float fullMapAiIconSize = 42f;
    [Tooltip("Optional destination/target marker used on full map and minimap. None = generated circle marker.")]
    [SerializeField] private Sprite targetPointIconSprite;
    [SerializeField] private float fullMapTargetPointIconSize = 72f;
    [SerializeField] private float minimapTargetPointIconSize = 24f;
    [Tooltip("Optional image for the BUILD ROUTE button. None = generated green button with text.")]
    [SerializeField] private Sprite buildRouteButtonSprite;
    [Tooltip("Optional image for the REMOVE ROUTE button. None = generated red button with text.")]
    [SerializeField] private Sprite removeRouteButtonSprite;
    [SerializeField] private Vector2 routeButtonIconSize = new Vector2(72f, 72f);
    [Tooltip("Optional centre target/crosshair image. None = generated crosshair.")]
    [SerializeField] private Sprite fullMapCrosshairSprite;
    [SerializeField] private Vector2 fullMapCrosshairIconSize = new Vector2(96f, 96f);
    [Tooltip("Optional HUD direction arrow image. None = generated triangle.")]
    [SerializeField] private Sprite routeHudArrowSprite;
    [SerializeField] private Vector2 routeHudArrowIconSize = new Vector2(34f, 40f);
    [Tooltip("Optional HUD target dot image. None = generated circle.")]
    [SerializeField] private Sprite routeHudDotSprite;
    [SerializeField] private Vector2 routeHudDotIconSize = new Vector2(34f, 34f);
    [Tooltip("Optional HUD target ring/background image. None = generated circle.")]
    [SerializeField] private Sprite routeHudRingSprite;
    [SerializeField] private Vector2 routeHudRingIconSize = new Vector2(48f, 48f);

    [Header("Stylized Minimap (open world)")]
    [Tooltip("Give the open-world minimap a flat darkened 'map' look. OFF = clear live world view.")]
    [SerializeField] private bool stylizedMinimap = true;
    [Tooltip("Chhota minimap bhi full map jaisa hi two-tone (navy land + grey roads) dikhe. ON = full map ke colours small minimap par bhi. OFF = sirf neeche wale darken/sat/tint.")]
    [SerializeField] private bool smallMinimapMatchesFullMap = true;
    [Range(0f, 1f)]
    [SerializeField] private float stylizedDarken = 0.4f;
    [Range(0f, 1f)]
    [SerializeField] private float stylizedSaturation = 0.55f;
    [Range(0.5f, 2f)]
    [SerializeField] private float stylizedContrast = 1.25f;
    [SerializeField] private Color stylizedTint = new Color(0.78f, 0.82f, 1f, 1f);

    [Header("Full Map Darkening")]
    [Tooltip("Full map khulne par grass/world ko bahut dark (lagbhag black) kar deta hai. OFF = purana clear/bright full map.")]
    [SerializeField] private bool darkenFullMapGrass = true;
    [Range(0f, 1f)]
    [Tooltip("Full map kitna dark ho. 0.9 = ~10x darker (color x0.1), 1 = pura black. Chhota minimap par asar nahi.")]
    [SerializeField] private float fullMapGrassDarken = 0.9f;
    [Tooltip("Full map par roads/pavement ko grey (visible) rakho jabki grass dark rahe.")]
    [SerializeField] private bool grayFullMapRoads = true;
    [Range(0f, 1f)]
    [Tooltip("Roads kitne grey/visible ho. 1 = pura grey lift, 0 = off (roads bhi grass ke saath dark).")]
    [SerializeField] private float fullMapRoadGrayStrength = 1f;
    [Tooltip("Roads ka target color full map par (reference map ki tarah light grey/white).")]
    [SerializeField] private Color fullMapRoadGrayColor = new Color(0.76f, 0.77f, 0.82f, 1f);
    [Tooltip("Kitni aggressively low-colour pixels ko 'road' maana jaye. Bada = sirf bilkul grey pixels road; chhota = halke colour wale bhi road. 8 default.")]
    [SerializeField] private float fullMapRoadColorSelect = 8f;
    [Range(0f, 1f)]
    [Tooltip("Flat 'GPS map' look (reference map jaisa): land navy/purple + roads light grey. 0 = textured/dark world, 1 = pura flat two-tone map.")]
    [SerializeField] private float fullMapFlatten = 1f;
    [Tooltip("Flat map me land/background ka color (reference map jaisa dark navy/purple).")]
    [SerializeField] private Color fullMapLandColor = new Color(0.12f, 0.11f, 0.2f, 1f);

    [SerializeField] private Color fullMapBackgroundColor = new Color(0.02f, 0.022f, 0.025f, 0.9f);
    [SerializeField] private Color fullMapBackgroundMapTint = new Color(0.02f, 0.02f, 0.022f, 0.45f);
    [SerializeField] private Color fullMapNoTerrainCameraColor = new Color(0.018f, 0.02f, 0.022f, 1f);
    [SerializeField] private Color fullMapLockedAreaColor = new Color(0.018f, 0.02f, 0.022f, 0.86f);
    [SerializeField] private Color fullMapLockedAreaAccentColor = new Color(1f, 0.28f, 0.12f, 0.72f);
    [SerializeField] private Color fullMapLockedAreaStripeColor = new Color(1f, 0.72f, 0.12f, 0.24f);
    [SerializeField] private Color fullMapFrameColor = new Color(0.008f, 0.01f, 0.012f, 0.96f);
    [SerializeField] private string fullMapLockedAreaText = "LOCKED SECTOR\nCOMING SOON";
    [SerializeField] private Vector2 fullMapSize = new Vector2(900f, 900f);
    [SerializeField] private bool showNamesOnFullMap = true;
    [SerializeField] private float fullMapNameFontSize = 18f;
    [SerializeField] private Color localPlayerFullMapNameColor = Color.green;
    [SerializeField] private Color remotePlayerFullMapNameColor = Color.white;

    [Header("Open World Full Map Style")]
    [SerializeField] private bool useArcadeOpenWorldFullMapStyle = true;
    [Tooltip("Clean full map: show only the map + the REMOVE ROUTE button, hiding all the extra arcade chrome (city name, room, cash, category list, garage button, decorative markers).")]
    [SerializeField] private bool minimalFullMap = true;
    [SerializeField] private string fullMapCityName = "CITY \"ARK CITY\"";
    [SerializeField] private string fullMapBackText = "BACK";
    [SerializeField] private string fullMapPrimaryActionText = "GARAGE";
    [SerializeField] private string fullMapClearRouteText = "REMOVE ROUTE";
    [SerializeField] private string fullMapBuildRouteText = "BUILD ROUTE";
    [Tooltip("Show a centre crosshair on the full map and build the route to whatever the crosshair is over when BUILD ROUTE is pressed (instead of tapping the map directly).")]
    [SerializeField] private bool fullMapUseCrosshairTargeting = true;
    [SerializeField] private Color fullMapCrosshairColor = new Color(1f, 1f, 1f, 0.9f);
    [Tooltip("Overall size multiplier for the centre crosshair/target reticle on the full map. Bigger = larger crosshair.")]
    [SerializeField] private float fullMapCrosshairScale = 2.4f;
    [SerializeField] private Color fullMapRoadTint = new Color(0.56f, 0.57f, 0.66f, 1f);
    [SerializeField] private Color fullMapMapDarkTint = new Color(0.05f, 0.05f, 0.075f, 0.72f);
    [SerializeField] private Color fullMapRouteColor = new Color(0.18f, 1f, 0.92f, 1f);
    [Tooltip("Scale the full-map route line to match the real road width (in metres) instead of a fixed pixel width, so the line covers the whole road at any zoom level.")]
    [SerializeField] private bool fullMapRouteMatchRoadWidth = true;
    [Tooltip("Approximate road width in metres. Used when 'Match Road Width' is on to make the route line as wide as the road.")]
    [SerializeField] private float fullMapRouteWorldWidth = 12f;
    [Tooltip("Clamp for the road-matched line so it never gets absurdly thin/thick on screen (pixels).")]
    [SerializeField] private float fullMapRouteMinPixelWidth = 6f;
    [SerializeField] private float fullMapRouteMaxPixelWidth = 90f;
    [Tooltip("Used only when 'Match Road Width' is off.")]
    [SerializeField] private float fullMapRouteWidth = 8f;
    [SerializeField] private float fullMapRouteShadowWidth = 13f;
    [Tooltip("Shadow/outline width as a multiple of the route line width.")]
    [SerializeField] private float fullMapRouteShadowMultiplier = 1.4f;
    [Tooltip("Draw a round marker dot at the destination (the last point of the route) on the full map.")]
    [SerializeField] private bool showRouteDestinationMarker = true;
    [Tooltip("Diameter (pixels) of the destination marker dot on the full map.")]
    [SerializeField] private float fullMapDestinationMarkerSize = 22f;
    [SerializeField] private Color fullMapDestinationMarkerColor = new Color(0.16f, 0.45f, 1f, 1f);
    [SerializeField] private Color fullMapDestinationMarkerCenterColor = Color.white;
    [Tooltip("Also draw the active full-map route on the small (circular) minimap in real time.")]
    [SerializeField] private bool showRouteOnMinimap = true;
    [SerializeField] private float minimapRouteWidth = 4f;
    [SerializeField] private float minimapRouteShadowWidth = 7f;
    [Tooltip("Diameter (pixels) of the destination marker dot shown on the small minimap.")]
    [SerializeField] private float minimapDestinationMarkerSize = 12f;
    [Tooltip("Trim the travelled part of the route as the player drives, and rebuild it if the player goes off-route.")]
    [SerializeField] private bool dynamicRouteTrimming = true;
    [Tooltip("How far (metres) the player must stray from the route before it is rebuilt from the current position.")]
    [SerializeField] private float routeDeviationRebuildDistance = 30f;
    [Tooltip("Distance (metres) to the destination at which the route is considered reached and cleared.")]
    [SerializeField] private float routeArriveDistance = 12f;
    [Tooltip("Seconds between route-progress updates (trim / rebuild checks).")]
    [SerializeField] private float routeProgressUpdateInterval = 0.2f;

    [Header("World Route (on-road navigation arrows)")]
    [Tooltip("Optional scene-level open-world arrow config. Add OpenWorldRouteArrowsConfig to the scene and assign it here, or let Auto Find locate it.")]
    [SerializeField] private OpenWorldRouteArrowsConfig openWorldRouteArrowsConfig;
    [SerializeField] private bool autoFindOpenWorldRouteArrowsConfig = true;
    [Tooltip("Draw flowing cyan navigation chevrons on the road in the 3D world when a route is active.")]
    [SerializeField] private bool showWorldRouteLine = true;
    [SerializeField] private Color worldRouteColor = new Color(0.18f, 1f, 0.92f, 1f);
    [SerializeField] private float worldRouteWidth = 2.2f;
    [Header("World Route Prefab Arrows")]
    [Tooltip("Optional prefab arrows for open-world routes. If assigned, these replace the line-texture chevrons.")]
    [SerializeField] private GameObject worldRouteArrowPrefab;
    [SerializeField] private Vector3 worldRouteArrowPrefabRotationOffset = Vector3.zero;
    [SerializeField] private int worldRouteArrowCount = 12;
    [Tooltip("Gap between prefab arrows in metres.")]
    [SerializeField] private float worldRouteArrowSpacing = 8f;
    [Tooltip("Snap each arrow down onto the actual road/ground surface with a raycast.")]
    [SerializeField] private bool worldRouteSnapToGround = true;
    [Tooltip("Height above the road surface to avoid z-fighting.")]
    [SerializeField] private float worldRouteHeightOffset = 0.06f;
    [Tooltip("How fast the chevrons flow toward the destination.")]
    [SerializeField] private float worldRouteScrollSpeed = 1.2f;
    [Tooltip("Start the on-road arrows this many metres AHEAD of the car, so the part right in front of the car also disappears as you drive (not just behind it). Ignored when 'Fade Near Car' is on.")]
    [SerializeField] private float worldRouteStartAheadDistance = 12f;
    [Tooltip("Instead of hard-cutting the arrows in front of the car, draw them and fade them out smoothly as the car drives over them.")]
    [SerializeField] private bool worldRouteFadeNearCar = true;
    [Tooltip("Distance (metres) over which the arrows fade from invisible (at the car) to fully visible ahead. The car-side fade-out zone.")]
    [SerializeField] private float worldRouteFadeDistance = 18f;
    [Tooltip("How gently the arrows fade in after the car. Higher = softer/smoother fade.")]
    [Range(0.5f, 3f)]
    [SerializeField] private float worldRouteFadeSoftness = 1.6f;

    [Header("Route HUD Direction Indicator")]
    [Tooltip("Shows a blue on-screen destination indicator with distance text while a route is active.")]
    [SerializeField] private bool showRouteHudDirectionIndicator = true;
    [Tooltip("Optional parent for the HUD indicator. Leave empty to auto-parent it to the minimap canvas.")]
    [SerializeField] private RectTransform routeHudIndicatorParent;
    [Tooltip("Optional camera used to place the indicator around the car on screen. Leave empty to use Camera.main / car-forward fallback.")]
    [SerializeField] private Camera routeHudWorldCamera;
    [SerializeField] private Color routeHudIndicatorColor = new Color(0.2f, 0.95f, 1f, 1f);
    [SerializeField] private Color routeHudIndicatorRingColor = new Color(1f, 1f, 1f, 0.78f);
    [SerializeField] private Color routeHudIndicatorTextColor = Color.white;
    [SerializeField] private float routeHudIndicatorSize = 34f;
    [SerializeField] private float routeHudIndicatorDistanceFromCenter = 185f;
    [SerializeField] private Vector2 routeHudIndicatorCenterOffset = new Vector2(0f, -45f);
    [SerializeField] private float routeHudIndicatorMaxDistanceFromEdge = 90f;
    [SerializeField] private float routeHudIndicatorOffRouteDistance = 35f;
    [Tooltip("If the car is facing away from the next route segment below this dot value, treat it like off-route / wrong-way.")]
    [SerializeField] private float routeHudIndicatorOppositeDirectionDot = 0.15f;
    [Tooltip("Kitna smooth blue point/arrow ghoome jab car mude. Bada = jaldi follow (thoda hard), chhota = zyada smooth/slow. 0 = bilkul instant (purana hard behaviour).")]
    [SerializeField] private float routeHudIndicatorSmoothSpeed = 8f;

    [SerializeField] private float fullMapNavMeshSampleDistance = 20f;
    [SerializeField] private LayerMask fullMapRoadLayerMask = 0;
    [SerializeField] private bool autoDetectRoadLayer = true;
    [SerializeField] private float fullMapRoadSnapHeight = 1200f;
    [SerializeField] private float fullMapRoadSnapDistance = 2500f;
    [SerializeField] private float fullMapRoadWaypointSearchDistance = 260f;
    [SerializeField] private Color fullMapAccentYellow = new Color(1f, 0.92f, 0.06f, 1f);
    [SerializeField] private Color fullMapAccentRed = new Color(1f, 0.18f, 0.36f, 1f);
    [SerializeField] private Color fullMapPanelDark = new Color(0.015f, 0.016f, 0.024f, 0.88f);
    [SerializeField] private Color fullMapButtonRed = new Color(0.64f, 0.06f, 0.11f, 0.88f);

    [Header("Open World Multiplayer Notifications")]
    [SerializeField] private bool showPlayerEnteredNotification = true;
    [SerializeField] private float playerEnteredNotificationSeconds = 3f;
    [SerializeField] private Color playerEnteredNotificationColor = Color.white;
    
    [Header("UI References")]
    [SerializeField] private RawImage minimapDisplay;
    [SerializeField] private RenderTexture minimapRenderTexture;
    [SerializeField] private bool useCircularMask = false; // Make minimap circular instead of square
    
    [Header("Circular Border Settings")]
    [SerializeField] private bool showBorder = true;
    [SerializeField] private Color borderColor = Color.white;
    [SerializeField] private float borderThickness = 5f;
    
    [Header("Waypoint Rendering")]
    [SerializeField] private WaypointCircuit waypointCircuit;
    [SerializeField] private Material waypointLineMaterial;
    [SerializeField] private Color waypointLineColor = Color.cyan;
    [SerializeField] private float waypointLineWidth = 2f;
    [SerializeField] private int waypointLineSegments = 200;

    [Header("Alternate Route Rendering")]
    [Tooltip("Second/alternate WaypointCircuit to show on minimap. Auto-detected from PositioningSystem if left empty.")]
    [SerializeField] private WaypointCircuit alternateWaypointCircuit;
    [SerializeField] private bool showAlternateRoute = true;
    [SerializeField] private Color alternateRouteColor = new Color(1f, 0.6f, 0f, 1f); // Orange
    [SerializeField] private float alternateRouteWidth = 2f;
    [SerializeField] private Color alternateRoadColor = new Color(0.25f, 0.25f, 0.25f, 1f);
    
    [Header("Road Rendering")]
    [SerializeField] private bool showRoad = true;
    [SerializeField] private Color roadColor = new Color(0.3f, 0.3f, 0.3f, 1f); // Dark grey
    [SerializeField] private float roadWidth = 8f; // Wider than waypoint line
    
    [Header("Car Icons")]
    [SerializeField] private Sprite playerIconSprite; // Arrow sprite for player
    [SerializeField] private Sprite aiIconSprite; // Arrow sprite for AI cars
    [SerializeField] private float iconSize = 30f; // Size of icon in pixels
    [SerializeField] private float playerIconRotationOffset = 0f; // Adjust if icon doesn't point forward
    [SerializeField] private float aiIconRotationOffset = 0f; // Adjust if AI icons don't point forward
    [SerializeField] private LayerMask minimapLayer;
    
    [Header("Auto-Detection")]
    [SerializeField] private bool autoDetectCars = true;
    [SerializeField] private float carDetectionDelay = 3f;
    [SerializeField] private bool continuousCameraCheck = true;
    [SerializeField] private bool continuousCarCheck = true;
    
    [Header("Mobile Optimization")]
    [SerializeField] private bool enableOnMobile = true;
    [SerializeField] private int mobileUpdateRate = 15; // 15 FPS for minimap (smoother than 10)
    [SerializeField] private bool mobileDisableContinuousChecks = true;
    
    private Transform playerCar;
    private List<MinimapUIIcon> carIcons = new List<MinimapUIIcon>();
    private List<MinimapUIIcon> fullMapCarIcons = new List<MinimapUIIcon>();
    private LineRenderer waypointLineRenderer;
    private LineRenderer roadLineRenderer;
    private LineRenderer alternateWaypointLineRenderer;
    private LineRenderer alternateRoadLineRenderer;
    private GameObject minimapRoot3D;
    private GameObject fullMapRoot;
    private GameObject fullMapLockedOverlayRoot;
    private GameObject fullMapRouteOverlayRoot;
    private GameObject fullMapMarkerOverlayRoot;
    private GameObject fullMapCrosshair;
    private GameObject fullMapBuildRouteButton;
    private GameObject fullMapRemoveRouteButton;
    private GameObject fullMapCloseButton;
    private RawImage fullMapDisplay;
    private TextMeshProUGUI playerEnteredNotificationText;
    private Coroutine playerEnteredNotificationCoroutine;
    private List<Camera> excludedCameras = new List<Camera>();
    private float lastCameraCheckTime = 0f;
    private float lastCarCheckTime = 0f;
    private bool initialSetupDone = false;
    private float minimapUpdateTimer = 0f; // Mobile update throttling
    private bool fullMapOpen = false;
    private bool ownsMinimapRenderTexture = false;
    private Shader stylizedShader;
    private bool stylizedShaderApplied = false;
    private Bounds fullMapWorldBounds;
    private bool hasFullMapWorldBounds = false;
    private Vector3 fullMapPanOffset = Vector3.zero;
    private float currentFullMapZoom = 0f;
    private bool fullMapCenteredOnPlayer = false;
    // Player position captured when the full map opened, so a non-following map stays put.
    private Vector3 fullMapStaticPlayerCenter = Vector3.zero;
    private bool hasFullMapStaticPlayerCenter = false;
    private float lastPinchDistance = 0f;
    private bool hasFullMapRoute = false;
    private List<Vector3> fullMapRouteWorldPoints = new List<Vector3>();
    private Vector3 fullMapRouteDestination;
    private bool hasFullMapRouteDestination = false;
    private float lastRouteRebuildTime = 0f;
    private float lastRouteProgressTime = 0f;
    private GameObject minimapRouteOverlayRoot;
    private Sprite routeMarkerSprite;
    private readonly List<RectTransform> minimapRouteSegmentPool = new List<RectTransform>();
    private readonly List<Image> minimapRouteSegmentImages = new List<Image>();
    // Destination marker on the small minimap: [0] shadow, [1] ring, [2] centre. Reused each frame.
    private readonly RectTransform[] minimapMarkerDots = new RectTransform[3];
    private readonly Image[] minimapMarkerImages = new Image[3];
    private GameObject worldRouteObj;
    private LineRenderer worldRouteLineRenderer;
    private Material worldRouteMaterial;
    private bool worldRouteDirty = true;
    // Cached so the per-frame fade gradient doesn't allocate (this runs every LateUpdate on mobile).
    private Gradient worldRouteGradient;
    private readonly GradientColorKey[] worldRouteColorKeys = new GradientColorKey[2];
    private readonly GradientAlphaKey[] worldRouteAlphaKeys = new GradientAlphaKey[5];
    private readonly List<Vector3> worldRouteSnapped = new List<Vector3>();
    private readonly List<WorldRoutePrefabArrow> worldRoutePrefabArrows = new List<WorldRoutePrefabArrow>();
    private GameObject worldRoutePrefabRoot;
    private GameObject worldRoutePrefabSource;
    private MaterialPropertyBlock worldRoutePrefabMpb;
    private GameObject routeHudIndicatorRoot;
    private RectTransform routeHudIndicatorRect;
    private RectTransform routeHudArrowRect;
    private Image routeHudDotImage;
    private Image routeHudRingImage;
    private Image routeHudArrowImage;
    private TextMeshProUGUI routeHudDistanceText;
    private Sprite routeHudCircleSprite;
    private Sprite routeHudTriangleSprite;
    // Smoothed direction so the blue point/arrow glides instead of snapping when the car turns.
    private Vector2 routeHudSmoothedDirection = Vector2.up;
    private bool routeHudHasSmoothedDirection = false;

    private struct TrafficRoutePoint
    {
        public TrafficWaypointCircuit circuit;
        public int segmentIndex;
        public int laneIndex;
        public int subSegmentIndex;
        public Vector3 position;
        public float sqrDistance;
    }

    private bool IsOpenWorldMapEnabled
    {
        get
        {
            return openWorldMap ||
                   (autoEnableOpenWorldMap &&
                    (WorldLoading.IsOpenWorldSession ||
                     (waypointCircuit != null && waypointCircuit.IsOpenWorld)));
        }
    }
    
    private void Start()
    {
        
#if UNITY_ANDROID || UNITY_IOS
        // Mobile optimization
        if (!enableOnMobile)
        {
            gameObject.SetActive(false);
            return;
        }

        if (mobileDisableContinuousChecks)
        {
            continuousCameraCheck = false;
            continuousCarCheck = false;
        }
#endif

        // Multiplayer (especially Open World drop-in) needs continuous car
        // detection so late-joining players' icons appear on the minimap.
        if (WorldLoading.IsMultiplayer || WorldLoading.IsOpenWorldSession)
        {
            continuousCarCheck = true;
        }
        
        // Check if PreRaceCinematic exists and will play
        PreRaceCinematic cinematic = FindObjectOfType<PreRaceCinematic>();
        bool willPlayCinematic = false;
        
        if (cinematic != null && !WorldLoading.IsMultiplayer)
        {
            // Check if cinematic is set to auto-play (via reflection to access private field)
            var autoPlayField = typeof(PreRaceCinematic).GetField("autoPlay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (autoPlayField != null)
            {
                willPlayCinematic = (bool)autoPlayField.GetValue(cinematic);
            }
        }
        
        if (willPlayCinematic)
        {
            Debug.Log("[MinimapSystem] ⏸ Pre-race cinematic will play - DELAYING minimap initialization until after cinematic");
            // Don't initialize yet - will be initialized after cinematic ends
            return;
        }
        else if (WorldLoading.IsMultiplayer)
        {
            Debug.Log("[MinimapSystem] 🌐 Multiplayer mode - Delaying minimap initialization to allow car spawning");
            // In multiplayer, cars spawn via PhotonNetwork.Instantiate which happens after Start()
            // Delay initialization to give time for car instantiation
            StartCoroutine(DelayedMultiplayerInitialization());
            return;
        }
        else
        {
            Debug.Log("[MinimapSystem] ▶ No cinematic or multiplayer mode - Initializing minimap immediately");
            InitializeMinimapSystem();
        }
    }
    
    /// <summary>
    /// Initialize the minimap system (called at start or after cinematic)
    /// </summary>
    private void InitializeMinimapSystem()
    {
        
        SetupMinimapCamera();
        ApplySceneOpenWorldRouteArrowsConfig();
        SetupWaypointRenderer();
        
        // Remove black backgrounds from parent UI elements
        RemoveParentBackgrounds();
        
        // Make minimap circular
        if (useCircularMask || (IsOpenWorldMapEnabled && forceCircularMinimapInOpenWorld))
        {
            ApplyCircularMask();
            
            // Add border around circular minimap
            if (showBorder)
            {
                CreateCircularBorder();
            }
        }

        SetupFullMapClick();
        
        if (autoDetectCars)
        {
            StartCoroutine(DetectAndSetupCars());
        }
        
        StartCoroutine(ExcludeMinimapFromAllCameras());
        
        if (minimapDisplay != null && minimapRenderTexture != null)
        {
            Debug.Log("[MinimapSystem] ✓ Minimap display and render texture are assigned");
        }
        else
        {
            Debug.LogError("[MinimapSystem] ✗ Minimap display or render texture is NULL!");
        }
        
        initialSetupDone = true;
    }

    private struct WorldRoutePrefabArrow
    {
        public Transform transform;
        public SpriteRenderer sprite;
        public SpriteRenderer[] sprites;
        public Renderer[] renderers;
    }

    private void ApplySceneOpenWorldRouteArrowsConfig()
    {
        if (openWorldRouteArrowsConfig == null && autoFindOpenWorldRouteArrowsConfig)
        {
            openWorldRouteArrowsConfig = FindObjectOfType<OpenWorldRouteArrowsConfig>();
        }

        if (openWorldRouteArrowsConfig != null)
        {
            ApplyOpenWorldRouteArrowsConfig(openWorldRouteArrowsConfig);
        }
    }

    public void ApplyOpenWorldRouteArrowsConfig(OpenWorldRouteArrowsConfig config)
    {
        if (config == null)
        {
            return;
        }

        openWorldRouteArrowsConfig = config;
        showWorldRouteLine = config.ShowArrows;
        worldRouteColor = config.ArrowColor;
        worldRouteWidth = config.ArrowWidth;
        worldRouteArrowPrefab = config.ArrowPrefab;
        worldRouteArrowPrefabRotationOffset = config.PrefabRotationOffset;
        worldRouteArrowCount = config.ArrowCount;
        worldRouteArrowSpacing = config.Spacing;
        worldRouteSnapToGround = config.SnapToGround;
        worldRouteHeightOffset = config.HeightOffset;
        worldRouteScrollSpeed = config.ScrollSpeed;
        worldRouteStartAheadDistance = config.StartAheadDistance;
        worldRouteFadeNearCar = config.FadeNearCar;
        worldRouteFadeDistance = config.FadeDistance;
        worldRouteFadeSoftness = config.FadeSoftness;
        routeHudIndicatorOppositeDirectionDot = config.OppositeDirectionDot;
        worldRouteDirty = true;

        if (worldRouteArrowPrefab == null)
        {
            HideWorldRoutePrefabArrows();
        }
        else if (worldRoutePrefabSource != worldRouteArrowPrefab)
        {
            RebuildWorldRoutePrefabArrowPool();
        }

        if (worldRouteLineRenderer != null)
        {
            worldRouteLineRenderer.startWidth = worldRouteWidth;
            worldRouteLineRenderer.endWidth = worldRouteWidth;
            worldRouteLineRenderer.startColor = worldRouteColor;
            worldRouteLineRenderer.endColor = worldRouteColor;
            if (!showWorldRouteLine)
            {
                worldRouteLineRenderer.enabled = false;
            }
        }
    }
    
    public override void OnEnable()
    {
        base.OnEnable();

        // Hide terrain trees/foliage from the small minimap camera only (built-in pipeline).
        Camera.onPreCull += HandleMinimapCameraPreCull;
        Camera.onPostRender += HandleMinimapCameraPostRender;

        // Called when this script/GameObject is re-enabled
        if (initialSetupDone)
        {
            StartCoroutine(ReinitializeAfterEnable());
        }
    }

    public override void OnDisable()
    {
        base.OnDisable();
        Camera.onPreCull -= HandleMinimapCameraPreCull;
        Camera.onPostRender -= HandleMinimapCameraPostRender;
        // Safety: if we were mid-hide, restore the terrains' tree/foliage state.
        RestoreMinimapTerrainTrees();
        SetTerrainFoliageVisibleForFullMap(true);
        SetMapClutterRenderersVisibleForFullMap(true);
    }

    /// <summary>
    /// Just before the minimap camera culls, hide every active terrain's trees & foliage so the
    /// streaming trees don't pop in/out around the player on the minimap. Only affects the minimap
    /// camera (the small live map); the main view keeps its trees. Skipped while the full map is
    /// open (that path manages foliage itself).
    /// </summary>
    private void HandleMinimapCameraPreCull(Camera cam)
    {
        if (cam == null || cam != minimapCamera || !hideTreesOnMinimap || fullMapOpen)
        {
            return;
        }

        // Self-heal: if a previous frame's post-render restore was missed, restore now before
        // re-capturing, so we never capture the already-hidden state and leave trees off for good.
        if (minimapTreesHidden)
        {
            RestoreMinimapTerrainTrees();
        }

        // Refresh the active-terrain list occasionally (chunks stream in/out as the player drives).
        if (minimapTreeTerrains.Count == 0 || Time.unscaledTime - lastMinimapTerrainScan > 0.5f)
        {
            lastMinimapTerrainScan = Time.unscaledTime;
            minimapTreeTerrains.Clear();
            Terrain[] active = Terrain.activeTerrains;
            for (int i = 0; i < active.Length; i++)
            {
                if (active[i] != null)
                {
                    minimapTreeTerrains.Add(active[i]);
                }
            }
        }

        minimapTreeStates.Clear();
        for (int i = 0; i < minimapTreeTerrains.Count; i++)
        {
            Terrain t = minimapTreeTerrains[i];
            if (t == null)
            {
                minimapTreeStates.Add(true);
                continue;
            }
            minimapTreeStates.Add(t.drawTreesAndFoliage);
            t.drawTreesAndFoliage = false;
        }
        minimapTreesHidden = true;
    }

    private void HandleMinimapCameraPostRender(Camera cam)
    {
        if (cam == null || cam != minimapCamera)
        {
            return;
        }
        RestoreMinimapTerrainTrees();
    }

    private void RestoreMinimapTerrainTrees()
    {
        if (!minimapTreesHidden)
        {
            return;
        }
        for (int i = 0; i < minimapTreeTerrains.Count && i < minimapTreeStates.Count; i++)
        {
            Terrain t = minimapTreeTerrains[i];
            if (t != null)
            {
                t.drawTreesAndFoliage = minimapTreeStates[i];
            }
        }
        minimapTreesHidden = false;
    }

    private void OnValidate()
    {
        fullMapPlayerIconSize = Mathf.Max(8f, fullMapPlayerIconSize);
        fullMapAiIconSize = Mathf.Max(8f, fullMapAiIconSize);
        fullMapTargetPointIconSize = Mathf.Max(8f, fullMapTargetPointIconSize);
        minimapTargetPointIconSize = Mathf.Max(8f, minimapTargetPointIconSize);
        routeButtonIconSize = new Vector2(Mathf.Max(16f, routeButtonIconSize.x), Mathf.Max(16f, routeButtonIconSize.y));
        fullMapCrosshairIconSize = new Vector2(Mathf.Max(16f, fullMapCrosshairIconSize.x), Mathf.Max(16f, fullMapCrosshairIconSize.y));
        routeHudArrowIconSize = new Vector2(Mathf.Max(8f, routeHudArrowIconSize.x), Mathf.Max(8f, routeHudArrowIconSize.y));
        routeHudDotIconSize = new Vector2(Mathf.Max(8f, routeHudDotIconSize.x), Mathf.Max(8f, routeHudDotIconSize.y));
        routeHudRingIconSize = new Vector2(Mathf.Max(8f, routeHudRingIconSize.x), Mathf.Max(8f, routeHudRingIconSize.y));

        if (Application.isPlaying)
        {
            ApplyRuntimeIconOverrideSettings();
        }
    }
    
    private System.Collections.IEnumerator ReinitializeAfterEnable()
    {
        yield return new WaitForSeconds(0.1f);
        ReinitializeMinimapDisplay();
    }
    
    private System.Collections.IEnumerator ExcludeMinimapFromAllCameras()
    {
        ExcludeMinimapFromCameras();
        yield return new WaitForSeconds(0.5f);
        ExcludeMinimapFromCameras();
        yield return new WaitForSeconds(1.5f);
        ExcludeMinimapFromCameras();
    }
    
    private void ExcludeMinimapFromCameras()
    {
        Camera[] allCameras = FindObjectsOfType<Camera>(true);
        int excludedCount = 0;
        
        foreach (Camera cam in allCameras)
        {
            if (cam != minimapCamera && cam != null)
            {
                if ((cam.cullingMask & minimapLayer) != 0)
                {
                    if (!excludedCameras.Contains(cam))
                    {
                        cam.cullingMask &= ~minimapLayer;
                        excludedCameras.Add(cam);
                        excludedCount++;
                        Debug.Log($"MinimapSystem: Excluded minimap layer from {cam.name}");
                    }
                }
            }
        }
        
        if (excludedCount > 0)
        {
            Debug.Log($"MinimapSystem: Total {excludedCount} NEW cameras excluded from minimap layer");
        }
    }
    
    private void SetupMinimapCamera()
    {
        ResolveWaypointCircuit();
        bool useOpenWorldMap = IsOpenWorldMapEnabled;
        if (minimapCamera == null)
        {
            GameObject camObj = new GameObject("MinimapCamera");
            minimapCamera = camObj.AddComponent<Camera>();
            
            // CRITICAL: Set camera GameObject to minimap layer so main cameras don't render it
            int minimapLayerIndex = LayerFromMask(minimapLayer);
            camObj.layer = minimapLayerIndex;
            Debug.Log($"[MinimapSystem] Set minimap camera to layer {minimapLayerIndex} to prevent interference");
        }
        
        minimapCamera.orthographic = true;
        minimapCamera.orthographicSize = useOpenWorldMap ? openWorldCameraZoom : cameraZoom;
        minimapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        minimapCamera.cullingMask = useOpenWorldMap ? GetOpenWorldMapCullingMask() : minimapLayer.value;
        
        // Mobile-compatible: Skybox with solid color cleared to transparent
        minimapCamera.clearFlags = CameraClearFlags.SolidColor;
        minimapCamera.backgroundColor = useOpenWorldMap ? openWorldMapBackgroundColor : new Color(0, 0, 0, 0f);
        minimapCamera.depth = 10; // Render AFTER main camera to avoid lighting interference
        minimapCamera.allowHDR = false;
        minimapCamera.allowMSAA = false;
        minimapCamera.useOcclusionCulling = false;
        minimapCamera.farClipPlane = useOpenWorldMap ? Mathf.Max(1000f, openWorldCameraHeight + openWorldCameraZoom * 3f) : 1000f;
        
        int targetTextureSize = useOpenWorldMap ? openWorldRenderTextureSize : GetDefaultRenderTextureSize();
        EnsureMinimapRenderTexture(targetTextureSize);

        if (minimapRenderTexture == null)
        {
            Debug.LogError("MinimapSystem: RenderTexture could not be created.");
            return;
        }
        
        minimapCamera.targetTexture = minimapRenderTexture;
        
        if (minimapDisplay != null)
        {
            minimapDisplay.texture = minimapRenderTexture;
            minimapDisplay.color = Color.white;
            
            // Remove any material - use default UI rendering (mobile compatible)
            minimapDisplay.material = null;

            Debug.Log($"✓ Mobile-compatible minimap camera setup complete");
        }

        ApplyStylizedShader();
    }

    private int GetOpenWorldMapCullingMask()
    {
        int mask = openWorldMapLayers.value;
        int excluded = openWorldMapExcludedLayers.value;

        if (autoExcludeFoliageAndObstacleLayers)
        {
            excluded |= GetLayerMaskByNames(
                "Tree",
                "Trees",
                "Foliage",
                "Vegetation",
                "Grass",
                "Bush",
                "Bushes",
                "Obstacle",
                "Obstacles",
                "Prop",
                "Props");
        }

        mask &= ~excluded;
        mask |= minimapLayer.value;
        return mask;
    }

    private int GetLayerMaskByNames(params string[] layerNames)
    {
        int mask = 0;
        for (int i = 0; i < layerNames.Length; i++)
        {
            int layer = LayerMask.NameToLayer(layerNames[i]);
            if (layer >= 0)
            {
                mask |= 1 << layer;
            }
        }

        return mask;
    }

    /// <summary>
    /// Applies (or removes) the flat "map" replacement shader on the open-world minimap camera.
    /// Layer-independent and physics-safe: it only changes how the minimap camera renders,
    /// nothing in the world is modified.
    /// </summary>
    private void ApplyStylizedShader()
    {
        if (minimapCamera == null)
        {
            return;
        }

        bool useStylized = stylizedMinimap && IsOpenWorldMapEnabled;

        if (useStylized)
        {
            if (stylizedShader == null)
            {
                stylizedShader = Shader.Find("Hidden/MinimapStylized");
            }

            if (stylizedShader != null)
            {
                if (smallMinimapMatchesFullMap)
                {
                    // Make the small minimap look exactly like the full map: same dark navy land +
                    // light-grey roads two-tone, using the same Full Map colour settings.
                    Shader.SetGlobalFloat("_MmDarken", Mathf.Clamp01(fullMapGrassDarken));
                    Shader.SetGlobalFloat("_MmSat", stylizedSaturation);
                    Shader.SetGlobalFloat("_MmContrast", stylizedContrast);
                    Shader.SetGlobalColor("_MmTint", stylizedTint);
                    Shader.SetGlobalFloat("_MmRoadGray", grayFullMapRoads ? Mathf.Clamp01(fullMapRoadGrayStrength) : 0f);
                    Shader.SetGlobalColor("_MmRoadGrayColor", fullMapRoadGrayColor);
                    Shader.SetGlobalFloat("_MmRoadSelect", Mathf.Max(0f, fullMapRoadColorSelect));
                    Shader.SetGlobalColor("_MmLandColor", fullMapLandColor);
                    Shader.SetGlobalFloat("_MmMapFlatten", Mathf.Clamp01(fullMapFlatten));
                }
                else
                {
                    // Plain darkened/desaturated look; road-grey + flat two-tone are full-map-only.
                    Shader.SetGlobalFloat("_MmDarken", stylizedDarken);
                    Shader.SetGlobalFloat("_MmSat", stylizedSaturation);
                    Shader.SetGlobalFloat("_MmContrast", stylizedContrast);
                    Shader.SetGlobalColor("_MmTint", stylizedTint);
                    Shader.SetGlobalFloat("_MmRoadGray", 0f);
                    Shader.SetGlobalFloat("_MmMapFlatten", 0f);
                }
                minimapCamera.SetReplacementShader(stylizedShader, "");
                stylizedShaderApplied = true;
            }
            else
            {
                Debug.LogWarning("[MinimapSystem] Stylized shader 'Hidden/MinimapStylized' not found.");
            }
        }
        else if (stylizedShaderApplied)
        {
            minimapCamera.ResetReplacementShader();
            stylizedShaderApplied = false;
        }
    }

    private int GetDefaultRenderTextureSize()
    {
#if UNITY_ANDROID || UNITY_IOS
        return 256;
#else
        return 512;
#endif
    }

    private void EnsureMinimapRenderTexture(int requiredSize)
    {
        requiredSize = Mathf.Max(256, requiredSize);
        if (minimapRenderTexture != null &&
            minimapRenderTexture.width >= requiredSize &&
            minimapRenderTexture.height >= requiredSize)
        {
            return;
        }

        if (ownsMinimapRenderTexture && minimapRenderTexture != null)
        {
            minimapRenderTexture.Release();
        }

        minimapRenderTexture = new RenderTexture(requiredSize, requiredSize, 0, RenderTextureFormat.ARGB32);
        minimapRenderTexture.name = IsOpenWorldMapEnabled ? "OpenWorldMinimapRT" : "MinimapRT";
        minimapRenderTexture.antiAliasing = IsOpenWorldMapEnabled ? 2 : 1;
        minimapRenderTexture.filterMode = FilterMode.Bilinear;
        minimapRenderTexture.useMipMap = false;
        minimapRenderTexture.autoGenerateMips = false;
        minimapRenderTexture.Create();
        ownsMinimapRenderTexture = true;

        if (minimapDisplay != null)
        {
            minimapDisplay.texture = minimapRenderTexture;
        }
        if (fullMapDisplay != null)
        {
            fullMapDisplay.texture = minimapRenderTexture;
        }
    }

    private void ResolveWaypointCircuit()
    {
        if (waypointCircuit != null)
        {
            return;
        }

        // Prefer the PositioningSystem's route so we always get the correct main circuit
        if (PositioningSystem.Instance != null && PositioningSystem.PositioningAndAiPath != null)
        {
            waypointCircuit = PositioningSystem.PositioningAndAiPath;
        }
        else
        {
            waypointCircuit = FindObjectOfType<WaypointCircuit>();
        }
    }

    /// <summary>
    /// Removes black backgrounds from parent UI elements (MinimapPanel, MinimapMask, etc.)
    /// </summary>
    private void RemoveParentBackgrounds()
    {
        if (minimapDisplay == null) return;
        
        int removedCount = 0;
        Transform current = minimapDisplay.transform;
        
        // Check this object and all parents up to Canvas
        while (current != null)
        {
            // Skip the RawImage itself (MinimapDisplay)
            if (current != minimapDisplay.transform)
            {
                UnityEngine.UI.Mask mask = current.GetComponent<UnityEngine.UI.Mask>();
                Image img = current.GetComponent<Image>();
                
                if (mask != null && img != null)
                {
                    // For Mask objects: Keep alpha=1 for masking, but hide graphic
                    mask.showMaskGraphic = false;
                    
                    // Also make the sprite white (not black) so it doesn't show
                    img.color = Color.white;
                    
                    Debug.Log($"✓ Fixed Mask on: {current.name} (showMaskGraphic=false)");
                    removedCount++;
                }
                else if (img != null)
                {
                    // For non-Mask Images: Make fully transparent
                    img.sprite = null;
                    Color col = img.color;
                    col.a = 0f;
                    img.color = col;
                    removedCount++;
                    Debug.Log($"✓ Removed background from: {current.name}");
                }
            }
            
            // Stop at Canvas
            if (current.GetComponent<Canvas>() != null)
                break;
                
            current = current.parent;
        }
        
        if (removedCount > 0)
        {
            Debug.Log($"✓ MinimapSystem: Fixed {removedCount} backgrounds");
        }
    }
    
    private void SetupWaypointRenderer()
    {
        ResolveWaypointCircuit();
        
        if (waypointCircuit == null)
        {
            Debug.LogError("MinimapSystem: No WaypointCircuit found in scene! Waypoints will not be displayed.");
            return;
        }
        
        Debug.Log($"MinimapSystem: WaypointCircuit found - {waypointCircuit.name} with {waypointCircuit.Waypoints.Count} waypoints");

        if (IsOpenWorldMapEnabled)
        {
            if (minimapRoot3D != null)
            {
                minimapRoot3D.SetActive(false);
            }

            Debug.Log("MinimapSystem: Open World Map enabled - using top-view camera map, waypoint lines disabled.");
            return;
        }

        // Auto-detect alternate circuit
        if (alternateWaypointCircuit == null)
        {
            // 1) Try PositioningSystem first
            if (PositioningSystem.Instance != null)
                alternateWaypointCircuit = PositioningSystem.AlternatePositioningRoute;

            // 2) Fallback: scan every WaypointCircuit in the scene and pick any that isn't the main one
            if (alternateWaypointCircuit == null)
            {
                WaypointCircuit[] allCircuits = FindObjectsOfType<WaypointCircuit>();
                foreach (var c in allCircuits)
                {
                    if (c != waypointCircuit)
                    {
                        alternateWaypointCircuit = c;
                        break;
                    }
                }
            }

            if (alternateWaypointCircuit != null)
                Debug.Log($"MinimapSystem: Alternate circuit found - {alternateWaypointCircuit.name} with {alternateWaypointCircuit.Waypoints.Count} waypoints");
            else
                Debug.LogWarning("MinimapSystem: Could not find any alternate WaypointCircuit in scene.");
        }
        
        minimapRoot3D = new GameObject("MinimapRoot3D");
        minimapRoot3D.layer = LayerFromMask(minimapLayer);
        
        // Create ROAD line first (rendered below waypoint line)
        if (showRoad)
        {
            GameObject roadObj = new GameObject("RoadLine");
            roadObj.transform.SetParent(minimapRoot3D.transform);
            roadObj.layer = LayerFromMask(minimapLayer);
            
            roadLineRenderer = roadObj.AddComponent<LineRenderer>();
            
            Material roadMaterial = new Material(Shader.Find("Unlit/Color"));
            roadMaterial.color = roadColor;
            
            roadLineRenderer.material = roadMaterial;
            roadLineRenderer.startColor = roadColor;
            roadLineRenderer.endColor = roadColor;
            roadLineRenderer.startWidth = roadWidth;
            roadLineRenderer.endWidth = roadWidth;
            roadLineRenderer.positionCount = waypointLineSegments;
            roadLineRenderer.loop = true;
            roadLineRenderer.useWorldSpace = true;
            roadLineRenderer.sortingOrder = -1; // Behind waypoint line
            
            Debug.Log($"✓ Road line created - Width: {roadWidth}, Color: {roadColor}");
        }
        
        // Create WAYPOINT line on top
        GameObject lineObj = new GameObject("WaypointLine");
        lineObj.transform.SetParent(minimapRoot3D.transform);
        lineObj.layer = LayerFromMask(minimapLayer);
        
        waypointLineRenderer = lineObj.AddComponent<LineRenderer>();
        
        if (waypointLineMaterial == null)
        {
            waypointLineMaterial = new Material(Shader.Find("Unlit/Color"));
            waypointLineMaterial.color = waypointLineColor;
        }
        
        waypointLineRenderer.material = waypointLineMaterial;
        waypointLineRenderer.startColor = waypointLineColor;
        waypointLineRenderer.endColor = waypointLineColor;
        waypointLineRenderer.startWidth = waypointLineWidth;
        waypointLineRenderer.endWidth = waypointLineWidth;
        waypointLineRenderer.positionCount = waypointLineSegments;
        waypointLineRenderer.loop = true;
        waypointLineRenderer.useWorldSpace = true;
        waypointLineRenderer.sortingOrder = 0; // On top of road
        waypointLineRenderer.material.SetColor("_Color", waypointLineColor);
        
        DrawWaypointPath();

        // Setup alternate route renderers
        if (showAlternateRoute && alternateWaypointCircuit != null && alternateWaypointCircuit.Waypoints.Count >= 2)
        {
            // Alternate road (behind)
            if (showRoad)
            {
                GameObject altRoadObj = new GameObject("AlternateRoadLine");
                altRoadObj.transform.SetParent(minimapRoot3D.transform);
                altRoadObj.layer = LayerFromMask(minimapLayer);

                alternateRoadLineRenderer = altRoadObj.AddComponent<LineRenderer>();

                Material altRoadMat = new Material(Shader.Find("Unlit/Color"));
                altRoadMat.color = alternateRoadColor;

                alternateRoadLineRenderer.material = altRoadMat;
                alternateRoadLineRenderer.startColor = alternateRoadColor;
                alternateRoadLineRenderer.endColor = alternateRoadColor;
                alternateRoadLineRenderer.startWidth = roadWidth;
                alternateRoadLineRenderer.endWidth = roadWidth;
                alternateRoadLineRenderer.positionCount = waypointLineSegments;
                alternateRoadLineRenderer.loop = true;
                alternateRoadLineRenderer.useWorldSpace = true;
                alternateRoadLineRenderer.sortingOrder = -1;
            }

            // Alternate waypoint line (on top)
            GameObject altLineObj = new GameObject("AlternateWaypointLine");
            altLineObj.transform.SetParent(minimapRoot3D.transform);
            altLineObj.layer = LayerFromMask(minimapLayer);

            alternateWaypointLineRenderer = altLineObj.AddComponent<LineRenderer>();

            Material altWpMat = new Material(Shader.Find("Unlit/Color"));
            altWpMat.color = alternateRouteColor;

            alternateWaypointLineRenderer.material = altWpMat;
            alternateWaypointLineRenderer.startColor = alternateRouteColor;
            alternateWaypointLineRenderer.endColor = alternateRouteColor;
            alternateWaypointLineRenderer.startWidth = alternateRouteWidth;
            alternateWaypointLineRenderer.endWidth = alternateRouteWidth;
            alternateWaypointLineRenderer.positionCount = waypointLineSegments;
            alternateWaypointLineRenderer.loop = true;
            alternateWaypointLineRenderer.useWorldSpace = true;
            alternateWaypointLineRenderer.sortingOrder = 0;

            DrawAlternateRoutePath();
            Debug.Log($"✓ Alternate route renderers created for {alternateWaypointCircuit.name}");
        }
        else if (showAlternateRoute && alternateWaypointCircuit == null)
        {
            Debug.Log("MinimapSystem: No alternate circuit assigned/detected - only main route shown");
        }
    }
    
    private void DrawWaypointPath()
    {
        if (waypointCircuit == null || waypointLineRenderer == null) return;

        if (waypointCircuit.IsOpenWorld)
        {
            waypointLineRenderer.enabled = false;
            if (roadLineRenderer != null)
            {
                roadLineRenderer.enabled = false;
            }
            return;
        }
        
        List<Transform> waypoints = waypointCircuit.Waypoints;
        if (waypoints.Count < 2) return;
        
        for (int i = 0; i < waypointLineSegments; i++)
        {
            float t = (float)i / waypointLineSegments;
            WaypointCircuit.RoutePoint routePoint = waypointCircuit.GetRoutePoint(t * waypointCircuit.Length);
            Vector3 pos = routePoint.position;
            // Use actual Y position from waypoints instead of hardcoding
            pos.y = routePoint.position.y + 0.5f; // Slightly above track
            
            // Set position for waypoint line
            waypointLineRenderer.SetPosition(i, pos);
            
            // Set position for road line (if enabled)
            if (showRoad && roadLineRenderer != null)
            {
                Vector3 roadPos = pos;
                roadPos.y = routePoint.position.y + 0.3f; // Slightly below waypoint line
                roadLineRenderer.SetPosition(i, roadPos);
            }
        }
        
        Debug.Log($"✓ Waypoint path drawn with {waypointLineSegments} segments");
    }

    private void DrawAlternateRoutePath()
    {
        if (alternateWaypointCircuit == null || alternateWaypointLineRenderer == null) return;

        if (alternateWaypointCircuit.IsOpenWorld)
        {
            alternateWaypointLineRenderer.enabled = false;
            if (alternateRoadLineRenderer != null)
            {
                alternateRoadLineRenderer.enabled = false;
            }
            return;
        }

        List<Transform> waypoints = alternateWaypointCircuit.Waypoints;
        if (waypoints.Count < 2) return;

        for (int i = 0; i < waypointLineSegments; i++)
        {
            float t = (float)i / waypointLineSegments;
            WaypointCircuit.RoutePoint routePoint = alternateWaypointCircuit.GetRoutePoint(t * alternateWaypointCircuit.Length);
            Vector3 pos = routePoint.position;
            // Use actual Y position from waypoints instead of hardcoding
            pos.y = routePoint.position.y + 0.5f; // Slightly above track

            alternateWaypointLineRenderer.SetPosition(i, pos);

            if (showRoad && alternateRoadLineRenderer != null)
            {
                Vector3 roadPos = pos;
                roadPos.y = routePoint.position.y + 0.3f; // Slightly below waypoint line
                alternateRoadLineRenderer.SetPosition(i, roadPos);
            }
        }

        Debug.Log($"✓ Alternate route path drawn with {waypointLineSegments} segments");
    }

    private void SetupFullMapClick()
    {
        if (!enableFullMapOnClick || minimapDisplay == null)
        {
            return;
        }

        if (fullMapOnlyInOpenWorld && !IsOpenWorldMapEnabled)
        {
            return;
        }

        minimapDisplay.raycastTarget = true;
        MinimapClickHandler clickHandler = minimapDisplay.GetComponent<MinimapClickHandler>();
        if (clickHandler == null)
        {
            clickHandler = minimapDisplay.gameObject.AddComponent<MinimapClickHandler>();
        }
        clickHandler.Setup(this);
    }

    public void ToggleFullMap()
    {
        SetFullMapOpen(!fullMapOpen);
    }

    public void SetFullMapOpen(bool open)
    {
        if (!enableFullMapOnClick || minimapDisplay == null || minimapRenderTexture == null)
        {
            return;
        }

        if (fullMapOnlyInOpenWorld && !IsOpenWorldMapEnabled)
        {
            return;
        }

        if (open)
        {
            // Show the WHOLE terrain on the map (un-stream all chunks) BEFORE computing bounds,
            // and drop the dark stylized shader so the full map looks clear/bright.
            SetFullTerrainForMap(true);
            SuspendStylizedShaderForFullMap(true);
            EnsureFullMapOverlay();
            PrepareFullMapView();
        }

        fullMapOpen = open;
        if (fullMapRoot != null)
        {
            fullMapRoot.SetActive(fullMapOpen);
            if (fullMapOpen)
            {
                BringFullMapToFront();
            }
        }

        if (minimapCamera != null)
        {
            minimapCamera.cullingMask = IsOpenWorldMapEnabled ? GetOpenWorldMapCullingMask() : minimapLayer.value;
            minimapCamera.orthographicSize = fullMapOpen ? currentFullMapZoom : (IsOpenWorldMapEnabled ? openWorldCameraZoom : cameraZoom);
            minimapCamera.backgroundColor = fullMapOpen
                ? fullMapNoTerrainCameraColor
                : (IsOpenWorldMapEnabled ? openWorldMapBackgroundColor : new Color(0, 0, 0, 0f));
            minimapCamera.farClipPlane = IsOpenWorldMapEnabled
                ? Mathf.Max(1000f, openWorldCameraHeight + minimapCamera.orthographicSize * 3f)
                : 1000f;
            if (fullMapOpen)
            {
                minimapCamera.transform.position = GetFullMapCameraPosition();
                minimapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                UpdateFullMapLockedAreaOverlay();
                RefreshFullMapRouteOverlay();
                UpdateFullMapRouteButtons();
            }
        }

        if (!open)
        {
            // Restore normal terrain streaming + the small-minimap stylization.
            SuspendStylizedShaderForFullMap(false);
            SetFullTerrainForMap(false);
        }

        SetFullMapIconsActive(fullMapOpen);
    }

    private void BringFullMapToFront()
    {
        if (fullMapRoot == null)
        {
            return;
        }

        fullMapRoot.transform.SetAsLastSibling();

        Canvas overlayCanvas = fullMapRoot.GetComponent<Canvas>();
        if (overlayCanvas != null)
        {
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = fullMapSortingOrder;
        }
    }

    private TerrainChunkStreamer terrainStreamer;
    private bool terrainStreamerToggled = false;
    private bool shaderSuspendedForFullMap = false;
    private readonly List<Terrain> fullMapFoliageTerrains = new List<Terrain>();
    private readonly List<bool> fullMapFoliageStates = new List<bool>();
    private readonly List<Renderer> fullMapClutterRenderers = new List<Renderer>();
    private readonly List<bool> fullMapClutterRendererStates = new List<bool>();
    // Per-render terrain tree/foliage hiding for the small (live) minimap camera only.
    private readonly List<Terrain> minimapTreeTerrains = new List<Terrain>();
    private readonly List<bool> minimapTreeStates = new List<bool>();
    private float lastMinimapTerrainScan = -999f;
    private bool minimapTreesHidden = false;

    /// <summary>
    /// When the full map opens we want to see ALL terrain, but TerrainChunkStreamer keeps only
    /// nearby chunks active. So temporarily pause the streamer and activate every chunk; on close
    /// resume streaming (which re-disables far chunks on its next tick).
    /// </summary>
    private void SetFullTerrainForMap(bool showAll)
    {
        if (terrainStreamer == null)
        {
            terrainStreamer = FindObjectOfType<TerrainChunkStreamer>(true);
        }

        if (showAll)
        {
            if (terrainStreamer != null && terrainStreamer.enabled)
            {
                terrainStreamer.enabled = false;
                terrainStreamerToggled = true;
            }

            Terrain[] terrains = FindObjectsOfType<Terrain>(true);
            foreach (Terrain t in terrains)
            {
                if (t != null && !t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(true);
                }
            }

            SetTerrainFoliageVisibleForFullMap(false);
            SetMapClutterRenderersVisibleForFullMap(false);
        }
        else if (terrainStreamerToggled && terrainStreamer != null)
        {
            SetTerrainFoliageVisibleForFullMap(true);
            SetMapClutterRenderersVisibleForFullMap(true);

            // Reset the streamer's cached chunk index so it re-streams from scratch next tick.
            var field = typeof(TerrainChunkStreamer).GetField("CurrentTerrainIndex",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
            {
                field.SetValue(terrainStreamer, -1);
            }
            terrainStreamer.enabled = true;
            terrainStreamerToggled = false;
        }
        else if (!showAll)
        {
            SetTerrainFoliageVisibleForFullMap(true);
            SetMapClutterRenderersVisibleForFullMap(true);
        }
    }

    private void SetTerrainFoliageVisibleForFullMap(bool visible)
    {
        if (!visible)
        {
            if (fullMapFoliageTerrains.Count > 0)
            {
                return;
            }

            fullMapFoliageTerrains.Clear();
            fullMapFoliageStates.Clear();

            Terrain[] terrains = FindObjectsOfType<Terrain>(true);
            foreach (Terrain terrain in terrains)
            {
                if (terrain == null)
                {
                    continue;
                }

                fullMapFoliageTerrains.Add(terrain);
                fullMapFoliageStates.Add(terrain.drawTreesAndFoliage);
                terrain.drawTreesAndFoliage = false;
            }

            return;
        }

        for (int i = 0; i < fullMapFoliageTerrains.Count; i++)
        {
            if (fullMapFoliageTerrains[i] != null)
            {
                fullMapFoliageTerrains[i].drawTreesAndFoliage = fullMapFoliageStates[i];
            }
        }

        fullMapFoliageTerrains.Clear();
        fullMapFoliageStates.Clear();
    }

    private void SetMapClutterRenderersVisibleForFullMap(bool visible)
    {
        if (!visible)
        {
            if (fullMapClutterRenderers.Count > 0)
            {
                return;
            }

            fullMapClutterRenderers.Clear();
            fullMapClutterRendererStates.Clear();

            Renderer[] renderers = FindObjectsOfType<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!IsMapClutterRenderer(renderer))
                {
                    continue;
                }

                fullMapClutterRenderers.Add(renderer);
                fullMapClutterRendererStates.Add(renderer.enabled);
                renderer.enabled = false;
            }

            return;
        }

        for (int i = 0; i < fullMapClutterRenderers.Count; i++)
        {
            if (fullMapClutterRenderers[i] != null)
            {
                fullMapClutterRenderers[i].enabled = fullMapClutterRendererStates[i];
            }
        }

        fullMapClutterRenderers.Clear();
        fullMapClutterRendererStates.Clear();
    }

    private bool IsMapClutterRenderer(Renderer renderer)
    {
        Transform current = renderer.transform;
        for (int depth = 0; current != null && depth < 4; depth++)
        {
            if (ContainsMapClutterKeyword(current.name))
            {
                return true;
            }

            current = current.parent;
        }

        GameObject obj = renderer.gameObject;
        return ContainsMapClutterKeyword(obj.tag) ||
               ContainsMapClutterKeyword(LayerMask.LayerToName(obj.layer));
    }

    private bool ContainsMapClutterKeyword(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        value = value.ToLowerInvariant();
        return value.Contains("tree") ||
               value.Contains("foliage") ||
               value.Contains("vegetation") ||
               value.Contains("grass") ||
               value.Contains("bush") ||
               value.Contains("obstacle") ||
               value.Contains("barrier") ||
               value.Contains("cone");
    }

    /// <summary>
    /// Drops the dark stylized replacement shader while the full map is open (so it looks clear),
    /// and restores it for the small minimap when the map closes.
    /// </summary>
    private void SuspendStylizedShaderForFullMap(bool fullMapOpening)
    {
        if (minimapCamera == null)
        {
            return;
        }

        if (fullMapOpening)
        {
            if (darkenFullMapGrass)
            {
                // Full map: darken the whole world (grass/roads) heavily so it reads like a dark
                // "map" instead of the bright live view. Independent of the small-minimap stylized
                // toggle, and re-uses the stylized replacement shader. _MmDarken 0.9 => x0.1 (~10x).
                if (stylizedShader == null)
                {
                    stylizedShader = Shader.Find("Hidden/MinimapStylized");
                }

                if (stylizedShader != null)
                {
                    Shader.SetGlobalFloat("_MmDarken", Mathf.Clamp01(fullMapGrassDarken));
                    Shader.SetGlobalFloat("_MmSat", stylizedSaturation);
                    Shader.SetGlobalFloat("_MmContrast", stylizedContrast);
                    Shader.SetGlobalColor("_MmTint", stylizedTint);
                    // Keep roads/pavement a visible grey while the grass goes dark.
                    Shader.SetGlobalFloat("_MmRoadGray", grayFullMapRoads ? Mathf.Clamp01(fullMapRoadGrayStrength) : 0f);
                    Shader.SetGlobalColor("_MmRoadGrayColor", fullMapRoadGrayColor);
                    Shader.SetGlobalFloat("_MmRoadSelect", Mathf.Max(0f, fullMapRoadColorSelect));
                    // Flat two-tone "GPS map" look: navy land + light grey roads (like the reference map).
                    Shader.SetGlobalColor("_MmLandColor", fullMapLandColor);
                    Shader.SetGlobalFloat("_MmMapFlatten", Mathf.Clamp01(fullMapFlatten));
                    minimapCamera.SetReplacementShader(stylizedShader, "");
                    stylizedShaderApplied = true;
                    shaderSuspendedForFullMap = true;
                }
            }
            else if (stylizedShaderApplied)
            {
                // Old behaviour: clear/bright full map.
                minimapCamera.ResetReplacementShader();
                stylizedShaderApplied = false;
                shaderSuspendedForFullMap = true;
            }
        }
        else if (shaderSuspendedForFullMap)
        {
            // Restore the small-minimap stylization (or reset the shader if stylized is off).
            shaderSuspendedForFullMap = false;
            ApplyStylizedShader();
        }
    }

    private void EnsureFullMapOverlay()
    {
        if (fullMapRoot != null)
        {
            return;
        }

        Canvas canvas = minimapDisplay.GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogWarning("MinimapSystem: Cannot create full map overlay because no parent Canvas was found.");
            return;
        }

        fullMapRoot = new GameObject("FullMapOverlay");
        fullMapRoot.transform.SetParent(canvas.transform, false);
        fullMapRoot.SetActive(false);

        RectTransform rootRect = fullMapRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Canvas overlayCanvas = fullMapRoot.AddComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = fullMapSortingOrder;
        overlayCanvas.additionalShaderChannels = canvas.additionalShaderChannels;

        if (fullMapRoot.GetComponent<GraphicRaycaster>() == null)
        {
            fullMapRoot.AddComponent<GraphicRaycaster>();
        }

        // Full arcade chrome only when arcade style is on AND minimal mode is off.
        // Minimal mode = centred map + only the REMOVE ROUTE button.
        bool arcadeFull = useArcadeOpenWorldFullMapStyle && IsOpenWorldMapEnabled && !minimalFullMap;

        Image backdrop = fullMapRoot.AddComponent<Image>();
        backdrop.color = useArcadeOpenWorldFullMapStyle && IsOpenWorldMapEnabled
            ? new Color(0f, 0f, 0f, 0.74f)
            : fullMapBackgroundColor;
        backdrop.raycastTarget = true;

        MinimapClickHandler backdropClick = fullMapRoot.AddComponent<MinimapClickHandler>();
        backdropClick.Setup(this);

        GameObject backgroundMapObj = new GameObject("FullMapSoftBackground");
        backgroundMapObj.transform.SetParent(fullMapRoot.transform, false);

        RawImage backgroundMap = backgroundMapObj.AddComponent<RawImage>();
        backgroundMap.texture = minimapRenderTexture;
        backgroundMap.color = minimalFullMap
            ? Color.clear // no full-screen ghost behind the map in minimal mode
            : (useArcadeOpenWorldFullMapStyle && IsOpenWorldMapEnabled
                ? new Color(0.25f, 0.25f, 0.31f, 0.36f)
                : fullMapBackgroundMapTint);
        backgroundMap.raycastTarget = false;

        RectTransform backgroundMapRect = backgroundMapObj.GetComponent<RectTransform>();
        backgroundMapRect.anchorMin = Vector2.zero;
        backgroundMapRect.anchorMax = Vector2.one;
        backgroundMapRect.offsetMin = Vector2.zero;
        backgroundMapRect.offsetMax = Vector2.zero;

        GameObject frameObj = new GameObject("FullMapFrame");
        frameObj.transform.SetParent(fullMapRoot.transform, false);

        Image frameImage = frameObj.AddComponent<Image>();
        frameImage.color = useArcadeOpenWorldFullMapStyle && IsOpenWorldMapEnabled
            ? new Color(0f, 0f, 0f, 0.08f)
            : fullMapFrameColor;
        frameImage.raycastTarget = false;

        Outline frameOutline = frameObj.AddComponent<Outline>();
        frameOutline.effectColor = fullMapLockedAreaAccentColor;
        frameOutline.effectDistance = new Vector2(3f, -3f);

        RectTransform frameRect = frameObj.GetComponent<RectTransform>();
        frameRect.anchorMin = fullMapFillScreen ? Vector2.zero : (arcadeFull ? new Vector2(0.46f, 0.5f) : new Vector2(0.5f, 0.5f));
        frameRect.anchorMax = fullMapFillScreen ? Vector2.one : frameRect.anchorMin;
        frameRect.pivot = new Vector2(0.5f, 0.5f);
        frameRect.anchoredPosition = Vector2.zero;
        if (fullMapFillScreen)
        {
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;
        }
        else
        {
            frameRect.sizeDelta = arcadeFull
                ? new Vector2(fullMapSize.x + 210f, fullMapSize.y + 80f)
                : fullMapSize + new Vector2(38f, 38f);
        }

        GameObject innerStrokeObj = new GameObject("FullMapInnerStroke");
        innerStrokeObj.transform.SetParent(fullMapRoot.transform, false);

        Image innerStrokeImage = innerStrokeObj.AddComponent<Image>();
        innerStrokeImage.color = Color.clear;
        innerStrokeImage.raycastTarget = false;

        Outline innerStroke = innerStrokeObj.AddComponent<Outline>();
        innerStroke.effectColor = new Color(1f, 1f, 1f, 0.22f);
        innerStroke.effectDistance = new Vector2(1f, -1f);

        RectTransform innerStrokeRect = innerStrokeObj.GetComponent<RectTransform>();
        innerStrokeRect.anchorMin = fullMapFillScreen ? Vector2.zero : (arcadeFull ? new Vector2(0.46f, 0.5f) : new Vector2(0.5f, 0.5f));
        innerStrokeRect.anchorMax = fullMapFillScreen ? Vector2.one : innerStrokeRect.anchorMin;
        innerStrokeRect.pivot = new Vector2(0.5f, 0.5f);
        innerStrokeRect.anchoredPosition = Vector2.zero;
        if (fullMapFillScreen)
        {
            innerStrokeRect.offsetMin = Vector2.zero;
            innerStrokeRect.offsetMax = Vector2.zero;
        }
        else
        {
            innerStrokeRect.sizeDelta = arcadeFull
                ? new Vector2(fullMapSize.x + 170f, fullMapSize.y + 42f)
                : fullMapSize + new Vector2(8f, 8f);
        }

        GameObject mapObj = new GameObject("FullMapDisplay");
        mapObj.transform.SetParent(fullMapRoot.transform, false);

        fullMapDisplay = mapObj.AddComponent<RawImage>();
        fullMapDisplay.texture = minimapRenderTexture;
        fullMapDisplay.color = arcadeFull ? fullMapRoadTint : Color.white;
        fullMapDisplay.raycastTarget = true;

        RectTransform mapRect = mapObj.GetComponent<RectTransform>();
        mapRect.anchorMin = fullMapFillScreen ? Vector2.zero : (arcadeFull ? new Vector2(0.46f, 0.5f) : new Vector2(0.5f, 0.5f));
        mapRect.anchorMax = fullMapFillScreen ? Vector2.one : mapRect.anchorMin;
        mapRect.pivot = new Vector2(0.5f, 0.5f);
        mapRect.anchoredPosition = Vector2.zero;
        if (fullMapFillScreen)
        {
            mapRect.offsetMin = Vector2.zero;
            mapRect.offsetMax = Vector2.zero;
        }
        else
        {
            mapRect.sizeDelta = arcadeFull
                ? new Vector2(fullMapSize.x + 160f, fullMapSize.y + 32f)
                : fullMapSize;
        }

        // Clip the route line + icons to the map rectangle so they never overlap outside it.
        mapObj.AddComponent<RectMask2D>();

        FullMapInputHandler mapInput = mapObj.AddComponent<FullMapInputHandler>();
        mapInput.Setup(this, mapRect);

        fullMapLockedOverlayRoot = new GameObject("FullMapLockedAreas");
        fullMapLockedOverlayRoot.transform.SetParent(mapObj.transform, false);
        RectTransform lockedRootRect = fullMapLockedOverlayRoot.AddComponent<RectTransform>();
        lockedRootRect.anchorMin = Vector2.zero;
        lockedRootRect.anchorMax = Vector2.one;
        lockedRootRect.offsetMin = Vector2.zero;
        lockedRootRect.offsetMax = Vector2.zero;

        fullMapRouteOverlayRoot = new GameObject("FullMapRouteOverlay");
        fullMapRouteOverlayRoot.transform.SetParent(mapObj.transform, false);
        RectTransform routeRootRect = fullMapRouteOverlayRoot.AddComponent<RectTransform>();
        routeRootRect.anchorMin = Vector2.zero;
        routeRootRect.anchorMax = Vector2.one;
        routeRootRect.offsetMin = Vector2.zero;
        routeRootRect.offsetMax = Vector2.zero;

        fullMapMarkerOverlayRoot = new GameObject("FullMapMarkerOverlay");
        fullMapMarkerOverlayRoot.transform.SetParent(mapObj.transform, false);
        RectTransform markerRootRect = fullMapMarkerOverlayRoot.AddComponent<RectTransform>();
        markerRootRect.anchorMin = Vector2.zero;
        markerRootRect.anchorMax = Vector2.one;
        markerRootRect.offsetMin = Vector2.zero;
        markerRootRect.offsetMax = Vector2.zero;

        if (useArcadeOpenWorldFullMapStyle && IsOpenWorldMapEnabled && fullMapUseCrosshairTargeting)
        {
            AddFullMapCrosshair(mapObj.transform);
        }

        if (useArcadeOpenWorldFullMapStyle && IsOpenWorldMapEnabled)
        {
            if (minimalFullMap)
            {
                AddMinimalFullMapChrome(fullMapRoot.transform);
            }
            else
            {
                AddArcadeFullMapChrome(fullMapRoot.transform, mapObj.transform);
                AddArcadeFullMapMarkers();
            }
        }

        AddFullMapCloseButton(fullMapRoot.transform);
        BringFullMapToFront();
        RebuildFullMapIcons();
    }

    private void AddFullMapCloseButton(Transform root)
    {
        if (fullMapCloseButton != null || root == null)
        {
            return;
        }

        fullMapCloseButton = new GameObject("FullMapCloseButton");
        fullMapCloseButton.transform.SetParent(root, false);

        Image image = fullMapCloseButton.AddComponent<Image>();
        image.sprite = fullMapCloseSprite;
        image.color = fullMapCloseButtonColor;
        image.raycastTarget = true;
        image.preserveAspect = true;

        if (fullMapCloseSprite == null)
        {
            image.color = new Color(0f, 0f, 0f, 0.68f);
            AddArcadeText(fullMapCloseButton.transform, "CloseFallbackText", "X", 30f, Color.white, new Vector2(0.5f, 0.5f), fullMapCloseButtonSize, TextAlignmentOptions.Center);
        }

        Button button = fullMapCloseButton.AddComponent<Button>();
        button.transition = Selectable.Transition.ColorTint;

        FullMapCloseHandler closeHandler = fullMapCloseButton.AddComponent<FullMapCloseHandler>();
        closeHandler.Setup(this);

        RectTransform rect = fullMapCloseButton.GetComponent<RectTransform>();
        // Top-LEFT corner.
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(Mathf.Max(0f, fullMapCloseButtonPadding.x), -Mathf.Max(0f, fullMapCloseButtonPadding.y));
        rect.sizeDelta = new Vector2(Mathf.Max(24f, fullMapCloseButtonSize.x), Mathf.Max(24f, fullMapCloseButtonSize.y));

        fullMapCloseButton.transform.SetAsLastSibling();
    }

    private void ApplyRuntimeIconOverrideSettings()
    {
        UpdateFullMapCloseButtonVisual();
        ApplyOptionalButtonSprite(fullMapBuildRouteButton, buildRouteButtonSprite, fullMapBuildRouteText, 18f);
        ApplyOptionalButtonSprite(fullMapRemoveRouteButton, removeRouteButtonSprite, "X " + fullMapClearRouteText, 18f);
        UpdateFullMapCrosshairVisual();
        UpdateRouteHudIconVisuals();

        if (fullMapDisplay != null)
        {
            RebuildFullMapIcons();
        }

        if (fullMapOpen)
        {
            RefreshFullMapRouteOverlay();
        }
        RefreshMinimapRouteOverlay();
    }

    private void UpdateFullMapCloseButtonVisual()
    {
        if (fullMapCloseButton == null)
        {
            return;
        }

        Image image = fullMapCloseButton.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = fullMapCloseSprite;
            image.color = fullMapCloseSprite != null ? fullMapCloseButtonColor : new Color(0f, 0f, 0f, 0.68f);
            image.preserveAspect = fullMapCloseSprite != null;
        }

        RectTransform rect = fullMapCloseButton.GetComponent<RectTransform>();
        if (rect != null)
        {
            // Top-LEFT corner.
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(Mathf.Max(0f, fullMapCloseButtonPadding.x), -Mathf.Max(0f, fullMapCloseButtonPadding.y));
            rect.sizeDelta = new Vector2(Mathf.Max(24f, fullMapCloseButtonSize.x), Mathf.Max(24f, fullMapCloseButtonSize.y));
        }
    }

    private void UpdateFullMapCrosshairVisual()
    {
        if (fullMapCrosshair == null)
        {
            return;
        }

        RectTransform rect = fullMapCrosshair.GetComponent<RectTransform>();
        if (rect != null && fullMapCrosshairSprite != null)
        {
            rect.sizeDelta = new Vector2(Mathf.Max(16f, fullMapCrosshairIconSize.x), Mathf.Max(16f, fullMapCrosshairIconSize.y));
        }

        Image image = fullMapCrosshair.GetComponent<Image>();
        if (fullMapCrosshairSprite != null)
        {
            if (image == null)
            {
                image = fullMapCrosshair.AddComponent<Image>();
            }
            image.sprite = fullMapCrosshairSprite;
            image.color = fullMapCrosshairColor;
            image.preserveAspect = true;
            image.raycastTarget = false;

            for (int i = 0; i < fullMapCrosshair.transform.childCount; i++)
            {
                fullMapCrosshair.transform.GetChild(i).gameObject.SetActive(false);
            }
        }
        else if (image != null)
        {
            image.enabled = false;
            for (int i = 0; i < fullMapCrosshair.transform.childCount; i++)
            {
                fullMapCrosshair.transform.GetChild(i).gameObject.SetActive(true);
            }
        }
    }

    /// <summary>
    /// Minimal full-map UI: just the REMOVE ROUTE button (no city name, room, cash, category
    /// list, garage button or decorative markers).
    /// </summary>
    private void AddMinimalFullMapChrome(Transform root)
    {
        CreateFullMapRouteButtons(root, new Vector2(0.39f, 0.035f), new Vector2(0.61f, 0.095f), 18f, 0.88f);
    }

    /// <summary>
    /// Creates the BUILD ROUTE and REMOVE ROUTE buttons at the same spot. Only one is shown at a
    /// time: BUILD ROUTE when there is no active route, REMOVE ROUTE while a route is set.
    /// </summary>
    private void CreateFullMapRouteButtons(Transform root, Vector2 anchorMin, Vector2 anchorMax, float fontSize, float bgAlpha)
    {
        fullMapBuildRouteButton = CreateAnchoredPanel(root, "FullMapBuildRoute", new Color(0.05f, 0.5f, 0.16f, bgAlpha), anchorMin, anchorMax);
        fullMapBuildRouteButton.transform.SetAsLastSibling();
        ApplyOptionalButtonSprite(fullMapBuildRouteButton, buildRouteButtonSprite, fullMapBuildRouteText, fontSize);
        FullMapBuildRouteHandler buildRouteHandler = fullMapBuildRouteButton.AddComponent<FullMapBuildRouteHandler>();
        buildRouteHandler.Setup(this);

        fullMapRemoveRouteButton = CreateAnchoredPanel(root, "FullMapRemoveRoute", new Color(0.64f, 0.04f, 0.09f, bgAlpha), anchorMin, anchorMax);
        fullMapRemoveRouteButton.transform.SetAsLastSibling();
        ApplyOptionalButtonSprite(fullMapRemoveRouteButton, removeRouteButtonSprite, "X " + fullMapClearRouteText, fontSize);
        FullMapClearRouteHandler clearRouteHandler = fullMapRemoveRouteButton.AddComponent<FullMapClearRouteHandler>();
        clearRouteHandler.Setup(this);

        UpdateFullMapRouteButtons();
    }

    private void ApplyOptionalButtonSprite(GameObject buttonObj, Sprite sprite, string fallbackText, float fontSize)
    {
        if (buttonObj == null)
        {
            return;
        }

        DestroyChildIfExists(buttonObj.transform, buttonObj.name + "Icon");
        DestroyChildIfExists(buttonObj.transform, buttonObj.name + "Text");
        DestroyChildIfExists(buttonObj.transform, "BuildRouteText");
        DestroyChildIfExists(buttonObj.transform, "RemoveRouteText");

        Image image = buttonObj.GetComponent<Image>();
        if (image != null && sprite != null)
        {
            image.color = Color.clear;

            GameObject iconObj = new GameObject(buttonObj.name + "Icon");
            iconObj.transform.SetParent(buttonObj.transform, false);
            Image iconImage = iconObj.AddComponent<Image>();
            iconImage.sprite = sprite;
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;

            RectTransform iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(Mathf.Max(16f, routeButtonIconSize.x), Mathf.Max(16f, routeButtonIconSize.y));
            return;
        }

        AddArcadeText(buttonObj.transform, buttonObj.name + "Text", fallbackText, fontSize, Color.white, new Vector2(0.5f, 0.5f), new Vector2(240f, 36f), TextAlignmentOptions.Center);
    }

    private void DestroyChildIfExists(Transform parent, string childName)
    {
        if (parent == null || string.IsNullOrEmpty(childName))
        {
            return;
        }

        Transform child = parent.Find(childName);
        if (child == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(child.gameObject);
        }
        else
        {
            DestroyImmediate(child.gameObject);
        }
    }

    /// <summary>Shows BUILD ROUTE when idle and REMOVE ROUTE while a route is active.</summary>
    private void UpdateFullMapRouteButtons()
    {
        if (fullMapBuildRouteButton != null)
        {
            fullMapBuildRouteButton.SetActive(!hasFullMapRoute);
        }
        if (fullMapRemoveRouteButton != null)
        {
            fullMapRemoveRouteButton.SetActive(hasFullMapRoute);
        }
    }

    /// <summary>Crosshair "+" reticle pinned to the centre of the map; you aim it by panning.</summary>
    private void AddFullMapCrosshair(Transform mapParent)
    {
        fullMapCrosshair = new GameObject("FullMapCrosshair");
        fullMapCrosshair.transform.SetParent(mapParent, false);
        RectTransform rootRect = fullMapCrosshair.AddComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = Vector2.zero;
        float scale = Mathf.Max(0.2f, fullMapCrosshairScale);
        rootRect.sizeDelta = new Vector2(60f * scale, 60f * scale);

        if (fullMapCrosshairSprite != null)
        {
            rootRect.sizeDelta = new Vector2(Mathf.Max(16f, fullMapCrosshairIconSize.x), Mathf.Max(16f, fullMapCrosshairIconSize.y));
            Image image = fullMapCrosshair.AddComponent<Image>();
            image.sprite = fullMapCrosshairSprite;
            image.color = fullMapCrosshairColor;
            image.preserveAspect = true;
            image.raycastTarget = false;
            fullMapCrosshair.transform.SetAsLastSibling();
            return;
        }

        float thickness = 2.5f * scale;
        float armLength = 18f * scale;
        float gap = 7f * scale;
        float armOffset = gap + armLength * 0.5f;
        AddCrosshairArm("CrosshairUp", new Vector2(0f, armOffset), new Vector2(thickness, armLength));
        AddCrosshairArm("CrosshairDown", new Vector2(0f, -armOffset), new Vector2(thickness, armLength));
        AddCrosshairArm("CrosshairLeft", new Vector2(-armOffset, 0f), new Vector2(armLength, thickness));
        AddCrosshairArm("CrosshairRight", new Vector2(armOffset, 0f), new Vector2(armLength, thickness));
        AddCrosshairArm("CrosshairDot", Vector2.zero, new Vector2(thickness + 1.5f, thickness + 1.5f));

        fullMapCrosshair.transform.SetAsLastSibling();
    }

    private void AddCrosshairArm(string armName, Vector2 position, Vector2 size)
    {
        GameObject arm = new GameObject(armName);
        arm.transform.SetParent(fullMapCrosshair.transform, false);

        Image image = arm.AddComponent<Image>();
        image.color = fullMapCrosshairColor;
        image.raycastTarget = false;

        RectTransform rect = arm.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    /// <summary>
    /// Builds the route to whatever the centre crosshair is currently over, then swaps the
    /// BUILD ROUTE button for REMOVE ROUTE. Triggered by the BUILD ROUTE button.
    /// </summary>
    public void BuildFullMapRouteFromCrosshair()
    {
        if (!fullMapOpen || !useArcadeOpenWorldFullMapStyle || !IsOpenWorldMapEnabled ||
            minimapCamera == null || playerCar == null || fullMapDisplay == null)
        {
            return;
        }

        RectTransform mapRect = fullMapDisplay.GetComponent<RectTransform>();
        if (mapRect == null)
        {
            return;
        }

        // The crosshair sits at the centre of the map view, so the target is the map-rect centre.
        Rect rect = mapRect.rect;
        Vector3 destination = FullMapLocalPointToWorld(rect.center, rect);
        destination = SnapPointToRoad(destination);
        fullMapRouteDestination = destination;
        hasFullMapRouteDestination = true;
        BuildFullMapRoute(playerCar.position, destination);
        worldRouteDirty = true;
        RefreshFullMapRouteOverlay();
        UpdateFullMapRouteButtons();
    }

    private void AddArcadeFullMapChrome(Transform root, Transform mapRoot)
    {
        GameObject leftShade = CreateAnchoredPanel(root, "FullMapLeftGameplayShade", new Color(0f, 0f, 0f, 0.66f), Vector2.zero, new Vector2(0.38f, 1f));
        leftShade.transform.SetAsFirstSibling();

        GameObject topBar = CreateAnchoredPanel(root, "FullMapTopBar", new Color(0f, 0f, 0f, 0.72f), new Vector2(0f, 0.92f), Vector2.one);
        topBar.transform.SetAsLastSibling();
        AddArcadeText(topBar.transform, "BackLabel", fullMapBackText, 18f, fullMapAccentYellow, new Vector2(0.02f, 0.5f), new Vector2(90f, 42f), TextAlignmentOptions.Center);
        AddArcadeText(topBar.transform, "CityName", fullMapCityName, 24f, Color.white, new Vector2(0.12f, 0.5f), new Vector2(280f, 44f), TextAlignmentOptions.Left);
        AddArcadeText(topBar.transform, "RoomName", "ROOM - 106869", 18f, new Color(1f, 0.65f, 0.12f, 1f), new Vector2(0.49f, 0.5f), new Vector2(260f, 42f), TextAlignmentOptions.Center);
        AddArcadeText(topBar.transform, "Cash", "282 500", 18f, Color.white, new Vector2(0.78f, 0.5f), new Vector2(150f, 42f), TextAlignmentOptions.Center);
        AddArcadeText(topBar.transform, "PlusA", "+", 30f, fullMapAccentYellow, new Vector2(0.86f, 0.5f), new Vector2(42f, 42f), TextAlignmentOptions.Center);
        AddArcadeText(topBar.transform, "PlusB", "+", 30f, fullMapAccentYellow, new Vector2(0.96f, 0.5f), new Vector2(42f, 42f), TextAlignmentOptions.Center);

        GameObject backHotspot = CreateAnchoredPanel(topBar.transform, "BackHotspot", Color.clear, new Vector2(0f, 0f), new Vector2(0.1f, 1f));
        backHotspot.GetComponent<Image>().raycastTarget = true;
        MinimapClickHandler backClick = backHotspot.AddComponent<MinimapClickHandler>();
        backClick.Setup(this);

        GameObject mapTint = CreateAnchoredPanel(mapRoot, "ArcadeMapDarkTint", fullMapMapDarkTint, Vector2.zero, Vector2.one);
        mapTint.transform.SetAsFirstSibling();

        GameObject rightPanel = CreateAnchoredPanel(root, "FullMapRightLegend", new Color(0f, 0f, 0.025f, 0.84f), new Vector2(0.76f, 0.16f), new Vector2(0.985f, 0.9f));
        rightPanel.transform.SetAsLastSibling();
        string[] categories = { "CAREER\n[1/2]", "GARAGE\n[1/8]", "RACING\n[1/2]", "AERODROME", "SHOP\n[1/3]", "AUTO REPAIR SHOP\n[1/5]", "\"MONT BLANC\" MOUNTAINS", "PRIZE BOARD\n[1/76]" };
        Color[] categoryColors = { fullMapAccentYellow, new Color(0.1f, 0.55f, 1f, 1f), fullMapAccentRed, new Color(1f, 0.55f, 0f, 1f), Color.white, new Color(0.8f, 0.78f, 1f, 1f), fullMapRouteColor, new Color(0.55f, 0.42f, 1f, 1f) };
        for (int i = 0; i < categories.Length; i++)
        {
            float y = 0.9f - i * 0.11f;
            AddArcadeText(rightPanel.transform, $"Category_{i}", categories[i], 14f, Color.white, new Vector2(0.52f, y), new Vector2(170f, 46f), TextAlignmentOptions.Left);
            AddArcadeText(rightPanel.transform, $"CategoryIcon_{i}", "#", 20f, categoryColors[i], new Vector2(0.28f, y), new Vector2(36f, 36f), TextAlignmentOptions.Center);
            AddArcadeText(rightPanel.transform, $"CategoryArrow_{i}", ">", 24f, Color.white, new Vector2(0.92f, y), new Vector2(30f, 36f), TextAlignmentOptions.Center);
        }

        GameObject markerToggle = CreateAnchoredPanel(root, "FullMapMarkerToggle", Color.white, new Vector2(0.76f, 0.08f), new Vector2(0.88f, 0.16f));
        markerToggle.transform.SetAsLastSibling();
        AddArcadeText(markerToggle.transform, "MarkerToggleText", "MARKERS", 17f, Color.black, new Vector2(0.58f, 0.5f), new Vector2(110f, 40f), TextAlignmentOptions.Center);
        AddArcadeText(markerToggle.transform, "MarkerPin", "o", 20f, Color.black, new Vector2(0.18f, 0.5f), new Vector2(28f, 32f), TextAlignmentOptions.Center);

        GameObject playerToggle = CreateAnchoredPanel(root, "FullMapPlayerToggle", new Color(0.02f, 0.02f, 0.03f, 0.78f), new Vector2(0.88f, 0.08f), new Vector2(0.985f, 0.16f));
        playerToggle.transform.SetAsLastSibling();
        AddArcadeText(playerToggle.transform, "PlayerToggleText", "PLAYERS", 17f, Color.white, new Vector2(0.62f, 0.5f), new Vector2(104f, 40f), TextAlignmentOptions.Center);

        GameObject garageButton = CreateAnchoredPanel(root, "FullMapGarageButton", fullMapButtonRed, new Vector2(0.02f, 0.04f), new Vector2(0.24f, 0.14f));
        garageButton.transform.SetAsLastSibling();
        AddArcadeText(garageButton.transform, "GarageArrow", "<", 32f, Color.white, new Vector2(0.18f, 0.5f), new Vector2(50f, 44f), TextAlignmentOptions.Center);
        AddArcadeText(garageButton.transform, "GarageText", fullMapPrimaryActionText, 26f, Color.white, new Vector2(0.58f, 0.5f), new Vector2(155f, 48f), TextAlignmentOptions.Center);

        CreateFullMapRouteButtons(root, new Vector2(0.39f, 0.04f), new Vector2(0.62f, 0.1f), 17f, 0.82f);
    }

    private GameObject CreateAnchoredPanel(Transform parent, string objectName, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject panelObj = new GameObject(objectName);
        panelObj.transform.SetParent(parent, false);

        Image image = panelObj.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = color.a > 0.001f;

        RectTransform rect = panelObj.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return panelObj;
    }

    private TextMeshProUGUI AddArcadeText(Transform parent, string objectName, string text, float fontSize, Color color, Vector2 anchor, Vector2 size, TextAlignmentOptions alignment)
    {
        GameObject textObj = new GameObject(objectName);
        textObj.transform.SetParent(parent, false);

        TextMeshProUGUI label = textObj.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = FontStyles.Bold;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Ellipsis;

        RectTransform rect = textObj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        return label;
    }

    private void AddArcadeFullMapMarkers()
    {
        if (fullMapMarkerOverlayRoot == null)
        {
            return;
        }

        AddArcadeMapMarker("GarageMarkerA", new Vector2(0.56f, 0.72f), new Color(0.1f, 0.6f, 1f, 1f), "GAR");
        AddArcadeMapMarker("GarageMarkerB", new Vector2(0.62f, 0.37f), new Color(0.1f, 0.6f, 1f, 1f), "GAR");
        AddArcadeMapMarker("ShopMarker", new Vector2(0.43f, 0.48f), new Color(0.52f, 0.35f, 1f, 1f), "SHOP");
        AddArcadeMapMarker("RaceMarker", new Vector2(0.34f, 0.86f), fullMapAccentRed, "RACE");
        AddArcadeMapMarker("PrizeMarker", new Vector2(0.72f, 0.16f), fullMapAccentYellow, "!");
        AddArcadeMapMarker("UturnMarkerA", new Vector2(0.23f, 0.3f), new Color(0.33f, 0.25f, 0.95f, 1f), "U");
        AddArcadeMapMarker("UturnMarkerB", new Vector2(0.76f, 0.42f), new Color(0.33f, 0.25f, 0.95f, 1f), "U");
    }

    private void AddArcadeMapMarker(string objectName, Vector2 anchor, Color color, string label)
    {
        GameObject marker = CreateAnchoredPanel(fullMapMarkerOverlayRoot.transform, objectName, color, anchor, anchor);
        marker.GetComponent<Image>().raycastTarget = false;
        RectTransform markerRect = marker.GetComponent<RectTransform>();
        markerRect.pivot = new Vector2(0.5f, 0.5f);
        markerRect.sizeDelta = new Vector2(54f, 46f);
        AddArcadeText(marker.transform, objectName + "Label", label, label.Length > 1 ? 12f : 26f, Color.black, new Vector2(0.5f, 0.5f), new Vector2(48f, 38f), TextAlignmentOptions.Center);
    }

    private void PrepareFullMapView()
    {
        hasFullMapWorldBounds = TryGetFullMapWorldBounds(out fullMapWorldBounds);

        // Establish the terrain-fit zoom as the zoom-out limit (also sets fullMapMaxZoom).
        float fitZoom = GetFullMapFitZoom();

        if (fullMapOpenAtPlayer && playerCar != null)
        {
            // Open zoomed in on the player (minimap-style); pan/zoom out reveals the rest.
            fullMapCenteredOnPlayer = true;
            // Snapshot the player position so a non-following map keeps this centre while the car drives.
            fullMapStaticPlayerCenter = playerCar.position;
            hasFullMapStaticPlayerCenter = true;
            fullMapPanOffset = Vector3.zero;
            currentFullMapZoom = Mathf.Clamp(fullMapPlayerZoom, fullMapMinZoom, fullMapMaxZoom);
        }
        else
        {
            fullMapCenteredOnPlayer = false;
            if (fullMapFitTerrainOnOpen || currentFullMapZoom <= 0f)
            {
                currentFullMapZoom = fitZoom;
            }
            else
            {
                currentFullMapZoom = Mathf.Clamp(currentFullMapZoom, fullMapMinZoom, fullMapMaxZoom);
            }
        }

        fullMapCameraZoom = currentFullMapZoom;
        fullMapPanOffset = ClampFullMapPanOffset(fullMapPanOffset);
        UpdateFullMapLockedAreaOverlay();
    }

    private Vector3 GetFullMapCameraPosition()
    {
        Vector3 center = fullMapCenterOverride != null ? fullMapCenterOverride.position : fullMapCenter;
        if (fullMapCenterOverride == null && fullMapCenteredOnPlayer && playerCar != null)
        {
            // Opened zoomed in on the player. When not following, hold the centre captured at open
            // so the map (and the destination pin) stays put while the car drives across it.
            center = (fullMapFollowPlayer || !hasFullMapStaticPlayerCenter)
                ? playerCar.position
                : fullMapStaticPlayerCenter;
        }
        else if (fullMapCenterOverride == null && fullMapOpen && hasFullMapWorldBounds)
        {
            center = fullMapWorldBounds.center;
        }
        else if (fullMapCenterOverride == null && fullMapCenterFromTerrain && TryGetTerrainBounds(out Bounds terrainBounds))
        {
            center = terrainBounds.center;
        }
        else if (fullMapCenterOverride == null && fullMapUseRendererBoundsFallback && TryGetSceneRendererBounds(out Bounds rendererBounds))
        {
            center = rendererBounds.center;
        }
        else if (fullMapCenterOverride == null && fullMapCenterFromWaypoints && waypointCircuit != null && waypointCircuit.Waypoints.Count > 0)
        {
            Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            foreach (Transform waypoint in waypointCircuit.Waypoints)
            {
                if (waypoint == null)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = new Bounds(waypoint.position, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(waypoint.position);
                }
            }

            if (hasBounds)
            {
                center = bounds.center;
            }
        }

        if (fullMapAllowPan)
        {
            center += fullMapPanOffset;
        }

        center.y += IsOpenWorldMapEnabled ? openWorldCameraHeight : cameraHeight;
        return center;
    }

    private float GetFullMapFitZoom()
    {
        float zoom = fullMapCameraZoom;
        if (hasFullMapWorldBounds)
        {
            float aspect = GetFullMapAspect();
            float halfZ = fullMapWorldBounds.size.z * 0.5f;
            float halfX = fullMapWorldBounds.size.x * 0.5f / Mathf.Max(0.01f, aspect);
            zoom = Mathf.Max(halfZ, halfX) * Mathf.Max(1f, fullMapTerrainPadding);
        }

        // Cap zoom-out to the terrain extent so the map can't be zoomed past the world.
        if (hasFullMapWorldBounds)
        {
            fullMapMaxZoom = zoom;
        }
        else
        {
            fullMapMaxZoom = Mathf.Max(fullMapMaxZoom, zoom);
        }
        return Mathf.Clamp(zoom, fullMapMinZoom, fullMapMaxZoom);
    }

    private bool TryGetFullMapWorldBounds(out Bounds bounds)
    {
        if (fullMapCenterFromTerrain && TryGetTerrainBounds(out bounds))
        {
            return true;
        }

        if (fullMapUseRendererBoundsFallback && TryGetSceneRendererBounds(out bounds))
        {
            return true;
        }

        if (waypointCircuit != null && waypointCircuit.Waypoints.Count > 0)
        {
            bool hasBounds = false;
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (Transform waypoint in waypointCircuit.Waypoints)
            {
                if (waypoint == null)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = new Bounds(waypoint.position, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(waypoint.position);
                }
            }

            return hasBounds;
        }

        bounds = default;
        return false;
    }

    private bool TryGetTerrainBounds(out Bounds bounds)
    {
        Terrain[] terrains = Terrain.activeTerrains;
        bounds = new Bounds(Vector3.zero, Vector3.zero);
        bool hasBounds = false;

        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null)
            {
                continue;
            }

            Bounds terrainBounds = new Bounds(
                terrain.transform.position + terrain.terrainData.size * 0.5f,
                terrain.terrainData.size);

            if (!hasBounds)
            {
                bounds = terrainBounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(terrainBounds);
            }
        }

        return hasBounds;
    }

    private bool TryGetSceneRendererBounds(out Bounds bounds)
    {
        Renderer[] renderers = FindObjectsOfType<Renderer>();
        bounds = new Bounds(Vector3.zero, Vector3.zero);
        bool hasBounds = false;
        int minimapLayerValue = minimapLayer.value;
        int visibleLayerValue = GetOpenWorldMapCullingMask() & ~minimapLayerValue;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
            {
                continue;
            }

            int layerMask = 1 << renderer.gameObject.layer;
            if ((layerMask & minimapLayerValue) != 0)
            {
                continue;
            }

            if ((layerMask & visibleLayerValue) == 0)
            {
                continue;
            }

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    public void PanFullMap(Vector2 screenDelta, RectTransform mapRect)
    {
        if (!fullMapOpen || !fullMapAllowPan || minimapCamera == null || mapRect == null)
        {
            return;
        }

        float rectHeight = Mathf.Max(1f, mapRect.rect.height);
        float worldUnitsPerPixel = (minimapCamera.orthographicSize * 2f) / rectHeight;
        fullMapPanOffset += new Vector3(-screenDelta.x * worldUnitsPerPixel, 0f, -screenDelta.y * worldUnitsPerPixel);
        fullMapPanOffset = ClampFullMapPanOffset(fullMapPanOffset);
        minimapCamera.transform.position = GetFullMapCameraPosition();
        UpdateFullMapLockedAreaOverlay();
        RefreshFullMapRouteOverlay();
        SyncFullMapIconsImmediate();
    }

    public void ZoomFullMap(float zoomDelta)
    {
        if (!fullMapOpen || minimapCamera == null)
        {
            return;
        }

        if (Mathf.Approximately(zoomDelta, 0f))
        {
            return;
        }

        float zoomMultiplier = 1f - Mathf.Sign(zoomDelta) * fullMapZoomStep;
        currentFullMapZoom = Mathf.Clamp(currentFullMapZoom * zoomMultiplier, fullMapMinZoom, fullMapMaxZoom);
        fullMapCameraZoom = currentFullMapZoom;
        fullMapPanOffset = ClampFullMapPanOffset(fullMapPanOffset);
        minimapCamera.orthographicSize = currentFullMapZoom;
        minimapCamera.farClipPlane = IsOpenWorldMapEnabled
            ? Mathf.Max(1000f, openWorldCameraHeight + minimapCamera.orthographicSize * 3f)
            : 1000f;
        minimapCamera.transform.position = GetFullMapCameraPosition();
        UpdateFullMapLockedAreaOverlay();
        RefreshFullMapRouteOverlay();
        SyncFullMapIconsImmediate();
    }

    /// <summary>
    /// Immediately re-pins every full-map car/player icon to its world position for the current
    /// camera. Called right after the map pans/zooms so icons can't lag/drift behind a fast drag.
    /// </summary>
    private void SyncFullMapIconsImmediate()
    {
        for (int i = 0; i < fullMapCarIcons.Count; i++)
        {
            if (fullMapCarIcons[i] != null)
            {
                fullMapCarIcons[i].ForceSyncToMap();
            }
        }
    }

    private Vector3 ClampFullMapPanOffset(Vector3 offset)
    {
        if (!hasFullMapWorldBounds)
        {
            return offset;
        }

        Vector3 baseCenter;
        if (fullMapCenterOverride != null)
        {
            baseCenter = fullMapCenterOverride.position;
        }
        else if (fullMapCenteredOnPlayer && playerCar != null)
        {
            baseCenter = (fullMapFollowPlayer || !hasFullMapStaticPlayerCenter)
                ? playerCar.position
                : fullMapStaticPlayerCenter;
        }
        else
        {
            baseCenter = fullMapWorldBounds.center;
        }
        float aspect = GetFullMapAspect();
        float halfHeight = Mathf.Max(0f, currentFullMapZoom);
        float halfWidth = halfHeight * aspect;

        // Keep the VIEW within the terrain bounds so you can't scroll past the world.
        // fullMapPanMargin allows a small slack (in view half-sizes) past the edge if wanted.
        float marginX = halfWidth * Mathf.Max(0f, fullMapPanMargin);
        float marginZ = halfHeight * Mathf.Max(0f, fullMapPanMargin);

        float minX = fullMapWorldBounds.min.x + halfWidth - marginX;
        float maxX = fullMapWorldBounds.max.x - halfWidth + marginX;
        float minZ = fullMapWorldBounds.min.z + halfHeight - marginZ;
        float maxZ = fullMapWorldBounds.max.z - halfHeight + marginZ;

        if (minX > maxX)
        {
            // View is wider than the world (zoomed out): instead of locking to the centre, let the
            // view centre (and thus the targeting crosshair) pan across the whole world so any point
            // can be aimed at / targeted.
            offset.x = Mathf.Clamp(baseCenter.x + offset.x, fullMapWorldBounds.min.x, fullMapWorldBounds.max.x) - baseCenter.x;
        }
        else
        {
            offset.x = Mathf.Clamp(baseCenter.x + offset.x, minX, maxX) - baseCenter.x;
        }

        if (minZ > maxZ)
        {
            offset.z = Mathf.Clamp(baseCenter.z + offset.z, fullMapWorldBounds.min.z, fullMapWorldBounds.max.z) - baseCenter.z;
        }
        else
        {
            offset.z = Mathf.Clamp(baseCenter.z + offset.z, minZ, maxZ) - baseCenter.z;
        }

        offset.y = 0f;
        return offset;
    }

    private float GetFullMapAspect()
    {
        if (fullMapDisplay != null)
        {
            RectTransform rect = fullMapDisplay.GetComponent<RectTransform>();
            if (rect != null && rect.rect.height > 1f)
            {
                return Mathf.Max(0.01f, rect.rect.width / rect.rect.height);
            }
        }

        return Mathf.Max(0.01f, fullMapSize.x / Mathf.Max(1f, fullMapSize.y));
    }

    private void UpdateFullMapLockedAreaOverlay()
    {
        if (fullMapLockedOverlayRoot == null || fullMapDisplay == null || !fullMapOpen)
        {
            return;
        }

        if (useArcadeOpenWorldFullMapStyle && IsOpenWorldMapEnabled)
        {
            ClearFullMapLockedAreaOverlay();
            return;
        }

        ClearFullMapLockedAreaOverlay();

        Bounds unlockedBounds;
        if (!TryGetTerrainBounds(out unlockedBounds))
        {
            unlockedBounds = fullMapWorldBounds;
        }

        if (unlockedBounds.size.sqrMagnitude <= 0.001f || currentFullMapZoom <= 0f)
        {
            return;
        }

        Vector3 cameraCenter = GetFullMapCameraPosition();
        float aspect = GetFullMapAspect();
        float halfHeight = currentFullMapZoom;
        float halfWidth = currentFullMapZoom * aspect;

        float viewMinX = cameraCenter.x - halfWidth;
        float viewMaxX = cameraCenter.x + halfWidth;
        float viewMinZ = cameraCenter.z - halfHeight;
        float viewMaxZ = cameraCenter.z + halfHeight;
        float viewWidth = Mathf.Max(0.001f, viewMaxX - viewMinX);
        float viewHeight = Mathf.Max(0.001f, viewMaxZ - viewMinZ);

        float xMin = Mathf.Clamp01((unlockedBounds.min.x - viewMinX) / viewWidth);
        float xMax = Mathf.Clamp01((unlockedBounds.max.x - viewMinX) / viewWidth);
        float yMin = Mathf.Clamp01((unlockedBounds.min.z - viewMinZ) / viewHeight);
        float yMax = Mathf.Clamp01((unlockedBounds.max.z - viewMinZ) / viewHeight);

        CreateLockedAreaPanel("LockedLeft", 0f, 0f, xMin, 1f);
        CreateLockedAreaPanel("LockedRight", xMax, 0f, 1f, 1f);
        CreateLockedAreaPanel("LockedBottom", xMin, 0f, xMax, yMin);
        CreateLockedAreaPanel("LockedTop", xMin, yMax, xMax, 1f);
    }

    private void RefreshFullMapRouteOverlay()
    {
        if (!fullMapOpen || fullMapRouteOverlayRoot == null || fullMapDisplay == null || minimapCamera == null)
        {
            return;
        }

        ClearFullMapRouteOverlay();

        if (!useArcadeOpenWorldFullMapStyle || !IsOpenWorldMapEnabled || !hasFullMapRoute || fullMapRouteWorldPoints.Count < 2)
        {
            return;
        }

        RectTransform mapRect = fullMapDisplay.GetComponent<RectTransform>();
        if (mapRect == null)
        {
            return;
        }

        float lineWidth = GetFullMapRoutePixelWidth(mapRect);
        float shadowWidth = lineWidth * Mathf.Max(1f, fullMapRouteShadowMultiplier);

        // Project every route point to map-local space once.
        int count = fullMapRouteWorldPoints.Count;
        Vector2[] screenPoints = new Vector2[count];
        bool[] visibleFlags = new bool[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 viewport = minimapCamera.WorldToViewportPoint(fullMapRouteWorldPoints[i]);
            visibleFlags[i] = viewport.z > 0f && viewport.x >= -0.2f && viewport.x <= 1.2f && viewport.y >= -0.2f && viewport.y <= 1.2f;
            screenPoints[i] = new Vector2(
                (viewport.x - 0.5f) * mapRect.rect.width,
                (viewport.y - 0.5f) * mapRect.rect.height);
        }

        // Two separate passes so the shadow stays fully underneath the coloured line (no dark
        // patches where wide segments overlap at corners). Round joints fill the corner notches.
        DrawFullMapRoutePass(screenPoints, visibleFlags, new Color(0f, 0f, 0f, 0.62f), shadowWidth, "RouteShadow");
        DrawFullMapRoutePass(screenPoints, visibleFlags, fullMapRouteColor, lineWidth, "RouteLine");

        // Round marker dot at the destination. Anchor to the exact clicked destination (which never
        // changes while driving) rather than the last route point, so the pin stays rock-fixed.
        if (showRouteDestinationMarker)
        {
            Vector3 lastWorld = hasFullMapRouteDestination
                ? fullMapRouteDestination
                : fullMapRouteWorldPoints[fullMapRouteWorldPoints.Count - 1];
            Vector3 lastViewport = minimapCamera.WorldToViewportPoint(lastWorld);
            bool lastVisible = lastViewport.z > 0f && lastViewport.x >= -0.2f && lastViewport.x <= 1.2f && lastViewport.y >= -0.2f && lastViewport.y <= 1.2f;
            if (lastVisible)
            {
                Vector2 lastPoint = new Vector2(
                    (lastViewport.x - 0.5f) * mapRect.rect.width,
                    (lastViewport.y - 0.5f) * mapRect.rect.height);
                // Full-map pin diameter is driven by 'Full Map Target Point Icon Size' so it can be
                // tuned (even live in the inspector) regardless of whether a custom sprite is set.
                // Kept a bit larger than the line so a wide (road-width) line can't cover it.
                float markerSize = Mathf.Max(fullMapTargetPointIconSize, lineWidth * 1.7f);
                AddFullMapRouteMarker(lastPoint, markerSize);
            }
        }
    }

    /// <summary>
    /// Draws one colour layer of the route polyline: the straight segments plus round caps at each
    /// vertex so a wide (road-width) line has no notches/gaps on curves.
    /// </summary>
    private void DrawFullMapRoutePass(Vector2[] points, bool[] visible, Color color, float width, string namePrefix)
    {
        for (int i = 1; i < points.Length; i++)
        {
            if (visible[i] && visible[i - 1])
            {
                AddFullMapRouteSegment(points[i - 1], points[i], color, width, namePrefix);
            }
        }

        // Round joints are only worth the extra objects when the line is thick enough to show
        // corner notches (i.e. when it's scaled to the road width).
        if (!fullMapRouteMatchRoadWidth)
        {
            return;
        }

        if (routeMarkerSprite == null)
        {
            routeMarkerSprite = CreateCircleSprite();
        }

        for (int i = 0; i < points.Length; i++)
        {
            if (visible[i])
            {
                AddFullMapRouteMarkerDot(points[i], width, color, namePrefix + "Joint");
            }
        }
    }

    /// <summary>
    /// Pixel width for the full-map route line. When 'match road width' is on, converts the real
    /// road width (metres) into screen pixels using the current orthographic zoom, so the cyan line
    /// covers the whole road at every zoom level instead of a fixed thin strip.
    /// </summary>
    private float GetFullMapRoutePixelWidth(RectTransform mapRect)
    {
        if (!fullMapRouteMatchRoadWidth || minimapCamera == null || mapRect == null)
        {
            return fullMapRouteWidth;
        }

        float orthoSize = minimapCamera.orthographicSize;
        if (orthoSize <= 0.001f)
        {
            return fullMapRouteWidth;
        }

        // The map rect's height spans (2 * orthographicSize) world metres vertically.
        float pixelsPerMetre = mapRect.rect.height / (2f * orthoSize);
        float pixels = fullMapRouteWorldWidth * pixelsPerMetre;
        return Mathf.Clamp(pixels, fullMapRouteMinPixelWidth, fullMapRouteMaxPixelWidth);
    }

    /// <summary>
    /// Draws the destination pin at the end of the full-map route: a soft shadow, a coloured
    /// outer dot and a small bright centre so it reads clearly on top of the map.
    /// </summary>
    private void AddFullMapRouteMarker(Vector2 position, float size)
    {
        if (size < 2f)
        {
            return;
        }

        if (targetPointIconSprite != null)
        {
            // 'size' already comes through as Max(fullMapTargetPointIconSize, line minimum).
            AddFullMapRouteMarkerDot(position, Mathf.Max(8f, size), Color.white, "RouteMarkerCustom", targetPointIconSprite);
            return;
        }

        if (routeMarkerSprite == null)
        {
            routeMarkerSprite = CreateCircleSprite();
        }

        AddFullMapRouteMarkerDot(position, size * 1.35f, new Color(0f, 0f, 0f, 0.55f), "RouteMarkerShadow");
        AddFullMapRouteMarkerDot(position, size, fullMapDestinationMarkerColor, "RouteMarkerRing");
        AddFullMapRouteMarkerDot(position, size * 0.45f, fullMapDestinationMarkerCenterColor, "RouteMarkerCenter");
    }

    private void AddFullMapRouteMarkerDot(Vector2 position, float diameter, Color color, string objectName)
    {
        AddFullMapRouteMarkerDot(position, diameter, color, objectName, routeMarkerSprite);
    }

    private void AddFullMapRouteMarkerDot(Vector2 position, float diameter, Color color, string objectName, Sprite sprite)
    {
        GameObject dot = new GameObject(objectName);
        dot.transform.SetParent(fullMapRouteOverlayRoot.transform, false);

        Image image = dot.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.preserveAspect = sprite != null;
        image.raycastTarget = false;

        RectTransform rect = dot.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(diameter, diameter);
    }

    private void EnsureMinimapRouteOverlay()
    {
        if (minimapRouteOverlayRoot != null || minimapDisplay == null)
        {
            return;
        }

        minimapRouteOverlayRoot = new GameObject("MinimapRouteOverlay");
        minimapRouteOverlayRoot.transform.SetParent(minimapDisplay.transform, false);

        RectTransform rootRect = minimapRouteOverlayRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        // Keep route below the car icons (which use SetAsLastSibling).
        minimapRouteOverlayRoot.transform.SetAsFirstSibling();
    }

    /// <summary>
    /// Projects the active full-map route onto the small (circular) minimap.
    /// Called every (throttled) LateUpdate because the minimap camera follows the player.
    /// Uses a pooled set of segments so we don't allocate/destroy UI objects each frame.
    /// </summary>
    private void RefreshMinimapRouteOverlay()
    {
        if (!showRouteOnMinimap || minimapDisplay == null || minimapCamera == null)
        {
            HideMinimapRouteSegments(0);
            HideMinimapDestinationMarker();
            return;
        }

        // While the full map is open it covers the screen, so the small route isn't needed.
        if (fullMapOpen || !hasFullMapRoute || fullMapRouteWorldPoints.Count < 2)
        {
            HideMinimapRouteSegments(0);
            HideMinimapDestinationMarker();
            return;
        }

        EnsureMinimapRouteOverlay();
        if (minimapRouteOverlayRoot == null)
        {
            return;
        }

        RectTransform mapRect = minimapDisplay.GetComponent<RectTransform>();
        if (mapRect == null)
        {
            return;
        }

        int used = 0;
        Vector2 previous = Vector2.zero;
        bool hasPrevious = false;

        for (int i = 0; i < fullMapRouteWorldPoints.Count; i++)
        {
            Vector3 viewport = minimapCamera.WorldToViewportPoint(fullMapRouteWorldPoints[i]);
            bool visible = viewport.z > 0f && viewport.x >= -0.2f && viewport.x <= 1.2f && viewport.y >= -0.2f && viewport.y <= 1.2f;
            Vector2 point = new Vector2(
                (viewport.x - 0.5f) * mapRect.rect.width,
                (viewport.y - 0.5f) * mapRect.rect.height);

            if (visible && hasPrevious)
            {
                used = SetMinimapRouteSegment(used, previous, point, new Color(0f, 0f, 0f, 0.55f), minimapRouteShadowWidth);
                used = SetMinimapRouteSegment(used, previous, point, fullMapRouteColor, minimapRouteWidth);
            }

            hasPrevious = visible;
            previous = point;
        }

        HideMinimapRouteSegments(used);

        // Destination marker dot (same blue pin as the full map) at the route's end point.
        if (showRouteDestinationMarker)
        {
            Vector3 destWorld = hasFullMapRouteDestination
                ? fullMapRouteDestination
                : fullMapRouteWorldPoints[fullMapRouteWorldPoints.Count - 1];
            Vector3 dvp = minimapCamera.WorldToViewportPoint(destWorld);
            bool dVisible = dvp.z > 0f && dvp.x >= -0.1f && dvp.x <= 1.1f && dvp.y >= -0.1f && dvp.y <= 1.1f;
            Vector2 dPos = new Vector2(
                (dvp.x - 0.5f) * mapRect.rect.width,
                (dvp.y - 0.5f) * mapRect.rect.height);
            SetMinimapDestinationMarker(dPos, dVisible);
        }
        else
        {
            HideMinimapDestinationMarker();
        }
    }

    private void RefreshRouteHudDirectionIndicator()
    {
        if (!showRouteHudDirectionIndicator || fullMapOpen || !hasFullMapRoute || !hasFullMapRouteDestination || playerCar == null)
        {
            SetRouteHudIndicatorVisible(false);
            return;
        }

        Vector3 playerPos = playerCar.position;
        Vector3 toDestination = fullMapRouteDestination - playerPos;
        toDestination.y = 0f;
        float distance = toDestination.magnitude;
        if (distance <= routeArriveDistance)
        {
            SetRouteHudIndicatorVisible(false);
            return;
        }

        bool playerNeedsDirectionHint = IsPlayerOffRouteOrFacingWrongWay(routeHudIndicatorOffRouteDistance);
        if (!playerNeedsDirectionHint)
        {
            SetRouteHudIndicatorVisible(false);
            return;
        }

        EnsureRouteHudDirectionIndicator();
        if (routeHudIndicatorRect == null)
        {
            return;
        }

        RectTransform parentRect = routeHudIndicatorRect.parent as RectTransform;
        if (parentRect == null)
        {
            SetRouteHudIndicatorVisible(false);
            return;
        }

        Vector2 targetDirection = GetHudDirection(toDestination);
        if (targetDirection.sqrMagnitude < 0.0001f)
        {
            targetDirection = Vector2.up;
        }
        targetDirection.Normalize();

        // Smoothly steer the indicator toward the new direction so it glides instead of
        // snapping when the car turns. Frame-rate independent (exp smoothing). Snap on the
        // first frame after the indicator (re)appears to avoid a sweep from a stale direction.
        Vector2 direction;
        if (!routeHudHasSmoothedDirection || routeHudIndicatorSmoothSpeed <= 0f)
        {
            routeHudSmoothedDirection = targetDirection;
            routeHudHasSmoothedDirection = true;
            direction = targetDirection;
        }
        else
        {
            float t = 1f - Mathf.Exp(-routeHudIndicatorSmoothSpeed * Time.deltaTime);
            routeHudSmoothedDirection = Vector2.Lerp(routeHudSmoothedDirection, targetDirection, t);
            if (routeHudSmoothedDirection.sqrMagnitude < 0.0001f)
            {
                routeHudSmoothedDirection = targetDirection;
            }
            routeHudSmoothedDirection.Normalize();
            direction = routeHudSmoothedDirection;
        }

        Vector2 halfSize = parentRect.rect.size * 0.5f;
        float margin = Mathf.Max(0f, routeHudIndicatorMaxDistanceFromEdge);
        float maxX = Mathf.Max(0f, halfSize.x - margin);
        float maxY = Mathf.Max(0f, halfSize.y - margin);
        Vector2 anchoredPosition = routeHudIndicatorCenterOffset + direction * Mathf.Max(0f, routeHudIndicatorDistanceFromCenter);
        anchoredPosition.x = Mathf.Clamp(anchoredPosition.x, -maxX, maxX);
        anchoredPosition.y = Mathf.Clamp(anchoredPosition.y, -maxY, maxY);

        routeHudIndicatorRect.anchoredPosition = anchoredPosition;
        routeHudIndicatorRect.sizeDelta = new Vector2(routeHudIndicatorSize * 2.4f, routeHudIndicatorSize * 2f);

        if (routeHudArrowRect != null)
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            routeHudArrowRect.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
            routeHudArrowRect.anchoredPosition = direction * (routeHudIndicatorSize * 0.6f);
        }

        if (routeHudDotImage != null)
        {
            routeHudDotImage.color = routeHudIndicatorColor;
        }
        if (routeHudRingImage != null)
        {
            routeHudRingImage.color = routeHudIndicatorRingColor;
        }
        if (routeHudArrowImage != null)
        {
            routeHudArrowImage.color = routeHudIndicatorRingColor;
        }
        if (routeHudDistanceText != null)
        {
            routeHudDistanceText.color = routeHudIndicatorTextColor;
            routeHudDistanceText.text = $"{Mathf.RoundToInt(distance)}m";
        }

        SetRouteHudIndicatorVisible(true);
    }

    private void EnsureRouteHudDirectionIndicator()
    {
        if (routeHudIndicatorRect != null)
        {
            return;
        }

        RectTransform parent = routeHudIndicatorParent;
        if (parent == null && minimapDisplay != null)
        {
            Canvas canvas = minimapDisplay.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                parent = canvas.transform as RectTransform;
            }
        }

        if (parent == null)
        {
            return;
        }

        if (routeHudCircleSprite == null)
        {
            routeHudCircleSprite = CreateCircleSprite();
        }
        if (routeHudTriangleSprite == null)
        {
            routeHudTriangleSprite = CreateTriangleSprite();
        }

        routeHudIndicatorRoot = new GameObject("RouteHudDirectionIndicator");
        routeHudIndicatorRoot.transform.SetParent(parent, false);
        routeHudIndicatorRect = routeHudIndicatorRoot.AddComponent<RectTransform>();
        routeHudIndicatorRect.anchorMin = new Vector2(0.5f, 0.5f);
        routeHudIndicatorRect.anchorMax = new Vector2(0.5f, 0.5f);
        routeHudIndicatorRect.pivot = new Vector2(0.5f, 0.5f);
        routeHudIndicatorRect.sizeDelta = new Vector2(routeHudIndicatorSize * 2.4f, routeHudIndicatorSize * 2f);

        GameObject arrowObj = new GameObject("DirectionArrow");
        arrowObj.transform.SetParent(routeHudIndicatorRoot.transform, false);
        routeHudArrowImage = arrowObj.AddComponent<Image>();
        routeHudArrowImage.sprite = routeHudArrowSprite != null ? routeHudArrowSprite : routeHudTriangleSprite;
        routeHudArrowImage.color = routeHudIndicatorRingColor;
        routeHudArrowImage.preserveAspect = routeHudArrowSprite != null;
        routeHudArrowImage.raycastTarget = false;
        routeHudArrowRect = arrowObj.GetComponent<RectTransform>();
        routeHudArrowRect.anchorMin = new Vector2(0.5f, 0.5f);
        routeHudArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
        routeHudArrowRect.pivot = new Vector2(0.5f, 0.5f);
        routeHudArrowRect.sizeDelta = routeHudArrowSprite != null
            ? new Vector2(Mathf.Max(8f, routeHudArrowIconSize.x), Mathf.Max(8f, routeHudArrowIconSize.y))
            : new Vector2(routeHudIndicatorSize * 0.42f, routeHudIndicatorSize * 0.5f);

        GameObject ringObj = new GameObject("BlueRing");
        ringObj.transform.SetParent(routeHudIndicatorRoot.transform, false);
        routeHudRingImage = ringObj.AddComponent<Image>();
        routeHudRingImage.sprite = routeHudRingSprite != null ? routeHudRingSprite : routeHudCircleSprite;
        routeHudRingImage.color = routeHudIndicatorRingColor;
        routeHudRingImage.preserveAspect = routeHudRingSprite != null;
        routeHudRingImage.raycastTarget = false;
        RectTransform ringRect = ringObj.GetComponent<RectTransform>();
        ringRect.anchorMin = new Vector2(0.5f, 0.5f);
        ringRect.anchorMax = new Vector2(0.5f, 0.5f);
        ringRect.pivot = new Vector2(0.5f, 0.5f);
        ringRect.anchoredPosition = Vector2.zero;
        ringRect.sizeDelta = routeHudRingSprite != null
            ? new Vector2(Mathf.Max(8f, routeHudRingIconSize.x), Mathf.Max(8f, routeHudRingIconSize.y))
            : new Vector2(routeHudIndicatorSize, routeHudIndicatorSize);

        GameObject dotObj = new GameObject("BlueDot");
        dotObj.transform.SetParent(routeHudIndicatorRoot.transform, false);
        routeHudDotImage = dotObj.AddComponent<Image>();
        routeHudDotImage.sprite = routeHudDotSprite != null ? routeHudDotSprite : routeHudCircleSprite;
        routeHudDotImage.color = routeHudIndicatorColor;
        routeHudDotImage.preserveAspect = routeHudDotSprite != null;
        routeHudDotImage.raycastTarget = false;
        RectTransform dotRect = dotObj.GetComponent<RectTransform>();
        dotRect.anchorMin = new Vector2(0.5f, 0.5f);
        dotRect.anchorMax = new Vector2(0.5f, 0.5f);
        dotRect.pivot = new Vector2(0.5f, 0.5f);
        dotRect.anchoredPosition = Vector2.zero;
        dotRect.sizeDelta = routeHudDotSprite != null
            ? new Vector2(Mathf.Max(8f, routeHudDotIconSize.x), Mathf.Max(8f, routeHudDotIconSize.y))
            : new Vector2(routeHudIndicatorSize * 0.72f, routeHudIndicatorSize * 0.72f);

        GameObject textObj = new GameObject("DistanceText");
        textObj.transform.SetParent(routeHudIndicatorRoot.transform, false);
        routeHudDistanceText = textObj.AddComponent<TextMeshProUGUI>();
        routeHudDistanceText.alignment = TextAlignmentOptions.Center;
        routeHudDistanceText.fontSize = Mathf.Max(12f, routeHudIndicatorSize * 0.42f);
        routeHudDistanceText.fontStyle = FontStyles.Bold;
        routeHudDistanceText.color = routeHudIndicatorTextColor;
        routeHudDistanceText.raycastTarget = false;
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.anchoredPosition = new Vector2(0f, -routeHudIndicatorSize * 0.72f);
        textRect.sizeDelta = new Vector2(routeHudIndicatorSize * 2.4f, routeHudIndicatorSize * 0.72f);

        routeHudIndicatorRoot.transform.SetAsLastSibling();
        SetRouteHudIndicatorVisible(false);
    }

    private void SetRouteHudIndicatorVisible(bool visible)
    {
        if (!visible)
        {
            // Forget the smoothed direction so the next appearance snaps to the correct
            // heading instead of gliding in from wherever it was last pointing.
            routeHudHasSmoothedDirection = false;
        }

        if (routeHudIndicatorRoot != null && routeHudIndicatorRoot.activeSelf != visible)
        {
            routeHudIndicatorRoot.SetActive(visible);
        }
    }

    private void UpdateRouteHudIconVisuals()
    {
        if (routeHudArrowImage != null)
        {
            routeHudArrowImage.sprite = routeHudArrowSprite != null ? routeHudArrowSprite : routeHudTriangleSprite;
            routeHudArrowImage.preserveAspect = routeHudArrowSprite != null;
        }
        if (routeHudArrowRect != null)
        {
            routeHudArrowRect.sizeDelta = routeHudArrowSprite != null
                ? new Vector2(Mathf.Max(8f, routeHudArrowIconSize.x), Mathf.Max(8f, routeHudArrowIconSize.y))
                : new Vector2(routeHudIndicatorSize * 0.42f, routeHudIndicatorSize * 0.5f);
        }

        if (routeHudRingImage != null)
        {
            routeHudRingImage.sprite = routeHudRingSprite != null ? routeHudRingSprite : routeHudCircleSprite;
            routeHudRingImage.preserveAspect = routeHudRingSprite != null;
        }
        RectTransform ringRect = routeHudRingImage != null ? routeHudRingImage.rectTransform : null;
        if (ringRect != null)
        {
            ringRect.sizeDelta = routeHudRingSprite != null
                ? new Vector2(Mathf.Max(8f, routeHudRingIconSize.x), Mathf.Max(8f, routeHudRingIconSize.y))
                : new Vector2(routeHudIndicatorSize, routeHudIndicatorSize);
        }

        if (routeHudDotImage != null)
        {
            routeHudDotImage.sprite = routeHudDotSprite != null ? routeHudDotSprite : routeHudCircleSprite;
            routeHudDotImage.preserveAspect = routeHudDotSprite != null;
        }
        RectTransform dotRect = routeHudDotImage != null ? routeHudDotImage.rectTransform : null;
        if (dotRect != null)
        {
            dotRect.sizeDelta = routeHudDotSprite != null
                ? new Vector2(Mathf.Max(8f, routeHudDotIconSize.x), Mathf.Max(8f, routeHudDotIconSize.y))
                : new Vector2(routeHudIndicatorSize * 0.72f, routeHudIndicatorSize * 0.72f);
        }
    }

    private Vector2 GetHudDirection(Vector3 toDestination)
    {
        Camera worldCamera = routeHudWorldCamera != null ? routeHudWorldCamera : Camera.main;
        if (worldCamera != null && playerCar != null)
        {
            Vector3 playerScreen = worldCamera.WorldToScreenPoint(playerCar.position);
            Vector3 destinationScreen = worldCamera.WorldToScreenPoint(fullMapRouteDestination);
            if (playerScreen.z > 0f && destinationScreen.z > 0f)
            {
                Vector2 screenDirection = new Vector2(destinationScreen.x - playerScreen.x, destinationScreen.y - playerScreen.y);
                if (screenDirection.sqrMagnitude > 0.0001f)
                {
                    return screenDirection.normalized;
                }
            }
        }

        Vector3 localDirection = playerCar != null ? playerCar.InverseTransformDirection(toDestination.normalized) : toDestination.normalized;
        return new Vector2(localDirection.x, localDirection.z);
    }

    private bool IsPlayerOffRouteOrFacingWrongWay(float offRouteDistance)
    {
        if (playerCar == null || fullMapRouteWorldPoints.Count < 2)
        {
            return false;
        }

        if (!TryFindClosestRouteProjection(fullMapRouteWorldPoints, playerCar.position, out int nearestSeg, out Vector3 nearestPoint, out float nearestSqr))
        {
            return false;
        }

        float maxSqr = Mathf.Max(0f, offRouteDistance) * Mathf.Max(0f, offRouteDistance);
        if (nearestSqr > maxSqr)
        {
            return true;
        }

        Vector3 routeForward = GetRouteForwardAtSegment(fullMapRouteWorldPoints, nearestSeg);
        if (routeForward.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        Vector3 carForward = playerCar.forward;
        routeForward.y = 0f;
        carForward.y = 0f;
        if (routeForward.sqrMagnitude < 0.0001f || carForward.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        return Vector3.Dot(carForward.normalized, routeForward.normalized) < routeHudIndicatorOppositeDirectionDot;
    }

    private void EnsureMinimapDestinationMarker()
    {
        if (minimapMarkerDots[0] != null || minimapRouteOverlayRoot == null)
        {
            return;
        }

        if (routeMarkerSprite == null)
        {
            routeMarkerSprite = CreateCircleSprite();
        }

        bool useCustomTarget = targetPointIconSprite != null;
        Color[] colors = useCustomTarget
            ? new[] { Color.clear, Color.white, Color.clear }
            : new[] { new Color(0f, 0f, 0f, 0.55f), fullMapDestinationMarkerColor, fullMapDestinationMarkerCenterColor };
        string[] names = { "MinimapMarkerShadow", "MinimapMarkerRing", "MinimapMarkerCenter" };
        for (int i = 0; i < 3; i++)
        {
            GameObject dot = new GameObject(names[i]);
            dot.transform.SetParent(minimapRouteOverlayRoot.transform, false);

            Image image = dot.AddComponent<Image>();
            image.sprite = useCustomTarget && i == 1 ? targetPointIconSprite : routeMarkerSprite;
            image.color = colors[i];
            image.preserveAspect = useCustomTarget && i == 1;
            image.raycastTarget = false;

            RectTransform rect = dot.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            minimapMarkerDots[i] = rect;
            minimapMarkerImages[i] = image;
        }
    }

    private void SetMinimapDestinationMarker(Vector2 position, bool visible)
    {
        if (!visible)
        {
            HideMinimapDestinationMarker();
            return;
        }

        EnsureMinimapDestinationMarker();
        if (minimapMarkerDots[0] == null)
        {
            return;
        }

        bool useCustomTarget = targetPointIconSprite != null;
        float baseSize = useCustomTarget ? Mathf.Max(8f, minimapTargetPointIconSize) : Mathf.Max(4f, minimapDestinationMarkerSize);
        float[] mult = useCustomTarget
            ? new[] { 0f, 1f, 0f }
            : new[] { 1.35f, 1f, 0.45f };
        // Keep colours in sync with the inspector values.
        minimapMarkerImages[1].color = useCustomTarget ? Color.white : fullMapDestinationMarkerColor;
        minimapMarkerImages[2].color = useCustomTarget ? Color.clear : fullMapDestinationMarkerCenterColor;
        for (int i = 0; i < 3; i++)
        {
            minimapMarkerDots[i].gameObject.SetActive(true);
            minimapMarkerDots[i].anchoredPosition = position;
            minimapMarkerDots[i].sizeDelta = new Vector2(baseSize * mult[i], baseSize * mult[i]);
            minimapMarkerDots[i].SetAsLastSibling(); // draw on top of the route segments
        }
    }

    private void HideMinimapDestinationMarker()
    {
        for (int i = 0; i < minimapMarkerDots.Length; i++)
        {
            if (minimapMarkerDots[i] != null && minimapMarkerDots[i].gameObject.activeSelf)
            {
                minimapMarkerDots[i].gameObject.SetActive(false);
            }
        }
    }

    private int SetMinimapRouteSegment(int index, Vector2 from, Vector2 to, Color color, float width)
    {
        float length = Vector2.Distance(from, to);
        if (length < 1f)
        {
            return index;
        }

        RectTransform rect = GetMinimapRouteSegment(index);
        minimapRouteSegmentImages[index].color = color;
        rect.gameObject.SetActive(true);
        rect.anchoredPosition = (from + to) * 0.5f;
        rect.sizeDelta = new Vector2(length, width);
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        return index + 1;
    }

    private RectTransform GetMinimapRouteSegment(int index)
    {
        while (minimapRouteSegmentPool.Count <= index)
        {
            GameObject segmentObj = new GameObject("MinimapRouteSeg");
            segmentObj.transform.SetParent(minimapRouteOverlayRoot.transform, false);

            Image image = segmentObj.AddComponent<Image>();
            image.raycastTarget = false;

            RectTransform rect = segmentObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            minimapRouteSegmentPool.Add(rect);
            minimapRouteSegmentImages.Add(image);
        }

        return minimapRouteSegmentPool[index];
    }

    private void HideMinimapRouteSegments(int fromIndex)
    {
        for (int i = fromIndex; i < minimapRouteSegmentPool.Count; i++)
        {
            if (minimapRouteSegmentPool[i] != null && minimapRouteSegmentPool[i].gameObject.activeSelf)
            {
                minimapRouteSegmentPool[i].gameObject.SetActive(false);
            }
        }
    }

    private void EnsureWorldRouteLine()
    {
        if (worldRouteObj != null)
        {
            return;
        }

        worldRouteObj = new GameObject("WorldRouteLine");
        // Face the ribbon straight up so the chevrons lie flat on the road.
        worldRouteObj.transform.rotation = Quaternion.LookRotation(Vector3.up);

        worldRouteLineRenderer = worldRouteObj.AddComponent<LineRenderer>();

        worldRouteMaterial = new Material(Shader.Find("Sprites/Default"));
        worldRouteMaterial.mainTexture = CreateRouteChevronTexture();

        worldRouteLineRenderer.material = worldRouteMaterial;
        worldRouteLineRenderer.textureMode = LineTextureMode.Tile;
        worldRouteLineRenderer.alignment = LineAlignment.TransformZ;
        worldRouteLineRenderer.numCapVertices = 2;
        worldRouteLineRenderer.numCornerVertices = 2;
        worldRouteLineRenderer.startWidth = worldRouteWidth;
        worldRouteLineRenderer.endWidth = worldRouteWidth;
        worldRouteLineRenderer.startColor = worldRouteColor;
        worldRouteLineRenderer.endColor = worldRouteColor;
        worldRouteLineRenderer.useWorldSpace = true;
        worldRouteLineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        worldRouteLineRenderer.receiveShadows = false;
        worldRouteLineRenderer.enabled = false;
    }

    /// <summary>
    /// Updates the 3D on-road navigation line to follow the current (possibly trimmed) route.
    /// </summary>
    private void RefreshWorldRouteLine()
    {
        if (!showWorldRouteLine)
        {
            if (worldRouteLineRenderer != null)
            {
                worldRouteLineRenderer.enabled = false;
            }
            HideWorldRoutePrefabArrows();
            return;
        }

        if (!hasFullMapRoute || fullMapRouteWorldPoints.Count < 2)
        {
            if (worldRouteLineRenderer != null)
            {
                worldRouteLineRenderer.enabled = false;
            }
            HideWorldRoutePrefabArrows();
            return;
        }

        // Only rebuild the (ground-snapped) cache when the route actually changed,
        // so we don't raycast every frame.
        if (worldRouteDirty)
        {
            worldRouteSnapped.Clear();
            for (int i = 0; i < fullMapRouteWorldPoints.Count; i++)
            {
                Vector3 p = fullMapRouteWorldPoints[i];
                if (worldRouteSnapToGround)
                {
                    p = SnapPointToGround(p);
                }
                p.y += worldRouteHeightOffset;
                worldRouteSnapped.Add(p);
            }

            if (worldRouteLineRenderer != null)
            {
                worldRouteLineRenderer.startWidth = worldRouteWidth;
                worldRouteLineRenderer.endWidth = worldRouteWidth;
                worldRouteLineRenderer.startColor = worldRouteColor;
                worldRouteLineRenderer.endColor = worldRouteColor;
            }
            worldRouteDirty = false;
        }

        if (worldRouteSnapped.Count < 2)
        {
            if (worldRouteLineRenderer != null)
            {
                worldRouteLineRenderer.enabled = false;
            }
            HideWorldRoutePrefabArrows();
            return;
        }

        // Every frame, start the drawn line exactly at the player's position on the route
        // so arrows the car drives over vanish behind it (no leftover stub behind the car).
        Vector3 playerPos = playerCar != null ? playerCar.position : worldRouteSnapped[0];
        if (!TryFindClosestRouteProjection(worldRouteSnapped, playerPos, out int nearestSeg, out Vector3 startPoint, out float nearestSqr))
        {
            if (worldRouteLineRenderer != null)
            {
                worldRouteLineRenderer.enabled = false;
            }
            HideWorldRoutePrefabArrows();
            return;
        }

        if (playerCar != null && IsRouteSegmentBehindCar(worldRouteSnapped, nearestSeg, playerCar.forward))
        {
            if (worldRouteLineRenderer != null)
            {
                worldRouteLineRenderer.enabled = false;
            }
            HideWorldRoutePrefabArrows();
            return;
        }

        if (worldRouteArrowPrefab != null)
        {
            if (worldRouteLineRenderer != null)
            {
                worldRouteLineRenderer.enabled = false;
            }
            RefreshWorldRoutePrefabArrows(nearestSeg, startPoint);
            return;
        }

        HideWorldRoutePrefabArrows();
        EnsureWorldRouteLine();

        int startSeg = nearestSeg;
        if (!worldRouteFadeNearCar)
        {
            // Hard-cut mode: walk forward so the line STARTS a bit ahead of the car, so the section
            // right in front of the car also vanishes (pops out) as you drive over it.
            Vector3 cursor = startPoint;
            float ahead = Mathf.Max(0f, worldRouteStartAheadDistance);
            while (ahead > 0f && startSeg < worldRouteSnapped.Count - 1)
            {
                Vector3 next = worldRouteSnapped[startSeg + 1];
                float segLen = Vector3.Distance(cursor, next);
                if (segLen >= ahead)
                {
                    cursor = Vector3.Lerp(cursor, next, ahead / Mathf.Max(0.0001f, segLen));
                    ahead = 0f;
                    break;
                }
                ahead -= segLen;
                cursor = next;
                startSeg++;
            }
            startPoint = cursor;
        }
        // When fading is on we keep startPoint at the car's projection and let the alpha gradient
        // fade the near-car arrows out smoothly instead of hard-cutting them.

        int remaining = worldRouteSnapped.Count - (startSeg + 1);
        if (remaining < 1)
        {
            // Near the destination: draw from the advanced point to the final point if it's far enough.
            Vector3 last = worldRouteSnapped[worldRouteSnapped.Count - 1];
            if ((last - startPoint).sqrMagnitude < 1f)
            {
                worldRouteLineRenderer.enabled = false;
                return;
            }
            worldRouteLineRenderer.positionCount = 2;
            worldRouteLineRenderer.SetPosition(0, startPoint);
            worldRouteLineRenderer.SetPosition(1, last);
            ApplyWorldRouteFade(Vector3.Distance(startPoint, last));
            worldRouteLineRenderer.enabled = true;
            return;
        }

        worldRouteLineRenderer.positionCount = remaining + 1;
        worldRouteLineRenderer.SetPosition(0, startPoint);
        float totalLength = 0f;
        Vector3 prev = startPoint;
        for (int j = 0; j < remaining; j++)
        {
            Vector3 p = worldRouteSnapped[startSeg + 1 + j];
            worldRouteLineRenderer.SetPosition(j + 1, p);
            totalLength += Vector3.Distance(prev, p);
            prev = p;
        }

        ApplyWorldRouteFade(totalLength);
        worldRouteLineRenderer.enabled = true;
    }

    private void RefreshWorldRoutePrefabArrows(int startSeg, Vector3 startPoint)
    {
        if (worldRouteArrowPrefab == null || worldRouteSnapped.Count < 2)
        {
            HideWorldRoutePrefabArrows();
            return;
        }

        EnsureWorldRoutePrefabArrows();
        if (worldRoutePrefabArrows.Count == 0)
        {
            return;
        }

        float spacing = Mathf.Max(0.5f, worldRouteArrowSpacing);
        float clearDistance = Mathf.Max(0f, worldRouteStartAheadDistance);
        float remainingRouteDistance = GetRemainingRouteDistance(worldRouteSnapped, startSeg, startPoint);
        float distance = remainingRouteDistance % spacing;
        if (distance < 0.5f)
        {
            distance += spacing;
        }

        while (distance < clearDistance)
        {
            distance += spacing;
        }

        int used = 0;

        for (int i = 0; i < worldRouteArrowCount; i++)
        {
            if (!TryGetRoutePointAtDistance(worldRouteSnapped, startSeg, startPoint, distance, out Vector3 position, out Vector3 forward))
            {
                break;
            }

            SetWorldRoutePrefabArrow(used, position, forward, distance);
            used++;
            distance += spacing;
        }

        HideWorldRoutePrefabArrows(used);
    }

    private void EnsureWorldRoutePrefabArrows()
    {
        if (worldRouteArrowPrefab == null)
        {
            HideWorldRoutePrefabArrows();
            return;
        }

        if (worldRoutePrefabSource != worldRouteArrowPrefab)
        {
            RebuildWorldRoutePrefabArrowPool();
        }

        if (worldRoutePrefabRoot == null)
        {
            worldRoutePrefabRoot = new GameObject("WorldRoutePrefabArrows");
        }

        int targetCount = Mathf.Max(1, worldRouteArrowCount);
        while (worldRoutePrefabArrows.Count < targetCount)
        {
            GameObject arrowObj = Instantiate(worldRouteArrowPrefab, worldRoutePrefabRoot.transform);
            arrowObj.name = "WorldRoutePrefabArrow_" + worldRoutePrefabArrows.Count;
            arrowObj.SetActive(false);

            SpriteRenderer sprite = arrowObj.GetComponentInChildren<SpriteRenderer>(true);
            WorldRoutePrefabArrow arrow = new WorldRoutePrefabArrow
            {
                transform = arrowObj.transform,
                sprite = sprite,
                sprites = arrowObj.GetComponentsInChildren<SpriteRenderer>(true),
                renderers = arrowObj.GetComponentsInChildren<Renderer>(true)
            };
            worldRoutePrefabArrows.Add(arrow);
        }

        HideWorldRoutePrefabArrows(targetCount);
    }

    private void RebuildWorldRoutePrefabArrowPool()
    {
        if (worldRoutePrefabRoot != null)
        {
            Destroy(worldRoutePrefabRoot);
            worldRoutePrefabRoot = null;
        }

        worldRoutePrefabArrows.Clear();
        worldRoutePrefabSource = worldRouteArrowPrefab;
    }

    private void SetWorldRoutePrefabArrow(int index, Vector3 position, Vector3 forward, float distanceFromCar)
    {
        if (index < 0 || index >= worldRoutePrefabArrows.Count)
        {
            return;
        }

        WorldRoutePrefabArrow arrow = worldRoutePrefabArrows[index];
        if (arrow.transform == null)
        {
            return;
        }

        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = arrow.transform.forward;
        }

        arrow.transform.position = position;
        arrow.transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up) * Quaternion.Euler(worldRouteArrowPrefabRotationOffset);
        SetWorldRoutePrefabArrowColor(arrow, GetWorldRoutePrefabArrowColor(distanceFromCar));

        if (!arrow.transform.gameObject.activeSelf)
        {
            arrow.transform.gameObject.SetActive(true);
        }
    }

    private Color GetWorldRoutePrefabArrowColor(float distanceFromCar)
    {
        Color color = worldRouteColor;
        if (!worldRouteFadeNearCar || worldRouteFadeDistance <= 0.01f)
        {
            return color;
        }

        float fadeDistance = Mathf.Max(0.01f, worldRouteFadeDistance * Mathf.Max(0.5f, worldRouteFadeSoftness));
        float alpha = Mathf.SmoothStep(0f, color.a, Mathf.Clamp01(distanceFromCar / fadeDistance));
        color.a = alpha;
        return color;
    }

    private void SetWorldRoutePrefabArrowColor(WorldRoutePrefabArrow arrow, Color color)
    {
        if (arrow.sprites != null)
        {
            for (int i = 0; i < arrow.sprites.Length; i++)
            {
                if (arrow.sprites[i] != null)
                {
                    arrow.sprites[i].color = color;
                }
            }
        }
        else if (arrow.sprite != null)
        {
            arrow.sprite.color = color;
        }

        if (arrow.renderers == null || arrow.renderers.Length == 0)
        {
            return;
        }

        if (worldRoutePrefabMpb == null)
        {
            worldRoutePrefabMpb = new MaterialPropertyBlock();
        }

        for (int i = 0; i < arrow.renderers.Length; i++)
        {
            Renderer renderer = arrow.renderers[i];
            if (renderer == null || renderer is SpriteRenderer)
            {
                continue;
            }

            renderer.GetPropertyBlock(worldRoutePrefabMpb);
            worldRoutePrefabMpb.SetColor("_Color", color);
            worldRoutePrefabMpb.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(worldRoutePrefabMpb);
        }
    }

    private void HideWorldRoutePrefabArrows()
    {
        HideWorldRoutePrefabArrows(0);
    }

    private void HideWorldRoutePrefabArrows(int fromIndex)
    {
        for (int i = Mathf.Max(0, fromIndex); i < worldRoutePrefabArrows.Count; i++)
        {
            if (worldRoutePrefabArrows[i].transform != null && worldRoutePrefabArrows[i].transform.gameObject.activeSelf)
            {
                worldRoutePrefabArrows[i].transform.gameObject.SetActive(false);
            }
        }
    }

    private bool TryGetRoutePointAtDistance(List<Vector3> routePoints, int startSeg, Vector3 startPoint, float distance, out Vector3 position, out Vector3 forward)
    {
        position = startPoint;
        forward = Vector3.forward;

        if (routePoints == null || routePoints.Count < 2)
        {
            return false;
        }

        int seg = Mathf.Clamp(startSeg, 0, routePoints.Count - 2);
        Vector3 cursor = startPoint;
        float remaining = Mathf.Max(0f, distance);

        while (seg < routePoints.Count - 1)
        {
            Vector3 next = routePoints[seg + 1];
            Vector3 segment = next - cursor;
            float segmentLength = segment.magnitude;

            if (segmentLength > 0.0001f)
            {
                if (remaining <= segmentLength)
                {
                    forward = segment / segmentLength;
                    position = cursor + forward * remaining;
                    return true;
                }

                remaining -= segmentLength;
            }

            cursor = next;
            seg++;
        }

        return false;
    }

    private float GetRemainingRouteDistance(List<Vector3> routePoints, int startSeg, Vector3 startPoint)
    {
        if (routePoints == null || routePoints.Count < 2)
        {
            return 0f;
        }

        int seg = Mathf.Clamp(startSeg, 0, routePoints.Count - 2);
        Vector3 cursor = startPoint;
        float distance = 0f;

        while (seg < routePoints.Count - 1)
        {
            Vector3 next = routePoints[seg + 1];
            distance += Vector3.Distance(cursor, next);
            cursor = next;
            seg++;
        }

        return distance;
    }

    /// <summary>
    /// Sets the line's colour gradient. When 'fade near car' is on, the start of the line (nearest
    /// the car) ramps from transparent to fully visible over <see cref="worldRouteFadeDistance"/>
    /// metres, so arrows fade out smoothly as the car drives over them instead of popping out.
    /// </summary>
    private void ApplyWorldRouteFade(float totalLength)
    {
        if (worldRouteLineRenderer == null)
        {
            return;
        }

        if (!worldRouteFadeNearCar || totalLength <= 0.01f)
        {
            worldRouteLineRenderer.startColor = worldRouteColor;
            worldRouteLineRenderer.endColor = worldRouteColor;
            return;
        }

        // Fraction of the (current) line length over which to fade in from the car.
        // A longer eased ramp keeps the chevrons from disappearing as one hard batch.
        float smoothFadeDistance = Mathf.Max(12f, worldRouteFadeDistance);
        float fade = Mathf.Clamp01((smoothFadeDistance * Mathf.Max(0.5f, worldRouteFadeSoftness)) / totalLength);
        // Keep a usable visible stretch even on short remaining routes.
        fade = Mathf.Min(fade, 0.75f);

        if (worldRouteGradient == null)
        {
            worldRouteGradient = new Gradient();
        }

        worldRouteColorKeys[0] = new GradientColorKey(worldRouteColor, 0f);
        worldRouteColorKeys[1] = new GradientColorKey(worldRouteColor, 1f);
        worldRouteAlphaKeys[0] = new GradientAlphaKey(0f, 0f);
        worldRouteAlphaKeys[1] = new GradientAlphaKey(worldRouteColor.a * 0.18f, fade * 0.28f);
        worldRouteAlphaKeys[2] = new GradientAlphaKey(worldRouteColor.a * 0.52f, fade * 0.62f);
        worldRouteAlphaKeys[3] = new GradientAlphaKey(worldRouteColor.a, fade);
        worldRouteAlphaKeys[4] = new GradientAlphaKey(worldRouteColor.a, 1f);
        worldRouteGradient.SetKeys(worldRouteColorKeys, worldRouteAlphaKeys);
        worldRouteLineRenderer.colorGradient = worldRouteGradient;
    }

    /// <summary>
    /// Drops a point straight down onto the road/ground surface so arrows hug the road.
    /// </summary>
    private Vector3 SnapPointToGround(Vector3 point)
    {
        Vector3 origin = new Vector3(point.x, point.y + 50f, point.z);

        // Prefer the configured road layer when available.
        int roadMask = GetFullMapRoadLayerMask();
        if (roadMask != 0 &&
            Physics.Raycast(origin, Vector3.down, out RaycastHit roadHit, 200f, roadMask, QueryTriggerInteraction.Ignore))
        {
            point.y = roadHit.point.y;
            return point;
        }

        // Fall back to anything solid below (terrain, road mesh, etc.).
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
        {
            point.y = hit.point.y;
        }

        return point;
    }

    private void AnimateWorldRouteLine()
    {
        if (worldRouteMaterial == null || worldRouteLineRenderer == null || !worldRouteLineRenderer.enabled)
        {
            return;
        }

        // Scroll the chevron texture so the arrows appear to flow toward the destination.
        Vector2 offset = worldRouteMaterial.mainTextureOffset;
        offset.x -= worldRouteScrollSpeed * Time.deltaTime;
        if (offset.x < -1000f)
        {
            offset.x += 1000f;
        }
        worldRouteMaterial.mainTextureOffset = offset;
    }

    /// <summary>
    /// Generates a white chevron (">") texture (repeats along the line, tinted by the line colour).
    /// </summary>
    private Texture2D CreateRouteChevronTexture()
    {
        int w = 64;
        int h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        const float thickness = 0.34f;
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            // Chevron tip reaches furthest forward at the middle, forming a ">" pointing along +U.
            float tip = 0.82f - 0.6f * (Mathf.Abs(v - 0.5f) * 2f);
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float d = tip - u;
                float alpha = 0f;
                if (d >= 0f && d <= thickness)
                {
                    // Soft anti-aliased edges along the chevron band.
                    float edge = Mathf.Min(d, thickness - d) / (thickness * 0.5f);
                    alpha = Mathf.Clamp01(edge);
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        return tex;
    }

    public void SetFullMapRouteDestination(PointerEventData eventData, RectTransform mapRect)
    {
        // When crosshair targeting is on, the route is built from the BUILD ROUTE button instead,
        // so a stray tap on the map must not create a route while you're aiming.
        if (fullMapUseCrosshairTargeting)
        {
            return;
        }

        if (!fullMapOpen || !useArcadeOpenWorldFullMapStyle || !IsOpenWorldMapEnabled || eventData == null || mapRect == null || minimapCamera == null || playerCar == null)
        {
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(mapRect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            return;
        }

        Rect rect = mapRect.rect;
        if (!rect.Contains(localPoint))
        {
            return;
        }

        Vector3 destination = FullMapLocalPointToWorld(localPoint, rect);
        destination = SnapPointToRoad(destination);
        fullMapRouteDestination = destination;
        hasFullMapRouteDestination = true;
        BuildFullMapRoute(playerCar.position, destination);
        worldRouteDirty = true;
        RefreshFullMapRouteOverlay();
    }

    public void ClearFullMapRoute()
    {
        hasFullMapRoute = false;
        hasFullMapRouteDestination = false;
        fullMapRouteWorldPoints.Clear();
        ClearFullMapRouteOverlay();
        HideMinimapRouteSegments(0);
        HideMinimapDestinationMarker();
        SetRouteHudIndicatorVisible(false);
        if (worldRouteLineRenderer != null)
        {
            worldRouteLineRenderer.enabled = false;
        }
        HideWorldRoutePrefabArrows();
        // Route gone -> bring back the BUILD ROUTE button.
        UpdateFullMapRouteButtons();
    }

    /// <summary>
    /// Drives the live route: trims the part the player has already passed, rebuilds the
    /// route if the player strays too far off it, and clears it once the destination is reached.
    /// </summary>
    private void UpdateRouteProgress()
    {
        if (!dynamicRouteTrimming || !hasFullMapRoute || playerCar == null || fullMapRouteWorldPoints.Count < 2)
        {
            return;
        }

        if (Time.time - lastRouteProgressTime < routeProgressUpdateInterval)
        {
            return;
        }
        lastRouteProgressTime = Time.time;

        Vector3 playerPos = playerCar.position;

        // Reached the destination -> clear the route.
        if (hasFullMapRouteDestination)
        {
            Vector3 toDest = fullMapRouteDestination - playerPos;
            toDest.y = 0f;
            if (toDest.sqrMagnitude <= routeArriveDistance * routeArriveDistance)
            {
                ClearFullMapRoute();
                return;
            }
        }

        // Find the closest point on the remaining route polyline.
        int nearestSeg = -1;
        float nearestSqr = float.MaxValue;
        Vector3 nearestPoint = playerPos;
        for (int i = 0; i < fullMapRouteWorldPoints.Count - 1; i++)
        {
            Vector3 closest = ClosestPointOnSegment(fullMapRouteWorldPoints[i], fullMapRouteWorldPoints[i + 1], playerPos);
            Vector3 diff = closest - playerPos;
            diff.y = 0f;
            float sqr = diff.sqrMagnitude;
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearestSeg = i;
                nearestPoint = closest;
            }
        }

        if (nearestSeg < 0)
        {
            return;
        }

        // Player went off-route (e.g. opposite direction) -> rebuild from the current position.
        if (nearestSqr > routeDeviationRebuildDistance * routeDeviationRebuildDistance)
        {
            if (hasFullMapRouteDestination && Time.time - lastRouteRebuildTime > 0.75f)
            {
                lastRouteRebuildTime = Time.time;
                BuildFullMapRoute(playerPos, fullMapRouteDestination);
                worldRouteDirty = true;
                if (fullMapOpen)
                {
                    RefreshFullMapRouteOverlay();
                }
            }
            return;
        }

        if (IsRouteSegmentBehindCar(fullMapRouteWorldPoints, nearestSeg, playerCar.forward))
        {
            return;
        }

        // Trim the travelled portion: keep from the player's projection to the end.
        if (nearestSeg > 0)
        {
            fullMapRouteWorldPoints.RemoveRange(0, nearestSeg);
        }
        fullMapRouteWorldPoints[0] = nearestPoint;
        RemoveDuplicateRoutePoints(fullMapRouteWorldPoints);
        worldRouteDirty = true;

        if (fullMapRouteWorldPoints.Count < 2)
        {
            ClearFullMapRoute();
            return;
        }

        if (fullMapOpen)
        {
            RefreshFullMapRouteOverlay();
        }
    }

    private Vector3 FullMapLocalPointToWorld(Vector2 localPoint, Rect mapRect)
    {
        float normalizedX = Mathf.InverseLerp(mapRect.xMin, mapRect.xMax, localPoint.x);
        float normalizedY = Mathf.InverseLerp(mapRect.yMin, mapRect.yMax, localPoint.y);
        float aspect = GetFullMapAspect();
        float halfHeight = minimapCamera.orthographicSize;
        float halfWidth = halfHeight * aspect;
        Vector3 cameraCenter = minimapCamera.transform.position;

        return new Vector3(
            cameraCenter.x + (normalizedX - 0.5f) * halfWidth * 2f,
            playerCar.position.y,
            cameraCenter.z + (normalizedY - 0.5f) * halfHeight * 2f);
    }

    private void BuildFullMapRoute(Vector3 start, Vector3 destination)
    {
        fullMapRouteWorldPoints.Clear();

        start = SnapPointToRoad(start);
        destination = SnapPointToRoad(destination);

        if (TryBuildTrafficRoadRoute(start, destination, fullMapRouteWorldPoints))
        {
            hasFullMapRoute = true;
            return;
        }

        if (TryBuildWaypointRoadRoute(start, destination, fullMapRouteWorldPoints))
        {
            hasFullMapRoute = true;
            return;
        }

        Vector3 pathStart = start;
        Vector3 pathEnd = destination;
        bool startOnNavMesh = NavMesh.SamplePosition(start, out NavMeshHit startHit, fullMapNavMeshSampleDistance, NavMesh.AllAreas);
        bool endOnNavMesh = NavMesh.SamplePosition(destination, out NavMeshHit endHit, fullMapNavMeshSampleDistance, NavMesh.AllAreas);

        if (startOnNavMesh)
        {
            pathStart = startHit.position;
        }

        if (endOnNavMesh)
        {
            pathEnd = endHit.position;
        }

        if (startOnNavMesh && endOnNavMesh)
        {
            NavMeshPath path = new NavMeshPath();
            if (NavMesh.CalculatePath(pathStart, pathEnd, NavMesh.AllAreas, path) && path.corners != null && path.corners.Length > 1)
            {
                fullMapRouteWorldPoints.Add(start);
                fullMapRouteWorldPoints.AddRange(path.corners);
                fullMapRouteWorldPoints.Add(destination);
                // The raw start/destination can sit right on top of (or just behind) the first/last
                // NavMesh corner; strip those near-duplicates so the line doesn't kink back on itself.
                RemoveDuplicateRoutePoints(fullMapRouteWorldPoints);
                hasFullMapRoute = true;
                return;
            }
        }

        fullMapRouteWorldPoints.Add(start);
        fullMapRouteWorldPoints.Add(destination);
        hasFullMapRoute = true;
    }

    private Vector3 SnapPointToRoad(Vector3 point)
    {
        int roadMask = GetFullMapRoadLayerMask();
        if (roadMask == 0)
        {
            return point;
        }

        Vector3 rayOrigin = new Vector3(point.x, point.y + fullMapRoadSnapHeight, point.z);
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, fullMapRoadSnapDistance, roadMask, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }

        return point;
    }

    private int GetFullMapRoadLayerMask()
    {
        int mask = fullMapRoadLayerMask.value;
        if (mask == 0 && autoDetectRoadLayer)
        {
            int roadLayer = LayerMask.NameToLayer("Road");
            if (roadLayer >= 0)
            {
                mask = 1 << roadLayer;
            }
        }

        return mask;
    }

    private bool TryBuildTrafficRoadRoute(Vector3 start, Vector3 destination, List<Vector3> routePoints)
    {
        TrafficWaypointCircuit[] circuits = FindObjectsOfType<TrafficWaypointCircuit>();
        if (circuits == null || circuits.Length == 0)
        {
            return false;
        }

        TrafficRoutePoint startPoint = default;
        TrafficRoutePoint endPoint = default;
        bool foundStart = false;
        bool foundEnd = false;

        foreach (TrafficWaypointCircuit circuit in circuits)
        {
            if (circuit == null || circuit.SegmentCount <= 0)
            {
                continue;
            }

            if (TryFindNearestTrafficRoutePoint(circuit, start, out TrafficRoutePoint candidateStart) &&
                (!foundStart || candidateStart.sqrDistance < startPoint.sqrDistance))
            {
                startPoint = candidateStart;
                foundStart = true;
            }

            if (TryFindNearestTrafficRoutePoint(circuit, destination, out TrafficRoutePoint candidateEnd) &&
                (!foundEnd || candidateEnd.sqrDistance < endPoint.sqrDistance))
            {
                endPoint = candidateEnd;
                foundEnd = true;
            }
        }

        float maxSqrDistance = fullMapRoadWaypointSearchDistance * fullMapRoadWaypointSearchDistance;
        if (!foundStart || !foundEnd || startPoint.circuit != endPoint.circuit ||
            startPoint.sqrDistance > maxSqrDistance || endPoint.sqrDistance > maxSqrDistance)
        {
            return false;
        }

        // Which way will we actually travel along the circuit? Pick the lane whose authored
        // direction matches that, so the on-road arrows sit in the correct same-direction lane
        // (not the oncoming one). Re-project start/end onto that directional lane.
        bool forwardTravel = startPoint.segmentIndex < endPoint.segmentIndex ||
                             (startPoint.segmentIndex == endPoint.segmentIndex && startPoint.subSegmentIndex <= endPoint.subSegmentIndex);
        TrafficWaypointCircuit.LaneDirection desiredDir = forwardTravel
            ? TrafficWaypointCircuit.LaneDirection.Forward
            : TrafficWaypointCircuit.LaneDirection.Backward;

        if (TryFindNearestTrafficRoutePoint(startPoint.circuit, start, true, desiredDir, out TrafficRoutePoint dirStart))
        {
            startPoint = dirStart;
        }
        if (TryFindNearestTrafficRoutePoint(endPoint.circuit, destination, true, desiredDir, out TrafficRoutePoint dirEnd))
        {
            endPoint = dirEnd;
        }

        BuildTrafficRouteBetween(startPoint, endPoint, desiredDir, routePoints);
        return routePoints.Count >= 2;
    }

    private bool TryFindNearestTrafficRoutePoint(TrafficWaypointCircuit circuit, Vector3 worldPoint, out TrafficRoutePoint routePoint)
    {
        return TryFindNearestTrafficRoutePoint(circuit, worldPoint, false, TrafficWaypointCircuit.LaneDirection.Forward, out routePoint);
    }

    /// <summary>
    /// Nearest point on the circuit to <paramref name="worldPoint"/>. When
    /// <paramref name="filterByDirection"/> is true, only lanes whose direction equals
    /// <paramref name="desiredDir"/> are considered (so we snap to the correct-side lane).
    /// </summary>
    private bool TryFindNearestTrafficRoutePoint(TrafficWaypointCircuit circuit, Vector3 worldPoint, bool filterByDirection, TrafficWaypointCircuit.LaneDirection desiredDir, out TrafficRoutePoint routePoint)
    {
        routePoint = default;
        bool found = false;

        for (int segmentIndex = 0; segmentIndex < circuit.SegmentCount; segmentIndex++)
        {
            TrafficWaypointCircuit.TrafficSegment segment = circuit.Segments != null && segmentIndex < circuit.Segments.Count ? circuit.Segments[segmentIndex] : null;
            if (segment == null || segment.lanes == null)
            {
                continue;
            }

            for (int laneIndex = 0; laneIndex < segment.lanes.Count; laneIndex++)
            {
                if (filterByDirection)
                {
                    TrafficWaypointCircuit.TrafficLane laneDef = segment.lanes[laneIndex];
                    if (laneDef == null || laneDef.direction != desiredDir)
                    {
                        continue;
                    }
                }

                List<Vector3> lanePoints = circuit.BuildLanePoints(segmentIndex, laneIndex);
                if (lanePoints == null || lanePoints.Count < 2)
                {
                    continue;
                }

                for (int i = 0; i < lanePoints.Count - 1; i++)
                {
                    Vector3 closest = ClosestPointOnSegment(lanePoints[i], lanePoints[i + 1], worldPoint);
                    float sqrDistance = (closest - worldPoint).sqrMagnitude;
                    if (!found || sqrDistance < routePoint.sqrDistance)
                    {
                        routePoint = new TrafficRoutePoint
                        {
                            circuit = circuit,
                            segmentIndex = segmentIndex,
                            laneIndex = laneIndex,
                            subSegmentIndex = i,
                            position = closest,
                            sqrDistance = sqrDistance
                        };
                        found = true;
                    }
                }
            }
        }

        return found;
    }

    private void BuildTrafficRouteBetween(TrafficRoutePoint startPoint, TrafficRoutePoint endPoint, TrafficWaypointCircuit.LaneDirection desiredDir, List<Vector3> routePoints)
    {
        routePoints.Clear();
        bool forward = startPoint.segmentIndex < endPoint.segmentIndex ||
                       (startPoint.segmentIndex == endPoint.segmentIndex && startPoint.subSegmentIndex <= endPoint.subSegmentIndex);

        if (forward)
        {
            routePoints.Add(startPoint.position);
            for (int segmentIndex = startPoint.segmentIndex; segmentIndex <= endPoint.segmentIndex; segmentIndex++)
            {
                // endPoint.position lies between lane node [endPoint.subSegmentIndex] and the next
                // node, so we include lane nodes only up to (and including) endPoint.subSegmentIndex
                // and then append endPoint.position. Going one node further (subSegmentIndex + 1)
                // overshoots the click point and makes the line hook back on itself.
                AddTrafficLanePointsForSegment(startPoint.circuit, segmentIndex, startPoint.laneIndex, desiredDir, routePoints,
                    segmentIndex == startPoint.segmentIndex ? startPoint.subSegmentIndex + 1 : 0,
                    segmentIndex == endPoint.segmentIndex ? endPoint.subSegmentIndex : int.MaxValue,
                    true);
            }
            routePoints.Add(endPoint.position);
        }
        else
        {
            routePoints.Add(startPoint.position);
            for (int segmentIndex = startPoint.segmentIndex; segmentIndex >= endPoint.segmentIndex; segmentIndex--)
            {
                // Travelling high->low index: we approach endPoint.position from the node above it,
                // so the lowest lane node to keep is [endPoint.subSegmentIndex + 1]. Including
                // [endPoint.subSegmentIndex] would step past the click point and then snap back to
                // endPoint.position, producing a hook/loop at the destination.
                AddTrafficLanePointsForSegment(startPoint.circuit, segmentIndex, startPoint.laneIndex, desiredDir, routePoints,
                    segmentIndex == endPoint.segmentIndex ? endPoint.subSegmentIndex + 1 : 0,
                    segmentIndex == startPoint.segmentIndex ? startPoint.subSegmentIndex : int.MaxValue,
                    false);
            }
            routePoints.Add(endPoint.position);
        }

        RemoveDuplicateRoutePoints(routePoints);
    }

    /// <summary>
    /// Returns the index of a lane in <paramref name="segmentIndex"/> whose direction matches
    /// <paramref name="desiredDir"/>. Falls back to <paramref name="fallbackLaneIndex"/> (then 0)
    /// when the segment has no lane in that direction (e.g. a one-way / single-lane road).
    /// </summary>
    private int FindDirectionalLaneIndex(TrafficWaypointCircuit circuit, int segmentIndex, TrafficWaypointCircuit.LaneDirection desiredDir, int fallbackLaneIndex)
    {
        TrafficWaypointCircuit.TrafficSegment seg =
            (circuit.Segments != null && segmentIndex >= 0 && segmentIndex < circuit.Segments.Count) ? circuit.Segments[segmentIndex] : null;
        if (seg != null && seg.lanes != null)
        {
            for (int l = 0; l < seg.lanes.Count; l++)
            {
                if (seg.lanes[l] != null && seg.lanes[l].direction == desiredDir)
                {
                    return l;
                }
            }
        }
        if (circuit.TryGetLane(segmentIndex, fallbackLaneIndex, out _))
        {
            return Mathf.Max(0, fallbackLaneIndex);
        }
        return 0;
    }

    private void AddTrafficLanePointsForSegment(TrafficWaypointCircuit circuit, int segmentIndex, int preferredLaneIndex, TrafficWaypointCircuit.LaneDirection desiredDir, List<Vector3> routePoints, int startIndex, int endIndex, bool forward)
    {
        // Keep the explicitly-chosen lane only if it already matches the travel direction (this is
        // the start/end segment, whose subSegmentIndex was computed on that lane). Otherwise pick
        // the segment's lane that runs in our direction so arrows stay in the correct lane.
        int laneIndex;
        if (circuit.TryGetLane(segmentIndex, preferredLaneIndex, out TrafficWaypointCircuit.TrafficLane preferredLane) &&
            preferredLane != null && preferredLane.direction == desiredDir)
        {
            laneIndex = preferredLaneIndex;
        }
        else
        {
            laneIndex = FindDirectionalLaneIndex(circuit, segmentIndex, desiredDir, preferredLaneIndex);
        }

        List<Vector3> lanePoints = circuit.BuildLanePoints(segmentIndex, laneIndex);
        if (lanePoints == null || lanePoints.Count == 0)
        {
            return;
        }

        startIndex = Mathf.Clamp(startIndex, 0, lanePoints.Count - 1);
        endIndex = Mathf.Clamp(endIndex, 0, lanePoints.Count - 1);

        if (forward)
        {
            for (int i = startIndex; i <= endIndex; i++)
            {
                routePoints.Add(lanePoints[i]);
            }
        }
        else
        {
            for (int i = endIndex; i >= startIndex; i--)
            {
                routePoints.Add(lanePoints[i]);
            }
        }
    }

    private bool TryBuildWaypointRoadRoute(Vector3 start, Vector3 destination, List<Vector3> routePoints)
    {
        if (waypointCircuit == null || waypointCircuit.Waypoints == null || waypointCircuit.Waypoints.Count < 2)
        {
            return false;
        }

        int startIndex = FindNearestWaypointIndex(waypointCircuit.Waypoints, start);
        int endIndex = FindNearestWaypointIndex(waypointCircuit.Waypoints, destination);
        if (startIndex < 0 || endIndex < 0)
        {
            return false;
        }

        routePoints.Clear();
        routePoints.Add(start);
        AddWaypointPathBetween(waypointCircuit.Waypoints, startIndex, endIndex, routePoints);
        routePoints.Add(destination);
        RemoveDuplicateRoutePoints(routePoints);
        return routePoints.Count >= 2;
    }

    private int FindNearestWaypointIndex(List<Transform> waypoints, Vector3 worldPoint)
    {
        int nearestIndex = -1;
        float nearestDistance = float.MaxValue;
        for (int i = 0; i < waypoints.Count; i++)
        {
            if (waypoints[i] == null)
            {
                continue;
            }

            float sqrDistance = (waypoints[i].position - worldPoint).sqrMagnitude;
            if (sqrDistance < nearestDistance)
            {
                nearestDistance = sqrDistance;
                nearestIndex = i;
            }
        }

        return nearestIndex;
    }

    private void AddWaypointPathBetween(List<Transform> waypoints, int startIndex, int endIndex, List<Vector3> routePoints)
    {
        int count = waypoints.Count;
        int forwardSteps = (endIndex - startIndex + count) % count;
        int backwardSteps = (startIndex - endIndex + count) % count;
        bool forward = forwardSteps <= backwardSteps;
        int steps = forward ? forwardSteps : backwardSteps;

        for (int step = 0; step <= steps; step++)
        {
            int index = forward
                ? (startIndex + step) % count
                : (startIndex - step + count) % count;
            if (waypoints[index] != null)
            {
                routePoints.Add(waypoints[index].position);
            }
        }
    }

    private Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 point)
    {
        Vector3 ab = b - a;
        float denominator = Vector3.Dot(ab, ab);
        if (denominator <= 0.0001f)
        {
            return a;
        }

        float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / denominator);
        return a + ab * t;
    }

    private bool TryFindClosestRouteProjection(List<Vector3> routePoints, Vector3 playerPosition, out int nearestSeg, out Vector3 nearestPoint, out float nearestSqr)
    {
        nearestSeg = -1;
        nearestPoint = playerPosition;
        nearestSqr = float.MaxValue;

        if (routePoints == null || routePoints.Count < 2)
        {
            return false;
        }

        for (int i = 0; i < routePoints.Count - 1; i++)
        {
            Vector3 closest = ClosestPointOnSegment(routePoints[i], routePoints[i + 1], playerPosition);
            Vector3 diff = closest - playerPosition;
            diff.y = 0f;
            float sqr = diff.sqrMagnitude;
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearestSeg = i;
                nearestPoint = closest;
            }
        }

        return nearestSeg >= 0;
    }

    private Vector3 GetRouteForwardAtSegment(List<Vector3> routePoints, int segmentIndex)
    {
        if (routePoints == null || routePoints.Count < 2)
        {
            return Vector3.zero;
        }

        int index = Mathf.Clamp(segmentIndex, 0, routePoints.Count - 2);
        Vector3 forward = routePoints[index + 1] - routePoints[index];
        forward.y = 0f;
        return forward;
    }

    private bool IsRouteSegmentBehindCar(List<Vector3> routePoints, int segmentIndex, Vector3 carForward)
    {
        Vector3 routeForward = GetRouteForwardAtSegment(routePoints, segmentIndex);
        routeForward.y = 0f;
        carForward.y = 0f;
        if (routeForward.sqrMagnitude < 0.0001f || carForward.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        return Vector3.Dot(carForward.normalized, routeForward.normalized) < routeHudIndicatorOppositeDirectionDot;
    }

    private void RemoveDuplicateRoutePoints(List<Vector3> routePoints)
    {
        for (int i = routePoints.Count - 1; i > 0; i--)
        {
            if ((routePoints[i] - routePoints[i - 1]).sqrMagnitude < 1f)
            {
                routePoints.RemoveAt(i);
            }
        }
    }

    private void ClearFullMapRouteOverlay()
    {
        if (fullMapRouteOverlayRoot == null)
        {
            return;
        }

        for (int i = fullMapRouteOverlayRoot.transform.childCount - 1; i >= 0; i--)
        {
            Destroy(fullMapRouteOverlayRoot.transform.GetChild(i).gameObject);
        }
    }

    private void AddFullMapRouteSegment(Vector2 from, Vector2 to, Color color, float width, string objectName)
    {
        float length = Vector2.Distance(from, to);
        if (length < 2f)
        {
            return;
        }

        GameObject segmentObj = new GameObject(objectName);
        segmentObj.transform.SetParent(fullMapRouteOverlayRoot.transform, false);

        Image image = segmentObj.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        RectTransform rect = segmentObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = (from + to) * 0.5f;
        rect.sizeDelta = new Vector2(length, width);
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
    }

    private void ClearFullMapLockedAreaOverlay()
    {
        for (int i = fullMapLockedOverlayRoot.transform.childCount - 1; i >= 0; i--)
        {
            Destroy(fullMapLockedOverlayRoot.transform.GetChild(i).gameObject);
        }
    }

    private void CreateLockedAreaPanel(string panelName, float anchorMinX, float anchorMinY, float anchorMaxX, float anchorMaxY)
    {
        if (anchorMaxX - anchorMinX < 0.025f || anchorMaxY - anchorMinY < 0.025f)
        {
            return;
        }

        GameObject panelObj = new GameObject(panelName);
        panelObj.transform.SetParent(fullMapLockedOverlayRoot.transform, false);

        Image panelImage = panelObj.AddComponent<Image>();
        panelImage.color = fullMapLockedAreaColor;
        panelImage.raycastTarget = false;

        RectTransform panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(anchorMinX, anchorMinY);
        panelRect.anchorMax = new Vector2(anchorMaxX, anchorMaxY);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        Outline panelOutline = panelObj.AddComponent<Outline>();
        panelOutline.effectColor = fullMapLockedAreaAccentColor;
        panelOutline.effectDistance = new Vector2(2f, -2f);

        AddLockedAreaStripes(panelObj.transform);
        AddLockedAreaAccentLine(panelObj.transform, anchorMaxX - anchorMinX, anchorMaxY - anchorMinY);

        GameObject labelObj = new GameObject("LockedAreaLabel");
        labelObj.transform.SetParent(panelObj.transform, false);

        TextMeshProUGUI label = labelObj.AddComponent<TextMeshProUGUI>();
        label.text = fullMapLockedAreaText;
        label.fontSize = 19f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.88f, 0.72f, 0.92f);
        label.raycastTarget = false;

        RectTransform labelRect = labelObj.GetComponent<RectTransform>();
        Vector2 labelAnchor = GetLockedAreaLabelAnchor(anchorMinX, anchorMinY, anchorMaxX, anchorMaxY);
        labelRect.anchorMin = labelAnchor;
        labelRect.anchorMax = labelAnchor;
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.anchoredPosition = Vector2.zero;
        labelRect.sizeDelta = new Vector2(240f, 70f);
    }

    private Vector2 GetLockedAreaLabelAnchor(float anchorMinX, float anchorMinY, float anchorMaxX, float anchorMaxY)
    {
        Vector2 anchor = new Vector2(0.5f, 0.5f);
        float width = anchorMaxX - anchorMinX;
        float height = anchorMaxY - anchorMinY;

        if (width < 0.22f)
        {
            anchor.x = anchorMaxX > 0.5f ? 0.42f : 0.58f;
        }

        if (height < 0.18f)
        {
            anchor.y = anchorMaxY > 0.5f ? 0.42f : 0.58f;
        }

        return anchor;
    }

    private void AddLockedAreaStripes(Transform parent)
    {
        const int stripeCount = 7;
        for (int i = 0; i < stripeCount; i++)
        {
            GameObject stripeObj = new GameObject($"HazardStripe_{i + 1:00}");
            stripeObj.transform.SetParent(parent, false);

            Image stripeImage = stripeObj.AddComponent<Image>();
            stripeImage.color = fullMapLockedAreaStripeColor;
            stripeImage.raycastTarget = false;

            RectTransform stripeRect = stripeObj.GetComponent<RectTransform>();
            stripeRect.anchorMin = new Vector2(-0.25f + i * 0.22f, -0.2f);
            stripeRect.anchorMax = new Vector2(-0.16f + i * 0.22f, 1.2f);
            stripeRect.offsetMin = Vector2.zero;
            stripeRect.offsetMax = Vector2.zero;
            stripeRect.localRotation = Quaternion.Euler(0f, 0f, -24f);
        }
    }

    private void AddLockedAreaAccentLine(Transform parent, float width, float height)
    {
        GameObject lineObj = new GameObject("SectorWarningLine");
        lineObj.transform.SetParent(parent, false);

        Image lineImage = lineObj.AddComponent<Image>();
        lineImage.color = fullMapLockedAreaAccentColor;
        lineImage.raycastTarget = false;

        RectTransform lineRect = lineObj.GetComponent<RectTransform>();
        if (width > height)
        {
            lineRect.anchorMin = new Vector2(0f, 0.5f);
            lineRect.anchorMax = new Vector2(1f, 0.5f);
            lineRect.sizeDelta = new Vector2(0f, 3f);
        }
        else
        {
            lineRect.anchorMin = new Vector2(0.5f, 0f);
            lineRect.anchorMax = new Vector2(0.5f, 1f);
            lineRect.sizeDelta = new Vector2(3f, 0f);
        }

        lineRect.anchoredPosition = Vector2.zero;
    }

    private void RebuildFullMapIcons()
    {
        if (fullMapDisplay == null)
        {
            return;
        }

        foreach (MinimapUIIcon icon in fullMapCarIcons)
        {
            if (icon != null)
            {
                Destroy(icon.gameObject);
            }
        }
        fullMapCarIcons.Clear();

        foreach (MinimapUIIcon icon in carIcons)
        {
            if (icon != null && icon.TargetCar != null)
            {
                CreateFullMapIcon(icon.TargetCar, icon.IsPlayer);
            }
        }

        SetFullMapIconsActive(fullMapOpen);
    }

    private void CreateFullMapIcon(Transform carTransform, bool isPlayer)
    {
        if (fullMapDisplay == null)
        {
            return;
        }

        GameObject iconObj = new GameObject(isPlayer ? "FullMapPlayerIcon" : $"FullMapAIIcon_{carTransform.name}");
        iconObj.transform.SetParent(fullMapDisplay.transform, false);

        Image iconImage = iconObj.AddComponent<Image>();
        Sprite iconSprite = GetFullMapCarIconSprite(isPlayer);
        if (iconSprite != null)
        {
            iconImage.sprite = iconSprite;
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
        }
        else
        {
            iconImage.color = isPlayer ? Color.green : Color.red;
        }

        RectTransform rectTransform = iconObj.GetComponent<RectTransform>();
        float fullMapIconSize = GetFullMapCarIconSize(isPlayer);
        rectTransform.sizeDelta = new Vector2(fullMapIconSize, fullMapIconSize);
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);

        if (showNamesOnFullMap)
        {
            CreateFullMapNameLabel(iconObj.transform, carTransform, isPlayer);
        }

        MinimapUIIcon minimapIcon = iconObj.AddComponent<MinimapUIIcon>();
        float rotationOffset = isPlayer ? playerIconRotationOffset : aiIconRotationOffset;
        minimapIcon.Setup(carTransform, isPlayer, rotationOffset, minimapCamera, fullMapDisplay.GetComponent<RectTransform>());
        // Full map: no position smoothing, so the icon stays glued to the map while panning
        // (the smoothed lerp made it "swim"/lag and look like the player was moving on its own).
        minimapIcon.SmoothPosition = false;
        iconObj.transform.SetAsLastSibling();
        fullMapCarIcons.Add(minimapIcon);
    }

    private Sprite GetFullMapCarIconSprite(bool isPlayer)
    {
        if (isPlayer)
        {
            return fullMapPlayerIconSprite != null ? fullMapPlayerIconSprite : playerIconSprite;
        }

        return fullMapAiIconSprite != null ? fullMapAiIconSprite : aiIconSprite;
    }

    private float GetFullMapCarIconSize(bool isPlayer)
    {
        if (isPlayer && fullMapPlayerIconSprite != null)
        {
            return Mathf.Max(8f, fullMapPlayerIconSize);
        }

        if (!isPlayer && fullMapAiIconSprite != null)
        {
            return Mathf.Max(8f, fullMapAiIconSize);
        }

        return Mathf.Max(8f, iconSize);
    }

    private void CreateFullMapNameLabel(Transform iconRoot, Transform carTransform, bool isPlayer)
    {
        GameObject labelObj = new GameObject("PlayerName");
        labelObj.transform.SetParent(iconRoot, false);

        TextMeshProUGUI label = labelObj.AddComponent<TextMeshProUGUI>();
        label.text = GetPlayerNameForCar(carTransform, isPlayer);
        label.fontSize = fullMapNameFontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.color = isPlayer ? localPlayerFullMapNameColor : remotePlayerFullMapNameColor;
        label.raycastTarget = false;

        RectTransform labelRect = labelObj.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0.5f, 1f);
        labelRect.anchorMax = new Vector2(0.5f, 1f);
        labelRect.pivot = new Vector2(0.5f, 0f);
        labelRect.anchoredPosition = new Vector2(0f, 4f);
        labelRect.sizeDelta = new Vector2(180f, 28f);
    }

    private string GetPlayerNameForCar(Transform carTransform, bool isPlayer)
    {
        MultiplayerCarController multiplayerCar = carTransform != null ? carTransform.GetComponent<MultiplayerCarController>() : null;
        if (multiplayerCar != null && !string.IsNullOrEmpty(multiplayerCar.NickName))
        {
            return multiplayerCar.NickName;
        }

        PhotonView photonView = carTransform != null ? carTransform.GetComponent<PhotonView>() : null;
        if (photonView != null && photonView.Owner != null && !string.IsNullOrEmpty(photonView.Owner.NickName))
        {
            return photonView.Owner.NickName;
        }

        return isPlayer ? WorldLoading.PlayerName : "Player";
    }

    private void SetFullMapIconsActive(bool active)
    {
        foreach (MinimapUIIcon icon in fullMapCarIcons)
        {
            if (icon != null)
            {
                icon.gameObject.SetActive(active);
            }
        }
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        if (!WorldLoading.IsOpenWorldSession || !showPlayerEnteredNotification || newPlayer == null)
        {
            return;
        }

        string playerName = string.IsNullOrEmpty(newPlayer.NickName) ? "Player" : newPlayer.NickName;
        ShowPlayerEnteredNotification($"{playerName} has entered the world");
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        if (!WorldLoading.IsOpenWorldSession || !showPlayerEnteredNotification || otherPlayer == null)
        {
            return;
        }

        string playerName = string.IsNullOrEmpty(otherPlayer.NickName) ? "Player" : otherPlayer.NickName;
        ShowPlayerEnteredNotification($"{playerName} has left the world");
    }

    private void ShowPlayerEnteredNotification(string message)
    {
        EnsurePlayerEnteredNotificationText();
        if (playerEnteredNotificationText == null)
        {
            return;
        }

        if (playerEnteredNotificationCoroutine != null)
        {
            StopCoroutine(playerEnteredNotificationCoroutine);
        }

        playerEnteredNotificationCoroutine = StartCoroutine(ShowPlayerEnteredNotificationCoroutine(message));
    }

    private void EnsurePlayerEnteredNotificationText()
    {
        if (playerEnteredNotificationText != null)
        {
            return;
        }

        Canvas canvas = minimapDisplay != null ? minimapDisplay.GetComponentInParent<Canvas>() : FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            return;
        }

        GameObject notificationObj = new GameObject("OpenWorldPlayerEnteredNotification");
        notificationObj.transform.SetParent(canvas.transform, false);

        playerEnteredNotificationText = notificationObj.AddComponent<TextMeshProUGUI>();
        playerEnteredNotificationText.fontSize = 28f;
        playerEnteredNotificationText.alignment = TextAlignmentOptions.Center;
        playerEnteredNotificationText.color = Color.clear;
        playerEnteredNotificationText.raycastTarget = false;

        RectTransform rect = notificationObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -90f);
        rect.sizeDelta = new Vector2(800f, 60f);

        notificationObj.transform.SetAsLastSibling();
    }

    private System.Collections.IEnumerator ShowPlayerEnteredNotificationCoroutine(string message)
    {
        playerEnteredNotificationText.text = message;
        playerEnteredNotificationText.color = playerEnteredNotificationColor;

        float timer = playerEnteredNotificationSeconds;
        while (timer > 0f)
        {
            timer -= Time.deltaTime;
            float alpha = Mathf.Clamp01(timer / Mathf.Max(0.01f, playerEnteredNotificationSeconds));
            Color color = playerEnteredNotificationColor;
            color.a = alpha;
            playerEnteredNotificationText.color = color;
            yield return null;
        }

        playerEnteredNotificationText.color = Color.clear;
        playerEnteredNotificationCoroutine = null;
    }
    
    private System.Collections.IEnumerator DetectAndSetupCars()
    {
        yield return new WaitForSeconds(carDetectionDelay);
        
        CarController[] allCars = FindObjectsOfType<CarController>();
        int aiCount = 0;
        bool playerFound = false;
        
        Debug.Log($"MinimapSystem: Found {allCars.Length} cars in scene");
        
        foreach (CarController car in allCars)
        {
            // Traffic AI cars (Open World ambient traffic) ko minimap pe nahi dikhana —
            // saari traffic cars ke arrows minimap clutter kar dete the.
            if (car.GetComponent<TrafficAIControl>() != null) continue;

            MultiplayerCarController mpCar = car.GetComponent<MultiplayerCarController>();
            AIControlBase aiControl = car.GetComponent<AIControlBase>();

            if (mpCar != null)
            {
                if (mpCar.IsMine)
                {
                    playerCar = car.transform;
                    CreateMinimapIcon(playerCar, true);
                    playerFound = true;
                    Debug.Log($"MinimapSystem: Multiplayer player car detected - {car.name}");
                }
                else
                {
                    CreateMinimapIcon(car.transform, false);
                    aiCount++;
                    Debug.Log($"MinimapSystem: Multiplayer opponent car added - {car.name}");
                }
            }
            else if (GameController.Instance != null && car == GameController.PlayerCar)
            {
                playerCar = car.transform;
                CreateMinimapIcon(playerCar, true);
                playerFound = true;
                Debug.Log($"MinimapSystem: Single player car detected - {car.name}");
            }
            else if (aiControl != null)
            {
                CreateMinimapIcon(car.transform, false);
                aiCount++;
                Debug.Log($"MinimapSystem: AI car added - {car.name}");
            }
        }
        
        if (!playerFound)
        {
            Debug.LogWarning("MinimapSystem: Player car not found! Check PhotonView.IsMine or GameController.PlayerCar");
        }
        
        Debug.Log($"MinimapSystem: Setup complete - Player: {(playerFound ? "Yes" : "No")}, Opponents/AI: {aiCount}");
        initialSetupDone = true;
    }
    
    private void CheckForNewCars()
    {
        CarController[] allCars = FindObjectsOfType<CarController>();
        int newCarsAdded = 0;
        
        foreach (CarController car in allCars)
        {
            // Traffic AI cars skip — minimap pe ambient traffic ke arrows nahi chahiye.
            if (car.GetComponent<TrafficAIControl>() != null) continue;

            bool alreadyHasIcon = false;
            foreach (MinimapUIIcon icon in carIcons)
            {
                if (icon != null && icon.TargetCar == car.transform)
                {
                    alreadyHasIcon = true;
                    break;
                }
            }

            if (alreadyHasIcon) continue;

            MultiplayerCarController mpCar = car.GetComponent<MultiplayerCarController>();
            AIControlBase aiControl = car.GetComponent<AIControlBase>();
            
            if (mpCar != null)
            {
                if (mpCar.IsMine && playerCar == null)
                {
                    playerCar = car.transform;
                    CreateMinimapIcon(playerCar, true);
                    newCarsAdded++;
                    Debug.Log($"MinimapSystem: Late player car detected - {car.name}");
                }
                else if (!mpCar.IsMine)
                {
                    CreateMinimapIcon(car.transform, false);
                    newCarsAdded++;
                    Debug.Log($"MinimapSystem: Late opponent car added - {car.name}");
                }
            }
            else if (aiControl != null)
            {
                CreateMinimapIcon(car.transform, false);
                newCarsAdded++;
                Debug.Log($"MinimapSystem: Late AI car added - {car.name}");
            }
        }
        
        if (newCarsAdded > 0)
        {
            Debug.Log($"MinimapSystem: Added {newCarsAdded} new cars to minimap");
        }
    }
    
    private void CreateMinimapIcon(Transform carTransform, bool isPlayer)
    {
        if (minimapDisplay == null) return;
        
        // Use the same sprite as the full map so both maps look identical
        Sprite iconSprite = GetFullMapCarIconSprite(isPlayer);
        if (iconSprite == null)
            iconSprite = isPlayer ? playerIconSprite : aiIconSprite;

        // Create UI Image for icon
        GameObject iconObj = new GameObject(isPlayer ? "PlayerIcon" : $"AIIcon_{carTransform.name}");
        iconObj.transform.SetParent(minimapDisplay.transform, false);

        UnityEngine.UI.Image iconImage = iconObj.AddComponent<UnityEngine.UI.Image>();

        // Set sprite or create default colored arrow
        if (iconSprite != null)
        {
            iconImage.sprite = iconSprite;
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
        }
        else
        {
            iconImage.color = isPlayer ? Color.green : Color.red;
            Debug.LogWarning($"No sprite assigned for {(isPlayer ? "Player" : "AI")} icon, using solid color.");
        }
        
        // Configure RectTransform
        RectTransform rectTransform = iconObj.GetComponent<RectTransform>();
        rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        
        // Add MinimapIcon component
        MinimapUIIcon minimapIcon = iconObj.AddComponent<MinimapUIIcon>();
        float rotationOffset = isPlayer ? playerIconRotationOffset : aiIconRotationOffset;
        minimapIcon.Setup(carTransform, isPlayer, rotationOffset, minimapCamera, minimapDisplay.GetComponent<RectTransform>());
        
        carIcons.Add(minimapIcon);
        if (fullMapDisplay != null)
        {
            CreateFullMapIcon(carTransform, isPlayer);
            SetFullMapIconsActive(fullMapOpen);
        }
        
        Debug.Log($"Created UI icon for {(isPlayer ? "Player" : "AI")} car: {carTransform.name}");
    }
    
    private void LateUpdate()
    {
        if (enableFullMapOnClick && Input.GetKeyDown(fullMapToggleKey))
        {
            ToggleFullMap();
        }

        if (fullMapOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            SetFullMapOpen(false);
        }

        if (fullMapOpen)
        {
            HandleFullMapTouchZoom();
        }

#if UNITY_ANDROID || UNITY_IOS
        // Throttle minimap updates on mobile for smoother performance
        minimapUpdateTimer += Time.deltaTime;
        if (minimapUpdateTimer < (1f / mobileUpdateRate))
        {
            return;
        }
        minimapUpdateTimer = 0f;
#endif
        
        if ((fullMapOpen || (followPlayer && playerCar != null)) && minimapCamera != null)
        {
            bool useOpenWorldMap = IsOpenWorldMapEnabled;
            Vector3 newPos = fullMapOpen ? GetFullMapCameraPosition() : playerCar.position;
            if (fullMapOpen && currentFullMapZoom > 0f)
            {
                minimapCamera.orthographicSize = currentFullMapZoom;
            }
            if (!fullMapOpen)
            {
                newPos.y = playerCar.position.y + (useOpenWorldMap ? openWorldCameraHeight : cameraHeight);
            }
            
#if UNITY_ANDROID || UNITY_IOS
            // Smooth camera movement on mobile to reduce jitter
            minimapCamera.transform.position = Vector3.Lerp(
                minimapCamera.transform.position, 
                newPos, 
                Time.deltaTime * 10f // Smooth follow
            );
#else
            // Direct position update on desktop (no jitter issues)
            minimapCamera.transform.position = newPos;
#endif
            
            // Rotate camera with car's Y rotation so car always appears to move "forward/up"
            float carYRotation = playerCar != null ? playerCar.eulerAngles.y : 0f;
            
#if UNITY_ANDROID || UNITY_IOS
            // Smooth rotation on mobile to reduce jitter
            Quaternion targetRotation = Quaternion.Euler(90f, fullMapOpen || (useOpenWorldMap && openWorldMapNorthUp && !minimapHeadingUp) ? 0f : carYRotation, 0f);
            minimapCamera.transform.rotation = Quaternion.Lerp(
                minimapCamera.transform.rotation,
                targetRotation,
                Time.deltaTime * 10f // Smooth rotation
            );
#else
            // Direct rotation update on desktop
            minimapCamera.transform.rotation = Quaternion.Euler(90f, fullMapOpen || (useOpenWorldMap && openWorldMapNorthUp && !minimapHeadingUp) ? 0f : carYRotation, 0f);
#endif
        }

        // Trim/rebuild the route based on the player's progress, then draw it on the small minimap
        // and as flowing chevrons on the road in the 3D world.
        UpdateRouteProgress();
        RefreshMinimapRouteOverlay();
        RefreshRouteHudDirectionIndicator();
        RefreshWorldRouteLine();
        AnimateWorldRouteLine();

        if (continuousCameraCheck && Time.time - lastCameraCheckTime > 1f)
        {
            lastCameraCheckTime = Time.time;
            ExcludeMinimapFromCameras();
        }
        
        if (continuousCarCheck && initialSetupDone && Time.time - lastCarCheckTime > 2f)
        {
            lastCarCheckTime = Time.time;
            CheckForNewCars();
        }
    }

    private void HandleFullMapTouchZoom()
    {
        if (Input.touchCount != 2)
        {
            lastPinchDistance = 0f;
            return;
        }

        Touch firstTouch = Input.GetTouch(0);
        Touch secondTouch = Input.GetTouch(1);
        float pinchDistance = Vector2.Distance(firstTouch.position, secondTouch.position);

        if (lastPinchDistance > 0f)
        {
            float pinchDelta = pinchDistance - lastPinchDistance;
            if (Mathf.Abs(pinchDelta) > 0.5f)
            {
                ZoomFullMap(pinchDelta);
            }
        }

        lastPinchDistance = pinchDistance;
    }
    
    /// <summary>
    /// Initialize minimap after cinematic ends (first-time setup)
    /// </summary>
    public void InitializeAfterCinematic()
    {
        Debug.Log("[MinimapSystem] ========== INITIALIZING AFTER CINEMATIC ==========");
        
        // Do full initialization for the first time
        InitializeMinimapSystem();
        
        Debug.Log("[MinimapSystem] ========== INITIALIZATION COMPLETE ==========");
    }
    
    /// <summary>
    /// Delayed initialization for multiplayer mode to allow car spawning
    /// </summary>
    private System.Collections.IEnumerator DelayedMultiplayerInitialization()
    {
        Debug.Log("[MinimapSystem] Starting delayed multiplayer initialization...");
        
        // Wait for GameController and player car to be available
        float maxWaitTime = 10f;
        float elapsed = 0f;
        
        while (GameController.Instance == null || GameController.PlayerCar == null)
        {
            elapsed += Time.deltaTime;
            if (elapsed > maxWaitTime)
            {
                Debug.LogWarning("[MinimapSystem] Timeout waiting for player car in multiplayer! Initializing anyway...");
                break;
            }
            yield return null;
        }
        
        // Additional small delay to ensure car is fully initialized
        yield return new WaitForSeconds(0.5f);
        
        Debug.Log("[MinimapSystem] 🌐 Player car detected in multiplayer, initializing minimap now");
        InitializeMinimapSystem();
        
        // In multiplayer, continuously check for new cars (opponents joining late)
        if (continuousCarCheck)
        {
            InvokeRepeating(nameof(CheckForNewCars), 2f, 2f);
        }
    }
    
    /// <summary>
    /// Public method to reinitialize the minimap after being disabled
    /// Call this when re-enabling the minimap UI
    /// </summary>
    public void ReinitializeMinimapDisplay()
    {
        Debug.Log("[MinimapSystem] ========== REINITIALIZING MINIMAP DISPLAY ==========");
        
        // Force enable this component first
        this.enabled = true;
        
        ApplySceneOpenWorldRouteArrowsConfig();

        // Ensure camera GameObject is active and properly configured
        if (minimapCamera != null)
        {
            minimapCamera.gameObject.SetActive(true);
            minimapCamera.enabled = true;
            minimapCamera.targetTexture = minimapRenderTexture;
            
            // Reconfigure camera settings
            bool useOpenWorldMap = IsOpenWorldMapEnabled;
            minimapCamera.orthographic = true;
            minimapCamera.orthographicSize = useOpenWorldMap ? openWorldCameraZoom : cameraZoom;
            minimapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            minimapCamera.cullingMask = useOpenWorldMap ? GetOpenWorldMapCullingMask() : minimapLayer.value;
            minimapCamera.clearFlags = CameraClearFlags.SolidColor;
            minimapCamera.backgroundColor = useOpenWorldMap ? openWorldMapBackgroundColor : new Color(0, 0, 0, 0f);
            minimapCamera.farClipPlane = useOpenWorldMap ? Mathf.Max(1000f, openWorldCameraHeight + openWorldCameraZoom * 3f) : 1000f;

            ApplyStylizedShader();

            // Force camera to render immediately
            minimapCamera.Render();
            
            Debug.Log($"[MinimapSystem] ✓ Camera re-enabled and rendered: {minimapCamera.name}");
        }
        else
        {
            Debug.LogError("[MinimapSystem] ✗ Minimap camera is NULL!");
        }
        
        // Ensure render texture is valid
        if (minimapRenderTexture != null)
        {
            if (!minimapRenderTexture.IsCreated())
            {
                minimapRenderTexture.Create();
                Debug.Log("[MinimapSystem] ✓ RenderTexture recreated");
            }
        }
        else
        {
            EnsureMinimapRenderTexture(IsOpenWorldMapEnabled ? openWorldRenderTextureSize : GetDefaultRenderTextureSize());
        }
        
        // Ensure display is showing the render texture
        if (minimapDisplay != null && minimapRenderTexture != null)
        {
            minimapDisplay.enabled = true;
            minimapDisplay.gameObject.SetActive(true);
            minimapDisplay.texture = minimapRenderTexture;
            minimapDisplay.color = Color.white;
            minimapDisplay.material = null; // Use default UI material

            if (fullMapDisplay != null)
            {
                fullMapDisplay.texture = minimapRenderTexture;
            }
            
            Debug.Log("[MinimapSystem] ✓ Display texture reassigned and enabled");
        }
        else
        {
            Debug.LogError($"[MinimapSystem] ✗ Display or RenderTexture NULL! Display: {minimapDisplay != null}, RT: {minimapRenderTexture != null}");
        }
        
        // Re-run camera exclusion to ensure minimap layer is only visible to minimap camera
        ExcludeMinimapFromCameras();
        
        // Ensure 3D objects are visible
        if (minimapRoot3D != null)
        {
            minimapRoot3D.SetActive(!IsOpenWorldMapEnabled);
            Debug.Log("[MinimapSystem] ✓ Minimap 3D root state refreshed");
        }
        
        // Re-enable all car icons
        foreach (MinimapUIIcon icon in carIcons)
        {
            if (icon != null)
            {
                icon.gameObject.SetActive(true);
                icon.enabled = true;
            }
        }
        Debug.Log($"[MinimapSystem] ✓ Re-enabled {carIcons.Count} car icons");
        
        // Start delayed reinitialization coroutine for additional checks
        StartCoroutine(DelayedReinitialize());
        
        Debug.Log("[MinimapSystem] ========== REINITIALIZATION COMPLETE ==========");
    }
    
    /// <summary>
    /// Delayed reinitialization to ensure everything is properly set up
    /// </summary>
    private System.Collections.IEnumerator DelayedReinitialize()
    {
        // Wait a few frames for everything to settle
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        
        // Force another camera render
        if (minimapCamera != null)
        {
            minimapCamera.Render();
            Debug.Log("[MinimapSystem] ✓ Delayed camera render complete");
        }
        
        // Re-check camera exclusions
        yield return new WaitForSeconds(0.2f);
        ExcludeMinimapFromCameras();
        
        // Final render
        yield return new WaitForSeconds(0.1f);
        if (minimapCamera != null)
        {
            minimapCamera.Render();
            Debug.Log("[MinimapSystem] ✓ Final delayed camera render complete");
        }
    }
    
    public void AddCarToMinimap(Transform carTransform, bool isPlayer)
    {
        CreateMinimapIcon(carTransform, isPlayer);
    }
    
    public void SetZoom(float zoom)
    {
        if (IsOpenWorldMapEnabled)
        {
            openWorldCameraZoom = zoom;
        }
        else
        {
            cameraZoom = zoom;
        }

        if (minimapCamera != null)
        {
            minimapCamera.orthographicSize = zoom;
        }
    }
    
    /// <summary>
    /// Apply circular mask to make minimap round instead of square
    /// </summary>
    private void ApplyCircularMask()
    {
        if (minimapDisplay == null)
        {
            Debug.LogWarning("MinimapSystem: Cannot apply circular mask - minimapDisplay is null");
            return;
        }
        
        // Create circular mask material with shader
        Material circleMaskMaterial = new Material(Shader.Find("UI/Default"));
        
        // Try to create custom shader for circular mask
        Shader circleShader = Shader.Find("UI/CircleMask");
        if (circleShader == null)
        {
            // Fallback: Use UnityEngine.UI.Mask component
            GameObject maskObj = minimapDisplay.transform.parent?.gameObject;
            if (maskObj != null)
            {
                // Add Mask component if not exists
                Mask mask = maskObj.GetComponent<Mask>();
                if (mask == null)
                {
                    mask = maskObj.AddComponent<Mask>();
                    mask.showMaskGraphic = false;
                }
                
                // Add circular image for mask
                UnityEngine.UI.Image maskImage = maskObj.GetComponent<UnityEngine.UI.Image>();
                if (maskImage != null)
                {
                    // Try to load circle sprite
                    Sprite circleSprite = Resources.Load<Sprite>("UI/Circle");
                    if (circleSprite == null)
                    {
                        // Create circle sprite programmatically
                        circleSprite = CreateCircleSprite();
                    }
                    
                    if (circleSprite != null)
                    {
                        maskImage.sprite = circleSprite;
                        maskImage.type = Image.Type.Simple;
                        Debug.Log("✓ Circular mask applied to minimap!");
                    }
                }
            }
        }
        else
        {
            minimapDisplay.material = new Material(circleShader);
            Debug.Log("✓ Circular shader applied to minimap!");
        }
    }
    
    /// <summary>
    /// Create a circular sprite programmatically
    /// </summary>
    private Sprite CreateCircleSprite()
    {
        int size = 256;
        Texture2D circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        
        Vector2 center = new Vector2(size / 2f, size / 2f);
        float radius = size / 2f;
        
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                Color color = distance <= radius ? Color.white : Color.clear;
                circleTexture.SetPixel(x, y, color);
            }
        }
        
        circleTexture.Apply();
        return Sprite.Create(circleTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private Sprite CreateTriangleSprite()
    {
        int size = 64;
        Texture2D triangleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 top = new Vector2(size * 0.5f, size * 0.86f);
        Vector2 left = new Vector2(size * 0.18f, size * 0.18f);
        Vector2 right = new Vector2(size * 0.82f, size * 0.18f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                bool inside = PointInTriangle(p, top, left, right);
                triangleTexture.SetPixel(x, y, inside ? Color.white : Color.clear);
            }
        }

        triangleTexture.Apply();
        return Sprite.Create(triangleTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = TriangleSign(p, a, b);
        float d2 = TriangleSign(p, b, c);
        float d3 = TriangleSign(p, c, a);
        bool hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
        bool hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(hasNegative && hasPositive);
    }

    private float TriangleSign(Vector2 p1, Vector2 p2, Vector2 p3)
    {
        return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
    }
    
    /// <summary>
    /// Create circular border around minimap
    /// </summary>
    private void CreateCircularBorder()
    {
        if (minimapDisplay == null) return;
        
        // Create border GameObject
        GameObject borderObj = new GameObject("MinimapBorder");
        borderObj.transform.SetParent(minimapDisplay.transform.parent, false);
        
        // Add Image component
        UnityEngine.UI.Image borderImage = borderObj.AddComponent<UnityEngine.UI.Image>();
        
        // Create border sprite (ring shape)
        borderImage.sprite = CreateBorderSprite();
        borderImage.color = borderColor;
        borderImage.type = Image.Type.Simple;
        borderImage.raycastTarget = false;
        
        // Match size of minimap
        RectTransform borderRect = borderObj.GetComponent<RectTransform>();
        RectTransform displayRect = minimapDisplay.GetComponent<RectTransform>();
        
        borderRect.anchorMin = displayRect.anchorMin;
        borderRect.anchorMax = displayRect.anchorMax;
        borderRect.pivot = displayRect.pivot;
        borderRect.anchoredPosition = displayRect.anchoredPosition;
        borderRect.sizeDelta = displayRect.sizeDelta;
        
        // Move border on top of minimap
        borderObj.transform.SetAsLastSibling();
        
        Debug.Log($"✓ Circular border created! Color: {borderColor}, Thickness: {borderThickness}px");
    }
    
    /// <summary>
    /// Create circular border sprite (ring shape)
    /// </summary>
    private Sprite CreateBorderSprite()
    {
        int size = 256;
        Texture2D borderTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        
        Vector2 center = new Vector2(size / 2f, size / 2f);
        float outerRadius = size / 2f;
        float innerRadius = outerRadius - (borderThickness * (size / 200f)); // Scale thickness
        
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                
                // Create ring: visible between inner and outer radius
                if (distance <= outerRadius && distance >= innerRadius)
                {
                    // Smooth edges with anti-aliasing
                    float alpha = 1f;
                    if (distance > outerRadius - 1f)
                    {
                        alpha = outerRadius - distance;
                    }
                    else if (distance < innerRadius + 1f)
                    {
                        alpha = distance - innerRadius;
                    }
                    borderTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
                else
                {
                    borderTexture.SetPixel(x, y, Color.clear);
                }
            }
        }
        
        borderTexture.Apply();
        return Sprite.Create(borderTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
    
    private int LayerFromMask(LayerMask mask)
    {
        int layerNumber = 0;
        int layer = mask.value;
        while (layer > 1)
        {
            layer = layer >> 1;
            layerNumber++;
        }
        return layerNumber;
    }
    
    private void OnDestroy()
    {
        SetTerrainFoliageVisibleForFullMap(true);
        SetMapClutterRenderersVisibleForFullMap(true);

        if (ownsMinimapRenderTexture && minimapRenderTexture != null)
        {
            minimapRenderTexture.Release();
        }

        if (worldRouteMaterial != null)
        {
            if (worldRouteMaterial.mainTexture != null)
            {
                Destroy(worldRouteMaterial.mainTexture);
            }
            Destroy(worldRouteMaterial);
        }
    }
}

/// <summary>
/// Helper class to make UI car icons follow their respective cars on the minimap
/// </summary>
public class MinimapUIIcon : MonoBehaviour
{
    private Transform targetCar;
    private bool isPlayer;
    private float rotationOffset = 0f;
    private Camera minimapCamera;
    private RectTransform minimapRect;
    private RectTransform iconRect;
    
    public Transform TargetCar => targetCar;
    public bool IsPlayer => isPlayer;
    // When false, the icon snaps directly to its world position each frame (no smoothing). Used on
    // the full map so the icon stays rigidly glued to the map while panning, instead of swimming/lagging.
    public bool SmoothPosition = true;

    public void Setup(Transform car, bool player, float rotOffset, Camera mapCamera, RectTransform mapRect)
    {
        targetCar = car;
        isPlayer = player;
        rotationOffset = rotOffset;
        minimapCamera = mapCamera;
        minimapRect = mapRect;
        iconRect = GetComponent<RectTransform>();
    }

    /// <summary>
    /// Instantly pin the icon to its world position for the current camera (no smoothing). Called
    /// when the full map pans/zooms so the icon can't lag behind a fast drag.
    /// </summary>
    public void ForceSyncToMap()
    {
        if (targetCar == null || minimapCamera == null || minimapRect == null || iconRect == null)
        {
            return;
        }

        Vector3 viewportPos = minimapCamera.WorldToViewportPoint(targetCar.position);
        Vector2 minimapSize = minimapRect.rect.size;
        iconRect.anchoredPosition = new Vector2(
            (viewportPos.x - 0.5f) * minimapSize.x,
            (viewportPos.y - 0.5f) * minimapSize.y);

        float relativeRotation = targetCar.eulerAngles.y - minimapCamera.transform.eulerAngles.y;
        iconRect.rotation = Quaternion.Euler(0f, 0f, -relativeRotation + rotationOffset);
    }

    private void LateUpdate()
    {
        if (targetCar != null && minimapCamera != null && minimapRect != null)
        {
            // Convert world position to viewport position (0-1 range)
            Vector3 worldPos = targetCar.position;
            Vector3 viewportPos = minimapCamera.WorldToViewportPoint(worldPos);
            
            // Convert viewport to minimap rect position
            Vector2 minimapSize = minimapRect.rect.size;
            Vector2 targetIconPos = new Vector2(
                (viewportPos.x - 0.5f) * minimapSize.x,
                (viewportPos.y - 0.5f) * minimapSize.y
            );
            
#if UNITY_ANDROID || UNITY_IOS
            if (SmoothPosition)
            {
                // Smooth icon position on mobile to reduce jitter
                iconRect.anchoredPosition = Vector2.Lerp(
                    iconRect.anchoredPosition,
                    targetIconPos,
                    Time.deltaTime * 12f // Smooth movement
                );
            }
            else
            {
                // Full map: snap directly so the icon stays glued to the map while panning.
                iconRect.anchoredPosition = targetIconPos;
            }
#else
            // Direct position update on desktop
            iconRect.anchoredPosition = targetIconPos;
#endif
            
            // Rotate icon based on car direction
            float carRotation = targetCar.eulerAngles.y;
            float cameraRotation = minimapCamera.transform.eulerAngles.y;
            float relativeRotation = carRotation - cameraRotation;
            
            Quaternion targetIconRotation = Quaternion.Euler(0, 0, -relativeRotation + rotationOffset);
            
#if UNITY_ANDROID || UNITY_IOS
            // Smooth icon rotation on mobile to reduce jitter
            iconRect.rotation = Quaternion.Lerp(
                iconRect.rotation,
                targetIconRotation,
                Time.deltaTime * 12f // Smooth rotation
            );
#else
            // Direct rotation update on desktop
            iconRect.rotation = targetIconRotation;
#endif
        }
        else if (targetCar == null)
        {
            Destroy(gameObject);
        }
    }
}

public class MinimapClickHandler : MonoBehaviour, IPointerClickHandler
{
    private MinimapSystem minimapSystem;

    public void Setup(MinimapSystem system)
    {
        minimapSystem = system;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (minimapSystem != null)
        {
            minimapSystem.ToggleFullMap();
        }
    }
}

public class FullMapInputHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler, IPointerClickHandler
{
    private MinimapSystem minimapSystem;
    private RectTransform mapRect;
    private bool dragged;

    public void Setup(MinimapSystem system, RectTransform rectTransform)
    {
        minimapSystem = system;
        mapRect = rectTransform;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        dragged = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.delta.sqrMagnitude > 1f)
        {
            dragged = true;
        }

        if (minimapSystem != null)
        {
            minimapSystem.PanFullMap(eventData.delta, mapRect);
        }
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (minimapSystem != null)
        {
            minimapSystem.ZoomFullMap(eventData.scrollDelta.y);
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!dragged && minimapSystem != null)
        {
            minimapSystem.SetFullMapRouteDestination(eventData, mapRect);
        }

        dragged = false;
    }
}

public class FullMapClearRouteHandler : MonoBehaviour, IPointerClickHandler
{
    private MinimapSystem minimapSystem;

    public void Setup(MinimapSystem system)
    {
        minimapSystem = system;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (minimapSystem != null)
        {
            minimapSystem.ClearFullMapRoute();
        }
    }
}

public class FullMapBuildRouteHandler : MonoBehaviour, IPointerClickHandler
{
    private MinimapSystem minimapSystem;

    public void Setup(MinimapSystem system)
    {
        minimapSystem = system;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (minimapSystem != null)
        {
            minimapSystem.BuildFullMapRouteFromCrosshair();
        }
    }
}

public class FullMapCloseHandler : MonoBehaviour, IPointerClickHandler
{
    private MinimapSystem minimapSystem;

    public void Setup(MinimapSystem system)
    {
        minimapSystem = system;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (minimapSystem != null)
        {
            minimapSystem.SetFullMapOpen(false);
        }
    }
}
