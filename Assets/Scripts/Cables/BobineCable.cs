using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Bobine du stand de câbles : la saisir (grip, de près ou au rayon) choisit son type de câble.
/// Survolée par une main, elle s'éclaire en jaune ; la bobine choisie a son étiquette en vert.
/// Quand le stand est verrouillé, la bobine est grisée et ne peut plus être prise.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class BobineCable : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private CableSelector selector;
    [SerializeField] private CableType type;

    [Tooltip("Parties de la bobine qui s'éclairent au survol")]
    [SerializeField] private Renderer[] rendusSurvol;
    [SerializeField] private Color couleurSurvol = new Color(1f, 0.85f, 0.1f);
    [SerializeField] private Color couleurVerrouillee = new Color(0.55f, 0.55f, 0.55f);

    [Header("Étiquette")]
    [SerializeField] private TMP_Text etiquette;
    [SerializeField] private Renderer fondEtiquette;
    [SerializeField] private Color fondNormal = new Color(0.95f, 0.95f, 0.92f);
    [SerializeField] private Color fondChoisi = new Color(0.55f, 0.9f, 0.55f);

    private XRSimpleInteractable interactable;
    private MaterialPropertyBlock bloc;
    private int survols;

    private void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        bloc = new MaterialPropertyBlock();

        if (etiquette != null && type != null)
            etiquette.text = "<b>" + type.displayName + "</b>\n" + type.voltageLabel;
    }

    private void OnEnable()
    {
        interactable.selectEntered.AddListener(QuandSaisie);
        interactable.hoverEntered.AddListener(QuandSurvolDebut);
        interactable.hoverExited.AddListener(QuandSurvolFin);

        if (selector != null)
        {
            selector.SelectedTypeChanged += Rafraichir;
            selector.VerrouillageChange += Verrouiller;
        }

        // Un survol peut avoir été interrompu par la désactivation du stand.
        survols = 0;
        Verrouiller(selector != null && selector.Verrouille);
        Rafraichir(selector != null ? selector.SelectedType : null);
    }

    private void OnDisable()
    {
        interactable.selectEntered.RemoveListener(QuandSaisie);
        interactable.hoverEntered.RemoveListener(QuandSurvolDebut);
        interactable.hoverExited.RemoveListener(QuandSurvolFin);

        if (selector != null)
        {
            selector.SelectedTypeChanged -= Rafraichir;
            selector.VerrouillageChange -= Verrouiller;
        }
    }

    private bool EstVerrouillee => selector != null && selector.Verrouille;

    private void Verrouiller(bool verrouille)
    {
        // Désactiver l'interactable annule aussi les survols en cours.
        interactable.enabled = !verrouille;
        survols = 0;

        if (verrouille)
            Teinter(couleurVerrouillee);
        else
            Eclairer(false);
    }

    private void QuandSaisie(SelectEnterEventArgs args)
    {
        if (selector != null)
            selector.Select(type);
    }

    // Les deux mains peuvent survoler en même temps : on compte.
    private void QuandSurvolDebut(HoverEnterEventArgs args)
    {
        if (EstVerrouillee)
            return;

        survols++;
        Eclairer(true);
    }

    private void QuandSurvolFin(HoverExitEventArgs args)
    {
        if (EstVerrouillee)
            return;

        survols = Mathf.Max(0, survols - 1);
        Eclairer(survols > 0);
    }

    private void Eclairer(bool actif)
    {
        if (actif)
        {
            Teinter(couleurSurvol);
            return;
        }

        if (rendusSurvol == null)
            return;

        foreach (Renderer r in rendusSurvol)
        {
            if (r != null)
                r.SetPropertyBlock(null); // retour à la couleur du matériau
        }
    }

    private void Teinter(Color couleur)
    {
        if (rendusSurvol == null)
            return;

        foreach (Renderer r in rendusSurvol)
        {
            if (r == null)
                continue;

            r.GetPropertyBlock(bloc);
            bloc.SetColor(BaseColorId, couleur);
            r.SetPropertyBlock(bloc);
        }
    }

    private void Rafraichir(CableType choisi)
    {
        if (fondEtiquette == null)
            return;

        fondEtiquette.GetPropertyBlock(bloc);
        bloc.SetColor(BaseColorId, choisi != null && choisi == type ? fondChoisi : fondNormal);
        fondEtiquette.SetPropertyBlock(bloc);
    }
}
