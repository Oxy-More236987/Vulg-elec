using TMPro;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine;

namespace VulgElec.Commun
{
    /// <summary>Role d'un texte dans la charte : chaque role a sa police et ses options.</summary>
    public enum RolePolice
    {
        /// <summary>Titres courts (1-2 mots, souvent en majuscules) : police de caractere de la DA.</summary>
        Titre = 0,
        /// <summary>Texte courant : repliques, consignes, legendes, etiquettes.</summary>
        Texte = 1,
        /// <summary>Texte a mettre en avant (chiffres, valeurs, boutons).</summary>
        TexteFort = 2,
    }

    /// <summary>
    /// Charte typographique du jeu : une police par role (titre, texte, texte fort), appliquee par le composant PoliceTMP.
    /// Modifier une police ici change tous les textes de ce role, en direct (y compris en Play Mode).
    ///
    /// Choix par defaut (option C) :
    /// - Titres : Chakra Petch SemiBold. Style « tech » de la DA, reserve aux mots isoles : les polices carrees
    ///   futuristes se lisent moins vite que les humanistes (Reimer et al., 2014), mais un mot court en majuscules se lit d'un coup d'oeil.
    /// - Texte : Lexend Medium. Police concue pour la fluidite de lecture ; graisse Medium plutot que Regular car en VR
    ///   les traits epais restent lisibles plus loin que les traits fins. Jamais de Light/Thin ni de police condensee.
    /// Polices sous licence SIL Open Font License 1.1 (fichiers OFL_*.txt dans Assets/VulgElec/Commun/UI/Polices).
    /// </summary>
    [CreateAssetMenu(menuName = "Vulg'elec/Charte des polices", fileName = "ChartePolices")]
    [MovedFrom(true, sourceNamespace: "VulgElec.Phase1", sourceAssembly: "Assembly-CSharp", sourceClassName: "ChartePolices")]
    public class ChartePolices : ScriptableObject
    {
        [System.Serializable]
        public class Style
        {
            [Tooltip("Police TextMeshPro (SDF) de ce role. Vide = la police du texte n'est pas changee.")]
            public TMP_FontAsset police;
            [Tooltip("Remplacer l'espacement des lettres des textes de ce role.")]
            public bool remplacerEspacement;
            [Tooltip("Espacement des lettres (unites TextMeshPro, 0 = normal).")]
            public float espacementLettres;
            [Tooltip("Afficher en majuscules (sans modifier le texte saisi).")]
            public bool majuscules;
        }

        public Style titre = new Style { majuscules = true };
        public Style texte = new Style();
        public Style texteFort = new Style();

        [System.NonSerialized] int version;
        /// <summary>Change a chaque modification dans l'Inspector : les textes se mettent a jour.</summary>
        public int Version => version;

        void OnValidate() => version++;

        public Style Pour(RolePolice role)
        {
            switch (role)
            {
                case RolePolice.Titre: return titre;
                case RolePolice.TexteFort: return texteFort;
                default: return texte;
            }
        }
    }
}
