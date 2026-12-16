using GogoGaga.OptimizedRopesAndCables;
using UnityEngine;

/// <summary>
/// A mettre sur la corde (objet qui porte Rope + RopeMesh).
/// Applique l'épaisseur du type choisi dans le CableSelector, en direct :
/// changer de type fait grossir ou maigrir le câble qui pend.
/// Pas de couleur : les câbles se distinguent uniquement par leur épaisseur.
/// </summary>
public class CableAppearance : MonoBehaviour
{
    [SerializeField] private CableSelector selector;
    [SerializeField] private RopeMesh ropeMesh;

    private void OnEnable()
    {
        if (selector != null)
            selector.SelectedTypeChanged += Apply;
    }

    private void OnDisable()
    {
        if (selector != null)
            selector.SelectedTypeChanged -= Apply;
    }

    private void Start()
    {
        if (selector != null)
            Apply(selector.SelectedType);
    }

    private void Apply(CableType type)
    {
        if (type != null && ropeMesh != null)
            ropeMesh.ropeWidth = type.radius;
    }
}
