using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Retient le type de câble choisi par l'élève.
/// Les boutons (CableSelectorButton) appellent Select ; le câble (CableAppearance)
/// et la prise d'arrivée (CableConnectionFeedback) écoutent SelectedTypeChanged.
/// </summary>
public class CableSelector : MonoBehaviour
{
    [Tooltip("Vide = aucun câble choisi au départ (l'élève doit choisir)")]
    [SerializeField] private CableType defaultType;
    [SerializeField] private TMP_Text selectionLabel;

    public CableType SelectedType { get; private set; }

    /// <summary>Choix bloqué (ex. pendant l'explication d'un mauvais câble).</summary>
    public bool Verrouille { get; private set; }

    public event Action<CableType> SelectedTypeChanged;
    public event Action<bool> VerrouillageChange;

    private void Awake()
    {
        Select(defaultType);
    }

    public void Select(CableType type)
    {
        if (type == null || Verrouille)
            return;

        SelectedType = type;

        if (selectionLabel != null)
            selectionLabel.text = "Câble choisi :\n" + type.displayName + "\n" + type.voltageLabel;

        SelectedTypeChanged?.Invoke(type);
    }

    public void Verrouiller(bool verrouiller)
    {
        if (Verrouille == verrouiller)
            return;

        Verrouille = verrouiller;
        VerrouillageChange?.Invoke(verrouiller);
    }
}
