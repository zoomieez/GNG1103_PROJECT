using UnityEngine;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

[DefaultExecutionOrder(600)]
public class SatelliteAttitudeVerifier : MonoBehaviour
{
    [Header("References")]
    public SatelliteController satelliteController;
    public SatelliteDataManager dataManager;

    [Header("Accuracy Requirements")]
    public float maximumAllowedError = 5f;
    public float preferredError = 1f;
    public float missionTimeTolerance = 0.001f;
    public float verificationInterval = 0.02f;

    [Header("Runtime Diagnostics")]
    public bool hasTelemetry;
    public bool isStale;
    public bool timeAligned;

    public float attitudeErrorDegrees;
    public float earthDirectionError;
    public float sunDirectionError;

    public float latestFrameDifference;
    public float missionTimeDifference;
    public float interpolationFraction;

    [Header("Accuracy Statistics")]
    public float maxAttitudeError;
    public float maxEarthDirectionError;
    public float maxSunDirectionError;
    public float averageAttitudeError;

    public int verifiedSamples;
    public int passedSamples;
    public int failedSamples;

    [Header("Verification Coverage")]
    public int verifiedFrames;
    public int acceptedFrames;
    public float verificationCoverage;
    public float samplePassRate;

    public string verificationStatus = "WAITING";

    private double totalAttitudeError;
    private float nextVerificationTime;

    private readonly List<TelemetrySample> history =
        new List<TelemetrySample>();

    private readonly HashSet<int> coveredFrames =
        new HashSet<int>();

    private class TelemetrySample
    {
        public int sequence;
        public float met;

        public Quaternion rotation;

        public Vector3 earthWorld;
        public Vector3 earthBody;

        public Vector3 sunWorld;
        public Vector3 sunBody;
    }

    void OnEnable()
    {
        if (dataManager != null)
        {
            dataManager.OnValidFrame += StoreFrame;

            if (dataManager.LatestFrame != null)
                StoreFrame(dataManager.LatestFrame);
        }
    }

    void OnDisable()
    {
        if (dataManager != null)
            dataManager.OnValidFrame -= StoreFrame;
    }

    void StoreFrame(JObject frame)
    {
        int sequence = (int)frame["seq"];

        if (history.Count > 0 &&
            sequence <= history[history.Count - 1].sequence)
            return;

        JToken q = frame.SelectToken(
            "attitude.q_body_to_eci"
        );

        Quaternion eciRotation = new Quaternion(
            (float)q[0],
            (float)q[1],
            (float)q[2],
            (float)q[3]
        ).normalized;

        // Independent coordinate conversion using
        // transformed basis vectors.
        Vector3 expectedForward = ConvertECI(
            eciRotation * Vector3.up
        );

        Vector3 expectedUp = ConvertECI(
            eciRotation * Vector3.forward
        );

        TelemetrySample sample = new TelemetrySample();

        sample.sequence = sequence;
        sample.met = (float)frame["met_s"];

        sample.rotation = Quaternion.LookRotation(
            expectedForward,
            expectedUp
        );

        sample.earthWorld = ConvertECI(
            -ReadVector(
                frame.SelectToken("orbit.pos_eci_km")
            ).normalized
        );

        sample.earthBody = ConvertECI(
            ReadVector(
                frame.SelectToken("earth.dir_body")
            )
        );

        sample.sunWorld = ConvertECI(
            ReadVector(
                frame.SelectToken("sun.dir_eci")
            )
        );

        sample.sunBody = ConvertECI(
            ReadVector(
                frame.SelectToken("sun.dir_body")
            )
        );

        history.Add(sample);

        // Keep recent frames only.
        while (history.Count > 256)
            history.RemoveAt(0);
    }

    void LateUpdate()
    {
        if (satelliteController == null ||
            dataManager == null)
            return;

        hasTelemetry = history.Count > 0;
        isStale = dataManager.isStale;

        acceptedFrames = dataManager.acceptedFrames;

        if (!hasTelemetry)
        {
            verificationStatus = "WAITING";
            return;
        }

        if (!satelliteController.hasTelemetry ||
            !satelliteController.useTelemetry)
        {
            verificationStatus = "CONTROLLER NOT READY";
            return;
        }

        if (isStale)
        {
            timeAligned = false;
            verificationStatus = "DATA STALE";
            return;
        }

        float now = Time.realtimeSinceStartup;

        if (now < nextVerificationTime)
            return;

        nextVerificationTime =
            now + Mathf.Max(0.001f, verificationInterval);

        float renderedMET =
            satelliteController.renderedMissionTime;

        TelemetrySample latest =
            history[history.Count - 1];

        missionTimeDifference = Mathf.Abs(
            latest.met - renderedMET
        );

        Quaternion actualRotation =
            satelliteController.transform.rotation *
            Quaternion.Inverse(
                Quaternion.Euler(
                    satelliteController.modelRotationOffset
                )
            );

        latestFrameDifference = Quaternion.Angle(
            actualRotation,
            latest.rotation
        );

        TelemetrySample a;
        TelemetrySample b;

        timeAligned = FindBracketingFrames(
            renderedMET,
            out a,
            out b
        );

        if (!timeAligned)
        {
            verificationStatus = "NO MATCHING TIMESTAMP";
            return;
        }

        float t = 0f;

        if (b.met > a.met)
        {
            t = Mathf.Clamp01(
                (renderedMET - a.met) /
                (b.met - a.met)
            );
        }

        interpolationFraction = t;

        // Independently reconstruct expected orientation.
        Quaternion expectedRotation =
            Quaternion.Slerp(
                a.rotation,
                b.rotation,
                t
            );

        attitudeErrorDegrees = Quaternion.Angle(
            actualRotation,
            expectedRotation
        );

        // Interpolate Earth direction vectors.
        Vector3 earthWorld = Vector3.Slerp(
            a.earthWorld,
            b.earthWorld,
            t
        ).normalized;

        Vector3 earthBody = Vector3.Slerp(
            a.earthBody,
            b.earthBody,
            t
        ).normalized;

        earthDirectionError = Vector3.Angle(
            earthWorld,
            actualRotation * earthBody
        );

        // Interpolate Sun direction vectors.
        Vector3 sunWorld = Vector3.Slerp(
            a.sunWorld,
            b.sunWorld,
            t
        ).normalized;

        Vector3 sunBody = Vector3.Slerp(
            a.sunBody,
            b.sunBody,
            t
        ).normalized;

        sunDirectionError = Vector3.Angle(
            sunWorld,
            actualRotation * sunBody
        );

        bool passed =
            attitudeErrorDegrees <= maximumAllowedError &&
            earthDirectionError <= maximumAllowedError &&
            sunDirectionError <= maximumAllowedError;

        bool preferred =
            attitudeErrorDegrees <= preferredError &&
            earthDirectionError <= preferredError &&
            sunDirectionError <= preferredError;

        if (!passed)
            verificationStatus = "FAILED";
        else if (preferred)
            verificationStatus = "EXCELLENT";
        else
            verificationStatus = "PASSED";

        verifiedSamples++;

        if (passed)
            passedSamples++;
        else
            failedSamples++;

        maxAttitudeError = Mathf.Max(
            maxAttitudeError,
            attitudeErrorDegrees
        );

        maxEarthDirectionError = Mathf.Max(
            maxEarthDirectionError,
            earthDirectionError
        );

        maxSunDirectionError = Mathf.Max(
            maxSunDirectionError,
            sunDirectionError
        );

        totalAttitudeError += attitudeErrorDegrees;

        averageAttitudeError = (float)(
            totalAttitudeError / verifiedSamples
        );

        // Track frames represented in verified intervals.
        coveredFrames.Add(a.sequence);
        coveredFrames.Add(b.sequence);

        verifiedFrames = coveredFrames.Count;

        verificationCoverage =
            acceptedFrames > 0
            ? 100f * verifiedFrames / acceptedFrames
            : 0f;

        samplePassRate =
            100f * passedSamples / verifiedSamples;

        // Stop collecting repeated final-state samples.
        if (dataManager.playbackFinished &&
            missionTimeDifference <= missionTimeTolerance)
        {
            enabled = false;
        }
    }

    bool FindBracketingFrames(
        float met,
        out TelemetrySample a,
        out TelemetrySample b)
    {
        a = null;
        b = null;

        if (history.Count == 0)
            return false;

        TelemetrySample first = history[0];

        TelemetrySample last =
            history[history.Count - 1];

        if (met < first.met - missionTimeTolerance ||
            met > last.met + missionTimeTolerance)
            return false;

        if (met <= first.met)
        {
            a = first;
            b = first;
            return true;
        }

        if (met >= last.met)
        {
            a = last;
            b = last;
            return true;
        }

        for (int i = history.Count - 2; i >= 0; i--)
        {
            if (history[i].met <= met &&
                history[i + 1].met >= met)
            {
                a = history[i];
                b = history[i + 1];

                return true;
            }
        }

        return false;
    }

    Vector3 ReadVector(JToken token)
    {
        return new Vector3(
            (float)token[0],
            (float)token[1],
            (float)token[2]
        );
    }

    Vector3 ConvertECI(Vector3 vector)
    {
        return new Vector3(
            vector.x,
            vector.z,
            vector.y
        );
    }

    [ContextMenu("Reset Accuracy Statistics")]
    public void ResetStatistics()
    {
        maxAttitudeError = 0f;
        maxEarthDirectionError = 0f;
        maxSunDirectionError = 0f;
        averageAttitudeError = 0f;

        verifiedSamples = 0;
        passedSamples = 0;
        failedSamples = 0;

        verifiedFrames = 0;
        verificationCoverage = 0f;
        samplePassRate = 0f;

        totalAttitudeError = 0;

        coveredFrames.Clear();
    }
}