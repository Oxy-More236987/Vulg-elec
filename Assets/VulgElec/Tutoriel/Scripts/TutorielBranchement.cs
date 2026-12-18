using System.Collections;
using System.Collections.Generic;
using GogoGaga.OptimizedRopesAndCables;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using VulgElec.Commun;

namespace VulgElec.Tutoriel
{
    /// <summary>
    /// Tutoriel VR « Brancher le telephone », deroule lineaire en 9 etapes :
    /// accueil, regard sur les manettes, bloc d'alimentation dans la prise, reperer le cable, cable branche au bloc
    /// (saisie a distance + joystick), telephone branche au cable, conclusion, teleportation, fin et transition vers la ville.
    ///
    /// Le tutoriel ne gere ni le grab, ni la locomotion, ni le cablage : ils restent ceux du projet (XRI, RopeEndSnap,
    /// SocketObjectFilter). Il s'appuie sur des reglages faits dans l'Inspector :
    /// - les CalloutGazeController (manettes et cable) appellent RegardDebut / RegardFin (evenements Facing Entered / Exited) ;
    /// - le Teleport Anchor du poste appelle QuandTeleporte (evenement Teleporting) ;
    /// - ce composant est un « Starting Select Filter » des pieces : seule la piece de l'etape en cours se prend a la main
    ///   (les sockets, eux, sont toujours acceptes : ils ont leur propre SocketObjectFilter).
    /// Le retour d'une piece lachee trop tot est fait par son RopeEndSnap ; le tutoriel ne fait qu'expliquer.
    /// </summary>
    public class TutorielBranchement : MonoBehaviour, IXRSelectFilter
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

            public XRBaseInteractable Saisie { get; set; }

            public bool Branchee(float tolerance)
            {
                if (piece == null || port == null || !piece.IsSnapped) return false;
                Transform point = contact != null ? contact : piece.transform;
                return Vector3.Distance(point.position, port.position) <= tolerance;
            }
        }

        enum Etape { Accueil, Commandes, Bloc, ChercherCable, Cable, Telephone, Conclusion, Teleportation, Fin, Termine }

        [Header("Montage (etat reel des branchements)")]
        [Tooltip("Etape 3 : le bloc d'alimentation (chargeur) dans la prise du mur.")]
        [SerializeField] Connexion chargeurDansPrise = new Connexion();
        [Tooltip("Etape 5 : l'embout du cable (orange) dans la sortie du bloc d'alimentation.")]
        [SerializeField] Connexion cableCoteChargeur = new Connexion();
        [Tooltip("Etape 6 : l'embout du cable (vert) dans le port du telephone.")]
        [SerializeField] Connexion cableCoteTelephone = new Connexion();
        [Tooltip("Etape 6 : le telephone, que le joueur amene jusqu'au cable (son RopeEndSnap le renvoie a sa place s'il est lache trop tot).")]
        [SerializeField] XRGrabInteractable telephone;
        [Tooltip("Ecart maximal (m) entre la piece et son port pour compter la connexion.")]
        [SerializeField, Min(0.001f)] float tolerance = 0.05f;
        [Tooltip("Attente apres un relachement (s) avant de le compter comme un echec : laisse le socket confirmer le branchement.")]
        [SerializeField, Min(0.15f)] float delaiConfirmation = 0.3f;

        [Header("Regard (CalloutGazeController existants)")]
        [Tooltip("Tete du joueur (Main Camera du rig).")]
        [SerializeField] Transform tete;
        [Tooltip("Detecteurs de regard des deux manettes (Affordance Callouts Left / Right).")]
        [SerializeField] Object[] regardsManettes = new Object[0];
        [Tooltip("Detecteur de regard pose sur le cable de l'etagere.")]
        [SerializeField] Object regardCable;
        [Tooltip("Duree de regard continue pour valider (s).")]
        [SerializeField, Min(0.1f)] float dureeRegard = 3f;
        [Header("Recherche du câble • secondes depuis le début")]
        [SerializeField, Min(0)] float observation = 5;
        [SerializeField, Min(0)] float pulsation = 9;
        [SerializeField, Min(0)] float fleche = 14;
        [SerializeField, Min(1)] float rappelCable = 21;
        [SerializeField, Min(1)] float limiteRegard = 32;
        [SerializeField, Range(0,3)] float intensiteCable = 1;
        [SerializeField, Min(.1f)] float periodeCable = 1.8f;
        Olivini.LisereSaisissable contour;
        SignauxTutoriel signaux;

        [Header("Clignotements jaunes (index 0 = main gauche, 1 = main droite)")]
        [Tooltip("Boutons du cote, sous le majeur (saisie).")]
        [SerializeField] ClignotementBouton[] gachettesSaisie = new ClignotementBouton[0];
        [Tooltip("Joysticks (deplacement de l'objet tenu a distance).")]
        [SerializeField] ClignotementBouton[] joysticks = new ClignotementBouton[0];
        [Tooltip("Gachettes sous l'index (teleportation).")]
        [SerializeField] ClignotementBouton[] gachettesIndex = new ClignotementBouton[0];
        [Tooltip("Actions du joystick qui deplacent l'objet tenu (XRI Left/Right Interaction/Translate Manipulation), meme ordre.")]
        [SerializeField] InputActionReference[] joysticksManipulation = new InputActionReference[0];

        [Header("Teleportation")]
        [Tooltip("Teleporteur a cote de la table (son evenement Teleporting appelle QuandTeleporte).")]
        [SerializeField] Transform teleporteur;
        [Tooltip("Distance horizontale maximale (m) entre la tete et le teleporteur pour confirmer le deplacement.")]
        [SerializeField, Min(0.05f)] float rayonArrivee = 0.6f;

        [Header("Guidage visuel")]
        [SerializeField] RepereCible repere;
        [Tooltip("Etiquettes des deux manettes.")]
        [SerializeField] AideManette[] aidesManettes = new AideManette[0];
        [Tooltip("Tableau de mission (les trois branchements, coches au fur et a mesure).")]
        [SerializeField] TMP_Text tableauMission;
        [Tooltip("Gachettes (XRI Left/Right Interaction/Activate) : une pression en visant une piece = mauvais bouton pour saisir.")]
        [SerializeField] InputActionReference[] gachettes = new InputActionReference[0];

        [Header("Voix et sous-titres")]
        [SerializeField] Narrateur sousTitres;
        [Tooltip("Textes du tutoriel (modifiables dans Assets/VulgElec/Tutoriel/TEXTES_TUTORIEL.txt). Seule source des textes du tutoriel.")]
        [SerializeField] TutorielTextes textes;
        [Tooltip("Etape 2 : rappel de la consigne, ce nombre de secondes apres la fin de sa derniere lecture.")]
        [SerializeField, Min(0.5f)] float delaiRappelRegard = 6f;
        [Tooltip("Etape 8 : rappel « cherche le teleporteur », au plus tot ce nombre de secondes apres la fin de sa derniere lecture.")]
        [SerializeField, Min(1f)] float delaiRappelTeleporteur = 20f;

        [Header("Fin")]
        [Tooltip("Transition existante (scene cible reglee sur ce composant). Declenchee apres la derniere phrase.")]
        [SerializeField] TransitionScene transition;

        Connexion[] connexions;
        Etape etape = Etape.Accueil;
        XRBaseInteractable pieceAutorisee;   // seule piece que la main peut prendre maintenant
        readonly HashSet<Object> regardes = new HashSet<Object>();
        float finDerniereReplique;
        float derniereAideGachette = -10f;
        bool teleportationDemandee;
        bool joystickAEssayer;
        int mainCable = -1;
        bool termine;
        bool ecouteActive;
        Coroutine rappel;
        bool rappelParle;

        public bool canProcess => isActiveAndEnabled;
        public bool Termine => termine;

        void Awake()
        {
            signaux = GetComponent<SignauxTutoriel>();
            if (cableCoteChargeur.piece) contour = cableCoteChargeur.piece.GetComponent<Olivini.LisereSaisissable>();
            connexions = new[] { chargeurDansPrise, cableCoteChargeur, cableCoteTelephone };
            foreach (Connexion c in connexions)
                if (c.piece != null) c.Saisie = c.piece.GetComponent<XRBaseInteractable>();
        }

        void OnEnable()
        {
            foreach (XRBaseInteractable s in Saisies())
            {
                s.selectEntered.AddListener(QuandPrise);
                s.selectExited.AddListener(QuandLachee);
            }
            ecouteActive = true;
        }

        void OnDisable()
        {
            if (ecouteActive)
                foreach (XRBaseInteractable s in Saisies())
                {
                    s.selectEntered.RemoveListener(QuandPrise);
                    s.selectExited.RemoveListener(QuandLachee);
                }
            ecouteActive = false;
            StopAllCoroutines();
            ToutEteindre();
            if (contour) contour.Guidage = 0;
        }

        IEnumerable<XRBaseInteractable> Saisies()
        {
            foreach (Connexion c in connexions)
                if (c.Saisie != null) yield return c.Saisie;
            if (telephone != null) yield return telephone;
        }

        void Start()
        {
            MettreAJourTableau();
            StartCoroutine(Deroule());
        }

        void Update()
        {
            if (termine) return;
            DetecterMauvaisBouton();
            // Etape 5 : le clignotement du joystick s'arrete au premier mouvement utile de la main qui tient le cable.
            if (joystickAEssayer && mainCable >= 0 && mainCable < joysticksManipulation.Length)
            {
                InputAction a = joysticksManipulation[mainCable] != null ? joysticksManipulation[mainCable].action : null;
                if (a != null && a.ReadValue<Vector2>().magnitude > InputSystem.settings.defaultDeadzoneMin)
                {
                    joystickAEssayer = false;
                    Clignoter(joysticks, false);
                }
            }
        }

        // ================================================================== deroule

        IEnumerator Deroule()
        {
            // 1 · Accueil (le joueur apparait devant la table : rien a faire)
            etape = Etape.Accueil;
            yield return Dire(Txt(t => t.accueil));

            // 2 · Decouvrir les commandes : 3 s de regard continu sur une manette
            etape = Etape.Commandes;
            Clignoter(gachettesSaisie, true);
            StartCoroutine(Dire(Txt(t => t.regarderManettes))); // le regard compte des le debut de la consigne
            yield return AttendreRegard(regardsManettes, Txt(t => t.regarderManettes), delaiRappelRegard);
            Clignoter(gachettesSaisie, false);

            // 3 · Brancher le bloc d'alimentation
            etape = Etape.Bloc;
            Autoriser(chargeurDansPrise.Saisie);
            Clignoter(gachettesSaisie, true);
            MontrerAides(AideManette.Mode.Saisie);
            yield return Dire(Txt(t => t.brancherBloc));
            yield return AttendreBranchement(chargeurDansPrise);
            Clignoter(gachettesSaisie, false);
            Autoriser(null);
            Guider(null, AideManette.Mode.Aucune);
            MettreAJourTableau();
            yield return Dire(Txt(t => t.reussiteBloc));

            // 4 · Reperer le cable sur l'etagere (pas de clignotement pendant la recherche)
            etape = Etape.ChercherCable;
            StartCoroutine(Dire(Txt(t => t.chercherCable)));
            yield return AttendreRegard(new[] { regardCable }, Txt(t => t.chercherCable), rappelCable);
            if (contour) contour.Guidage = 0;
            Guider(null, AideManette.Mode.Aucune);

            // 5 · Saisir le cable a distance et le brancher au bloc
            etape = Etape.Cable;
            Autoriser(cableCoteChargeur.Saisie);
            Clignoter(gachettesSaisie, true);
            MontrerAides(AideManette.Mode.Saisie);
            yield return Dire(Txt(t => t.cableTrouve));
            yield return AttendreBranchement(cableCoteChargeur);
            joystickAEssayer = false;
            Clignoter(joysticks, false);
            Clignoter(gachettesSaisie, false);
            Autoriser(null);
            Guider(null, AideManette.Mode.Aucune);
            MettreAJourTableau();
            yield return Dire(Txt(t => t.reussiteCable));

            // 6 · Brancher le telephone au cable
            etape = Etape.Telephone;
            Autoriser(telephone);
            Guider(telephone != null ? telephone.transform : null, AideManette.Mode.Aucune);
            yield return Dire(Txt(t => t.brancherTelephone));
            yield return AttendreBranchement(cableCoteTelephone);
            Autoriser(null);
            Guider(null, AideManette.Mode.Aucune);
            MettreAJourTableau();

            // 7 · Conclusion : le courant ne revient pas ici
            etape = Etape.Conclusion;
            yield return Dire(Txt(t => t.conclusionBranche));
            yield return Dire(Txt(t => t.conclusionCourant));

            // 8 · Teleportation
            teleportationDemandee = false;
            etape = Etape.Teleportation;
            yield return Dire(Txt(t => t.teleportation));
            if (signaux) signaux.Destination(true);
            Clignoter(gachettesIndex, true);
            MontrerAides(AideManette.Mode.Deplacement);
            yield return Dire(Txt(t => t.chercherTeleporteur));
            while (true)
            {
                if (teleportationDemandee)
                {
                    yield return ConfirmerTeleportation();
                    if (teleportationDemandee) break;
                }
                if (rappel == null && !Parle && Time.time - finDerniereReplique >= delaiRappelTeleporteur)
                    rappel = StartCoroutine(Rappeler(Txt(t => t.chercherTeleporteur)));
                yield return null;
            }
            AnnulerRappel();
            Clignoter(gachettesIndex, false);
            MontrerAides(AideManette.Mode.Aucune);

            // 9 · Fin : la transition attend la fin de la derniere phrase
            if (signaux) signaux.Destination(false);
            etape = Etape.Fin;
            yield return Dire(Txt(t => t.reussiteTeleportation));
            yield return Dire(Txt(t => t.fin));
            Terminer();
        }

        void Terminer()
        {
            if (termine) return;
            termine = true;
            etape = Etape.Termine;
            Autoriser(null);
            ToutEteindre();
            if (contour) contour.Guidage = 0;
            if (transition != null) transition.Declencher(); // TransitionScene ne charge qu'une fois
            else Debug.LogWarning("[Tutoriel] Aucune transition assignee : la scene suivante ne sera pas chargee.", this);
        }

        /// <summary>Regard continu sur une des cibles pendant dureeRegard ; rappel optionnel apres la fin de la consigne.</summary>
        IEnumerator AttendreRegard(Object[] cibles, Replique consigne, float delaiRappel)
        {
            float debut = -1f, entree = Time.time;
            bool cable = etape == Etape.ChercherCable, indique = false;
            while (true)
            {
                float age = Time.time - entree;
                if (age >= limiteRegard) { AnnulerRappel(); yield break; }
                if (cable)
                {
                    if (contour && age >= observation)
                        contour.Guidage = intensiteCable * (age < pulsation ? .55f : .75f - .25f * Mathf.Cos((age-pulsation)*2*Mathf.PI/periodeCable));
                    if (!indique && age >= fleche)
                    {
                        indique = true;
                        if (cableCoteChargeur.piece) Guider(cableCoteChargeur.piece.transform, AideManette.Mode.Aucune);
                    }
                }
                bool regarde = false;
                foreach (Object c in cibles) if (c != null && regardes.Contains(c)) regarde = true;
                if (!regarde) debut = -1f;
                else if (debut < 0f) debut = Time.time;
                else if (Time.time - debut >= dureeRegard) { AnnulerRappel(); yield break; }

                if (!regarde && consigne != null && rappel == null && !Parle && Time.time - finDerniereReplique >= delaiRappel)
                    rappel = StartCoroutine(Rappeler(consigne)); // le regard continue d'etre compte pendant le rappel
                yield return null;
            }
        }

        /// <summary>Rappel de consigne : coupe net si l'etape est reussie pendant sa lecture.</summary>
        IEnumerator Rappeler(Replique r)
        {
            yield return Dire(r, true, true);
            rappel = null;
        }

        void AnnulerRappel()
        {
            if (rappel != null) StopCoroutine(rappel); // s'il attendait son tour, il ne sera pas dit
            rappel = null;
            if (rappelParle && sousTitres != null) sousTitres.Passer(); // s'il etait en train d'etre dit, Alex s'arrete net
            rappelParle = false;
        }

        IEnumerator AttendreBranchement(Connexion c)
        {
            while (!c.Branchee(tolerance)) yield return null;
            AjusterSaisie(1);
            if (c == cableCoteTelephone && signaux) signaux.SansCourant();
        }

        /// <summary>Teleportation demandee : on attend que le rig soit vraiment arrive au teleporteur.</summary>
        IEnumerator ConfirmerTeleportation()
        {
            float limite = Time.time + 1.5f;
            while (Time.time < limite && !ArriveAuTeleporteur()) yield return null;
            if (!ArriveAuTeleporteur()) teleportationDemandee = false;
        }

        bool ArriveAuTeleporteur()
        {
            if (teleporteur == null || tete == null) return false;
            Vector3 d = tete.position - teleporteur.position;
            d.y = 0f;
            return d.magnitude <= rayonArrivee;
        }

        // ================================================================== evenements (reglees dans l'Inspector)

        /// <summary>Facing Entered d'un CalloutGazeController (argument : le detecteur lui-meme).</summary>
        public void RegardDebut(Object source) { if (source != null) regardes.Add(source); }

        /// <summary>Facing Exited d'un CalloutGazeController (argument : le detecteur lui-meme). Remet le compteur a zero.</summary>
        public void RegardFin(Object source) { if (source != null) regardes.Remove(source); }

        /// <summary>Teleporting du teleporteur de la table : la confirmation se fait sur la position reelle du joueur.</summary>
        public void QuandTeleporte()
        {
            if (etape == Etape.Teleportation) teleportationDemandee = true;
        }

        // ================================================================== pieces

        /// <summary>Filtre de selection : la main ne prend que la piece de l'etape en cours ; les prises suivent les étapes.</summary>
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (interactor is XRSocketInteractor)
            {
                Connexion attendue = etape == Etape.Bloc ? chargeurDansPrise :
                    etape == Etape.Cable ? cableCoteChargeur :
                    etape == Etape.Telephone ? cableCoteTelephone : null;
                return attendue != null && ReferenceEquals(attendue.Saisie, interactable) &&
                       attendue.port && attendue.port.IsChildOf(interactor.transform);
            }
            return pieceAutorisee != null && ReferenceEquals(interactable, pieceAutorisee);
        }

        void Autoriser(XRBaseInteractable piece)
        {
            pieceAutorisee = piece;
            foreach (var s in Saisies())
                if (s.TryGetComponent<Olivini.LisereSaisissable>(out var l)) l.Bloque = s != piece;
        }

        void AjusterSaisie(int delta)
        {
            foreach (var b in gachettesSaisie) if (b) b.Ajuster(delta);
        }

        void QuandPrise(SelectEnterEventArgs args)
        {
            if (termine || args.interactorObject is XRSocketInteractor) return;
            var piece = args.interactableObject as XRBaseInteractable;
            if (piece == null || piece != pieceAutorisee) return;
            if (etape == Etape.Bloc) Guider(chargeurDansPrise.port, AideManette.Mode.Lacher);
            else if (etape == Etape.Cable) StartCoroutine(PriseDuCable(args.interactorObject));
            else if (etape == Etape.Telephone) Guider(cableCoteTelephone.piece != null ? cableCoteTelephone.piece.transform : null, AideManette.Mode.Lacher);
        }

        /// <summary>Etape 5 : seule une vraie saisie a distance (region Far) fait clignoter le joystick de la main qui tient le cable.</summary>
        IEnumerator PriseDuCable(IXRSelectInteractor main)
        {
            yield return null; // la region de selection est a jour l'image suivante
            if (etape != Etape.Cable || cableCoteChargeur.Saisie == null || !cableCoteChargeur.Saisie.interactorsSelecting.Contains(main)) yield break;
            Clignoter(gachettesSaisie, false);
            Guider(cableCoteChargeur.port, AideManette.Mode.Aucune);
            bool distance = main is NearFarInteractor nf && nf.selectionRegion.Value == NearFarInteractor.Region.Far;
            if (!distance) yield break;
            mainCable = main.handedness == InteractorHandedness.Left ? 0 : 1;
            joystickAEssayer = true;
            if (mainCable < joysticks.Length && joysticks[mainCable] != null) joysticks[mainCable].Clignoter(true);
            yield return Dire(Txt(t => t.deplacerCable), true);
        }

        void QuandLachee(SelectExitEventArgs args)
        {
            if (termine || args.interactorObject is XRSocketInteractor) return;
            var piece = args.interactableObject as XRBaseInteractable;
            if (piece == null || piece != pieceAutorisee) return;
            StartCoroutine(VerifierLache(piece));
        }

        /// <summary>Le socket a la priorite : on attend sa confirmation avant de compter un echec (le RopeEndSnap a deja renvoye la piece).</summary>
        IEnumerator VerifierLache(XRBaseInteractable piece)
        {
            Etape e = etape;
            yield return new WaitForSeconds(delaiConfirmation);
            if (termine || etape != e || piece.isSelected) yield break;
            if (piece.TryGetComponent<RopeEndSnap>(out var snap))
            {
                if (snap.Verrouillage || snap.IsSnapped) yield break;
                snap.Refuser();
            }
            AjusterSaisie(-1);
            switch (e)
            {
                case Etape.Bloc:
                    if (chargeurDansPrise.Branchee(tolerance)) yield break;
                    Guider(null, AideManette.Mode.Saisie);
                    yield return Dire(Txt(t => t.echecBloc), true);
                    break;
                case Etape.Cable:
                    if (cableCoteChargeur.Branchee(tolerance)) yield break;
                    // Retour a l'attente de la saisie a distance, sans redemander de regarder le cable.
                    joystickAEssayer = false;
                    Clignoter(joysticks, false);
                    Clignoter(gachettesSaisie, true);
                    Guider(null, AideManette.Mode.Saisie);
                    yield return Dire(Txt(t => t.echecCable), true);
                    break;
                case Etape.Telephone:
                    if (cableCoteTelephone.Branchee(tolerance)) yield break;
                    Guider(telephone != null ? telephone.transform : null, AideManette.Mode.Aucune); // pas de relance audio
                    break;
            }
        }

        /// <summary>Erreur frequente du debutant : viser la piece et appuyer sur la gachette au lieu du bouton du cote.</summary>
        void DetecterMauvaisBouton()
        {
            if (pieceAutorisee == null || sousTitres == null || Time.time - derniereAideGachette < 4f) return;
            if (pieceAutorisee.isSelected || !pieceAutorisee.isHovered) return;
            foreach (InputActionReference g in gachettes)
            {
                if (g == null || g.action == null || !g.action.WasPressedThisFrame()) continue;
                derniereAideGachette = Time.time;
                AjusterSaisie(-1);
                if (pieceAutorisee.TryGetComponent<RopeEndSnap>(out var snap)) snap.Refuser();
                sousTitres.Aider(Txt(t => t.aideGachette));
                return;
            }
        }

        // ================================================================== affichage

        bool Parle => sousTitres != null && sousTitres.EnParole;

        Replique Txt(System.Func<TutorielTextes, Replique> champ) => textes != null ? champ(textes) : null;

        /// <summary>Une seule replique a la fois : on attend la fin de la precedente (jamais de voix superposees).</summary>
        /// <param name="seulementCetteEtape">Ne pas la dire si l'etape a change pendant l'attente (retour devenu perime).</param>
        /// <param name="estRappel">Replique de rappel : AnnulerRappel peut la couper.</param>
        IEnumerator Dire(Replique r, bool seulementCetteEtape = false, bool estRappel = false)
        {
            if (sousTitres == null || r == null || r.EstVide) yield break;
            Etape e = etape;
            while (sousTitres.EnParole) yield return null;
            if (seulementCetteEtape && etape != e) yield break;
            // La replique tourne sur Narrateur : arreter une coroutine du tutoriel ne la laisse jamais a moitie dite.
            if (estRappel) rappelParle = true;
            yield return sousTitres.StartCoroutine(sousTitres.Dire(r));
            if (estRappel) rappelParle = false;
            finDerniereReplique = Time.time;
        }

        void Clignoter(ClignotementBouton[] boutons, bool oui)
        {
            foreach (ClignotementBouton b in boutons)
                if (b != null) b.Clignoter(oui);
        }

        void ToutEteindre()
        {
            joystickAEssayer = false;
            Clignoter(gachettesSaisie, false);
            Clignoter(joysticks, false);
            Clignoter(gachettesIndex, false);
            Guider(null, AideManette.Mode.Aucune);
        }

        void MontrerAides(AideManette.Mode mode)
        {
            foreach (AideManette a in aidesManettes)
                if (a != null) a.Afficher(mode);
        }

        /// <summary>Fleche sur l'objet utile (null = cachee) et etiquette des manettes.</summary>
        void Guider(Transform cible, AideManette.Mode mode)
        {
            if (repere != null) repere.Montrer(cible, 0.12f);
            MontrerAides(mode);
        }

        void MettreAJourTableau()
        {
            if (tableauMission == null) return;
            var b = new System.Text.StringBuilder("<b>").Append(textes != null ? textes.titreMission : "").Append("</b>\n");
            bool prochaineMarquee = false;
            for (int i = 0; i < connexions.Length; i++)
            {
                string ligne = $"{i + 1}. {(textes != null ? textes.Etape(i) : "")}";
                if (connexions[i].Branchee(tolerance)) b.Append("\n<color=#5BD16E><s>").Append(ligne).Append("</s>  OK</color>");
                else if (!prochaineMarquee) { prochaineMarquee = true; b.Append("\n<color=#FFD54A><b>").Append(ligne).Append("</b></color>"); }
                else b.Append("\n<color=#C8C8C8>").Append(ligne).Append("</color>");
            }
            tableauMission.text = b.ToString();
        }
    }
}
