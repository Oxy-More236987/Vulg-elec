#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using VulgElec.Phase1.EditorTools;
using VulgElec.Phase1;
using VulgElec.Tutoriel;
using Object = UnityEngine.Object;

namespace VulgElec.Commun.EditorTools
{
    /// <summary>
    /// Chaque étape importe ses textes dans ses propres assets. Le format et la synchronisation sont communs.
    /// - Le fichier est genere a partir des vrais assets lus par le jeu (Phase1_Repliques, Phase1_CartesSources, Tutoriel_Textes).
    /// - Quand il est enregistre, Unity l'importe et applique automatiquement les textes modifies a ces assets.
    /// - Seules les phrases changees dans le fichier depuis la derniere synchronisation sont appliquees (copie de reference
    ///   locale dans Library) : une retouche faite dans l'Inspector n'est pas ecrasee sans raison.
    /// - Une replique modifiee perd sa voix enregistree (sinon Alex dirait l'ancienne phrase) : sous-titre seul, a revoicer.
    /// Rien n'est lu sur le casque : le jeu utilise les assets, comme avant.
    /// </summary>
    public static class TextesDuJeu
    {
        public enum Etape { Tutoriel, Phase1 }

        const string CheminTutoriel = "Assets/VulgElec/Tutoriel/TEXTES_TUTORIEL.txt";
        const string CheminPhase1 = "Assets/VulgElec/Phase1/TEXTES_PHASE1.txt";
        const string Menu = "Vulg'elec/Textes du jeu/";

        static string Chemin(Etape etape) => etape == Etape.Tutoriel ? CheminTutoriel : CheminPhase1;
        static string CheminReference(Etape etape) => $"Library/VulgElec/Textes_{etape}_reference.txt";

        // ================================================================== catalogue (cle -> champ reel)

        enum Genre { Texte, Replique }

        class Entree
        {
            public string cle, quand;
            public SerializedObject so;
            public string chemin;          // chemin du champ texte, ou de la Replique
            public Genre genre;
            public string listeLibre;      // chemin du tableau si l'entree fait partie d'une liste ou l'on peut ajouter des phrases
            public int index;
        }

        class Section
        {
            public string titre, explication;
            public readonly List<Entree> entrees = new List<Entree>();
            public readonly List<ListeLibre> listes = new List<ListeLibre>();
        }

        class ListeLibre { public SerializedObject so; public string chemin, prefixe, quand; }

        class Catalogue
        {
            public readonly List<Section> sections = new List<Section>();
            public readonly List<SerializedObject> objets = new List<SerializedObject>();
            Section courante;

            public void NouvelleSection(string titre, string explication = null)
            {
                courante = new Section { titre = titre, explication = explication };
                sections.Add(courante);
            }

            public void Texte(SerializedObject so, string cle, string chemin, string quand) =>
                Ajouter(so, cle, chemin, quand, Genre.Texte);

            public void Replique(SerializedObject so, string cle, string chemin, string quand) =>
                Ajouter(so, cle, chemin, quand, Genre.Replique);

            void Ajouter(SerializedObject so, string cle, string chemin, string quand, Genre g)
            {
                if (so.FindProperty(chemin) == null) { Debug.LogWarning($"[Textes du jeu] Champ introuvable : {chemin}"); return; }
                courante.entrees.Add(new Entree { so = so, cle = cle, chemin = chemin, quand = quand, genre = g });
            }

            /// <summary>Liste ou l'on peut ajouter / supprimer des phrases (prefixe.1, prefixe.2...).</summary>
            public void Liste(SerializedObject so, string prefixe, string chemin, string quand)
            {
                SerializedProperty tab = so.FindProperty(chemin);
                courante.listes.Add(new ListeLibre { so = so, chemin = chemin, prefixe = prefixe, quand = quand });
                for (int i = 0; i < tab.arraySize; i++)
                    courante.entrees.Add(new Entree
                    {
                        so = so, cle = $"{prefixe}.{i + 1}", chemin = $"{chemin}.Array.data[{i}]", genre = Genre.Replique,
                        quand = $"{quand} (phrase {i + 1} sur {tab.arraySize})", listeLibre = chemin, index = i,
                    });
            }

            /// <summary>Liste de taille fixe : une cle par element, nommee par « noms ».</summary>
            public void ListeFixe(SerializedObject so, string chemin, string[] cles, string[] quand)
            {
                SerializedProperty tab = so.FindProperty(chemin);
                if (tab.arraySize < cles.Length) { tab.arraySize = cles.Length; so.ApplyModifiedPropertiesWithoutUndo(); }
                for (int i = 0; i < cles.Length; i++) Replique(so, cles[i], $"{chemin}.Array.data[{i}]", quand[i]);
            }
        }

        static Catalogue Construire(Etape etape)
        {
            var c = new Catalogue();
            if (etape == Etape.Tutoriel)
            {
                var tuto = AssetDatabase.LoadAssetAtPath<TutorielTextes>(Tutoriel.EditorTools.TutorialVRBuilder.CheminTextes);
                if (tuto == null) return c;

                var t = new SerializedObject(tuto);
                c.objets.Add(t);
                c.NouvelleSection("TUTORIEL · BRANCHER LE TÉLÉPHONE", "Scène Tutoriel_BrancherTelephone, avant la phase 1. Alex guide le joueur pas à pas.");
                c.Texte(t, "tuto.mission.titre", "titreMission", "Titre du tableau de mission, sur la table.");
                c.Texte(t, "tuto.mission.etape_1", "etapePrise", "Tableau de mission, ligne 1 : le bloc d'alimentation dans la prise (cochée quand c'est fait).");
                c.Texte(t, "tuto.mission.etape_2", "etapeChargeur", "Tableau de mission, ligne 2 : le câble dans le bloc d'alimentation.");
                c.Texte(t, "tuto.mission.etape_3", "etapeTelephone", "Tableau de mission, ligne 3 : le téléphone branché au câble.");
                c.Replique(t, "tuto.01.accueil", "accueil", "Étape 1 (AUDIO 01) : le joueur apparaît devant la table.");
                c.Replique(t, "tuto.02.regarder_manettes", "regarderManettes", "Étape 2 (AUDIO 02) : regarder ses manettes. Redite en rappel tant qu'il ne les regarde pas 3 s.");
                c.Replique(t, "tuto.03.brancher_bloc", "brancherBloc", "Étape 3 (AUDIO 03) : brancher le bloc d'alimentation dans la prise du mur.");
                c.Replique(t, "tuto.04.reussite_bloc", "reussiteBloc", "Étape 3 réussie (AUDIO 04).");
                c.Replique(t, "tuto.05.echec_bloc", "echecBloc", "Étape 3 (AUDIO 05) : le bloc a été lâché avant d'être branché.");
                c.Replique(t, "tuto.06.chercher_cable", "chercherCable", "Étape 4 (AUDIO 06) : chercher le câble sur l'étagère.");
                c.Replique(t, "tuto.07.cable_trouve", "cableTrouve", "Étape 4 réussie (AUDIO 07) : le joueur a regardé le câble 3 s.");
                c.Replique(t, "tuto.08.deplacer_cable", "deplacerCable", "Étape 5 (AUDIO 08) : le câble vient d'être saisi à distance.");
                c.Replique(t, "tuto.09.reussite_cable", "reussiteCable", "Étape 5 réussie (AUDIO 09) : câble branché au bloc.");
                c.Replique(t, "tuto.10.echec_cable", "echecCable", "Étape 5 (AUDIO 10) : le câble a été lâché avant d'être branché.");
                c.Replique(t, "tuto.11.brancher_telephone", "brancherTelephone", "Étape 6 (AUDIO 11) : brancher le téléphone au câble.");
                c.Replique(t, "tuto.conclusion.1", "conclusionBranche", "Étape 7 (AUDIO 12, phrase 1) : tout est branché mais il n'y a pas de courant.");
                c.Replique(t, "tuto.conclusion.2", "conclusionCourant", "Étape 7 (AUDIO 12, phrase 2).");
                c.Replique(t, "tuto.13.teleportation", "teleportation", "Étape 8 (AUDIO 13) : apprendre à se téléporter.");
                c.Replique(t, "tuto.14.chercher_teleporteur", "chercherTeleporteur", "Étape 8 (AUDIO 14) : chercher le téléporteur. Redite au plus tôt 20 s après sa fin, tant que le joueur ne s'est pas téléporté.");
                c.Replique(t, "tuto.15.reussite_teleportation", "reussiteTeleportation", "Étape 8 réussie (AUDIO 15).");
                c.Replique(t, "tuto.16.fin", "fin", "Étape 9 (AUDIO 16) : fin du tutoriel ; la ville apparaît après cette phrase.");
                c.Replique(t, "tuto.retour.gachette", "aideGachette", "Le joueur appuie sur la gâchette (index) en visant la pièce au lieu du bouton du côté.");
                return c;
            }

            var dialogue = AssetDatabase.LoadAssetAtPath<Phase1Dialogue>(Phase1SceneBuilder.CheminRepliques);
            var style = AssetDatabase.LoadAssetAtPath<CarteSourceStyle>(CarteSourceBuilder.CheminStyle);

            if (dialogue != null)
            {
                var d = new SerializedObject(dialogue);
                c.objets.Add(d);
                c.NouvelleSection("PHASE 1 · ACCUEIL ET CONSIGNES", "Scène Olivini. Alex présente la ville et les quatre sources.");
                c.Liste(d, "accueil", "accueil", "Au début de la phase 1, Alex présente la ville");
                c.Replique(d, "consigne.poser_premiere_source", "consignePoserPremiere", "Juste après l'accueil : poser une première source sur un socle.");
                c.Replique(d, "consigne.lancer_premier_essai", "consigneTourner", "La première source est posée : appuyer sur le bouton pour tester.");
                c.Replique(d, "consigne.lancer_essai_suivant", "consigneTournerSuivant", "Essais suivants : version plus courte de la consigne précédente.");
                c.Replique(d, "consigne.ajouter_source", "consigneNouvelleSource", "Après une coupure ou un essai réussi : ajouter une nouvelle source.");

                c.NouvelleSection("PHASE 1 · COUPURE (RECAP PÉDAGOGIQUE)",
                    "Quand la ville manque d'électricité. Alex constate, puis explique la cause.\n" +
                    "Pour chaque cause : une phrase d'Alex et un libellé court affiché sur le tableau de bord (« bandeau »).\n" +
                    "La première cause de la liste qui correspond à la situation est choisie : l'ordre est fixé dans le jeu.");
                c.Replique(d, "coupure.constat", "constatCoupure", "Au moment de chaque coupure.");
                c.Replique(d, "coupure.lecon", "leconEquilibre", "Première coupure seulement : la leçon sur l'équilibre production / consommation.");
                SerializedProperty expl = d.FindProperty("explications");
                for (int i = 0; i < expl.arraySize; i++)
                {
                    string nom = expl.GetArrayElementAtIndex(i).FindPropertyRelative("nom").stringValue;
                    string cle = "explication." + Slug(string.IsNullOrEmpty(nom) ? (i + 1).ToString() : nom);
                    string quand = $"Coupure dont la cause est : {nom}.";
                    c.Replique(d, cle, $"explications.Array.data[{i}].replique", quand);
                    c.Texte(d, cle + ".bandeau", $"explications.Array.data[{i}].evenement", $"Libellé court sur le tableau de bord ({nom}).");
                }

                c.NouvelleSection("PHASE 1 · ESSAI RÉUSSI", "La ville a tenu toute la journée sans coupure.");
                c.Replique(d, "reussite.essai_tenu", "essaiTenu", "À la fin d'un essai sans coupure.");
                c.Replique(d, "reussite.avec_barrage", "reussiteAvecBarrage", "Essai réussi grâce au barrage (il reste de l'eau).");
                c.Replique(d, "reussite.sans_barrage", "reussiteSansBarrage", "Essai réussi sans le barrage.");
                c.ListeFixe(d, "sourcesRestantes",
                    new[] { "reussite.reste_1_source", "reussite.reste_2_sources", "reussite.reste_3_sources" },
                    new[] { "Il reste 1 source à essayer.", "Il reste 2 sources à essayer.", "Il reste 3 sources à essayer." });

                c.NouvelleSection("PHASE 1 · CONCLUSION (RECAP PÉDAGOGIQUE)", "Après le 4e essai, Alex tire la leçon de la phase.");
                c.Liste(d, "conclusion.reussie", "conclusionTient", "Conclusion si la ville a tenu avec les quatre sources");
                c.Liste(d, "conclusion.coupure", "conclusionCoupure", "Conclusion s'il y a eu une coupure avec les quatre sources");
                c.Liste(d, "conclusion.role_des_sources", "rolesDesSources", "Récapitulatif du rôle de chaque source, dit après la conclusion");

                c.NouvelleSection("PHASE 1 · USINE À CHARBON (RECAP PÉDAGOGIQUE)",
                    "Après le récapitulatif, le joueur pose lui-même l'usine à charbon sur le dernier socle libre.\nAlex présente une option pilotable et ses émissions.");
                c.Replique(d, "charbon.consigne", "consigneCharbon", "Après le récapitulatif : Alex demande de poser l'usine à charbon sur le dernier socle.");
                c.Liste(d, "charbon.explication", "explicationsCharbon", "L'usine à charbon vient d'être posée : Alex explique son rôle et ses émissions");

                c.NouvelleSection("PHASE 1 · ÉPILOGUE", "Environ 25 s, juste avant de passer à la suite du jeu.");
                c.Replique(d, "epilogue.intro", "epilogueIntro", "Début de l'épilogue.");
                c.Replique(d, "epilogue.interconnexion", "epilogueInterconnexion", "La ligne vers les pays voisins apparaît.");
                c.Replique(d, "epilogue.toits_solaires", "epilogueToitsSolaires", "Des panneaux solaires apparaissent sur les toits.");
                c.Replique(d, "epilogue.gaz", "epilogueGaz", "La centrale au gaz apparaît.");
                c.Replique(d, "epilogue.sortie", "epilogueSortie", "Dernière phrase de la phase 1.");

                c.NouvelleSection("PHASE 1 · AIDES", "Petits messages d'aide. Les « guide » s'affichent si le joueur ne fait rien pendant 15, 30 puis 45 secondes.");
                c.Replique(d, "aide.source_verrouillee", "aideSourceVerrouillee", "Le joueur veut prendre une autre source avant d'avoir testé la sienne.");
                c.Replique(d, "aide.source_fixee", "aideSourceFixee", "Le joueur essaie de retirer une source déjà posée.");
                c.Replique(d, "aide.emplacement_reserve", "aideEmplacementReserve",
                    "Le joueur lâche une source sur un emplacement réservé à une autre (ex. une éolienne sur l'eau, réservée au barrage).");
                c.Replique(d, "aide.source_reservee", "aideSourceReservee",
                    "Le joueur lâche une source qui a son propre emplacement ailleurs (ex. le barrage loin de l'eau).");
                c.Replique(d, "aide.bouton_indisponible", "aideMoletteIndisponible", "Le joueur appuie sur le bouton pendant une explication.");
                string[] paliers = { "15s", "30s", "45s" };
                string[] apres = { "après 15 s sans action", "après 30 s", "après 45 s" };
                c.ListeFixe(d, "guidePrendre", paliers.Select(p => "guide.prendre." + p).ToArray(), apres.Select(a => "Aide pour prendre une source, " + a + ".").ToArray());
                c.ListeFixe(d, "guidePoser", paliers.Select(p => "guide.poser." + p).ToArray(), apres.Select(a => "Aide pour poser la source sur un socle, " + a + ".").ToArray());
                c.ListeFixe(d, "guideTourner", paliers.Select(p => "guide.bouton." + p).ToArray(), apres.Select(a => "Aide pour appuyer sur le bouton, " + a + ".").ToArray());

                c.NouvelleSection("PHASE 1 · CARTES PÉDAGOGIQUES DES SOURCES (RECAP PÉDAGOGIQUE)",
                    "Grande carte qui explique une source, montrée après son essai.\n" +
                    "« stockage » : paragraphe en plus sur la réserve d'eau (laisser vide si la source n'en a pas).");
                SerializedProperty cartes = d.FindProperty("cartes");
                for (int i = 0; i < cartes.arraySize; i++)
                {
                    SerializedProperty carte = cartes.GetArrayElementAtIndex(i);
                    var source = (EnergySource)carte.FindPropertyRelative("source").intValue;
                    string nom = EnergySourceNames.Nom(source);
                    string cle = "carte." + Slug(source.ToString());
                    c.Texte(d, cle + ".titre", $"cartes.Array.data[{i}].titre", $"Titre de la carte « {nom} ».");
                    c.Texte(d, cle + ".texte", $"cartes.Array.data[{i}].texte", $"Texte de la carte « {nom} » (plusieurs lignes possibles).");
                    c.Texte(d, cle + ".stockage", $"cartes.Array.data[{i}].texteStockage", $"Paragraphe « stockage » de la carte « {nom} » (vide = aucun).");
                }
            }

            if (style != null)
            {
                var s = new SerializedObject(style);
                c.objets.Add(s);
                c.NouvelleSection("PHASE 1 · CARTES AU SURVOL", "Petite carte de statistiques qui apparaît quand le joueur vise une source. Titre affiché en majuscules.");
                SerializedProperty sources = s.FindProperty("sources");
                for (int i = 0; i < sources.arraySize; i++)
                {
                    var source = (EnergySource)sources.GetArrayElementAtIndex(i).FindPropertyRelative("source").intValue;
                    c.Texte(s, "survol." + Slug(source.ToString()) + ".titre", $"sources.Array.data[{i}].titre",
                            $"Titre de la carte au survol de « {EnergySourceNames.Nom(source)} » (vide = nom par défaut).");
                }
            }
            return c;
        }

        // ================================================================== ecriture du fichier

        const string Entete =
@"#####################################################################################
#
#   TEXTES DU JEU VULG'ELEC
#   Dialogues, consignes et récaps pédagogiques de cette étape.
#
#   COMMENT MODIFIER UN TEXTE
#   1. Changez le texte SOUS une ligne entre crochets, par exemple :
#          [accueil.1]
#          Voici notre ville. Elle a besoin d'électricité, le jour comme la nuit.
#   2. Enregistrez le fichier (encodage UTF-8, celui par défaut du Bloc-notes).
#   3. Revenez dans Unity : les textes sont appliqués au jeu tout seuls.
#      Un message dans la Console (et une fenêtre en cas de problème) dit ce qui a changé.
#   4. Pour le casque, refaites un build du jeu comme d'habitude.
#
#   À RESPECTER
#   - Ne modifiez pas les lignes entre crochets [ ] : elles relient le texte au jeu.
#   - Les lignes qui commencent par # sont des notes (comme celle-ci) : le jeu les ignore.
#     Un texte ne doit donc pas commencer par # ni par [.
#   - Un texte peut tenir sur plusieurs lignes : le retour à la ligne s'affiche tel quel.
#   - Les lignes vides entre deux blocs ne comptent pas.
#   - Gardez des phrases courtes (15 mots maximum) : elles sont lues en réalité virtuelle.
#   - Mise en forme possible : <b>gras</b>, CO<sub>2</sub> (chiffre en indice).
#   - Laisser un texte vide = la phrase n'est pas dite.
#
#   LISTES OÙ L'ON PEUT AJOUTER OU ENLEVER DES PHRASES
#   Signalées par « Liste modifiable ». Ajoutez un bloc avec le numéro suivant
#   (par exemple [accueil.4]) ou supprimez un bloc entier. Les phrases sont dites dans l'ordre des numéros.
#   Ailleurs, n'ajoutez pas de nouvelles clés : le jeu ne saurait pas quand les dire.
#
#   VOIX D'ALEX
#   Une phrase modifiée perd sa voix enregistrée : elle n'est plus dite (seulement écrite si les
#   sous-titres de debug sont cochés dans l'Inspector de l'Narrateur),
#   pour qu'Alex ne dise pas l'ancienne phrase. Pour la phase 1, régénérez la voix avec
#   le menu Vulg'elec > Phase 1 > Voix d'Alex (les phrases sans voix y sont listées).
#
#   EN CAS D'ERREUR
#   Menu Vulg'elec > Textes du jeu > Recréer les fichiers depuis le jeu : remet ce fichier
#   à jour avec les textes actuellement dans le jeu.
#
#####################################################################################
";

        static string Generer(Etape etape, out Dictionary<string, string> valeurs)
        {
            valeurs = new Dictionary<string, string>();
            var b = new StringBuilder(Entete.Replace("TEXTES DU JEU VULG'ELEC",
                etape == Etape.Tutoriel ? "TEXTES DU TUTORIEL" : "TEXTES DE LA PHASE 1"));
            foreach (Section s in Construire(etape).sections)
            {
                b.Append("\n\n=====================================================================================\n");
                b.Append("=== ").Append(s.titre).Append('\n');
                b.Append("=====================================================================================\n");
                if (!string.IsNullOrEmpty(s.explication))
                    foreach (string l in s.explication.Split('\n')) b.Append("# ").Append(l).Append('\n');
                foreach (ListeLibre l in s.listes)
                    b.Append("# Liste modifiable : [").Append(l.prefixe).Append(".1], [").Append(l.prefixe).Append(".2]… (ajoutez ou enlevez des blocs).\n");
                foreach (Entree e in s.entrees)
                {
                    string texte = Lire(e);
                    valeurs[e.cle] = texte;
                    b.Append("\n# Quand : ").Append(e.quand).Append('\n');
                    b.Append('[').Append(e.cle).Append("]\n");
                    if (texte.Length > 0) b.Append(texte).Append('\n');
                    if (e.genre == Genre.Replique)
                    {
                        string pron = e.so.FindProperty(e.chemin + ".textePrononce").stringValue;
                        if (!string.IsNullOrWhiteSpace(pron))
                        {
                            valeurs[e.cle + ".prononciation"] = pron.Trim();
                            b.Append("# Prononciation pour la voix de synthèse (si elle diffère du texte affiché) :\n");
                            b.Append('[').Append(e.cle).Append(".prononciation]\n").Append(pron.Trim()).Append('\n');
                        }
                    }
                }
            }
            return b.ToString();
        }

        static string Lire(Entree e)
        {
            string chemin = e.genre == Genre.Replique ? e.chemin + ".texte" : e.chemin;
            return Normaliser(e.so.FindProperty(chemin).stringValue);
        }

        static string Normaliser(string s) => (s ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();

        static void EnregistrerReference(Etape etape, string contenu)
        {
            string reference = CheminReference(etape);
            Directory.CreateDirectory(Path.GetDirectoryName(reference));
            File.WriteAllText(reference, contenu, new UTF8Encoding(false));
        }

        // ================================================================== lecture du fichier

        static readonly Regex LigneCle = new Regex(@"^\s*\[\s*([^\[\]]+?)\s*\]\s*$");

        /// <summary>Cle -> texte. Erreurs : cles en double, texte place avant toute cle.</summary>
        static Dictionary<string, string> Analyser(string contenu, List<string> problemes, List<string> ordre = null)
        {
            var r = new Dictionary<string, string>();
            string cle = null;
            var lignes = new List<string>();
            void Fermer()
            {
                if (cle == null) return;
                if (r.ContainsKey(cle)) problemes?.Add($"La clé [{cle}] apparaît deux fois : seul le dernier bloc est gardé.");
                r[cle] = string.Join("\n", lignes.Select(l => l.TrimEnd())).Trim('\n', ' ', '\t');
                ordre?.Add(cle);
                cle = null;
                lignes.Clear();
            }
            int n = 0;
            foreach (string brute in Normaliser(contenu).Split('\n'))
            {
                n++;
                if (brute.StartsWith("===")) { Fermer(); continue; }
                if (brute.TrimStart().StartsWith("#")) continue;
                Match m = LigneCle.Match(brute);
                if (m.Success) { Fermer(); cle = m.Groups[1].Value.Trim(); continue; }
                if (cle == null)
                {
                    if (brute.Trim().Length > 0) problemes?.Add($"Ligne {n} : texte hors d'un bloc (ajoutez une clé [ ] au-dessus ou un # devant) : « {Court(brute)} »");
                    continue;
                }
                lignes.Add(brute);
            }
            Fermer();
            return r;
        }

        static string Court(string s) => s.Length > 60 ? s.Substring(0, 57).Trim() + "…" : s.Trim();

        // ================================================================== application au jeu

        class Bilan
        {
            public readonly List<string> modifies = new List<string>();
            public readonly List<string> voixRetirees = new List<string>();
            public readonly List<string> problemes = new List<string>();
            public readonly List<string> divergences = new List<string>();
        }

        /// <summary>Applique au jeu les textes changes dans le fichier depuis la derniere synchronisation.</summary>
        static Bilan Appliquer(Etape etape, string contenu)
        {
            var bilan = new Bilan();
            Dictionary<string, string> fichier = Analyser(contenu, bilan.problemes);
            string cheminReference = CheminReference(etape);
            Dictionary<string, string> reference = File.Exists(cheminReference)
                ? Analyser(File.ReadAllText(cheminReference), null) : new Dictionary<string, string>();
            Catalogue c = Construire(etape);
            var connues = new HashSet<string>();
            var touches = new HashSet<SerializedObject>();

            // Listes modifiables : on ajuste d'abord le nombre de phrases.
            foreach (Section s in c.sections)
            foreach (ListeLibre l in s.listes)
            {
                var indices = fichier.Keys.Select(k => Indice(k, l.prefixe)).Where(i => i > 0).OrderBy(i => i).ToList();
                var refIndices = reference.Keys.Select(k => Indice(k, l.prefixe)).Where(i => i > 0).OrderBy(i => i).ToList();
                SerializedProperty tab = l.so.FindProperty(l.chemin);
                // Seulement si la liste a change de forme dans le fichier (sinon une liste allongee dans l'Inspector est gardee).
                bool formeChangee = reference.Count == 0 || tab.arraySize == 0 ? indices.Count != tab.arraySize : !indices.SequenceEqual(refIndices);
                if (indices.Count > 0) connues.UnionWith(indices.Select(i => $"{l.prefixe}.{i}"));
                if (!formeChangee || indices.Count == 0) continue;
                var anciens = Enumerable.Range(0, tab.arraySize).ToDictionary(i => i + 1, i => tab.GetArrayElementAtIndex(i).FindPropertyRelative("texte").stringValue);
                var voix = Enumerable.Range(0, tab.arraySize).ToDictionary(i => i + 1, i => tab.GetArrayElementAtIndex(i).FindPropertyRelative("voix").objectReferenceValue);
                tab.arraySize = indices.Count;
                for (int j = 0; j < indices.Count; j++)
                {
                    SerializedProperty el = tab.GetArrayElementAtIndex(j);
                    string texte = fichier[$"{l.prefixe}.{indices[j]}"];
                    // La voix suit sa phrase si elle n'a pas change (et elle est retiree sinon).
                    Object v = anciens.FirstOrDefault(a => Normaliser(a.Value) == texte).Key is int k && k > 0 ? voix[k] : null;
                    if (Normaliser(el.FindPropertyRelative("texte").stringValue) != texte || el.FindPropertyRelative("voix").objectReferenceValue != v)
                    {
                        if (el.FindPropertyRelative("voix").objectReferenceValue != null && v == null) bilan.voixRetirees.Add($"{l.prefixe}.{j + 1}");
                        el.FindPropertyRelative("texte").stringValue = texte;
                        el.FindPropertyRelative("voix").objectReferenceValue = v;
                        el.FindPropertyRelative("textePrononce").stringValue = "";
                    }
                }
                bilan.modifies.Add($"{l.prefixe} : {indices.Count} phrase(s)");
                touches.Add(l.so);
                l.so.ApplyModifiedPropertiesWithoutUndo();
            }
            // Les listes ont peut-etre change de taille : catalogue relu.
            if (touches.Count > 0) c = Construire(etape);

            foreach (Section s in c.sections)
            foreach (Entree e in s.entrees)
            {
                connues.Add(e.cle);
                connues.Add(e.cle + ".prononciation");
                string actuel = Lire(e);
                if (!fichier.TryGetValue(e.cle, out string nouveau))
                {
                    if (e.listeLibre == null) bilan.problemes.Add($"Bloc [{e.cle}] absent du fichier : le texte actuel du jeu est gardé.");
                    continue;
                }
                bool changeDansFichier = !reference.TryGetValue(e.cle, out string avant) || avant != nouveau;
                // Texte vide dans le jeu (asset neuf) : le fichier le complete, c'est la seule copie des textes.
                if (nouveau != actuel && (changeDansFichier || actuel.Length == 0))
                {
                    string chemin = e.genre == Genre.Replique ? e.chemin + ".texte" : e.chemin;
                    e.so.FindProperty(chemin).stringValue = nouveau;
                    bilan.modifies.Add($"[{e.cle}] « {Court(nouveau)} »");
                    if (e.genre == Genre.Replique)
                    {
                        SerializedProperty v = e.so.FindProperty(e.chemin + ".voix");
                        if (v.objectReferenceValue != null) { v.objectReferenceValue = null; bilan.voixRetirees.Add(e.cle); }
                        if (!fichier.ContainsKey(e.cle + ".prononciation")) e.so.FindProperty(e.chemin + ".textePrononce").stringValue = "";
                    }
                    touches.Add(e.so);
                }
                else if (nouveau != actuel) bilan.divergences.Add(e.cle);

                if (e.genre == Genre.Replique && fichier.TryGetValue(e.cle + ".prononciation", out string pron))
                {
                    SerializedProperty p = e.so.FindProperty(e.chemin + ".textePrononce");
                    if (Normaliser(p.stringValue) != pron) { p.stringValue = pron; touches.Add(e.so); bilan.modifies.Add($"[{e.cle}.prononciation]"); }
                }
            }

            foreach (string cle in fichier.Keys.Where(k => !connues.Contains(k)))
                bilan.problemes.Add($"Clé inconnue [{cle}] : ignorée (vérifiez l'orthographe, ou ajoutez la phrase dans une « Liste modifiable »).");

            foreach (SerializedObject so in touches)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(so.targetObject);
                AssetDatabase.SaveAssetIfDirty(so.targetObject);
            }
            EnregistrerReference(etape, contenu);
            return bilan;
        }

        static int Indice(string cle, string prefixe)
        {
            if (!cle.StartsWith(prefixe + ".")) return -1;
            return int.TryParse(cle.Substring(prefixe.Length + 1), out int i) && i > 0 ? i : -1;
        }

        static string Slug(string s)
        {
            string d = s.Normalize(NormalizationForm.FormD);
            var b = new StringBuilder();
            foreach (char ch in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                b.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '_');
            }
            return Regex.Replace(b.ToString(), "_+", "_").Trim('_');
        }

        // ================================================================== commandes

        [MenuItem(Menu + "Ouvrir les textes du tutoriel", priority = 0)]
        public static void OuvrirTutoriel() => Ouvrir(Etape.Tutoriel);

        [MenuItem(Menu + "Ouvrir les textes de la phase 1", priority = 1)]
        public static void OuvrirPhase1() => Ouvrir(Etape.Phase1);

        static void Ouvrir(Etape etape)
        {
            string chemin = Chemin(etape);
            if (!File.Exists(chemin)) Recreer(etape, false);
            EditorUtility.OpenWithDefaultApp(Path.GetFullPath(chemin));
        }

        [MenuItem(Menu + "Appliquer les fichiers au jeu", priority = 2)]
        public static void AppliquerMenu()
        {
            AppliquerFichier(Etape.Tutoriel, true);
            AppliquerFichier(Etape.Phase1, true);
        }

        [MenuItem(Menu + "Recréer les fichiers depuis le jeu", priority = 20)]
        public static void RecreerMenu()
        {
            if (!EditorUtility.DisplayDialog("Textes du jeu",
                    "Remplacer les fichiers par les textes actuellement dans le jeu ?\n"+
                    "Les modifications en attente dans les fichiers seront perdues.", "Remplacer", "Annuler")) return;
            Recreer(Etape.Tutoriel, true);
            Recreer(Etape.Phase1, true);
        }

        static void Recreer(Etape etape, bool message)
        {
            string chemin = Chemin(etape);
            string contenu = Generer(etape, out Dictionary<string, string> valeurs);
            File.WriteAllText(chemin, contenu, new UTF8Encoding(true));
            EnregistrerReference(etape, contenu);
            AssetDatabase.ImportAsset(chemin);
            if (message) Debug.Log($"[Textes du jeu] Fichier recréé : {chemin} ({valeurs.Count} textes).");
        }

        static void AppliquerFichier(Etape etape, bool fenetre)
        {
            string chemin = Chemin(etape);
            if (!File.Exists(chemin))
            {
                Debug.LogWarning($"[Textes du jeu] {chemin} introuvable. Ouvrir les textes de cette étape depuis le menu Vulg'elec.");
                return;
            }
            Bilan b = Appliquer(etape, File.ReadAllText(chemin));
            var m = new StringBuilder();
            m.Append(b.modifies.Count == 0 ? "Aucun texte modifié." : $"{b.modifies.Count} texte(s) appliqué(s) au jeu :\n- " + string.Join("\n- ", b.modifies));
            if (b.voixRetirees.Count > 0)
                m.Append($"\n\nVoix retirée (sous-titre seul, à régénérer) : {string.Join(", ", b.voixRetirees)}");
            if (b.divergences.Count > 0)
                m.Append($"\n\nTextes différents dans le jeu (modifiés dans Unity, pas dans le fichier) : {string.Join(", ", b.divergences)}." +
                         "\nLe jeu garde sa version ; « Recréer les fichiers depuis le jeu » met le fichier à jour.");
            if (b.problemes.Count > 0) m.Append("\n\nÀ vérifier :\n- " + string.Join("\n- ", b.problemes));
            string texte = m.ToString();
            if (b.problemes.Count > 0) Debug.LogWarning("[Textes du jeu] " + texte);
            else Debug.Log("[Textes du jeu] " + texte);
            if (!Application.isBatchMode && (fenetre || b.problemes.Count > 0))
                EditorUtility.DisplayDialog("Textes du jeu", texte.Length > 1500 ? texte.Substring(0, 1500) + "\n…(suite dans la Console)" : texte, "OK");
        }

        /// <summary>Import automatique : le fichier vient d'etre enregistre (ou importe) par Unity.</summary>
        class Surveillance : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] importes, string[] supprimes, string[] deplaces, string[] anciens)
            {
                // Les changements des assets sont appliqués après la fin de l’import.
                if (importes.Contains(CheminTutoriel) || deplaces.Contains(CheminTutoriel))
                    EditorApplication.delayCall += () => AppliquerFichier(Etape.Tutoriel, false);
                if (importes.Contains(CheminPhase1) || deplaces.Contains(CheminPhase1))
                    EditorApplication.delayCall += () => AppliquerFichier(Etape.Phase1, false);
            }
        }

        /// <summary>
        /// Complete les textes vides du jeu (asset neuf) a partir du fichier, sans fenetre ni message s'il n'y a rien a faire.
        /// Utilise par les outils qui recreent un asset de textes.
        /// </summary>
        public static void CompleterDepuisFichier(Etape etape)
        {
            string chemin = Chemin(etape);
            if (!File.Exists(chemin)) return;
            Bilan b = Appliquer(etape, File.ReadAllText(chemin));
            if (b.modifies.Count > 0) Debug.Log($"[Textes du jeu] {b.modifies.Count} texte(s) complété(s) depuis {chemin}.");
        }
    }
}
#endif
