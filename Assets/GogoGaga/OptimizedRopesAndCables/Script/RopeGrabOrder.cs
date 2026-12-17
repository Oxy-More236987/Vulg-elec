
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using GogoGaga.OptimizedRopesAndCables;

public class RopeGrabOrder : MonoBehaviour
{
    public enum RopeEnd
    {
        A,
        B
    }

    [Header("Première extrémité autorisée")]
    [SerializeField] private RopeEnd firstEnd = RopeEnd.A;

    [Header("Extrémité A")]
    [SerializeField] private XRGrabInteractable grabA;
    [SerializeField] private RopeEndSnap snapA;

    [Header("Extrémité B")]
    [SerializeField] private XRGrabInteractable grabB;
    [SerializeField] private RopeEndSnap snapB;

    private void LateUpdate()
    {
        if (grabA == null || grabB == null ||
            snapA == null || snapB == null)
            return;

        bool aSnapped = snapA.IsSnapped;
        bool bSnapped = snapB.IsSnapped;

        bool allowA;
        bool allowB;

        if (aSnapped && bSnapped)
        {
            allowA = false;
            allowB = false;
        }
        else if (aSnapped)
        {
            allowA = false;
            allowB = true;
        }
        else if (bSnapped)
        {
            allowA = true;
            allowB = false;
        }
        else
        {
            allowA = firstEnd == RopeEnd.A;
            allowB = firstEnd == RopeEnd.B;
        }

        if (!snapA.Verrouillage) SetGrab(grabA, allowA);
        if (!snapB.Verrouillage) SetGrab(grabB, allowB);
    }

    private void SetGrab(XRGrabInteractable grab, bool allowed)
    {
        if (grab.enabled != allowed)
            grab.enabled = allowed;
    }
}
