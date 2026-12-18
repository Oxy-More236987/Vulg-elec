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

        [Header("Usine a charbon (posee par le joueur avant l'epilogue)")]
        [Tooltip("Alex demande au joueur de poser lui-meme l'usine a charbon sur le dernier socle.")]
        public Replique consigneCharbon;
        [Tooltip("Une fois l'usine posee : pourquoi on la garde malgre sa pollution.")]
        public List<Replique> explicationsCharbon = new List<Replique>();

        [Header("Epilogue (~25 s)")]
        public Replique epilogueIntro;
        public Replique epilogueInterconnexion;
        public Replique epilogueToitsSolaires;
        public Replique epilogueGaz;
        public Replique epilogueSortie;

        [Header("Aides courtes (une seule fois par type de geste)")]
        public Replique aideSourceVerrouillee;
        public Replique aideSourceFixee;
        [Tooltip("Source relachee sur un socle reserve a une autre source (ex. le socle de la riviere, reserve au barrage).")]
        public Replique aideEmplacementReserve;
        [Tooltip("Source qui a son propre emplacement (ex. le barrage) relachee sur un autre socle.")]
        public Replique aideSourceReservee;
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

        /// <summary>
        /// Structure d'un asset neuf : regles d'explication (ordre et causes), cartes par source, durees de l'epilogue.
        /// Aucun texte ici : ils viennent de Assets/Contenu/TEXTES_DU_JEU.txt (outil TextesDuJeu), pour ne pas les dupliquer.
        /// </summary>
        public void AppliquerStructureReference()
        {
            explications = new List<RegleExplication>
            {
                Regle("Lac vide", DeficitCause.LacEpuise),
                Regle("Midi, barrage à fond", DeficitCause.DesLeLancement | DeficitCause.DebitMaxAtteint),
                Regle("Midi, puissance max", DeficitCause.DesLeLancement),
                Regle("Nuit, vent faible, barrage à fond", DeficitCause.Nuit | DeficitCause.VentFaible | DeficitCause.DebitMaxAtteint),
                Regle("Nuit et vent faible", DeficitCause.Nuit | DeficitCause.VentFaible),
                Regle("Vent faible, barrage à fond", DeficitCause.VentFaible | DeficitCause.DebitMaxAtteint),
                Regle("Soleil et vent faibles, demande en hausse", DeficitCause.SoleilEnBaisse | DeficitCause.VentFaible | DeficitCause.DemandeEnHausse),
                Regle("Soleil et vent faibles", DeficitCause.SoleilEnBaisse | DeficitCause.VentFaible),
                Regle("Soleil en baisse, barrage à fond", DeficitCause.SoleilEnBaisse | DeficitCause.DebitMaxAtteint),
                Regle("Soleil en baisse, demande en hausse", DeficitCause.SoleilEnBaisse | DeficitCause.DemandeEnHausse),
                Regle("Soleil en baisse", DeficitCause.SoleilEnBaisse),
                Regle("Vent faible, demande en hausse", DeficitCause.VentFaible | DeficitCause.DemandeEnHausse),
                Regle("Vent faible", DeficitCause.VentFaible),
                Regle("Nuit", DeficitCause.Nuit),
                Regle("Barrage à fond", DeficitCause.DebitMaxAtteint),
                Regle("Demande en hausse", DeficitCause.DemandeEnHausse),
                Regle("Générique", DeficitCause.Aucune),
            };
            sourcesRestantes = new List<Replique> { new Replique(), new Replique(), new Replique() };
            guidePrendre = new List<Replique> { new Replique(), new Replique(), new Replique() };
            guidePoser = new List<Replique> { new Replique(), new Replique(), new Replique() };
            guideTourner = new List<Replique> { new Replique(), new Replique(), new Replique() };
            epilogueIntro = new Replique("", 5f);
            epilogueInterconnexion = new Replique("", 5.5f);
            epilogueToitsSolaires = new Replique("", 5f);
            epilogueGaz = new Replique("", 5.5f);
            epilogueSortie = new Replique("", 4f);
            cartes = new List<CarteSource>
            {
                new CarteSource { source = EnergySource.Nucleaire },
                new CarteSource { source = EnergySource.Hydraulique },
                new CarteSource { source = EnergySource.Solaire },
                new CarteSource { source = EnergySource.Eolien },
            };
        }

        static RegleExplication Regle(string nom, DeficitCause causes) =>
            new RegleExplication { nom = nom, causesRequises = causes, replique = new Replique() };
    }
}
