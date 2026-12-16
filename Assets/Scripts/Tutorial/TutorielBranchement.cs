using System.Collections;
using GogoGaga.OptimizedRopesAndCables;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using VulgElec.Phase1;

namespace VulgElec.Tutoriel
{
    /// <summary>
    /// Tutoriel VR « brancher le telephone ». Une seule action demandee a la fois, deduite de l'etat reel du montage
    /// (l'eleve peut brancher dans l'ordre qu'il veut) ; pour chaque etape : consigne (sous-titre, voix si elle existe),
    /// fleche sur l'objet utile, nom du bouton sur la manette, puis retour immediat (reussite ou erreur expliquee).
    /// Les aides de manette s'effacent une fois le geste reussi et reviennent apres une erreur ou un rappel.
    /// Ne gere ni le grab, ni la locomotion, ni le cablage : ils restent ceux du projet (XRI, RopeEndSnap, SocketObjectFilter).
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
            [Tooltip("Ligne du tableau de mission.")]
            public string libelle;

            public XRBaseInteractable Saisie { get; set; }

            public bool Branchee(float tolerance)
            {
                if (piece == null || port == null || !piece.IsSnapped) return false;
                Transform point = contact != null ? contact : piece.transform;
                return Vector3.Distance(point.position, port.position) <= tolerance;
            }

            /// <summary>Tenue par une main (pas par un socket).</summary>
            public bool EnMain
            {
                get
                {
                    if (Saisie == null || !Saisie.isSelected) return false;
                    foreach (var interacteur in Saisie.interactorsSelecting)
                        if (!(interacteur is XRSocketInteractor)) return true;
                    return false;
                }
            }

            /// <summary>Visee par un rayon ou une main (pas par un socket) sans etre tenue.</summary>
            public bool Survolee
            {
                get
                {
                    if (Saisie == null || !Saisie.isHovered || Saisie.isSelected) return false;
                    foreach (var interacteur in Saisie.interactorsHovering)
                        if (!(interacteur is XRSocketInteractor)) return true;
                    return false;
                }
            }
        }

        enum Etape { Approche, Objectif, Saisie, Prendre, Poser }

        [Header("Montage (etat reel lu a chaque image)")]
        [SerializeField] Connexion cableCoteTelephone = new Connexion { libelle = "Embout vert dans le téléphone" };
        [SerializeField] Connexion cableCoteChargeur = new Connexion { libelle = "Embout orange dans le chargeur" };
        [SerializeField] Connexion chargeurDansPrise = new Connexion { libelle = "Chargeur dans la prise du mur" };
        [Tooltip("Ecart maximal (m) entre la piece et son port pour compter la connexion.")]
        [SerializeField, Min(0.001f)] float tolerance = 0.05f;

        [Header("Progression des consignes")]
        [Tooltip("Tete du joueur (Main Camera du rig).")]
        [SerializeField] Transform tete;
        [Tooltip("Zone d'approche devant le poste (collider en trigger).")]
        [SerializeField] Collider zoneApproche;

        [Header("Guidage visuel")]
        [SerializeField] RepereCible repere;
        [Tooltip("Etiquettes des deux manettes.")]
        [SerializeField] AideManette[] aidesManettes = new AideManette[0];
        [Tooltip("Tableau de mission (liste des trois branchements, cochee au fur et a mesure).")]
        [SerializeField] TMP_Text tableauMission;
        [Tooltip("Gachettes des manettes (XRI Left/Right Interaction/Activate) : une pression sur une piece visee = mauvais bouton.")]
        [SerializeField] InputActionReference[] gachettes = new InputActionReference[0];

        [Header("Sous-titres")]
        [SerializeField] AlexSpeaker sousTitres;
        [SerializeField] Replique consigneApproche = new Replique("Approche-toi de la table.");
        [SerializeField] Replique consigneBranchement = new Replique("Relie le téléphone au chargeur, puis branche le chargeur à la prise.");
        [SerializeField] Replique consigneSaisie = new Replique("Vise le câble et saisis-le à distance.");
        [SerializeField] Replique consignePrendreVert = new Replique("Attrape l'embout vert du câble.");
        [SerializeField] Replique consignePoserVert = new Replique("Amène l'embout vert sur le port vert du téléphone, puis relâche le bouton.");
        [SerializeField] Replique consignePrendreOrange = new Replique("Attrape maintenant l'embout orange du câble.");
        [SerializeField] Replique consignePoserOrange = new Replique("Amène l'embout orange sur le port orange du chargeur, puis relâche le bouton.");
        [SerializeField] Replique consignePrendreChargeur = new Replique("Attrape le chargeur blanc posé sur la table.");
        [SerializeField] Replique consignePoserChargeur = new Replique("Enfonce le chargeur dans la prise du mur, puis relâche le bouton.");
        [SerializeField] Replique conclusionBranche = new Replique("Tout est bien branché… mais il n'y a pas de courant.");
        [SerializeField] Replique conclusionCourant = new Replique("Il faut rétablir le courant dans la ville et la maison.", 8f);
        [Tooltip("Rappel de la consigne en cours si rien ne change (s). 0 = pas de rappel.")]
        [SerializeField, Min(0f)] float delaiRappel = 15f;

        [Header("Retours immediats (zone d'aide, sans couper la consigne)")]
        [SerializeField] Replique aideReussite = new Replique("Bien branché !");
        [SerializeField] Replique aideGachette = new Replique("Ça, c'est la gâchette. Pour attraper, serre le bouton sur le CÔTÉ de la manette, sous ton majeur.");
        [SerializeField] Replique aideLache = new Replique("Tu as lâché trop tôt : la pièce est revenue à sa place. Garde le bouton serré jusqu'au port.");

        [Header("Fin")]
        [Tooltip("Temps (s) pendant lequel le montage doit rester complet avant la conclusion : le joueur voit que le telephone ne charge pas.")]
        [SerializeField, Min(0f)] float delaiAvantConclusion = 1.5f;
        [Tooltip("Temps minimal de lecture du dernier sous-titre (s) avant de lancer la transition.")]
        [SerializeField, Min(0f)] float delaiFinal = 2.5f;
        [Tooltip("Le fondu demarre ce nombre de secondes avant la fin du dernier sous-titre (il reste lisible pendant le debut du fondu).")]
        [SerializeField, Min(0f)] float avanceFondu = 0.8f;
        [Tooltip("Transition existante (scene cible reglee sur ce composant).")]
        [SerializeField] Phase1Transition transition;

        Connexion[] connexions;
        bool[] etaitBranchee;

        Etape etape = Etape.Approche;
        Connexion pieceEtape;
        bool etapeAffichee;
        bool approcheFaite;
        bool objectifDit;
        bool pieceManipulee;
        bool gesteMaitrise;       // une connexion reussie : les aides de manette s'effacent (estompage de l'etayage)
        bool aideRenforcee;       // erreur ou rappel pendant l'etape : les aides de manette reviennent
        float derniereConsigne;
        float derniereAideGachette = -10f;
        float debutMontageComplet = -1f;
        bool conclusionLancee;

        public bool MontageComplet =>
            cableCoteTelephone.Branchee(tolerance) &&
            cableCoteChargeur.Branchee(tolerance) &&
            chargeurDansPrise.Branchee(tolerance);

        void Awake()
        {
            connexions = new[] { cableCoteTelephone, cableCoteChargeur, chargeurDansPrise };
            etaitBranchee = new bool[connexions.Length];
            foreach (Connexion c in connexions)
                if (c.piece != null) c.Saisie = c.piece.GetComponent<XRBaseInteractable>();
        }

        void OnEnable()
        {
            foreach (Connexion c in connexions)
                if (c.Saisie != null) c.Saisie.selectExited.AddListener(QuandLachee);
        }

        void OnDisable()
        {
            foreach (Connexion c in connexions)
                if (c.Saisie != null) c.Saisie.selectExited.RemoveListener(QuandLachee);
        }

        void Start() => MettreAJourTableau();

        void Update()
        {
            if (conclusionLancee) return;

            // --- Retour immediat sur chaque nouvelle connexion.
            for (int i = 0; i < connexions.Length; i++)
            {
                bool branchee = connexions[i].Branchee(tolerance);
                if (branchee == etaitBranchee[i]) continue;
                etaitBranchee[i] = branchee;
                if (branchee)
                {
                    gesteMaitrise = true;
                    if (sousTitres != null && !MontageComplet) sousTitres.Aider(aideReussite);
                }
                MettreAJourTableau();
            }

            // --- Fin : uniquement l'etat reel des trois connexions, au meme instant.
            if (MontageComplet)
            {
                MontrerGuidage(null, AideManette.Mode.Aucune);
                if (debutMontageComplet < 0f) debutMontageComplet = Time.time;
                if (Time.time - debutMontageComplet >= delaiAvantConclusion)
                {
                    conclusionLancee = true;
                    StartCoroutine(Conclure());
                }
                return;
            }
            debutMontageComplet = -1f;

            DetecterMauvaisBouton();

            // --- Etape voulue : on ne redemande pas une action deja faite.
            if (!approcheFaite && tete != null && zoneApproche != null)
                approcheFaite = zoneApproche.bounds.Contains(tete.position);
            if (!pieceManipulee)
                pieceManipulee = PieceEnMain() != null || UneConnexionFaite();
            if (pieceManipulee) objectifDit = true; // l'eleve agit deja : pas besoin d'annoncer le but

            Connexion piece;
            Etape voulue = EtapeVoulue(out piece);
            if (voulue != etape || piece != pieceEtape)
            {
                etape = voulue;
                pieceEtape = piece;
                etapeAffichee = false;
                aideRenforcee = false;
                if (sousTitres != null) sousTitres.Passer(); // la consigne perimee s'efface
            }

            AppliquerGuidage();

            if (sousTitres == null || sousTitres.EnParole) return;
            bool rappel = delaiRappel > 0f && Time.time - derniereConsigne >= delaiRappel;
            if (!etapeAffichee || rappel)
            {
                if (etapeAffichee) aideRenforcee = true; // l'eleve bloque : on remontre les boutons
                etapeAffichee = true;
                derniereConsigne = Time.time;
                StartCoroutine(DireConsigne(etape, Consigne(etape, pieceEtape)));
            }
        }

        Etape EtapeVoulue(out Connexion piece)
        {
            piece = PieceEnMain();
            if (piece != null) return Etape.Poser;
            if (!approcheFaite && !pieceManipulee) return Etape.Approche;
            if (!objectifDit) return Etape.Objectif;
            if (!pieceManipulee) { piece = cableCoteTelephone; return Etape.Saisie; }
            foreach (Connexion c in connexions)
                if (!c.Branchee(tolerance)) { piece = c; break; }
            return Etape.Prendre;
        }

        IEnumerator DireConsigne(Etape e, Replique r)
        {
            yield return sousTitres.Dire(r);
            if (e == Etape.Objectif) objectifDit = true; // le but est annonce une seule fois, avant la premiere action
        }

        Replique Consigne(Etape e, Connexion piece)
        {
            switch (e)
            {
                case Etape.Approche: return consigneApproche;
                case Etape.Objectif: return consigneBranchement;
                case Etape.Saisie: return consigneSaisie;
            }
            bool poser = e == Etape.Poser;
            if (piece == cableCoteTelephone) return poser ? consignePoserVert : consignePrendreVert;
            if (piece == cableCoteChargeur) return poser ? consignePoserOrange : consignePrendreOrange;
            return poser ? consignePoserChargeur : consignePrendreChargeur;
        }

        /// <summary>Fleche sur l'objet utile ; nom du bouton sur les manettes tant que le geste n'est pas acquis.</summary>
        void AppliquerGuidage()
        {
            bool aideBoutons = !gesteMaitrise || aideRenforcee;
            switch (etape)
            {
                case Etape.Approche:
                    MontrerGuidage(zoneApproche != null ? zoneApproche.transform : null, AideManette.Mode.Deplacement, -0.6f);
                    break;
                case Etape.Objectif:
                    MontrerGuidage(null, AideManette.Mode.Aucune);
                    break;
                case Etape.Saisie:
                case Etape.Prendre:
                    MontrerGuidage(pieceEtape != null && pieceEtape.piece != null ? pieceEtape.piece.transform : null,
                                   aideBoutons ? AideManette.Mode.Saisie : AideManette.Mode.Aucune);
                    break;
                case Etape.Poser:
                    MontrerGuidage(pieceEtape?.port, aideBoutons ? AideManette.Mode.Lacher : AideManette.Mode.Aucune);
                    break;
            }
        }

        void MontrerGuidage(Transform cible, AideManette.Mode mode, float hauteur = 0.12f)
        {
            if (repere != null) repere.Montrer(cible, hauteur);
            foreach (AideManette a in aidesManettes)
                if (a != null) a.Afficher(mode);
        }

        /// <summary>Erreur la plus frequente du debutant : viser la piece et appuyer sur la gachette au lieu du bouton du cote.</summary>
        void DetecterMauvaisBouton()
        {
            if (sousTitres == null || Time.time - derniereAideGachette < 4f) return;
            bool gachette = false;
            foreach (InputActionReference g in gachettes)
                if (g != null && g.action != null && g.action.WasPressedThisFrame()) gachette = true;
            if (!gachette || PieceEnMain() != null) return;
            foreach (Connexion c in connexions)
            {
                if (!c.Survolee) continue;
                derniereAideGachette = Time.time;
                aideRenforcee = true;
                sousTitres.Aider(aideGachette);
                return;
            }
        }

        void QuandLachee(SelectExitEventArgs args)
        {
            if (conclusionLancee || args.interactorObject is XRSocketInteractor) return;
            foreach (Connexion c in connexions)
                if (c.Saisie != null && ReferenceEquals(c.Saisie, args.interactableObject))
                    StartCoroutine(VerifierLache(c));
        }

        /// <summary>RopeEndSnap renvoie la piece a sa place si aucun socket ne l'a prise : on explique pourquoi elle a « disparu ».</summary>
        IEnumerator VerifierLache(Connexion c)
        {
            yield return new WaitForSeconds(0.3f); // plus long que le delai de grace de RopeEndSnap
            if (conclusionLancee || c.piece == null || c.piece.IsSnapped || c.EnMain) yield break;
            aideRenforcee = true;
            if (sousTitres != null) sousTitres.Aider(aideLache);
        }

        void MettreAJourTableau()
        {
            if (tableauMission == null) return;
            var b = new System.Text.StringBuilder("<b>Mission : recharger le téléphone</b>\n");
            bool prochaineMarquee = false;
            for (int i = 0; i < connexions.Length; i++)
            {
                string ligne = $"{i + 1}. {connexions[i].libelle}";
                if (connexions[i].Branchee(tolerance)) b.Append("\n<color=#5BD16E><s>").Append(ligne).Append("</s>  OK</color>");
                else if (!prochaineMarquee) { prochaineMarquee = true; b.Append("\n<color=#FFD54A><b>").Append(ligne).Append("</b></color>"); }
                else b.Append("\n<color=#C8C8C8>").Append(ligne).Append("</color>");
            }
            tableauMission.text = b.ToString();
        }

        Connexion PieceEnMain()
        {
            foreach (Connexion c in connexions)
                if (c.EnMain) return c;
            return null;
        }

        bool UneConnexionFaite()
        {
            foreach (Connexion c in connexions)
                if (c.Branchee(tolerance)) return true;
            return false;
        }

        IEnumerator Conclure()
        {
            float attente = delaiFinal;
            if (sousTitres != null)
            {
                sousTitres.Passer();
                sousTitres.EffacerAide();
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
