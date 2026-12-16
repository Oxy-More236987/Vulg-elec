using TMPro;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Contenu et style des cartes de source (fiche au survol) : police, criteres notes (eclair, onde, feuille)
    /// et, pour chaque source, titre, couleur, icone et notes. Tout se regle dans l'asset, sans toucher au prefab.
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
            [Tooltip("Icone repetee sur la ligne (vide = carre de couleur).")]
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
            [Tooltip("Couleur de la source : cadre, coins, cercle, icone, soulignement.")]
            public Color couleur = Color.white;
            [Tooltip("Icone dans le cercle (vide = cercle sans icone).")]
            public Sprite icone;
            [Tooltip("Une note par critere, dans l'ordre de la liste des criteres : nombre d'icones allumees (0 a la taille de la ligne).")]
            public int[] notes = new int[0];

            public int Note(int critere) => notes != null && critere >= 0 && critere < notes.Length ? Mathf.Max(0, notes[critere]) : 0;
        }

        [Header("Texte")]
        [Tooltip("Police des titres. Vide = police reglee dans le prefab.")]
        public TMP_FontAsset police;
        [Tooltip("Titre en majuscules (comme la maquette).")]
        public bool titreEnMajuscules = true;

        [Header("Criteres notes (une ligne d'icones par critere, de haut en bas)")]
        public Critere[] criteres = new Critere[0];
        [Tooltip("Couleur des icones eteintes (au-dela de la note).")]
        public Color couleurEteinte = new Color(0.45f, 0.45f, 0.5f, 0.35f);

        [Header("Sources")]
        public Source[] sources = new Source[0];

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
