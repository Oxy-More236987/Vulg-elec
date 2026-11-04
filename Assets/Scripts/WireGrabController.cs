
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(ElectricWire))]
public class WireGrabController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ElectricWire wire;
    [SerializeField] private WireLengthController lengthController;
    [SerializeField] private WireVisual wireVisual;

    private XRGrabInteractable startGrab;
    private XRGrabInteractable endGrab;

    private Rigidbody currentStartSegment;
    private Rigidbody currentEndSegment;

    private void Awake()
    {
        if (wire == null)
            wire = GetComponent<ElectricWire>();

        if (lengthController == null)
            lengthController = GetComponent<WireLengthController>();

        if (wireVisual == null)
            wireVisual = GetComponent<WireVisual>();
    }

    private void Start()
    {
        RefreshGrabInteractables();
    }

    private void Update()
    {
        RefreshGrabInteractables();
    }

    private void RefreshGrabInteractables()
    {
        if (wireVisual == null ||
            wireVisual.segments == null ||
            wireVisual.segments.Length == 0 ||
            lengthController == null)
        {
            return;
        }

        Rigidbody firstSegment = wireVisual.segments[0];
        Rigidbody lastSegment =
            wireVisual.segments[wireVisual.segments.Length - 1];

        // Premier segment
        if (firstSegment != currentStartSegment)
        {
            currentStartSegment = firstSegment;
            startGrab = GetOrCreateGrab(firstSegment);
        }

        // Dernier segment
        if (lastSegment != currentEndSegment)
        {
            currentEndSegment = lastSegment;
            endGrab = GetOrCreateGrab(lastSegment);
        }

        // Une extrémité attachée à une ancre ne peut pas être saisie.
        if (startGrab != null)
            startGrab.enabled = !lengthController.HasStartAnchor;

        if (endGrab != null)
            endGrab.enabled = !lengthController.HasEndAnchor;
    }

    private XRGrabInteractable GetOrCreateGrab(Rigidbody segment)
    {
        if (segment == null)
            return null;

        XRGrabInteractable grab =
            segment.GetComponent<XRGrabInteractable>();

        if (grab == null)
            grab = segment.gameObject.AddComponent<XRGrabInteractable>();

        grab.movementType =
            XRBaseInteractable.MovementType.VelocityTracking;

        return grab;
    }
}
