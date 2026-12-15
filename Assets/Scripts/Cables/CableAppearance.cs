using GogoGaga.OptimizedRopesAndCables;
using UnityEngine;

/// <summary>
/// A mettre sur la corde (objet qui porte Rope + RopeMesh).
/// Applique l'épaisseur et la couleur du type choisi dans le CableSelector,
/// en direct : changer de type fait grossir ou maigrir le câble qui pend.
/// </summary>
public class CableAppearance : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private CableSelector selector;
    [SerializeField] private RopeMesh ropeMesh;
    [SerializeField] private Renderer ropeRenderer;

    private MaterialPropertyBlock block;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
    }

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
        if (type == null)
            return;

        if (ropeMesh != null)
            ropeMesh.ropeWidth = type.radius;

        if (ropeRenderer != null)
        {
            ropeRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, type.color);
            ropeRenderer.SetPropertyBlock(block);
        }
    }
}
