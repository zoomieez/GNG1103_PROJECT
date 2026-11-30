using UnityEngine;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

[DefaultExecutionOrder(100)]
public class SolarPanelDeployment : MonoBehaviour
{
    [Header("Panel Hinges")]
    public Transform leftHinge;
    public Transform rightHinge;

    [Header("Telemetry References")]
    public SatelliteDataManager dataManager;
    public SatelliteController satelliteController;

    [Header("Deployment Settings")]
    public AudioSource wingAudio;
    public float deploymentSpeed = 60f;
    public float foldAngle = 90f;
    public bool positiveYIsLeft = true;

    [Header("Sunlight Detection")]
    public SatelliteTelemetry telemetry;

    [Header("Debug Settings")]
    public bool allowManualOverride = false;

    [Header("Runtime Diagnostics")]
    public bool hasDeploymentData;
    public float renderedMissionTime;

    [Range(0f, 1f)]
    public float leftDeployment;

    [Range(0f, 1f)]
    public float rightDeployment;

    public string leftWingState = "WAITING";
    public string rightWingState = "WAITING";

    public float sadaAngleDegrees;
    public bool antennaDeployed;
    public string antennaState = "WAITING";

    public bool isStale;

    private bool manualOverrideActive;
    private bool manualDeployed;
    private bool wasDeploying;

    private class DeploymentFrame
    {
        public float met;

        public float positiveY;
        public float negativeY;

        public string positiveYState;
        public string negativeYState;

        public float sadaAngle;
        public bool antenna;
        public string antennaStatus;
    }

    private List<DeploymentFrame> frames =
        new List<DeploymentFrame>();

    public bool IsDeployed
    {
        get
        {
            return leftDeployment >= 0.999f &&
                   rightDeployment >= 0.999f;
        }
    }

    void Start()
    {
        if (leftHinge == null ||
            rightHinge == null ||
            dataManager == null ||
            satelliteController == null)
        {
            Debug.LogError(
                "Solar panel references missing!"
            );

            enabled = false;
            return;
        }

        // Start with both wings stowed.
        ApplyWingPositions(0f, 0f);

        dataManager.OnValidFrame += ReceiveFrame;

        if (dataManager.LatestFrame != null)
        {
            ReceiveFrame(dataManager.LatestFrame);
        }
    }

    void ReceiveFrame(JObject frame)
    {
        DeploymentFrame next =
            new DeploymentFrame();

        next.met = (float)frame["met_s"];

        next.positiveY = (float)frame.SelectToken(
            "deploy.wing_py.fraction"
        );

        next.negativeY = (float)frame.SelectToken(
            "deploy.wing_my.fraction"
        );

        next.positiveYState =
            (string)frame.SelectToken(
                "deploy.wing_py.state"
            );

        next.negativeYState =
            (string)frame.SelectToken(
                "deploy.wing_my.state"
            );

        next.sadaAngle =
            (float)frame.SelectToken(
                "deploy.sada_angle_deg"
            );

        next.antenna =
            (bool)frame.SelectToken(
                "deploy.antenna.deployed"
            );

        next.antennaStatus =
            (string)frame.SelectToken(
                "deploy.antenna.state"
            );

        if (frames.Count > 0 &&
            next.met <= frames[frames.Count - 1].met)
        {
            return;
        }

        frames.Add(next);

        hasDeploymentData = true;
    }

    void Update()
    {
        // Optional manual testing.
        if (allowManualOverride &&
            Input.GetKeyDown(KeyCode.P))
        {
            manualOverrideActive =
                !manualOverrideActive;

            if (manualOverrideActive)
            {
                manualDeployed = !IsDeployed;
            }
        }

        if (!allowManualOverride)
        {
            manualOverrideActive = false;
        }
    }

    void LateUpdate()
    {
        isStale = dataManager.isStale;

        if (!hasDeploymentData ||
            !satelliteController.hasTelemetry)
        {
            return;
        }

        renderedMissionTime =
            satelliteController.renderedMissionTime;

        // Keep the frames surrounding the
        // currently rendered mission time.
        while (frames.Count > 2 &&
               frames[1].met <= renderedMissionTime)
        {
            frames.RemoveAt(0);
        }

        DeploymentFrame a = frames[0];

        DeploymentFrame b =
            frames.Count > 1 ? frames[1] : a;

        float t = 0f;

        if (b.met > a.met)
        {
            t = Mathf.Clamp01(
                (renderedMissionTime - a.met) /
                (b.met - a.met)
            );
        }

        // Interpolate each wing independently.
        float positiveY = Mathf.Lerp(
            a.positiveY,
            b.positiveY,
            t
        );

        float negativeY = Mathf.Lerp(
            a.negativeY,
            b.negativeY,
            t
        );

        float leftTarget = positiveYIsLeft
            ? positiveY
            : negativeY;

        float rightTarget = positiveYIsLeft
            ? negativeY
            : positiveY;

        // Discrete states change at their timestamps.
        DeploymentFrame current =
            renderedMissionTime >= b.met ? b : a;

        leftWingState = positiveYIsLeft
            ? current.positiveYState
            : current.negativeYState;

        rightWingState = positiveYIsLeft
            ? current.negativeYState
            : current.positiveYState;

        sadaAngleDegrees = Mathf.LerpAngle(
            a.sadaAngle,
            b.sadaAngle,
            t
        );

        antennaDeployed = current.antenna;
        antennaState = current.antennaStatus;

        // Manual override is only for debugging.
        if (manualOverrideActive)
        {
            float target = manualDeployed ? 1f : 0f;

            float speed =
                deploymentSpeed /
                Mathf.Max(1f, foldAngle);

            leftTarget = Mathf.MoveTowards(
                leftDeployment,
                target,
                speed * Time.deltaTime
            );

            rightTarget = Mathf.MoveTowards(
                rightDeployment,
                target,
                speed * Time.deltaTime
            );

            leftWingState = "MANUAL OVERRIDE";
            rightWingState = "MANUAL OVERRIDE";
        }

        // Detect physical deployment movement.
        bool deploying =
            leftTarget > leftDeployment + 0.00001f ||
            rightTarget > rightDeployment + 0.00001f;

        // Play deployment audio once when motion begins.
        if (deploying &&
            !wasDeploying &&
            wingAudio != null)
        {
            wingAudio.Play();
        }

        if (!deploying &&
            wasDeploying &&
            wingAudio != null)
        {
            wingAudio.Stop();
        }

        wasDeploying = deploying;

        ApplyWingPositions(
            leftTarget,
            rightTarget
        );
    }

    void ApplyWingPositions(
        float leftFraction,
        float rightFraction)
    {
        leftDeployment = Mathf.Clamp01(leftFraction);
        rightDeployment = Mathf.Clamp01(rightFraction);

        float leftAngle =
            -foldAngle * (1f - leftDeployment);

        float rightAngle =
            foldAngle * (1f - rightDeployment);

        leftHinge.localRotation =
            Quaternion.Euler(0f, 0f, leftAngle);

        rightHinge.localRotation =
            Quaternion.Euler(0f, 0f, rightAngle);
    }

    void OnDestroy()
    {
        if (dataManager != null)
        {
            dataManager.OnValidFrame -= ReceiveFrame;
        }
    }
}