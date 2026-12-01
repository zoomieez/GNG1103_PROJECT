using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using System.Collections.Generic;

[DefaultExecutionOrder(900)]
public class VRSettingsControls : MonoBehaviour
{
    [Header("References")]
    public VRExitMenu menu;

    [Header("Controls")]
    public bool enableKeyboardControls = true;
    public bool enableControllerControls = true;
    public float joystickThreshold = 0.65f;
    public float resetThreshold = 0.25f;

    [Header("Runtime Diagnostics")]
    public string selectedSetting = "NONE";
    public bool leftControllerConnected;
    public bool rightControllerConnected;

    private readonly List<Selectable> settings =
        new List<Selectable>();

    private int selectedIndex;
    private bool previousA;
    private bool previousB;
    private bool previousRightStickClick;
    private bool navigationLocked;
    private bool adjustmentLocked;
    private bool wasOpen;
    private bool wasConfirming;

    private Outline selectionOutline;

    private static int blockedFrame = -1;

    public static bool SimulationInputBlocked
    {
        get
        {
            return VRExitMenu.IsMenuOpen ||
                   Time.frameCount == blockedFrame;
        }
    }

    void Start()
    {
        if (menu == null)
            menu = GetComponent<VRExitMenu>();

        if (menu == null)
        {
            Debug.LogError(
                "VRSettingsControls: Missing VRExitMenu!"
            );

            enabled = false;
        }
    }

    void Update()
    {
        if (!menu.interfaceCreated)
            return;

        InputDevice left =
            InputDevices.GetDeviceAtXRNode(
                XRNode.LeftHand
            );

        InputDevice right =
            InputDevices.GetDeviceAtXRNode(
                XRNode.RightHand
            );

        leftControllerConnected = left.isValid;
        rightControllerConnected = right.isValid;

        bool a = false;
        bool b = false;
        bool rightStickClick = false;

        Vector2 leftStick = Vector2.zero;
        Vector2 rightStick = Vector2.zero;

        if (enableControllerControls)
        {
            left.TryGetFeatureValue(
                CommonUsages.primary2DAxis,
                out leftStick
            );

            right.TryGetFeatureValue(
                CommonUsages.primary2DAxis,
                out rightStick
            );

            right.TryGetFeatureValue(
                CommonUsages.primaryButton,
                out a
            );
            right.TryGetFeatureValue(
                CommonUsages.primary2DAxisClick,
                out rightStickClick
);

            right.TryGetFeatureValue(
                CommonUsages.secondaryButton,
                out b
            );
        }

        bool aPressed = a && !previousA;
        bool bPressed = b && !previousB;

        bool settingsPressed =
            rightStickClick && !previousRightStickClick;

        previousA = a;
        previousB = b;
        previousRightStickClick = rightStickClick;

        if (settingsPressed)
        {
            blockedFrame = Time.frameCount;

            if (menu.showMenu)
            {
                menu.HandleBack();
            }
            else
            {
                menu.OpenMenu();
            }

            return;
        }

        if (!menu.showMenu)
        {
            if (wasOpen)
            {
                blockedFrame = Time.frameCount;
                ClearHighlight();
            }

            wasOpen = false;
            selectedSetting = "NONE";
            return;
        }

        blockedFrame = Time.frameCount;

        if (!wasOpen ||
            wasConfirming != menu.confirmExit)
        {
            BuildSettingsList();

            navigationLocked =
                Mathf.Abs(leftStick.y) > resetThreshold;

            adjustmentLocked =
                Mathf.Abs(rightStick.x) > resetThreshold;

            wasOpen = true;
            wasConfirming = menu.confirmExit;

            return;
        }

        if (bPressed ||
            (enableKeyboardControls &&
             Input.GetKeyDown(KeyCode.Backspace)))
        {
            menu.HandleBack();
            return;
        }

        if (Mathf.Abs(leftStick.y) < resetThreshold)
            navigationLocked = false;

        if (Mathf.Abs(rightStick.x) < resetThreshold)
            adjustmentLocked = false;

        if (!navigationLocked)
        {
            if (leftStick.y >= joystickThreshold)
            {
                MoveSelection(-1);
                navigationLocked = true;
            }
            else if (leftStick.y <= -joystickThreshold)
            {
                MoveSelection(1);
                navigationLocked = true;
            }
        }

        if (!adjustmentLocked)
        {
            if (rightStick.x >= joystickThreshold)
            {
                AdjustSlider(1);
                adjustmentLocked = true;
            }
            else if (rightStick.x <= -joystickThreshold)
            {
                AdjustSlider(-1);
                adjustmentLocked = true;
            }
        }

        if (enableKeyboardControls)
        {
            if (Input.GetKeyDown(KeyCode.UpArrow))
                MoveSelection(-1);

            if (Input.GetKeyDown(KeyCode.DownArrow))
                MoveSelection(1);

            if (Input.GetKeyDown(KeyCode.LeftArrow))
                AdjustSlider(-1);

            if (Input.GetKeyDown(KeyCode.RightArrow))
                AdjustSlider(1);

            if (Input.GetKeyDown(KeyCode.Return))
                ActivateSelected();
        }

        if (aPressed && menu.showMenu)
            ActivateSelected();
    }

    void BuildSettingsList()
    {
        ClearHighlight();
        settings.Clear();

        if (menu.vrCanvas == null)
            return;

        Transform root =
            menu.vrCanvas.transform.Find(
                "VR Settings Interface"
            );

        if (root == null)
            return;

        string contentPath = menu.confirmExit
            ? "Settings Modal/Settings Panel/Exit Confirmation"
            : "Settings Modal/Settings Panel/Settings Content";

        Transform content = root.Find(contentPath);

        if (content == null)
            return;

        if (menu.confirmExit)
        {
            // Select Cancel first to avoid accidental exits.
            AddSetting(content, "Cancel Exit");
            AddSetting(content, "Confirm Exit");
        }
        else
        {
            AddSetting(content, "Volume Slider");
            AddSetting(content, "Ghost Toggle");
            AddSetting(content, "Ghost Delay Slider");
            AddSetting(content, "Path Toggle");
            AddSetting(content, "Mission Speed Slider");
            AddSetting(content, "Restore Defaults");
            AddSetting(content, "Resume Simulation");
            AddSetting(content, "Exit Simulation");
        }

        selectedIndex = 0;

        if (settings.Count > 0)
        {
            if (!settings[selectedIndex].IsInteractable())
                MoveSelection(1);
            else
                HighlightSelection();
        }
    }

    void AddSetting(Transform parent, string name)
    {
        Transform child = parent.Find(name);

        if (child == null)
            return;

        Selectable selectable =
            child.GetComponent<Selectable>();

        if (selectable != null)
            settings.Add(selectable);
    }

    void MoveSelection(int direction)
    {
        if (settings.Count == 0)
            return;

        for (int i = 0; i < settings.Count; i++)
        {
            selectedIndex =
                (selectedIndex + direction +
                 settings.Count) % settings.Count;

            if (settings[selectedIndex] != null &&
                settings[selectedIndex].IsInteractable())
            {
                HighlightSelection();
                return;
            }
        }

        ClearHighlight();
    }

    void AdjustSlider(int direction)
    {
        if (settings.Count == 0)
            return;

        Slider slider =
            settings[selectedIndex] as Slider;

        if (slider == null ||
            !slider.IsInteractable())
            return;

        float step = 1f;

        // Volume changes by 5% per movement.
        if (slider.gameObject.name == "Volume Slider")
            step = 5f;

        slider.value = Mathf.Clamp(
            slider.value + direction * step,
            slider.minValue,
            slider.maxValue
        );
    }

    void ActivateSelected()
    {
        if (settings.Count == 0)
            return;

        Button button =
            settings[selectedIndex] as Button;

        if (button != null &&
            button.IsInteractable())
        {
            button.onClick.Invoke();
        }
    }

    void HighlightSelection()
    {
        ClearHighlight();

        if (settings.Count == 0)
            return;

        Selectable selected = settings[selectedIndex];

        if (selected == null)
            return;

        selectedSetting = selected.gameObject.name;

        selectionOutline =
            selected.gameObject.AddComponent<Outline>();

        selectionOutline.effectColor =
            new Color(0.1f, 0.85f, 1f, 1f);

        selectionOutline.effectDistance =
            new Vector2(4f, -4f);

        selectionOutline.useGraphicAlpha = false;
    }

    void ClearHighlight()
    {
        if (selectionOutline != null)
        {
            selectionOutline.enabled = false;
            Destroy(selectionOutline);
            selectionOutline = null;
        }
    }

    void OnDisable()
    {
        ClearHighlight();
        wasOpen = false;
    }
}