
using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class WireVisual : MonoBehaviour
{
    [Header("Physique")]
    public Rigidbody[] segments;

    [Header("Apparence")]
    [Range(0.005f, 0.1f)]
    public float radius = 0.012f;

    [Range(4, 16)]
    public int sides = 8;

    [Header("Lissage")]
    [Range(1, 8)]
    public int smoothness = 3;

    private Mesh wireMesh;

    private void Start()
    {
        wireMesh = new Mesh();
        wireMesh.name = "Continuous Wire";
        wireMesh.MarkDynamic();

        GetComponent<MeshFilter>().mesh = wireMesh;
    }

    private void LateUpdate()
    {
        if (segments == null || segments.Length < 2)
            return;

        GenerateWire();
    }

    private void GenerateWire()
    {
        Vector3[] points = new Vector3[segments.Length];

        for (int i = 0; i < segments.Length; i++)
        {
            if (segments[i] == null)
                return;

            points[i] = transform.InverseTransformPoint(
                segments[i].transform.position
            );
        }

        Vector3[] smoothPoints = SmoothPoints(points);

        int ringCount = smoothPoints.Length;

        // Un anneau supplémentaire au début et à la fin
        Vector3[] vertices = new Vector3[ringCount * sides + 2];
        Vector2[] uvs = new Vector2[vertices.Length];

        int[] triangles = new int[
            (ringCount - 1) * sides * 6 + sides * 6
        ];

        Vector3 previousForward = Vector3.zero;
        Vector3 previousRight = Vector3.zero;

        for (int i = 0; i < ringCount; i++)
        {
            Vector3 forward;

            if (i == 0)
                forward = smoothPoints[1] - smoothPoints[0];
            else if (i == ringCount - 1)
                forward = smoothPoints[i] - smoothPoints[i - 1];
            else
                forward = smoothPoints[i + 1] - smoothPoints[i - 1];

            if (forward.sqrMagnitude < 0.000001f)
                forward = i > 0 ? previousForward : Vector3.forward;

            forward.Normalize();

            Vector3 right;

            if (i == 0)
            {
                Vector3 reference =
                    Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.95f
                    ? Vector3.right
                    : Vector3.up;

                right = Vector3.Cross(forward, reference).normalized;
            }
            else
            {
                Quaternion rotation =
                    Quaternion.FromToRotation(previousForward, forward);

                right = rotation * previousRight;
                right = Vector3.ProjectOnPlane(right, forward);

                if (right.sqrMagnitude < 0.000001f)
                {
                    Vector3 reference =
                        Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.95f
                        ? Vector3.right
                        : Vector3.up;

                    right = Vector3.Cross(forward, reference);
                }

                right.Normalize();
            }

            Vector3 up = Vector3.Cross(right, forward).normalized;

            for (int j = 0; j < sides; j++)
            {
                float angle = j * Mathf.PI * 2f / sides;

                Vector3 normal =
                    right * Mathf.Cos(angle) +
                    up * Mathf.Sin(angle);

                vertices[i * sides + j] =
                    smoothPoints[i] + normal * radius;

                uvs[i * sides + j] = new Vector2(
                    (float)j / sides,
                    (float)i / (ringCount - 1)
                );
            }

            previousForward = forward;
            previousRight = right;
        }

        // Centres des deux bouchons
        int startCapIndex = ringCount * sides;
        int endCapIndex = startCapIndex + 1;

        vertices[startCapIndex] = smoothPoints[0];
        vertices[endCapIndex] = smoothPoints[ringCount - 1];

        uvs[startCapIndex] = new Vector2(0.5f, 0.5f);
        uvs[endCapIndex] = new Vector2(0.5f, 0.5f);

        int t = 0;

        // Surface latérale du tube
        for (int i = 0; i < ringCount - 1; i++)
        {
            for (int j = 0; j < sides; j++)
            {
                int next = (j + 1) % sides;

                int a = i * sides + j;
                int b = i * sides + next;
                int c = (i + 1) * sides + j;
                int d = (i + 1) * sides + next;

                triangles[t++] = a;
                triangles[t++] = c;
                triangles[t++] = b;

                triangles[t++] = b;
                triangles[t++] = c;
                triangles[t++] = d;
            }
        }

        // Bouchon du début
        for (int j = 0; j < sides; j++)
        {
            int next = (j + 1) % sides;

            triangles[t++] = startCapIndex;
            triangles[t++] = next;
            triangles[t++] = j;
        }

        // Bouchon de fin
        int lastRing = (ringCount - 1) * sides;

        for (int j = 0; j < sides; j++)
        {
            int next = (j + 1) % sides;

            triangles[t++] = endCapIndex;
            triangles[t++] = lastRing + j;
            triangles[t++] = lastRing + next;
        }

        wireMesh.Clear();
        wireMesh.vertices = vertices;
        wireMesh.triangles = triangles;
        wireMesh.uv = uvs;

        wireMesh.RecalculateNormals();
        wireMesh.RecalculateBounds();
    }

    private Vector3[] SmoothPoints(Vector3[] points)
    {
        if (points.Length < 3 || smoothness <= 1)
            return points;

        int count = (points.Length - 1) * smoothness + 1;
        Vector3[] result = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            float p = (float)i / smoothness;

            int index = Mathf.Min(
                Mathf.FloorToInt(p),
                points.Length - 2
            );

            float t = p - index;

            Vector3 p0 = points[Mathf.Max(index - 1, 0)];
            Vector3 p1 = points[index];
            Vector3 p2 = points[index + 1];
            Vector3 p3 = points[Mathf.Min(index + 2, points.Length - 1)];

            result[i] = 0.5f * (
                2f * p1 +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t
            );
        }

        return result;
    }

    private void OnDestroy()
    {
        if (wireMesh != null)
        {
            if (Application.isPlaying)
                Destroy(wireMesh);
            else
                DestroyImmediate(wireMesh);
        }
    }
}
