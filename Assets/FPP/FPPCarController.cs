using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class FPPCarController : MonoBehaviour
{
    [Header("Car Settings")]
    public float acceleration = 30f;
    public float maxForwardSpeed = 50f;
    public float maxBackwardSpeed = 20f;
    public float turnSpeed = 60f;
    public float deceleration = 20f;

    [Header("Camera Settings")]
    public Transform playerCamera;
    public float mouseSensitivity = 2f;
    public float cameraYawLimit = 90f;
    public float cameraPitchLimit = 60f;

    [Header("Wheel Meshes (Optional)")]
    public Transform frontLeftWheel;
    public Transform frontRightWheel;
    public Transform rearLeftWheel;
    public Transform rearRightWheel;

    [Header("Optional Steering Wheel")]
    public Transform steeringWheel;
    public Quaternion neutralRotation = Quaternion.Euler(270f, 0f, 0f);
    public Quaternion leftRotation = Quaternion.Euler(310f, 271f, 90f);
    public Quaternion rightRotation = Quaternion.Euler(313f, 88f, 270f);

    private Rigidbody rb;
    private float currentSpeed = 0f;
    private float cameraYaw = 0f;
    private float cameraPitch = 0f;
    private float wheelRotation = 0f;
    private Quaternion currentSteeringWheelRotation;

    [Header("Auto Align Settings")]
    public float alignDelay = 2f;
    public float alignSpeed = 3f;
    private float flippedTimer = 0f;

    [Header("Grip & Ground Settings")]
    public float gripStrength = 8f;
    public float groundCheckDistance = 1.2f;
    public float groundForce = 15000f;

    private float currentSteerAngle = 0f;
    private float targetSteerAngle = 0f;
    public float steerSmoothSpeed = 5f;

    [Header("Audio Settings")]
    public AudioSource idleAudio;
    public AudioSource movingAudio;
    public float maxPitch = 2f;
    public float minPitch = 0.8f;
    public float maxVolume = 1f;

    [Header("Track Respawn Settings")]
    public Transform[] waypoints;
    public Transform track;
    public float offTrackTimeLimit = 3f;
    private float offTrackTimer = 0f;
    private int lastPassedWaypoint = 0;
    private Vector3 lastValidForward;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.mass = 2500f;
        rb.drag = 0.05f;
        rb.angularDrag = 2f;
        rb.centerOfMass = new Vector3(0, -0.6f, 0);
        rb.useGravity = true;

        if (steeringWheel)
            currentSteeringWheelRotation = neutralRotation;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (idleAudio && !idleAudio.isPlaying) idleAudio.Play();
        if (movingAudio && !movingAudio.isPlaying) movingAudio.Play();

        lastValidForward = transform.forward;
    }

    void Update()
    {
        HandleCameraRotation();
    }

    void FixedUpdate()
    {
        HandleMovement();
        UpdateWheelRotation();
        ApplyDownforce();
        ApplyGrip();
        ApplyGroundForce();
        StabilizeCar();
        AutoAlignIfFlipped();
        UpdateEngineAudio();

        TrackCheck();
        WaypointProgress();
    }

    private void HandleCameraRotation()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        cameraYaw += mouseX;
        cameraYaw = Mathf.Clamp(cameraYaw, -cameraYawLimit, cameraYawLimit);

        cameraPitch -= mouseY;
        cameraPitch = Mathf.Clamp(cameraPitch, -cameraPitchLimit, cameraPitchLimit);

        playerCamera.localRotation = Quaternion.Euler(cameraPitch, cameraYaw, 0f);
    }

    private void HandleMovement()
    {
        float targetSpeed = 0f;
        float turnInput = 0f;

        if (Input.GetKey(KeyCode.W))
            targetSpeed = maxForwardSpeed;
        else if (Input.GetKey(KeyCode.S))
            targetSpeed = -maxBackwardSpeed;

        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.fixedDeltaTime);

        Vector3 velocity = transform.forward * currentSpeed;
        velocity.y = rb.velocity.y;
        rb.velocity = velocity;

        if (Input.GetKey(KeyCode.A))
            turnInput = -1f;
        else if (Input.GetKey(KeyCode.D))
            turnInput = 1f;

        if (Mathf.Abs(currentSpeed) > 0.5f && turnInput != 0)
        {
            float turnAmount = turnInput * turnSpeed * Time.fixedDeltaTime * Mathf.Sign(currentSpeed);
            rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, turnAmount, 0f));
        }

        if (Input.GetKey(KeyCode.Space))
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * Time.fixedDeltaTime);

        if (!Input.GetKey(KeyCode.W) && !Input.GetKey(KeyCode.S))
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * Time.fixedDeltaTime);
    }

    private void UpdateWheelRotation()
    {
        float wheelCircumference = 2f * Mathf.PI * 0.35f;
        float direction = Vector3.Dot(rb.velocity, transform.forward) >= 0 ? 1f : -1f;
        float rotationSpeed = (rb.velocity.magnitude / wheelCircumference) * 360f * Time.fixedDeltaTime * direction;
        wheelRotation += rotationSpeed;

        if (Input.GetKey(KeyCode.A))
            targetSteerAngle = -25f;
        else if (Input.GetKey(KeyCode.D))
            targetSteerAngle = 25f;
        else
            targetSteerAngle = 0f;

        currentSteerAngle = Mathf.Lerp(currentSteerAngle, targetSteerAngle, Time.fixedDeltaTime * steerSmoothSpeed);

        if (frontLeftWheel)
            frontLeftWheel.localRotation = Quaternion.Euler(wheelRotation, currentSteerAngle, 0f);
        if (frontRightWheel)
            frontRightWheel.localRotation = Quaternion.Euler(wheelRotation, currentSteerAngle, 0f);
        if (rearLeftWheel)
            rearLeftWheel.localRotation = Quaternion.Euler(wheelRotation, 0f, 0f);
        if (rearRightWheel)
            rearRightWheel.localRotation = Quaternion.Euler(wheelRotation, 0f, 0f);

        if (steeringWheel)
        {
            float steerInput = Mathf.InverseLerp(-25f, 25f, currentSteerAngle) * 2f - 1f;
            Quaternion targetRotation = neutralRotation;

            if (steerInput < 0)
            {
                float t = Mathf.InverseLerp(0f, -1f, steerInput);
                targetRotation = Quaternion.Slerp(neutralRotation, leftRotation, t);
            }
            else if (steerInput > 0)
            {
                float t = Mathf.InverseLerp(0f, 1f, steerInput);
                targetRotation = Quaternion.Slerp(neutralRotation, rightRotation, t);
            }

            currentSteeringWheelRotation = Quaternion.Slerp(currentSteeringWheelRotation, targetRotation, Time.fixedDeltaTime * 5f);
            steeringWheel.localRotation = currentSteeringWheelRotation;
        }
    }

    private void ApplyDownforce() => rb.AddForce(-transform.up * 1000f);

    private void ApplyGrip()
    {
        Vector3 localVelocity = transform.InverseTransformDirection(rb.velocity);
        localVelocity.x *= 1f / (1f + gripStrength * Time.fixedDeltaTime);
        rb.velocity = transform.TransformDirection(localVelocity);
    }

    private void ApplyGroundForce()
    {
        if (Physics.Raycast(transform.position, -transform.up, out RaycastHit hit, groundCheckDistance))
            rb.AddForce(-transform.up * groundForce * Time.fixedDeltaTime, ForceMode.Acceleration);
    }

    private void StabilizeCar()
    {
        Vector3 predictedUp = Quaternion.AngleAxis(
            rb.angularVelocity.magnitude * Mathf.Rad2Deg * 0.3f / 2f,
            rb.angularVelocity
        ) * transform.up;
        Vector3 torqueVector = Vector3.Cross(predictedUp, Vector3.up);
        rb.AddTorque(torqueVector * 0.3f * 0.3f);
    }

    private void AutoAlignIfFlipped()
    {
        float dot = Vector3.Dot(transform.up, Vector3.up);
        if (dot < 0.2f)
        {
            flippedTimer += Time.fixedDeltaTime;
            if (flippedTimer > alignDelay)
            {
                Quaternion targetRotation = Quaternion.FromToRotation(transform.up, Vector3.up) * transform.rotation;
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRotation, Time.fixedDeltaTime * alignSpeed));
                rb.AddForce(Vector3.up * 10f, ForceMode.VelocityChange);
            }
        }
        else flippedTimer = 0f;
    }

    private void UpdateEngineAudio()
    {
        float speedPercent = Mathf.Clamp01(Mathf.Abs(currentSpeed) / maxForwardSpeed);
        if (idleAudio) idleAudio.volume = Mathf.Lerp(1f, 0f, speedPercent);
        if (movingAudio)
        {
            movingAudio.volume = Mathf.Lerp(0f, maxVolume, speedPercent);
            movingAudio.pitch = Mathf.Lerp(minPitch, maxPitch, speedPercent);
        }
    }

    private void WaypointProgress()
    {
        if (waypoints.Length == 0) return;

        for (int i = 0; i < waypoints.Length; i++)
        {
            float dist = Vector3.Distance(transform.position, waypoints[i].position);
            if (dist < 10f)
                lastPassedWaypoint = i;
        }
    }

    private void TrackCheck()
    {
        if (!track) return;

        if (Physics.Raycast(transform.position + Vector3.up * 1f, Vector3.down, out RaycastHit hit, 10f))
        {
            if (hit.collider.transform == track || hit.collider.transform.IsChildOf(track))
            {
                offTrackTimer = 0f;
                lastValidForward = transform.forward;
                return;
            }
        }

        offTrackTimer += Time.fixedDeltaTime;
        if (offTrackTimer > offTrackTimeLimit)
        {
            RespawnToLastWaypoint();
            offTrackTimer = 0f;
        }
    }

    private void RespawnToLastWaypoint()
    {
        if (waypoints.Length == 0) return;

        Transform target = waypoints[Mathf.Clamp(lastPassedWaypoint, 0, waypoints.Length - 1)];

        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        transform.position = target.position + Vector3.up * 2f;

        if (lastValidForward != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(lastValidForward, Vector3.up);
        else
            transform.rotation = target.rotation;
    }

    // -------------------- SPEEDOMETER (Upper-Right Corner) --------------------
    void OnGUI()
    {
        float speed = rb.velocity.magnitude * 3.6f; // Convert m/s to km/h
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 28;
        style.fontStyle = FontStyle.Bold;
        style.normal.textColor = Color.white;

        string speedText = "Speed: " + speed.ToString("F0") + " km/h";

        // Draw near upper-right corner with some margin
        Vector2 size = style.CalcSize(new GUIContent(speedText));
        GUI.Label(new Rect(Screen.width - size.x - 20, 20, size.x + 10, 40), speedText, style);
    }
}
