
using UnityEngine;

[RequireComponent(typeof(WireVisual))]
public class ElectricWire : MonoBehaviour
{
    [Header("Wire Settings")]
    [Min(2)]
    public int segmentCount = 10;

    [Min(0.001f)]
    public float segmentSpacing = 0.1f;

    [Header("References")]
    public Rigidbody firstSegment;
    public GameObject segmentTemplate;

    [Header("End Anchor")]
    public Rigidbody anchorPoint;
    public bool connectLastSegmentToAnchor = true;

    [Header("Anchor Positions")]
    public Vector3 anchorLocalPosition = Vector3.zero;
    public Vector3 anchorPointLocalPosition = Vector3.zero;
}
