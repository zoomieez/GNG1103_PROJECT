using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using TMPro;

[DefaultExecutionOrder(700)]
public class VRSatelliteCameraFeed : MonoBehaviour
{
    [Header("References")]
    public SatelliteCameraFeed originalFeed;
    public Canvas vrCanvas;
    public TMP_FontAsset font;

    [Header("Layout")]
    public float panelWidth = 560f;
    public float panelHeight = 400f;
    public float rightMargin = 20f;
    public float bottomMargin = 20f;

    [Header("Expanded View")]
    public float expandedWidth = 1400f;
    public float expandedHeight = 900f;

    [Header("Feed Settings")]
    public bool startMinimized = false;

    [Header("Controls")]
    public bool enableKeyboardControls = true;
    public bool enableControllerControls = true;

    public KeyCode toggleKey = KeyCode.K;
    public KeyCode fullscreenKey = KeyCode.V;

    [Header("Runtime Diagnostics")]
    public bool interfaceCreated;
    public bool minimized;
    public bool fullscreen;
    public bool controllerConnected;
    public bool bButtonPressed;
    public int zoomLevel = 1;
    public float currentFieldOfView;

    private bool previousBButton;

    private Camera onboardCamera;
    private RenderTexture cameraFeed;

    private RectTransform root;
    private RectTransform panel;
    private RectTransform header;
    private RectTransform imageArea;
    private RectTransform footer;
    private RectTransform restoreTab;

    private RectTransform titleRect;
    private RectTransform expandRect;
    private RectTransform minimizeRect;
    private RectTransform zoomInRect;
    private RectTransform zoomOutRect;
    private RectTransform zoomLabelRect;

    private RawImage feedImage;
    private AspectRatioFitter aspectFitter;

    private TextMeshProUGUI expandText;
    private TextMeshProUGUI zoomText;

    private Button zoomInButton;
    private Button zoomOutButton;

    private readonly Color panelColor =
        new Color(0.04f, 0.08f, 0.15f, 0.98f);

    private readonly Color buttonColor =
        new Color(0.10f, 0.20f, 0.34f, 0.98f);

    private readonly Color liveColor =
        new Color(1f, 0.25f, 0.25f);

    void Start()
    {
        if (originalFeed == null ||
            vrCanvas == null)
        {
            Debug.LogError(
                "VRSatelliteCameraFeed: Missing references!"
            );

            enabled = false;
            return;
        }

        onboardCamera = originalFeed.onboardCamera;
        cameraFeed = originalFeed.cameraFeed;

        if (onboardCamera == null ||
            cameraFeed == null)
        {
            Debug.LogError(
                "VRSatelliteCameraFeed: Camera or Render Texture missing!"
            );

            enabled = false;
            return;
        }

        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        if (font == null)
        {
            Debug.LogError(
                "VRSatelliteCameraFeed: TMP font missing!"
            );

            enabled = false;
            return;
        }

        // Preserve the original camera configuration.
        zoomLevel = Mathf.Clamp(
            originalFeed.zoomLevel, 1, 4
        );

        minimized = startMinimized;

        onboardCamera.targetTexture = cameraFeed;

        // Prevent the onboard camera from rendering
        // as a stereoscopic headset camera.
        onboardCamera.stereoTargetEye =
            StereoTargetEyeMask.None;

        CreateInterface();

        // Disable the old desktop interface.
        originalFeed.enabled = false;

        ApplyZoom();
        UpdateLayout();
        UpdateVisibility();

        interfaceCreated = true;
    }

    void LateUpdate()
    {
        if (!interfaceCreated)
            return;

        HandleInput();

        currentFieldOfView =
            onboardCamera.fieldOfView;
    }

    void HandleInput()
    {
        bool blocked =
            VRSettingsControls.SimulationInputBlocked;

        if (!blocked && enableKeyboardControls)
        {
            if (Input.GetKeyDown(toggleKey))
                ToggleMinimized();

            if (Input.GetKeyDown(fullscreenKey))
                ToggleFullscreen();
        }

        if (!enableControllerControls)
            return;

        InputDevice controller =
            InputDevices.GetDeviceAtXRNode(
                XRNode.RightHand
            );

        controllerConnected = controller.isValid;

        if (!controllerConnected)
        {
            previousBButton = false;
            bButtonPressed = false;
            return;
        }

        controller.TryGetFeatureValue(
            CommonUsages.secondaryButton,
            out bButtonPressed
        );

        if (blocked)
        {
            previousBButton = bButtonPressed;
            return;
        }

        if (bButtonPressed && !previousBButton)
            ToggleMinimized();

        previousBButton = bButtonPressed;
    }

    void CreateInterface()
    {
        root = CreateRect(
            "VR Onboard Camera Interface",
            vrCanvas.transform
        );

        panel = CreateRect("Camera Panel", root);

        AddImage(panel, panelColor, true);

        // Header
        header = CreateRect("Header", panel);

        AddImage(header, panelColor, false);

        CreateText(
            "Live Indicator",
            header,
            "LIVE",
            10f, 0f,
            65f, 48f,
            24, liveColor, true
        );

        TextMeshProUGUI title = CreateText(
            "Camera Title",
            header,
            "EOSAT-1 ONBOARD CAMERA",
            82f, 0f,
            340f, 48f,
            26, Color.white, true
        );

        titleRect = title.rectTransform;

        Button expandButton = CreateButton(
            "Expand",
            header,
            "[]",
            0f, 4f,
            48f, 40f,
            ToggleFullscreen
        );

        expandRect =
            expandButton.GetComponent<RectTransform>();

        expandText =
            expandButton.GetComponentInChildren<TextMeshProUGUI>();

        Button minimizeButton = CreateButton(
            "Minimize",
            header,
            "-",
            0f, 4f,
            48f, 40f,
            ToggleMinimized
        );

        minimizeRect =
            minimizeButton.GetComponent<RectTransform>();

        // Camera image
        imageArea = CreateRect(
            "Camera Image Area", panel
        );

        AddImage(imageArea, Color.black, false);

        RectTransform imageRect = CreateRect(
            "Live Camera Texture", imageArea
        );

        imageRect.anchorMin =
            new Vector2(0.5f, 0.5f);

        imageRect.anchorMax =
            new Vector2(0.5f, 0.5f);

        imageRect.pivot =
            new Vector2(0.5f, 0.5f);

        imageRect.anchoredPosition = Vector2.zero;

        feedImage =
            imageRect.gameObject.AddComponent<RawImage>();

        feedImage.texture = cameraFeed;
        feedImage.color = Color.white;
        feedImage.raycastTarget = false;

        aspectFitter =
            imageRect.gameObject.AddComponent<AspectRatioFitter>();

        aspectFitter.aspectMode =
            AspectRatioFitter.AspectMode.FitInParent;

        aspectFitter.aspectRatio =
            (float)cameraFeed.width /
            Mathf.Max(1, cameraFeed.height);

        // Footer
        footer = CreateRect("Footer", panel);

        CreateText(
            "Feed Label",
            footer,
            "OPTICAL FEED",
            10f, 0f,
            230f, 48f,
            22, Color.white, false
        );

        zoomOutButton = CreateButton(
            "Zoom Out",
            footer,
            "-",
            0f, 4f,
            48f, 40f,
            ZoomOut
        );

        zoomOutRect =
            zoomOutButton.GetComponent<RectTransform>();

        zoomText = CreateText(
            "Zoom Level",
            footer,
            "1x",
            0f, 0f,
            60f, 48f,
            26, Color.white, true
        );

        zoomText.alignment =
            TextAlignmentOptions.Center;

        zoomLabelRect = zoomText.rectTransform;

        zoomInButton = CreateButton(
            "Zoom In",
            footer,
            "+",
            0f, 4f,
            48f, 40f,
            ZoomIn
        );

        zoomInRect =
            zoomInButton.GetComponent<RectTransform>();

        Button restoreButton = CreateButton(
            "Restore Camera",
            root,
            "CAMERA +",
            0f, 0f,
            200f, 55f,
            ToggleMinimized
        );

        restoreTab =
            restoreButton.GetComponent<RectTransform>();
    }

    void UpdateLayout()
    {
        float width =
            fullscreen ? expandedWidth : panelWidth;

        float height =
            fullscreen ? expandedHeight : panelHeight;

        RectTransform canvasRect =
            vrCanvas.GetComponent<RectTransform>();

        if (fullscreen)
        {
            width = Mathf.Min(
                width, canvasRect.rect.width - 80f
            );

            height = Mathf.Min(
                height, canvasRect.rect.height - 80f
            );

            root.anchorMin =
                new Vector2(0.5f, 0.5f);

            root.anchorMax =
                new Vector2(0.5f, 0.5f);

            root.pivot =
                new Vector2(0.5f, 0.5f);

            root.anchoredPosition = Vector2.zero;

            // Draw expanded camera above other UI.
            root.SetAsLastSibling();
        }
        else
        {
            root.anchorMin =
                new Vector2(1f, 0f);

            root.anchorMax =
                new Vector2(1f, 0f);

            root.pivot =
                new Vector2(1f, 0f);

            root.anchoredPosition =
                new Vector2(
                    -rightMargin,
                    bottomMargin
                );
        }

        root.sizeDelta =
            new Vector2(width, height);

        Place(
            panel,
            0f, 0f,
            width, height
        );

        Place(
            header,
            0f, 0f,
            width, 48f
        );

        Place(
            titleRect,
            82f, 0f,
            width - 200f, 48f
        );

        Place(
            expandRect,
            width - 108f, 4f,
            48f, 40f
        );

        Place(
            minimizeRect,
            width - 54f, 4f,
            48f, 40f
        );

        expandText.text =
            fullscreen ? "BACK" : "[]";

        Place(
            imageArea,
            8f, 50f,
            width - 16f,
            height - 106f
        );

        Place(
            footer,
            0f, height - 50f,
            width, 48f
        );

        Place(
            zoomOutRect,
            width - 180f, 4f,
            48f, 40f
        );

        Place(
            zoomLabelRect,
            width - 128f, 0f,
            60f, 48f
        );

        Place(
            zoomInRect,
            width - 62f, 4f,
            48f, 40f
        );

        Place(
            restoreTab,
            width - 200f,
            height - 55f,
            200f, 55f
        );
    }

    public void ToggleMinimized()
    {
        minimized = !minimized;
        fullscreen = false;

        UpdateLayout();
        UpdateVisibility();
    }

    public void ToggleFullscreen()
    {
        fullscreen = !fullscreen;
        minimized = false;

        UpdateLayout();
        UpdateVisibility();
    }

    void UpdateVisibility()
    {
        panel.gameObject.SetActive(!minimized);

        restoreTab.gameObject.SetActive(minimized);

        // Save rendering resources while minimized.
        onboardCamera.enabled = !minimized;
    }

    public void ZoomIn()
    {
        if (minimized)
            return;

        zoomLevel = Mathf.Min(
            4, zoomLevel + 1
        );

        ApplyZoom();
    }

    public void ZoomOut()
    {
        if (minimized)
            return;

        zoomLevel = Mathf.Max(
            1, zoomLevel - 1
        );

        ApplyZoom();
    }

    void ApplyZoom()
    {
        zoomLevel = Mathf.Clamp(
            zoomLevel, 1, 4
        );

        // Same optical zoom formula as the
        // original SatelliteCameraFeed script.
        float baseFOV =
            originalFeed.baseFieldOfView *
            Mathf.Deg2Rad;

        float zoomedFOV =
            2f * Mathf.Atan(
                Mathf.Tan(baseFOV / 2f) /
                zoomLevel
            );

        onboardCamera.fieldOfView =
            zoomedFOV * Mathf.Rad2Deg;

        currentFieldOfView =
            onboardCamera.fieldOfView;

        zoomText.text = zoomLevel + "x";

        zoomInButton.interactable =
            zoomLevel < 4;

        zoomOutButton.interactable =
            zoomLevel > 1;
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
            26, Color.white, true
        );

        text.alignment =
            TextAlignmentOptions.Center;

        return button;
    }

    void OnDestroy()
    {
        if (root != null)
            Destroy(root.gameObject);
    }
}