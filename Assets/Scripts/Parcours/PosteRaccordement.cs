using System.Collections;
using System.Collections.Generic;
using GogoGaga.OptimizedRopesAndCables;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Un poste du parcours :
///  1. les PNJ « avant le câble » apparaissent tous ensemble ; chacun parle quand le joueur
///     se téléporte sur l'ancre devant lui (dans l'ordre que le joueur veut), puis s'en va ;
///     pendant qu'un PNJ parle, les ancres de téléportation sont bloquées ;
///  2. une fois tous écoutés : l'ancre du poste se tourne vers le stand de câbles,
///     mise en situation, consigne de sécurité, le stand et le câble deviennent utilisables ;
///  3. choix du câble et réactions (erreur commentée puis câble débranché, ou réussite) ;
///  4. les PNJ « après le câble » apparaissent tous ensemble et parlent de la même façon ;
///  5. conclusion, puis le parcours passe au poste suivant.
/// La règle de réussite est ici : le câble branché doit être du type attendu.
/// </summary>
public class PosteRaccordement : MonoBehaviour
{
    [Tooltip("Préfixe des répliques de ce poste (p1, p2, p3)")]
    [SerializeField] private string prefixe = "p1";

    [Tooltip("Point d'arrivée du joueur sur ce poste")]
    [SerializeField] private Transform ancre;

    [Tooltip("Vers quoi l'ancre se tourne une fois les premiers PNJ écoutés (le stand de câbles)")]
    [SerializeField] private Transform regardCable;

    [Header("Câble")]
    [Tooltip("Extrémité du câble que l'élève branche")]
    [SerializeField] private RopeEndSnap extremite;
    [SerializeField] private CableSelector selecteur;
    [SerializeField] private CableType cableAttendu;

    [Header("Métiers")]
    [Tooltip("Écoutés avant de parler du câble")]
    [SerializeField] private Pnj[] pnjAvant;
    [Tooltip("Écoutés après la réussite")]
    [SerializeField] private Pnj[] pnjApres;

    public Transform Ancre => ancre;
    public bool EstRaccordeCorrectement { get; private set; }
    public int Erreurs { get; private set; }

    private void Awake()
    {
        Cacher(pnjAvant);
        Cacher(pnjApres);
        ActiverCable(false);
    }

    public IEnumerator Jouer(ParcoursReseau parcours)
    {
        // 1. Les métiers avant le câble
        if (Nombre(pnjAvant) > 0)
        {
            yield return Apparaitre(pnjAvant);
            yield return parcours.Dire("consigne_pnj");
            yield return Ecouter(pnjAvant, parcours);
        }

        // 2. Le câble, seulement maintenant : en revenant sur l'ancre du poste, on fait face au stand.
        TournerAncreVersCable();
        yield return parcours.Dire(prefixe + "_intro");
        yield return parcours.Dire(prefixe + "_securite");
        ActiverCable(true);

        // 3. Choix et branchement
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

        // 4. Les métiers après le câble
        if (Nombre(pnjApres) > 0)
        {
            yield return Apparaitre(pnjApres);
            yield return parcours.Dire("consigne_pnj_apres");
            yield return Ecouter(pnjApres, parcours);
        }

        // 5. Conclusion
        yield return parcours.Dire(prefixe + "_conclusion");
    }

    /// <summary>Attend que le joueur soit allé écouter chaque PNJ de la liste (un à la fois).</summary>
    private IEnumerator Ecouter(Pnj[] pnjs, ParcoursReseau parcours)
    {
        var restants = new List<Pnj>();
        foreach (Pnj pnj in pnjs)
        {
            if (pnj != null)
                restants.Add(pnj);
        }

        while (restants.Count > 0)
        {
            Pnj devant = null;
            Vector3 joueur = parcours.PositionJoueur;

            foreach (Pnj pnj in restants)
            {
                if (pnj.JoueurDevant(joueur))
                {
                    devant = pnj;
                    break;
                }
            }

            if (devant == null)
            {
                yield return null;
                continue;
            }

            restants.Remove(devant);

            // Le joueur reste devant le PNJ tant qu'il parle.
            parcours.BloquerAncres(true);
            yield return devant.Parler(parcours.Repliques != null ? parcours.Repliques.Trouver("metier_" + devant.NumeroMetier) : null);
            parcours.BloquerAncres(false);

            // Il a dit ce qu'il avait à dire : il s'en va (sans faire attendre le joueur).
            StartCoroutine(devant.Partir());
        }
    }

    private void TournerAncreVersCable()
    {
        if (ancre == null || regardCable == null)
            return;

        Vector3 direction = regardCable.position - ancre.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
            ancre.rotation = Quaternion.LookRotation(direction, Vector3.up);
    }

    /// <summary>Fait apparaître tout le groupe en même temps.</summary>
    private IEnumerator Apparaitre(Pnj[] pnjs)
    {
        var animations = new List<Coroutine>();
        foreach (Pnj pnj in pnjs)
        {
            if (pnj != null)
                animations.Add(StartCoroutine(pnj.Apparaitre()));
        }

        foreach (Coroutine animation in animations)
            yield return animation;
    }

    private void ActiverCable(bool actif)
    {
        if (selecteur != null)
            selecteur.gameObject.SetActive(actif);

        if (extremite != null)
        {
            var saisie = extremite.GetComponent<XRGrabInteractable>();
            if (saisie != null)
                saisie.enabled = actif;
        }
    }

    private static void Cacher(Pnj[] pnjs)
    {
        if (pnjs == null)
            return;

        foreach (Pnj pnj in pnjs)
        {
            if (pnj != null)
                pnj.Cacher();
        }
    }

    private static int Nombre(Pnj[] pnjs)
    {
        return pnjs == null ? 0 : pnjs.Length;
    }

    private static string NomType(CableType type)
    {
        return type == null ? "aucun" : type.name.Replace("Cable_", "");
    }
}
