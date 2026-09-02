using UnityEngine;

/// <summary>
/// Racing-game style wall deflection (Asphalt / Forza behaviour).
///
/// Problem without this:
///   Car hits a wall head-on → stops dead even with a slippery physics material,
///   because PhysicsMaterial friction only affects tangential movement.
///   When the car goes perfectly perpendicular into a wall there is no tangential
///   component, so nothing to "slide" — the car just rebounds or halts.
///
/// Solution:
///   When a head-on wall impact is detected, we decompose the car's velocity into:
///     • Tangent  = component PARALLEL to the wall  (the "slide" direction)
///     • Normal   = component PERPENDICULAR to wall  (the impact direction)
///   We keep most of the tangent speed (WallSlideSpeedRetention) and add a
///   tiny bounce away from the wall (WallBounce) to prevent re-penetration.
///   Result: the car feels like it glances off the wall and keeps moving.
///
/// Setup:
///   CarController automatically adds this component — no manual setup needed.
///   Tune the values below in the Inspector on any car prefab if required.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class WallDeflectionHandler : MonoBehaviour
{
    // ─────────────────────────────── INSPECTOR ────────────────────────────────

    [Header("Wall Detection")]

    [Tooltip("Only objects with this Unity Tag will trigger deflection. " +
             "Tag your track barriers/walls with this tag in the Inspector.")]
    [SerializeField] string WallTag = "Wall";

    [Tooltip("If the collision normal points MORE upward than this value the surface is treated as ground " +
             "(or a ramp) and deflection is skipped. Keep 0.4 for most tracks.")]
    [Range(0f, 1f)]
    [SerializeField] float MaxWallUpDot = 0.4f;

    [Header("Deflection Settings")]

    [Tooltip("Minimum car speed (m/s) before deflection is applied. " +
             "Prevents twitchy behaviour when nudging walls at a slow speed.")]
    [SerializeField] float MinSpeedToDeflect = 1.5f;

    [Tooltip("How head-on the impact must be before deflection kicks in.\n" +
             "0 = any collision angle (even grazes), 1 = only perfectly perpendicular hits.\n" +
             "0.25 is a good starting point — covers everything from ~75° to 90°.")]
    [Range(0f, 1f)]
    [SerializeField] float HeadOnThreshold = 0.25f;

    [Tooltip("Fraction of speed preserved as the car slides along the wall after impact.\n" +
             "0.7 = 70% speed kept. Higher = faster sliding; lower = more friction loss.")]
    [Range(0f, 1f)]
    [SerializeField] float WallSlideSpeedRetention = 0.70f;

    [Tooltip("A small outward push (fraction of incoming speed) away from the wall after impact.\n" +
             "Prevents the car from immediately re-penetrating. Keep small: 0.05–0.15.")]
    [Range(0f, 0.5f)]
    [SerializeField] float WallBounce = 0.08f;
    [Tooltip("Minimum exit speed as a fraction of incoming speed after any wall impact.\n" +
             "Guarantees the car always has SOME velocity after hitting a wall.\n" +
             "0.3 = car always leaves with at least 30% of its original speed.")]
    [Range(0f, 1f)]
    [SerializeField] float MinExitSpeedFraction = 0.30f;

    [Header("Anti-Stuck (OnCollisionStay)")]

    [Tooltip("If car speed drops below this (m/s) while touching a wall it is considered stuck.\n" +
             "A continuous escape force will be applied until it breaks free.")]
    [SerializeField] float StuckSpeedThreshold = 6f;

    [Tooltip("Continuous acceleration (m/s\u00b2) applied along the wall when the car is stuck.\n" +
             "8\u201315 works well for most car masses.")]
    [SerializeField] float StuckEscapeForce = 18f;

    [Tooltip("Rotational acceleration (rad/s\u00b2) applied to yaw the car nose AWAY from the wall.\n" +
             "This makes engine thrust redirect along the wall so even full-acceleration beginners slide free.\n" +
             "5\u201312 is a good range.")]
    [SerializeField] float WallAlignTorque = 15f;

    [Header("Anti-Climb")]

    [Tooltip("Continuous downward acceleration (m/s^2) applied while touching a wall. " +
             "Prevents wheels from riding up the wall surface. 15-30 works well.")]
    [SerializeField] float AntiClimbDownForce = 10f;

    [Tooltip("Maximum upward velocity (m/s) allowed during ANY collision. " +
             "Any vertical velocity above this is killed instantly so the car can't be launched into the air.")]
    [SerializeField] float MaxUpwardVelocityOnImpact = 0f;

    [Tooltip("Maximum angular velocity (rad/s) allowed during any collision. " +
             "Prevents the car from tumbling/flipping wildly after impacts. 5-8 is a good range.")]
    [SerializeField] float MaxAngularVelocityOnImpact = 6f;

    [Tooltip("Seconds after a wall hit during which upward velocity is continuously suppressed. " +
             "Stops the car from floating/flying through the air after a wall impact. 0.4-0.8 works well.")]
    [SerializeField] float PostHitSuppressionTime = 0.5f;

    [Tooltip("Light continuous downward acceleration for side-bump car-to-car contact. " +
             "Keeps cars from launching slightly without making them stick on side bumps.")]
    [SerializeField] float CarToCarDownForce = 12f;

    [Tooltip("Strong downward acceleration applied when this car's contact with another car points UPWARD " +
             "(i.e. this car is climbing/sitting on top of another). Should be high (40-80).")]
    [SerializeField] float CarOnCarClimbDownForce = 60f;

    [Tooltip("Contact-normal Y threshold above which a car-to-car contact is treated as 'climbing on top'. " +
             "0.4 = roughly 24° upward tilt. Lower = more aggressive climb detection.")]
    [Range(0f, 1f)]
    [SerializeField] float CarClimbNormalThreshold = 0.4f;

    [Header("Powerup Grace")]

    [Tooltip("Seconds after a powerup hit during which ALL anti-launch and downforce behaviour is bypassed. " +
             "Without this, missiles/shockwave/mines can't throw a car into the air if it's touching a wall " +
             "or another car (the downforce instantly kills the upward impulse). 1.0–1.8 works well.")]
    [SerializeField] float PowerUpGraceTime = 1.5f;
    // ──────────────────────────────── RUNTIME ─────────────────────────────────

    Rigidbody rb;
    float postHitTimer = 0f;
    float powerUpGraceTimer = 0f;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    /// <summary>
    /// Powerups (missiles, shockwave, mine, etc.) call this right before applying
    /// their impulse so this handler stops fighting the launch for a short window.
    /// Without this, AntiClimbDownForce / post-hit Y-cap / car-to-car downforce
    /// would instantly kill the upward velocity that the powerup just imparted
    /// whenever the target car happened to be touching a wall or another car.
    /// </summary>
    public void NotifyPowerUpHit(float duration = -1f)
    {
        float d = duration > 0f ? duration : PowerUpGraceTime;
        if (d > powerUpGraceTimer) powerUpGraceTimer = d;
        // Wipe any active wall-post-hit suppression so it doesn't squash the launch.
        postHitTimer = 0f;
    }

    void FixedUpdate()
    {
        if (rb == null) return;

        // ── Powerup grace ───────────────────────────────────────────────────
        // While a powerup launch is in progress, skip ALL downforce / Y-cap
        // behaviour so the car can actually fly.
        if (powerUpGraceTimer > 0f)
        {
            powerUpGraceTimer -= Time.fixedDeltaTime;
            return;
        }

        // ── Post-hit suppression ────────────────────────────────────────────
        // For a brief window after any wall impact, continuously kill upward
        // velocity. This stops the car from "floating" through the air after
        // being launched by a collision impulse.
        if (postHitTimer > 0f)
        {
            postHitTimer -= Time.fixedDeltaTime;
            if (rb.velocity.y > 0f)
            {
                Vector3 v = rb.velocity;
                v.y = 0f;
                rb.velocity = v;
            }
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if (rb == null) return;

        // Wall-only handler. Car-to-car collisions are left to normal physics
        // so AI cars don't get pinned/stuck after bumping into each other.
        if (!collision.gameObject.CompareTag(WallTag))
            return;

        // Powerup grace: let the launch impulse fly — no caps, no deflection.
        if (powerUpGraceTimer > 0f) return;

        // ── Anti-launch guard (walls only) ──────────────────────────────────
        if (rb.velocity.y > MaxUpwardVelocityOnImpact)
        {
            Vector3 v = rb.velocity;
            v.y = MaxUpwardVelocityOnImpact;
            rb.velocity = v;
        }

        postHitTimer = PostHitSuppressionTime;

        if (rb.angularVelocity.magnitude > MaxAngularVelocityOnImpact)
            rb.angularVelocity = rb.angularVelocity.normalized * MaxAngularVelocityOnImpact;

        // ── Minimum speed check ─────────────────────────────────────────────
        if (rb.velocity.magnitude < MinSpeedToDeflect)
            return;

        ContactPoint contact = collision.contacts[0];
        Vector3 wallNormal   = contact.normal;   // Points AWAY from the wall, toward the car

        // ── Ground / ramp check ─────────────────────────────────────────────
        // A wall's normal is mostly horizontal; a ground/ramp normal points upward.
        // Skip deflection if the surface is more "floor" than "wall".
        if (Vector3.Dot(wallNormal, Vector3.up) > MaxWallUpDot)
            return;

        // ── Head-on impact check ────────────────────────────────────────────
        // impactDot: 1.0 = car is driving perfectly into the wall (90° = head-on)
        //            0.0 = car is moving perfectly parallel to the wall (graze)
        // Side grazes are handled naturally by physics/friction — we only need
        // to intervene for impacts that have a significant normal component.
        float impactDot = Vector3.Dot(-rb.velocity.normalized, wallNormal);
        if (impactDot < HeadOnThreshold)
            return;

        // ── Apply wall deflection ───────────────────────────────────────────
        float   incomingSpeed   = rb.velocity.magnitude;

        // Tangent velocity = the part running ALONG the wall surface.
        Vector3 tangentVelocity = Vector3.ProjectOnPlane(rb.velocity, wallNormal);

        // ── Dead-on perpendicular fallback ──────────────────────────────────
        // If the car drives nearly straight into the wall, tangentVelocity ≈ 0.
        // Without this, the car stops dead. We use the car's forward direction
        // projected onto the wall surface as the slide direction instead.
        if (tangentVelocity.magnitude < incomingSpeed * 0.15f)
        {
            Vector3 forwardAlongWall = Vector3.ProjectOnPlane(transform.forward, wallNormal);
            if (forwardAlongWall.sqrMagnitude > 0.001f)
                tangentVelocity = forwardAlongWall.normalized * (incomingSpeed * 0.15f);
        }

        Vector3 newVelocity = tangentVelocity * WallSlideSpeedRetention
                            + wallNormal     * (incomingSpeed * WallBounce);

        // ── Minimum exit speed guarantee ────────────────────────────────────
        // Ensures car always leaves the wall with meaningful velocity
        // even in corner traps or near-perpendicular impacts.
        float minExit = incomingSpeed * MinExitSpeedFraction;
        if (newVelocity.magnitude < minExit)
            newVelocity = newVelocity.normalized * minExit;

        rb.velocity = newVelocity;
    }

    void OnCollisionStay(Collision collision)
    {
        if (rb == null) return;

        // Powerup grace: skip ALL downforce while a launch is in progress,
        // whether the contact is wall or car. This is the main reason a car
        // touching a wall/another car couldn't be thrown into the air by a
        // powerup — the per-frame downforce was instantly cancelling the lift.
        if (powerUpGraceTimer > 0f) return;

        bool isWall = collision.gameObject.CompareTag(WallTag);

        // Car-to-car: gentle on side bumps, aggressive when climbing on top.
        // Side bumps preserve normal physics so AI doesn't get pinned.
        if (!isWall)
        {
            bool isOtherCar = collision.rigidbody != null && !collision.rigidbody.isKinematic;
            if (isOtherCar)
            {
                // Find the most upward-pointing contact normal. If this car has
                // a wheel/body resting on top of another car the contact normal
                // will point UPWARD (toward this car). That's a climb event.
                float maxNormalY = -1f;
                for (int i = 0; i < collision.contactCount; i++)
                {
                    float ny = collision.GetContact(i).normal.y;
                    if (ny > maxNormalY) maxNormalY = ny;
                }

                bool isClimbing = maxNormalY > CarClimbNormalThreshold;

                if (isClimbing)
                {
                    // Hard climb-prevention: strong downforce + kill upward Y velocity.
                    rb.AddForce(Vector3.down * CarOnCarClimbDownForce, ForceMode.Acceleration);
                    if (rb.velocity.y > 0f)
                    {
                        Vector3 v = rb.velocity;
                        v.y = 0f;
                        rb.velocity = v;
                    }
                }
                else if (CarToCarDownForce > 0f)
                {
                    // Side bump: gentle downforce + soft Y cap so cars don't pop up.
                    rb.AddForce(Vector3.down * CarToCarDownForce, ForceMode.Acceleration);
                    const float maxBumpY = 1f;
                    if (rb.velocity.y > maxBumpY)
                    {
                        Vector3 v = rb.velocity;
                        v.y = maxBumpY;
                        rb.velocity = v;
                    }
                }
            }
            return;
        }

        ContactPoint contact = collision.contacts[0];
        Vector3 wallNormal   = contact.normal;

        // Skip if the surface is more "floor" than "wall".
        if (Vector3.Dot(wallNormal, Vector3.up) > MaxWallUpDot) return;

        // ── Anti-climb: continuous downward push ────────────────────────────
        rb.AddForce(Vector3.down * AntiClimbDownForce, ForceMode.Acceleration);

        // Hard-cap upward velocity every physics step.
        if (rb.velocity.y > 0f)
        {
            Vector3 v = rb.velocity;
            v.y = 0f;
            rb.velocity = v;
        }

        postHitTimer = PostHitSuppressionTime;

        // ── Nose-rotation assist ────────────────────────────────────────────
        // If the car's forward is pointing INTO the wall, the engine keeps pushing
        // the car against it no matter how much escape force we apply.
        // We apply a yaw torque to rotate the nose along the wall surface so
        // the engine thrust naturally redirects into the slide direction.
        float noseDot = Vector3.Dot(transform.forward, -wallNormal); // 1 = dead-on head-on
        if (noseDot > 0.15f)
        {
            // Desired forward = car's current forward projected onto wall plane.
            Vector3 slideDir = Vector3.ProjectOnPlane(transform.forward, wallNormal);
            if (slideDir.sqrMagnitude < 0.01f)
            {
                // Perfectly perpendicular: use wall tangent most aligned to car's right.
                slideDir = Vector3.Cross(wallNormal, transform.up);
            }
            slideDir = slideDir.normalized;

            // Torque axis = shortest rotation from current forward to slideDir.
            Vector3 torqueAxis = Vector3.Cross(transform.forward, slideDir);
            // Scale by noseDot so torque fades out as the car aligns with the wall.
            rb.AddTorque(torqueAxis * WallAlignTorque * noseDot, ForceMode.Acceleration);
        }

        // ── Low-speed escape force (as before) ─────────────────────────────
        if (rb.velocity.magnitude >= StuckSpeedThreshold) return;

        Vector3 forwardAlongWall = Vector3.ProjectOnPlane(transform.forward, wallNormal);
        if (forwardAlongWall.sqrMagnitude > 0.001f)
            rb.AddForce(forwardAlongWall.normalized * StuckEscapeForce, ForceMode.Acceleration);

        // Gentle push away from wall to stop it sinking in.
        rb.AddForce(wallNormal * (StuckEscapeForce * 0.25f), ForceMode.Acceleration);
    }
}
