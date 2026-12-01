using UnityEngine;
using UnityEngine.XR;
using Newtonsoft.Json.Linq;

public class SatelliteController : MonoBehaviour
{
    [Header("Telemetry Movement")]
    public bool useTelemetry = true;
    public SatelliteDataManager dataManager;
    public Vector3 modelRotationOffset = Vector3.zero;
    public float initialBlendSeconds = 0.37f;
    public float earthRadiusOverride = 0f;

    [Header("Telemetry Diagnostics")]
    public float earthRadiusUnits;
    public float unitsPerKm;
    public float attitudeErrorDegrees;
    public float latestFrameDifferenceDegrees;
    public float renderedMissionTime;
    public float renderedAltitudeKm;
    public bool hasTelemetry;

    private int appliedSequence = -1;
    private float blendStart, blendDuration, previousArrival;
    private float startMet, targetMet, physicalEarthRadius;
    private Vector3 startPosition, targetPosition;
    private Quaternion startRotation, targetRotation;

    [Header("Orbital Movement")]
    public float orbitRadius = 11000f;
    public float orbitSpeed = 2f;
    public float speedStep = 100f;
    public float maxSpeed = 5000f;
    public float orbitInclination = 25f;

    [Header("Manual Debug Movement")]
    public bool allowManualMovement = false;
    public float moveSpeed = 100f;

    [Header("Satellite Rotation")]
    public Vector3 rotationSpeed = new Vector3(2f, 3f, 1f);

    [Header("Camera Tracking")]
    public Camera satelliteCamera;
    public Transform earth;
    public Transform sun;

    [Header("VR Camera Tracking")]
    public bool useVRTracking = true;
    public Transform xrOrigin;
    public Camera xrCamera;
    public float vrOrbitSpeed = 60f;
    public float joystickDeadzone = 0.2f;

    [Header("VR Diagnostics")]
    public string activePerspective = "SATELLITE";
    public string cameraTrackingStatus = "WAITING";
    public float currentCameraDistance;

    [Header("Camera Settings")]
    public float satelliteCameraDistance = 100f;
    public float earthViewCameraDistance = 250f;
    public float sunViewCameraDistance = 250f;
    public float earthViewFieldOfView = 60f;

    [Header("Camera Transition Settings")]
    public float transitionDuration = 1.5f;

    [Header("Mouse Camera Controls")]
    public float mouseSensitivity = 3f;
    public float minPitch = -80f;
    public float maxPitch = 80f;

    private int cameraMode = 0;
    private bool previousAButton = false;
    private bool cameraInputLocked = false;
    private Vector3 earthCenter;
    public Vector3 EarthCenter => earthCenter;

    private float orbitAngle = 0f;
    private float cameraYaw = 0f;
    private float cameraPitch = 15f;
    private float originalFieldOfView;

    private bool isTransitioning = false;
    private float transitionElapsed = 0f;

    private Vector3 transitionStartOffset;
    private float transitionStartFOV;

    private Vector3 lastSatellitePosition;
    private Vector3 lastCameraOffset;

    void Start()
    {
        if (useVRTracking)
        {
            if (xrOrigin == null || xrCamera == null)
            {
                cameraTrackingStatus = "MISSING XR REFERENCES";

                Debug.LogError(
                    "Assign XR Origin and XR Camera in SatelliteController."
                );

                enabled = false;
                return;
            }

            if (!xrCamera.transform.IsChildOf(xrOrigin))
            {
                cameraTrackingStatus = "INVALID XR HIERARCHY";

                Debug.LogError(
                    "XR Camera must be a child of XR Origin."
                );

                enabled = false;
                return;
            }
        }
        else
        {
            if (satelliteCamera == null)
                satelliteCamera = Camera.main;
        }

        Camera activeCamera = GetActiveCamera();

        if (earth == null || activeCamera == null)
        {
            Debug.LogError("Assign Earth and Main Camera!");
            enabled = false;
            return;
        }

        originalFieldOfView = activeCamera.fieldOfView;

        Renderer[] renderers =
            earth.GetComponentsInChildren<Renderer>();

        bool found = false;
        Bounds bounds = new Bounds();

        foreach (Renderer r in renderers)
        {
            if (!r.enabled)
                continue;

            if (!found)
            {
                bounds = r.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        earthCenter = found
            ? bounds.center
            : earth.position;

        activeCamera.farClipPlane = 100000f;

        earthRadiusUnits = earthRadiusOverride > 0f
            ? earthRadiusOverride
            : Mathf.Max(
                bounds.extents.x,
                bounds.extents.y,
                bounds.extents.z
            );

        if (useTelemetry)
        {
            if (dataManager == null || earthRadiusUnits <= 0f)
            {
                Debug.LogError(
                    "Assign Data Manager and verify Earth radius."
                );
            }
        }
        else
        {
            UpdateOrbitPosition();
        }

        lastSatellitePosition = transform.position;

        UpdateCamera();
    }

    Camera GetActiveCamera()
    {
        return useVRTracking ? xrCamera : satelliteCamera;
    }

    void Update()
    {
        if (useTelemetry)
        {
            UpdateTelemetryMovement();
        }
        else
        {
            if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                orbitSpeed = Mathf.Min(
                    orbitSpeed + speedStep,
                    maxSpeed
                );
            }

            if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                orbitSpeed = Mathf.Max(
                    orbitSpeed - speedStep,
                    0f
                );
            }

            orbitAngle += orbitSpeed * Time.deltaTime;
            orbitAngle %= 360f;

            UpdateOrbitPosition();

            if (allowManualMovement)
            {
                Vector3 movement = Vector3.zero;

                if (Input.GetKey(KeyCode.W)) movement.z++;
                if (Input.GetKey(KeyCode.S)) movement.z--;
                if (Input.GetKey(KeyCode.A)) movement.x--;
                if (Input.GetKey(KeyCode.D)) movement.x++;
                if (Input.GetKey(KeyCode.Q)) movement.y--;
                if (Input.GetKey(KeyCode.E)) movement.y++;

                transform.position +=
                    movement.normalized *
                    moveSpeed * Time.deltaTime;
            }

            transform.Rotate(
                rotationSpeed * Time.deltaTime,
                Space.Self
            );
        }

        HandleCameraInput();
    }

    void HandleCameraInput()
    {
        InputDevice rightController =
            InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

        bool aButton = false;

        rightController.TryGetFeatureValue(
            CommonUsages.primaryButton,
            out aButton
        );

        if (VRSettingsControls.SimulationInputBlocked)
        {
            previousAButton = aButton;
            cameraInputLocked = true;
            return;
        }

        Vector2 joystick = Vector2.zero;

        rightController.TryGetFeatureValue(
            CommonUsages.primary2DAxis,
            out joystick
        );

        if (cameraInputLocked)
        {
            previousAButton = aButton;

            if (!aButton &&
                joystick.magnitude < joystickDeadzone)
            {
                cameraInputLocked = false;
            }

            return;
        }

        if (Input.GetKeyDown(KeyCode.C) ||
            (aButton && !previousAButton))
        {
            BeginCameraTransition(
                (cameraMode + 1) % 3
            );
        }

        previousAButton = aButton;

        if (cameraMode != 0 || isTransitioning)
            return;

        if (!useVRTracking && Input.GetMouseButton(1))
        {
            cameraYaw +=
                Input.GetAxis("Mouse X") *
                mouseSensitivity;

            cameraPitch -=
                Input.GetAxis("Mouse Y") *
                mouseSensitivity;
        }

        if (useVRTracking)
        {
            if (Mathf.Abs(joystick.x) > joystickDeadzone)
            {
                cameraYaw +=
                    joystick.x *
                    vrOrbitSpeed *
                    Time.deltaTime;
            }

            if (Mathf.Abs(joystick.y) > joystickDeadzone)
            {
                cameraPitch -=
                    joystick.y *
                    vrOrbitSpeed *
                    Time.deltaTime;
            }
        }

        cameraPitch = Mathf.Clamp(
            cameraPitch,
            minPitch,
            maxPitch
        );
    }

    Vector3 ReadECI(JToken token)
    {
        return new Vector3(
            (float)token[0],
            (float)token[2],
            (float)token[1]
        );
    }

    Quaternion ReadAttitude(JToken q)
    {
        return new Quaternion(
            -(float)q[0],
            -(float)q[2],
            -(float)q[1],
            (float)q[3]
        ).normalized;
    }

    void UpdateTelemetryMovement()
    {
        if (dataManager == null || earthRadiusUnits <= 0f)
            return;

        JObject frame = dataManager.LatestFrame;

        if (frame == null)
            return;

        float now = Time.realtimeSinceStartup;
        int sequence = (int)frame["seq"];

        if (sequence != appliedSequence)
        {
            physicalEarthRadius =
                (float)frame.SelectToken("earth.radius_km");

            unitsPerKm =
                earthRadiusUnits / physicalEarthRadius;

            Vector3 nextPosition =
                earthCenter + unitsPerKm *
                ReadECI(frame.SelectToken("orbit.pos_eci_km"));

            Quaternion nextRotation =
                ReadAttitude(
                    frame.SelectToken("attitude.q_body_to_eci")
                ) *
                Quaternion.Euler(modelRotationOffset);

            float nextMet = (float)frame["met_s"];

            if (!hasTelemetry ||
                now - previousArrival > dataManager.staleThreshold)
            {
                transform.SetPositionAndRotation(
                    nextPosition,
                    nextRotation
                );

                renderedMissionTime = nextMet;
                hasTelemetry = true;
            }

            startPosition = transform.position;
            startRotation = transform.rotation;
            startMet = renderedMissionTime;

            targetPosition = nextPosition;
            targetRotation = nextRotation;
            targetMet = nextMet;

            blendDuration = appliedSequence < 0
                ? initialBlendSeconds
                : Mathf.Clamp(
                    now - previousArrival,
                    0.01f,
                    dataManager.staleThreshold
                );

            blendStart = now;
            previousArrival = now;
            appliedSequence = sequence;
        }

        float t =
            dataManager.isStale || dataManager.playbackFinished
            ? 1f
            : Mathf.Clamp01(
                (now - blendStart) /
                Mathf.Max(0.01f, blendDuration)
            );

        Vector3 referencePosition =
            Vector3.Lerp(
                startPosition,
                targetPosition,
                t
            );

        Quaternion referenceRotation =
            Quaternion.Slerp(
                startRotation,
                targetRotation,
                t
            );

        transform.SetPositionAndRotation(
            referencePosition,
            referenceRotation
        );

        renderedMissionTime =
            Mathf.Lerp(startMet, targetMet, t);

        renderedAltitudeKm =
            (transform.position - earthCenter).magnitude /
            unitsPerKm - physicalEarthRadius;

        attitudeErrorDegrees =
            Quaternion.Angle(
                transform.rotation,
                referenceRotation
            );

        latestFrameDifferenceDegrees =
            Quaternion.Angle(
                transform.rotation,
                targetRotation
            );
    }

    void UpdateOrbitPosition()
    {
        float radians = orbitAngle * Mathf.Deg2Rad;

        Vector3 orbitPosition = new Vector3(
            Mathf.Cos(radians) * orbitRadius,
            0f,
            Mathf.Sin(radians) * orbitRadius
        );

        Quaternion inclination =
            Quaternion.Euler(
                orbitInclination,
                0f,
                0f
            );

        transform.position =
            earthCenter + inclination * orbitPosition;
    }

    public void SwitchPerspective()
    {
        BeginCameraTransition(
            (cameraMode + 1) % 3
        );
    }

    void BeginCameraTransition(int newMode)
    {
        Camera activeCamera = GetActiveCamera();

        if (activeCamera == null)
            return;

        transitionStartOffset = lastCameraOffset;

        if (transitionStartOffset.sqrMagnitude < 0.001f)
        {
            transitionStartOffset =
                activeCamera.transform.position -
                lastSatellitePosition;
        }

        transitionStartFOV = activeCamera.fieldOfView;

        cameraMode = newMode;

        transitionElapsed = 0f;
        isTransitioning = true;
    }

    void LateUpdate()
    {
        UpdateCamera();

        lastSatellitePosition = transform.position;
    }

    void GetTargetCamera(
        out Vector3 targetOffset,
        out float targetFOV
    )
    {
        Vector3 outward =
            transform.position - earthCenter;

        if (outward.sqrMagnitude < 0.001f)
            outward = Vector3.back;

        outward.Normalize();

        if (cameraMode == 1)
        {
            activePerspective = "EARTH FIXED";

            targetOffset =
                outward * earthViewCameraDistance;

            targetFOV = earthViewFieldOfView;
        }
        else if (cameraMode == 2 && sun != null)
        {
            activePerspective = "SUN FIXED";

            Vector3 towardSun =
                (sun.position - transform.position).normalized;

            Vector3 sideways =
                Vector3.Cross(
                    towardSun,
                    Vector3.up
                ).normalized;

            if (sideways.sqrMagnitude < 0.001f)
                sideways = Vector3.right;

            targetOffset =
                -towardSun * sunViewCameraDistance;

            targetOffset +=
                sideways *
                sunViewCameraDistance * 0.35f;

            targetFOV = earthViewFieldOfView;
        }
        else
        {
            activePerspective = "SATELLITE";

            Quaternion orbitRotation =
                Quaternion.Euler(
                    cameraPitch,
                    cameraYaw,
                    0f
                );

            Vector3 cameraDirection =
                orbitRotation * outward;

            targetOffset =
                cameraDirection * satelliteCameraDistance;

            targetFOV = originalFieldOfView;
        }
    }

    void UpdateCamera()
    {
        Camera activeCamera = GetActiveCamera();

        if (activeCamera == null)
            return;

        Vector3 targetOffset;
        float targetFOV;

        GetTargetCamera(
            out targetOffset,
            out targetFOV
        );

        Vector3 currentOffset;
        float currentFOV;

        if (isTransitioning)
        {
            transitionElapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                transitionElapsed /
                Mathf.Max(0.01f, transitionDuration)
            );

            float smoothT =
                t * t * (3f - 2f * t);

            Vector3 startDirection =
                transitionStartOffset.normalized;

            Vector3 targetDirection =
                targetOffset.normalized;

            Vector3 blendedDirection =
                Vector3.Slerp(
                    startDirection,
                    targetDirection,
                    smoothT
                ).normalized;

            float blendedDistance =
                Mathf.Lerp(
                    transitionStartOffset.magnitude,
                    targetOffset.magnitude,
                    smoothT
                );

            currentOffset =
                blendedDirection * blendedDistance;

            currentFOV =
                Mathf.Lerp(
                    transitionStartFOV,
                    targetFOV,
                    smoothT
                );

            if (t >= 1f)
            {
                isTransitioning = false;

                currentOffset = targetOffset;
                currentFOV = targetFOV;
            }
        }
        else
        {
            currentOffset = targetOffset;
            currentFOV = targetFOV;
        }

        lastCameraOffset = currentOffset;

        Vector3 desiredPosition =
            transform.position + currentOffset;

        Vector3 lookDirection =
            transform.position - desiredPosition;

        if (lookDirection.sqrMagnitude < 0.001f)
            return;

        Quaternion desiredRotation =
            Quaternion.LookRotation(
                lookDirection.normalized,
                Vector3.up
            );

        if (useVRTracking)
        {
            UpdateVRRig(
                desiredPosition,
                desiredRotation
            );
        }
        else
        {
            satelliteCamera.transform.SetPositionAndRotation(
                desiredPosition,
                desiredRotation
            );

            satelliteCamera.fieldOfView = currentFOV;

            cameraTrackingStatus = "DESKTOP TRACKING";
        }

        currentCameraDistance =
            Vector3.Distance(
                activeCamera.transform.position,
                transform.position
            );
    }

    void UpdateVRRig(
        Vector3 desiredPosition,
        Quaternion desiredRotation
    )
    {
        if (xrOrigin == null || xrCamera == null)
            return;

        // Move the tracking origin, not the tracked camera.
        // The headset retains independent local tracking.

        xrOrigin.SetPositionAndRotation(
            desiredPosition,
            desiredRotation
        );

        cameraTrackingStatus = "XR ORIGIN TRACKING";
    }
}