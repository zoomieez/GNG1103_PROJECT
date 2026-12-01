using UnityEngine;

[DefaultExecutionOrder(500)]
public class SatelliteWarningManager : MonoBehaviour
{
    [Header("References")]
    public SatelliteDataManager dataManager;

    [Header("Notification Settings")]
    public float notificationDuration = 3f;
    public float bannerWidth = 500f;
    public float topMargin = 20f;

    [Header("Runtime Diagnostics")]
    public string activeNotification = "NONE";
    public bool networkErrorReported;

    private int previousAccepted;
    private int previousRejected;
    private int previousFailures;

    private bool recoveryPending;
    private int acceptedAtOutage;

    private float rejectedUntil;
    private float restoredUntil;

    private string detail;
    private Color accent;

    [Header("VR Interface")]
    public bool showDesktopUI = true;

    public string NotificationTitle => activeNotification;
    public string NotificationDetail => detail;
    public Color NotificationColor => accent;

    private GUIStyle titleStyle;
    private GUIStyle detailStyle;

    void Start()
    {
        if (dataManager == null)
        {
            Debug.LogError(
                "Assign Data Manager to SatelliteWarningManager!",
                this
            );

            enabled = false;
            return;
        }

        previousAccepted = dataManager.acceptedFrames;
        previousRejected = dataManager.rejectedFrames;
        previousFailures = dataManager.connectionFailures;
    }

    void LateUpdate()
    {
        if (dataManager == null)
            return;

        float now = Time.realtimeSinceStartup;

        bool live =
            dataManager.inputMode !=
            SatelliteDataManager.InputMode.FilePlayback;

        bool stale = dataManager.isStale;
        bool complete = dataManager.playbackFinished;

        bool rejected =
            dataManager.rejectedFrames > previousRejected;

        bool newFailure =
            live &&
            dataManager.connectionFailures > previousFailures;

        bool disconnected =
            live &&
            !dataManager.networkConnected &&
            !complete;

        bool initialConnection =
            disconnected &&
            dataManager.successfulConnections == 0 &&
            dataManager.connectionFailures == 0;

        networkErrorReported =
            disconnected && !initialConnection;

        if (rejected)
        {
            rejectedUntil =
                now + notificationDuration;
        }

        if (!complete &&
            (stale || networkErrorReported || newFailure))
        {
            if (!recoveryPending || newFailure)
            {
                acceptedAtOutage = previousAccepted;
            }

            recoveryPending = true;
            restoredUntil = 0f;
        }

        // Recovery requires actual valid telemetry.
        if (recoveryPending &&
            !stale &&
            !disconnected &&
            !complete &&
            dataManager.acceptedFrames > acceptedAtOutage)
        {
            recoveryPending = false;

            restoredUntil =
                now + Mathf.Max(
                    0.1f,
                    notificationDuration
                );
        }

        previousAccepted = dataManager.acceptedFrames;
        previousRejected = dataManager.rejectedFrames;
        previousFailures = dataManager.connectionFailures;

        Color red = new Color(1f, .35f, .35f);
        Color amber = new Color(1f, .76f, .35f);
        Color green = new Color(.35f, .9f, .6f);
        Color blue = new Color(.4f, .75f, 1f);

        // Notification priority.
        if (complete)
        {
            SetNotice(
                live
                    ? "MISSION TRANSMISSION COMPLETE"
                    : "MISSION PLAYBACK COMPLETE",
                "Last accepted satellite state retained",
                green
            );
        }
        else if (initialConnection)
        {
            SetNotice(
                "CONNECTING TO TELEMETRY SERVER",
                "Establishing network connection",
                blue
            );
        }
        else if (networkErrorReported)
        {
            SetNotice(
                "NETWORK CONNECTION LOST",
                "Automatically attempting to reconnect",
                red
            );
        }
        else if (stale)
        {
            SetNotice(
                "WARNING - TELEMETRY STALE",
                "No valid data for " +
                dataManager.dataAge.ToString("F1") + " s",
                red
            );
        }
        else if (live &&
                 (recoveryPending ||
                  dataManager.LatestFrame == null))
        {
            SetNotice(
                "WAITING FOR TELEMETRY",
                "Connected; awaiting valid mission data",
                blue
            );
        }
        else if (now < restoredUntil)
        {
            SetNotice(
                "TELEMETRY RESTORED",
                "Valid mission data is being received",
                green
            );
        }
        else if (now < rejectedUntil)
        {
            SetNotice(
                "INVALID DATA REJECTED",
                "Rejected frames: " +
                dataManager.rejectedFrames,
                amber
            );
        }
        else
        {
            SetNotice("NONE", "", Color.white);
        }
    }

    void SetNotice(
        string title,
        string message,
        Color color)
    {
        activeNotification = title;
        detail = message;
        accent = color;
    }

    void OnGUI()
    {
        if (!showDesktopUI)
            return;

        if (activeNotification == "NONE" ||
            Event.current.type != EventType.Repaint)
            return;

        Color oldColor = GUI.color;
        Color oldContent = GUI.contentColor;
        int oldDepth = GUI.depth;

        try
        {
            GUI.depth = -600;
            GUI.contentColor = Color.white;

            if (titleStyle == null ||
                detailStyle == null)
            {
                titleStyle =
                    new GUIStyle(GUI.skin.label);

                titleStyle.fontSize = 21;
                titleStyle.fontStyle = FontStyle.Bold;

                titleStyle.alignment =
                    TextAnchor.MiddleCenter;

                detailStyle =
                    new GUIStyle(GUI.skin.label);

                detailStyle.fontSize = 16;

                detailStyle.alignment =
                    TextAnchor.MiddleCenter;

                detailStyle.normal.textColor =
                    Color.white;
            }

            float width =
                Mathf.Min(
                    bannerWidth,
                    Screen.width - 20f
                );

            float x =
                (Screen.width - width) / 2f;

            float y = topMargin;

            // Banner background.
            GUI.color =
                new Color(.04f, .08f, .15f, .97f);

            GUI.DrawTexture(
                new Rect(x, y, width, 78f),
                Texture2D.whiteTexture
            );

            // Coloured accent line.
            GUI.color = accent;

            GUI.DrawTexture(
                new Rect(x, y, width, 3f),
                Texture2D.whiteTexture
            );

            // Notification title.
            GUI.color = Color.white;
            titleStyle.normal.textColor = accent;

            GUI.Label(
                new Rect(x, y + 8f, width, 32f),
                activeNotification,
                titleStyle
            );

            // Notification description.
            GUI.Label(
                new Rect(x, y + 40f, width, 28f),
                detail,
                detailStyle
            );
        }
        finally
        {
            GUI.color = oldColor;
            GUI.contentColor = oldContent;
            GUI.depth = oldDepth;
        }
    }
}