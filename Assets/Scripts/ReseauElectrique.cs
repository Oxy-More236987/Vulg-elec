using TMPro;
using UnityEngine;

/// <summary>
/// État du réseau électrique de la scène, à un seul endroit.
/// Suit les 3 raccordements du parcours (un raccordement ne compte que s'il est fait
/// avec le bon câble) et allume ce qui est alimenté :
///  - raccordements 1 et 2 faits : les lignes basse tension sont sous tension,
///    donc les lampadaires et les maisons du quartier s'allument ;
///  - raccordement 3 fait en plus : la maison du compteur s'allume.
/// </summary>
public class ReseauElectrique : MonoBehaviour
{
    [Header("Raccordements du joueur (postes du parcours)")]
    [Tooltip("1. Transformateur élévateur vers lignes haute tension")]
    [SerializeField] private PosteRaccordement raccordementHauteTension;
    [Tooltip("2. Transformateur abaisseur vers lignes moyenne tension")]
    [SerializeField] private PosteRaccordement raccordementMoyenneTension;
    [Tooltip("3. Lignes basse tension vers compteur de la maison")]
    [SerializeField] private PosteRaccordement raccordementCompteur;

    [Header("Ce qui s'allume")]
    [Tooltip("Alimentés dès que les lignes basse tension sont sous tension (raccordements 1 et 2)")]
    [SerializeField] private Eclairage[] quartier;
    [Tooltip("Alimentés seulement quand le compteur est raccordé (raccordements 1, 2 et 3)")]
    [SerializeField] private Eclairage[] maisonRaccordee;

    [Header("Affichage du compteur")]
    [SerializeField] private TMP_Text texteCompteur;
    [SerializeField] private string texteNonAlimente = "Aucune alimentation · 0 V";
    [SerializeField] private string texteAlimente = "Alimenté · 230 V";

    public bool LignesHauteTensionAlimentees { get; private set; }
    public bool LignesBasseTensionAlimentees { get; private set; }
    public bool MaisonAlimentee { get; private set; }

    private void Start()
    {
        Appliquer(true);
    }

    private void Update()
    {
        Appliquer(false);
    }

    private void Appliquer(bool forcer)
    {
        bool ht = EstRaccorde(raccordementHauteTension);
        bool bt = ht && EstRaccorde(raccordementMoyenneTension);
        bool maison = bt && EstRaccorde(raccordementCompteur);

        if (!forcer && ht == LignesHauteTensionAlimentees && bt == LignesBasseTensionAlimentees && maison == MaisonAlimentee)
            return;

        LignesHauteTensionAlimentees = ht;
        LignesBasseTensionAlimentees = bt;
        MaisonAlimentee = maison;

        DefinirAllume(quartier, bt);
        DefinirAllume(maisonRaccordee, maison);

        if (texteCompteur != null)
            texteCompteur.text = maison ? texteAlimente : texteNonAlimente;
    }

    private static bool EstRaccorde(PosteRaccordement poste)
    {
        return poste != null && poste.EstRaccordeCorrectement;
    }

    private static void DefinirAllume(Eclairage[] elements, bool allume)
    {
        if (elements == null)
            return;

        foreach (Eclairage element in elements)
        {
            if (element != null)
                element.DefinirAllume(allume);
        }
    }
}
