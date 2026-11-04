
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Text.RegularExpressions;

[CustomEditor(typeof(ElectricWire))]
public class ElectricWireEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        ElectricWire wire = (ElectricWire)target;

        EditorGUILayout.Space(10);

        if (GUILayout.Button("Update Wire", GUILayout.Height(35)))
        {
            UpdateWire(wire);
        }
    }

    private void UpdateWire(ElectricWire wire)
    {
        if (wire.firstSegment == null || wire.segmentTemplate == null)
        {
            Debug.LogError("Assign First Segment and Segment Template.");
            return;
        }

        Transform parent = wire.transform;

        if (wire.firstSegment.transform.parent != parent ||
            wire.segmentTemplate.transform.parent != parent)
        {
            Debug.LogError("First Segment and Template must be direct children of ElectricWire.");
            return;
        }

        Rigidbody templateBody = wire.segmentTemplate.GetComponent<Rigidbody>();
        ConfigurableJoint templateJoint = wire.segmentTemplate.GetComponent<ConfigurableJoint>();

        if (templateBody == null || templateJoint == null)
        {
            Debug.LogError("WireSegment (2) needs a Rigidbody and ConfigurableJoint.");
            return;
        }

        wire.segmentCount = Mathf.Max(2, wire.segmentCount);

        Undo.RegisterFullObjectHierarchyUndo(parent.gameObject, "Update Wire");

        List<Transform> existingSegments = new List<Transform>();

        foreach (Transform child in parent)
        {
            Match match = Regex.Match(child.name, @"^WireSegment \((\d+)\)$");

            if (match.Success && int.Parse(match.Groups[1].Value) >= 3)
                existingSegments.Add(child);
        }

        existingSegments.Sort((a, b) => GetIndex(a.name).CompareTo(GetIndex(b.name)));

        List<Rigidbody> bodies = new List<Rigidbody>
        {
            wire.firstSegment,
            templateBody
        };

        templateJoint.connectedBody = wire.firstSegment;
        ConfigureChainJoint(templateJoint);

        Rigidbody previousBody = templateBody;

        for (int i = 3; i <= wire.segmentCount; i++)
        {
            Transform segmentTransform;

            if (existingSegments.Count >= i - 2)
            {
                segmentTransform = existingSegments[i - 3];
            }
            else
            {
                GameObject instance = PrefabUtility.InstantiatePrefab(
                    wire.segmentTemplate,
                    parent
                ) as GameObject;

                if (instance == null)
                    instance = Instantiate(wire.segmentTemplate, parent);

                Undo.RegisterCreatedObjectUndo(instance, "Create Wire Segment");
                segmentTransform = instance.transform;
            }

            segmentTransform.name = "WireSegment (" + i + ")";

            segmentTransform.localPosition =
                wire.segmentTemplate.transform.localPosition +
                Vector3.forward * wire.segmentSpacing * (i - 2);

            segmentTransform.localRotation = wire.segmentTemplate.transform.localRotation;
            segmentTransform.localScale = wire.segmentTemplate.transform.localScale;

            Rigidbody body = segmentTransform.GetComponent<Rigidbody>();
            ConfigurableJoint joint = segmentTransform.GetComponent<ConfigurableJoint>();

            if (body == null || joint == null)
            {
                Debug.LogError("A generated segment needs a Rigidbody and ConfigurableJoint.");
                return;
            }

            joint.connectedBody = previousBody;
            ConfigureChainJoint(joint);

            bodies.Add(body);
            previousBody = body;
        }

        // Remove surplus generated segments.
        for (int i = existingSegments.Count - 1; i >= wire.segmentCount - 2; i--)
        {
            if (existingSegments[i] != null)
                Undo.DestroyObjectImmediate(existingSegments[i].gameObject);
        }

        // Update the visual segment list before moving the chain.
        UpdateWireVisual(wire, bodies);

        // Position the entire chain and create the anchor joint.
        UpdateAnchor(wire, previousBody, bodies);

        EditorUtility.SetDirty(wire);
        EditorUtility.SetDirty(wire.GetComponent<WireVisual>());

        Debug.Log("Wire updated successfully.");
    }

    private int GetIndex(string objectName)
    {
        Match match = Regex.Match(objectName, @"\((\d+)\)");
        return match.Success ? int.Parse(match.Groups[1].Value) : 0;
    }

    private void ConfigureChainJoint(ConfigurableJoint joint)
    {
        joint.autoConfigureConnectedAnchor = true;

        joint.xMotion = ConfigurableJointMotion.Locked;
        joint.yMotion = ConfigurableJointMotion.Locked;
        joint.zMotion = ConfigurableJointMotion.Locked;

        joint.angularXMotion = ConfigurableJointMotion.Limited;
        joint.angularYMotion = ConfigurableJointMotion.Limited;
        joint.angularZMotion = ConfigurableJointMotion.Limited;
    }


    private void UpdateAnchor(ElectricWire wire, Rigidbody lastBody, List<Rigidbody> bodies)
    {
        RemoveExtraJoints(lastBody.gameObject);

        if (!wire.connectLastSegmentToAnchor || wire.anchorPoint == null)
            return;

        // Position mondiale du point d'attache sur l'ancre.
        Vector3 targetPosition = wire.anchorPoint.transform.TransformPoint(
            wire.anchorPointLocalPosition
        );

        // Position mondiale du point d'attache du dernier segment.
        Vector3 currentPosition = lastBody.transform.TransformPoint(
            wire.anchorLocalPosition
        );

        // Décalage commun à toute la chaîne.
        Vector3 offset = targetPosition - currentPosition;

        // Déplacer tous les segments ensemble.
        foreach (Rigidbody body in bodies)
        {
            if (body == null)
                continue;

            body.transform.position += offset;
        }

        Physics.SyncTransforms();

        // Créer le joint d'ancrage.
        ConfigurableJoint anchorJoint =
            Undo.AddComponent<ConfigurableJoint>(lastBody.gameObject);

        anchorJoint.connectedBody = wire.anchorPoint;
        anchorJoint.autoConfigureConnectedAnchor = false;

        anchorJoint.anchor = wire.anchorLocalPosition;
        anchorJoint.connectedAnchor = wire.anchorPointLocalPosition;

        anchorJoint.xMotion = ConfigurableJointMotion.Locked;
        anchorJoint.yMotion = ConfigurableJointMotion.Locked;
        anchorJoint.zMotion = ConfigurableJointMotion.Locked;

        anchorJoint.angularXMotion = ConfigurableJointMotion.Free;
        anchorJoint.angularYMotion = ConfigurableJointMotion.Free;
        anchorJoint.angularZMotion = ConfigurableJointMotion.Free;
    }

    private void RemoveExtraJoints(GameObject segment)
    {
        ConfigurableJoint[] joints = segment.GetComponents<ConfigurableJoint>();

        // Keep the chain joint, remove previous anchor joints.
        for (int i = 1; i < joints.Length; i++)
        {
            Undo.DestroyObjectImmediate(joints[i]);
        }
    }

    private void UpdateWireVisual(ElectricWire wire, List<Rigidbody> bodies)
    {
        WireVisual visual = wire.GetComponent<WireVisual>();

        if (visual != null)
            visual.segments = bodies.ToArray();
    }
}
