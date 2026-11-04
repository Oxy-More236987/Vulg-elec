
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

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("Wire Generator", EditorStyles.boldLabel);

        if (GUILayout.Button("Update Wire", GUILayout.Height(35)))
        {
            UpdateWire(wire);
        }
    }

    private void UpdateWire(ElectricWire wire)
    {
        if (wire.firstSegment == null)
        {
            Debug.LogError("ElectricWire: First Segment is missing!");
            return;
        }

        if (wire.segmentTemplate == null)
        {
            Debug.LogError("ElectricWire: Segment Template is missing!");
            return;
        }

        if (wire.segmentTemplate.GetComponent<Rigidbody>() == null)
        {
            Debug.LogError("ElectricWire: Template needs a Rigidbody!");
            return;
        }

        if (wire.segmentTemplate.GetComponent<ConfigurableJoint>() == null)
        {
            Debug.LogError("ElectricWire: Template needs a ConfigurableJoint!");
            return;
        }

        if (wire.segmentTemplate == wire.firstSegment.gameObject)
        {
            Debug.LogError("First Segment and Template must be different!");
            return;
        }

        Transform parent = wire.segmentTemplate.transform.parent;

        if (parent != wire.transform)
        {
            Debug.LogError(
                "ElectricWire: Segment Template must be a direct child of ElectricWire."
            );
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();

        Undo.SetCurrentGroupName("Update Electric Wire");

        // Find existing segments.
        Dictionary<int, GameObject> existingSegments =
            new Dictionary<int, GameObject>();

        foreach (Transform child in parent)
        {
            Match match = Regex.Match(
                child.name,
                @"^WireSegment \((\d+)\)$"
            );

            if (match.Success)
            {
                int index = int.Parse(match.Groups[1].Value);

                existingSegments[index] = child.gameObject;
            }
        }

        int count = Mathf.Max(2, wire.segmentCount);

        // Segment 1 is never modified.
        Rigidbody previousBody = wire.firstSegment;

        // Segment 2 is the template.
        GameObject template = wire.segmentTemplate;

        Rigidbody templateBody =
            template.GetComponent<Rigidbody>();

        ConfigurableJoint templateJoint =
            template.GetComponent<ConfigurableJoint>();

        // Connect segment 2 to segment 1.
        Undo.RecordObject(templateJoint, "Connect Segment 2");

        templateJoint.connectedBody = previousBody;

        EditorUtility.SetDirty(templateJoint);

        previousBody = templateBody;

        // Update or create segments 3 and onwards.
        for (int i = 3; i <= count; i++)
        {
            GameObject currentSegment;

            if (existingSegments.ContainsKey(i))
            {
                // Reuse existing segment.
                currentSegment = existingSegments[i];

                Undo.RegisterFullObjectHierarchyUndo(
                    currentSegment,
                    "Update Wire Segment"
                );

                // Copy all template component settings.
                CopyComponents(template, currentSegment);
            }
            else
            {
                // Create a new segment.
                currentSegment = Instantiate(
                    template,
                    parent,
                    false
                );

                Undo.RegisterCreatedObjectUndo(
                    currentSegment,
                    "Create Wire Segment"
                );
            }

            currentSegment.name = $"WireSegment ({i})";

            // Position.
            Vector3 position = template.transform.localPosition;

            position.z += wire.segmentSpacing * (i - 2);

            currentSegment.transform.localPosition = position;

            // Rotation and scale.
            currentSegment.transform.localRotation =
                template.transform.localRotation;

            currentSegment.transform.localScale =
                template.transform.localScale;

            // Connect joint to previous segment.
            ConfigurableJoint joint =
                currentSegment.GetComponent<ConfigurableJoint>();

            Rigidbody currentBody =
                currentSegment.GetComponent<Rigidbody>();

            if (joint == null || currentBody == null)
            {
                Debug.LogError(
                    $"WireSegment ({i}) is missing a Joint or Rigidbody!"
                );

                return;
            }

            Undo.RecordObject(joint, "Connect Wire Joint");

            joint.connectedBody = previousBody;

            EditorUtility.SetDirty(joint);

            previousBody = currentBody;

            EditorUtility.SetDirty(currentSegment);
        }

        // Remove segments exceeding requested count.
        foreach (KeyValuePair<int, GameObject> entry in existingSegments)
        {
            if (entry.Key > count && entry.Value != null)
            {
                Undo.DestroyObjectImmediate(entry.Value);
            }
        }

        // Update WireVisual automatically.
        UpdateWireVisual(wire, count);

        EditorUtility.SetDirty(wire);

        Undo.CollapseUndoOperations(undoGroup);

        Debug.Log(
            $"ElectricWire successfully updated: {count} segments."
        );
    }

    private void UpdateWireVisual(ElectricWire wire, int count)
    {
        WireVisual wireVisual = wire.GetComponent<WireVisual>();

        if (wireVisual == null)
        {
            Debug.LogWarning(
                "ElectricWire: No WireVisual component found!"
            );

            return;
        }

        List<Rigidbody> segments = new List<Rigidbody>();

        // Segment 1.
        segments.Add(wire.firstSegment);

        // Segment 2.
        segments.Add(
            wire.segmentTemplate.GetComponent<Rigidbody>()
        );

        // Segments 3 and onwards.
        for (int i = 3; i <= count; i++)
        {
            string segmentName = $"WireSegment ({i})";

            Transform segment = wire.transform.Find(segmentName);

            if (segment == null)
            {
                Debug.LogError(
                    $"WireVisual: Segment not found: {segmentName}"
                );

                continue;
            }

            Rigidbody body = segment.GetComponent<Rigidbody>();

            if (body != null)
            {
                segments.Add(body);
            }
        }

        Undo.RecordObject(
            wireVisual,
            "Update Wire Visual Segments"
        );

        wireVisual.segments = segments.ToArray();

        EditorUtility.SetDirty(wireVisual);
    }

    private void CopyComponents(
        GameObject source,
        GameObject destination
    )
    {
        Component[] sourceComponents =
            source.GetComponents<Component>();

        foreach (Component sourceComponent in sourceComponents)
        {
            if (sourceComponent == null ||
                sourceComponent is Transform)
            {
                continue;
            }

            System.Type componentType =
                sourceComponent.GetType();

            Component destinationComponent =
                destination.GetComponent(componentType);

            // Add missing component.
            if (destinationComponent == null)
            {
                destinationComponent = Undo.AddComponent(
                    destination,
                    componentType
                );
            }

            // Copy serialized settings.
            Undo.RecordObject(
                destinationComponent,
                "Copy Wire Component"
            );

            EditorUtility.CopySerialized(
                sourceComponent,
                destinationComponent
            );

            EditorUtility.SetDirty(destinationComponent);
        }
    }
}
