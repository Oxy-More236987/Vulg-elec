
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

[RequireComponent(typeof(XRSocketInteractor))]
public class SocketObjectFilter : MonoBehaviour, IXRSelectFilter
{
    [Header("Objet autorisé dans ce socket")]
    [SerializeField] private XRBaseInteractable expectedObject;

    private XRSocketInteractor socket;
    public GogoGaga.OptimizedRopesAndCables.RopeEndSnap Fiche =>
        expectedObject ? expectedObject.GetComponent<GogoGaga.OptimizedRopesAndCables.RopeEndSnap>() : null;

    public bool canProcess => isActiveAndEnabled;

    private void Awake()
    {
        socket = GetComponent<XRSocketInteractor>();
    }

    private void OnEnable()
    {
        if (socket == null)
            socket = GetComponent<XRSocketInteractor>();

        socket.selectFilters.Add(this);
    }

    private void OnDisable()
    {
        if (socket != null)
            socket.selectFilters.Remove(this);
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        return expectedObject != null &&
               ReferenceEquals(interactable, expectedObject);
    }
}
