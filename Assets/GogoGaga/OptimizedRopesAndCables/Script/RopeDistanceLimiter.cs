
using GogoGaga.OptimizedRopesAndCables;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[DefaultExecutionOrder(10000)]
public class RopeDistanceLimiter : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rope rope;
    [SerializeField] private RopeConstrainedGrabInteractable startGrab;
    [SerializeField] private RopeConstrainedGrabInteractable endGrab;
    [SerializeField] private Transform anchorA;
    [SerializeField] private Transform anchorB;

    [Header("Settings")]
    [SerializeField] private float safetyMargin = 0.02f;
    [SerializeField] private int searchIterations = 20;

    private float maxPathLength;
    private bool limitActive;
    private RopeConstrainedGrabInteractable activeGrab;

    private void OnEnable()
    {
        if (startGrab != null)
        {
            startGrab.selectEntered.AddListener(OnStartGrab);
            startGrab.selectExited.AddListener(OnRelease);
            startGrab.SetDistanceLimiter(this);
        }

        if (endGrab != null)
        {
            endGrab.selectEntered.AddListener(OnEndGrab);
            endGrab.selectExited.AddListener(OnRelease);
            endGrab.SetDistanceLimiter(this);
        }
    }

    private void OnDisable()
    {
        if (startGrab != null)
        {
            startGrab.selectEntered.RemoveListener(OnStartGrab);
            startGrab.selectExited.RemoveListener(OnRelease);
        }

        if (endGrab != null)
        {
            endGrab.selectEntered.RemoveListener(OnEndGrab);
            endGrab.selectExited.RemoveListener(OnRelease);
        }

        limitActive = false;
        activeGrab = null;
    }

    private void OnStartGrab(SelectEnterEventArgs args)
    {
        BeginGrab(startGrab);
    }

    private void OnEndGrab(SelectEnterEventArgs args)
    {
        BeginGrab(endGrab);
    }

    private void BeginGrab(RopeConstrainedGrabInteractable grab)
    {
        if (rope == null || anchorA == null || anchorB == null)
            return;

        activeGrab = grab;

        // La limite est calculée une seule fois à la prise.
        maxPathLength = GetPathLength();

        limitActive = true;

        Debug.Log(
            "RopeDistanceLimiter : limite initiale = " +
            maxPathLength.ToString("F2") + " m",
            this
        );
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        limitActive = false;
        activeGrab = null;
    }

    private float GetPathLength()
    {
        return
            Vector3.Distance(anchorA.position, rope.StartPoint.position) +
            Vector3.Distance(rope.StartPoint.position, rope.EndPoint.position) +
            Vector3.Distance(rope.EndPoint.position, anchorB.position);
    }

    public Vector3 ConstrainTargetPosition(
        RopeConstrainedGrabInteractable grab,
        Vector3 requestedPosition)
    {
        if (!limitActive || grab != activeGrab)
            return requestedPosition;

        bool isStart = grab == startGrab;

        Vector3 fixedPoint = isStart
            ? rope.EndPoint.position
            : rope.StartPoint.position;

        Vector3 fixedAnchor = isStart
            ? anchorB.position
            : anchorA.position;

        Vector3 movingAnchor = isStart
            ? anchorA.position
            : anchorB.position;

        float fixedSideLength =
            Vector3.Distance(fixedPoint, fixedAnchor);

        float allowedLength =
            maxPathLength - fixedSideLength - safetyMargin;

        if (allowedLength <= 0f)
            return grab.transform.position;

        // La position autorisée doit respecter :
        // distance(ancre, cible) + distance(cible, point fixe)
        // <= longueur disponible.
        float requestedLength =
            Vector3.Distance(movingAnchor, requestedPosition) +
            Vector3.Distance(requestedPosition, fixedPoint);

        if (requestedLength <= allowedLength)
            return requestedPosition;

        // Recherche binaire sur le segment entre la position actuelle
        // et la position demandée.
        Vector3 currentPosition = grab.transform.position;
        Vector3 low = currentPosition;
        Vector3 high = requestedPosition;

        for (int i = 0; i < searchIterations; i++)
        {
            Vector3 middle = (low + high) * 0.5f;

            float pathLength =
                Vector3.Distance(movingAnchor, middle) +
                Vector3.Distance(middle, fixedPoint);

            if (pathLength <= allowedLength)
                low = middle;
            else
                high = middle;
        }

        return low;
    }
}
