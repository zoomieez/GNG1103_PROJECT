using UnityEngine;
using UnityEngine.XR;

public class VRTelemetryControls : MonoBehaviour
{
    [Header("References")]
    public VRTelemetrySidebar sidebar;

    [Header("Joystick Settings")]
    public float joystickThreshold = 0.65f;
    public float joystickResetThreshold = 0.25f;

    [Header("Keyboard Controls")]
    public bool enableKeyboardControls = true;
    public KeyCode toggleKey = KeyCode.T;
    public KeyCode nextPageKey = KeyCode.N;
    public KeyCode previousPageKey = KeyCode.B;

    [Header("Runtime Diagnostics")]
    public bool controllerConnected;
    public bool xButtonPressed;
    public Vector2 joystickInput;
    public bool joystickLocked;

    private bool previousXButton;

    void Start()
    {
        if (sidebar == null)
            sidebar = GetComponent<VRTelemetrySidebar>();

        if (sidebar == null)
        {
            Debug.LogError(
                "VR Telemetry Controls: Sidebar missing!"
            );

            enabled = false;
        }
    }

    void Update()
    {
        if (!sidebar.interfaceCreated)
            return;

        if (!VRSettingsControls.SimulationInputBlocked)
            HandleKeyboard();

        HandleController();
    }

    void HandleKeyboard()
    {
        if (!enableKeyboardControls)
            return;

        if (Input.GetKeyDown(toggleKey))
            sidebar.TogglePanel();

        if (!sidebar.panelOpen)
            return;

        if (Input.GetKeyDown(nextPageKey))
            sidebar.NextPage();

        if (Input.GetKeyDown(previousPageKey))
            sidebar.PreviousPage();
    }

    void HandleController()
    {
        InputDevice leftController =
            InputDevices.GetDeviceAtXRNode(
                XRNode.LeftHand
            );

        controllerConnected = leftController.isValid;

        if (!controllerConnected)
        {
            xButtonPressed = false;
            previousXButton = false;
            joystickInput = Vector2.zero;
            joystickLocked = false;
            return;
        }

        leftController.TryGetFeatureValue(
            CommonUsages.primaryButton,
            out xButtonPressed
        );

        leftController.TryGetFeatureValue(
            CommonUsages.primary2DAxis,
            out joystickInput
        );

        if (VRSettingsControls.SimulationInputBlocked)
        {
            previousXButton = xButtonPressed;
            joystickLocked = true;
            return;
        }

        if (xButtonPressed && !previousXButton)
            sidebar.TogglePanel();

        previousXButton = xButtonPressed;

        if (Mathf.Abs(joystickInput.x) <
            joystickResetThreshold)
        {
            joystickLocked = false;
        }

        if (!sidebar.panelOpen)
        {
            if (Mathf.Abs(joystickInput.x) >=
                joystickThreshold)
            {
                joystickLocked = true;
            }

            return;
        }

        if (joystickLocked)
            return;

        if (joystickInput.x >= joystickThreshold)
        {
            sidebar.NextPage();
            joystickLocked = true;
        }
        else if (joystickInput.x <= -joystickThreshold)
        {
            sidebar.PreviousPage();
            joystickLocked = true;
        }
    }
}