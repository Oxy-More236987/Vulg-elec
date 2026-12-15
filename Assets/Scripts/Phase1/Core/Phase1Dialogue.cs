using System;
using System.Collections.Generic;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>Une replique d'Alex : sous-titre, voix optionnelle, duree de lecture si pas de voix.</summary>
    [Serializable]
    public class Replique
    {
        [TextArea(1, 3)] public string texte;
        [Tooltip("Voix optionnelle. Sans voix, le sous-titre reste affiche pendant la duree ci-dessous.")]
        public AudioClip voix;
        [Tooltip("Duree d'affichage sans voix (secondes). 0 = duree calculee selon la longueur du texte.")]
        [Min(0f)] public float duree;
        [Tooltip("Texte lu par la voix de synthese s'il differe du sous-titre (prononciation : « J1 » -> « jour un »). Vide = le sous-titre.")]
        [TextArea(1, 3)] public string textePrononce;

        /// <summary>Texte envoye a la synthese vocale.</summary>
        public string TexteParle => string.IsNullOrWhiteSpace(textePrononce) ? texte : textePrononce;

        public Replique() { }
        public Replique(string texte, float duree = 0f)
        {
            this.texte = texte;
            this.duree = duree;
        }

        public bool EstVide => string.IsNullOrWhiteSpace(texte) && voix == null;
    }

    /// <summary>Explication d'une coupure, choisie si toutes les causes requises ont ete observees.</summary>
    [Serializable]
    public class RegleExplication
    {
        [Tooltip("Nom lisible pour s'y retrouver dans l'Inspector.")]
        public string nom;
        [Tooltip("Causes qui doivent toutes avoir ete observees. Aucune = regle generique (toujours vraie).")]
        public DeficitCause causesRequises;
        [Tooltip("Libelle court de l'evenement affiche au moment de la coupure.")]
        public string evenement;
        public Replique replique;
    }

    /// <summary>Carte pedagogique d'une source.</summary>
    [Serializable]
    public class CarteSource
    {
        public EnergySource source;
        public string titre;
        [TextArea(2, 5)] public string texte;
        [Tooltip("Paragraphe sur le stockage, omis si Alex vient deja d'expliquer que le lac s'est vide.")]
        [TextArea(1, 4)] public string texteStockage;
        public Sprite illustration;
    }

    /// <summary>
    /// Textes de la phase 1 (sous-titres d'Alex, explications, cartes). Tout est editable dans l'Inspector.
    /// Regle d'ecriture : phrases francaises de 15 mots maximum.
    /// </summary>
    [CreateAssetMenu(menuName = "Vulg'elec/Phase 1/Repliques et cartes", fileName = "Phase1_Repliques")]
    public class Phase1Dialogue : ScriptableObject
    {
        [Header("Accueil et consignes")]
        public List<Replique> accueil = new List<Replique>();
        public Replique consignePoserPremiere;
        public Replique consigneTourner;
        [Tooltip("Consigne plus courte pour les essais suivants.")]
        public Replique consigneTournerSuivant;
        public Replique consigneNouvelleSource;

        [Header("Coupure")]
        public Replique constatCoupure;
        [Tooltip("Lecon jouee a la premiere coupure seulement.")]
        public Replique leconEquilibre;
        [Tooltip("Regles evaluees dans l'ordre ; la premiere dont les causes ont toutes ete observees est jouee.")]
        public List<RegleExplication> explications = new List<RegleExplication>();

        [Header("Essai sans coupure (il reste des sources)")]
        public Replique essaiTenu;
        public Replique reussiteAvecBarrage;
        public Replique reussiteSansBarrage;
        [Tooltip("Index 0 = il reste 1 source, 1 = 2 sources, 2 = 3 sources.")]
        public List<Replique> sourcesRestantes = new List<Replique>();

        [Header("Conclusion apres le 4e essai")]
        public List<Replique> conclusionTient = new List<Replique>();
        public List<Replique> conclusionCoupure = new List<Replique>();
        public List<Replique> rolesDesSources = new List<Replique>();

        [Header("Epilogue (~25 s)")]
        public Replique epilogueIntro;
        public Replique epilogueInterconnexion;
        public Replique epilogueToitsSolaires;
        public Replique epilogueGaz;
        public Replique epilogueSortie;

        [Header("Aides courtes (une seule fois par type de geste)")]
        public Replique aideSourceVerrouillee;
        public Replique aideSourceFixee;
        public Replique aideMoletteIndisponible;
        [Tooltip("Paliers du guide : index 0 = 15 s, 1 = 30 s, 2 = 45 s, pour l'action « prendre ».")]
        public List<Replique> guidePrendre = new List<Replique>();
        public List<Replique> guidePoser = new List<Replique>();
        public List<Replique> guideTourner = new List<Replique>();

        [Header("Cartes pedagogiques")]
        public List<CarteSource> cartes = new List<CarteSource>();

        public CarteSource Carte(EnergySource source)
        {
            foreach (CarteSource c in cartes) if (c != null && c.source == source) return c;
            return null;
        }

        public RegleExplication Explication(DeficitCause causes)
        {
            foreach (RegleExplication r in explications)
                if (r != null && (causes & r.causesRequises) == r.causesRequises) return r;
            return null;
        }

        /// <summary>Remplit l'asset avec les textes de reference.</summary>
        [ContextMenu("Restaurer les textes de reference")]
        public void AppliquerTextesReference()
        {
            accueil = new List<Replique>
            {
                new Replique("Voici notre ville. Elle a besoin d'électricité, le jour comme la nuit."),
                new Replique("Ces quatre sources peuvent l'alimenter. Testons-les une par une."),
                new Replique("À chaque essai, tu ajoutes une source aux précédentes."),
            };
            consignePoserPremiere = new Replique("Prends une source et pose-la sur un socle.");
            consigneTourner = new Replique("Elle est branchée ! Tourne la molette d'un quart de tour pour tester.");
            consigneTournerSuivant = new Replique("Nouveau mix branché ! Tourne la molette pour le tester.");
            consigneNouvelleSource = new Replique("On recommence. Ajoute une nouvelle source sur un socle libre.");

            constatCoupure = new Replique("Coupure ! La ville consomme plus que ce que tes sources produisent.");
            leconEquilibre = new Replique("Production et consommation doivent être égales à chaque instant, sinon c'est la coupure.");

            explications = new List<RegleExplication>
            {
                Regle("Lac vide", DeficitCause.LacEpuise, "Le lac du barrage est vide",
                    "Le lac s'est vidé : le barrage ne peut plus compléter la production."),
                Regle("Midi, barrage à fond", DeficitCause.DesLeLancement | DeficitCause.DebitMaxAtteint, "Demande trop forte dès midi",
                    "Même avec le barrage à plein débit, ça ne suffit pas dès midi."),
                Regle("Midi, puissance max", DeficitCause.DesLeLancement, "Demande trop forte dès midi",
                    "Même à pleine puissance, ce mix ne couvre pas la demande de midi."),
                Regle("Nuit, vent faible, barrage à fond", DeficitCause.Nuit | DeficitCause.VentFaible | DeficitCause.DebitMaxAtteint, "Nuit sans vent",
                    "La nuit, sans soleil et presque sans vent, le barrage ne suffit plus."),
                Regle("Nuit et vent faible", DeficitCause.Nuit | DeficitCause.VentFaible, "Nuit sans vent",
                    "La nuit, pas de soleil, et le vent est presque tombé."),
                Regle("Vent faible, barrage à fond", DeficitCause.VentFaible | DeficitCause.DebitMaxAtteint, "Le vent est tombé",
                    "Le vent est tombé, et le barrage déjà au maximum ne compense pas."),
                Regle("Soleil et vent faibles, demande en hausse", DeficitCause.SoleilEnBaisse | DeficitCause.VentFaible | DeficitCause.DemandeEnHausse, "Peu de soleil, peu de vent",
                    "Le soleil baisse, le vent est faible, et la demande monte."),
                Regle("Soleil et vent faibles", DeficitCause.SoleilEnBaisse | DeficitCause.VentFaible, "Peu de soleil, peu de vent",
                    "Le soleil baisse et le vent est faible : la production ne suit plus."),
                Regle("Soleil en baisse, barrage à fond", DeficitCause.SoleilEnBaisse | DeficitCause.DebitMaxAtteint, "Le soleil baisse",
                    "Le soleil baisse et le barrage est déjà au maximum de son débit."),
                Regle("Soleil en baisse, demande en hausse", DeficitCause.SoleilEnBaisse | DeficitCause.DemandeEnHausse, "Le soleil baisse",
                    "Le soleil baisse juste quand la ville consomme de plus en plus."),
                Regle("Soleil en baisse", DeficitCause.SoleilEnBaisse, "Le soleil baisse",
                    "Le soleil baisse et ne produit plus assez pour la ville."),
                Regle("Vent faible, demande en hausse", DeficitCause.VentFaible | DeficitCause.DemandeEnHausse, "Vent faible",
                    "Le vent est faible et la demande monte : la production ne suit plus."),
                Regle("Vent faible", DeficitCause.VentFaible, "Le vent est tombé",
                    "Le vent est presque tombé : les éoliennes ne produisent plus assez."),
                Regle("Nuit", DeficitCause.Nuit, "La nuit tombe",
                    "La nuit, les panneaux solaires ne produisent plus rien."),
                Regle("Barrage à fond", DeficitCause.DebitMaxAtteint, "Barrage au maximum",
                    "Le barrage est à son débit maximal et ne peut pas compenser plus."),
                Regle("Demande en hausse", DeficitCause.DemandeEnHausse, "La demande augmente",
                    "La demande monte plus vite que ce que ce mix peut produire."),
                Regle("Générique", DeficitCause.Aucune, "Production insuffisante",
                    "À ce moment-là, ce mix ne produisait pas assez pour la ville."),
            };

            essaiTenu = new Replique("Bravo, la ville a tenu jusqu'au bout, sans aucune coupure !");
            reussiteAvecBarrage = new Replique("Le barrage a comblé chaque manque, et il reste de l'eau dans le lac.");
            reussiteSansBarrage = new Replique("Ce mix a suivi la demande de la ville à chaque instant.");
            sourcesRestantes = new List<Replique>
            {
                new Replique("Il reste une source : pose-la pour voir ce qu'elle change."),
                new Replique("Il reste deux sources : pose-les une par une pour voir ce qu'elles changent."),
                new Replique("Il reste trois sources : essaie-les aussi, une par une."),
            };

            conclusionTient = new List<Replique>
            {
                new Replique("Avec les quatre sources, la ville a tenu : elles se complètent."),
            };
            conclusionCoupure = new List<Replique>
            {
                new Replique("Même avec les quatre sources, il y a eu une coupure cette fois."),
                new Replique("Un mix varié aide, mais il faut assez de puissance au bon moment."),
            };
            rolesDesSources = new List<Replique>
            {
                new Replique("Le nucléaire produit en continu, le barrage comble les creux à la demande."),
                new Replique("Le soleil et le vent produisent beaucoup, mais seulement quand la météo le permet."),
                new Replique("Mélanger les sources, c'est plus sûr que de compter sur une seule."),
            };

            epilogueIntro = new Replique("Dans la réalité, le réseau ne s'arrête pas aux limites de la ville.", 5f);
            epilogueInterconnexion = new Replique("Les lignes d'interconnexion échangent de l'électricité avec les voisins, dans les deux sens.", 5.5f);
            epilogueToitsSolaires = new Replique("Des panneaux sur les toits peuvent aussi renvoyer leur surplus sur le réseau.", 5f);
            epilogueGaz = new Replique("Une centrale au gaz démarre vite en appoint, mais elle émet du CO<sub>2</sub>.", 5.5f);
            epilogueSortie = new Replique("Prochaine étape : acheminer cette électricité jusqu'aux maisons !", 4f);

            aideSourceVerrouillee = new Replique("Une source à la fois ! Teste d'abord celle que tu viens de poser.");
            aideSourceFixee = new Replique("Cette source reste branchée : on garde les sources déjà posées.");
            aideMoletteIndisponible = new Replique("Attends la fin de l'explication avant de tourner la molette.");
            guidePrendre = new List<Replique>
            {
                new Replique("Approche ta main d'une source et serre la gâchette latérale."),
                new Replique("Les sources sont sur la table, à côté de la maquette."),
                new Replique("Choisis n'importe quelle source : il n'y a pas de mauvais ordre."),
            };
            guidePoser = new List<Replique>
            {
                new Replique("Approche la source d'un socle lumineux, puis lâche-la."),
                new Replique("Lâche la source tout près d'un socle : elle s'y fixe toute seule."),
                new Replique("Les socles libres brillent sur la maquette."),
            };
            guideTourner = new List<Replique>
            {
                new Replique("Attrape la molette lumineuse et tourne-la d'un quart de tour."),
                new Replique("La molette est juste devant toi : saisis-la et tourne ton poignet."),
                new Replique("Tourne la molette jusqu'au bout pour lancer la journée."),
            };

            cartes = new List<CarteSource>
            {
                new CarteSource
                {
                    source = EnergySource.Nucleaire, titre = "Centrale nucléaire",
                    texte = "Elle produit beaucoup et en continu, de jour comme de nuit, quelle que soit la météo.\nSa puissance ne peut pas grimper d'un coup pour suivre un pic de demande.",
                },
                new CarteSource
                {
                    source = EnergySource.Hydraulique, titre = "Barrage hydraulique",
                    texte = "L'eau du lac fait tourner des turbines.\nOn peut le démarrer très vite pour combler un manque.",
                    texteStockage = "Le lac est une réserve : une fois vidé, il faut attendre qu'il se remplisse.",
                },
                new CarteSource
                {
                    source = EnergySource.Solaire, titre = "Parc solaire",
                    texte = "Les panneaux produisent le jour seulement, surtout vers midi.\nSous un ciel couvert, ils produisent beaucoup moins.",
                },
                new CarteSource
                {
                    source = EnergySource.Eolien, titre = "Parc éolien",
                    texte = "Les éoliennes produisent quand le vent souffle, de jour comme de nuit.\nSans vent, plus de production.",
                },
            };
        }

        static RegleExplication Regle(string nom, DeficitCause causes, string evenement, string texte)
        {
            return new RegleExplication { nom = nom, causesRequises = causes, evenement = evenement, replique = new Replique(texte) };
        }
    }
}
