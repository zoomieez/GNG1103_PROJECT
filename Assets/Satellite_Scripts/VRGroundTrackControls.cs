using UnityEngine;
using UnityEngine.XR;

public class VRGroundTrackControls : MonoBehaviour
{
    [Header("References")]
    public VRGroundTrack groundTrack;

    [Header("Controller Settings")]
    public bool enableControllerControls = true;

    [Header("Keyboard Settings")]
    public bool enableKeyboardControls = true;
    public KeyCode zoomOutKey = KeyCode.Minus;
    public KeyCode zoomInKey = KeyCode.Equals;

    [Header("Runtime Diagnostics")]
    public bool leftControllerConnected;
    public bool rightControllerConnected;

    public bool leftGripPressed;
    public bool rightGripPressed;

    private bool previousLeftGrip;
    private bool previousRightGrip;

    void Start()
    {
        if (groundTrack == null)
        {
            Debug.LogError(
                "VRGroundTrackControls: Missing Ground Track reference!"
            );

            enabled = false;
        }
    }

    void Update()
    {
        if (groundTrack == null ||
            !groundTrack.interfaceCreated)
            return;

        if (enableKeyboardControls &&
            !VRSettingsControls.SimulationInputBlocked)
        {
            HandleKeyboard();
        }

        if (enableControllerControls)
            HandleControllers();
    }

    void HandleKeyboard()
    {
        if (Input.GetKeyDown(zoomOutKey))
            ZoomOut();

        if (Input.GetKeyDown(zoomInKey))
            ZoomIn();
    }

    void HandleControllers()
    {
        InputDevice leftController =
            InputDevices.GetDeviceAtXRNode(
                XRNode.LeftHand
            );

        InputDevice rightController =
            InputDevices.GetDeviceAtXRNode(
                XRNode.RightHand
            );

        leftControllerConnected =
            leftController.isValid;

        rightControllerConnected =
            rightController.isValid;

        leftGripPressed = false;
        rightGripPressed = false;

        if (leftControllerConnected)
        {
            leftController.TryGetFeatureValue(
                CommonUsages.gripButton,
                out leftGripPressed
            );
        }

        if (rightControllerConnected)
        {
            rightController.TryGetFeatureValue(
                CommonUsages.gripButton,
                out rightGripPressed
            );
        }

        if (VRSettingsControls.SimulationInputBlocked)
        {
            previousLeftGrip = leftGripPressed;
            previousRightGrip = rightGripPressed;
            return;
        }

        if (leftGripPressed && !previousLeftGrip)
            ZoomOut();

        if (rightGripPressed && !previousRightGrip)
            ZoomIn();

        previousLeftGrip = leftGripPressed;
        previousRightGrip = rightGripPressed;
    }

    void ZoomOut()
    {
        if (groundTrack.minimized ||
            groundTrack.eclipseMode)
            return;

        groundTrack.ZoomOut();
    }

    void ZoomIn()
    {
        if (groundTrack.minimized ||
            groundTrack.eclipseMode)
            return;

        groundTrack.ZoomIn();
    }
}