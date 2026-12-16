using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Vue d'une carte de source (prefab PH_CarteSource, Canvas en espace monde) : applique le contenu de CarteSourceStyle
    /// aux elements du prefab. Ne cree rien : la mise en page reste entierement dans le prefab.
    /// Chaque ligne de notes = un enfant de « lignes » ; le nombre d'icones d'une ligne = le nombre d'Image enfants.
    /// Les elements « teintes » prennent la couleur de la source en gardant leur propre transparence.
    /// </summary>
    public class CarteSourceUI : MonoBehaviour
    {
        [SerializeField] TMP_Text titre;
        [Tooltip("Icone de la source, dans le cercle (masquee si l'asset n'en fournit pas).")]
        [SerializeField] Image icone;
        [Tooltip("Elements a la couleur de la source (coins, cercle, soulignements...). Leur alpha est conserve.")]
        [SerializeField] Graphic[] teintes = new Graphic[0];
        [Tooltip("Contours (Outline) a la couleur de la source (cadre, anneau). Leur alpha est conserve.")]
        [SerializeField] Outline[] contours = new Outline[0];
        [Tooltip("Une ligne par critere, de haut en bas ; ses Image enfants sont les icones.")]
        [SerializeField] Transform[] lignes = new Transform[0];

        public string TitreAffiche => titre != null ? titre.text : "";

        public void Afficher(EnergySource source, CarteSourceStyle style)
        {
            CarteSourceStyle.Source s = style != null ? style.Trouver(source) : null;
            Color couleur = s != null ? s.couleur : Color.white;

            if (titre != null)
            {
                string texte = s != null && !string.IsNullOrEmpty(s.titre) ? s.titre : EnergySourceNames.Nom(source);
                titre.text = style == null || style.titreEnMajuscules ? texte.ToUpperInvariant() : texte;
                if (style != null && style.police != null) titre.font = style.police;
            }

            if (icone != null)
            {
                icone.sprite = s != null ? s.icone : null;
                icone.enabled = icone.sprite != null;
                Teinter(icone, couleur);
            }
            foreach (Graphic g in teintes) Teinter(g, couleur);
            foreach (Outline o in contours)
                if (o != null) o.effectColor = new Color(couleur.r, couleur.g, couleur.b, o.effectColor.a);

            for (int i = 0; i < lignes.Length; i++)
            {
                if (lignes[i] == null) continue;
                CarteSourceStyle.Critere critere = style != null && i < style.criteres.Length ? style.criteres[i] : null;
                lignes[i].gameObject.SetActive(critere != null);
                if (critere == null) continue;
                int note = s != null ? s.Note(i) : 0;
                int rang = 0;
                foreach (Transform enfant in lignes[i])
                {
                    if (!enfant.TryGetComponent(out Image image)) continue;
                    image.sprite = critere.icone;
                    image.color = rang < note ? critere.couleur : style.couleurEteinte;
                    rang++;
                }
            }
        }

        static void Teinter(Graphic g, Color c)
        {
            if (g != null) g.color = new Color(c.r, c.g, c.b, g.color.a);
        }
    }
}
