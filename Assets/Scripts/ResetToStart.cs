using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Remembers where a grabbable object started and puts it back there.
/// Put it on the suction catheter and the gas tubes, then wire
/// AlarmScenario > On Alarm Start  ->  ResetToStart.ResetPose
/// so every retry starts with the tubes in their original place.
/// </summary>
public class ResetToStart : MonoBehaviour
{
    Vector3 startPosition;
    Quaternion startRotation;

    void Awake()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    [ContextMenu("Reset pose")]
    public void ResetPose()
    {
        // If it is held by a hand or sitting in a socket, release it first.
        var grab = GetComponent<XRGrabInteractable>();
        if (grab != null && grab.isSelected && grab.interactionManager != null)
            grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);

        var rb = GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        transform.SetPositionAndRotation(startPosition, startRotation);
    }
}
