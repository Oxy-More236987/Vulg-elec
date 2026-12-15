
using GogoGaga.OptimizedRopesAndCables;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[DefaultExecutionOrder(10000)]
public class RopeDistanceLimiter : MonoBehaviour
{
    public enum LimitMode
    {
        // Comportement d'origine : le chemin ancre A -> câble -> ancre B
        // ne peut pas dépasser sa longueur au moment de la prise.
        AnchorPath,

        // Le câble part de sa longueur de base (distance start -> end au lancement)
        // et s'allonge quand on tire, jusqu'à Max Length.
        DynamicLength
    }

    [Header("Mode")]
    [SerializeField] private LimitMode mode = LimitMode.AnchorPath;

    [Header("Longueur dynamique (mode DynamicLength)")]
    [Tooltip("Longueur maximale du câble (m). On ne peut pas tirer l'extrémité au-delà.")]
    [Min(0.01f)]
    [SerializeField] private float maxLength = 2f;
    [Tooltip("Mou ajouté à la distance entre les extrémités (m), pour que le câble pende un peu.")]
    [Min(0f)]
    [SerializeField] private float slack = 0.1f;

    public float BaseLength => baseLength;
    public float MaxLength => maxLength;

    private float baseLength;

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

    private void Start()
    {
        if (mode != LimitMode.DynamicLength || rope == null ||
            rope.StartPoint == null || rope.EndPoint == null)
            return;

        // Longueur de base = distance entre les deux extrémités au lancement.
        baseLength = Mathf.Min(
            Vector3.Distance(rope.StartPoint.position, rope.EndPoint.position),
            maxLength
        );
    }

    private void Update()
    {
        if (mode != LimitMode.DynamicLength || rope == null ||
            rope.StartPoint == null || rope.EndPoint == null)
            return;

        // Le câble s'allonge avec la distance, sans descendre sous la base
        // ni dépasser le max.
        float distance = Vector3.Distance(rope.StartPoint.position, rope.EndPoint.position);

        rope.ropeLength = Mathf.Clamp(
            distance + slack,
            baseLength + slack,
            Mathf.Max(maxLength, baseLength + slack)
        );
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
        if (mode == LimitMode.DynamicLength)
        {
            if (rope == null)
                return;

            activeGrab = grab;
            limitActive = true;
            return;
        }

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

        if (mode == LimitMode.DynamicLength)
            return ConstrainToMaxLength(isStart, requestedPosition);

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

    // Mode DynamicLength : l'extrémité tenue reste dans une sphère
    // de rayon maxLength autour de l'autre extrémité.
    private Vector3 ConstrainToMaxLength(bool isStart, Vector3 requestedPosition)
    {
        Vector3 fixedPoint = isStart
            ? rope.EndPoint.position
            : rope.StartPoint.position;

        float allowedLength = Mathf.Max(0.01f, maxLength - safetyMargin);
        Vector3 offset = requestedPosition - fixedPoint;

        if (offset.magnitude <= allowedLength)
            return requestedPosition;

        return fixedPoint + offset.normalized * allowedLength;
    }
}
