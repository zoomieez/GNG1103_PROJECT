using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using TMPro;

[DefaultExecutionOrder(600)]
public class VRGroundTrack : MonoBehaviour
{
    [Header("References")]
    public SatelliteGroundTrack groundTrack;
    public EclipseMoonOverlay eclipseOverlay;
    public Canvas vrCanvas;
    public TMP_FontAsset font;

    [Header("Layout")]
    public float panelWidth = 560f;
    public float panelHeight = 430f;
    public float rightMargin = 20f;
    public float topMargin = 20f;
    public float markerSize = 18f;
    public bool startMinimized = false;

    [Header("Controls")]
    public bool enableKeyboardControls = true;
    public KeyCode toggleKey = KeyCode.M;

    [Header("Runtime Diagnostics")]
    public bool interfaceCreated;
    public bool minimized;
    public bool eclipseMode;
    public bool controllerConnected;
    public bool yButtonPressed;

    private bool previousYButton;

    private RectTransform root;
    private RectTransform panel;
    private RectTransform mapArea;
    private RectTransform satelliteMarker;
    private RectTransform eclipseMarker;
    private RectTransform restoreTab;

    private RawImage mapImage;
    private RawImage eclipseImage;

    private TextMeshProUGUI titleText;
    private TextMeshProUGUI coordinateText;
    private TextMeshProUGUI zoomText;
    private TextMeshProUGUI modeText;
    private TextMeshProUGUI statusText;

    private Button zoomInButton;
    private Button zoomOutButton;

    private Texture2D markerTexture;
    private Texture2D eclipseTexture;

    private Color32[] eclipsePixels;

    private const int textureWidth = 1024;
    private const int textureHeight = 512;

    private float mapWidth;
    private float mapHeight;
    private float nextEclipseUpdate;

    private readonly Color panelColor =
        new Color(0.04f, 0.08f, 0.15f, 0.96f);

    private readonly Color buttonColor =
        new Color(0.10f, 0.20f, 0.34f, 0.98f);

    private readonly Color blue =
        new Color(0.55f, 0.78f, 1f);

    private readonly Color green =
        new Color(0.35f, 0.90f, 0.60f);

    private readonly Color yellow =
        new Color(1f, 0.80f, 0.35f);

    private readonly Color red =
        new Color(1f, 0.35f, 0.35f);

    void Start()
    {
        if (groundTrack == null ||
            eclipseOverlay == null ||
            vrCanvas == null ||
            groundTrack.earthMap == null)
        {
            Debug.LogError(
                "VRGroundTrack: Missing references!"
            );

            enabled = false;
            return;
        }

        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        if (font == null)
        {
            Debug.LogError(
                "VRGroundTrack: TMP font missing!"
            );

            enabled = false;
            return;
        }

        minimized = startMinimized;

        mapWidth = panelWidth - 24f;
        mapHeight = panelHeight - 150f;

        groundTrack.earthMap.wrapModeU =
            TextureWrapMode.Repeat;

        groundTrack.earthMap.wrapModeV =
            TextureWrapMode.Clamp;

        CreateTextures();
        CreateInterface();

        UpdateVisibility();
        RefreshMap();

        interfaceCreated = true;
    }

    void LateUpdate()
    {
        if (!interfaceCreated)
            return;

        HandleInput();

        if (!minimized)
            RefreshMap();
    }

    void HandleInput()
    {
        bool blocked =
            VRSettingsControls.SimulationInputBlocked;

        if (!blocked &&
            enableKeyboardControls &&
            Input.GetKeyDown(toggleKey))
        {
            ToggleMap();
        }

        InputDevice controller =
            InputDevices.GetDeviceAtXRNode(
                XRNode.LeftHand
            );

        controllerConnected = controller.isValid;

        if (!controllerConnected)
        {
            previousYButton = false;
            yButtonPressed = false;
            return;
        }

        controller.TryGetFeatureValue(
            CommonUsages.secondaryButton,
            out yButtonPressed
        );

        if (blocked)
        {
            previousYButton = yButtonPressed;
            return;
        }

        if (yButtonPressed && !previousYButton)
            ToggleMap();

        previousYButton = yButtonPressed;
    }

    void CreateInterface()
    {
        root = CreateRect(
            "VR Ground Track Interface",
            vrCanvas.transform
        );

        root.anchorMin = Vector2.one;
        root.anchorMax = Vector2.one;
        root.pivot = Vector2.one;

        root.anchoredPosition =
            new Vector2(-rightMargin, -topMargin);

        root.sizeDelta =
            new Vector2(panelWidth, panelHeight);

        panel = CreateRect("Map Panel", root);

        Place(
            panel,
            0f, 0f,
            panelWidth, panelHeight
        );

        AddImage(panel, panelColor, false);

        titleText = CreateText(
            "Title",
            panel,
            "GROUND TRACK",
            12f, 5f,
            panelWidth - 80f, 45f,
            30, Color.white, true
        );

        CreateButton(
            "Minimize",
            panel,
            "-",
            panelWidth - 58f, 6f,
            46f, 40f,
            ToggleMap
        );

        RectTransform border = CreateRect(
            "Map Border",
            panel
        );

        Place(
            border,
            10f, 52f,
            mapWidth + 4f,
            mapHeight + 4f
        );

        AddImage(border, blue, false);

        mapArea = CreateRect(
            "Map Area",
            panel
        );

        Place(
            mapArea,
            12f, 54f,
            mapWidth, mapHeight
        );

        mapArea.gameObject.AddComponent<RectMask2D>();

        mapImage =
            mapArea.gameObject.AddComponent<RawImage>();

        mapImage.texture = groundTrack.earthMap;
        mapImage.raycastTarget = false;

        RectTransform eclipseLayer = CreateRect(
            "Eclipse Overlay",
            mapArea
        );

        Place(
            eclipseLayer,
            0f, 0f,
            mapWidth, mapHeight
        );

        eclipseImage =
            eclipseLayer.gameObject.AddComponent<RawImage>();

        eclipseImage.texture = eclipseTexture;
        eclipseImage.raycastTarget = false;

        satelliteMarker = CreateRect(
            "Satellite Marker",
            mapArea
        );

        Place(
            satelliteMarker,
            0f, 0f,
            markerSize, markerSize
        );

        RawImage satelliteIcon =
            satelliteMarker.gameObject.AddComponent<RawImage>();

        satelliteIcon.texture = markerTexture;
        satelliteIcon.raycastTarget = false;

        eclipseMarker = CreateRect(
            "Eclipse Marker",
            mapArea
        );

        Place(
            eclipseMarker,
            0f, 0f,
            markerSize, markerSize
        );

        RawImage eclipseIcon =
            eclipseMarker.gameObject.AddComponent<RawImage>();

        eclipseIcon.texture = markerTexture;
        eclipseIcon.color = Color.yellow;
        eclipseIcon.raycastTarget = false;

        statusText = CreateText(
            "Map Status",
            mapArea,
            "WAITING FOR DATA",
            10f, 10f,
            mapWidth - 20f, 35f,
            24, yellow, true
        );

        coordinateText = CreateText(
            "Coordinates",
            panel,
            "--",
            12f, mapHeight + 60f,
            panelWidth - 24f, 36f,
            24, Color.white, false
        );

        Button modeButton = CreateButton(
            "Map Mode",
            panel,
            "ECLIPSE MAP",
            12f, panelHeight - 50f,
            230f, 40f,
            ToggleMode
        );

        modeText =
            modeButton.GetComponentInChildren<TextMeshProUGUI>();

        zoomOutButton = CreateButton(
            "Zoom Out",
            panel,
            "-",
            panelWidth - 180f,
            panelHeight - 50f,
            48f, 40f,
            ZoomOut
        );

        zoomText = CreateText(
            "Zoom Level",
            panel,
            "4x",
            panelWidth - 128f,
            panelHeight - 50f,
            60f, 40f,
            26, Color.white, true
        );

        zoomText.alignment =
            TextAlignmentOptions.Center;

        zoomInButton = CreateButton(
            "Zoom In",
            panel,
            "+",
            panelWidth - 62f,
            panelHeight - 50f,
            48f, 40f,
            ZoomIn
        );

        Button restoreButton = CreateButton(
            "Restore Map",
            root,
            "MAP +",
            panelWidth - 150f,
            0f,
            150f, 55f,
            ToggleMap
        );

        restoreTab =
            restoreButton.GetComponent<RectTransform>();
    }

    void RefreshMap()
    {
        titleText.text =
            eclipseMode ? "ECLIPSE MAP" : "GROUND TRACK";

        modeText.text =
            eclipseMode ? "SATELLITE MAP" : "ECLIPSE MAP";

        zoomInButton.gameObject.SetActive(!eclipseMode);
        zoomOutButton.gameObject.SetActive(!eclipseMode);
        zoomText.gameObject.SetActive(!eclipseMode);

        eclipseImage.gameObject.SetActive(eclipseMode);

        if (eclipseMode)
            RefreshEclipseMap();
        else
            RefreshSatelliteMap();
    }

    void RefreshSatelliteMap()
    {
        eclipseMarker.gameObject.SetActive(false);

        float zoom = Mathf.Clamp(
            groundTrack.zoomLevel, 2f, 4f
        );

        zoomText.text = zoom.ToString("F0") + "x";

        zoomInButton.interactable = zoom < 4f;
        zoomOutButton.interactable = zoom > 2f;

        if (!groundTrack.hasGroundTrackData)
        {
            satelliteMarker.gameObject.SetActive(false);

            mapImage.uvRect =
                new Rect(0f, 0f, 1f, 1f);

            coordinateText.text =
                "LAT: --     LON: --";

            statusText.text = "WAITING FOR DATA";
            statusText.color = yellow;
            return;
        }

        satelliteMarker.gameObject.SetActive(true);

        float u =
            (groundTrack.longitude + 180f) / 360f;

        float v =
            (groundTrack.latitude + 90f) / 180f;

        float visibleWidth = 1f / zoom;

        float visibleHeight =
            visibleWidth *
            (mapHeight / mapWidth) *
            ((float)groundTrack.earthMap.width /
            groundTrack.earthMap.height);

        visibleHeight = Mathf.Min(
            visibleHeight, 1f
        );

        float centerV = Mathf.Clamp(
            v,
            visibleHeight / 2f,
            1f - visibleHeight / 2f
        );

        Rect uv = new Rect(
            u - visibleWidth / 2f,
            centerV - visibleHeight / 2f,
            visibleWidth,
            visibleHeight
        );

        mapImage.uvRect = uv;

        float markerX = mapWidth / 2f;

        float markerY = mapHeight *
            (1f - (v - uv.y) / visibleHeight);

        markerY = Mathf.Clamp(
            markerY,
            markerSize / 2f,
            mapHeight - markerSize / 2f
        );

        PositionMarker(
            satelliteMarker,
            markerX,
            markerY
        );

        coordinateText.text =
            "LAT: " +
            groundTrack.renderedLatitude.ToString("F2") +
            "°     LON: " +
            groundTrack.renderedLongitude.ToString("F2") +
            "°";

        if (groundTrack.playbackComplete)
        {
            statusText.text = "MISSION COMPLETE";
            statusText.color = green;
        }
        else if (groundTrack.isStale)
        {
            statusText.text = "DATA STALE";
            statusText.color = red;
        }
        else
        {
            statusText.text = "";
        }
    }

    void RefreshEclipseMap()
    {
        satelliteMarker.gameObject.SetActive(false);

        mapImage.uvRect =
            new Rect(0f, 0f, 1f, 1f);

        coordinateText.text =
            "SIMULATED ECLIPSE PATH";

        statusText.text =
            eclipseOverlay.IsAligned
                ? "ECLIPSE ACTIVE"
                : "MONITORING ECLIPSES";

        statusText.color =
            eclipseOverlay.IsAligned ? yellow : green;

        eclipseMarker.gameObject.SetActive(
            eclipseOverlay.HasCurrentPoint
        );

        if (eclipseOverlay.HasCurrentPoint)
        {
            Vector2 point = ConvertEclipsePoint(
                eclipseOverlay.CurrentPoint
            );

            PositionMarker(
                eclipseMarker,
                point.x,
                point.y
            );
        }

        if (Time.unscaledTime >= nextEclipseUpdate)
        {
            DrawEclipsePath();

            nextEclipseUpdate =
                Time.unscaledTime + 0.2f;
        }
    }

    Vector2 ConvertEclipsePoint(Vector2 point)
    {
        return new Vector2(
            point.x / Mathf.Max(
                1f, groundTrack.mapWidth
            ) * mapWidth,

            point.y / Mathf.Max(
                1f, groundTrack.mapHeight
            ) * mapHeight
        );
    }

    void PositionMarker(
        RectTransform marker,
        float x,
        float y
    )
    {
        marker.anchoredPosition =
            new Vector2(
                x - markerSize / 2f,
                -y + markerSize / 2f
            );
    }

    void CreateTextures()
    {
        markerTexture = new Texture2D(
            64, 64,
            TextureFormat.RGBA32,
            false
        );

        markerTexture.wrapMode =
            TextureWrapMode.Clamp;

        markerTexture.filterMode =
            FilterMode.Bilinear;

        for (int x = 0; x < 64; x++)
        {
            for (int y = 0; y < 64; y++)
            {
                float distance = Vector2.Distance(
                    new Vector2(x, y),
                    new Vector2(31.5f, 31.5f)
                );

                Color color =
                    distance <= 24f
                        ? Color.white
                        : distance <= 30f
                            ? Color.black
                            : Color.clear;

                markerTexture.SetPixel(
                    x, y, color
                );
            }
        }

        markerTexture.Apply();

        eclipseTexture = new Texture2D(
            textureWidth,
            textureHeight,
            TextureFormat.RGBA32,
            false
        );

        eclipseTexture.wrapMode =
            TextureWrapMode.Clamp;

        eclipseTexture.filterMode =
            FilterMode.Bilinear;

        eclipsePixels = new Color32[
            textureWidth * textureHeight
        ];

        eclipseTexture.SetPixels32(eclipsePixels);
        eclipseTexture.Apply();
    }

    void DrawEclipsePath()
    {
        System.Array.Clear(
            eclipsePixels,
            0,
            eclipsePixels.Length
        );

        var path = eclipseOverlay.EclipsePath;

        int bandRadius = Mathf.Clamp(
            Mathf.RoundToInt(
                eclipseOverlay.bandWidth /
                Mathf.Max(1f, groundTrack.mapWidth) *
                textureWidth / 2f
            ),
            1, 80
        );

        // Draw the shadow band first.
        for (int i = 1; i < path.Count; i++)
        {
            DrawPathSegment(
                path[i - 1],
                path[i],
                bandRadius,
                new Color32(0, 0, 0, 100)
            );
        }

        // Draw the orange centre line above it.
        for (int i = 1; i < path.Count; i++)
        {
            DrawPathSegment(
                path[i - 1],
                path[i],
                3,
                new Color32(255, 166, 26, 230)
            );
        }

        eclipseTexture.SetPixels32(eclipsePixels);
        eclipseTexture.Apply();
    }

    void DrawPathSegment(
        Vector2 first,
        Vector2 second,
        int radius,
        Color32 color
    )
    {
        // Prevent lines crossing the longitude seam.
        if (Mathf.Abs(first.x - second.x) >
            groundTrack.mapWidth / 2f)
            return;

        Vector2 a = ToTexturePosition(first);
        Vector2 b = ToTexturePosition(second);

        int steps = Mathf.Max(
            1,
            Mathf.CeilToInt(
                Vector2.Distance(a, b) / 2f
            )
        );

        for (int i = 0; i <= steps; i++)
        {
            Vector2 point = Vector2.Lerp(
                a, b, i / (float)steps
            );

            DrawCircle(
                Mathf.RoundToInt(point.x),
                Mathf.RoundToInt(point.y),
                radius,
                color
            );
        }
    }

    Vector2 ToTexturePosition(Vector2 point)
    {
        return new Vector2(
            point.x /
            Mathf.Max(1f, groundTrack.mapWidth) *
            (textureWidth - 1),

            (1f - point.y /
            Mathf.Max(1f, groundTrack.mapHeight)) *
            (textureHeight - 1)
        );
    }

    void DrawCircle(
        int centerX,
        int centerY,
        int radius,
        Color32 color
    )
    {
        for (int y = -radius; y <= radius; y++)
        {
            int py = centerY + y;

            if (py < 0 || py >= textureHeight)
                continue;

            for (int x = -radius; x <= radius; x++)
            {
                if (x * x + y * y > radius * radius)
                    continue;

                int px = centerX + x;

                if (px < 0 || px >= textureWidth)
                    continue;

                eclipsePixels[
                    py * textureWidth + px
                ] = color;
            }
        }
    }

    public void ToggleMap()
    {
        minimized = !minimized;
        UpdateVisibility();

        if (!minimized)
            RefreshMap();
    }

    public void ToggleMode()
    {
        eclipseMode = !eclipseMode;
        nextEclipseUpdate = 0f;
        RefreshMap();
    }

    public void ZoomIn()
    {
        groundTrack.zoomLevel = Mathf.Min(
            4f, groundTrack.zoomLevel + 1f
        );

        RefreshMap();
    }

    public void ZoomOut()
    {
        groundTrack.zoomLevel = Mathf.Max(
            2f, groundTrack.zoomLevel - 1f
        );

        RefreshMap();
    }

    void UpdateVisibility()
    {
        panel.gameObject.SetActive(!minimized);
        restoreTab.gameObject.SetActive(minimized);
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

        button.onClick.AddListener(action);

        TextMeshProUGUI text = CreateText(
            "Button Label",
            rect,
            label,
            0f, 0f,
            width, height,
            26,
            Color.white,
            true
        );

        text.alignment =
            TextAlignmentOptions.Center;

        return button;
    }

    void OnDestroy()
    {
        if (root != null)
            Destroy(root.gameObject);

        if (markerTexture != null)
            Destroy(markerTexture);

        if (eclipseTexture != null)
            Destroy(eclipseTexture);
    }
}