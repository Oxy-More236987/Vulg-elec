using UnityEngine;

public class ElectricWire : MonoBehaviour
{
    [Header("Wire Settings")]
    [Min(2)]
    public int segmentCount = 5;

    public float segmentSpacing = 0.1f;

    [Header("References")]
    public Rigidbody firstSegment;

    public GameObject segmentTemplate;
}