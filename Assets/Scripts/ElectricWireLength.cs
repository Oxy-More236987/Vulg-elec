
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(ElectricWire))]
public class WireLengthController : MonoBehaviour
{
    [Header("Physical anchors")]
    public Transform startAnchor;
    public Transform endAnchor;

    [Header("Length reference points")]
    public Transform startTarget;
    public Transform endTarget;

    [Header("Cable length limits")]
    [Min(0.1f)]
    public float minCableLength = 0.5f;

    [Min(0.1f)]
    public float maxCableLength = 3f;

    [Header("Joint stretch")]
    [Min(0f)]
    public float stretchSpring = 500f;

    [Min(0f)]
    public float stretchDamper = 50f;

    private ElectricWire wire;
    private WireVisual visual;

    private readonly List<Rigidbody> segments =
        new List<Rigidbody>();

    private ConfigurableJoint startJoint;
    private ConfigurableJoint endJoint;

    public bool HasStartAnchor => startAnchor != null;
    public bool HasEndAnchor => endAnchor != null;

    private void Awake()
    {
        wire = GetComponent<ElectricWire>();
        visual = GetComponent<WireVisual>();
    }

    private void Start()
    {
        InitializeSegments();

        if (segments.Count < 2)
        {
            Debug.LogError(
                "WireLengthController : il faut au moins deux segments."
            );

            enabled = false;
            return;
        }

        ConfigureSegmentJoints();

        CreateStartAnchor();
        CreateEndAnchor();

        RefreshVisual();
    }

    private void InitializeSegments()
    {
        segments.Clear();

        if (visual == null || visual.segments == null)
        {
            Debug.LogError(
                "WireLengthController : WireVisual ou ses segments manquent."
            );
            return;
        }

        foreach (Rigidbody rb in visual.segments)
        {
            if (rb != null && !segments.Contains(rb))
                segments.Add(rb);
        }

        if (wire.firstSegment != null)
        {
            segments.Remove(wire.firstSegment);
            segments.Insert(0, wire.firstSegment);
        }
    }

    private void ConfigureSegmentJoints()
    {
        int jointCount = 0;

        foreach (Rigidbody rb in segments)
        {
            if (rb != null &&
                rb.GetComponent<ConfigurableJoint>() != null)
            {
                jointCount++;
            }
        }

        if (jointCount == 0)
            return;

        // Longueur de référence de la chaîne.
        float baseLength =
            Mathf.Max(0.01f, wire.segmentSpacing) *
            (segments.Count - 1);

        // Réserve d'allongement disponible pour toute la chaîne.
        float totalStretch = Mathf.Max(
            0.001f,
            maxCableLength - baseLength
        );

        // Répartit cette réserve entre les articulations.
        float stretchPerJoint = totalStretch / jointCount;

        foreach (Rigidbody rb in segments)
        {
            if (rb == null)
                continue;

            ConfigurableJoint joint =
                rb.GetComponent<ConfigurableJoint>();

            if (joint == null || joint.connectedBody == null)
                continue;

            // Axe longitudinal local Y du segment.
            joint.axis = Vector3.up;
            joint.secondaryAxis = Vector3.right;

            joint.xMotion = ConfigurableJointMotion.Limited;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Locked;

            SoftJointLimit limit = joint.linearLimit;
            limit.limit = stretchPerJoint;
            joint.linearLimit = limit;

            SoftJointLimitSpring spring =
                joint.linearLimitSpring;

            spring.spring = stretchSpring;
            spring.damper = stretchDamper;

            joint.linearLimitSpring = spring;

            joint.enablePreprocessing = true;
        }
    }

    private void CreateStartAnchor()
    {
        if (startAnchor == null || segments.Count == 0)
            return;

        startJoint = CreateAnchorJoint(
            segments[0],
            startAnchor
        );
    }

    private void CreateEndAnchor()
    {
        if (endAnchor == null || segments.Count == 0)
            return;

        endJoint = CreateAnchorJoint(
            segments[segments.Count - 1],
            endAnchor
        );
    }

    private ConfigurableJoint CreateAnchorJoint(
        Rigidbody segment,
        Transform target
    )
    {
        if (segment == null || target == null)
            return null;

        ConfigurableJoint joint =
            segment.gameObject.AddComponent<ConfigurableJoint>();

        joint.connectedBody = null;
        joint.autoConfigureConnectedAnchor = false;

        joint.anchor = Vector3.zero;
        joint.connectedAnchor = target.position;

        joint.xMotion = ConfigurableJointMotion.Locked;
        joint.yMotion = ConfigurableJointMotion.Locked;
        joint.zMotion = ConfigurableJointMotion.Locked;

        joint.angularXMotion = ConfigurableJointMotion.Free;
        joint.angularYMotion = ConfigurableJointMotion.Free;
        joint.angularZMotion = ConfigurableJointMotion.Free;

        joint.enablePreprocessing = true;
        joint.projectionMode =
            JointProjectionMode.PositionAndRotation;

        joint.projectionDistance = 0.005f;
        joint.projectionAngle = 1f;

        return joint;
    }

    private void RefreshVisual()
    {
        if (visual != null)
            visual.segments = segments.ToArray();
    }
}
