using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;

[DefaultExecutionOrder(400)]
public class VRTelemetrySidebar : MonoBehaviour
{
    [Header("References")]
    public SatelliteTelemetry telemetry;
    public Canvas vrCanvas;

    [Header("Sidebar Settings")]
    public float panelWidth = 540f;
    public float panelHeight = 850f;
    public float horizontalOffset = 0f;
    public float slideSpeed = 12f;
    public float updateInterval = 0.1f;
    public bool startOpen = false;

    [Header("Appearance")]
    public TMP_FontAsset font;
    public int titleFontSize = 32;
    public int headingFontSize = 27;
    public int textFontSize = 26;

    [Header("Runtime Diagnostics")]
    public bool panelOpen;
    public int currentPage;
    public string currentSection;
    public bool interfaceCreated;

    private RectTransform root;
    private RectTransform panel;
    private RectTransform tab;

    private CanvasGroup panelGroup;

    private TextMeshProUGUI tabText;
    private TextMeshProUGUI statusText;
    private TextMeshProUGUI pageText;
    private TextMeshProUGUI sectionText;

    private RectTransform notification;
    private TextMeshProUGUI notificationTitle;
    private TextMeshProUGUI notificationDetail;
    private Image notificationAccent;

    private RectTransform[] pages;

    private Dictionary<string, TextMeshProUGUI> values =
        new Dictionary<string, TextMeshProUGUI>();

    private Image leftWingBar;
    private Image rightWingBar;

    private Button previousButton;
    private Button nextButton;

    private float slideProgress;
    private float nextUpdateTime;

    private long previousAcceptedFrames;
    private bool hasReceivedUpdate;
    private DateTime lastReceived;

    private readonly Color panelColor =
        new Color(0.04f, 0.08f, 0.15f, 0.96f);

    private readonly Color buttonColor =
        new Color(0.10f, 0.20f, 0.34f, 0.98f);

    private readonly Color headingColor =
        new Color(0.55f, 0.78f, 1f);

    private readonly Color labelColor =
        new Color(0.82f, 0.87f, 0.94f);

    private readonly Color green =
        new Color(0.35f, 0.90f, 0.60f);

    private readonly Color red =
        new Color(1f, 0.35f, 0.35f);

    private readonly Color yellow =
        new Color(1f, 0.80f, 0.35f);

    private readonly string[] sectionNames =
    {
        "ALTITUDE & ORIENTATION",
        "SATELLITE COMPONENTS",
        "MISSION STATUS",
        "DATA DIAGNOSTICS"
    };

    void Start()
    {
        if (telemetry == null ||
            vrCanvas == null ||
            telemetry.dataManager == null ||
            telemetry.satelliteController == null ||
            telemetry.solarPanelDeployment == null)
        {
            Debug.LogError(
                "VRTelemetrySidebar: Missing references!"
            );

            enabled = false;
            return;
        }

        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        if (font == null)
        {
            Debug.LogError(
                "VRTelemetrySidebar: TMP font missing!"
            );

            enabled = false;
            return;
        }

        panelOpen = startOpen;

        slideProgress = startOpen ? 1f : 0f;

        CreateInterface();

        SetPage(0);

        UpdatePanelPosition();

        RefreshTelemetry();

        interfaceCreated = true;
    }

    void LateUpdate()
    {
        if (!interfaceCreated)
            return;

        float target = panelOpen ? 1f : 0f;

        slideProgress = Mathf.Lerp(
            slideProgress,
            target,
            Mathf.Clamp01(
                slideSpeed * Time.unscaledDeltaTime
            )
        );

        if (Mathf.Abs(slideProgress - target) < 0.001f)
            slideProgress = target;

        UpdatePanelPosition();

        long accepted =
            telemetry.dataManager.acceptedFrames;

        if (accepted > previousAcceptedFrames)
        {
            lastReceived = DateTime.Now;
            hasReceivedUpdate = true;
        }

        previousAcceptedFrames = accepted;

        if (Time.unscaledTime >= nextUpdateTime)
        {
            RefreshTelemetry();

            nextUpdateTime =
                Time.unscaledTime +
                Mathf.Max(0.05f, updateInterval);
        }
    }

    void CreateInterface()
    {
        root = CreateRect(
            "VR Telemetry Interface",
            vrCanvas.transform
        );

        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        panel = CreateRect(
            "Telemetry Panel",
            root
        );

        panel.anchorMin = new Vector2(0f, 0.5f);
        panel.anchorMax = new Vector2(0f, 0.5f);
        panel.pivot = new Vector2(0f, 0.5f);

        panel.sizeDelta =
            new Vector2(panelWidth, panelHeight);

        AddImage(panel, panelColor, false);

        panelGroup =
            panel.gameObject.AddComponent<CanvasGroup>();

        CreateText(
            "Title",
            panel,
            "SATELLITE MONITOR",
            24f, 20f,
            panelWidth - 48f, 45f,
            titleFontSize,
            Color.white,
            true
        );

        statusText = CreateText(
            "Telemetry Status",
            panel,
            "WAITING FOR DATA",
            24f, 75f,
            panelWidth - 48f, 40f,
            26,
            yellow,
            true
        );

        CreateSeparator(panel, 130f);

        sectionText = CreateText(
            "Section Heading",
            panel,
            sectionNames[0],
            24f, 150f,
            panelWidth - 48f, 50f,
            headingFontSize,
            headingColor,
            true
        );

        pages = new RectTransform[4];

        for (int i = 0; i < pages.Length; i++)
        {
            pages[i] = CreateRect(
                "Page " + (i + 1),
                panel
            );

            Place(
                pages[i],
                0f, 220f,
                panelWidth,
                panelHeight - 340f
            );
        }

        BuildOrientationPage();
        BuildComponentsPage();
        BuildMissionPage();
        BuildDiagnosticsPage();

        CreateSeparator(
            panel,
            panelHeight - 105f
        );

        previousButton = CreateButton(
            "Previous Page",
            panel,
            "<",
            24f,
            panelHeight - 85f,
            90f,
            60f,
            PreviousPage
        );

        nextButton = CreateButton(
            "Next Page",
            panel,
            ">",
            panelWidth - 114f,
            panelHeight - 85f,
            90f,
            60f,
            NextPage
        );

        pageText = CreateText(
            "Page Number",
            panel,
            "1 / 4",
            120f,
            panelHeight - 85f,
            panelWidth - 240f,
            60f,
            26,
            Color.white,
            true
        );

        pageText.alignment =
            TextAlignmentOptions.Center;

        tab = CreateRect(
            "Sidebar Toggle",
            root
        );

        tab.anchorMin = new Vector2(0f, 0.5f);
        tab.anchorMax = new Vector2(0f, 0.5f);
        tab.pivot = new Vector2(0f, 0.5f);
        tab.sizeDelta = new Vector2(70f, 150f);

        Image tabImage =
            AddImage(tab, buttonColor, true);

        Button toggleButton =
            tab.gameObject.AddComponent<Button>();

        toggleButton.targetGraphic = tabImage;

        ConfigureButton(toggleButton);

        toggleButton.onClick.AddListener(TogglePanel);

        tabText = CreateText(
            "Toggle Label",
            tab,
            ">",
            0f, 0f,
            70f, 150f,
            42,
            Color.white,
            true
        );

        tabText.alignment =
            TextAlignmentOptions.Center;

        BuildNotification();
    }

    void BuildOrientationPage()
    {
        RectTransform p = pages[0];

        CreateRow(p, "altitude", "Altitude", 0f);
        CreateRow(p, "rotationX", "Rotation X", 80f);
        CreateRow(p, "rotationY", "Rotation Y", 160f);
        CreateRow(p, "rotationZ", "Rotation Z", 240f);

        CreateRow(
            p,
            "attitudeError",
            "Attitude error",
            320f
        );
    }

    void BuildComponentsPage()
    {
        RectTransform p = pages[1];

        CreateRow(
            p,
            "leftWing",
            "Left solar wing",
            0f
        );

        leftWingBar = CreateProgressBar(
            p,
            "Left Wing Progress",
            50f
        );

        CreateRow(
            p,
            "leftState",
            "State",
            80f
        );

        CreateRow(
            p,
            "rightWing",
            "Right solar wing",
            155f
        );

        rightWingBar = CreateProgressBar(
            p,
            "Right Wing Progress",
            205f
        );

        CreateRow(
            p,
            "rightState",
            "State",
            235f
        );

        CreateRow(
            p,
            "antenna",
            "Antenna",
            320f
        );

        CreateRow(
            p,
            "sada",
            "SADA angle",
            400f
        );
    }

    void BuildMissionPage()
    {
        RectTransform p = pages[2];

        CreateRow(
            p,
            "mission",
            "Mission",
            0f
        );

        CreateRow(
            p,
            "sunlight",
            "Sunlight",
            90f
        );

        CreateRow(
            p,
            "missionTime",
            "Mission elapsed",
            180f
        );
    }

    void BuildDiagnosticsPage()
    {
        RectTransform p = pages[3];

        CreateRow(
            p,
            "receiver",
            "Receiver",
            0f
        );

        CreateRow(
            p,
            "dataAge",
            "Data age",
            80f
        );

        CreateRow(
            p,
            "accepted",
            "Accepted frames",
            160f
        );

        CreateRow(
            p,
            "rejected",
            "Rejected frames",
            240f
        );

        CreateRow(
            p,
            "dropped",
            "Dropped frames",
            320f
        );

        CreateRow(
            p,
            "lastReceived",
            "Last received",
            400f
        );
    }

    void BuildNotification()
    {
        notification = CreateRect(
            "Telemetry Notification",
            root
        );

        notification.anchorMin =
            new Vector2(0.5f, 1f);

        notification.anchorMax =
            new Vector2(0.5f, 1f);

        notification.pivot =
            new Vector2(0.5f, 1f);

        notification.anchoredPosition =
            new Vector2(0f, -20f);

        notification.sizeDelta =
            new Vector2(720f, 110f);

        AddImage(
            notification,
            panelColor,
            false
        );

        RectTransform accent = CreateRect(
            "Notification Accent",
            notification
        );

        Place(accent, 0f, 0f, 720f, 5f);

        notificationAccent =
            AddImage(accent, red, false);

        notificationTitle = CreateText(
            "Notification Title",
            notification,
            "",
            15f, 12f,
            690f, 45f,
            30,
            red,
            true
        );

        notificationTitle.alignment =
            TextAlignmentOptions.Center;

        notificationDetail = CreateText(
            "Notification Detail",
            notification,
            "",
            15f, 60f,
            690f, 35f,
            24,
            Color.white,
            false
        );

        notificationDetail.alignment =
            TextAlignmentOptions.Center;

        notification.gameObject.SetActive(false);
    }

    void RefreshTelemetry()
    {
        SatelliteDataManager data =
            telemetry.dataManager;

        SolarPanelDeployment deployment =
            telemetry.solarPanelDeployment;

        bool hasData = telemetry.hasTelemetry;
        bool stale = telemetry.isStale;
        bool complete = telemetry.playbackComplete;

        Color statusColor;

        if (complete)
        {
            statusText.text = "PLAYBACK COMPLETE";
            statusColor = green;
        }
        else if (stale)
        {
            statusText.text = "TELEMETRY STALE";
            statusColor = red;
        }
        else if (!hasData)
        {
            statusText.text = "WAITING FOR DATA";
            statusColor = yellow;
        }
        else
        {
            statusText.text = "LIVE TELEMETRY";
            statusColor = green;
        }

        statusText.color = statusColor;

        SetValue(
            "altitude",
            hasData
                ? telemetry.altitude.ToString("F2") + " km"
                : "--"
        );

        SetValue(
            "rotationX",
            hasData
                ? telemetry.rotation.x.ToString("F2") + "°"
                : "--"
        );

        SetValue(
            "rotationY",
            hasData
                ? telemetry.rotation.y.ToString("F2") + "°"
                : "--"
        );

        SetValue(
            "rotationZ",
            hasData
                ? telemetry.rotation.z.ToString("F2") + "°"
                : "--"
        );

        SetValue(
            "attitudeError",
            hasData
                ? telemetry.attitudeError.ToString("F3") + "°"
                : "--",
            !hasData ? Color.white :
            telemetry.attitudeError > 5f ? red : green
        );

        if (deployment.hasDeploymentData)
        {
            float left =
                Mathf.Clamp01(deployment.leftDeployment);

            float right =
                Mathf.Clamp01(deployment.rightDeployment);

            SetValue(
                "leftWing",
                (left * 100f).ToString("F1") + "%",
                left >= 0.999f ? green : yellow
            );

            SetValue(
                "rightWing",
                (right * 100f).ToString("F1") + "%",
                right >= 0.999f ? green : yellow
            );

            SetValue(
                "leftState",
                deployment.leftWingState
            );

            SetValue(
                "rightState",
                deployment.rightWingState
            );

            SetValue(
                "antenna",
                deployment.antennaState,
                telemetry.antennaDeployed
                    ? green : yellow
            );

            SetValue(
                "sada",
                deployment.sadaAngleDegrees
                    .ToString("F2") + "°"
            );

            UpdateProgressBar(leftWingBar, left);
            UpdateProgressBar(rightWingBar, right);
        }
        else
        {
            SetValue("leftWing", "--");
            SetValue("rightWing", "--");
            SetValue("leftState", "WAITING", yellow);
            SetValue("rightState", "WAITING", yellow);
            SetValue("antenna", "--");
            SetValue("sada", "--");

            UpdateProgressBar(leftWingBar, 0f);
            UpdateProgressBar(rightWingBar, 0f);
        }

        string missionStatus =
            complete ? "COMPLETE" :
            stale ? "DATA STALE" :
            !hasData ? "WAITING" :
            "ACTIVE";

        SetValue(
            "mission",
            missionStatus,
            statusColor
        );

        string sunlightStatus =
            !telemetry.sunlightConfigured
                ? "NOT CONFIGURED"
                : telemetry.satelliteSunlit
                    ? "SUNLIT"
                    : "ECLIPSED";

        SetValue(
            "sunlight",
            sunlightStatus,
            telemetry.satelliteSunlit
                ? yellow : Color.white
        );

        SetValue(
            "missionTime",
            hasData
                ? FormatMissionTime(telemetry.missionTime)
                : "--"
        );

        SetValue(
            "receiver",
            data.dataStatus,
            statusColor
        );

        SetValue(
            "dataAge",
            complete ? "COMPLETE" :
            !hasReceivedUpdate ? "--" :
            data.dataAge.ToString("F3") + " s",
            stale ? red : Color.white
        );

        SetValue(
            "accepted",
            data.acceptedFrames.ToString(),
            green
        );

        SetValue(
            "rejected",
            data.rejectedFrames.ToString(),
            data.rejectedFrames > 0
                ? red : Color.white
        );

        SetValue(
            "dropped",
            data.droppedFrames.ToString(),
            data.droppedFrames > 0
                ? yellow : Color.white
        );

        SetValue(
            "lastReceived",
            hasReceivedUpdate
                ? lastReceived.ToString("HH:mm:ss")
                : "--"
        );

        if (stale && telemetry.showStaleWarning)
        {
            ShowNotification(
                "WARNING — TELEMETRY STALE",
                "Holding last valid mission state",
                red
            );
        }
        else if (complete &&
                 telemetry.showCompletionNotice)
        {
            ShowNotification(
                "MISSION PLAYBACK COMPLETE",
                "Final mission state retained",
                green
            );
        }
        else
        {
            notification.gameObject.SetActive(false);
        }
    }

    void ShowNotification(
        string title,
        string detail,
        Color color
    )
    {
        notification.gameObject.SetActive(true);

        notificationTitle.text = title;
        notificationTitle.color = color;

        notificationDetail.text = detail;

        notificationAccent.color = color;
    }

    public void TogglePanel()
    {
        panelOpen = !panelOpen;
    }

    void UpdatePanelPosition()
    {
        float closedX = 20f - panelWidth;

        float openX =
            (root.rect.width - panelWidth) / 2f
            + horizontalOffset;

        float x = Mathf.Lerp(
            closedX,
            openX,
            slideProgress
        );

        panel.anchoredPosition =
            new Vector2(x, 0f);

        tab.anchoredPosition =
            new Vector2(x + panelWidth, 0f);

        panelGroup.alpha = slideProgress;

        panelGroup.interactable =
            panelOpen && slideProgress > 0.95f;

        panelGroup.blocksRaycasts =
            panelOpen && slideProgress > 0.95f;

        panel.gameObject.SetActive(
            slideProgress > 0.001f || panelOpen
        );

        tabText.text = panelOpen ? "<" : ">";
    }

    public void NextPage()
    {
        SetPage(currentPage + 1);
    }

    public void PreviousPage()
    {
        SetPage(currentPage - 1);
    }

    void SetPage(int page)
    {
        currentPage = Mathf.Clamp(
            page,
            0,
            pages.Length - 1
        );

        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].gameObject.SetActive(
                i == currentPage
            );
        }

        currentSection =
            sectionNames[currentPage];

        sectionText.text = currentSection;

        pageText.text =
            (currentPage + 1) +
            " / " +
            pages.Length;

        previousButton.interactable =
            currentPage > 0;

        nextButton.interactable =
            currentPage < pages.Length - 1;
    }

    void CreateRow(
        RectTransform parent,
        string key,
        string label,
        float y
    )
    {
        float labelWidth =
            (panelWidth - 48f) * 0.48f;

        float valueWidth =
            (panelWidth - 48f) - labelWidth;

        CreateText(
            key + " Label",
            parent,
            label,
            24f, y,
            labelWidth, 65f,
            textFontSize,
            labelColor,
            false
        );

        TextMeshProUGUI value = CreateText(
            key + " Value",
            parent,
            "--",
            24f + labelWidth,
            y,
            valueWidth,
            65f,
            textFontSize,
            Color.white,
            true
        );

        value.alignment =
            TextAlignmentOptions.MidlineRight;

        values.Add(key, value);
    }

    void SetValue(string key, string value)
    {
        SetValue(key, value, Color.white);
    }

    void SetValue(
        string key,
        string value,
        Color color
    )
    {
        if (!values.ContainsKey(key))
            return;

        values[key].text = value;
        values[key].color = color;
    }

    Image CreateProgressBar(
        RectTransform parent,
        string name,
        float y
    )
    {
        RectTransform background =
            CreateRect(name, parent);

        Place(
            background,
            24f, y,
            panelWidth - 48f,
            12f
        );

        AddImage(
            background,
            new Color(0.16f, 0.23f, 0.34f),
            false
        );

        RectTransform fill =
            CreateRect("Fill", background);

        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;

        return AddImage(fill, yellow, false);
    }

    void UpdateProgressBar(
        Image bar,
        float fraction
    )
    {
        fraction = Mathf.Clamp01(fraction);

        bar.rectTransform.anchorMax =
            new Vector2(fraction, 1f);

        bar.rectTransform.offsetMin = Vector2.zero;
        bar.rectTransform.offsetMax = Vector2.zero;

        bar.color =
            fraction >= 0.999f ? green : yellow;
    }

    void CreateSeparator(
        RectTransform parent,
        float y
    )
    {
        RectTransform line =
            CreateRect("Separator", parent);

        Place(
            line,
            24f, y,
            panelWidth - 48f,
            2f
        );

        AddImage(
            line,
            new Color(0.25f, 0.35f, 0.48f),
            false
        );
    }

    RectTransform CreateRect(
        string name,
        Transform parent
    )
    {
        GameObject obj = new GameObject(
            name,
            typeof(RectTransform)
        );

        obj.layer = parent.gameObject.layer;

        RectTransform rect =
            obj.GetComponent<RectTransform>();

        rect.SetParent(parent, false);

        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        rect.localPosition = Vector3.zero;

        return rect;
    }

    void Place(
        RectTransform rect,
        float x,
        float y,
        float width,
        float height
    )
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);

        rect.anchoredPosition =
            new Vector2(x, -y);

        rect.sizeDelta =
            new Vector2(width, height);
    }

    Image AddImage(
        RectTransform rect,
        Color color,
        bool raycast
    )
    {
        Image image =
            rect.gameObject.AddComponent<Image>();

        image.color = color;
        image.raycastTarget = raycast;

        return image;
    }

    TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        string content,
        float x,
        float y,
        float width,
        float height,
        int size,
        Color color,
        bool bold
    )
    {
        RectTransform rect =
            CreateRect(name, parent);

        Place(rect, x, y, width, height);

        TextMeshProUGUI text =
            rect.gameObject.AddComponent<TextMeshProUGUI>();

        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;

        text.fontStyle =
            bold ? FontStyles.Bold : FontStyles.Normal;

        text.alignment =
            TextAlignmentOptions.MidlineLeft;

        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.65f;
        text.fontSizeMax = size;

        text.overflowMode =
            TextOverflowModes.Truncate;

        text.raycastTarget = false;

        return text;
    }

    Button CreateButton(
        string name,
        Transform parent,
        string label,
        float x,
        float y,
        float width,
        float height,
        UnityEngine.Events.UnityAction action
    )
    {
        RectTransform rect =
            CreateRect(name, parent);

        Place(rect, x, y, width, height);

        Image image =
            AddImage(rect, buttonColor, true);

        Button button =
            rect.gameObject.AddComponent<Button>();

        button.targetGraphic = image;

        ConfigureButton(button);

        button.onClick.AddListener(action);

        TextMeshProUGUI text = CreateText(
            "Button Label",
            rect,
            label,
            0f, 0f,
            width, height,
            34,
            Color.white,
            true
        );

        text.alignment =
            TextAlignmentOptions.Center;

        return button;
    }

    void ConfigureButton(Button button)
    {
        ColorBlock colors = button.colors;

        colors.normalColor = Color.white;

        colors.highlightedColor =
            new Color(1.5f, 1.5f, 1.5f);

        colors.pressedColor =
            new Color(0.65f, 0.65f, 0.65f);

        colors.selectedColor = Color.white;

        colors.disabledColor =
            new Color(0.4f, 0.4f, 0.4f, 0.5f);

        colors.fadeDuration = 0.12f;

        button.colors = colors;

        Navigation navigation = button.navigation;

        navigation.mode = Navigation.Mode.None;

        button.navigation = navigation;
    }

    string FormatMissionTime(float seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(
            Mathf.Max(0f, seconds)
        );

        return string.Format(
            "{0:00}:{1:00}:{2:00}",
            (int)time.TotalHours,
            time.Minutes,
            time.Seconds
        );
    }

    void OnDestroy()
    {
        if (root != null)
            Destroy(root.gameObject);
    }
}