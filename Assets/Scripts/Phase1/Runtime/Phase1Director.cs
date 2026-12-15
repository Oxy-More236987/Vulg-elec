using System.Collections;
using System.Collections.Generic;
using UnityEngine;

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
        [SerializeField] LaunchKnob molette;
        [Tooltip("Distance maximale (m) entre le centre de la source et le point de fixation du socle.")]
        [SerializeField, Min(0.01f)] float seuilFixation = 0.10f;
        [Tooltip("Halos de mise en valeur des sources (meme ordre que la liste des sources, optionnels).")]
        [SerializeField] List<Transform> halosSources = new List<Transform>();
        [SerializeField] Transform haloMolette;

        [Header("Presentation")]
        [SerializeField] CityLights ville;
        [Tooltip("Point de la ville ou arrivent les liens visuels des sources posees.")]
        [SerializeField] Transform ancrageVille;
        [SerializeField] Phase1Hud hud;
        [SerializeField] Phase1World monde;
        [SerializeField] AlexSpeaker alex;
        [SerializeField] SourceCardPanel cartes;
        [SerializeField] AdaptiveGuide guide;

        [Header("Epilogue (objets non saisissables, actives pendant l'epilogue)")]
        [SerializeField] GameObject epilogueRacine;
        [SerializeField] GameObject epilogueInterconnexion;
        [SerializeField] GameObject epilogueToitsSolaires;
        [SerializeField] GameObject epilogueCentraleGaz;

        [Header("Fin de phase")]
        [SerializeField] Phase1Transition transition;

        [Header("Rythme")]
        [SerializeField] bool demarrerAuLancement = true;
        [Tooltip("Pause entre la coupure visible et l'explication d'Alex (secondes).")]
        [SerializeField, Min(0f)] float pauseAvantExplication = 1.5f;
        [Tooltip("Delai apres un relachement hors socle avant le retour de la source a sa place.")]
        [SerializeField, Min(0f)] float delaiRetour = 0.2f;

        readonly Phase1Progress progres = new Phase1Progress();
        EnergySimulation simulation;
        float accumulateurPas;

        public Phase1Etat Etat { get; private set; } = Phase1Etat.Inactif;
        public Phase1Progress Progres => progres;
        public EnergySimulation Simulation => simulation;
        public Phase1BalanceSettings Reglages => reglages;
        public IReadOnlyList<SourceToken> Sources => sources;
        public IReadOnlyList<SourceSocket> Socles => socles;
        public LaunchKnob Molette => molette;
        public CityLights Ville => ville;
        public Phase1World Monde => monde;
        public Phase1Transition Transition => transition;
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
            if (!molette) molette = null;
            if (!cartes) cartes = null;
            if (!alex) alex = null;
            if (!transition) transition = null;
            guide?.Initialiser(dialogue);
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
            if (molette != null)
            {
                molette.Tournee += OnMoletteTournee;
                molette.TentativeRefusee += OnTentativeMoletteRefusee;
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
            if (molette != null)
            {
                molette.Tournee -= OnMoletteTournee;
                molette.TentativeRefusee -= OnTentativeMoletteRefusee;
            }
        }

        void Start()
        {
            VerrouillerSources(true);
            AfficherHalos(false, false);
            ville?.ToutAllumer();
            if (demarrerAuLancement) DemarrerPhase();
        }

        /// <summary>Point d'entree de la phase (appele au lancement ou par l'enchainement des scenes).</summary>
        public void DemarrerPhase()
        {
            if (Etat != Phase1Etat.Inactif) return;
            StartCoroutine(Accueil());
        }

        void Update()
        {
            monde?.Animer(Etat == Phase1Etat.Simulation);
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
            molette?.Configurer(false, false);
            AfficherHalos(true, false);
            guide?.Attendre(ActionAttendue.Prendre, HalosDisponibles());
        }

        bool PoseAutorisee(SourceToken source, SourceSocket socle)
        {
            return Etat == Phase1Etat.AttentePose && !progres.SourcePoseePourEssaiCourant
                   && source.SaisieAutorisee && !source.EnRetour && !progres.EstPosee(source.Source);
        }

        void OnSourceSaisie(SourceToken s)
        {
            if (Etat != Phase1Etat.AttentePose) return;
            AfficherHalos(false, false);
            guide?.Attendre(ActionAttendue.Poser, MarqueursSoclesLibres());
        }

        void OnSourceRelachee(SourceToken s)
        {
            StartCoroutine(VerifierPose(s));
        }

        IEnumerator VerifierPose(SourceToken s)
        {
            // Le socle prend la source juste apres le relachement : on lui laisse le temps de le faire.
            yield return new WaitForSeconds(delaiRetour);
            if (s.EstPosee || s.EstTenueEnMain) yield break;
            s.RevenirASaPlace();
            if (Etat == Phase1Etat.AttentePose && !progres.SourcePoseePourEssaiCourant)
            {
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

            // La molette s'allume tout de suite (prochaine action) mais ne devient utilisable qu'apres la consigne.
            molette?.Reinitialiser();
            molette?.Configurer(true, false);
            yield return Dire(progres.EssaiCourant == 1 ? dialogue.consigneTourner : dialogue.consigneTournerSuivant);
            molette?.Configurer(true, true);
            Etat = Phase1Etat.AttenteLancement;
            AfficherHalos(false, true);
            guide?.Attendre(ActionAttendue.Tourner, haloMolette != null ? new[] { haloMolette } : null);
        }

        void OnMoletteTournee()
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
            molette?.Configurer(false, false);
            ReinitialiserAffichage();
            simulation = new EnergySimulation(reglages, progres.OrdrePose);
            accumulateurPas = 1f; // bilan calcule des J1 midi, sur la premiere image
            FlashsSurplusEssai = 0;
            Debug.Log($"[Phase 1] Essai {progres.EssaiCourant} lance : {EnergySimulation.Signature(progres.OrdrePose)}");
        }

        IEnumerator Coupure(SimulationSample s)
        {
            Etat = Phase1Etat.Bilan;
            TrialResult resultat = simulation.Resultat();
            progres.EnregistrerResultat(resultat);
            RegleExplication regle = dialogue.Explication(s.causes);
            Debug.Log($"[Phase 1] Coupure a {EnergySimulation.FormatHeure(s.heure)} ({EnergySimulation.Signature(progres.OrdrePose)}), causes : {s.causes}");

            // Constat visible : horloge figee, conso en rouge au-dessus de la production, ville en partie eteinte.
            monde?.AfficherExport(false);
            ville?.CouperPartiellement();
            hud?.AfficherCoupure(s, regle != null ? regle.evenement : "Production insuffisante");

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
            ReinitialiserAffichage();
            molette?.Reinitialiser();
            yield return Dire(dialogue.consigneNouvelleSource);
            OuvrirPose();
        }

        IEnumerator Conclusion()
        {
            Etat = Phase1Etat.Conclusion;
            guide?.Suspendre();
            molette?.Configurer(false, false);
            bool dernierTient = progres.Resultats[progres.Resultats.Count - 1].tient;
            foreach (Replique r in dernierTient ? dialogue.conclusionTient : dialogue.conclusionCoupure) yield return Dire(r);
            foreach (Replique r in dialogue.rolesDesSources) yield return Dire(r);

            Etat = Phase1Etat.Epilogue;
            ville?.ToutAllumer();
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

        void OnTentativeMoletteRefusee()
        {
            if (Etat != Phase1Etat.Consigne || alex == null) return;
            if (progres.PremiereFois("molette-trop-tot")) alex.Aider(dialogue.aideMoletteIndisponible);
        }

        bool PeutAider() => alex != null && (Etat == Phase1Etat.AttentePose || Etat == Phase1Etat.Consigne || Etat == Phase1Etat.AttenteLancement);

        // ------------------------------------------------------------------ utilitaires

        void ReinitialiserAffichage()
        {
            ville?.ToutAllumer();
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

        IEnumerator Dire(Replique r)
        {
            if (alex != null && r != null) yield return alex.Dire(r);
        }

        void VerrouillerSources(bool verrou)
        {
            foreach (SourceToken s in sources) if (s != null) s.SaisieAutorisee = !verrou && !s.EstPosee;
        }

        void AfficherHalos(bool sources, bool moletteVisible)
        {
            for (int i = 0; i < halosSources.Count; i++)
            {
                if (halosSources[i] == null) continue;
                bool dispo = i < this.sources.Count && this.sources[i] != null && !this.sources[i].EstPosee;
                halosSources[i].gameObject.SetActive(sources && dispo);
            }
            if (haloMolette != null) haloMolette.gameObject.SetActive(moletteVisible);
        }

        IEnumerable<Transform> HalosDisponibles()
        {
            for (int i = 0; i < halosSources.Count; i++)
                if (halosSources[i] != null && halosSources[i].gameObject.activeSelf) yield return halosSources[i];
        }

        IEnumerable<Transform> MarqueursSoclesLibres()
        {
            foreach (SourceSocket s in socles)
                if (s != null && s.EstLibre && s.transform.childCount > 0)
                    yield return s.transform.Find("SnapMarker") ?? s.transform.GetChild(0);
        }

        static void Activer(GameObject go, bool actif)
        {
            if (go != null) go.SetActive(actif);
        }
    }
}
