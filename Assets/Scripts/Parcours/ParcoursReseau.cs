using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using VulgElec.Phase1;

/// <summary>
/// Déroulé du parcours du réseau : introduction, puis chaque poste dans l'ordre.
/// Entre deux postes, un clignement (paupières du BlinkCanvas) masque la téléportation :
/// le joueur arrive sur le poste suivant. Bilan final à la fin.
/// </summary>
public class ParcoursReseau : MonoBehaviour
{
    [SerializeField] private ParcoursRepliques repliques;

    [Tooltip("Voix du narrateur (sous-titres + voix 2D)")]
    [SerializeField] private AlexSpeaker narrateur;

    [SerializeField] private PosteRaccordement[] postes;

    [Header("Téléportation entre les postes")]
    [SerializeField] private TeleportationProvider teleportation;
    [Tooltip("Animator du BlinkCanvas (états « close » et « open »)")]
    [SerializeField] private Animator paupieres;
    [SerializeField] private string etatFermer = "close";
    [SerializeField] private string etatOuvrir = "open";
    [Tooltip("Temps passé les yeux fermés, pendant lequel le joueur est déplacé (s)")]
    [Min(0f)]
    [SerializeField] private float dureeYeuxFermes = 0.8f;

    [SerializeField] private bool demarrerAuLancement = true;

    [Tooltip("Tête du joueur (vide = caméra principale)")]
    [SerializeField] private Transform teteJoueur;

    public ParcoursRepliques Repliques => repliques;

    public Vector3 PositionJoueur
    {
        get
        {
            if (teteJoueur == null && Camera.main != null)
                teteJoueur = Camera.main.transform;
            return teteJoueur != null ? teteJoueur.position : Vector3.zero;
        }
    }

    /// <summary>Index du poste en cours (-1 pendant l'introduction, nombre de postes pendant le bilan).</summary>
    public int PosteCourant { get; private set; } = -1;

    public bool Termine { get; private set; }

    private IEnumerator Start()
    {
        if (!demarrerAuLancement)
            yield break;

        yield return null; // laisse le rig XR et les câbles s'initialiser
        yield return Derouler();
    }

    public IEnumerator Derouler()
    {
        yield return Dire("intro");

        for (int i = 0; i < postes.Length; i++)
        {
            PosteCourant = i;

            if (i > 0)
                yield return TeleporterVers(postes[i].Ancre);

            yield return postes[i].Jouer(this);
        }

        PosteCourant = postes.Length;
        yield return Dire("bilan");
        Termine = true;
    }

    /// <summary>Fait dire au narrateur la réplique « id », ou la suite id_0, id_1, ...</summary>
    public IEnumerator Dire(string id)
    {
        if (repliques == null || narrateur == null)
            yield break;

        foreach (Replique r in repliques.TrouverSuite(id))
            yield return narrateur.Dire(r);
    }

    private readonly List<Button> boutonsBloques = new List<Button>();

    /// <summary>
    /// Grise (ou réactive) le bouton de toutes les ancres de téléportation visibles, par exemple
    /// pendant qu'un PNJ parle : le bouton reste visible mais ne peut plus être cliqué.
    /// Seuls les boutons grisés ici sont réactivés ensuite.
    /// </summary>
    public void BloquerAncres(bool bloquer)
    {
        if (bloquer)
        {
            foreach (var ancre in FindObjectsByType<BaseTeleportationInteractable>(FindObjectsSortMode.None))
            {
                foreach (Button bouton in ancre.GetComponentsInChildren<Button>())
                {
                    if (bouton.interactable)
                    {
                        bouton.interactable = false;
                        boutonsBloques.Add(bouton);
                    }
                }
            }
        }
        else
        {
            foreach (Button bouton in boutonsBloques)
            {
                if (bouton != null)
                    bouton.interactable = true;
            }
            boutonsBloques.Clear();
        }
    }

    private IEnumerator TeleporterVers(Transform cible)
    {
        yield return JouerEtat(etatFermer);

        if (teleportation != null && cible != null)
        {
            var demande = new TeleportRequest
            {
                destinationPosition = cible.position,
                destinationRotation = cible.rotation,
                matchOrientation = MatchOrientation.TargetUpAndForward
            };
            teleportation.QueueTeleportRequest(demande);
        }

        yield return new WaitForSeconds(dureeYeuxFermes);
        yield return JouerEtat(etatOuvrir);
    }

    private IEnumerator JouerEtat(string etat)
    {
        if (paupieres == null)
            yield break;

        paupieres.Play(etat, 0, 0f);
        yield return null;

        while (paupieres.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)
            yield return null;
    }
}
