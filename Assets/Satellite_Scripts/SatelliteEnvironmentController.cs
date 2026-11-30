using UnityEngine;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

[DefaultExecutionOrder(-50)]
public class SatelliteEnvironmentController : MonoBehaviour
{
    [Header("References")]
    public SatelliteDataManager dataManager;
    public SatelliteController satelliteController;
    public Transform earth;
    public Transform sun;
    public Light directionalLight;

    [Header("Earth Settings")]
    public float earthLongitudeOffset = 0f;

    [Header("Sun Settings")]
    public float sunDistance = 51000f;

    [Header("Runtime Diagnostics")]
    public bool hasEnvironmentData;
    public float renderedMissionTime;
    public float earthRotationDegrees;
    public Vector3 sunDirection;
    public bool inEclipse;
    public float sunFraction;
    public bool isStale;
    public string sunlightStatus = "WAITING";

    private Quaternion initialEarthRotation;

    private class EnvironmentFrame
    {
        public float met;
        public float gmst;
        public Vector3 sunDirection;
        public bool eclipse;
        public float fraction;
    }

    private List<EnvironmentFrame> frames =
        new List<EnvironmentFrame>();

    void Start()
    {
        if (dataManager == null ||
            satelliteController == null ||
            earth == null ||
            sun == null ||
            directionalLight == null)
        {
            Debug.LogError(
                "Environment controller references missing."
            );

            enabled = false;
            return;
        }

        initialEarthRotation = earth.rotation;

        dataManager.OnValidFrame += ReceiveFrame;

        if (dataManager.LatestFrame != null)
        {
            ReceiveFrame(dataManager.LatestFrame);
        }
    }

    void ReceiveFrame(JObject frame)
    {
        JToken direction =
            frame.SelectToken("sun.dir_eci");

        EnvironmentFrame next =
            new EnvironmentFrame();

        next.met =
            (float)frame["met_s"];

        next.gmst =
            (float)frame.SelectToken(
                "earth.gmst_deg"
            );

        // Convert ECI coordinates to Unity.
        next.sunDirection = new Vector3(
            (float)direction[0],
            (float)direction[2],
            (float)direction[1]
        ).normalized;

        next.eclipse =
            (bool)frame.SelectToken(
                "sun.in_eclipse"
            );

        next.fraction =
            (float)frame.SelectToken(
                "sun.sun_fraction"
            );

        if (frames.Count > 0 &&
            next.met <= frames[frames.Count - 1].met)
        {
            return;
        }

        frames.Add(next);

        hasEnvironmentData = true;
    }

    void LateUpdate()
    {
        if (dataManager == null)
            return;

        isStale = dataManager.isStale;

        if (!hasEnvironmentData ||
            !satelliteController.hasTelemetry)
            return;

        renderedMissionTime =
            satelliteController.renderedMissionTime;

        // Find the frames surrounding the
        // currently rendered mission time.
        while (frames.Count > 2 &&
               frames[1].met <= renderedMissionTime)
        {
            frames.RemoveAt(0);
        }

        EnvironmentFrame a = frames[0];

        EnvironmentFrame b =
            frames.Count > 1 ? frames[1] : a;

        float t = 0f;

        if (b.met > a.met)
        {
            t = Mathf.Clamp01(
                (renderedMissionTime - a.met) /
                (b.met - a.met)
            );
        }

        // Smooth Earth rotation.
        earthRotationDegrees = Mathf.Repeat(
            Mathf.LerpAngle(a.gmst, b.gmst, t),
            360f
        );

        // Smooth Sun direction.
        sunDirection = Vector3.Slerp(
            a.sunDirection,
            b.sunDirection,
            t
        ).normalized;

        sunFraction = Mathf.Lerp(
            a.fraction,
            b.fraction,
            t
        );

        // Discrete eclipse status changes at
        // the corresponding telemetry timestamp.
        inEclipse =
            renderedMissionTime >= b.met
            ? b.eclipse
            : a.eclipse;

        // Rotate Earth using the ECI-to-Unity
        // handedness conversion.
        earth.rotation =
            Quaternion.AngleAxis(
                -earthRotationDegrees +
                earthLongitudeOffset,
                Vector3.up
            ) * initialEarthRotation;

        // Position the visual Sun.
        sun.position =
            earth.position +
            sunDirection * sunDistance;

        // Light travels from the Sun toward Earth.
        Vector3 lightDirection = -sunDirection;

        Vector3 up = Vector3.up;

        if (Mathf.Abs(
            Vector3.Dot(lightDirection, up)) > 0.99f)
        {
            up = Vector3.forward;
        }

        directionalLight.transform.rotation =
            Quaternion.LookRotation(
                lightDirection,
                up
            );

        // Authoritative illumination status.
        if (inEclipse)
        {
            sunlightStatus = "ECLIPSED";
        }
        else if (sunFraction < 0.999f)
        {
            sunlightStatus = "PARTIAL SUNLIGHT";
        }
        else
        {
            sunlightStatus = "SUNLIT";
        }
    }

    void OnDestroy()
    {
        if (dataManager != null)
        {
            dataManager.OnValidFrame -= ReceiveFrame;
        }
    }
}