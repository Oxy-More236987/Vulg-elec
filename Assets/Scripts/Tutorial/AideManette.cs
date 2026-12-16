using TMPro;
using UnityEngine;

namespace VulgElec.Tutoriel
{
    /// <summary>
    /// Etiquette accrochee a une manette (enfant de « Left Controller » / « Right Controller ») qui nomme le bouton a utiliser,
    /// la ou le regard se trouve deja (contiguite spatiale). Elle se tourne vers la tete du joueur.
    /// Avec le suivi des mains, l'objet manette est desactive par XRI : l'etiquette disparait avec lui.
    /// </summary>
    public class AideManette : MonoBehaviour
    {
        public enum Mode { Aucune, Deplacement, Saisie, Lacher }

        [SerializeField] TMP_Text texte;
        [Tooltip("Fond de l'etiquette (optionnel).")]
        [SerializeField] GameObject fond;
        [Tooltip("Tete du joueur (Main Camera du rig).")]
        [SerializeField] Transform tete;
        [Tooltip("Hauteur (m) de l'etiquette au-dessus de la manette, verticale du monde : elle ne bascule pas avec le poignet.")]
        [SerializeField] float hauteur = 0.09f;
        [Tooltip("Texte vide = rien a afficher dans ce mode pour cette main.")]
        [SerializeField, TextArea(1, 3)] string texteDeplacement = "";
        [SerializeField, TextArea(1, 3)] string texteSaisie = "<b>Bouton du CÔTÉ</b>\n(sous ton majeur)\nserre = attraper";
        [SerializeField, TextArea(1, 3)] string texteLacher = "Sur le port :\n<b>relâche</b> le bouton du côté";

        Mode mode = (Mode)(-1);

        void Awake() => Afficher(Mode.Aucune);

        public void Afficher(Mode m)
        {
            if (m == mode) return;
            mode = m;
            string contenu = m switch
            {
                Mode.Deplacement => texteDeplacement,
                Mode.Saisie => texteSaisie,
                Mode.Lacher => texteLacher,
                _ => "",
            };
            bool visible = !string.IsNullOrEmpty(contenu);
            if (texte != null)
            {
                texte.text = contenu;
                texte.gameObject.SetActive(visible);
            }
            if (fond != null) fond.SetActive(visible);
        }

        void LateUpdate()
        {
            if (texte == null || !texte.gameObject.activeSelf) return;
            if (transform.parent != null) transform.position = transform.parent.position + Vector3.up * hauteur;
            if (tete == null) return;
            Vector3 versEtiquette = transform.position - tete.position;
            if (versEtiquette.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.LookRotation(versEtiquette, Vector3.up); // lisible quelle que soit la tenue de la manette
        }
    }
}
