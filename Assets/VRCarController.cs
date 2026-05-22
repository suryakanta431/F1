using UnityEngine;
using UnityEngine.XR;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody))]
public class VRCarController : MonoBehaviour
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

    // --- VR / XR fields ---
    private InputDevice leftDevice;
    private InputDevice rightDevice;
    private InputDevice hmdDevice;
    private bool leftDeviceValid = false;
    private bool rightDeviceValid = false;
    private bool hmdValid = false;
    private bool vrMode = false;

    // For steering-from-rotation fallback:
    private Quaternion initialLeftRotation = Quaternion.identity;
    private bool initialLeftRotationSet = false;

    // tuning
    [Header("VR Steering Settings")]
    [Tooltip("Max steering angle derived from controller-hand span (when holding both hands).")]
    public float vrMaxSteerFromSpanDegrees = 60f;
    [Tooltip("Max steering angle derived from single controller yaw.")]
    public float vrMaxSteerFromSingleControllerDegrees = 45f;
    [Tooltip("Deadzone for joystick forward/back values.")]
    public float joystickDeadzone = 0.15f;

    // Improved steering variables
    private bool isSteeringActive = false;
    private Quaternion steeringNeutralRotation = Quaternion.identity;
    private Vector3 steeringNeutralLeftPos = Vector3.zero;
    private Vector3 steeringNeutralRightPos = Vector3.zero;
    private float steeringActivationThreshold = 0.1f; // Minimum grip to activate steering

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

        // lock cursor only when not in VR (safe)
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (idleAudio && !idleAudio.isPlaying) idleAudio.Play();
        if (movingAudio && !movingAudio.isPlaying) movingAudio.Play();

        lastValidForward = transform.forward;

        // initial attempt to find XR devices
        RefreshXRDevices();
    }

    void Update()
    {
        // keep device list fresh each frame (handles plugging controllers in/out)
        RefreshXRDevices();

        // only handle camera rotation via mouse if not in VR
        if (!vrMode)
            HandleCameraRotation();

        // We'll sample VR inputs in FixedUpdate for movement physics, but we still need to capture
        // (optionally) one-shot things here if desired.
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

    // -------------------- XR Device detection --------------------
    private void RefreshXRDevices()
    {
        // Attempt to get left and right hand devices and HMD
        var leftHandDevices = new List<InputDevice>();
        var rightHandDevices = new List<InputDevice>();
        var hmdDevices = new List<InputDevice>();

        InputDevices.GetDevicesAtXRNode(XRNode.LeftHand, leftHandDevices);
        InputDevices.GetDevicesAtXRNode(XRNode.RightHand, rightHandDevices);
        InputDevices.GetDevicesAtXRNode(XRNode.Head, hmdDevices);

        leftDeviceValid = leftHandDevices.Count > 0;
        rightDeviceValid = rightHandDevices.Count > 0;
        hmdValid = hmdDevices.Count > 0;

        if (leftDeviceValid)
        {
            leftDevice = leftHandDevices[0];
            if (!initialLeftRotationSet)
            {
                if (leftDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rot))
                {
                    initialLeftRotation = rot;
                    initialLeftRotationSet = true;
                }
            }
        }

        if (rightDeviceValid)
            rightDevice = rightHandDevices[0];

        if (hmdValid)
            hmdDevice = hmdDevices[0];

        vrMode = leftDeviceValid || rightDeviceValid || hmdValid;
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

    // -------------------- Movement (VR-enabled) --------------------
    private void HandleMovement()
    {
        float targetSpeed = 0f;
        float steerInput = 0f; // -1..1

        // 1) Read forward/backwards from left joystick (if available)
        float forwardAxis = 0f;
        if (leftDeviceValid)
        {
            if (leftDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 axis))
            {
                // vertical axis controls forward/back
                if (Mathf.Abs(axis.y) > joystickDeadzone)
                    forwardAxis = axis.y;
                else
                    forwardAxis = 0f;
            }
        }
        else
        {
            // fallback to keyboard for non-VR mode (keep original behavior)
            if (Input.GetKey(KeyCode.W)) forwardAxis = 1f;
            else if (Input.GetKey(KeyCode.S)) forwardAxis = -1f;
            else forwardAxis = 0f;
        }

        if (forwardAxis > 0f)
            targetSpeed = forwardAxis * maxForwardSpeed;
        else if (forwardAxis < 0f)
            targetSpeed = forwardAxis * maxBackwardSpeed; // negative value

        // 2) Check for steering activation - only steer when intentionally gripping
        bool leftGrip = false, rightGrip = false;
        float leftGripValue = 0f, rightGripValue = 0f;

        if (leftDeviceValid)
        {
            leftDevice.TryGetFeatureValue(CommonUsages.gripButton, out leftGrip);
            leftDevice.TryGetFeatureValue(CommonUsages.grip, out leftGripValue);
        }
        if (rightDeviceValid)
        {
            rightDevice.TryGetFeatureValue(CommonUsages.gripButton, out rightGrip);
            rightDevice.TryGetFeatureValue(CommonUsages.grip, out rightGripValue);
        }

        // Determine if steering should be active
        bool shouldSteerBeActive = (leftGripValue > steeringActivationThreshold || leftGrip) &&
                                  (rightGripValue > steeringActivationThreshold || rightGrip);

        // Initialize steering when both grips are pressed
        if (shouldSteerBeActive && !isSteeringActive)
        {
            InitializeSteering();
            isSteeringActive = true;
        }
        // Deactivate steering when grips are released
        else if (!shouldSteerBeActive && isSteeringActive)
        {
            isSteeringActive = false;
            steerInput = 0f; // Reset steering when releasing grips
        }

        // 3) Calculate steering input only when actively steering
        if (isSteeringActive && leftDeviceValid && rightDeviceValid)
        {
            // Two-hand steering with proper position tracking
            if (leftDevice.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 leftPos) &&
                rightDevice.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 rightPos))
            {
                // Calculate current hand positions relative to neutral
                Vector3 currentSpan = rightPos - leftPos;
                Vector3 neutralSpan = steeringNeutralRightPos - steeringNeutralLeftPos;

                currentSpan.y = 0f;
                neutralSpan.y = 0f;

                if (currentSpan.sqrMagnitude > 0.001f && neutralSpan.sqrMagnitude > 0.001f)
                {
                    // Calculate angle difference between current and neutral span
                    float angleDifference = Vector3.SignedAngle(neutralSpan.normalized, currentSpan.normalized, Vector3.up);

                    // Apply steering with deadzone
                    if (Mathf.Abs(angleDifference) > 5f) // 5 degree deadzone
                    {
                        steerInput = Mathf.Clamp(angleDifference / vrMaxSteerFromSpanDegrees, -1f, 1f);
                    }
                    else
                    {
                        steerInput = 0f;
                    }
                }
            }
        }
        else if (!isSteeringActive)
        {
            // Single controller fallback with grip requirement
            if (leftDeviceValid && (leftGripValue > steeringActivationThreshold || leftGrip))
            {
                if (leftDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion leftRot))
                {
                    if (!initialLeftRotationSet)
                    {
                        initialLeftRotation = leftRot;
                        initialLeftRotationSet = true;
                    }

                    // Calculate the rotation difference from initial
                    float initialYaw = initialLeftRotation.eulerAngles.y;
                    float currentYaw = leftRot.eulerAngles.y;
                    float deltaYaw = Mathf.DeltaAngle(initialYaw, currentYaw);

                    // Apply deadzone and mapping
                    if (Mathf.Abs(deltaYaw) > 15f) // 15 degree deadzone for single controller
                    {
                        steerInput = Mathf.Clamp(deltaYaw / vrMaxSteerFromSingleControllerDegrees, -1f, 1f);
                    }
                    else
                    {
                        steerInput = 0f;
                    }
                }
            }
            else
            {
                // fallback to keyboard A/D for non-VR
                if (Input.GetKey(KeyCode.A)) steerInput = -1f;
                else if (Input.GetKey(KeyCode.D)) steerInput = 1f;
                else steerInput = 0f;
            }
        }

        // 4) Apply speed smoothing and rotation
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.fixedDeltaTime);

        Vector3 velocity = transform.forward * currentSpeed;
        velocity.y = rb.velocity.y;
        rb.velocity = velocity;

        if (Mathf.Abs(currentSpeed) > 0.5f && Mathf.Abs(steerInput) > 0.01f)
        {
            float turnAmount = steerInput * turnSpeed * Time.fixedDeltaTime * Mathf.Sign(currentSpeed);
            rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, turnAmount, 0f));
        }

        // 5) Brake: map to left controller primary button (A/X) OR space key for non-VR
        bool brake = false;
        if (leftDeviceValid)
        {
            leftDevice.TryGetFeatureValue(CommonUsages.primaryButton, out brake);
        }
        else
        {
            brake = Input.GetKey(KeyCode.Space);
        }

        if (brake)
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * Time.fixedDeltaTime);

        if (!leftDeviceValid) // keep keyboard fallback when not in VR
        {
            if (!Input.GetKey(KeyCode.W) && !Input.GetKey(KeyCode.S))
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * Time.fixedDeltaTime);
        }
        else
        {
            // when in VR and no forward axis input, decelerate naturally
            if (Mathf.Abs(forwardAxis) < 0.01f)
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * Time.fixedDeltaTime);
        }
    }

    private void InitializeSteering()
    {
        if (leftDeviceValid && rightDeviceValid)
        {
            // Store current controller positions as neutral
            if (leftDevice.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 leftPos))
                steeringNeutralLeftPos = leftPos;
            if (rightDevice.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 rightPos))
                steeringNeutralRightPos = rightPos;
        }

        // Also store rotation for single controller fallback
        if (leftDeviceValid && leftDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion leftRot))
        {
            initialLeftRotation = leftRot;
            initialLeftRotationSet = true;
        }
    }

    private void UpdateWheelRotation()
    {
        float wheelCircumference = 2f * Mathf.PI * 0.35f;
        float direction = Vector3.Dot(rb.velocity, transform.forward) >= 0 ? 1f : -1f;
        float rotationSpeed = (rb.velocity.magnitude / wheelCircumference) * 360f * Time.fixedDeltaTime * direction;
        wheelRotation += rotationSpeed;

        // Steering angle calculation (same logic as movement for consistency)
        float controllerSteerInput = 0f;
        bool leftGrip = false, rightGrip = false;
        float leftGripValue = 0f, rightGripValue = 0f;

        if (leftDeviceValid)
        {
            leftDevice.TryGetFeatureValue(CommonUsages.gripButton, out leftGrip);
            leftDevice.TryGetFeatureValue(CommonUsages.grip, out leftGripValue);
        }
        if (rightDeviceValid)
        {
            rightDevice.TryGetFeatureValue(CommonUsages.gripButton, out rightGrip);
            rightDevice.TryGetFeatureValue(CommonUsages.grip, out rightGripValue);
        }

        bool shouldSteerBeActive = (leftGripValue > steeringActivationThreshold || leftGrip) &&
                                  (rightGripValue > steeringActivationThreshold || rightGrip);

        if (shouldSteerBeActive && leftDeviceValid && rightDeviceValid)
        {
            if (leftDevice.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 lpos) &&
                rightDevice.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 rpos))
            {
                Vector3 currentSpan = rpos - lpos;
                Vector3 neutralSpan = steeringNeutralRightPos - steeringNeutralLeftPos;

                currentSpan.y = 0f;
                neutralSpan.y = 0f;

                if (currentSpan.sqrMagnitude > 0.001f && neutralSpan.sqrMagnitude > 0.001f)
                {
                    float angleDifference = Vector3.SignedAngle(neutralSpan.normalized, currentSpan.normalized, Vector3.up);

                    if (Mathf.Abs(angleDifference) > 5f)
                    {
                        controllerSteerInput = Mathf.Clamp(angleDifference / vrMaxSteerFromSpanDegrees, -1f, 1f);
                    }
                    else
                    {
                        controllerSteerInput = 0f;
                    }
                }
            }
        }
        else if (leftDeviceValid && (leftGripValue > steeringActivationThreshold || leftGrip))
        {
            if (leftDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion lrot))
            {
                if (!initialLeftRotationSet)
                {
                    initialLeftRotation = lrot;
                    initialLeftRotationSet = true;
                }

                float initialYaw = initialLeftRotation.eulerAngles.y;
                float currentYaw = lrot.eulerAngles.y;
                float deltaYaw = Mathf.DeltaAngle(initialYaw, currentYaw);

                if (Mathf.Abs(deltaYaw) > 15f)
                {
                    controllerSteerInput = Mathf.Clamp(deltaYaw / vrMaxSteerFromSingleControllerDegrees, -1f, 1f);
                }
                else
                {
                    controllerSteerInput = 0f;
                }
            }
        }
        else
        {
            // keyboard fallback
            if (Input.GetKey(KeyCode.A)) controllerSteerInput = -1f;
            else if (Input.GetKey(KeyCode.D)) controllerSteerInput = 1f;
            else controllerSteerInput = 0f;
        }

        // Apply steering angle with smoothing
        targetSteerAngle = 25f * controllerSteerInput;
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
            float steerInputForWheel = Mathf.InverseLerp(-25f, 25f, currentSteerAngle) * 2f - 1f;
            Quaternion targetRotation = neutralRotation;

            if (steerInputForWheel < 0)
            {
                float t = Mathf.InverseLerp(0f, -1f, steerInputForWheel);
                targetRotation = Quaternion.Slerp(neutralRotation, leftRotation, t);
            }
            else if (steerInputForWheel > 0)
            {
                float t = Mathf.InverseLerp(0f, 1f, steerInputForWheel);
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
        if (waypoints == null || waypoints.Length == 0) return;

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
        if (waypoints == null || waypoints.Length == 0) return;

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