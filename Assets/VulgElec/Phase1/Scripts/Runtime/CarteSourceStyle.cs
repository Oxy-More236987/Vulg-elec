using TMPro;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Contenu et style des cartes de source (fiche au survol) : fond, cadre, medaillon, police, criteres notes
    /// (eclair, onde, feuille) et, pour chaque source, titre, couleur, symbole et notes.
    /// Tout se regle dans cet asset, sans toucher au prefab, et s'applique en direct (y compris en Play Mode) :
    /// la carte affichee se redessine des qu'une valeur change.
    /// La mise en page (tailles, positions, nombre d'icones par ligne) se regle dans le prefab PH_CarteSource.
    /// </summary>
    [CreateAssetMenu(menuName = "Vulg'elec/Phase 1/Style des cartes de source", fileName = "Phase1_CartesSources")]
    public class CarteSourceStyle : ScriptableObject
    {
        [System.Serializable]
        public class Critere
        {
            [Tooltip("Nom du critere (pour s'y retrouver dans l'Inspector ; non affiche).")]
            public string nom;
            [Tooltip("Symbole dessine par le code (icones IconeVectorielle du prefab) : eclair, onde, feuille...")]
            public FormeIcone forme;
            [Tooltip("Icone en image, utilisee seulement par les icones Image du prefab (vide = carre de couleur).")]
            public Sprite icone;
            [Tooltip("Couleur des icones allumees.")]
            public Color couleur = Color.white;
        }

        [System.Serializable]
        public class Source
        {
            public EnergySource source;
            [Tooltip("Titre affiche. Vide = nom de la source en majuscules.")]
            public string titre;
            [Tooltip("Couleur de la source : cadre, coins, anneaux, symbole, soulignement.")]
            public Color couleur = Color.white;
            [Tooltip("Symbole du medaillon, dessine par le code (Aucune = medaillon vide).")]
            public FormeIcone forme;
            [Tooltip("Icone en image, utilisee seulement si l'icone du medaillon dans le prefab est une Image.")]
            public Sprite icone;
            [Tooltip("Une note par critere, dans l'ordre de la liste des criteres (Element 0 = puissance, 1 = pilotable, 2 = CO2 faible) : nombre d'icones allumees.")]
            [Range(0, 5)]
            public int[] notes = new int[0];

            public int Note(int critere) => notes != null && critere >= 0 && critere < notes.Length ? Mathf.Max(0, notes[critere]) : 0;
        }

        [Header("Fond et cadre")]
        [Tooltip("Couleur et opacite (alpha) du fond de la carte.")]
        public Color couleurFond = new Color(0f, 0f, 0f, 0.6f);
        [Tooltip("Opacite du cadre (sa couleur est celle de la source).")]
        [Range(0f, 1f)] public float opaciteCadre = 0.7f;
        [Tooltip("Epaisseur du cadre, en pixels de la carte (560 x 400).")]
        [Range(0.5f, 10f)] public float epaisseurCadre = 2f;
        [Tooltip("Coins coupes en haut a droite et en bas a gauche, en pixels de la carte (0 = coins droits).")]
        [Range(0f, 120f)] public float biseau = 34f;

        [Header("Medaillon")]
        [Tooltip("Couleur et opacite du disque sous le symbole.")]
        public Color couleurFondMedaillon = new Color(0.03f, 0.04f, 0.08f, 0.85f);
        [Tooltip("Opacite de l'anneau plein autour du symbole.")]
        [Range(0f, 1f)] public float opaciteAnneau = 1f;
        [Tooltip("Opacite de l'anneau en pointilles.")]
        [Range(0f, 1f)] public float opacitePointilles = 0.45f;
        [Tooltip("Opacite du halo diffus derriere le medaillon.")]
        [Range(0f, 1f)] public float opaciteHalo = 0.12f;
        [Tooltip("Epaisseur des anneaux, en part de leur taille.")]
        [Range(0.01f, 0.15f)] public float epaisseurAnneaux = 0.035f;
        [Tooltip("Epaisseur du trait du symbole, en part de sa taille.")]
        [Range(0.02f, 0.25f)] public float epaisseurSymbole = 0.09f;
        [Tooltip("Taille du symbole dans le medaillon.")]
        [Range(0.2f, 1.5f)] public float echelleSymbole = 1f;

        [Header("Texte")]
        [Tooltip("Police des titres. Vide = police reglee dans le prefab.")]
        public TMP_FontAsset police;
        [Tooltip("Titre en majuscules (comme la maquette).")]
        public bool titreEnMajuscules = true;

        [Header("Criteres notes (une ligne d'icones par critere, de haut en bas)")]
        public Critere[] criteres = new Critere[0];
        [Tooltip("Couleur des icones eteintes (au-dela de la note).")]
        public Color couleurEteinte = new Color(0.45f, 0.45f, 0.5f, 0.35f);
        [Tooltip("Epaisseur du trait des icones de notes, en part de leur taille.")]
        [Range(0.02f, 0.25f)] public float epaisseurIcones = 0.1f;
        [Tooltip("Taille du dessin des icones de notes dans leur case.")]
        [Range(0.2f, 1.5f)] public float echelleIcones = 1f;

        [Header("Sources")]
        public Source[] sources = new Source[0];

        [System.NonSerialized] int version;
        /// <summary>Change a chaque modification dans l'Inspector : les cartes affichees se redessinent.</summary>
        public int Version => version;

        void OnValidate()
        {
            // Une note par critere pour chaque source : la liste suit le nombre de criteres.
            if (sources != null && criteres != null)
                foreach (Source s in sources)
                    if (s != null && (s.notes == null || s.notes.Length != criteres.Length))
                        System.Array.Resize(ref s.notes, criteres.Length);
            version++;
        }

        /// <summary>Reglages de la source (null si elle n'est pas dans la liste).</summary>
        public Source Trouver(EnergySource s)
        {
            if (sources == null) return null;
            foreach (Source x in sources)
                if (x != null && x.source == s) return x;
            return null;
        }
    }
}
