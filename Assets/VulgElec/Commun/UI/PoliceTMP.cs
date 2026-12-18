using TMPro;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine;

namespace VulgElec.Commun
{
    /// <summary>
    /// Applique a ce texte TextMeshPro la police de son role dans la charte (titre, texte, texte fort).
    /// Changer le role ici, ou la police du role dans l'asset ChartePolices : le texte suit, en direct en Play Mode.
    /// Retirer le composant rend la main au texte (sa police reste celle appliquee en dernier).
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    [MovedFrom(true, sourceNamespace: "VulgElec.Phase1", sourceAssembly: "Assembly-CSharp", sourceClassName: "PoliceTMP")]
    public class PoliceTMP : MonoBehaviour
    {
        [SerializeField] ChartePolices charte;
        [SerializeField] RolePolice role = RolePolice.Texte;

        [SerializeField, HideInInspector] bool majusculesAppliquees; // pour ne retirer que les majuscules mises par la charte

        TMP_Text texte;
        int versionAppliquee = -1;

        public ChartePolices Charte { get => charte; set { charte = value; Appliquer(); } }
        public RolePolice Role { get => role; set { role = value; Appliquer(); } }

        void OnEnable() => Appliquer();

        void Update()
        {
            if (charte != null && charte.Version != versionAppliquee) Appliquer();
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            // Apercu dans l'editeur quand on change le role ou la charte (hors Play Mode, sans attendre).
            if (!Application.isPlaying) UnityEditor.EditorApplication.delayCall += () => { if (this != null) Appliquer(); };
        }
#endif

        public void Appliquer()
        {
            if (charte == null) return;
            if (texte == null && !TryGetComponent(out texte)) return;
            versionAppliquee = charte.Version;
            ChartePolices.Style s = charte.Pour(role);
            if (s == null) return;
            if (s.police != null && texte.font != s.police) texte.font = s.police;
            if (s.remplacerEspacement) texte.characterSpacing = s.espacementLettres;
            if (s.majuscules) { texte.fontStyle |= FontStyles.UpperCase; majusculesAppliquees = true; }
            else if (majusculesAppliquees) { texte.fontStyle &= ~FontStyles.UpperCase; majusculesAppliquees = false; }
        }
    }
}
