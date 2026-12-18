using GogoGaga.OptimizedRopesAndCables;
using UnityEngine;

/// <summary>
/// A mettre sur la corde (objet qui porte Rope + RopeMesh).
/// Applique l'épaisseur du type choisi dans le CableSelector, en direct :
/// changer de type fait grossir ou maigrir le câble qui pend.
/// Pas de couleur : les câbles se distinguent uniquement par leur épaisseur.
/// Tant qu'aucun câble n'est choisi, le câble qui pend est caché.
/// </summary>
public class CableAppearance : MonoBehaviour
{
    [SerializeField] private CableSelector selector;
    [SerializeField] private RopeMesh ropeMesh;

    [Tooltip("Cacher le câble tant qu'aucun type n'est choisi")]
    [SerializeField] private bool cacherSansChoix = true;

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
        if (ropeMesh == null)
            return;

        if (type != null)
            ropeMesh.ropeWidth = type.radius;

        if (cacherSansChoix)
        {
            var rendu = ropeMesh.GetComponent<MeshRenderer>();
            if (rendu != null)
                rendu.enabled = type != null;
        }
    }
}
