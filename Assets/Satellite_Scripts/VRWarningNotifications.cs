using UnityEngine;
using UnityEngine.UI;
using TMPro;

[DefaultExecutionOrder(950)]
public class VRWarningNotifications : MonoBehaviour
{
    [Header("References")]
    public SatelliteWarningManager warningManager;
    public Canvas vrCanvas;
    public TMP_FontAsset font;

    [Header("Layout")]
    public float bannerWidth = 720f;
    public float bannerHeight = 110f;
    public float topMargin = 20f;
    public float accentHeight = 5f;

    [Header("Text Settings")]
    public int titleFontSize = 29;
    public int detailFontSize = 24;

    [Header("Runtime Diagnostics")]
    public bool interfaceCreated;
    public bool notificationVisible;
    public string currentNotification = "NONE";

    private RectTransform root;

    private Image accentLine;

    private TextMeshProUGUI titleText;
    private TextMeshProUGUI detailText;

    private readonly Color backgroundColor =
        new Color(0.04f, 0.08f, 0.15f, 0.97f);

    void Start()
    {
        if (warningManager == null)
        {
            warningManager =
                GetComponent<SatelliteWarningManager>();
        }

        if (warningManager == null ||
            vrCanvas == null)
        {
            Debug.LogError(
                "VRWarningNotifications: Missing references!",
                this
            );

            enabled = false;
            return;
        }

        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        if (font == null)
        {
            Debug.LogError(
                "VRWarningNotifications: TMP font missing!",
                this
            );

            enabled = false;
            return;
        }

        CreateInterface();

        interfaceCreated = true;

        RefreshNotification();
    }

    void LateUpdate()
    {
        if (!interfaceCreated)
            return;

        RefreshNotification();
    }

    void CreateInterface()
    {
        root = CreateRect(
            "VR Warning Notification",
            vrCanvas.transform
        );

        // Position at the top centre.
        root.anchorMin =
            new Vector2(0.5f, 1f);

        root.anchorMax =
            new Vector2(0.5f, 1f);

        root.pivot =
            new Vector2(0.5f, 1f);

        root.anchoredPosition =
            new Vector2(0f, -topMargin);

        root.sizeDelta =
            new Vector2(
                bannerWidth,
                bannerHeight
            );

        // Background.
        AddImage(root, backgroundColor);

        // Notifications must not block UI interaction.
        CanvasGroup canvasGroup =
            root.gameObject.AddComponent<CanvasGroup>();

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        // Coloured accent line.
        RectTransform accentRect =
            CreateRect("Accent Line", root);

        Place(
            accentRect,
            0f, 0f,
            bannerWidth,
            accentHeight
        );

        accentLine =
            AddImage(accentRect, Color.white);

        // Notification title.
        titleText = CreateText(
            "Notification Title",
            root,
            "",
            15f, 12f,
            bannerWidth - 30f,
            44f,
            titleFontSize,
            true
        );

        // Notification description.
        detailText = CreateText(
            "Notification Detail",
            root,
            "",
            15f, 58f,
            bannerWidth - 30f,
            bannerHeight - 66f,
            detailFontSize,
            false
        );

        root.gameObject.SetActive(false);
    }

    void RefreshNotification()
    {
        currentNotification =
            warningManager.NotificationTitle;

        notificationVisible =
            warningManager.isActiveAndEnabled &&
            !string.IsNullOrEmpty(currentNotification) &&
            currentNotification != "NONE";

        if (root.gameObject.activeSelf !=
            notificationVisible)
        {
            root.gameObject.SetActive(
                notificationVisible
            );
        }

        if (!notificationVisible)
            return;

        Color notificationColor =
            warningManager.NotificationColor;

        titleText.text =
            currentNotification;

        titleText.color =
            notificationColor;

        detailText.text =
            warningManager.NotificationDetail;

        accentLine.color =
            notificationColor;

        // Keep notifications above the normal UI,
        // but allow settings to remain in front.
        if (!VRExitMenu.IsMenuOpen)
        {
            root.SetAsLastSibling();
        }
    }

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

    void Place(
        RectTransform rect,
        float x,
        float y,
        float width,
        float height
    )
    {
        rect.anchorMin =
            new Vector2(0f, 1f);

        rect.anchorMax =
            new Vector2(0f, 1f);

        rect.pivot =
            new Vector2(0f, 1f);

        rect.anchoredPosition =
            new Vector2(x, -y);

        rect.sizeDelta =
            new Vector2(width, height);
    }

    Image AddImage(
        RectTransform rect,
        Color color
    )
    {
        Image image =
            rect.gameObject.AddComponent<Image>();

        image.color = color;
        image.raycastTarget = false;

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
        bool bold
    )
    {
        RectTransform rect =
            CreateRect(objectName, parent);

        Place(
            rect,
            x, y,
            width, height
        );

        TextMeshProUGUI text =
            rect.gameObject.AddComponent
                <TextMeshProUGUI>();

        text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.color = Color.white;

        text.fontStyle = bold
            ? FontStyles.Bold
            : FontStyles.Normal;

        text.alignment =
            TextAlignmentOptions.Center;

        text.enableAutoSizing = true;
        text.fontSizeMin = fontSize * 0.65f;
        text.fontSizeMax = fontSize;

        text.raycastTarget = false;

        return text;
    }

    void OnDisable()
    {
        if (root != null)
            root.gameObject.SetActive(false);

        notificationVisible = false;
    }

    void OnDestroy()
    {
        if (root != null)
            Destroy(root.gameObject);
    }
}