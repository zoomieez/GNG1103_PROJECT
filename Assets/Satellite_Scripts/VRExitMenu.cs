using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

[DefaultExecutionOrder(800)]
public class VRExitMenu : MonoBehaviour
{
    [Header("References")]
    public ExitMenu originalMenu;
    public Canvas vrCanvas;
    public TMP_FontAsset font;

    [Header("Layout")]
    public float panelWidth = 800f;
    public float panelHeight = 880f;
    public float buttonSize = 65f;
    public float topMargin = 20f;
    public float leftMargin = 20f;

    [Header("Controls")]
    public bool enableKeyboardControls = true;
    public KeyCode menuKey = KeyCode.Escape;

    [Header("Runtime Diagnostics")]
    public bool interfaceCreated;
    public bool showMenu;
    public bool confirmExit;

    public static bool IsMenuOpen { get; private set; }

    private SatelliteGhostTrail ghostTrail;
    private SatellitePathVisualizer pathVisualizer;
    private SatelliteDataManager dataManager;

    private RectTransform root;
    private RectTransform settingsButton;
    private RectTransform modal;
    private RectTransform panel;
    private RectTransform settingsContent;
    private RectTransform confirmationContent;

    private Slider volumeSlider;
    private Slider delaySlider;
    private Slider speedSlider;

    private TextMeshProUGUI volumeLabel;
    private TextMeshProUGUI ghostLabel;
    private TextMeshProUGUI delayLabel;
    private TextMeshProUGUI speedLabel;
    private TextMeshProUGUI pathLabel;

    private Button ghostButton;
    private Button pathButton;

    private TextMeshProUGUI ghostButtonText;
    private TextMeshProUGUI pathButtonText;

    private readonly Color panelColor =
        new Color(0.04f, 0.08f, 0.15f, 0.99f);

    private readonly Color buttonColor =
        new Color(0.10f, 0.20f, 0.34f, 1f);

    private readonly Color accentColor =
        new Color(0.25f, 0.55f, 0.85f, 1f);

    private readonly Color headingColor =
        new Color(0.65f, 0.80f, 0.95f, 1f);

    private readonly Color separatorColor =
        new Color(0.30f, 0.40f, 0.55f, 1f);

    private readonly Color exitColor =
        new Color(0.50f, 0.12f, 0.16f, 1f);

    void Start()
    {
        IsMenuOpen = false;

        if (originalMenu == null ||
            vrCanvas == null)
        {
            Debug.LogError(
                "VRExitMenu: Missing references!"
            );

            enabled = false;
            return;
        }

        ghostTrail = originalMenu.ghostTrail;
        pathVisualizer = originalMenu.pathVisualizer;
        dataManager = originalMenu.dataManager;

        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        if (font == null)
        {
            Debug.LogError(
                "VRExitMenu: TMP font missing!"
            );

            enabled = false;
            return;
        }

        CreateInterface();

        originalMenu.enabled = false;

        showMenu = false;
        confirmExit = false;

        RefreshSettings();
        UpdateVisibility();

        interfaceCreated = true;
    }

    void Update()
    {
        if (!interfaceCreated)
            return;

        if (enableKeyboardControls &&
            Input.GetKeyDown(menuKey))
        {
            HandleBack();
        }

        if (showMenu && !confirmExit)
            RefreshSettings();
    }

    void LateUpdate()
    {
        if (interfaceCreated && showMenu)
        {
            // Keep settings above other interfaces.
            root.SetAsLastSibling();
        }
    }

    void CreateInterface()
    {
        root = CreateRect(
            "VR Settings Interface",
            vrCanvas.transform
        );

        Stretch(root);

        CreateSettingsButton();
        CreateModal();
        CreateSettingsContent();
        CreateConfirmationContent();
    }

    void CreateSettingsButton()
    {
        Button button = CreateButton(
            "Open Settings",
            root,
            "",
            leftMargin,
            topMargin,
            buttonSize,
            buttonSize,
            42,
            buttonColor,
            ToggleMenu
        );

        settingsButton =
            button.GetComponent<RectTransform>();

        // Generate a gear icon.
        int size = 128;

        Texture2D gearTexture = new Texture2D(
            size, size, TextureFormat.RGBA32, false
        );

        gearTexture.filterMode = FilterMode.Bilinear;
        gearTexture.wrapMode = TextureWrapMode.Clamp;

        float center = (size - 1) / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;

                float distance = Mathf.Sqrt(
                    dx * dx + dy * dy
                );

                float angle = Mathf.Atan2(dy, dx);

                float teeth = Mathf.Cos(angle * 8f);

                float outerRadius =
                    teeth > 0.25f ? 57f : 44f;

                bool insideGear =
                    distance <= outerRadius &&
                    distance >= 21f;

                gearTexture.SetPixel(
                    x, y,
                    insideGear ? Color.white : Color.clear
                );
            }
        }

        gearTexture.Apply();

        RectTransform iconRect = CreateRect(
            "Gear Icon",
            settingsButton
        );

        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);

        iconRect.anchoredPosition = Vector2.zero;

        iconRect.sizeDelta = new Vector2(
            buttonSize * 0.75f,
            buttonSize * 0.75f
        );

        RawImage gearIcon =
            iconRect.gameObject.AddComponent<RawImage>();

        gearIcon.texture = gearTexture;
        gearIcon.color = Color.white;
        gearIcon.raycastTarget = false;
    }

    void CreateModal()
    {
        modal = CreateRect(
            "Settings Modal",
            root
        );

        Stretch(modal);

        // Dim the background and block interaction
        // with other UI while settings are open.
        AddImage(
            modal,
            new Color(0f, 0f, 0f, 0.45f),
            true
        );

        panel = CreateRect(
            "Settings Panel",
            modal
        );

        panel.anchorMin =
            new Vector2(0.5f, 0.5f);

        panel.anchorMax =
            new Vector2(0.5f, 0.5f);

        panel.pivot =
            new Vector2(0.5f, 0.5f);

        panel.anchoredPosition = Vector2.zero;

        panel.sizeDelta =
            new Vector2(800f, 880f);

        // Scale the entire layout together.
        panel.localScale = new Vector3(
            panelWidth / 800f,
            panelHeight / 880f,
            1f
        );

        AddImage(panel, panelColor, true);

        CreateText(
            "Title",
            panel,
            "SIMULATION SETTINGS",
            30f, 15f,
            650f, 55f,
            36,
            Color.white,
            true
        );

        CreateButton(
            "Close Settings",
            panel,
            "X",
            720f, 15f,
            50f, 50f,
            28,
            buttonColor,
            CloseMenu
        );

        CreateSeparator(panel, 80f);
    }

    void CreateSettingsContent()
    {
        settingsContent = CreateRect(
            "Settings Content",
            panel
        );

        Stretch(settingsContent);

        // AUDIO

        CreateHeading(
            settingsContent,
            "AUDIO",
            95f
        );

        volumeLabel = CreateText(
            "Volume Label",
            settingsContent,
            "Master volume: 100%",
            30f, 130f,
            740f, 35f,
            27,
            Color.white,
            false
        );

        volumeSlider = CreateSlider(
            "Volume Slider",
            settingsContent,
            40f, 175f,
            720f, 36f,
            0f, 100f,
            AudioListener.volume * 100f,
            true,
            SetVolume
        );

        CreateSeparator(settingsContent, 225f);

        // SATELLITE VISUALIZATION

        CreateHeading(
            settingsContent,
            "SATELLITE VISUALIZATION",
            240f
        );

        ghostLabel = CreateText(
            "Ghost Label",
            settingsContent,
            "Ghost satellite: ON",
            30f, 280f,
            540f, 45f,
            27,
            Color.white,
            false
        );

        ghostButton = CreateButton(
            "Ghost Toggle",
            settingsContent,
            "Turn off",
            600f, 280f,
            170f, 45f,
            25,
            buttonColor,
            ToggleGhost
        );

        ghostButtonText =
            ghostButton.GetComponentInChildren
                <TextMeshProUGUI>();

        delayLabel = CreateText(
            "Delay Label",
            settingsContent,
            "Ghost delay: 0.3 s",
            30f, 340f,
            740f, 35f,
            27,
            Color.white,
            false
        );

        // Integer values 1-30 represent
        // delays of 0.1-3.0 seconds.
        delaySlider = CreateSlider(
            "Ghost Delay Slider",
            settingsContent,
            40f, 385f,
            720f, 36f,
            1f, 30f,
            3f,
            true,
            SetGhostDelay
        );

        pathLabel = CreateText(
            "Path Label",
            settingsContent,
            "Orbital path: ON",
            30f, 440f,
            540f, 45f,
            27,
            Color.white,
            false
        );

        pathButton = CreateButton(
            "Path Toggle",
            settingsContent,
            "Turn off",
            600f, 440f,
            170f, 45f,
            25,
            buttonColor,
            TogglePath
        );

        pathButtonText =
            pathButton.GetComponentInChildren
                <TextMeshProUGUI>();

        CreateSeparator(settingsContent, 505f);

        // MISSION PLAYBACK

        CreateHeading(
            settingsContent,
            "MISSION PLAYBACK",
            520f
        );

        speedLabel = CreateText(
            "Speed Label",
            settingsContent,
            "Mission speed: 1.00x",
            30f, 555f,
            740f, 40f,
            27,
            Color.white,
            false
        );

        // Integer values 1-16 represent
        // playback speeds of 0.25x-4.00x.
        speedSlider = CreateSlider(
            "Mission Speed Slider",
            settingsContent,
            40f, 605f,
            720f, 36f,
            1f, 16f,
            4f,
            true,
            SetMissionSpeed
        );

        CreateSeparator(settingsContent, 660f);

        // ACTION BUTTONS

        CreateButton(
            "Restore Defaults",
            settingsContent,
            "Restore Default Settings",
            30f, 680f,
            740f, 48f,
            27,
            buttonColor,
            RestoreDefaults
        );

        CreateButton(
            "Resume Simulation",
            settingsContent,
            "Resume Simulation",
            30f, 740f,
            740f, 48f,
            27,
            accentColor,
            CloseMenu
        );

        CreateButton(
            "Exit Simulation",
            settingsContent,
            "Exit Simulation",
            30f, 800f,
            740f, 48f,
            27,
            exitColor,
            RequestExit
        );
    }

    void CreateConfirmationContent()
    {
        confirmationContent = CreateRect(
            "Exit Confirmation",
            panel
        );

        Stretch(confirmationContent);

        TextMeshProUGUI heading = CreateText(
            "Confirmation Heading",
            confirmationContent,
            "EXIT SIMULATION?",
            30f, 230f,
            740f, 65f,
            40,
            Color.white,
            true
        );

        heading.alignment =
            TextAlignmentOptions.Center;

        TextMeshProUGUI message = CreateText(
            "Confirmation Message",
            confirmationContent,
            "Do you really want to exit the simulation?\n\n"
            + "You will be returned to the main menu.",
            50f, 320f,
            700f, 140f,
            30,
            Color.white,
            false
        );

        message.alignment =
            TextAlignmentOptions.Center;

        CreateButton(
            "Confirm Exit",
            confirmationContent,
            "Yes, exit",
            30f, 510f,
            355f, 65f,
            30,
            exitColor,
            ExitSimulation
        );

        CreateButton(
            "Cancel Exit",
            confirmationContent,
            "Cancel",
            415f, 510f,
            355f, 65f,
            30,
            buttonColor,
            CancelExit
        );
    }

    // MENU STATE

    public void ToggleMenu()
    {
        if (showMenu)
            CloseMenu();
        else
            OpenMenu();
    }

    public void OpenMenu()
    {
        showMenu = true;
        confirmExit = false;

        root.SetAsLastSibling();

        RefreshSettings();
        UpdateVisibility();
    }

    public void CloseMenu()
    {
        showMenu = false;
        confirmExit = false;

        UpdateVisibility();
    }

    public void HandleBack()
    {
        if (confirmExit)
            CancelExit();
        else
            ToggleMenu();
    }

    void UpdateVisibility()
    {
        IsMenuOpen = showMenu;

        settingsButton.gameObject.SetActive(
            !showMenu
        );

        modal.gameObject.SetActive(showMenu);

        settingsContent.gameObject.SetActive(
            showMenu && !confirmExit
        );

        confirmationContent.gameObject.SetActive(
            showMenu && confirmExit
        );
    }

    // SETTINGS ACTIONS

    void SetVolume(float value)
    {
        AudioListener.volume =
            Mathf.Clamp01(value / 100f);

        RefreshSettings();
    }

    void ToggleGhost()
    {
        if (ghostTrail == null)
            return;

        ghostTrail.SetGhostVisible(
            !ghostTrail.GhostVisible
        );

        RefreshSettings();
    }

    void SetGhostDelay(float value)
    {
        if (ghostTrail == null ||
            !ghostTrail.GhostVisible)
            return;

        ghostTrail.delaySeconds =
            Mathf.Clamp(value / 10f, 0.1f, 3f);

        RefreshSettings();
    }

    void TogglePath()
    {
        if (pathVisualizer == null)
            return;

        pathVisualizer.SetPathVisible(
            !pathVisualizer.PathVisible
        );

        RefreshSettings();
    }

    bool CanChangeMissionSpeed()
    {
        return dataManager != null &&
            dataManager.inputMode ==
                SatelliteDataManager.InputMode.FilePlayback &&
            !dataManager.playbackFinished;
    }

    void SetMissionSpeed(float value)
    {
        if (!CanChangeMissionSpeed())
            return;

        dataManager.playbackSpeed =
            Mathf.Clamp(value / 4f, 0.25f, 4f);

        RefreshSettings();
    }

    public void RestoreDefaults()
    {
        AudioListener.volume = 1f;

        if (ghostTrail != null)
        {
            ghostTrail.delaySeconds = 0.3f;
            ghostTrail.SetGhostVisible(true);
        }

        if (pathVisualizer != null)
            pathVisualizer.SetPathVisible(true);

        if (CanChangeMissionSpeed())
            dataManager.playbackSpeed = 1f;

        RefreshSettings();
    }

    void RefreshSettings()
    {
        if (volumeSlider == null)
            return;

        // Volume

        volumeSlider.SetValueWithoutNotify(
            AudioListener.volume * 100f
        );

        volumeLabel.text =
            "Master volume: " +
            Mathf.RoundToInt(
                AudioListener.volume * 100f
            ) + "%";

        // Ghost satellite

        bool ghostAvailable = ghostTrail != null;

        bool ghostVisible =
            ghostAvailable &&
            ghostTrail.GhostVisible;

        ghostButton.interactable =
            ghostAvailable;

        ghostLabel.text = ghostAvailable
            ? "Ghost satellite: " +
                (ghostVisible ? "ON" : "OFF")
            : "Ghost satellite: unavailable";

        ghostButtonText.text =
            ghostVisible ? "Turn off" : "Turn on";

        // Ghost delay

        float delay = ghostAvailable
            ? ghostTrail.delaySeconds
            : 0.3f;

        delaySlider.SetValueWithoutNotify(
            delay * 10f
        );

        delaySlider.interactable =
            ghostVisible;

        delayLabel.text =
            "Ghost delay: " +
            delay.ToString("F1") + " s";

        delayLabel.color = ghostVisible
            ? Color.white
            : Color.gray;

        // Orbital path

        bool pathAvailable =
            pathVisualizer != null;

        bool pathVisible =
            pathAvailable &&
            pathVisualizer.PathVisible;

        pathButton.interactable =
            pathAvailable;

        pathLabel.text = pathAvailable
            ? "Orbital path: " +
                (pathVisible ? "ON" : "OFF")
            : "Orbital path: unavailable";

        pathButtonText.text =
            pathVisible ? "Turn off" : "Turn on";

        // Mission speed

        float speed = dataManager != null
            ? dataManager.playbackSpeed
            : 1f;

        speedSlider.SetValueWithoutNotify(
            speed * 4f
        );

        speedSlider.interactable =
            CanChangeMissionSpeed();

        if (dataManager == null)
        {
            speedLabel.text =
                "Mission speed: unavailable";
        }
        else if (
            dataManager.inputMode !=
            SatelliteDataManager.InputMode.FilePlayback
        )
        {
            speedLabel.text =
                "Mission speed: unavailable (live)";
        }
        else if (dataManager.playbackFinished)
        {
            speedLabel.text =
                "Mission speed: mission complete";
        }
        else
        {
            speedLabel.text =
                "Mission speed: " +
                speed.ToString("F2") + "x";
        }

        speedLabel.color =
            CanChangeMissionSpeed()
                ? Color.white
                : Color.gray;
    }

    // EXIT CONFIRMATION

    public void RequestExit()
    {
        showMenu = true;
        confirmExit = true;

        UpdateVisibility();
    }

    public void CancelExit()
    {
        confirmExit = false;

        UpdateVisibility();
    }

    public void ExitSimulation()
    {
        IsMenuOpen = false;

        SceneManager.LoadScene("MainMenu");
    }

    // UI CREATION HELPERS

    RectTransform CreateRect(
        string objectName,
        Transform parent
    )
    {
        GameObject obj = new GameObject(
            objectName,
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

    void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;

        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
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
        string objectName,
        Transform parent,
        string content,
        float x,
        float y,
        float width,
        float height,
        int fontSize,
        Color color,
        bool bold
    )
    {
        RectTransform rect =
            CreateRect(objectName, parent);

        Place(rect, x, y, width, height);

        TextMeshProUGUI text =
            rect.gameObject.AddComponent
                <TextMeshProUGUI>();

        text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;

        text.fontStyle = bold
            ? FontStyles.Bold
            : FontStyles.Normal;

        text.alignment =
            TextAlignmentOptions.MidlineLeft;

        text.enableAutoSizing = true;
        text.fontSizeMin = fontSize * 0.65f;
        text.fontSizeMax = fontSize;

        text.raycastTarget = false;

        return text;
    }

    void CreateHeading(
        Transform parent,
        string content,
        float y
    )
    {
        CreateText(
            content,
            parent,
            content,
            30f, y,
            740f, 30f,
            23,
            headingColor,
            true
        );
    }

    void CreateSeparator(
        Transform parent,
        float y
    )
    {
        RectTransform rect =
            CreateRect("Separator", parent);

        Place(
            rect,
            30f, y,
            740f, 2f
        );

        AddImage(
            rect,
            separatorColor,
            false
        );
    }

    Button CreateButton(
        string objectName,
        Transform parent,
        string label,
        float x,
        float y,
        float width,
        float height,
        int fontSize,
        Color color,
        UnityEngine.Events.UnityAction action
    )
    {
        RectTransform rect =
            CreateRect(objectName, parent);

        Place(rect, x, y, width, height);

        Image image =
            AddImage(rect, color, true);

        Button button =
            rect.gameObject.AddComponent<Button>();

        button.targetGraphic = image;

        ColorBlock colors = button.colors;

        colors.normalColor = Color.white;

        colors.highlightedColor =
            new Color(1.5f, 1.5f, 1.5f);

        colors.pressedColor =
            new Color(0.65f, 0.65f, 0.65f);

        colors.selectedColor =
            Color.white;

        colors.disabledColor =
            new Color(0.4f, 0.4f, 0.4f, 0.5f);

        colors.fadeDuration = 0.12f;

        button.colors = colors;

        Navigation navigation =
            button.navigation;

        navigation.mode =
            Navigation.Mode.None;

        button.navigation = navigation;

        button.onClick.AddListener(action);

        TextMeshProUGUI text = CreateText(
            "Button Label",
            rect,
            label,
            0f, 0f,
            width, height,
            fontSize,
            Color.white,
            true
        );

        text.alignment =
            TextAlignmentOptions.Center;

        return button;
    }

    Slider CreateSlider(
        string objectName,
        Transform parent,
        float x,
        float y,
        float width,
        float height,
        float min,
        float max,
        float value,
        bool wholeNumbers,
        UnityEngine.Events.UnityAction<float> action
    )
    {
        RectTransform rect =
            CreateRect(objectName, parent);

        Place(rect, x, y, width, height);

        // Full-size transparent interaction area.

        Image hitArea = AddImage(
            rect,
            new Color(1f, 1f, 1f, 0f),
            true
        );

        Slider slider =
            rect.gameObject.AddComponent<Slider>();

        // Background track

        RectTransform background =
            CreateRect("Background", rect);

        Stretch(background);

        background.offsetMin =
            new Vector2(18f, 10f);

        background.offsetMax =
            new Vector2(-18f, -10f);

        AddImage(
            background,
            new Color(0.15f, 0.23f, 0.34f),
            false
        );

        // Filled portion of track

        RectTransform fillArea =
            CreateRect("Fill Area", rect);

        Stretch(fillArea);

        fillArea.offsetMin =
            new Vector2(18f, 10f);

        fillArea.offsetMax =
            new Vector2(-18f, -10f);

        RectTransform fill =
            CreateRect("Fill", fillArea);

        Stretch(fill);

        AddImage(
            fill,
            accentColor,
            false
        );

        // Handle movement area

        RectTransform handleArea =
            CreateRect("Handle Area", rect);

        Stretch(handleArea);

        handleArea.offsetMin =
            new Vector2(18f, 0f);

        handleArea.offsetMax =
            new Vector2(-18f, 0f);

        RectTransform handle =
            CreateRect("Handle", handleArea);

        handle.anchorMin =
            new Vector2(0f, 0.5f);

        handle.anchorMax =
            new Vector2(0f, 0.5f);

        handle.pivot =
            new Vector2(0.5f, 0.5f);

        handle.sizeDelta =
            new Vector2(36f, 36f);

        handle.anchoredPosition =
            Vector2.zero;

        Image handleImage = AddImage(
            handle,
            Color.white,
            true
        );

        // Configure the slider

        slider.fillRect = fill;
        slider.handleRect = handle;

        slider.targetGraphic = handleImage;

        slider.direction =
            Slider.Direction.LeftToRight;

        slider.minValue = min;
        slider.maxValue = max;

        slider.wholeNumbers = wholeNumbers;

        slider.SetValueWithoutNotify(value);

        Navigation navigation =
            slider.navigation;

        navigation.mode =
            Navigation.Mode.None;

        slider.navigation = navigation;

        ColorBlock colors = slider.colors;

        colors.normalColor = Color.white;

        colors.highlightedColor =
            new Color(0.65f, 0.85f, 1f);

        colors.pressedColor =
            accentColor;

        colors.disabledColor =
            new Color(0.35f, 0.35f, 0.35f);

        slider.colors = colors;

        slider.onValueChanged.AddListener(action);

        return slider;
    }

    void OnDisable()
    {
        IsMenuOpen = false;

        showMenu = false;
        confirmExit = false;

        if (modal != null)
            modal.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        IsMenuOpen = false;

        if (root != null)
            Destroy(root.gameObject);
    }
}