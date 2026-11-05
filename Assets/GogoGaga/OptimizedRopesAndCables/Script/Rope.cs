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
        [Tooltip("The rope will start at this point")]
        [SerializeField] private Transform startPoint;
        public Transform StartPoint => startPoint;

        [Tooltip("This will move at the center hanging from the rope, like a necklace, for example")]
        [SerializeField] private Transform midPoint;
        public Transform MidPoint => midPoint;

        [Tooltip("The rope will end at this point")]
        [SerializeField] private Transform endPoint;
        public Transform EndPoint => endPoint;

        [Header("Rope Settings")]
        [Tooltip("How many points should the rope have, 2 would be a triangle with straight lines, 100 would be a very flexible rope with many parts")]
        [Range(2, 100)] public int linePoints = 10;

        [Tooltip("Value highly dependent on use case, a metal cable would have high stiffness, a rubber rope would have a low one")]
        public float stiffness = 350f;

        [Tooltip("0 is no damping, 50 is a lot")]
        public float damping = 15f;

        [Tooltip("Maximum rope length selected in the Rope Editor. The rope keeps this length unless the anchors are closer; it is then limited to the anchor distance plus Extra Slack.")]
        [Min(0.01f)] public float ropeLength = 15f;

        [Tooltip("Additional length allowed beyond the straight distance between the two snapped endpoints.")]
        [Min(0f)] public float extraSlack = 0.5f;

        [Tooltip("The Rope width set at start (changing this value during run time will produce no effect)")]
        public float ropeWidth = 0.1f;

        [Header("Rational Bezier Weight Control")]
        [Tooltip("Adjust the middle control point weight for the Rational Bezier curve")]
        [Range(1, 15)] public float midPointWeight = 1f;
        private const float StartPointWeight = 1f; //these need to stay at 1, could be removed but makes calling the rational bezier function easier to read and understand
        private const float EndPointWeight = 1f;

        [Header("Midpoint Position")]
        [Tooltip("Position of the midpoint along the line between start and end points")]
        [Range(0.25f, 0.75f)] public float midPointPosition = 0.5f;

        [Header("Ground Collision")]
        [Tooltip("The rope can no longer go through the ground")]
        public bool enableGroundCollision = true;

        [Tooltip("Layers considered as ground. Use a dedicated 'Ground' layer so the rope does not collide with its own anchors")]
        public LayerMask groundLayers = 1; // Default layer

        [Tooltip("Distance kept between the rope and the ground (about the rope radius)")]
        [Min(0f)] public float groundOffset = 0.05f;

        [Tooltip("How far above each rope point the ground check starts. Anything higher than this (ceiling...) is ignored. It is also capped at the height of the highest anchor")]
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
            if (AreEndPointsValid())
            {
                currentValue = GetMidPoint();
                targetValue = currentValue;
                currentVelocity = Vector3.zero;
                SetSplinePoint(); // Ensure initial spline point is set correctly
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
            {
                lineRenderer = GetComponent<LineRenderer>();
            }

            lineRenderer.startWidth = ropeWidth;
            lineRenderer.endWidth = ropeWidth;
        }

        private void Update()
        {
            if (IsPrefab)
            {
                return;
            }
            
            if (AreEndPointsValid())
            {
                SetSplinePoint();

                if (!Application.isPlaying && (IsPointsMoved() || IsRopeSettingsChanged()))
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
            {
                lineRenderer.positionCount = linePoints + 1;
            }

            Vector3 mid = GetMidPoint();
            targetValue = mid;
            mid = currentValue;

            if (midPoint != null)
            {
                midPoint.position = GetCurvePoint(mid, midPointPosition);
            }

            for (int i = 0; i < linePoints; i++)
            {
                Vector3 p = GetCurvePoint(mid, i / (float)linePoints);
                lineRenderer.SetPosition(i, p);
            }

            lineRenderer.SetPosition(linePoints, endPoint.position);
        }

        private float CalculateYFactorAdjustment(float weight)
        {
            //float k = 0.360f; //after testing this seemed to be a good value for most cases, more accurate k is available.
            float k = Mathf.Lerp(0.493f, 0.323f, Mathf.InverseLerp(1, 15, weight)); //K calculation that is more accurate, interpolates between precalculated values.
            float w = 1f + k * Mathf.Log(weight);
            return w;
        }

        private Vector3 GetMidPoint()
        {
            Vector3 startPosition = startPoint.position;
            Vector3 endPosition = endPoint.position;
            Vector3 midPositionOnChord = Vector3.Lerp(startPosition, endPosition, midPointPosition);

            // The endpoint Transforms are snapped into the two anchors.
            // ropeLength is the length selected in the editor, but it is only a maximum:
            // never allow it to exceed the current anchor distance plus the slack margin.
            float straightDistance = Vector3.Distance(startPosition, endPosition);
            float maximumAllowedLength = straightDistance + Mathf.Max(0f, extraSlack);
            float targetCurveLength = Mathf.Max(
                straightDistance,
                Mathf.Min(Mathf.Max(0.01f, ropeLength), maximumAllowedLength));

            // If the selected rope length cannot exceed the straight distance,
            // the rope is straight; do not force it to become longer.
            if (targetCurveLength <= straightDistance + 0.0001f)
                return midPositionOnChord;

            // Find the downward control-point offset whose Bezier arc length matches
            // distance(start, end) + extraSlack. Binary search keeps the existing
            // Bezier shape/weight system while preventing arbitrary stretching.
            float low = 0f;
            float high = Mathf.Max(1f, targetCurveLength);
            for (int i = 0; i < 24; i++)
            {
                float sag = (low + high) * 0.5f;
                Vector3 candidate = midPositionOnChord;
                candidate.y -= sag;
                float candidateLength = CalculateBezierLength(startPosition, candidate, endPosition, 32);

                if (candidateLength < targetCurveLength)
                    low = sag;
                else
                    high = sag;
            }

            midPositionOnChord.y -= (low + high) * 0.5f;
            return midPositionOnChord;
        }

        private float CalculateBezierLength(Vector3 p0, Vector3 p1, Vector3 p2, int segments)
        {
            float length = 0f;
            Vector3 previous = p0;

            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 point = GetRationalBezierPoint(
                    p0, p1, p2, t, StartPointWeight, midPointWeight, EndPointWeight);
                length += Vector3.Distance(previous, point);
                previous = point;
            }

            return length;
        }

        private Vector3 GetRationalBezierPoint(Vector3 p0, Vector3 p1, Vector3 p2, float t, float w0, float w1, float w2)
        {
            //scale each point by its weight (can probably remove w0 and w2 if the midpoint is the only adjustable weight)
            Vector3 wp0 = w0 * p0;
            Vector3 wp1 = w1 * p1;
            Vector3 wp2 = w2 * p2;

            //calculate the denominator of the rational Bézier curve
            float denominator = w0 * Mathf.Pow(1 - t, 2) + 2 * w1 * (1 - t) * t + w2 * Mathf.Pow(t, 2);
            //calculate the numerator and devide by the demoninator to get the point on the curve
            Vector3 point = (wp0 * Mathf.Pow(1 - t, 2) + wp1 * 2 * (1 - t) * t + wp2 * Mathf.Pow(t, 2)) / denominator;

            return point;
        }

        public Vector3 GetPointAt(float t)
        {
            if (!AreEndPointsValid())
            {
                Debug.LogError("StartPoint or EndPoint is not assigned.", gameObject);
                return Vector3.zero;
            }

            return GetCurvePoint(currentValue, t);
        }

        // Point of the rope at t (0..1), with ground collision applied
        private Vector3 GetCurvePoint(Vector3 controlPoint, float t)
        {
            Vector3 p = GetRationalBezierPoint(startPoint.position, controlPoint, endPoint.position, t, StartPointWeight, midPointWeight, EndPointWeight);

            // The two ends stay attached to their anchors
            if (t <= 0f || t >= 1f)
            {
                return p;
            }

            return ApplyGroundCollision(p);
        }

        // Pushes the point up if it is under the ground
        private Vector3 ApplyGroundCollision(Vector3 p)
        {
            if (!enableGroundCollision)
            {
                return p;
            }

            // The ray starts a little above the point (never above the highest anchor), so a ceiling is never hit
            float topY = Mathf.Max(startPoint.position.y, endPoint.position.y) + 0.05f;
            float originY = Mathf.Min(p.y + groundCheckHeight, topY);
            if (p.y >= originY)
            {
                return p;
            }

            Vector3 origin = new Vector3(p.x, originY, p.z);
            float distance = originY - p.y + groundOffset;

            // Only upward-facing surfaces count as ground
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, distance, groundLayers, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.1f)
            {
                float minY = hit.point.y + groundOffset;
                if (p.y < minY)
                {
                    p.y = minY;
                }
            }

            return p;
        }

        private void FixedUpdate()
        {
            if (IsPrefab)
            {
                return;
            }
            
            if (AreEndPointsValid())
            {
                if (!isFirstFrame)
                {
                    SimulatePhysics();
                }

                isFirstFrame = false;
            }
        }

        private void SimulatePhysics()
        {
            float dampingFactor = Mathf.Max(0, 1 - damping * Time.fixedDeltaTime);
            Vector3 acceleration = (targetValue - currentValue) * stiffness * Time.fixedDeltaTime;
            currentVelocity = currentVelocity * dampingFactor + acceleration + otherPhysicsFactors;
            currentValue += currentVelocity * Time.fixedDeltaTime;

            if (Vector3.Distance(currentValue, targetValue) < valueThreshold && currentVelocity.magnitude < velocityThreshold)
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
            // Uncomment if you need to visualize midpoint
            // Gizmos.color = Color.red;
            // Gizmos.DrawSphere(midPos, 0.2f);
        }

        // New API methods for setting start and end points
        // with instantAssign parameter to recalculate the rope immediately, without 
        // animating the rope to the new position.
        // When newStartPoint or newEndPoint is null, the rope will be recalculated immediately

        public void SetStartPoint(Transform newStartPoint, bool instantAssign = false)
        {
            startPoint = newStartPoint;
            prevStartPointPosition = startPoint == null ? Vector3.zero : startPoint.position;

            if (instantAssign || newStartPoint == null)
            {
                RecalculateRope();
            }

            NotifyPointsChanged();
        }
        public void SetMidPoint(Transform newMidPoint, bool instantAssign = false)
        {
            midPoint = newMidPoint;
            prevMidPointPosition = midPoint == null ? 0.5f : midPointPosition;
            
            if (instantAssign || newMidPoint == null)
            {
                RecalculateRope();
            }
            NotifyPointsChanged();
        }
        
        public void SetEndPoint(Transform newEndPoint, bool instantAssign = false)
        {
            endPoint = newEndPoint;
            prevEndPointPosition = endPoint == null ? Vector3.zero : endPoint.position;

            if (instantAssign || newEndPoint == null)
            {
                RecalculateRope();
            }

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
            var startPointMoved = startPoint.position != prevStartPointPosition;
            var endPointMoved = endPoint.position != prevEndPointPosition;
            return startPointMoved || endPointMoved;
        }

        private bool IsRopeSettingsChanged()
        {
            var lineQualityChanged = !Mathf.Approximately(linePoints, prevLineQuality);
            var ropeWidthChanged = !Mathf.Approximately(ropeWidth, prevRopeWidth);
            var stiffnessChanged = !Mathf.Approximately(stiffness, prevstiffness);
            var dampnessChanged = !Mathf.Approximately(damping, prevDampness);
            var extraSlackChanged = !Mathf.Approximately(extraSlack, prevExtraSlack);
            var ropeLengthChanged = !Mathf.Approximately(ropeLength, prevRopeLength);
            var midPointPositionChanged = !Mathf.Approximately(midPointPosition, prevMidPointPosition);
            var midPointWeightChanged = !Mathf.Approximately(midPointWeight, prevMidPointWeight);

            return lineQualityChanged
                   || ropeWidthChanged
                   || stiffnessChanged
                   || dampnessChanged
                   || extraSlackChanged
                   || ropeLengthChanged
                   || midPointPositionChanged
                   || midPointWeightChanged;
        }
    }
}