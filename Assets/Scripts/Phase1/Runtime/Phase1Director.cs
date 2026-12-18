using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VulgElec.Tutoriel;

namespace VulgElec.Phase1
{
    public enum Phase1Etat
    {
        Inactif,
        Accueil,
        AttentePose,
        Consigne,
        AttenteLancement,
        Simulation,
        Bilan,
        Relance,
        Conclusion,
        Epilogue,
        Terminee,
    }

    /// <summary>
    /// Progression de la phase 1 « Mix energetique » : quatre essais, une source ajoutee a chaque essai.
    /// Le calcul est fait par EnergySimulation (sans dependance a la scene) ; l'affichage par les composants references.
    /// L'etat de progression est ici et dans Phase1Progress, nulle part ailleurs.
    /// </summary>
    public class Phase1Director : MonoBehaviour
    {
        [Header("Reglages (assets editables)")]
        [SerializeField] Phase1BalanceSettings reglages;
        [SerializeField] Phase1Dialogue dialogue;

        [Header("Interactions VR")]
        [SerializeField] List<SourceToken> sources = new List<SourceToken>();
        [SerializeField] List<SourceSocket> socles = new List<SourceSocket>();
        [SerializeField] LaunchButton boutonLancement;
        [Tooltip("Distance maximale (m) entre le centre de la source et le point de fixation du socle.")]
        [SerializeField, Min(0.01f)] float seuilFixation = 0.10f;
        [Tooltip("Halos de mise en valeur des sources (meme ordre que la liste des sources, optionnels).")]
        [SerializeField] List<Transform> halosSources = new List<Transform>();
        [SerializeField] Transform haloBouton;

        [Header("Presentation")]
        [SerializeField] CityLights ville;
        [Tooltip("Point de la ville ou arrivent les liens visuels des sources posees.")]
        [SerializeField] Transform ancrageVille;
        [SerializeField] Phase1Hud hud;
        [SerializeField] Phase1World monde;
        [Tooltip("Nuit et coupure de courant sur toute la scene.")]
        [SerializeField] Phase1Ambiance ambiance;
        [Tooltip("Panneau d'informations des sources (survol au pointeur, ou source tenue et regardee).")]
        [SerializeField] SourceInfoPanel infosSources;
        [SerializeField] AlexSpeaker alex;
        [SerializeField] SourceCardPanel cartes;
        [SerializeField] AdaptiveGuide guide;

        [Header("Usine a charbon (posee par le joueur apres les quatre essais, hors simulation)")]
        [Tooltip("SourceToken de l'usine a charbon : saisissable seulement pendant l'etape de fin de phase.")]
        [SerializeField] SourceToken usineCharbon;
        [Tooltip("Socle reserve a l'usine a charbon (absent de la liste des socles des essais).")]
        [SerializeField] SourceSocket socleCharbon;

        [Header("Epilogue (objets non saisissables, actives pendant l'epilogue)")]
        [SerializeField] GameObject epilogueRacine;
        [SerializeField] GameObject epilogueInterconnexion;
        [SerializeField] GameObject epilogueToitsSolaires;
        [SerializeField] GameObject epilogueCentraleGaz;

        [Header("Enchainement")]
        [Tooltip("Tutoriel de branchement a terminer avant de lancer la phase 1.")]
        [SerializeField] TutorielBranchement tutoriel;
        [Header("Fin de phase")]
        [SerializeField] Phase1Transition transition;

        [Header("Rythme")]
        [SerializeField] bool demarrerAuLancement = true;
        [Tooltip("Pause entre la coupure visible et l'explication d'Alex (secondes).")]
        [SerializeField, Min(0f)] float pauseAvantExplication = 1.5f;
        [Tooltip("Delai apres un relachement hors socle avant le retour de la source a sa place.")]
        [SerializeField, Min(0f)] float delaiRetour = 0.2f;
        [Tooltip("Duree (secondes) du retour dans le temps jusqu'a J1 midi avant chaque nouvel essai.")]
        [SerializeField, Min(0f)] float dureeRetourTemps = 2.5f;
        [Tooltip("Attente maximale de la fin de l'onde de coupure dans la ville (secondes).")]
        [SerializeField, Min(0f)] float dureeMaxOnde = 4f;

        readonly Phase1Progress progres = new Phase1Progress();
        EnergySimulation simulation;
        float accumulateurPas;

        public Phase1Etat Etat { get; private set; } = Phase1Etat.Inactif;
        public Phase1Progress Progres => progres;
        public EnergySimulation Simulation => simulation;
        public Phase1BalanceSettings Reglages => reglages;
        public IReadOnlyList<SourceToken> Sources => sources;
        public IReadOnlyList<SourceSocket> Socles => socles;
        public LaunchButton BoutonLancement => boutonLancement;
        public CityLights Ville => ville;
        public Phase1World Monde => monde;
        public Phase1Ambiance Ambiance => ambiance;
        public SourceInfoPanel InfosSources => infosSources;
        public Phase1Transition Transition => transition;
        public SourceToken UsineCharbon => usineCharbon;
        public SourceSocket SocleCharbon => socleCharbon;
        /// <summary>L'etape de fin de phase attend que le joueur pose l'usine a charbon.</summary>
        public bool AttenteUsineCharbon { get; private set; }
        /// <summary>Nombre de flashs de surplus declenches pendant l'essai courant (verifications).</summary>
        public int FlashsSurplusEssai { get; private set; }

        // ------------------------------------------------------------------ cycle de vie

        void Awake()
        {
            if (reglages == null || dialogue == null)
            {
                Debug.LogError("[Phase 1] Reglages ou repliques non assignes sur Phase1Director.", this);
                enabled = false;
                return;
            }
            // Les references optionnelles non assignees deviennent de vrais null (operateur ?. fiable).
            if (!guide) guide = null;
            if (!hud) hud = null;
            if (!monde) monde = null;
            if (!ville) ville = null;
            if (!boutonLancement) boutonLancement = null;
            if (!cartes) cartes = null;
            if (!alex) alex = null;
            if (!transition) transition = null;
            if (!ambiance) ambiance = null;
            if (!infosSources) infosSources = null;
            if (!usineCharbon) usineCharbon = null;
            if (!socleCharbon) socleCharbon = null;
            guide?.Initialiser(dialogue);
            infosSources?.Initialiser(reglages, sources);
            hud?.Initialiser(reglages);
            monde?.Initialiser(reglages);
            if (epilogueRacine != null) epilogueRacine.SetActive(false);
        }

        void OnEnable()
        {
            foreach (SourceToken s in sources)
            {
                if (s == null) continue;
                s.Saisie += OnSourceSaisie;
                s.Relachee += OnSourceRelachee;
                s.TentativeRefusee += OnTentativeSourceRefusee;
            }
            foreach (SourceSocket socle in socles)
            {
                if (socle == null) continue;
                socle.PoseAutorisee = PoseAutorisee;
                socle.AppliquerSeuil(seuilFixation);
                socle.SourcePosee += OnSourcePosee;
            }
            if (usineCharbon != null)
            {
                usineCharbon.Saisie += OnUsineCharbonSaisie;
                usineCharbon.Relachee += OnUsineCharbonRelachee;
            }
            if (socleCharbon != null)
            {
                socleCharbon.PoseAutorisee = PoseCharbonAutorisee;
                socleCharbon.AppliquerSeuil(seuilFixation);
            }
            if (boutonLancement != null)
            {
                boutonLancement.Appuye += OnBoutonAppuye;
                boutonLancement.TentativeRefusee += OnTentativeBoutonRefusee;
            }
        }

        void OnDisable()
        {
            foreach (SourceToken s in sources)
            {
                if (s == null) continue;
                s.Saisie -= OnSourceSaisie;
                s.Relachee -= OnSourceRelachee;
                s.TentativeRefusee -= OnTentativeSourceRefusee;
            }
            foreach (SourceSocket socle in socles)
            {
                if (socle == null) continue;
                socle.PoseAutorisee = null;
                socle.SourcePosee -= OnSourcePosee;
            }
            if (usineCharbon != null)
            {
                usineCharbon.Saisie -= OnUsineCharbonSaisie;
                usineCharbon.Relachee -= OnUsineCharbonRelachee;
            }
            if (socleCharbon != null) socleCharbon.PoseAutorisee = null;
            if (boutonLancement != null)
            {
                boutonLancement.Appuye -= OnBoutonAppuye;
                boutonLancement.TentativeRefusee -= OnTentativeBoutonRefusee;
            }
        }

        void Start()
        {
            VerrouillerSources(true);
            AfficherHalos(false, false);
            ville?.ToutAllumer();
            if (demarrerAuLancement)
            {
                if (tutoriel != null && tutoriel.isActiveAndEnabled)
                    StartCoroutine(AttendreTutorielPuisDemarrerPhase());
                else
                    DemarrerPhase();
            }
        }

        /// <summary>Point d'entree de la phase (appele au lancement ou par l'enchainement des scenes).</summary>
        public void DemarrerPhase()
        {
            if (Etat != Phase1Etat.Inactif) return;
            StartCoroutine(Accueil());
        }

        /// <summary>Attend la fin du tutoriel de branchement avant de lancer la phase 1.</summary>
        IEnumerator AttendreTutorielPuisDemarrerPhase()
        {
            // Laisse les autres composants executer leur Start, notamment celui du tutoriel.
            yield return null;
            while (tutoriel != null && tutoriel.isActiveAndEnabled && !tutoriel.Termine)
                yield return null;

            DemarrerPhase();
        }

        void Update()
        {
            monde?.Animer(Etat == Phase1Etat.Simulation);
            IndiquerPosesPossibles();
            if (Etat != Phase1Etat.Simulation || simulation == null) return;

            // Pas fixe de temps simule, independant du framerate.
            accumulateurPas += Time.deltaTime * reglages.NombreDePas / reglages.dureeReelleSecondes;
            while (accumulateurPas >= 1f && !simulation.Termine)
            {
                accumulateurPas -= 1f;
                SimulationSample s = simulation.Avancer();
                hud?.Afficher(s);
                monde?.Appliquer(s);

                if (s.entreeEnSurplus)
                {
                    FlashsSurplusEssai++;
                    hud?.FlashSurplus();
                }
                monde?.AfficherExport(s.etat == BalanceState.Surplus);

                if (s.etat == BalanceState.Deficit)
                {
                    StartCoroutine(Coupure(s));
                    return;
                }
            }
            if (simulation.Termine && !simulation.Coupure) StartCoroutine(EssaiTenu());
        }

        // ------------------------------------------------------------------ deroule

        IEnumerator Accueil()
        {
            Etat = Phase1Etat.Accueil;
            ReinitialiserAffichage();
            foreach (SourceSocket s in socles) s.MettreEnValeur(true);
            foreach (Replique r in dialogue.accueil) yield return Dire(r);
            yield return Dire(dialogue.consignePoserPremiere);
            OuvrirPose();
        }

        void OuvrirPose()
        {
            Etat = Phase1Etat.AttentePose;
            foreach (SourceToken s in sources)
            {
                if (s == null) continue;
                bool disponible = !s.EstPosee;
                s.SaisieAutorisee = disponible;
                if (disponible) s.Assombrir(false);
            }
            foreach (SourceSocket socle in socles) socle.MettreEnValeur(true);
            boutonLancement?.Configurer(false, false);
            AfficherHalos(true, false);
            guide?.Attendre(ActionAttendue.Prendre, HalosDisponibles());
        }

        bool PoseAutorisee(SourceToken source, SourceSocket socle)
        {
            return PoseOuverte(source) && SourceAdmise(source, socle);
        }

        bool PoseOuverte(SourceToken source) =>
            Etat == Phase1Etat.AttentePose && !progres.SourcePoseePourEssaiCourant
            && source.SaisieAutorisee && !source.EnRetour && !progres.EstPosee(source.Source);

        /// <summary>
        /// Restrictions des socles (reglees dans l'Inspector de chaque SourceSocket) : le socle doit accepter la source,
        /// et une source qui a un emplacement exclusif (ex. le barrage sur l'eau) ne peut aller que la.
        /// </summary>
        public bool SourceAdmise(SourceToken source, SourceSocket socle)
        {
            if (source == null || socle == null || !socle.AutoriseSource(source.Source)) return false;
            if (socle.EstReservePour(source.Source)) return true;
            foreach (SourceSocket autre in socles)
                if (autre != null && autre != socle && autre.EstReservePour(source.Source)) return false;
            return true;
        }

        void OnSourceSaisie(SourceToken s)
        {
            if (Etat != Phase1Etat.AttentePose) return;
            AfficherHalos(false, false);
            // Seuls les socles compatibles avec la source tenue restent mis en valeur.
            foreach (SourceSocket socle in socles)
            {
                if (socle == null) continue;
                bool admise = SourceAdmise(s, socle);
                socle.MettreEnValeur(admise);
                if (!admise) socle.IndiquerIncompatible();
                // Contour blanc de la source a sa place sur chaque socle ou elle peut aller.
                if (admise && PoseOuverte(s)) socle.AfficherFantome(s);
                else socle.CacherFantome();
            }
            guide?.Attendre(ActionAttendue.Poser, MarqueursSoclesLibres(s));
        }

        /// <summary>Source relachee sur un socle libre qui la refuse (restriction) : Alex explique pourquoi.</summary>
        void ExpliquerRefus(SourceToken s)
        {
            if (!PeutAider() || !PoseOuverte(s)) return;
            foreach (SourceSocket socle in socles)
            {
                if (socle == null || !socle.EstLibre || socle.Distance(s) > socle.Seuil || SourceAdmise(s, socle)) continue;
                // Socle reserve a d'autres sources, ou source qui a son propre emplacement ailleurs.
                Replique r = socle.AutoriseSource(s.Source) ? dialogue.aideSourceReservee : dialogue.aideEmplacementReserve;
                alex.Aider(r);
                return;
            }
        }

        /// <summary>Socle libre le plus proche qui accepterait la source si elle etait relachee maintenant (sinon null).</summary>
        public SourceSocket SoclePourPose(SourceToken s)
        {
            SourceSocket meilleur = null;
            float d = float.MaxValue;
            foreach (SourceSocket socle in socles)
            {
                if (socle == null || !socle.Accepte(s)) continue;
                float ds = socle.Distance(s);
                if (ds < d) { d = ds; meilleur = socle; }
            }
            return meilleur;
        }

        /// <summary>Source tenue pres d'un socle libre : la source et le socle changent de couleur.</summary>
        void IndiquerPosesPossibles()
        {
            SourceSocket cible = null;
            foreach (SourceToken s in sources)
            {
                if (s == null) continue;
                SourceSocket socle = s.EstTenueEnMain ? SoclePourPose(s) : null;
                s.IndiquerPosePossible(socle != null);
                if (socle != null) cible = socle;
            }
            foreach (SourceSocket socle in socles) if (socle != null) socle.IndiquerCible(socle == cible);

            if (usineCharbon != null && socleCharbon != null && AttenteUsineCharbon)
            {
                bool possible = usineCharbon.EstTenueEnMain && socleCharbon.Accepte(usineCharbon);
                usineCharbon.IndiquerPosePossible(possible);
                socleCharbon.IndiquerCible(possible);
            }
        }

        void OnSourceRelachee(SourceToken s)
        {
            // Pose decidee au relachement, par la distance (les socles n'ont plus de collider).
            foreach (SourceSocket f in socles) if (f != null) f.CacherFantome();
            SourceSocket socle = SoclePourPose(s);
            if (socle != null && socle.Poser(s)) return;
            s.SignalerRefus();
            ExpliquerRefus(s);
            StartCoroutine(VerifierPose(s));
        }

        IEnumerator VerifierPose(SourceToken s)
        {
            yield return new WaitForSeconds(delaiRetour);
            if (s.EstPosee || s.EstTenueEnMain) yield break;
            s.RevenirASaPlace();
            if (Etat == Phase1Etat.AttentePose && !progres.SourcePoseePourEssaiCourant)
            {
                foreach (SourceSocket socle in socles) if (socle != null) socle.MettreEnValeur(true);
                AfficherHalos(true, false);
                guide?.Attendre(ActionAttendue.Prendre, HalosDisponibles());
            }
        }

        void OnSourcePosee(SourceSocket socle, SourceToken s)
        {
            if (!progres.EnregistrerPose(s.Source)) return; // ne doit pas arriver : le filtre du socle l'empeche
            socle.RelierALaVille(ancrageVille);
            monde?.DefinirSourcesPosees(progres.EstPosee(EnergySource.Hydraulique), progres.EstPosee(EnergySource.Solaire));
            StartCoroutine(ApresPose());
        }

        IEnumerator ApresPose()
        {
            Etat = Phase1Etat.Consigne;
            guide?.Suspendre();
            AfficherHalos(false, false);
            VerrouillerSources(true);
            foreach (SourceToken t in sources) if (t != null && !t.EstPosee) t.Assombrir(true);
            foreach (SourceSocket socle in socles) socle.MettreEnValeur(false);

            // Le bouton s'allume tout de suite (prochaine action) mais ne devient utilisable qu'apres la consigne.
            boutonLancement?.Reinitialiser();
            boutonLancement?.Configurer(true, false);
            yield return Dire(progres.EssaiCourant == 1 ? dialogue.consigneTourner : dialogue.consigneTournerSuivant);
            boutonLancement?.Configurer(true, true);
            Etat = Phase1Etat.AttenteLancement;
            AfficherHalos(false, true);
            guide?.Attendre(ActionAttendue.Appuyer, haloBouton != null ? new[] { haloBouton } : null);
        }

        void OnBoutonAppuye()
        {
            if (Etat != Phase1Etat.AttenteLancement || !progres.SourcePoseePourEssaiCourant) return;
            LancerEssai();
        }

        void LancerEssai()
        {
            Etat = Phase1Etat.Simulation;
            guide?.Suspendre();
            alex?.EffacerAide();
            AfficherHalos(false, false);
            boutonLancement?.MarquerEnCours(); // reste enfonce et bleu tant que la journee tourne
            ReinitialiserAffichage();
            simulation = new EnergySimulation(reglages, progres.OrdrePose);
            accumulateurPas = 1f; // bilan calcule des J1 midi, sur la premiere image
            FlashsSurplusEssai = 0;
            Debug.Log($"[Phase 1] Essai {progres.EssaiCourant} lance : {EnergySimulation.Signature(progres.OrdrePose)}");
        }

        IEnumerator Coupure(SimulationSample s)
        {
            Etat = Phase1Etat.Bilan;
            boutonLancement?.Configurer(false, false); // fin de la journee : le bouton remonte, gris
            TrialResult resultat = simulation.Resultat();
            progres.EnregistrerResultat(resultat);
            RegleExplication regle = dialogue.Explication(s.causes);
            Debug.Log($"[Phase 1] Coupure a {EnergySimulation.FormatHeure(s.heure)} ({EnergySimulation.Signature(progres.OrdrePose)}), causes : {s.causes}");

            // Constat visible : horloge figee, conso en rouge au-dessus de la production,
            // puis la ville s'eteint quartier par quartier et la coupure gagne la piece.
            monde?.AfficherExport(false);
            hud?.AfficherCoupure(s, regle != null ? regle.evenement : "Production insuffisante");
            if (ville != null)
            {
                ville.Couper();
                float limite = Time.time + dureeMaxOnde;
                while (ville.OndeEnCours && Time.time < limite) yield return null;
            }
            ambiance?.Couper();

            yield return new WaitForSeconds(pauseAvantExplication);
            yield return Dire(dialogue.constatCoupure);
            if (regle != null) yield return Dire(regle.replique);
            if (!progres.LeconEquilibreJouee)
            {
                progres.LeconEquilibreJouee = true;
                yield return Dire(dialogue.leconEquilibre);
            }

            EnergySource carte = Phase1Narration.ChoisirCarte(resultat, progres);
            bool lacDejaExplique = (s.causes & DeficitCause.LacEpuise) != 0;
            yield return MontrerCarte(carte, !lacDejaExplique);

            yield return ApresEssai();
        }

        IEnumerator EssaiTenu()
        {
            Etat = Phase1Etat.Bilan;
            boutonLancement?.Configurer(false, false); // fin de la journee : le bouton remonte, gris
            TrialResult resultat = simulation.Resultat();
            progres.EnregistrerResultat(resultat);
            monde?.AfficherExport(false);
            Debug.Log($"[Phase 1] Essai tenu ({EnergySimulation.Signature(progres.OrdrePose)}), reserve finale {resultat.reserveFinale:0}");

            if (!progres.PhaseTerminee)
            {
                yield return Dire(dialogue.essaiTenu);
                // « Il reste de l'eau » seulement si c'est vrai ; sinon formulation generique.
                bool resteDeLEau = progres.EstPosee(EnergySource.Hydraulique) && resultat.reserveFinale > reglages.tolerance;
                yield return Dire(resteDeLEau ? dialogue.reussiteAvecBarrage : dialogue.reussiteSansBarrage);
                int restantes = progres.SourcesRestantes;
                if (restantes > 0 && dialogue.sourcesRestantes.Count > 0)
                    yield return Dire(dialogue.sourcesRestantes[Mathf.Min(restantes, dialogue.sourcesRestantes.Count) - 1]);
                EnergySource derniere = progres.DerniereSourcePosee ?? EnergySource.Nucleaire;
                if (!progres.CarteVue(derniere)) yield return MontrerCarte(derniere, true);
            }
            yield return ApresEssai();
        }

        IEnumerator ApresEssai()
        {
            if (progres.PhaseTerminee) yield return Conclusion();
            else yield return Relance();
        }

        IEnumerator Relance()
        {
            Etat = Phase1Etat.Relance;
            cartes?.Cacher();
            yield return RemonterLeTemps();
            // De retour a J1 midi : le courant revient, la ville se rallume.
            ReinitialiserAffichage(true);
            boutonLancement?.Reinitialiser();
            yield return Dire(dialogue.consigneNouvelleSource);
            OuvrirPose();
        }

        /// <summary>
        /// Retour dans le temps visible avant un nouvel essai : l'horloge, le ciel, la lumiere et le lac
        /// reviennent jusqu'a J1 midi ; la ville reste dans son etat (eteinte si coupure) jusqu'au retour du courant.
        /// </summary>
        IEnumerator RemonterLeTemps()
        {
            float h0 = simulation != null ? simulation.HeureCourante : reglages.heureDebut;
            float h1 = reglages.heureDebut;
            float lac0 = monde != null ? monde.NiveauLac : 1f;
            if (h0 - h1 < 0.01f || dureeRetourTemps <= 0f) yield break;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dureeRetourTemps)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                float h = Mathf.Lerp(h0, h1, k);
                hud?.AfficherHeure(h);
                monde?.Previsualiser(h, Mathf.Lerp(lac0, 1f, k));
                yield return null;
            }
        }

        IEnumerator Conclusion()
        {
            Etat = Phase1Etat.Conclusion;
            guide?.Suspendre();
            boutonLancement?.Configurer(false, false);
            bool dernierTient = progres.Resultats[progres.Resultats.Count - 1].tient;
            foreach (Replique r in dernierTient ? dialogue.conclusionTient : dialogue.conclusionCoupure) yield return Dire(r);
            foreach (Replique r in dialogue.rolesDesSources) yield return Dire(r);
            yield return PoserUsineCharbon();

            Etat = Phase1Etat.Epilogue;
            ville?.Rallumer();
            ambiance?.Retablir();
            if (epilogueRacine != null) epilogueRacine.SetActive(true);
            Activer(epilogueInterconnexion, false);
            Activer(epilogueToitsSolaires, false);
            Activer(epilogueCentraleGaz, false);
            yield return Dire(dialogue.epilogueIntro);
            Activer(epilogueInterconnexion, true);
            yield return Dire(dialogue.epilogueInterconnexion);
            Activer(epilogueToitsSolaires, true);
            yield return Dire(dialogue.epilogueToitsSolaires);
            Activer(epilogueCentraleGaz, true);
            yield return Dire(dialogue.epilogueGaz);
            yield return Dire(dialogue.epilogueSortie);

            Etat = Phase1Etat.Terminee;
            if (transition != null) transition.Declencher();
            else Debug.LogWarning("[Phase 1] Aucun Phase1Transition assigne : la scene suivante n'est pas chargee.");
        }

        // ------------------------------------------------------------------ gestes refuses

        void OnTentativeSourceRefusee(SourceToken s)
        {
            if (!PeutAider()) return;
            if (s.EstPosee)
            {
                if (progres.PremiereFois("source-fixee")) alex.Aider(dialogue.aideSourceFixee);
            }
            else if (progres.SourcePoseePourEssaiCourant)
            {
                if (progres.PremiereFois("source-verrouillee")) alex.Aider(dialogue.aideSourceVerrouillee);
            }
        }

        void OnTentativeBoutonRefusee()
        {
            if (Etat != Phase1Etat.Consigne || alex == null) return;
            if (progres.PremiereFois("molette-trop-tot")) alex.Aider(dialogue.aideMoletteIndisponible);
        }

        bool PeutAider() => alex != null && (Etat == Phase1Etat.AttentePose || Etat == Phase1Etat.Consigne || Etat == Phase1Etat.AttenteLancement);

        // ------------------------------------------------------------------ utilitaires

        void ReinitialiserAffichage(bool retourDuCourant = false)
        {
            if (retourDuCourant)
            {
                ambiance?.Retablir();
                ville?.Rallumer();
            }
            else
            {
                ambiance?.Retablir(true);
                ville?.ToutAllumer();
            }
            hud?.Reinitialiser();
            monde?.Reinitialiser();
            cartes?.Cacher();
        }

        IEnumerator MontrerCarte(EnergySource source, bool avecStockage)
        {
            CarteSource carte = dialogue.Carte(source);
            progres.MarquerCarteVue(source);
            if (cartes != null && carte != null) yield return cartes.Montrer(carte, avecStockage);
        }

        // ------------------------------------------------------------------ usine a charbon (fin de phase)

        /// <summary>
        /// Apres les quatre essais : le joueur pose lui-meme l'usine a charbon sur son socle (meme geste que les autres
        /// sources : fantome, couleur de pose, construction), puis Alex explique pourquoi on la garde. Hors simulation.
        /// </summary>
        IEnumerator PoserUsineCharbon()
        {
            if (usineCharbon == null || socleCharbon == null || usineCharbon.EstPosee) yield break;
            yield return Dire(dialogue.consigneCharbon);
            AttenteUsineCharbon = true;
            usineCharbon.SaisieAutorisee = true;
            usineCharbon.Assombrir(false);
            socleCharbon.MettreEnValeur(true);
            while (!usineCharbon.EstPosee) yield return null;
            AttenteUsineCharbon = false;
            usineCharbon.SaisieAutorisee = false;
            guide?.Suspendre();
            socleCharbon.RelierALaVille(ancrageVille);
            yield return new WaitForSeconds(0.8f); // fin de l'animation de construction
            foreach (Replique r in dialogue.explicationsCharbon) yield return Dire(r);
        }

        bool PoseCharbonAutorisee(SourceToken s, SourceSocket socle) =>
            AttenteUsineCharbon && s == usineCharbon && socle == socleCharbon && !s.EnRetour;

        void OnUsineCharbonSaisie(SourceToken s)
        {
            if (!AttenteUsineCharbon) return;
            socleCharbon.AfficherFantome(s);
            guide?.Attendre(ActionAttendue.Poser, socleCharbon.transform.childCount > 0
                ? new[] { socleCharbon.transform.Find("SnapMarker") ?? socleCharbon.transform.GetChild(0) } : null);
        }

        void OnUsineCharbonRelachee(SourceToken s)
        {
            socleCharbon.CacherFantome();
            if (socleCharbon.Poser(s)) return;
            guide?.Suspendre();
            StartCoroutine(RetourUsineCharbon(s));
        }

        IEnumerator RetourUsineCharbon(SourceToken s)
        {
            yield return new WaitForSeconds(delaiRetour);
            if (s.EstPosee || s.EstTenueEnMain) yield break;
            s.RevenirASaPlace();
            if (AttenteUsineCharbon) socleCharbon.MettreEnValeur(true);
        }

        IEnumerator Dire(Replique r)
        {
            if (alex != null && r != null) yield return alex.Dire(r);
        }

        void VerrouillerSources(bool verrou)
        {
            foreach (SourceToken s in sources) if (s != null) s.SaisieAutorisee = !verrou && !s.EstPosee;
        }

        void AfficherHalos(bool sources, bool boutonVisible)
        {
            for (int i = 0; i < halosSources.Count; i++)
            {
                if (halosSources[i] == null) continue;
                bool dispo = i < this.sources.Count && this.sources[i] != null && !this.sources[i].EstPosee;
                halosSources[i].gameObject.SetActive(sources && dispo);
            }
            if (haloBouton != null) haloBouton.gameObject.SetActive(boutonVisible);
        }

        IEnumerable<Transform> HalosDisponibles()
        {
            for (int i = 0; i < halosSources.Count; i++)
                if (halosSources[i] != null && halosSources[i].gameObject.activeSelf) yield return halosSources[i];
        }

        IEnumerable<Transform> MarqueursSoclesLibres(SourceToken tenue = null)
        {
            foreach (SourceSocket s in socles)
                if (s != null && s.EstLibre && s.transform.childCount > 0 && (tenue == null || SourceAdmise(tenue, s)))
                    yield return s.transform.Find("SnapMarker") ?? s.transform.GetChild(0);
        }

        static void Activer(GameObject go, bool actif)
        {
            if (go != null) go.SetActive(actif);
        }
    }
}
