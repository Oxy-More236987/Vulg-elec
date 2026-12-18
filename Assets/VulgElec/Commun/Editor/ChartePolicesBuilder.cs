#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using VulgElec.Phase1.EditorTools;

namespace VulgElec.Commun.EditorTools
{
    /// <summary>
    /// Charte typographique : genere les polices TextMeshPro (SDF) a partir des .ttf de Assets/VulgElec/Commun/UI/Polices,
    /// cree l'asset ChartePolices, puis pose un composant PoliceTMP (avec son role) sur chaque texte de la phase 1
    /// et du tutoriel. Idempotent : ne recree pas les polices existantes, ne change pas un role deja choisi a la main.
    /// </summary>
    public static class ChartePolicesBuilder
    {
        public const string Dossier = "Assets/VulgElec/Commun/UI/Polices";
        public const string CheminCharte = "Assets/VulgElec/Commun/UI/ChartePolices.asset";

        static readonly (string ttf, string nom)[] Polices =
        {
            ("ChakraPetch-SemiBold.ttf", "ChakraPetch-SemiBold SDF"),
            ("Lexend-Medium.ttf", "Lexend-Medium SDF"),
        };

        // Racines des objets construits par les outils de la phase 1 et du tutoriel (les autres textes ne sont pas touches).
        static readonly string[] Racines = { "Phase1_MixEnergetique", "PH_Epilogue", "PH_SousTitres", "Tutoriel_BrancherTelephone" };
        static readonly string[] Scenes = { ScenesParcours.Phase1, ScenesParcours.Tutoriel };

        [MenuItem("Vulg'elec/Interface/Appliquer la charte des polices")]
        public static void Appliquer()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string scenePrecedente = SceneManager.GetActiveScene().path;
            Construire();
            if (!Application.isBatchMode && !string.IsNullOrEmpty(scenePrecedente)) EditorSceneManager.OpenScene(scenePrecedente);
        }

        public static void ConstruireEnBatch() => Construire();

        static void Construire()
        {
            ChartePolices charte = ChargerOuCreerCharte();
            int n = 0;

            // Prefabs des placeholders (carte de source...) : le role est porte par le prefab, pas par la scene.
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Phase1SceneBuilder.DossierPlaceholders }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                GameObject racine = PrefabUtility.LoadPrefabContents(chemin);
                int avant = n;
                foreach (TMP_Text t in racine.GetComponentsInChildren<TMP_Text>(true)) if (Attacher(t, charte)) n++;
                if (n > avant) PrefabUtility.SaveAsPrefabAsset(racine, chemin);
                PrefabUtility.UnloadPrefabContents(racine);
            }

            foreach (string cheminScene in Scenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(cheminScene) == null) continue;
                Scene scene = EditorSceneManager.OpenScene(cheminScene, OpenSceneMode.Single);
                int avant = n;
                foreach (GameObject racine in scene.GetRootGameObjects().Where(g => Racines.Contains(g.name)))
                    foreach (TMP_Text t in racine.GetComponentsInChildren<TMP_Text>(true)) if (Attacher(t, charte)) n++;
                if (n > avant) EditorSceneManager.SaveScene(scene);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Polices] Charte {CheminCharte} : {n} texte(s) relies.");
        }

        /// <summary>
        /// Pose PoliceTMP sur le texte (role deduit de son nom) et applique la charte. Rend true si le texte a change.
        /// Utilise aussi par les constructeurs de scene, pour que les textes recrees gardent la charte.
        /// </summary>
        public static bool Attacher(TMP_Text t, ChartePolices charte = null)
        {
            if (t == null) return false;
            if (charte == null) charte = ChargerOuCreerCharte();
            bool nouveau = !t.TryGetComponent(out PoliceTMP p);
            if (nouveau)
            {
                // Dans une instance de prefab, le composant doit venir du prefab (traite a part).
                if (PrefabUtility.IsPartOfPrefabInstance(t)) return false;
                p = t.gameObject.AddComponent<PoliceTMP>();
            }
            var so = new SerializedObject(p);
            bool change = nouveau;
            if (so.FindProperty("charte").objectReferenceValue == null) { so.FindProperty("charte").objectReferenceValue = charte; change = true; }
            if (nouveau) so.FindProperty("role").enumValueIndex = (int)RoleParDefaut(t);
            so.ApplyModifiedPropertiesWithoutUndo();
            p.Appliquer();
            EditorUtility.SetDirty(t);
            return change;
        }

        /// <summary>Role d'apres le nom de l'objet : titres et noms courts, valeurs chiffrees, sinon texte courant.</summary>
        public static RolePolice RoleParDefaut(TMP_Text t)
        {
            string nom = t.gameObject.name;
            Transform parent = t.transform.parent;
            if (nom == "Titre" || nom == "Nom" || (parent != null && parent.name == "Evenement")) return RolePolice.Titre;
            if (nom == "Horloge" || nom.StartsWith("Valeur")) return RolePolice.TexteFort;
            return RolePolice.Texte;
        }

        public static ChartePolices ChargerOuCreerCharte()
        {
            var charte = AssetDatabase.LoadAssetAtPath<ChartePolices>(CheminCharte);
            if (charte != null) return charte;

            TMP_FontAsset titre = ChargerOuCreerPolice(Polices[0].ttf, Polices[0].nom);
            TMP_FontAsset texte = ChargerOuCreerPolice(Polices[1].ttf, Polices[1].nom);
            charte = ScriptableObject.CreateInstance<ChartePolices>();
            charte.titre = new ChartePolices.Style { police = titre, majuscules = true, remplacerEspacement = true, espacementLettres = 4f };
            charte.texte = new ChartePolices.Style { police = texte };
            charte.texteFort = new ChartePolices.Style { police = texte };
            AssetDatabase.CreateAsset(charte, CheminCharte);
            AssetDatabase.SaveAssets();
            return charte;
        }

        /// <summary>
        /// Police SDF statique (atlas pre-rempli, rien a generer sur le Quest) : ASCII, Latin-1 (accents francais),
        /// oe/OE, ponctuation typographique, euro, indices (CO2), fleches. Glyphes absents : police de secours de TextMeshPro.
        /// </summary>
        public static TMP_FontAsset ChargerOuCreerPolice(string ttf, string nom)
        {
            string chemin = $"{Dossier}/{nom}.asset";
            var existante = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(chemin);
            if (existante != null) return existante;

            var source = AssetDatabase.LoadAssetAtPath<Font>($"{Dossier}/{ttf}");
            if (source == null) { Debug.LogError($"[Polices] Fichier introuvable : {Dossier}/{ttf}"); return null; }

            TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(source, 72, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
            fa.name = nom;
            AssetDatabase.CreateAsset(fa, chemin);
            Texture2D atlas = fa.atlasTexture;
            atlas.name = nom + " Atlas";
            AssetDatabase.AddObjectToAsset(atlas, fa);
            fa.material.name = nom + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);

            fa.TryAddCharacters(JeuDeCaracteres(), out string manquants);
            fa.atlasPopulationMode = AtlasPopulationMode.Static;
            TMP_FontAsset secours = TMP_Settings.defaultFontAsset;
            if (secours != null && secours != fa) fa.fallbackFontAssetTable = new List<TMP_FontAsset> { secours };
            EditorUtility.SetDirty(atlas);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Polices] {nom} : {fa.characterTable.Count} caracteres, absents de la police : {manquants?.Length ?? 0}.");
            return fa;
        }

        static string JeuDeCaracteres()
        {
            var sb = new System.Text.StringBuilder();
            for (char c = (char)32; c <= 126; c++) sb.Append(c);
            for (char c = (char)160; c <= 255; c++) sb.Append(c);
            sb.Append("ŒœŸ‘’‚“”„–—…•‹›€™−×÷±≈≤≥°·");
            sb.Append("₀₁₂₃₄₅₆₇₈₉⁰¹²³");
            sb.Append("←↑→↓↔⇄⇆✓");
            return sb.ToString();
        }
    }
}
#endif
