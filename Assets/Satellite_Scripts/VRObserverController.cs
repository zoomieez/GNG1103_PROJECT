using UnityEngine;

[DefaultExecutionOrder(1000)]
public class VRObserverController : MonoBehaviour
{
    [Header("Observer References")]
    public Transform desktopCamera;
    public Transform xrOrigin;
    public Camera xrCamera;

    [Header("Observer Settings")]
    public bool followDesktopCamera = true;
    public bool followReferenceRotation = true;

    [Header("Runtime Diagnostics")]
    public bool observerActive;
    public float positionError;
    public float rotationError;

    void LateUpdate()
    {
        observerActive = false;

        if (!followDesktopCamera ||
            desktopCamera == null ||
            xrOrigin == null ||
            xrCamera == null)
        {
            return;
        }

        xrOrigin.position = desktopCamera.position;

        if (followReferenceRotation)
        {
            xrOrigin.rotation = desktopCamera.rotation;
        }

        positionError = Vector3.Distance(
            xrOrigin.position,
            desktopCamera.position
        );

        rotationError = Quaternion.Angle(
            xrOrigin.rotation,
            desktopCamera.rotation
        );

        observerActive = true;
    }
}