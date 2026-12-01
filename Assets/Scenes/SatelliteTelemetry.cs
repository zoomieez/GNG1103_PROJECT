using UnityEngine;
using System;

[DefaultExecutionOrder(300)]
public class SatelliteTelemetry : MonoBehaviour
{
    [Header("Objects")]
    public Transform satellite;
    public Transform earth;
    public Transform sun;

    [Header("Telemetry References")]
    public SatelliteDataManager dataManager;
    public SatelliteController satelliteController;

    [Header("Sidebar Settings")]
    public bool showDesktopUI = true;
    public float panelWidth = 400f;
    public float slideSpeed = 12f;
    public int fontSize = 20;

    [Header("Satellite Components")]
    public SolarPanelDeployment solarPanelDeployment;
    public bool solarWingsDeployed = false;
    public bool antennaDeployed = true;

    [Header("Mission Status")]
    public bool missionNominal = true;

    [Header("Sunlight")]
    public bool sunlightConfigured = false;
    public bool satelliteSunlit = false;

    [Header("Position Updates")]
    public float updateInterval = 0.1f;

    [Header("Warning Settings")]
    public bool showStaleWarning = true;
    public bool showCompletionNotice = true;

    [Header("Runtime Diagnostics")]
    public float altitude;
    public Vector3 rotation;
    public float attitudeError;
    public float missionTime;
    public bool hasTelemetry;
    public bool isStale;
    public bool playbackComplete;

    private float earthRadius = 7000f;
    private Vector3 earthCenter;

    private DateTime lastPositionUpdate;
    private bool hasReceivedUpdate;
    private long previousAcceptedFrames = 0;

    private float nextUpdateTime;

    private bool panelOpen = false;
    private float panelX;
    private bool dragging = false;
    private float lastMouseX;
    private float dragDistance;

    private Vector2 scrollPosition;

    private GUIStyle titleStyle;
    private GUIStyle headingStyle;
    private GUIStyle textStyle;
    private GUIStyle tabStyle;
    private GUIStyle valueStyle;
    private GUIStyle warningStyle;
    private GUIStyle warningDetailStyle;

    private Color panelColor =
        new Color(0.04f, 0.08f, 0.15f, 0.96f);

    private Color tabColor =
        new Color(0.10f, 0.20f, 0.34f, 0.98f);

    private Color green =
        new Color(0.35f, 0.90f, 0.60f);

    private Color red =
        new Color(1f, 0.35f, 0.35f);

    private Color yellow =
        new Color(1f, 0.80f, 0.35f);

    void Start()
    {
        panelWidth = Mathf.Max(280f, panelWidth);
        updateInterval = Mathf.Max(0.05f, updateInterval);

        panelX = -panelWidth;

        if (satellite == null ||
            earth == null ||
            dataManager == null ||
            satelliteController == null ||
            solarPanelDeployment == null)
        {
            Debug.LogError(
                "SatelliteTelemetry references missing!"
            );

            enabled = false;
            return;
        }

        CalculateEarthDimensions();
        UpdateTelemetry();
    }

    void CalculateEarthDimensions()
    {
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

        if (found)
        {
            earthRadius = Mathf.Max(
                bounds.extents.x,
                bounds.extents.y,
                bounds.extents.z
            );
        }
    }

    void Update()
    {
        float targetX =
            panelOpen ? 0f : -panelWidth;

        if (!dragging)
        {
            panelX = Mathf.Lerp(
                panelX,
                targetX,
                Mathf.Clamp01(
                    slideSpeed * Time.unscaledDeltaTime
                )
            );
        }
    }

    void LateUpdate()
    {
        // Monitor connection status every frame.
        playbackComplete = dataManager.playbackFinished;

        isStale =
            dataManager.isStale &&
            !playbackComplete;

        hasTelemetry =
            satelliteController.hasTelemetry;

        missionNominal =
            hasTelemetry && !isStale;

        // Only update the timestamp when a new
        // valid telemetry frame has been accepted.
        if (dataManager.acceptedFrames >
            previousAcceptedFrames)
        {
            lastPositionUpdate = DateTime.Now;
            hasReceivedUpdate = true;
        }

        previousAcceptedFrames =
            dataManager.acceptedFrames;

        if (Time.unscaledTime >= nextUpdateTime)
        {
            UpdateTelemetry();

            nextUpdateTime =
                Time.unscaledTime + updateInterval;
        }
    }

    void UpdateTelemetry()
    {
        hasTelemetry =
            satelliteController.hasTelemetry;

        if (hasTelemetry)
        {
            altitude =
                satelliteController.renderedAltitudeKm;

            missionTime =
                satelliteController.renderedMissionTime;

            attitudeError =
                satelliteController.attitudeErrorDegrees;

            rotation = satellite.eulerAngles;
        }

        if (satelliteController.earthRadiusUnits > 0f)
        {
            earthRadius =
                satelliteController.earthRadiusUnits;
        }

        sunlightConfigured = sun != null;

        satelliteSunlit =
            sunlightConfigured && CheckSunlight();

        if (solarPanelDeployment.hasDeploymentData)
        {
            solarWingsDeployed =
                solarPanelDeployment.IsDeployed;

            antennaDeployed =
                solarPanelDeployment.antennaDeployed;
        }
    }

    bool CheckSunlight()
    {
        Vector3 start = satellite.position;
        Vector3 direction = sun.position - start;

        float distanceToSun = direction.magnitude;

        if (distanceToSun < 0.001f)
            return true;

        direction.Normalize();

        Vector3 offset = start - earthCenter;

        float b = Vector3.Dot(offset, direction);

        float c =
            Vector3.Dot(offset, offset) -
            earthRadius * earthRadius;

        float discriminant = b * b - c;

        if (discriminant < 0f)
            return true;

        float root = Mathf.Sqrt(discriminant);

        float nearIntersection = -b - root;
        float farIntersection = -b + root;

        bool blocked =
            (nearIntersection >= 0f &&
             nearIntersection < distanceToSun) ||
            (farIntersection >= 0f &&
             farIntersection < distanceToSun);

        return !blocked;
    }

    void OnGUI()
    {
        if (!showDesktopUI)
            return;

        if (dataManager == null ||
            satelliteController == null ||
            solarPanelDeployment == null)
            return;

        InitializeStyles();

        GUI.color = Color.white;
        GUI.contentColor = Color.white;

        DrawSidebar();

        if (isStale && showStaleWarning)
        {
            DrawNotification(
                "WARNING — TELEMETRY STALE",
                "Holding last valid mission state",
                red
            );
        }
        else if (playbackComplete &&
                 showCompletionNotice)
        {
            DrawNotification(
                "MISSION PLAYBACK COMPLETE",
                "Final mission state retained",
                green
            );
        }
    }

    void DrawSidebar()
    {
        float tabWidth = 42f;
        float tabHeight = 120f;

        Rect panel = new Rect(
            panelX,
            0f,
            panelWidth,
            Screen.height
        );

        Rect tab = new Rect(
            panelX + panelWidth,
            (Screen.height - tabHeight) / 2f,
            tabWidth,
            tabHeight
        );

        HandleTabInput(tab);

        DrawRectangle(panel, panelColor);
        DrawRectangle(tab, tabColor);

        if (isStale)
        {
            DrawRectangle(
                new Rect(tab.x, tab.y, 4f, tab.height),
                red
            );
        }

        GUI.Label(
            tab,
            panelOpen ? "<" : ">",
            tabStyle
        );

        GUI.BeginGroup(panel);

        float x = 20f;
        float width = panelWidth - 40f;

        GUI.Label(
            new Rect(x, 20f, width, 40f),
            "SATELLITE MONITOR",
            titleStyle
        );

        string status;
        Color statusColor;

        if (playbackComplete)
        {
            status = "PLAYBACK COMPLETE";
            statusColor = green;
        }
        else if (isStale)
        {
            status = "TELEMETRY STALE";
            statusColor = red;
        }
        else if (!hasTelemetry)
        {
            status = "WAITING FOR DATA";
            statusColor = yellow;
        }
        else
        {
            status = "LIVE TELEMETRY";
            statusColor = green;
        }

        valueStyle.normal.textColor = statusColor;

        GUI.Label(
            new Rect(x, 65f, width, 30f),
            status,
            valueStyle
        );

        DrawRectangle(
            new Rect(x, 105f, width, 1f),
            new Color(0.3f, 0.4f, 0.55f)
        );

        GUILayout.BeginArea(
            new Rect(
                x,
                120f,
                width,
                Mathf.Max(50f, Screen.height - 140f)
            )
        );

        scrollPosition =
            GUILayout.BeginScrollView(scrollPosition);

        DrawHeading("ALTITUDE & ORIENTATION");

        DrawValue(
            "Altitude",
            hasTelemetry
                ? altitude.ToString("F2") + " km"
                : "--"
        );

        DrawValue(
            "Rotation X",
            hasTelemetry
                ? rotation.x.ToString("F2") + "°"
                : "--"
        );

        DrawValue(
            "Rotation Y",
            hasTelemetry
                ? rotation.y.ToString("F2") + "°"
                : "--"
        );

        DrawValue(
            "Rotation Z",
            hasTelemetry
                ? rotation.z.ToString("F2") + "°"
                : "--"
        );

        DrawValue(
            "Attitude error",
            hasTelemetry
                ? attitudeError.ToString("F3") + "°"
                : "--",
            attitudeError > 5f ? red : green
        );

        DrawSeparator();

        DrawHeading("SATELLITE COMPONENTS");

        if (solarPanelDeployment.hasDeploymentData)
        {
            DrawWing(
                "Left solar wing",
                solarPanelDeployment.leftDeployment
            );

            DrawValue(
                "State",
                solarPanelDeployment.leftWingState
            );

            GUILayout.Space(8f);

            DrawWing(
                "Right solar wing",
                solarPanelDeployment.rightDeployment
            );

            DrawValue(
                "State",
                solarPanelDeployment.rightWingState
            );

            GUILayout.Space(8f);

            DrawValue(
                "Antenna",
                solarPanelDeployment.antennaState,
                antennaDeployed ? green : yellow
            );

            DrawValue(
                "SADA angle",
                solarPanelDeployment.sadaAngleDegrees
                    .ToString("F2") + "°"
            );
        }
        else
        {
            GUILayout.Label(
                "Waiting for deployment data...",
                textStyle
            );
        }

        DrawSeparator();

        DrawHeading("MISSION STATUS");

        string missionStatus =
            playbackComplete ? "COMPLETE" :
            isStale ? "DATA STALE" :
            !hasTelemetry ? "WAITING" :
            "ACTIVE";

        DrawValue(
            "Mission",
            missionStatus,
            isStale ? red :
            !hasTelemetry ? yellow : green
        );

        string sunlightStatus =
            !sunlightConfigured ? "NOT CONFIGURED" :
            satelliteSunlit ? "SUNLIT" : "ECLIPSED";

        DrawValue(
            "Sunlight",
            sunlightStatus,
            satelliteSunlit ? yellow : Color.white
        );

        DrawValue(
            "Mission elapsed",
            hasTelemetry
                ? FormatMissionTime(missionTime)
                : "--"
        );

        DrawSeparator();

        DrawHeading("DATA DIAGNOSTICS");

        DrawValue(
            "Receiver",
            dataManager.dataStatus,
            statusColor
        );

        DrawValue(
            "Data age",
            playbackComplete ? "COMPLETE" :
            !hasReceivedUpdate ? "--" :
            dataManager.dataAge.ToString("F3") + " s",
            isStale ? red : Color.white
        );

        DrawValue(
            "Accepted frames",
            dataManager.acceptedFrames.ToString(),
            green
        );

        DrawValue(
            "Rejected frames",
            dataManager.rejectedFrames.ToString(),
            dataManager.rejectedFrames > 0
                ? red : Color.white
        );

        DrawValue(
            "Dropped frames",
            dataManager.droppedFrames.ToString(),
            dataManager.droppedFrames > 0
                ? yellow : Color.white
        );

        DrawValue(
            "Last received",
            hasReceivedUpdate
                ? lastPositionUpdate.ToString("HH:mm:ss")
                : "--"
        );

        GUILayout.Space(15f);

        GUILayout.EndScrollView();
        GUILayout.EndArea();

        GUI.EndGroup();
    }

    void DrawNotification(
        string title,
        string detail,
        Color accent
    )
    {
        int oldDepth = GUI.depth;
        GUI.depth = -500;

        float width =
            Mathf.Min(500f, Screen.width - 40f);

        float height = 78f;

        float x = (Screen.width - width) / 2f;
        float y = 20f;

        Rect background =
            new Rect(x, y, width, height);

        DrawRectangle(
            background,
            new Color(0.04f, 0.06f, 0.10f, 0.97f)
        );

        DrawRectangle(
            new Rect(x, y, width, 3f),
            accent
        );

        warningStyle.normal.textColor = accent;

        GUI.Label(
            new Rect(x, y + 10f, width, 30f),
            title,
            warningStyle
        );

        GUI.Label(
            new Rect(x, y + 40f, width, 25f),
            detail,
            warningDetailStyle
        );

        GUI.depth = oldDepth;
    }

    void DrawHeading(string heading)
    {
        GUILayout.Space(6f);
        GUILayout.Label(heading, headingStyle);
        GUILayout.Space(8f);
    }

    void DrawValue(string label, string value)
    {
        DrawValue(label, value, Color.white);
    }

    void DrawValue(
        string label,
        string value,
        Color color
    )
    {
        GUILayout.BeginHorizontal();

        GUILayout.Label(
            label,
            textStyle,
            GUILayout.Width(panelWidth * 0.43f)
        );

        valueStyle.normal.textColor = color;

        GUILayout.Label(
            value,
            valueStyle,
            GUILayout.ExpandWidth(true)
        );

        GUILayout.EndHorizontal();

        GUILayout.Space(4f);
    }

    void DrawWing(string label, float fraction)
    {
        fraction = Mathf.Clamp01(fraction);

        DrawValue(
            label,
            (fraction * 100f).ToString("F1") + "%",
            fraction >= 0.999f ? green : yellow
        );

        Rect bar = GUILayoutUtility.GetRect(
            10f,
            7f,
            GUILayout.ExpandWidth(true)
        );

        DrawRectangle(
            bar,
            new Color(0.16f, 0.23f, 0.34f)
        );

        DrawRectangle(
            new Rect(
                bar.x,
                bar.y,
                bar.width * fraction,
                bar.height
            ),
            fraction >= 0.999f ? green : yellow
        );

        GUILayout.Space(5f);
    }

    void DrawSeparator()
    {
        GUILayout.Space(12f);

        Rect line = GUILayoutUtility.GetRect(
            10f,
            1f,
            GUILayout.ExpandWidth(true)
        );

        DrawRectangle(
            line,
            new Color(0.25f, 0.35f, 0.48f)
        );

        GUILayout.Space(12f);
    }

    void DrawRectangle(Rect rect, Color color)
    {
        Color previous = GUI.color;

        GUI.color = color;

        GUI.DrawTexture(
            rect,
            Texture2D.whiteTexture
        );

        GUI.color = previous;
    }

    string FormatMissionTime(float seconds)
    {
        TimeSpan time =
            TimeSpan.FromSeconds(Mathf.Max(0f, seconds));

        return string.Format(
            "{0:00}:{1:00}:{2:00}",
            (int)time.TotalHours,
            time.Minutes,
            time.Seconds
        );
    }

    void HandleTabInput(Rect tab)
    {
        Event e = Event.current;

        if (e.type == EventType.MouseDown &&
            e.button == 0 &&
            tab.Contains(e.mousePosition))
        {
            dragging = true;
            dragDistance = 0f;
            lastMouseX = e.mousePosition.x;
            e.Use();
        }

        if (dragging &&
            e.type == EventType.MouseDrag)
        {
            float delta =
                e.mousePosition.x - lastMouseX;

            dragDistance += Mathf.Abs(delta);

            panelX = Mathf.Clamp(
                panelX + delta,
                -panelWidth,
                0f
            );

            lastMouseX = e.mousePosition.x;

            e.Use();
        }

        if (dragging &&
            e.type == EventType.MouseUp &&
            e.button == 0)
        {
            dragging = false;

            if (dragDistance < 5f)
            {
                panelOpen = !panelOpen;
            }
            else
            {
                panelOpen =
                    panelX > -panelWidth / 2f;
            }

            e.Use();
        }
    }

    void InitializeStyles()
    {
        if (titleStyle != null &&
            headingStyle != null &&
            textStyle != null &&
            valueStyle != null &&
            tabStyle != null &&
            warningStyle != null &&
            warningDetailStyle != null)
        {
            return;
        }

        titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.fontSize = 25;
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.normal.textColor = Color.white;

        headingStyle = new GUIStyle(GUI.skin.label);
        headingStyle.fontSize = 18;
        headingStyle.fontStyle = FontStyle.Bold;

        headingStyle.normal.textColor =
            new Color(0.55f, 0.78f, 1f);

        textStyle = new GUIStyle(GUI.skin.label);
        textStyle.fontSize = fontSize;
        textStyle.wordWrap = true;

        textStyle.normal.textColor =
            new Color(0.82f, 0.87f, 0.94f);

        valueStyle = new GUIStyle(GUI.skin.label);
        valueStyle.fontSize = fontSize;
        valueStyle.wordWrap = true;
        valueStyle.normal.textColor = Color.white;

        tabStyle = new GUIStyle(GUI.skin.label);
        tabStyle.fontSize = 30;
        tabStyle.fontStyle = FontStyle.Bold;
        tabStyle.normal.textColor = Color.white;
        tabStyle.alignment = TextAnchor.MiddleCenter;

        warningStyle = new GUIStyle(GUI.skin.label);
        warningStyle.fontSize = 22;
        warningStyle.fontStyle = FontStyle.Bold;
        warningStyle.alignment = TextAnchor.MiddleCenter;

        warningDetailStyle =
            new GUIStyle(GUI.skin.label);

        warningDetailStyle.fontSize = 16;

        warningDetailStyle.alignment =
            TextAnchor.MiddleCenter;

        warningDetailStyle.normal.textColor =
            Color.white;
    }
}