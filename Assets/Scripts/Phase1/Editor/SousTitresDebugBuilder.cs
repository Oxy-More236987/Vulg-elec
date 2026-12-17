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
    /// de debug au style des cartes de source : Canvas monde, fond noir semi-transparent a coins coupes, police de la charte.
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
        const float Biseau = 16f;
        static readonly Color Fond = new Color(0f, 0f, 0f, 0.6f);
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
            var fond = go.AddComponent<CadreBiseaute>();
            fond.raycastTarget = false;
            fond.ModeDessin = CadreBiseaute.Mode.Surface;
            fond.Biseaux(0f, Biseau, 0f, Biseau); // coins coupes en haut a droite et en bas a gauche, comme les cartes
            fond.color = Fond;
            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 28, 14, 14);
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

            go.SetActive(false); // AlexSpeaker l'affiche seulement s'il y a un texte et que les sous-titres sont actives
            return go;
        }
    }
}
#endif
