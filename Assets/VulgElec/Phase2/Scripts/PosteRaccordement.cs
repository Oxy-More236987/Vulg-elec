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
///  2. une fois tous écoutés : l'ancre du poste se tourne vers le stand de câbles et le joueur
///     est invité à y revenir ; une fois revenu : mission, consigne de sécurité,
///     puis le stand et le câble deviennent utilisables ;
///  3. choix du câble et réactions : une erreur est commentée (stand grisé pendant ce temps)
///     et le câble reste branché, l'élève choisit une autre bobine ; à la réussite, explication
///     complémentaire s'il y a eu des erreurs ;
///  4. les PNJ « après le câble » apparaissent tous ensemble ; validation du raccordement,
///     puis ils parlent de la même façon ;
///  5. transition, puis le parcours passe au poste suivant.
/// La règle de réussite est ici : le câble branché doit être du type attendu.
/// </summary>
public class PosteRaccordement : MonoBehaviour
{
    [Tooltip("Préfixe des répliques de ce poste (p1, p2, p3)")]
    [SerializeField] private string prefixe = "p1";

    [Tooltip("Point d'arrivée du joueur sur ce poste")]
    [SerializeField] private Transform ancre;

    [Tooltip("Distance (au sol) à l'ancre du poste pour considérer que le joueur y est revenu")]
    [Min(0.1f)]
    [SerializeField] private float rayonAncre = 0.75f;

    [Tooltip("Vers quoi l'ancre se tourne une fois les premiers PNJ écoutés (le stand de câbles)")]
    [SerializeField] private Transform regardCable;

    [Header("Câble")]
    [Tooltip("Extrémité du câble que l'élève branche")]
    [SerializeField] private RopeEndSnap extremite;
    [SerializeField] private CableSelector selecteur;
    [SerializeField] private CableType cableAttendu;
    [Tooltip("Rougit (trop fin) ou fait tomber des $ (trop gros) pendant l'explication d'une erreur")]
    [SerializeField] private EffetsCable effets;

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
            yield return parcours.Dire(prefixe + "_accueil");
            yield return parcours.Dire("consigne_pnj");
            yield return Ecouter(pnjAvant, parcours);
        }

        // 2. Le câble, seulement maintenant : le joueur revient sur l'ancre du poste, face au stand.
        TournerAncreVersCable();
        yield return parcours.Dire(prefixe + "_approche");
        while (!JoueurSurAncre(parcours.PositionJoueur))
            yield return null;

        yield return parcours.Dire(prefixe + "_intro");
        yield return parcours.Dire(prefixe + "_securite");
        ActiverCable(true);

        // 3. Choix et branchement. Une fois branché, le câble reste en place :
        //    après une erreur, l'élève choisit simplement une autre bobine.
        CableType dernierEssai = null;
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

            if (choisi == dernierEssai)
            {
                // Déjà commenté : on attend que l'élève choisisse une autre bobine.
                yield return null;
                continue;
            }

            dernierEssai = choisi;
            Erreurs++;

            // Le stand est grisé pendant que le narrateur explique l'erreur,
            // et le câble montre le problème : trop fin il chauffe, trop gros il coûte trop cher.
            if (selecteur != null)
                selecteur.Verrouiller(true);
            if (effets != null)
            {
                if (choisi.radius < cableAttendu.radius)
                    effets.Surchauffer();
                else
                    effets.TropCher();
            }

            yield return parcours.Dire(prefixe + "_erreur_" + NomType(choisi));

            if (effets != null)
                effets.Arreter();
            if (selecteur != null)
                selecteur.Verrouiller(false);
        }

        // Le bon câble est branché : plus rien à choisir.
        if (selecteur != null)
            selecteur.gameObject.SetActive(false);

        yield return parcours.Dire(prefixe + (Erreurs == 0 ? "_reussite1" : "_reussite2"));

        // L'explication complémentaire n'est dite qu'une fois, à la réussite, et seulement après une erreur.
        if (Erreurs > 0)
            yield return parcours.Dire(prefixe + "_explication");

        // 4. Ce que ce raccordement permet, puis les métiers débloqués
        if (Nombre(pnjApres) > 0)
            yield return Apparaitre(pnjApres);

        yield return parcours.Dire(prefixe + "_validation");

        if (Nombre(pnjApres) > 0)
            yield return Ecouter(pnjApres, parcours);

        // 5. Transition vers la suite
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

    private bool JoueurSurAncre(Vector3 joueur)
    {
        if (ancre == null)
            return true;

        Vector2 a = new Vector2(ancre.position.x, ancre.position.z);
        return Vector2.Distance(a, new Vector2(joueur.x, joueur.z)) <= rayonAncre;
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
