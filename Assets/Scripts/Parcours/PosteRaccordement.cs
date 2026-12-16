using System.Collections;
using GogoGaga.OptimizedRopesAndCables;
using UnityEngine;

/// <summary>
/// Un poste du parcours : mise en situation, PNJ qui apparaissent un par un,
/// choix du câble, réactions (erreur / réussite), métiers de fin et conclusion.
/// La règle de réussite est ici : le câble branché doit être du type attendu.
/// Un mauvais câble est commenté puis débranché, pour que l'élève réessaie.
/// </summary>
public class PosteRaccordement : MonoBehaviour
{
    [Tooltip("Préfixe des répliques de ce poste (p1, p2, p3)")]
    [SerializeField] private string prefixe = "p1";

    [Tooltip("Point d'arrivée du joueur sur ce poste")]
    [SerializeField] private Transform ancre;

    [Header("Câble")]
    [Tooltip("Extrémité du câble que l'élève branche")]
    [SerializeField] private RopeEndSnap extremite;
    [SerializeField] private CableSelector selecteur;
    [SerializeField] private CableType cableAttendu;

    [Header("Métiers")]
    [Tooltip("Présentés un par un avant le raccordement")]
    [SerializeField] private Pnj[] pnjAvant;
    [Tooltip("Présentés un par un après la réussite")]
    [SerializeField] private Pnj[] pnjApres;

    public Transform Ancre => ancre;
    public bool EstRaccordeCorrectement { get; private set; }
    public int Erreurs { get; private set; }

    private void Awake()
    {
        Cacher(pnjAvant);
        Cacher(pnjApres);
    }

    public IEnumerator Jouer(ParcoursReseau parcours)
    {
        yield return parcours.Dire(prefixe + "_intro");
        yield return parcours.Dire(prefixe + "_securite");

        foreach (Pnj pnj in pnjAvant)
            yield return Presenter(pnj, parcours);

        while (!EstRaccordeCorrectement)
        {
            while (extremite == null || !extremite.IsSnapped)
                yield return null;

            CableType choisi = selecteur != null ? selecteur.SelectedType : null;

            if (choisi == null)
            {
                // Branché sans avoir choisi de câble : ce n'est pas une erreur de section.
                yield return parcours.Dire("consigne_choisir");
                extremite.ResetEnd();
                yield return null;
                continue;
            }

            if (choisi == cableAttendu)
            {
                EstRaccordeCorrectement = true;
                break;
            }

            Erreurs++;
            yield return parcours.Dire(prefixe + "_erreur_" + NomType(choisi));

            if (Erreurs == 1)
                yield return parcours.Dire(prefixe + "_explication");

            // Mauvais câble : on le débranche, l'extrémité revient à sa place.
            extremite.ResetEnd();
            yield return null;
        }

        yield return parcours.Dire(prefixe + (Erreurs == 0 ? "_reussite1" : "_reussite2"));

        foreach (Pnj pnj in pnjApres)
            yield return Presenter(pnj, parcours);

        yield return parcours.Dire(prefixe + "_conclusion");
    }

    private static IEnumerator Presenter(Pnj pnj, ParcoursReseau parcours)
    {
        if (pnj == null)
            yield break;

        yield return pnj.Apparaitre();
        yield return pnj.Parler(parcours.Repliques != null ? parcours.Repliques.Trouver("metier_" + pnj.NumeroMetier) : null);
    }

    private static void Cacher(Pnj[] pnjs)
    {
        if (pnjs == null)
            return;

        foreach (Pnj pnj in pnjs)
        {
            if (pnj != null)
                pnj.gameObject.SetActive(false);
        }
    }

    private static string NomType(CableType type)
    {
        return type == null ? "aucun" : type.name.Replace("Cable_", "");
    }
}
