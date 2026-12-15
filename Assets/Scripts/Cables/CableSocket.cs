using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Prise d'arrivée : n'accepte que l'extrémité d'un câble (CablePlug).
/// Accepted Type vide = tous les types sont acceptés (scène de test).
/// Affiche si un câble est raccordé, et lequel.
/// </summary>
[RequireComponent(typeof(XRSocketInteractor))]
public class CableSocket : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Tooltip("Type de câble attendu. Vide = tous les types sont acceptés.")]
    [SerializeField] private CableType acceptedType;

    [Header("Retour visuel")]
    [SerializeField] private Renderer indicator;
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private Color waitingColor = new Color(0.35f, 0.35f, 0.35f);
    [SerializeField] private Color connectedColor = new Color(0.2f, 0.8f, 0.25f);

    private XRSocketInteractor socket;
    private Cable connectedCable;
    private bool showsConnected;

    public Cable ConnectedCable => connectedCable;

    public bool canProcess => isActiveAndEnabled;

    private void Awake()
    {
        socket = GetComponent<XRSocketInteractor>();
    }

    private void OnEnable()
    {
        socket.selectFilters.Add(this);
        socket.hoverFilters.Add(this);
        socket.selectEntered.AddListener(OnSelectEntered);
        ShowWaiting();
    }

    private void OnDisable()
    {
        socket.selectFilters.Remove(this);
        socket.hoverFilters.Remove(this);
        socket.selectEntered.RemoveListener(OnSelectEntered);
    }

    private void Update()
    {
        // Le câble raccordé a été retiré (remplacé par un nouveau depuis la prise de départ).
        if (showsConnected && connectedCable == null)
            ShowWaiting();
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        return Accepts(interactable.transform);
    }

    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
    {
        return Accepts(interactable.transform);
    }

    private bool Accepts(Transform candidate)
    {
        CablePlug plug = candidate.GetComponent<CablePlug>();

        if (plug == null || plug.Cable == null)
            return false;

        // Un seul câble par prise.
        if (connectedCable != null && connectedCable != plug.Cable)
            return false;

        return acceptedType == null || plug.Cable.Type == acceptedType;
    }

    private void OnSelectEntered(SelectEnterEventArgs args)
    {
        CablePlug plug = args.interactableObject.transform.GetComponent<CablePlug>();

        if (plug == null || plug.Cable == null)
            return;

        connectedCable = plug.Cable;
        showsConnected = true;
        SetIndicator(connectedColor);

        if (statusLabel != null)
            statusLabel.text = "Raccordé !\n" + connectedCable.Type.displayName;
    }

    private void ShowWaiting()
    {
        connectedCable = null;
        showsConnected = false;
        SetIndicator(waitingColor);

        if (statusLabel != null)
            statusLabel.text = "Prise d'arrivée\nAmène le câble ici";
    }

    private void SetIndicator(Color color)
    {
        if (indicator == null)
            return;

        var block = new MaterialPropertyBlock();
        indicator.GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        indicator.SetPropertyBlock(block);
    }
}
