using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Vue d'une carte de source (prefab PH_CarteSource, Canvas en espace monde) : applique le contenu de CarteSourceStyle
    /// aux elements du prefab. Ne cree rien : la mise en page reste entierement dans le prefab.
    /// Chaque ligne de notes = un enfant de « lignes » ; le nombre d'icones d'une ligne = le nombre d'enfants
    /// IconeVectorielle (symbole dessine par le code) ou Image (sprite).
    /// Les elements « teintes » prennent la couleur de la source en gardant leur propre transparence.
    /// Une modification de l'asset de style dans l'Inspector redessine la carte affichee (reglage en direct).
    /// Tous les champs sont optionnels : un element supprime du prefab est simplement ignore.
    /// </summary>
    public class CarteSourceUI : MonoBehaviour
    {
        [SerializeField] TMP_Text titre;
        [Tooltip("Symbole de la source dans le medaillon (IconeVectorielle, ou Image pour un sprite).")]
        [SerializeField] Graphic icone;
        [Tooltip("Elements a la couleur de la source (coins, soulignements...). Leur alpha est conserve.")]
        [SerializeField] Graphic[] teintes = new Graphic[0];
        [Tooltip("Contours (Outline) a la couleur de la source. Leur alpha est conserve.")]
        [SerializeField] Outline[] contours = new Outline[0];
        [Tooltip("Une ligne par critere, de haut en bas ; ses enfants IconeVectorielle ou Image sont les icones.")]
        [SerializeField] Transform[] lignes = new Transform[0];

        [Header("Fond, cadre et medaillon (reglages dans l'asset de style)")]
        [SerializeField] CadreBiseaute fond;
        [SerializeField] CadreBiseaute cadre;
        [SerializeField] Graphic halo;
        [SerializeField] Graphic fondMedaillon;
        [SerializeField] IconeVectorielle anneau;
        [SerializeField] IconeVectorielle pointilles;

        CarteSourceStyle styleAffiche;
        EnergySource sourceAffichee;
        int versionAffichee;

        public string TitreAffiche => titre != null ? titre.text : "";

        void LateUpdate()
        {
            // Reglage en direct : l'asset a ete modifie dans l'Inspector depuis le dernier affichage.
            if (styleAffiche != null && styleAffiche.Version != versionAffichee) Afficher(sourceAffichee, styleAffiche);
        }

        public void Afficher(EnergySource source, CarteSourceStyle style)
        {
            styleAffiche = style;
            sourceAffichee = source;
            versionAffichee = style != null ? style.Version : 0;

            CarteSourceStyle.Source s = style != null ? style.Trouver(source) : null;
            Color couleur = s != null ? s.couleur : Color.white;

            if (titre != null)
            {
                string texte = s != null && !string.IsNullOrEmpty(s.titre) ? s.titre : EnergySourceNames.Nom(source);
                titre.text = style == null || style.titreEnMajuscules ? texte.ToUpperInvariant() : texte;
                if (style != null && style.police != null) titre.font = style.police;
            }

            foreach (Graphic g in teintes) Teinter(g, couleur);
            foreach (Outline o in contours)
                if (o != null) o.effectColor = new Color(couleur.r, couleur.g, couleur.b, o.effectColor.a);

            AfficherSymbole(s, style, couleur);
            if (style != null) AppliquerCadreEtMedaillon(style, couleur);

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
                    Color c = rang < note ? critere.couleur : style.couleurEteinte;
                    if (enfant.TryGetComponent(out IconeVectorielle vecto))
                    {
                        vecto.Forme = critere.forme;
                        vecto.Epaisseur = style.epaisseurIcones;
                        vecto.Echelle = style.echelleIcones;
                        vecto.color = c;
                    }
                    else if (enfant.TryGetComponent(out Image image))
                    {
                        image.sprite = critere.icone;
                        image.color = c;
                    }
                    else continue;
                    rang++;
                }
            }
        }

        void AfficherSymbole(CarteSourceStyle.Source s, CarteSourceStyle style, Color couleur)
        {
            if (icone is IconeVectorielle vecto)
            {
                vecto.Forme = s != null ? s.forme : FormeIcone.Aucune;
                if (style != null)
                {
                    vecto.Epaisseur = style.epaisseurSymbole;
                    vecto.Echelle = style.echelleSymbole;
                }
                vecto.enabled = vecto.Forme != FormeIcone.Aucune;
            }
            else if (icone is Image image)
            {
                image.sprite = s != null ? s.icone : null;
                image.enabled = image.sprite != null;
            }
            Teinter(icone, couleur);
        }

        void AppliquerCadreEtMedaillon(CarteSourceStyle style, Color couleur)
        {
            if (fond != null)
            {
                fond.color = style.couleurFond;
                fond.Biseaux(0f, style.biseau, 0f, style.biseau);
            }
            if (cadre != null)
            {
                cadre.color = AvecAlpha(couleur, style.opaciteCadre);
                cadre.Epaisseur = style.epaisseurCadre;
                cadre.Biseaux(0f, style.biseau, 0f, style.biseau);
            }
            if (halo != null) halo.color = AvecAlpha(couleur, style.opaciteHalo);
            if (fondMedaillon != null) fondMedaillon.color = style.couleurFondMedaillon;
            if (anneau != null)
            {
                anneau.color = AvecAlpha(couleur, style.opaciteAnneau);
                anneau.Epaisseur = style.epaisseurAnneaux;
            }
            if (pointilles != null)
            {
                pointilles.color = AvecAlpha(couleur, style.opacitePointilles);
                pointilles.Epaisseur = style.epaisseurAnneaux;
            }
        }

        static Color AvecAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        static void Teinter(Graphic g, Color c)
        {
            if (g != null) g.color = new Color(c.r, c.g, c.b, g.color.a);
        }
    }
}
