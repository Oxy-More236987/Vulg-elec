#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>
    /// Cree la carte de source (fiche au survol) : le prefab PH_CarteSource (mise en page) et l'asset Phase1_CartesSources
    /// (contenu et style). Les deux ne sont crees que s'ils n'existent pas : une fois modifies a la main, ils ne sont jamais ecrases.
    /// Pour repartir des valeurs d'origine, supprimer le fichier puis relancer Vulg'elec > Phase 1 > Construire.
    /// Mise en page inspiree de la maquette fournie (cadre sombre, coins de couleur, medaillon, titre souligne, 3 lignes de 5 icones).
    /// </summary>
    public static class CarteSourceBuilder
    {
        public const string CheminPrefab = Phase1SceneBuilder.Dossier + "/Placeholders/PH_CarteSource.prefab";
        public const string CheminStyle = Phase1SceneBuilder.DossierReglages + "/Phase1_CartesSources.asset";

        // Tailles en pixels du Canvas ; l'echelle donne la taille dans le monde (560 x 400 px -> 0,36 x 0,26 m).
        const float Largeur = 560f, Hauteur = 400f, Echelle = 0.00065f;
        const int IconesParLigne = 5;

        static readonly Color Fond = new Color32(0x12, 0x18, 0x26, 0xEB);
        static readonly Color FondMedaillon = new Color32(0x14, 0x1A, 0x2B, 0xFF);

        /// <summary>Asset de contenu, cree avec les couleurs de la maquette et des notes a 0 (a remplir).</summary>
        public static CarteSourceStyle ChargerOuCreerStyle()
        {
            var style = AssetDatabase.LoadAssetAtPath<CarteSourceStyle>(CheminStyle);
            if (style != null) return style;
            style = ScriptableObject.CreateInstance<CarteSourceStyle>();
            style.criteres = new[]
            {
                new CarteSourceStyle.Critere { nom = "Puissance", couleur = new Color32(0xF5, 0xC5, 0x42, 0xFF) },
                new CarteSourceStyle.Critere { nom = "Pilotable", couleur = new Color32(0x3F, 0xB6, 0xF2, 0xFF) },
                new CarteSourceStyle.Critere { nom = "CO2 faible", couleur = new Color32(0x6C, 0xD4, 0x7E, 0xFF) },
            };
            style.sources = new[]
            {
                SourceVide(EnergySource.Nucleaire, new Color32(0x4F, 0xE3, 0xB5, 0xFF), style.criteres.Length),
                SourceVide(EnergySource.Hydraulique, new Color32(0x3A, 0x8D, 0xF0, 0xFF), style.criteres.Length),
                SourceVide(EnergySource.Solaire, new Color32(0xF2, 0xC4, 0x40, 0xFF), style.criteres.Length),
                SourceVide(EnergySource.Eolien, new Color32(0x8E, 0xC9, 0xF2, 0xFF), style.criteres.Length),
            };
            AssetDatabase.CreateAsset(style, CheminStyle);
            AssetDatabase.SaveAssets();
            return style;
        }

        static CarteSourceStyle.Source SourceVide(EnergySource s, Color couleur, int criteres) =>
            new CarteSourceStyle.Source { source = s, couleur = couleur, notes = new int[criteres] };

        public static GameObject ChargerOuCreerPrefab()
        {
            var existant = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
            if (existant != null) return existant;
            GameObject temp = CreerCarte();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, CheminPrefab);
            Object.DestroyImmediate(temp);
            return prefab;
        }

        static GameObject CreerCarte()
        {
            var racine = new GameObject("PH_CarteSource", typeof(RectTransform));
            var canvas = racine.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)racine.transform;
            rt.sizeDelta = new Vector2(Largeur, Hauteur);
            rt.pivot = new Vector2(0.5f, 0f); // posee au-dessus de la source
            rt.localScale = Vector3.one * Echelle;

            Sprite rond = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var teintes = new System.Collections.Generic.List<Graphic>();
            var contours = new System.Collections.Generic.List<Outline>();

            // --- Cadre
            Image fond = Img("Fond", racine.transform, Vector2.zero, Vector2.zero, Fond);
            Etirer(fond.rectTransform);
            contours.Add(Contour(fond, 0.55f, 2f));

            // --- Coins de couleur (haut gauche, haut droite, bas droite)
            var coins = Vide("Coins", racine.transform);
            Etirer(coins);
            teintes.Add(Img("CoinHautGauche_H", coins, new Vector2(0f, 0f), new Vector2(34f, 5f), Color.white, HautGauche));
            teintes.Add(Img("CoinHautGauche_V", coins, new Vector2(0f, 0f), new Vector2(5f, 34f), Color.white, HautGauche));
            teintes.Add(Img("BarreHautDroite", coins, new Vector2(-40f, 0f), new Vector2(44f, 5f), Color.white, HautDroite));
            teintes.Add(Img("CoinBasDroite", coins, new Vector2(-28f, 0f), new Vector2(10f, 5f), Color.white, BasDroite));

            // --- Medaillon : halo, cercle cerne de la couleur de la source, icone
            var medaillon = Vide("Medaillon", racine.transform);
            Placer(medaillon, HautGauche, new Vector2(30f, -30f), new Vector2(130f, 130f));
            teintes.Add(Img("Halo", medaillon, Vector2.zero, new Vector2(130f, 130f), new Color(1f, 1f, 1f, 0.12f), Centre, rond));
            Image cercle = Img("Cercle", medaillon, Vector2.zero, new Vector2(104f, 104f), FondMedaillon, Centre, rond);
            contours.Add(Contour(cercle, 1f, 3f));
            Image icone = Img("Icone", medaillon, Vector2.zero, new Vector2(56f, 56f), Color.white, Centre);
            icone.preserveAspect = true;

            // --- Titre et soulignements
            var titre = new GameObject("Titre", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            titre.transform.SetParent(racine.transform, false);
            Placer(titre.rectTransform, HautGauche, new Vector2(185f, -48f), new Vector2(345f, 56f));
            titre.fontSize = 40f;
            titre.fontStyle = FontStyles.Bold;
            titre.characterSpacing = 6f;
            titre.alignment = TextAlignmentOptions.Left;
            titre.textWrappingMode = TextWrappingModes.NoWrap;
            titre.overflowMode = TextOverflowModes.Ellipsis;
            titre.color = Color.white;
            titre.text = "SOURCE";
            teintes.Add(Img("Soulignement", racine.transform, new Vector2(185f, -108f), new Vector2(320f, 3f), Color.white, HautGauche));
            teintes.Add(Img("SoulignementCourt", racine.transform, new Vector2(185f, -118f), new Vector2(95f, 3f), new Color(1f, 1f, 1f, 0.45f), HautGauche));

            // --- Notes : une ligne par critere, IconesParLigne icones par ligne (ajouter / retirer des Image pour changer le maximum)
            var notes = Vide("Notes", racine.transform);
            Placer(notes, HautGauche, new Vector2(56f, -182f), new Vector2(420f, 190f));
            var colonne = notes.gameObject.AddComponent<VerticalLayoutGroup>();
            colonne.spacing = 20f;
            colonne.childControlWidth = colonne.childControlHeight = false;
            colonne.childForceExpandWidth = colonne.childForceExpandHeight = false;
            var lignes = new Transform[3];
            string[] nomsLignes = { "Ligne_Puissance", "Ligne_Pilotable", "Ligne_CO2" };
            for (int i = 0; i < lignes.Length; i++)
            {
                var ligne = Vide(nomsLignes[i], notes);
                ligne.sizeDelta = new Vector2(420f, 44f);
                var rangee = ligne.gameObject.AddComponent<HorizontalLayoutGroup>();
                rangee.spacing = 26f;
                rangee.childControlWidth = rangee.childControlHeight = false;
                rangee.childForceExpandWidth = rangee.childForceExpandHeight = false;
                for (int j = 0; j < IconesParLigne; j++)
                    Img($"Icone_{j + 1}", ligne, Vector2.zero, new Vector2(44f, 44f), Color.white, Centre).preserveAspect = true;
                lignes[i] = ligne;
            }

            var ui = racine.AddComponent<CarteSourceUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("titre").objectReferenceValue = titre;
            so.FindProperty("icone").objectReferenceValue = icone;
            Remplir(so.FindProperty("teintes"), teintes);
            Remplir(so.FindProperty("contours"), contours);
            Remplir(so.FindProperty("lignes"), lignes);
            so.ApplyModifiedPropertiesWithoutUndo();
            return racine;
        }

        // ------------------------------------------------------------------ utilitaires

        static readonly Vector2 HautGauche = new Vector2(0f, 1f);
        static readonly Vector2 HautDroite = new Vector2(1f, 1f);
        static readonly Vector2 BasDroite = new Vector2(1f, 0f);
        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);

        static RectTransform Vide(string nom, Transform parent)
        {
            var go = new GameObject(nom, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Ancre et pivot au meme coin : la position est le decalage depuis ce coin.</summary>
        static void Placer(RectTransform rt, Vector2 coin, Vector2 position, Vector2 taille)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = coin;
            rt.anchoredPosition = position;
            rt.sizeDelta = taille;
        }

        static void Etirer(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Image Img(string nom, Transform parent, Vector2 position, Vector2 taille, Color couleur, Vector2? coin = null, Sprite sprite = null)
        {
            var image = Vide(nom, parent).gameObject.AddComponent<Image>();
            Placer(image.rectTransform, coin ?? Centre, position, taille);
            image.color = couleur;
            image.sprite = sprite;
            image.raycastTarget = false; // la carte ne doit pas intercepter les rayons des manettes
            return image;
        }

        static Outline Contour(Graphic g, float alpha, float epaisseur)
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(1f, 1f, 1f, alpha);
            o.effectDistance = new Vector2(epaisseur, -epaisseur);
            return o;
        }

        static void Remplir<T>(SerializedProperty p, System.Collections.Generic.IList<T> valeurs) where T : Object
        {
            p.arraySize = valeurs.Count;
            for (int i = 0; i < valeurs.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = valeurs[i];
        }
    }
}
#endif
