using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Prise de raccordement de départ. La saisir (grip ou pincement) fait sortir un câble
/// du type choisi dans le CableSelector.
/// La saisir à nouveau remplace le câble : c'est ainsi que l'élève réessaie
/// ou change de type de câble.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class CableSource : MonoBehaviour
{
    [SerializeField] private CableSelector selector;
    [SerializeField] private Cable cablePrefab;

    [Tooltip("Point de sortie du câble. Son axe Z (bleu) donne la direction de sortie.")]
    [SerializeField] private Transform cableExit;

    private XRSimpleInteractable interactable;
    private Cable currentCable;

    public Cable CurrentCable => currentCable;

    private void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
    }

    private void OnEnable()
    {
        interactable.selectEntered.AddListener(OnSelected);
    }

    private void OnDisable()
    {
        interactable.selectEntered.RemoveListener(OnSelected);
    }

    private void OnSelected(SelectEnterEventArgs args)
    {
        SpawnCable();
    }

    public void SpawnCable()
    {
        if (selector == null || selector.SelectedType == null || cablePrefab == null)
        {
            Debug.LogWarning("CableSource : sélecteur, type choisi ou prefab de câble manquant.", this);
            return;
        }

        if (currentCable != null)
            Destroy(currentCable.gameObject);

        Transform exit = cableExit != null ? cableExit : transform;
        currentCable = Instantiate(cablePrefab, exit.position, exit.rotation);
        currentCable.Initialize(selector.SelectedType);
    }
}
