using System.Collections;
using TMPro;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>Affiche une carte pedagogique de source (titre, texte, illustration optionnelle).</summary>
    public class SourceCardPanel : MonoBehaviour
    {
        [SerializeField] GameObject racine;
        [SerializeField] TMP_Text titre;
        [SerializeField] TMP_Text texte;
        [SerializeField] SpriteRenderer illustration;
        [Tooltip("Duree d'affichage minimale d'une carte (secondes).")]
        [SerializeField, Min(1f)] float dureeMinimale = 6f;
        [SerializeField, Min(0.05f)] float secondesParMot = 0.28f;

        public bool Visible => racine != null && racine.activeSelf;

        void Awake() => Cacher();

        public IEnumerator Montrer(CarteSource carte, bool avecStockage)
        {
            if (carte == null) yield break;
            string corps = carte.texte;
            if (avecStockage && !string.IsNullOrWhiteSpace(carte.texteStockage)) corps += "\n" + carte.texteStockage;
            if (titre != null) titre.text = carte.titre;
            if (texte != null) texte.text = corps;
            if (illustration != null)
            {
                illustration.sprite = carte.illustration;
                illustration.enabled = carte.illustration != null;
            }
            if (racine != null) racine.SetActive(true);
            int mots = string.IsNullOrEmpty(corps) ? 0 : corps.Split(' ', '\n').Length;
            yield return new WaitForSeconds(Mathf.Max(dureeMinimale, mots * secondesParMot));
            Cacher();
        }

        public void Cacher()
        {
            if (racine != null) racine.SetActive(false);
        }
    }
}
