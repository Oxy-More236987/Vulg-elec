#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>
    /// Remplace les bulles de dialogue 3D (quads « Fond » / « FondAide » + textes 3D) de PH_SousTitres par des sous-titres
    /// de debug : Canvas monde, bande noire peu opaque en fondu sur les cotes avec un filet blanc au-dessus et en dessous,
    /// police de la charte, meme animation d'apparition que les cartes de source (ApparitionUI).
    /// Masques par defaut : la case « Afficher Sous Titres » de l'AlexSpeaker les reactive (y compris en Play Mode).
    /// Les noms « Fond », « SousTitre », « FondAide », « Aide » sont gardes : TutorialVRBuilder les retrouve par leur nom.
    /// Idempotent : relancer l'outil reconstruit le panneau a l'identique.
    /// </summary>
    public static class SousTitresDebugBuilder
    {
        const string NomRacine = "PH_SousTitres";
        static readonly string[] Scenes = { Phase1SceneBuilder.CheminScene, "Assets/Scenes/Tutorial_VR.unity" };

        // Tailles en pixels du Canvas ; 1 px = 1 mm dans le monde (panneau de 0,9 m, comme les anciennes bulles).
        const float Echelle = 0.001f;
        const float Largeur = 900f;
        const float TailleSousTitre = 30f;
        const float TailleAide = 24f;
        const float EpaisseurLigne = 2f;
        const float FonduCotes = 0.2f; // part de la largeur en fondu, de chaque cote
        const string CheminFondu = Phase1SceneBuilder.DossierMateriaux + "/PH_T_FonduCotes.png";
        static readonly Color Fond = new Color(0f, 0f, 0f, 0.35f);
        static readonly Color CouleurAide = new Color(1f, 0.85f, 0.3f);

        public struct Elements
        {
            public TMP_Text sousTitre, aide;
            public GameObject fondSousTitre, fondAide;
        }

        [MenuItem("Vulg'elec/Phase 1/Remplacer les bulles par les sous-titres de debug")]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string scenePrecedente = SceneManager.GetActiveScene().path;
            Migrer();
            if (!string.IsNullOrEmpty(scenePrecedente)) EditorSceneManager.OpenScene(scenePrecedente);
        }

        public static void ConstruireEnBatch() => Migrer();

        static void Migrer()
        {
            foreach (string chemin in Scenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(chemin) == null) continue;
                Scene scene = EditorSceneManager.OpenScene(chemin, OpenSceneMode.Single);
                GameObject st = scene.GetRootGameObjects().FirstOrDefault(g => g.name == NomRacine);
                if (st == null) { Debug.LogWarning($"[Sous-titres] {NomRacine} introuvable dans {chemin}."); continue; }

                Elements e = Construire(st.transform);
                int relies = 0;
                foreach (AlexSpeaker speaker in Object.FindObjectsByType<AlexSpeaker>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                {
                    if (speaker.gameObject.scene != scene) continue;
                    Relier(speaker, e);
                    relies++;
                }
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Sous-titres] {chemin} : bulles remplacees, {relies} AlexSpeaker relie(s).");
            }
        }

        /// <summary>Branche les sous-titres sur un AlexSpeaker (sans toucher a sa case « Afficher Sous Titres »).</summary>
        public static void Relier(AlexSpeaker speaker, Elements e)
        {
            var so = new SerializedObject(speaker);
            so.FindProperty("sousTitre").objectReferenceValue = e.sousTitre;
            so.FindProperty("fondSousTitre").objectReferenceValue = e.fondSousTitre;
            so.FindProperty("texteAide").objectReferenceValue = e.aide;
            so.FindProperty("fondAide").objectReferenceValue = e.fondAide;
            so.FindProperty("couleurFond").colorValue = Fond;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(speaker);
        }

        /// <summary>Vide la racine des sous-titres (bulles comprises) et y construit le panneau de debug.</summary>
        public static Elements Construire(Transform racine)
        {
            // Retire tout ce qui est visuel sous la racine (anciennes bulles, ancien panneau) ; LazyFollow, AudioSource
            // et AlexSpeaker de la racine elle-meme sont gardes.
            for (int i = racine.childCount - 1; i >= 0; i--) Object.DestroyImmediate(racine.GetChild(i).gameObject);

            var canvasGo = new GameObject("CanvasSousTitres", typeof(RectTransform));
            canvasGo.transform.SetParent(racine, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvasGo.transform;
            rt.localPosition = Vector3.zero;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one * Echelle;
            rt.sizeDelta = new Vector2(Largeur, 300f);

            // Pile verticale : aide au-dessus, sous-titre en bas. Le bas reste fixe, la pile grandit vers le haut.
            var pile = new GameObject("Pile", typeof(RectTransform));
            pile.transform.SetParent(rt, false);
            var rtPile = (RectTransform)pile.transform;
            rtPile.anchorMin = rtPile.anchorMax = new Vector2(0.5f, 0.5f);
            rtPile.pivot = new Vector2(0.5f, 0f);
            rtPile.anchoredPosition = new Vector2(0f, -40f);
            rtPile.sizeDelta = new Vector2(Largeur, 0f);
            var vlg = pile.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.LowerCenter;
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            pile.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var e = new Elements();
            e.fondAide = Panneau("FondAide", rtPile, "Aide", TailleAide, CouleurAide, out e.aide);
            e.fondSousTitre = Panneau("Fond", rtPile, "SousTitre", TailleSousTitre, Color.white, out e.sousTitre);
            return e;
        }

        static GameObject Panneau(string nom, Transform parent, string nomTexte, float taille, Color couleur, out TMP_Text texte)
        {
            var go = new GameObject(nom, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            // Bande noire peu opaque qui s'efface en fondu sur les cotes, filet blanc au-dessus et en dessous.
            Sprite fondu = SpriteFondu();
            var fond = go.AddComponent<Image>();
            fond.sprite = fondu;
            fond.raycastTarget = false;
            fond.color = Fond;
            Ligne(go.transform, "LigneHaut", fondu, 1f);
            Ligne(go.transform, "LigneBas", fondu, 0f);
            var vlg = go.AddComponent<VerticalLayoutGroup>();
            int marge = Mathf.RoundToInt(Largeur * FonduCotes * 0.6f); // texte dans la partie bien opaque
            vlg.padding = new RectOffset(marge, marge, 14, 14);
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var goTexte = new GameObject(nomTexte, typeof(RectTransform));
            goTexte.transform.SetParent(go.transform, false);
            var t = goTexte.AddComponent<TextMeshProUGUI>();
            t.text = string.Empty;
            t.fontSize = taille;
            t.color = couleur;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            ChartePolicesBuilder.Attacher(t); // meme police que les cartes de source (charte Phase1_ChartePolices, role Texte)
            texte = t;

            // Meme animation d'apparition / disparition que les cartes des centrales (asset de reglages partage).
            var groupe = go.AddComponent<CanvasGroup>();
            groupe.blocksRaycasts = false;
            groupe.interactable = false;
            var soA = new SerializedObject(go.AddComponent<ApparitionUI>());
            soA.FindProperty("reglages").objectReferenceValue = CarteSourceBuilder.ChargerOuCreerReglagesApparition();
            soA.FindProperty("groupe").objectReferenceValue = groupe;
            soA.ApplyModifiedPropertiesWithoutUndo();

            go.SetActive(false); // AlexSpeaker l'affiche seulement s'il y a un texte et que les sous-titres sont actives
            return go;
        }

        /// <summary>Filet blanc fin, colle au bord haut (y = 1) ou bas (y = 0) du fond, hors mise en page.</summary>
        static void Ligne(Transform parent, string nom, Sprite fondu, float y)
        {
            var go = new GameObject(nom, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, y);
            rt.anchorMax = new Vector2(1f, y);
            rt.pivot = new Vector2(0.5f, y);
            rt.sizeDelta = new Vector2(0f, EpaisseurLigne);
            var image = go.AddComponent<Image>();
            image.sprite = fondu;
            image.color = Color.white;
            image.raycastTarget = false;
        }

        /// <summary>Degrade horizontal blanc : opaque au centre, transparent aux deux bouts (teinte par la couleur de l'Image).</summary>
        static Sprite SpriteFondu()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CheminFondu);
            if (sprite != null) return sprite;
            const int n = 256;
            var t = new Texture2D(n, 1, TextureFormat.RGBA32, false);
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / FonduCotes);
                t.SetPixel(x, 0, new Color(1f, 1f, 1f, a));
            }
            System.IO.File.WriteAllBytes(CheminFondu, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(CheminFondu);
            var imp = (TextureImporter)AssetImporter.GetAtPath(CheminFondu);
            imp.textureType = TextureImporterType.Sprite;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(CheminFondu);
        }
    }
}
#endif
