using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Bouton du sélecteur : le saisir (grip ou pincement) choisit son type de câble.
/// Le bouton choisi est mis en avant (plus gros, couleur vive), les autres sont assombris.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class CableSelectorButton : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private CableSelector selector;
    [SerializeField] private CableType type;
    [SerializeField] private Renderer buttonRenderer;
    [SerializeField] private float selectedScale = 1.25f;

    private XRSimpleInteractable interactable;
    private MaterialPropertyBlock block;
    private Vector3 baseScale;

    private void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        block = new MaterialPropertyBlock();
        baseScale = transform.localScale;
    }

    private void OnEnable()
    {
        interactable.selectEntered.AddListener(OnSelected);

        if (selector != null)
            selector.SelectedTypeChanged += Refresh;
    }

    private void OnDisable()
    {
        interactable.selectEntered.RemoveListener(OnSelected);

        if (selector != null)
            selector.SelectedTypeChanged -= Refresh;
    }

    private void Start()
    {
        if (selector != null)
            Refresh(selector.SelectedType);
    }

    private void OnSelected(SelectEnterEventArgs args)
    {
        if (selector != null)
            selector.Select(type);
    }

    private void Refresh(CableType selectedType)
    {
        if (type == null)
            return;

        bool isSelected = selectedType == type;

        transform.localScale = isSelected ? baseScale * selectedScale : baseScale;

        if (buttonRenderer != null)
        {
            Color color = isSelected ? type.color : Color.Lerp(type.color, Color.gray, 0.6f);
            buttonRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            buttonRenderer.SetPropertyBlock(block);
        }
    }
}
