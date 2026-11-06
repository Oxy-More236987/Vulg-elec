
using UnityEngine;
using System;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GogoGaga.OptimizedRopesAndCables
{
    [ExecuteAlways]
    [RequireComponent(typeof(LineRenderer))]
    public class Rope : MonoBehaviour
    {
        public event Action OnPointsChanged;

        [Header("Rope Transforms")]
        [SerializeField] private Transform startPoint;
        public Transform StartPoint => startPoint;

        [SerializeField] private Transform midPoint;
        public Transform MidPoint => midPoint;

        [SerializeField] private Transform endPoint;
        public Transform EndPoint => endPoint;

        [Header("Fixed Anchors")]
        [SerializeField] private Transform startAnchor;
        [SerializeField] private Transform endAnchor;
        [Min(0f)]
        [SerializeField] private float initialSlack = 1.5f;

        [Header("Rope Settings")]
        [Range(2, 100)] public int linePoints = 10;
        public float stiffness = 350f;
        public float damping = 15f;

        [Min(0.01f)] public float ropeLength = 15f;
        [Min(0f)] public float extraSlack = 0.5f;

        public float RopeLength => ropeLength;
        public float ExtraSlack => extraSlack;

        public bool BothEndsSnapped { get; set; }

        public float ropeWidth = 0.1f;

        [Header("Rational Bezier Weight Control")]
        [Range(1, 15)] public float midPointWeight = 1f;
        private const float StartPointWeight = 1f;
        private const float EndPointWeight = 1f;

        [Header("Midpoint Position")]
        [Range(0.25f, 0.75f)] public float midPointPosition = 0.5f;

        [Header("Ground Collision")]
        public bool enableGroundCollision = true;
        public LayerMask groundLayers = 1;
        [Min(0f)] public float groundOffset = 0.05f;
        [Min(0.01f)] public float groundCheckHeight = 1f;

        private Vector3 currentValue;
        private Vector3 currentVelocity;
        private Vector3 targetValue;
        public Vector3 otherPhysicsFactors { get; set; }

        private const float valueThreshold = 0.01f;
        private const float velocityThreshold = 0.01f;

        private LineRenderer lineRenderer;
        private bool isFirstFrame = true;

        private Vector3 prevStartPointPosition;
        private Vector3 prevEndPointPosition;
        private float prevMidPointPosition;
        private float prevMidPointWeight;
        private float prevLineQuality;
        private float prevRopeWidth;
        private float prevstiffness;
        private float prevDampness;
        private float prevExtraSlack;
        private float prevRopeLength;

        public bool IsPrefab => gameObject.scene.rootCount == 0;

        private void Start()
        {
            InitializeLineRenderer();

            // Initialise la longueur depuis les deux ancres fixes.
            if (startAnchor != null && endAnchor != null)
            {
                float anchorDistance = Vector3.Distance(
                    startAnchor.position,
                    endAnchor.position
                );

                ropeLength = Mathf.Max(
                    0.01f,
                    anchorDistance + initialSlack
                );

                Debug.Log(
                    $"Longueur initiale de la corde : {ropeLength:F2} m",
                    gameObject
                );
            }
            else
            {
                Debug.LogWarning(
                    "Rope : les deux ancres fixes ne sont pas assignées. " +
                    "La longueur actuelle est conservée.",
                    gameObject
                );
            }

            if (AreEndPointsValid())
            {
                currentValue = GetMidPoint();
                targetValue = currentValue;
                currentVelocity = Vector3.zero;
                SetSplinePoint();
            }
        }

        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                InitializeLineRenderer();

                if (AreEndPointsValid())
                {
                    RecalculateRope();
                    SimulatePhysics();
                }
                else
                {
                    lineRenderer.positionCount = 0;
                }
            }
        }

        private void InitializeLineRenderer()
        {
            if (!lineRenderer)
                lineRenderer = GetComponent<LineRenderer>();

            lineRenderer.startWidth = ropeWidth;
            lineRenderer.endWidth = ropeWidth;
        }

        private void Update()
        {
            if (IsPrefab)
                return;

            if (AreEndPointsValid())
            {
                SetSplinePoint();

                if (!Application.isPlaying &&
                    (IsPointsMoved() || IsRopeSettingsChanged()))
                {
                    SimulatePhysics();
                    NotifyPointsChanged();
                }

                prevStartPointPosition = startPoint.position;
                prevEndPointPosition = endPoint.position;
                prevMidPointPosition = midPointPosition;
                prevMidPointWeight = midPointWeight;
                prevLineQuality = linePoints;
                prevRopeWidth = ropeWidth;
                prevstiffness = stiffness;
                prevDampness = damping;
                prevExtraSlack = extraSlack;
                prevRopeLength = ropeLength;
            }
        }

        private bool AreEndPointsValid()
        {
            return startPoint != null && endPoint != null;
        }

        private void SetSplinePoint()
        {
            if (lineRenderer.positionCount != linePoints + 1)
                lineRenderer.positionCount = linePoints + 1;

            Vector3 mid = GetMidPoint();
            targetValue = mid;
            mid = currentValue;

            if (midPoint != null)
                midPoint.position = GetCurvePoint(mid, midPointPosition);

            for (int i = 0; i < linePoints; i++)
            {
                Vector3 p = GetCurvePoint(mid, i / (float)linePoints);
                lineRenderer.SetPosition(i, p);
            }

            lineRenderer.SetPosition(linePoints, endPoint.position);
        }

        private float CalculateYFactorAdjustment(float weight)
        {
            float k = Mathf.Lerp(
                0.493f,
                0.323f,
                Mathf.InverseLerp(1, 15, weight));

            float w = 1f + k * Mathf.Log(weight);
            return w;
        }

        private Vector3 GetMidPoint()
        {
            Vector3 startPosition = startPoint.position;
            Vector3 endPosition = endPoint.position;

            Vector3 midPositionOnChord =
                Vector3.Lerp(startPosition, endPosition, midPointPosition);

            float straightDistance =
                Vector3.Distance(startPosition, endPosition);

            float targetCurveLength;

            if (BothEndsSnapped)
            {
                targetCurveLength = Mathf.Max(straightDistance, ropeLength);
            }
            else
            {
                float availableSlack = Mathf.Max(
                    0f,
                    ropeLength - straightDistance
                );

                float minimumSlack = 0.15f;

                float desiredSlack = Mathf.Max(
                    minimumSlack,
                    availableSlack
                );

                targetCurveLength = straightDistance + desiredSlack;

                targetCurveLength = Mathf.Min(
                    targetCurveLength,
                    ropeLength
                );
            }

            if (targetCurveLength <= straightDistance + 0.0001f)
                return midPositionOnChord;

            float low = 0f;
            float high = Mathf.Max(1f, targetCurveLength);

            for (int i = 0; i < 24; i++)
            {
                float sag = (low + high) * 0.5f;

                Vector3 candidate = midPositionOnChord;
                candidate.y -= sag;

                float candidateLength = CalculateBezierLength(
                    startPosition,
                    candidate,
                    endPosition,
                    32
                );

                if (candidateLength < targetCurveLength)
                    low = sag;
                else
                    high = sag;
            }

            midPositionOnChord.y -= (low + high) * 0.5f;

            return midPositionOnChord;
        }

        private float CalculateBezierLength(
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            int segments)
        {
            float length = 0f;
            Vector3 previous = p0;

            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;

                Vector3 point = GetRationalBezierPoint(
                    p0, p1, p2, t,
                    StartPointWeight,
                    midPointWeight,
                    EndPointWeight
                );

                length += Vector3.Distance(previous, point);
                previous = point;
            }

            return length;
        }

        private Vector3 GetRationalBezierPoint(
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            float t,
            float w0,
            float w1,
            float w2)
        {
            Vector3 wp0 = w0 * p0;
            Vector3 wp1 = w1 * p1;
            Vector3 wp2 = w2 * p2;

            float denominator =
                w0 * Mathf.Pow(1 - t, 2) +
                2 * w1 * (1 - t) * t +
                w2 * Mathf.Pow(t, 2);

            Vector3 point =
                (wp0 * Mathf.Pow(1 - t, 2) +
                 wp1 * 2 * (1 - t) * t +
                 wp2 * Mathf.Pow(t, 2)) / denominator;

            return point;
        }

        public Vector3 GetPointAt(float t)
        {
            if (!AreEndPointsValid())
            {
                Debug.LogError(
                    "StartPoint or EndPoint is not assigned.",
                    gameObject
                );

                return Vector3.zero;
            }

            return GetCurvePoint(currentValue, t);
        }

        private Vector3 GetCurvePoint(Vector3 controlPoint, float t)
        {
            Vector3 p = GetRationalBezierPoint(
                startPoint.position,
                controlPoint,
                endPoint.position,
                t,
                StartPointWeight,
                midPointWeight,
                EndPointWeight
            );

            if (t <= 0f || t >= 1f)
                return p;

            return ApplyGroundCollision(p);
        }

        private Vector3 ApplyGroundCollision(Vector3 p)
        {
            if (!enableGroundCollision)
                return p;

            float topY =
                Mathf.Max(startPoint.position.y, endPoint.position.y) + 0.05f;

            float originY = Mathf.Min(p.y + groundCheckHeight, topY);

            if (p.y >= originY)
                return p;

            Vector3 origin = new Vector3(p.x, originY, p.z);
            float distance = originY - p.y + groundOffset;

            if (Physics.Raycast(
                origin,
                Vector3.down,
                out RaycastHit hit,
                distance,
                groundLayers,
                QueryTriggerInteraction.Ignore
            ) && hit.normal.y > 0.1f)
            {
                float minY = hit.point.y + groundOffset;

                if (p.y < minY)
                    p.y = minY;
            }

            return p;
        }

        private void FixedUpdate()
        {
            if (IsPrefab)
                return;

            if (AreEndPointsValid())
            {
                if (!isFirstFrame)
                    SimulatePhysics();

                isFirstFrame = false;
            }
        }

        private void SimulatePhysics()
        {
            float dampingFactor =
                Mathf.Max(0, 1 - damping * Time.fixedDeltaTime);

            Vector3 acceleration =
                (targetValue - currentValue) *
                stiffness *
                Time.fixedDeltaTime;

            currentVelocity =
                currentVelocity * dampingFactor +
                acceleration +
                otherPhysicsFactors;

            currentValue += currentVelocity * Time.fixedDeltaTime;

            if (Vector3.Distance(currentValue, targetValue) < valueThreshold &&
                currentVelocity.magnitude < velocityThreshold)
            {
                currentValue = targetValue;
                currentVelocity = Vector3.zero;
            }
        }

        private void OnDrawGizmos()
        {
            if (!AreEndPointsValid())
                return;

            Vector3 midPos = GetMidPoint();
        }

        public void SetStartPoint(
            Transform newStartPoint,
            bool instantAssign = false)
        {
            startPoint = newStartPoint;
            prevStartPointPosition =
                startPoint == null ? Vector3.zero : startPoint.position;

            if (instantAssign || newStartPoint == null)
                RecalculateRope();

            NotifyPointsChanged();
        }

        public void SetMidPoint(
            Transform newMidPoint,
            bool instantAssign = false)
        {
            midPoint = newMidPoint;
            prevMidPointPosition =
                midPoint == null ? 0.5f : midPointPosition;

            if (instantAssign || newMidPoint == null)
                RecalculateRope();

            NotifyPointsChanged();
        }

        public void SetEndPoint(
            Transform newEndPoint,
            bool instantAssign = false)
        {
            endPoint = newEndPoint;
            prevEndPointPosition =
                endPoint == null ? Vector3.zero : endPoint.position;

            if (instantAssign || newEndPoint == null)
                RecalculateRope();

            NotifyPointsChanged();
        }

        public void RecalculateRope()
        {
            if (!AreEndPointsValid())
            {
                lineRenderer.positionCount = 0;
                return;
            }

            currentValue = GetMidPoint();
            targetValue = currentValue;
            currentVelocity = Vector3.zero;

            SetSplinePoint();
        }

        private void NotifyPointsChanged()
        {
            OnPointsChanged?.Invoke();
        }

        private bool IsPointsMoved()
        {
            bool startPointMoved =
                startPoint.position != prevStartPointPosition;

            bool endPointMoved =
                endPoint.position != prevEndPointPosition;

            return startPointMoved || endPointMoved;
        }

        private bool IsRopeSettingsChanged()
        {
            bool lineQualityChanged =
                !Mathf.Approximately(linePoints, prevLineQuality);

            bool ropeWidthChanged =
                !Mathf.Approximately(ropeWidth, prevRopeWidth);

            bool stiffnessChanged =
                !Mathf.Approximately(stiffness, prevstiffness);

            bool dampnessChanged =
                !Mathf.Approximately(damping, prevDampness);

            bool extraSlackChanged =
                !Mathf.Approximately(extraSlack, prevExtraSlack);

            bool ropeLengthChanged =
                !Mathf.Approximately(ropeLength, prevRopeLength);

            bool midPointPositionChanged =
                !Mathf.Approximately(midPointPosition, prevMidPointPosition);

            bool midPointWeightChanged =
                !Mathf.Approximately(midPointWeight, prevMidPointWeight);

            return lineQualityChanged ||
                   ropeWidthChanged ||
                   stiffnessChanged ||
                   dampnessChanged ||
                   extraSlackChanged ||
                   ropeLengthChanged ||
                   midPointPositionChanged ||
                   midPointWeightChanged;
        }
    }
}
