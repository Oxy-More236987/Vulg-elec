using System.Collections;
using GogoGaga.OptimizedRopesAndCables;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Câble créé par une CableSource. Réutilise la corde GogoGaga (Rope + RopeMesh)
/// et l'extrémité attrapable du projet (XRGrabInteractable + RopeEndSnap).
///
/// - Initialize applique l'épaisseur et la couleur du type, puis fait sortir
///   l'extrémité de la prise jusqu'à sa position de repos.
/// - Tant que le câble n'est pas raccordé, il se déroule : sa longueur suit
///   la distance entre la prise et l'extrémité.
/// - Une fois l'extrémité prise par un socket, la longueur est figée.
/// </summary>
public class Cable : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Corde")]
    [SerializeField] private Rope rope;
    [SerializeField] private RopeMesh ropeMesh;
    [SerializeField] private Renderer ropeRenderer;
    [SerializeField] private Transform startPoint;

    [Header("Extrémité attrapable")]
    [SerializeField] private XRGrabInteractable endGrab;
    [SerializeField] private RopeEndSnap endSnap;
    [SerializeField] private Renderer plugRenderer;

    [Header("Réglages")]
    [Tooltip("Durée de la sortie automatique du câble hors de la prise (s)")]
    [SerializeField] private float stretchDuration = 0.5f;
    [Tooltip("Mou ajouté à la longueur, en proportion de la distance")]
    [SerializeField] private float slackRatio = 0.1f;
    [Tooltip("Mou minimum ajouté à la longueur (m)")]
    [SerializeField] private float minSlack = 0.05f;

    public CableType Type { get; private set; }

    public bool IsConnected => endSnap != null && endSnap.IsSnapped;

    private bool wasConnected;

    private void Awake()
    {
        endGrab.selectEntered.AddListener(endSnap.OnSelectEntered);
        endGrab.selectExited.AddListener(endSnap.OnSelectExited);
    }

    private void OnDestroy()
    {
        if (endGrab != null && endSnap != null)
        {
            endGrab.selectEntered.RemoveListener(endSnap.OnSelectEntered);
            endGrab.selectExited.RemoveListener(endSnap.OnSelectExited);
        }
    }

    public void Initialize(CableType type)
    {
        Type = type;

        ropeMesh.ropeWidth = type.radius;
        SetColor(ropeRenderer, type.color);
        SetColor(plugRenderer, type.color);

        rope.ropeLength = ComputeLength();
        StartCoroutine(StretchRoutine());
    }

    private void Update()
    {
        bool connected = IsConnected;

        if (!connected)
        {
            // Le câble se déroule depuis la prise.
            rope.ropeLength = ComputeLength();
        }
        else if (!wasConnected)
        {
            // Raccordé : on fige la longueur avec un léger mou.
            rope.ropeLength = ComputeLength();
            rope.BothEndsSnapped = true;
            rope.RecalculateRope();
        }

        wasConnected = connected;
    }

    private IEnumerator StretchRoutine()
    {
        Transform end = endGrab.transform;
        Vector3 restLocal = end.localPosition;
        Vector3 startLocal = startPoint.localPosition;

        float t = 0f;

        while (t < 1f)
        {
            // L'élève a attrapé l'extrémité avant la fin : on le laisse faire.
            if (endGrab.isSelected)
                yield break;

            t += Time.deltaTime / Mathf.Max(0.01f, stretchDuration);
            end.localPosition = Vector3.Lerp(startLocal, restLocal, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
    }

    private float ComputeLength()
    {
        float distance = Vector3.Distance(startPoint.position, endGrab.transform.position);
        return distance + Mathf.Max(minSlack, distance * slackRatio);
    }

    private static void SetColor(Renderer target, Color color)
    {
        if (target == null)
            return;

        var block = new MaterialPropertyBlock();
        target.GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        target.SetPropertyBlock(block);
    }
}
