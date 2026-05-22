using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(AudioSource))]
public class RaceOpponentAI : MonoBehaviour
{
    [Header("Track Waypoints")]
    public Transform[] waypoints;

    [Header("Driving Settings")]
    public float maxSpeed = 60f;
    public float accelerationForce = 100f;
    public float turnTorque = 50f;
    public float lookAheadDistance = 15f;
    public float groundOffset = 0.25f;

    [Header("Track Alignment / Obstacle Avoidance")]
    public LayerMask groundLayer;
    public float groundRayDistance = 3f;
    public float trackCenterPull = 2f;
    public float sideRayLength = 3f;
    public float lateralVelocityDamp = 0.9f;
    public float angularVelocityDamp = 0.95f;

    [Header("Overtake System")]
    public LayerMask carLayer;
    public float detectDistance = 10f;
    public float overtakeOffset = 3f;
    public float overtakeCooldown = 3f;
    private float overtakeTimer = 0f;
    private int overtakeDirection = 0;
    private bool isOvertaking = false;
    private float overtakeSteerMultiplier = 1.5f;

    [Header("Stuck Handling")]
    public float stuckCheckTime = 2f;
    public float minMoveSpeed = 2f;
    public float teleportHeightOffset = 0.5f;

    [Header("Out of Track Detection")]
    public float maxTrackDistance = 25f;

    [Header("Audio Settings")]
    public AudioSource engineAudio;
    public float engineStartThreshold = 2f; // Start sound when above this speed

    private Rigidbody rb;
    private int currentIndex = 0;
    private int lastPassedIndex = 0;
    private float stuckTimer = 0f;
    private bool isAudioPlaying = false;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // Auto assign AudioSource if missing
        if (engineAudio == null)
            engineAudio = GetComponent<AudioSource>();

        if (engineAudio != null)
        {
            engineAudio.loop = true;
            engineAudio.playOnAwake = false;
        }

        if (waypoints.Length < 2)
        {
            Debug.LogError("RaceOpponentAI requires at least 2 waypoints.");
            enabled = false;
        }
    }

    void FixedUpdate()
    {
        // ✅ Wait for race start
        if (!RaceCountdown.raceStarted) return;

        if (waypoints.Length < 2) return;

        Vector3 targetPos = GetLookAheadTarget();

        // Overtake Detection
        DetectAndOvertake(ref targetPos);

        AvoidSideObstacles(ref targetPos);
        AlignWithGround();

        if (!isOvertaking)
            ApplySteering(targetPos);

        ApplyAcceleration();
        DampVelocity();
        CheckIfStuck();
        CheckOutOfTrack();
        HandleEngineAudio(); // <-- NEW METHOD CALL

        if (overtakeTimer > 0f)
            overtakeTimer -= Time.fixedDeltaTime;
    }

    Vector3 GetLookAheadTarget()
    {
        Transform wp = waypoints[currentIndex];
        Transform nextWP = waypoints[(currentIndex + 1) % waypoints.Length];

        Vector3 dir = (nextWP.position - wp.position).normalized;
        Vector3 middlePos = Vector3.Lerp(wp.position, nextWP.position, 0.5f);
        Vector3 target = middlePos + dir * lookAheadDistance;
        target.y = transform.position.y;

        Vector3 toNext = (nextWP.position - transform.position).WithY(0);
        Vector3 toWP = (wp.position - transform.position).WithY(0);
        if (Vector3.Dot(toNext, toWP) < 0)
        {
            lastPassedIndex = currentIndex;
            currentIndex = (currentIndex + 1) % waypoints.Length;
        }

        return target;
    }

    void DetectAndOvertake(ref Vector3 target)
    {
        RaycastHit hit;
        Vector3 origin = transform.position + Vector3.up * 0.5f;

        if (Physics.Raycast(origin, transform.forward, out hit, detectDistance, carLayer))
        {
            if (!isOvertaking && overtakeTimer <= 0f)
            {
                overtakeDirection = Random.value > 0.5f ? 1 : -1;
                isOvertaking = true;
                overtakeTimer = overtakeCooldown;
            }

            target += transform.right * overtakeDirection * overtakeOffset;

            Vector3 desiredDir = (target - transform.position).WithY(0).normalized;
            float angle = Vector3.SignedAngle(transform.forward, desiredDir, Vector3.up);
            rb.AddTorque(Vector3.up * angle * turnTorque * overtakeSteerMultiplier * Time.fixedDeltaTime);
        }
        else
        {
            isOvertaking = false;
        }
    }

    void AvoidSideObstacles(ref Vector3 target)
    {
        RaycastHit hit;

        if (Physics.Raycast(transform.position, -transform.right, out hit, sideRayLength))
            target += transform.right * trackCenterPull;

        if (Physics.Raycast(transform.position, transform.right, out hit, sideRayLength))
            target += -transform.right * trackCenterPull;
    }

    void ApplySteering(Vector3 target)
    {
        Vector3 desiredDir = (target - transform.position).WithY(0).normalized;
        float angle = Vector3.SignedAngle(transform.forward, desiredDir, Vector3.up);
        rb.AddTorque(Vector3.up * angle * turnTorque * Time.fixedDeltaTime);
    }

    void ApplyAcceleration()
    {
        float forwardVel = Vector3.Dot(rb.velocity, transform.forward);

        if (forwardVel < maxSpeed)
            rb.AddForce(transform.forward * accelerationForce * Time.fixedDeltaTime, ForceMode.VelocityChange);
    }

    void DampVelocity()
    {
        Vector3 lateral = Vector3.Project(rb.velocity, transform.right);
        rb.velocity -= lateral * (1f - lateralVelocityDamp);
        rb.angularVelocity *= angularVelocityDamp;
    }

    void AlignWithGround()
    {
        RaycastHit hit;
        if (Physics.Raycast(transform.position + Vector3.up, Vector3.down, out hit, groundRayDistance, groundLayer))
        {
            Vector3 pos = transform.position;
            pos.y = Mathf.Lerp(pos.y, hit.point.y + groundOffset, Time.fixedDeltaTime * 5f);
            transform.position = pos;

            Quaternion groundRot = Quaternion.FromToRotation(transform.up, hit.normal) * transform.rotation;
            transform.rotation = Quaternion.Slerp(transform.rotation, groundRot, Time.fixedDeltaTime * 5f);
        }
    }

    void CheckIfStuck()
    {
        float speed = rb.velocity.magnitude;

        if (speed < minMoveSpeed)
            stuckTimer += Time.fixedDeltaTime;
        else
            stuckTimer = 0f;

        if (stuckTimer > stuckCheckTime)
        {
            TeleportToLastWaypoint();
            stuckTimer = 0f;
        }
    }

    void CheckOutOfTrack()
    {
        float closestDistance = float.MaxValue;

        for (int i = 0; i < waypoints.Length - 1; i++)
        {
            Vector3 a = waypoints[i].position;
            Vector3 b = waypoints[i + 1].position;
            Vector3 closestPoint = ClosestPointOnLineSegment(a, b, transform.position);
            float distance = Vector3.Distance(transform.position, closestPoint);

            if (distance < closestDistance)
                closestDistance = distance;
        }

        if (closestDistance > maxTrackDistance)
        {
            Debug.Log($"{name} went off track! Respawning at last passed waypoint.");
            TeleportToLastWaypoint();
        }
    }

    Vector3 ClosestPointOnLineSegment(Vector3 a, Vector3 b, Vector3 point)
    {
        Vector3 ab = b - a;
        float t = Vector3.Dot(point - a, ab) / ab.sqrMagnitude;
        t = Mathf.Clamp01(t);
        return a + ab * t;
    }

    void TeleportToLastWaypoint()
    {
        if (waypoints == null || waypoints.Length < 2) return;

        Transform lastWP = waypoints[lastPassedIndex];
        Transform nextWP = waypoints[(lastPassedIndex + 1) % waypoints.Length];

        Vector3 forwardDir = (nextWP.position - lastWP.position).WithY(0).normalized;
        Vector3 newPos = lastWP.position + Vector3.up * teleportHeightOffset;

        rb.position = newPos;
        rb.rotation = Quaternion.LookRotation(forwardDir, Vector3.up);
        rb.velocity = forwardDir * (maxSpeed * 0.5f);
        rb.angularVelocity = Vector3.zero;
    }

    // ✅ New Audio Logic
    void HandleEngineAudio()
    {
        if (engineAudio == null) return;

        float speed = rb.velocity.magnitude;

        // Start audio when moving
        if (speed > engineStartThreshold && !isAudioPlaying)
        {
            engineAudio.Play();
            isAudioPlaying = true;
        }

        // Stop when fully stopped
        if (speed < 0.5f && isAudioPlaying)
        {
            engineAudio.Stop();
            isAudioPlaying = false;
        }
    }

    void OnDrawGizmos()
    {
        if (waypoints == null || waypoints.Length == 0) return;
        Gizmos.color = Color.yellow;
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null) continue;
            Gizmos.DrawWireSphere(waypoints[i].position, 1f);
            if (i + 1 < waypoints.Length && waypoints[i + 1] != null)
                Gizmos.DrawLine(waypoints[i].position, waypoints[i + 1].position);
        }

        Gizmos.color = Color.red;
        if (Application.isPlaying)
            Gizmos.DrawRay(transform.position + Vector3.up * 0.5f, transform.forward * detectDistance);
    }
}

public static class Vector3Extensions
{
    public static Vector3 WithY(this Vector3 v, float y)
    {
        return new Vector3(v.x, y, v.z);
    }
}
