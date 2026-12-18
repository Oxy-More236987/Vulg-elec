#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VulgElec.Commun.EditorTools;
using VulgElec.Commun;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>
    /// Cree la carte de source (fiche au survol) : le prefab PH_CarteSource (mise en page) et l'asset Phase1_CartesSources
    /// (contenu et style). Les deux ne sont crees que s'ils n'existent pas : une fois modifies a la main, ils ne sont jamais ecrases.
    /// Pour repartir des valeurs d'origine, supprimer le fichier puis relancer Vulg'elec > Phase 1 > Construire.
    /// Mise en page inspiree de la maquette fournie (cadre sombre, coins de couleur, medaillon, titre souligne, 3 lignes de 5 icones).
    /// Les icones des notes (eclair, onde, feuille) sont dessinees par le code (IconeVectorielle), sans image.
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
                new CarteSourceStyle.Critere { nom = "Puissance", forme = FormeIcone.Eclair, couleur = new Color32(0xF5, 0xC5, 0x42, 0xFF) },
                new CarteSourceStyle.Critere { nom = "Pilotable", forme = FormeIcone.Onde, couleur = new Color32(0x3F, 0xB6, 0xF2, 0xFF) },
                new CarteSourceStyle.Critere { nom = "CO2 faible", forme = FormeIcone.Feuille, couleur = new Color32(0x6C, 0xD4, 0x7E, 0xFF) },
            };
            style.sources = new[]
            {
                SourceVide(EnergySource.Nucleaire, new Color32(0x4F, 0xE3, 0xB5, 0xFF), NotesMaquette(EnergySource.Nucleaire)),
                SourceVide(EnergySource.Hydraulique, new Color32(0x3A, 0x8D, 0xF0, 0xFF), NotesMaquette(EnergySource.Hydraulique)),
                SourceVide(EnergySource.Solaire, new Color32(0xF2, 0xC4, 0x40, 0xFF), NotesMaquette(EnergySource.Solaire)),
                SourceVide(EnergySource.Eolien, new Color32(0x8E, 0xC9, 0xF2, 0xFF), NotesMaquette(EnergySource.Eolien)),
            };
            AssetDatabase.CreateAsset(style, CheminStyle);
            AssetDatabase.SaveAssets();
            return style;
        }

        static CarteSourceStyle.Source SourceVide(EnergySource s, Color couleur, int[] notes) =>
            new CarteSourceStyle.Source { source = s, couleur = couleur, forme = SymboleSource(s), notes = notes };

        /// <summary>Symbole du medaillon de chaque source (maquette).</summary>
        static FormeIcone SymboleSource(EnergySource s)
        {
            switch (s)
            {
                case EnergySource.Nucleaire: return FormeIcone.Atome;
                case EnergySource.Hydraulique: return FormeIcone.Goutte;
                case EnergySource.Solaire: return FormeIcone.PanneauSolaire;
                default: return FormeIcone.Helice; // eolien
            }
        }

        /// <summary>Notes de la maquette graphique (puissance, pilotable, CO2 faible), sur 5. A valider par l'equipe.</summary>
        static int[] NotesMaquette(EnergySource s)
        {
            switch (s)
            {
                case EnergySource.Nucleaire: return new[] { 5, 5, 4 };
                case EnergySource.Hydraulique: return new[] { 3, 4, 5 };
                case EnergySource.Solaire: return new[] { 2, 2, 5 };
                default: return new[] { 2, 1, 5 }; // eolien
            }
        }

        static readonly FormeIcone[] FormesParCritere = { FormeIcone.Eclair, FormeIcone.Onde, FormeIcone.Feuille };

        /// <summary>
        /// Met a jour la carte existante sans la reconstruire (mise en page, couleurs et notes deja saisies conservees) :
        /// - asset de style : symbole de chaque critere et de chaque source s'il manque, notes de la maquette si toutes a 0 ;
        /// - prefab PH_CarteSource : voir <see cref="Moderniser"/>.
        /// Peut etre relance sans risque : ce qui est deja a jour n'est pas modifie.
        /// </summary>
        [MenuItem("Vulg'elec/Phase 1/Mettre a jour les cartes de source")]
        public static void MettreAJourCartes()
        {
            CarteSourceStyle style = ChargerOuCreerStyle();
            for (int i = 0; i < style.criteres.Length && i < FormesParCritere.Length; i++)
                if (style.criteres[i].forme == FormeIcone.Aucune) style.criteres[i].forme = FormesParCritere[i];
            foreach (CarteSourceStyle.Source s in style.sources)
            {
                if (s.forme == FormeIcone.Aucune && s.icone == null) s.forme = SymboleSource(s.source);
                if (s.notes == null || s.notes.All(n => n == 0)) s.notes = NotesMaquette(s.source);
            }
            EditorUtility.SetDirty(style);

            if (AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab) == null) ChargerOuCreerPrefab();
            GameObject racine = PrefabUtility.LoadPrefabContents(CheminPrefab);
            try
            {
                Moderniser(racine);
                PrefabUtility.SaveAsPrefabAsset(racine, CheminPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(racine);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Cartes] Carte et style a jour ({CheminPrefab}, {CheminStyle}).");
        }

        /// <summary>
        /// Passe une carte aux elements dessines par le code (idempotent) :
        /// fond Image + Outline -> CadreBiseaute (surface) ; cadre -> CadreBiseaute (contour) ;
        /// medaillon : disque sans Outline, anneau plein et anneau en pointilles (IconeVectorielle), symbole IconeVectorielle ;
        /// icones Image des lignes de notes -> IconeVectorielle. Branche le tout sur CarteSourceUI.
        /// </summary>
        static void Moderniser(GameObject racine)
        {
            var ui = racine.GetComponent<CarteSourceUI>();
            var so = new SerializedObject(ui);
            Transform r = racine.transform;

            // Fond : surface noire semi-transparente a coins coupes (couleur reglee dans l'asset de style).
            Transform fond = r.Find("Fond");
            if (fond != null)
            {
                RetirerOutline(fond);
                if (fond.TryGetComponent(out Image image)) Object.DestroyImmediate(image);
                if (!fond.TryGetComponent(out CadreBiseaute surface))
                {
                    surface = fond.gameObject.AddComponent<CadreBiseaute>();
                    surface.raycastTarget = false;
                    surface.ModeDessin = CadreBiseaute.Mode.Surface;
                    surface.color = new Color(0f, 0f, 0f, 0.6f);
                }
                so.FindProperty("fond").objectReferenceValue = surface;
            }

            // Cadre : contour de la meme forme, juste au-dessus du fond.
            Transform cadre = r.Find("Cadre");
            if (cadre == null)
            {
                cadre = Vide("Cadre", r);
                Etirer((RectTransform)cadre);
                cadre.SetSiblingIndex(fond != null ? fond.GetSiblingIndex() + 1 : 0);
            }
            if (!cadre.TryGetComponent(out CadreBiseaute contour))
            {
                contour = cadre.gameObject.AddComponent<CadreBiseaute>();
                contour.raycastTarget = false;
                contour.ModeDessin = CadreBiseaute.Mode.Contour;
            }
            so.FindProperty("cadre").objectReferenceValue = contour;

            // Medaillon : halo, disque, anneau plein, anneau en pointilles, symbole (dans cet ordre d'affichage).
            Transform medaillon = r.Find("Medaillon");
            if (medaillon != null)
            {
                Transform halo = medaillon.Find("Halo");
                if (halo != null) so.FindProperty("halo").objectReferenceValue = halo.GetComponent<Graphic>();
                Transform disque = medaillon.Find("Cercle");
                if (disque != null)
                {
                    RetirerOutline(disque);
                    so.FindProperty("fondMedaillon").objectReferenceValue = disque.GetComponent<Graphic>();
                }
                // Tailles : le dessin occupe 85 % de son carre ; anneau au bord du disque (104 px), pointilles un peu au-dela.
                so.FindProperty("anneau").objectReferenceValue = Anneau(medaillon, "Anneau", FormeIcone.Cercle, 122f, disque);
                so.FindProperty("pointilles").objectReferenceValue = Anneau(medaillon, "Pointilles", FormeIcone.CerclePointille, 137f, medaillon.Find("Anneau"));

                Transform symbole = medaillon.Find("Icone");
                if (symbole != null)
                {
                    if (symbole.TryGetComponent(out Image image)) Object.DestroyImmediate(image);
                    if (!symbole.TryGetComponent(out IconeVectorielle vecto)) vecto = Icone(symbole.gameObject);
                    symbole.SetAsLastSibling();
                    so.FindProperty("icone").objectReferenceValue = vecto;
                }
            }

            // Icones des notes.
            SerializedProperty lignes = so.FindProperty("lignes");
            for (int i = 0; i < lignes.arraySize; i++)
            {
                var ligne = lignes.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                if (ligne == null) continue;
                foreach (Transform icone in ligne)
                {
                    if (!icone.TryGetComponent(out Image image)) continue;
                    Object.DestroyImmediate(image);
                    Icone(icone.gameObject).Forme = i < FormesParCritere.Length ? FormesParCritere[i] : FormeIcone.Eclair;
                }
            }

            SansVides(so.FindProperty("contours"));
            SansVides(so.FindProperty("teintes"));
            so.ApplyModifiedPropertiesWithoutUndo();

            // Animation d'apparition : fondu + leger agrandissement de la carte, puis cascade des icones
            // (symbole du medaillon, puis les notes ligne par ligne, dans l'ordre de lecture).
            if (!racine.TryGetComponent(out CanvasGroup groupe)) groupe = racine.AddComponent<CanvasGroup>();
            groupe.blocksRaycasts = false;
            groupe.interactable = false;
            if (!racine.TryGetComponent(out ApparitionUI apparition)) apparition = racine.AddComponent<ApparitionUI>();
            var soA = new SerializedObject(apparition);
            if (soA.FindProperty("reglages").objectReferenceValue == null)
                soA.FindProperty("reglages").objectReferenceValue = ChargerOuCreerReglagesApparition();
            soA.FindProperty("groupe").objectReferenceValue = groupe;
            var elements = new System.Collections.Generic.List<Transform>();
            Transform symboleMedaillon = r.Find("Medaillon/Icone");
            if (symboleMedaillon != null) elements.Add(symboleMedaillon);
            for (int i = 0; i < lignes.arraySize; i++)
                if (lignes.GetArrayElementAtIndex(i).objectReferenceValue is Transform ligne)
                    foreach (Transform icone in ligne) elements.Add(icone);
            Remplir(soA.FindProperty("cascade"), elements);
            soA.ApplyModifiedPropertiesWithoutUndo();

            // Charte typographique (titre en Chakra Petch, le reste en Lexend), modifiable dans ChartePolices.
            foreach (TMP_Text t in racine.GetComponentsInChildren<TMP_Text>(true)) ChartePolicesBuilder.Attacher(t);
        }

        public const string CheminReglagesApparition = Phase1SceneBuilder.DossierReglages + "/Phase1_ApparitionCarte.asset";

        /// <summary>Reglages de l'animation de la carte (cree une fois avec les valeurs par defaut, jamais ecrase).</summary>
        public static ReglagesApparition ChargerOuCreerReglagesApparition()
        {
            var r = AssetDatabase.LoadAssetAtPath<ReglagesApparition>(CheminReglagesApparition);
            if (r != null) return r;
            r = ScriptableObject.CreateInstance<ReglagesApparition>();
            AssetDatabase.CreateAsset(r, CheminReglagesApparition);
            AssetDatabase.SaveAssets();
            return r;
        }

        static IconeVectorielle Anneau(Transform medaillon, string nom, FormeIcone forme, float taille, Transform apres)
        {
            Transform t = medaillon.Find(nom);
            if (t == null)
            {
                t = Vide(nom, medaillon);
                Placer((RectTransform)t, Centre, Vector2.zero, new Vector2(taille, taille));
                if (apres != null) t.SetSiblingIndex(apres.GetSiblingIndex() + 1);
            }
            if (!t.TryGetComponent(out IconeVectorielle vecto)) vecto = Icone(t.gameObject);
            vecto.Forme = forme;
            return vecto;
        }

        static void RetirerOutline(Transform t)
        {
            foreach (Outline o in t.GetComponents<Outline>()) Object.DestroyImmediate(o);
        }

        /// <summary>Retire d'une liste de references les elements supprimes.</summary>
        static void SansVides(SerializedProperty liste)
        {
            for (int i = liste.arraySize - 1; i >= 0; i--)
                if (liste.GetArrayElementAtIndex(i).objectReferenceValue == null) liste.DeleteArrayElementAtIndex(i);
        }

        static IconeVectorielle Icone(GameObject go)
        {
            var icone = go.AddComponent<IconeVectorielle>();
            icone.raycastTarget = false; // la carte ne doit pas intercepter les rayons des manettes
            return icone;
        }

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
                {
                    var symbole = Icone(Vide($"Icone_{j + 1}", ligne).gameObject);
                    Placer(symbole.rectTransform, Centre, Vector2.zero, new Vector2(44f, 44f));
                    symbole.Forme = FormesParCritere[i];
                }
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
            Moderniser(racine); // fond, cadre, anneaux et symbole dessines par le code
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
