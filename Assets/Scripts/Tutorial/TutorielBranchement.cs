using System.Collections;
using GogoGaga.OptimizedRopesAndCables;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using VulgElec.Phase1;

namespace VulgElec.Tutoriel
{
    /// <summary>
    /// Tutoriel VR « brancher le telephone » : lit l'etat reel du montage, enchaine les consignes
    /// (sous-titres d'AlexSpeaker) et declenche une seule fois la transition vers la scene suivante.
    /// Ne gere ni le grab, ni la locomotion, ni le cablage : ils restent ceux du projet
    /// (XRI, RopeEndSnap, SocketObjectFilter).
    /// </summary>
    public class TutorielBranchement : MonoBehaviour
    {
        [System.Serializable]
        public class Connexion
        {
            [Tooltip("Piece qui se branche (embout du cable ou chargeur) : son RopeEndSnap dit si elle est verrouillee dans un socket.")]
            public RopeEndSnap piece;
            [Tooltip("Point d'attache du port attendu (enfant « Attache » du port).")]
            public Transform port;
            [Tooltip("Point de la piece qui doit coincider avec le port (ex. Attache_Prise du chargeur). Vide = la piece elle-meme.")]
            public Transform contact;

            public bool Branchee(float tolerance)
            {
                if (piece == null || port == null || !piece.IsSnapped) return false;
                Transform point = contact != null ? contact : piece.transform;
                return Vector3.Distance(point.position, port.position) <= tolerance;
            }
        }

        [Header("Montage (etat reel lu a chaque image)")]
        [SerializeField] Connexion cableCoteTelephone = new Connexion();
        [SerializeField] Connexion cableCoteChargeur = new Connexion();
        [SerializeField] Connexion chargeurDansPrise = new Connexion();
        [Tooltip("Ecart maximal (m) entre la piece et son port pour compter la connexion.")]
        [SerializeField, Min(0.001f)] float tolerance = 0.05f;

        [Header("Progression des consignes")]
        [Tooltip("Tete du joueur (Main Camera du rig).")]
        [SerializeField] Transform tete;
        [Tooltip("Zone d'approche devant le poste (collider en trigger).")]
        [SerializeField] Collider zoneApproche;
        [Tooltip("Pieces dont la prise en main fait passer a la consigne de branchement (embouts du cable, chargeur).")]
        [SerializeField] XRBaseInteractable[] piecesManipulables = new XRBaseInteractable[0];

        [Header("Sous-titres")]
        [SerializeField] AlexSpeaker sousTitres;
        [SerializeField] Replique consigneApproche = new Replique("Approche-toi de la table.");
        [SerializeField] Replique consigneSaisie = new Replique("Vise le câble et saisis-le à distance.");
        [SerializeField] Replique consigneBranchement = new Replique("Relie le téléphone au chargeur, puis branche le chargeur à la prise.");
        [SerializeField] Replique conclusionBranche = new Replique("Tout est bien branché… mais il n'y a pas de courant.");
        [SerializeField] Replique conclusionCourant = new Replique("Il faut rétablir le courant dans la ville et la maison.", 8f);
        [Tooltip("Rappel de la consigne en cours si rien ne change (s). 0 = pas de rappel.")]
        [SerializeField, Min(0f)] float delaiRappel = 15f;

        [Header("Fin")]
        [Tooltip("Temps (s) pendant lequel le montage doit rester complet avant la conclusion : le joueur voit que le telephone ne charge pas.")]
        [SerializeField, Min(0f)] float delaiAvantConclusion = 1.5f;
        [Tooltip("Temps minimal de lecture du dernier sous-titre (s) avant de lancer la transition.")]
        [SerializeField, Min(0f)] float delaiFinal = 2.5f;
        [Tooltip("Le fondu demarre ce nombre de secondes avant la fin du dernier sous-titre (il reste lisible pendant le debut du fondu).")]
        [SerializeField, Min(0f)] float avanceFondu = 0.8f;
        [Tooltip("Transition existante (scene cible reglee sur ce composant).")]
        [SerializeField] Phase1Transition transition;

        enum Etape { Approche, Saisie, Branchement }

        Etape etape;
        bool etapeAffichee;
        bool approcheFaite;
        bool pieceManipulee;
        float derniereConsigne;
        float debutMontageComplet = -1f;
        bool conclusionLancee;

        public bool MontageComplet =>
            cableCoteTelephone.Branchee(tolerance) &&
            cableCoteChargeur.Branchee(tolerance) &&
            chargeurDansPrise.Branchee(tolerance);

        void Update()
        {
            if (conclusionLancee) return;

            // --- Fin : uniquement l'etat reel des trois connexions, au meme instant.
            if (MontageComplet)
            {
                if (debutMontageComplet < 0f) debutMontageComplet = Time.time;
                if (Time.time - debutMontageComplet >= delaiAvantConclusion)
                {
                    conclusionLancee = true;
                    StartCoroutine(Conclure());
                }
                return;
            }
            debutMontageComplet = -1f;

            // --- Consignes : on ne redemande pas une action deja faite.
            if (!approcheFaite && tete != null && zoneApproche != null)
                approcheFaite = zoneApproche.bounds.Contains(tete.position);
            if (!pieceManipulee)
                pieceManipulee = PieceEnMain() || UneConnexionFaite();

            Etape voulue = pieceManipulee ? Etape.Branchement : approcheFaite ? Etape.Saisie : Etape.Approche;
            if (voulue != etape)
            {
                etape = voulue;
                etapeAffichee = false;
                if (sousTitres != null) sousTitres.Passer(); // la consigne perimee s'efface
            }

            if (sousTitres == null || sousTitres.EnParole) return;
            bool rappel = delaiRappel > 0f && Time.time - derniereConsigne >= delaiRappel;
            if (!etapeAffichee || rappel)
            {
                etapeAffichee = true;
                derniereConsigne = Time.time;
                StartCoroutine(sousTitres.Dire(Consigne(etape)));
            }
        }

        Replique Consigne(Etape e) => e switch
        {
            Etape.Approche => consigneApproche,
            Etape.Saisie => consigneSaisie,
            _ => consigneBranchement,
        };

        bool PieceEnMain()
        {
            foreach (XRBaseInteractable piece in piecesManipulables)
            {
                if (piece == null || !piece.isSelected) continue;
                foreach (var interacteur in piece.interactorsSelecting)
                    if (!(interacteur is XRSocketInteractor)) return true;
            }
            return false;
        }

        bool UneConnexionFaite() =>
            cableCoteTelephone.Branchee(tolerance) ||
            cableCoteChargeur.Branchee(tolerance) ||
            chargeurDansPrise.Branchee(tolerance);

        IEnumerator Conclure()
        {
            float attente = delaiFinal;
            if (sousTitres != null)
            {
                sousTitres.Passer();
                while (sousTitres.EnParole) yield return null;
                yield return sousTitres.Dire(conclusionBranche);
                // Le dernier sous-titre reste affiche pendant la lecture et le debut du fondu.
                StartCoroutine(sousTitres.Dire(conclusionCourant));
                attente = Mathf.Max(delaiFinal, sousTitres.Duree(conclusionCourant) - avanceFondu);
            }
            yield return new WaitForSeconds(attente);
            if (transition != null) transition.Declencher(); // Phase1Transition ne charge qu'une fois
            else Debug.LogWarning("[Tutoriel] Aucune transition assignee : la scene suivante ne sera pas chargee.", this);
        }
    }
}
