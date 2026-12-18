#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>
    /// Verification en Play Mode du parcours N -> E -> H -> S dans « Phase1_MixEnergetique », sans casque :
    /// les sources sont deplacees par script pres d'un socle puis « relachees » (la pose se fait par la distance)
    /// et le bouton de lancement est appuye par script. Ecrit un rapport dans Logs/phase1_playmode.txt.
    /// Ne remplace pas un essai au casque : saisie a la main et lisibilite ne sont pas couvertes.
    /// Menu : Vulg'elec > Phase 1 > Verifier le parcours en Play Mode.
    /// </summary>
    [InitializeOnLoad]
    public static class Phase1PlayModeCheck
    {
        const string Cle = "Phase1PlayModeCheck.Actif";
        const string CleBatch = "Phase1PlayModeCheck.Batch";
        const string CleSansFondu = "Phase1PlayModeCheck.SansFondu";
        const string Rapport = "Logs/phase1_playmode.txt";
        static readonly EnergySource[] Ordre = { EnergySource.Nucleaire, EnergySource.Eolien, EnergySource.Hydraulique, EnergySource.Solaire };

        static Pilote pilote;

        static Phase1PlayModeCheck()
        {
            EditorApplication.playModeStateChanged += Etat;
        }

        [MenuItem("Vulg'elec/Phase 1/Verifier le parcours en Play Mode")]
        public static void Menu() => Demarrer(false);

        /// <summary>Ligne de commande : -executeMethod VulgElec.Phase1.EditorTools.Phase1PlayModeCheck.Batch (sans -quit).</summary>
        public static void Batch() => Demarrer(true, false);

        /// <summary>
        /// Variante : retire le SceneTransitionManager juste avant la fin pour verifier le chargement effectif de la scene
        /// (en mode batch, WaitForEndOfFrame ne reprend jamais, donc le fondu du projet ne peut pas aller au bout).
        /// </summary>
        public static void BatchSansFondu() => Demarrer(true, true);

        static void Demarrer(bool batch, bool sansFondu = false)
        {
            SessionState.SetBool(CleSansFondu, sansFondu);
            EditorSceneManager.OpenScene(Phase1SceneBuilder.CheminScene, OpenSceneMode.Single);
            SessionState.SetBool(Cle, true);
            SessionState.SetBool(CleBatch, batch);
            EditorApplication.EnterPlaymode();
        }

        static void Etat(PlayModeStateChange etat)
        {
            if (etat == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Cle, false))
            {
                SessionState.SetBool(Cle, false);
                pilote = new Pilote();
                EditorApplication.update += pilote.Tick;
            }
        }

        class Pilote
        {
            readonly StringBuilder log = new StringBuilder();
            readonly List<string> echecs = new List<string>();
            readonly double debut = EditorApplication.timeSinceStartup;
            Phase1Director dir;
            int essai;          // index dans Ordre
            int etape;
            double attente;
            bool surplusVerifie;
            int signauxFin;
            double finDemandee;
            int pasAuSurplus = -1;
            int scenesChargees;
            string sceneDepart;
            bool termine;

            public Pilote()
            {
                Time.timeScale = 8f;
                sceneDepart = SceneManager.GetActiveScene().name;
                SceneManager.sceneLoaded += (s, m) => { scenesChargees++; Log($"Scene chargee : {s.name}"); };
            }

            void Log(string m)
            {
                string l = $"[{EditorApplication.timeSinceStartup - debut,6:0.0}s] {m}";
                log.AppendLine(l);
                Debug.Log("[Phase1 PlayMode] " + m);
            }

            void Verifier(bool ok, string quoi)
            {
                Log((ok ? "OK    " : "ECHEC ") + quoi);
                if (!ok) echecs.Add(quoi);
            }

            SourceToken Token(EnergySource s) => dir.Sources.First(t => t.Source == s);

            void Placer(SourceToken t, SourceSocket socle)
            {
                Vector3 delta = socle.PointDeFixation.position - t.Centre;
                t.transform.position += delta + new Vector3(0.03f, 0.02f, 0f); // a 3,6 cm : sous le seuil de 10 cm
            }

            void Relacher(SourceToken t)
            {
                typeof(Phase1Director).GetMethod("OnSourceRelachee", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(dir, new object[] { t });
            }

            bool nuitVue, verifsInitiales, charbonPose;

            public void Tick()
            {
                if (termine || !EditorApplication.isPlaying) return;
                if (EditorApplication.timeSinceStartup - debut > 420) { Finir("delai depasse"); return; }

                if (SceneManager.GetActiveScene().name != sceneDepart)
                {
                    if (attente == 0) attente = EditorApplication.timeSinceStartup + 2.0;
                    if (EditorApplication.timeSinceStartup < attente) return;
                    Verifier(scenesChargees == 1, $"une seule transition de scene (chargements : {scenesChargees}) vers {SceneManager.GetActiveScene().name}");
                    Finir(null);
                    return;
                }

                if (dir == null)
                {
                    dir = UnityEngine.Object.FindFirstObjectByType<Phase1Director>();
                    if (dir == null) return;
                    dir.Transition.FinDePhase.AddListener(() => signauxFin++);
                    Log("Directeur trouve, etat " + dir.Etat);
                }

                SuivreSimulation();
                if (!verifsInitiales)
                {
                    verifsInitiales = true;
                    Verifier(dir.Socles.All(sc => sc.GetComponents<Collider>().All(c => !c.enabled)
                                                 && sc.GetComponents<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>().All(x => !x.enabled)),
                        "socles sans collider ni zone de detection actifs");
                    var jauge = typeof(Phase1World).GetField("remplissageLac", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(dir.Monde) as Transform;
                    Verifier(jauge != null && jauge.localScale.y <= 0.401f, $"jauge du lac dans son cadre (echelle {(jauge != null ? jauge.localScale.y : -1):0.000} <= 0,4)");
                    Verifier(dir.Ambiance != null && dir.Ambiance.Opacite < 0.05f && !dir.Ambiance.EnCoupure, "J1 midi : plein jour, courant dans la piece");
                    foreach (SourceToken src in dir.Sources)
                    {
                        dir.InfosSources.Montrer(src);
                        string titreCarte = dir.InfosSources.Carte != null ? dir.InfosSources.Carte.TitreAffiche : "";
                        Verifier(dir.InfosSources.SourceAffichee == src && !string.IsNullOrEmpty(titreCarte),
                            $"carte de {src.Source} : « {titreCarte} »");
                    }
                    dir.InfosSources.Montrer(null);
                }
                switch (etape)
                {
                    case 0: // attente de la pose
                        if (dir.Etat != Phase1Etat.AttentePose) return;
                        if (essai > 0)
                        {
                            Verifier(dir.Ville.GroupesEteints == 0, $"essai {essai + 1} : ville rallumee a la relance");
                            Verifier(!dir.Ambiance.EnCoupure && dir.Ambiance.Opacite < 0.05f, $"essai {essai + 1} : retour a J1 midi, le courant revient dans la piece");
                            Verifier(Mathf.Approximately(dir.Monde.NiveauLac, 1f), $"essai {essai + 1} : lac plein a la relance");
                        }
                        var t = Token(Ordre[essai]);
                        Verifier(t.Process(null, null), $"essai {essai + 1} : {t.Source} saisissable");
                        if (essai == 0)
                        {
                            // Relache hors socle : retour a la place, aucun changement d'etat.
                            Vector3 origine = t.transform.position;
                            t.transform.position += new Vector3(0.25f, 0.2f, 0f);
                            Verifier(dir.SoclePourPose(t) == null, "loin des socles : aucune pose proposee");
                            Relacher(t);
                            attente = EditorApplication.timeSinceStartup + 1.0;
                            etapeRetour = origine;
                            etape = 1;
                            return;
                        }
                        etape = 2;
                        return;

                    case 1:
                        if (EditorApplication.timeSinceStartup < attente) return;
                        var tr = Token(Ordre[essai]);
                        Verifier(!tr.EstPosee && Vector3.Distance(tr.transform.position, etapeRetour) < 0.002f && dir.Etat == Phase1Etat.AttentePose
                                 && dir.Progres.OrdrePose.Count == 0, "relache hors socle : la source revient a sa place, etat inchange");
                        etape = 2;
                        return;

                    case 2: // pose sur un socle libre
                        var tok = Token(Ordre[essai]);
                        socleCible = dir.Socles.First(s => s.EstLibre && dir.SourceAdmise(tok, s));
                        Placer(tok, socleCible);
                        Verifier(dir.SoclePourPose(tok) == socleCible, $"{tok.Source} tenue pres d'un socle libre : pose proposee (changement de couleur)");
                        Relacher(tok);
                        attente = EditorApplication.timeSinceStartup + 1.5;
                        etape = 3;
                        return;

                    case 3:
                        var tp = Token(Ordre[essai]);
                        if (!tp.EstPosee)
                        {
                            if (EditorApplication.timeSinceStartup > attente) { Verifier(false, $"{tp.Source} pris par le socle"); Finir("pose impossible"); }
                            return;
                        }
                        Verifier(dir.Progres.OrdrePose.Count == essai + 1, $"essai {essai + 1} : {tp.Source} posee et memorisee (ordre {string.Join("", dir.Progres.OrdrePose.Select(EnergySourceNames.Lettre))})");
                        Verifier(!tp.Process(null, null), "source fixee : une main ne peut pas la retirer");

                        // Deuxieme source avant la relance : aucun socle ne doit la prendre.
                        var autre = dir.Sources.FirstOrDefault(s => !s.EstPosee);
                        if (autre != null)
                        {
                            Verifier(!autre.Process(null, null), "autre source verrouillee jusqu'a la relance");
                            autreOrigine = autre.transform.position;
                            autreTest = autre;
                            Placer(autre, dir.Socles.First(s => s.EstLibre && dir.SourceAdmise(autre, s)));
                            Verifier(dir.SoclePourPose(autre) == null, "source verrouillee pres d'un socle : aucune pose proposee");
                            Relacher(autre);
                        }
                        Verifier(dir.BoutonLancement.Allumee, "bouton allume apres la pose");
                        if (dir.Etat == Phase1Etat.Consigne)
                        {
                            Verifier(!dir.BoutonLancement.Utilisable, "bouton inutilisable pendant la consigne");
                            dir.BoutonLancement.Appuyer();
                            Verifier(dir.Etat == Phase1Etat.Consigne && dir.Progres.Resultats.Count == essai, "appuyer pendant la consigne ne lance rien");
                        }
                        attente = EditorApplication.timeSinceStartup + 0.6;
                        etape = 4;
                        return;

                    case 4:
                        if (EditorApplication.timeSinceStartup < attente) return;
                        if (autreTest != null)
                        {
                            Verifier(!autreTest.EstPosee && dir.Progres.OrdrePose.Count == essai + 1, "deuxieme source avant la relance : refusee par le socle");
                            autreTest.transform.position = autreOrigine;
                            autreTest = null;
                        }
                        etape = 5;
                        return;

                    case 5: // lancement
                        if (dir.Etat != Phase1Etat.AttenteLancement) return;
                        dir.BoutonLancement.Appuyer();
                        var sim = dir.Simulation;
                        Verifier(dir.Etat == Phase1Etat.Simulation && sim != null, $"essai {essai + 1} lance par le bouton");
                        Verifier(dir.BoutonLancement.Etat == EtatBouton.EnCours, "bouton en etat « en cours » pendant la journee");
                        dir.BoutonLancement.Appuyer();
                        Verifier(ReferenceEquals(sim, dir.Simulation) && dir.Progres.Resultats.Count == essai, "pas de double lancement");
                        Verifier(dir.Ville.GroupesEteints == 0, "ville allumee au lancement");
                        surplusVerifie = false;
                        pasAuSurplus = -1;
                        pasCoupure = -1;
                        etape = 6;
                        return;

                    case 6: // fin d'essai
                        if (dir.Progres.Resultats.Count <= essai) return;
                        var r = dir.Progres.Resultats[essai];
                        string mix = EnergySimulation.Signature(dir.Progres.OrdrePose);
                        bool attenduTient = mix == "NHE" || mix == "NHSE";
                        Verifier(r.tient == attenduTient, $"essai {essai + 1} ({mix}) : {(r.tient ? "tient" : "coupure a " + EnergySimulation.FormatHeure(r.coupure.heure))}");
                        if (!r.tient)
                        {
                            attente = EditorApplication.timeSinceStartup + 0.8;
                            etape = 7;
                            return;
                        }
                        if (essai == 2) Verifier(!dir.Progres.PhaseTerminee && !dir.Transition.Declenchee, "le 3e essai tient sans terminer la phase");
                        etape = 8;
                        return;

                    case 7: // coupure : ville en partie eteinte, horloge figee
                        if (EditorApplication.timeSinceStartup < attente) return;
                        int total = dir.Ville.NombreGroupes;
                        Verifier(dir.Ville.GroupesEteints == total && !dir.Ville.OndeEnCours,
                            $"coupure : toute la ville eteinte quartier par quartier ({dir.Ville.GroupesEteints}/{total})");
                        Verifier(dir.Ambiance.EnCoupure && dir.Ambiance.Opacite > 0.5f && dir.Ambiance.Opacite < 0.9f,
                            $"coupure dans la piece, decor encore visible (voile {dir.Ambiance.Opacite:0.00})");
                        Verifier(dir.Simulation.PasCourant == pasCoupure, "coupure : horloge figee");
                        etape = 8;
                        return;

                    case 8: // essai suivant
                        if (essai == Ordre.Length - 1)
                        {
                            etape = 9;
                            return;
                        }
                        if (dir.Etat != Phase1Etat.AttentePose) return;
                        if (essai == 1)
                        {
                            Verifier(surplusVerifie, "un surplus a ete observe (NE au J1)");
                            Verifier(nuitVue, "la nuit simulee assombrit la scene");
                        }
                        essai++;
                        etape = 0;
                        return;

                    case 9: // conclusion, usine a charbon, epilogue, transition
                        if (dir.AttenteUsineCharbon && !charbonPose)
                        {
                            charbonPose = true;
                            var usine = dir.UsineCharbon;
                            Verifier(usine.Process(null, null), "usine a charbon saisissable pendant l'etape de fin de phase");
                            Placer(usine, dir.SocleCharbon);
                            Verifier(dir.SocleCharbon.Accepte(usine), "usine a charbon tenue pres de son socle : pose proposee");
                            typeof(Phase1Director).GetMethod("OnUsineCharbonRelachee", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(dir, new object[] { usine });
                            Verifier(usine.EstPosee && dir.Progres.OrdrePose.Count == Ordre.Length, "usine a charbon posee, hors des essais (ordre des sources inchange)");
                            return;
                        }
                        bool sansFondu = SessionState.GetBool(CleSansFondu, false);
                        if (sansFondu && dir.Etat == Phase1Etat.Epilogue && SceneTransitionManager.Instance != null)
                        {
                            Log("Variante sans fondu : SceneTransitionManager retire avant la fin");
                            UnityEngine.Object.Destroy(SceneTransitionManager.Instance.gameObject);
                        }
                        if (dir.Etat != Phase1Etat.Terminee) return;
                        if (finDemandee == 0)
                        {
                            finDemandee = EditorApplication.timeSinceStartup;
                            if (dir.UsineCharbon != null) Verifier(charbonPose && dir.UsineCharbon.EstPosee, "etape de l'usine a charbon jouee avant la fin");
                            Verifier(dir.Transition.Declenchee && signauxFin == 1, $"conclusion puis signal de fin envoye une seule fois ({signauxFin})");
                            Verifier(dir.Transition.IndexSceneSuivante >= 0, $"scene suivante dans le build : {dir.Transition.SceneSuivante} (index {dir.Transition.IndexSceneSuivante})");
                            return;
                        }
                        if (!sansFondu && EditorApplication.timeSinceStartup - finDemandee > 4)
                        {
                            var stm = SceneTransitionManager.Instance;
                            var anim = stm != null ? typeof(SceneTransitionManager).GetField("eyeAnimator", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(stm) as Animator : null;
                            Verifier(anim != null && anim.GetBool("Finish"), "fondu du projet lance (animation de fermeture jouee)");
                            Verifier(signauxFin == 1, "toujours un seul signal de fin");
                            Log("Note : en mode batch, WaitForEndOfFrame ne reprend pas ; le chargement est verifie par la variante sans fondu.");
                            Finir(null);
                        }
                        return;
                }
            }

            Vector3 etapeRetour, autreOrigine;
            SourceToken autreTest;
            SourceSocket socleCible;
            int pasCoupure = -1;

            void SuivreSimulation()
            {
                if (dir == null || dir.Simulation == null) return;
                var sim = dir.Simulation;
                if (sim.Coupure && pasCoupure < 0) pasCoupure = sim.PasCourant;
                if (dir.Etat != Phase1Etat.Simulation) return;
                float hj = Phase1BalanceSettings.HeureDuJour(sim.HeureCourante);
                if (!nuitVue && hj >= 0.5f && hj <= 4f)
                {
                    nuitVue = true;
                    Verifier(dir.Ambiance.Opacite > 0.4f, $"nuit ({EnergySimulation.FormatHeure(sim.HeureCourante)}) : scene assombrie (voile {dir.Ambiance.Opacite:0.00})");
                }
                var s = sim.DernierEchantillon;
                if (s.etat == BalanceState.Surplus && pasAuSurplus < 0)
                {
                    pasAuSurplus = sim.PasCourant;
                    Verifier(dir.Ville.GroupesEteints == 0 && dir.Monde.ExportAffiche, "surplus : ville allumee, cable d'interconnexion allume");
                }
                if (pasAuSurplus >= 0 && !surplusVerifie && sim.PasCourant > pasAuSurplus + 30)
                {
                    surplusVerifie = true;
                    Verifier(dir.Ville.GroupesEteints == 0, $"surplus : l'horloge avance ({EnergySimulation.FormatHeure(sim.HeureCourante)}) et la ville reste allumee");
                    Verifier(dir.FlashsSurplusEssai >= 1 && dir.FlashsSurplusEssai <= 3, $"flash bleu non repete a chaque pas ({dir.FlashsSurplusEssai} flash(s))");
                }
            }

            void Finir(string raison)
            {
                if (termine) return;
                termine = true;
                if (raison != null) echecs.Add(raison);
                if (dir != null)
                    Log($"Fin : etat {dir.Etat}, resultats {dir.Progres.Resultats.Count}, transition {dir.Transition.Declenchee}");
                Log(echecs.Count == 0 ? "RESULTAT : toutes les verifications sont passees" : "RESULTAT : " + echecs.Count + " echec(s) : " + string.Join(" | ", echecs));
                System.IO.File.WriteAllText(Rapport, log.ToString());
                Time.timeScale = 1f;
                EditorApplication.update -= Tick;
                bool batch = SessionState.GetBool(CleBatch, false);
                EditorApplication.ExitPlaymode();
                if (batch) EditorApplication.delayCall += () => EditorApplication.Exit(echecs.Count == 0 ? 0 : 1);
            }
        }
    }
}
#endif
