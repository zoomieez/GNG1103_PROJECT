using UnityEngine;

[DefaultExecutionOrder(200)]
public class SatelliteArticulationController : MonoBehaviour
{
    [Header("Telemetry Reference")]
    public SolarPanelDeployment deployment;

    [Header("Solar Array Tracking")]
    public Transform leftSolarPanel;
    public Transform rightSolarPanel;

    public Vector3 trackingAxis = new Vector3(1, 0, 0);

    public float leftTrackingDirection = 1f;
    public float rightTrackingDirection = -1f;

    public bool trackOnlyWhenDeployed = true;

    [Header("Antenna Deployment")]
    public Transform antenna1;
    public Transform antenna2;

    public Vector3 antenna1StowedOffset =
        new Vector3(0, 0, -90);

    public Vector3 antenna2StowedOffset =
        new Vector3(0, 0, 90);

    [Header("Runtime Diagnostics")]
    public bool hasArticulationData;
    public float sadaAngleDegrees;
    public float appliedLeftAngle;
    public float appliedRightAngle;
    public bool antennaDeployed;
    public string antennaState = "WAITING";
    public bool isStale;

    private Quaternion leftOriginal;
    private Quaternion rightOriginal;
    private Quaternion antenna1Original;
    private Quaternion antenna2Original;

    void Start()
    {
        if (deployment == null ||
            leftSolarPanel == null ||
            rightSolarPanel == null ||
            antenna1 == null ||
            antenna2 == null)
        {
            Debug.LogError("Articulation references missing!");
            enabled = false;
            return;
        }

        leftOriginal = leftSolarPanel.localRotation;
        rightOriginal = rightSolarPanel.localRotation;

        antenna1Original = antenna1.localRotation;
        antenna2Original = antenna2.localRotation;

        antenna1.localRotation =
            antenna1Original *
            Quaternion.Euler(antenna1StowedOffset);

        antenna2.localRotation =
            antenna2Original *
            Quaternion.Euler(antenna2StowedOffset);
    }

    void LateUpdate()
    {
        isStale = deployment.isStale;

        if (!deployment.hasDeploymentData)
            return;

        hasArticulationData = true;

        sadaAngleDegrees = deployment.sadaAngleDegrees;
        antennaDeployed = deployment.antennaDeployed;
        antennaState = deployment.antennaState;

        appliedLeftAngle = 0f;
        appliedRightAngle = 0f;

        if (!trackOnlyWhenDeployed ||
            deployment.leftDeployment >= 0.999f)
        {
            appliedLeftAngle =
                sadaAngleDegrees * leftTrackingDirection;
        }

        if (!trackOnlyWhenDeployed ||
            deployment.rightDeployment >= 0.999f)
        {
            appliedRightAngle =
                sadaAngleDegrees * rightTrackingDirection;
        }

        leftSolarPanel.localRotation =
            leftOriginal *
            Quaternion.AngleAxis(
                appliedLeftAngle,
                trackingAxis.normalized
            );

        rightSolarPanel.localRotation =
            rightOriginal *
            Quaternion.AngleAxis(
                appliedRightAngle,
                trackingAxis.normalized
            );

        if (antennaDeployed)
        {
            antenna1.localRotation = antenna1Original;
            antenna2.localRotation = antenna2Original;
        }
        else
        {
            antenna1.localRotation =
                antenna1Original *
                Quaternion.Euler(antenna1StowedOffset);

            antenna2.localRotation =
                antenna2Original *
                Quaternion.Euler(antenna2StowedOffset);
        }
    }
}