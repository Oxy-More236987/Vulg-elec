#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VulgElec.Phase1.EditorTools;
using VulgElec.Phase1;

namespace VulgElec.Commun.EditorTools
{
    /// <summary>
    /// Lampe de la piece allumee / eteinte selon le courant (composant LampePiece).
    /// Pour chaque scene (Tutoriel_BrancherTelephone, Phase1_MixEnergetique) :
    /// 1. precalcule la lumiere lampe ETEINTE (Lumiere_Lampe coupee, abat-jour sans emission) et en garde une copie
    ///    dans Assets/VulgElec/Commun/Chambre/Lumiere/&lt;scene&gt;/ (lightmaps, reflets) + les Light Probes dans le composant ;
    /// 2. precalcule la lumiere lampe ALLUMEE (eclairage normal de la scene, comme PB06) ;
    /// 3. cree l'objet racine « LampePiece » et le relie (Olivini : a Phase1Ambiance, allumee au demarrage ;
    ///    Tutoriel_BrancherTelephone : eteinte des le debut, il n'y a pas encore de courant).
    /// A relancer apres tout nouveau precalcul (PB06) ou apres TutorialVRBuilder. Quelques minutes.
    /// </summary>
    public static class LampePieceBuilder
    {
        const string NomRacine = "LampePiece";
        const string CheminLampe = "Chambre_Greybox/Interior/Misc/StandingLamp_01";
        const string NomAbatJour = "Cover_01";
        const string NomLumiere = "Lumiere_Lampe";
        const string CheminReglages = "Assets/VulgElec/Commun/Chambre/Reglages/LS_Olivini_Quest.lighting";
        const string DossierCopies = "Assets/VulgElec/Commun/Chambre/Lumiere";

        static readonly (string chemin, bool allumee)[] Scenes =
        {
            (ScenesParcours.Tutoriel, false),
            (ScenesParcours.Phase1, true),
        };

        [MenuItem("Vulg'elec/Chambre/Précalculer les deux états de la lampe")]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string scenePrecedente = SceneManager.GetActiveScene().path;
            Construire();
            if (!string.IsNullOrEmpty(scenePrecedente)) EditorSceneManager.OpenScene(scenePrecedente);
        }

        public static void ConstruireEnBatch() => Construire();

        static void Construire()
        {
            foreach (var (chemin, allumee) in Scenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(chemin) == null) continue;
                try { Traiter(chemin, allumee); }
                catch (System.Exception e) { Debug.LogError($"[Lampe] {chemin} : {e}"); }
            }
            AssetDatabase.SaveAssets();
        }

        static void Traiter(string chemin, bool allumeeAuDemarrage)
        {
            Scene scene = EditorSceneManager.OpenScene(chemin, OpenSceneMode.Single);
            GameObject ancien = scene.GetRootGameObjects().FirstOrDefault(g => g.name == NomRacine);
            if (ancien != null) Object.DestroyImmediate(ancien);

            Transform lampe = Trouver(scene, CheminLampe);
            Renderer abatJour = lampe != null ? lampe.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == NomAbatJour) : null;
            Light lumiere = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(l => l.name == NomLumiere);
            if (lumiere == null) throw new System.Exception($"« {NomLumiere} » introuvable : lancer d'abord Olivini > PB06 - Appliquer l'ambiance visuelle.");
            if (abatJour == null) Debug.LogWarning($"[Lampe] Abat-jour {CheminLampe}/.../{NomAbatJour} introuvable : seule la lumiere sera eteinte.");
            ReflectionProbe[] reflets = Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID)
                .Where(p => p.mode == UnityEngine.Rendering.ReflectionProbeMode.Baked).ToArray();

            var reglages = AssetDatabase.LoadAssetAtPath<LightingSettings>(CheminReglages);
            if (reglages != null) Lightmapping.lightingSettings = reglages;

            // --- 1. Lampe eteinte
            Material matAbatJour = abatJour != null ? abatJour.sharedMaterial : null;
            MaterialGlobalIlluminationFlags gi = matAbatJour != null ? matAbatJour.globalIlluminationFlags : MaterialGlobalIlluminationFlags.None;
            bool lumiereActive = lumiere.enabled;
            Texture2D[] lightmapsEteinte;
            float[] sondesEteinte;
            Texture[] refletsEteinte;
            List<Vector4> plan;
            try
            {
                lumiere.enabled = false;
                if (matAbatJour != null) matAbatJour.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                if (!Lightmapping.Bake()) throw new System.Exception("precalcul « lampe eteinte » echoue.");

                string dossier = $"{DossierCopies}/{scene.name}";
                if (AssetDatabase.IsValidFolder(dossier)) AssetDatabase.DeleteAsset(dossier);
                CreerDossier(dossier);
                lightmapsEteinte = LightmapSettings.lightmaps.Select(d => Copier<Texture2D>(d.lightmapColor, dossier)).ToArray();
                sondesEteinte = LightmapSettings.lightProbes != null ? LampePiece.DepuisSH(LightmapSettings.lightProbes.bakedProbes) : new float[0];
                refletsEteinte = reflets.Select(p => Copier<Texture>(p.bakedTexture, dossier)).ToArray();
                plan = Plan(scene);
            }
            finally
            {
                lumiere.enabled = lumiereActive;
                if (matAbatJour != null) { matAbatJour.globalIlluminationFlags = gi; EditorUtility.SetDirty(matAbatJour); }
            }

            // --- 2. Lampe allumee (eclairage normal de la scene)
            if (!Lightmapping.Bake()) throw new System.Exception("precalcul « lampe allumee » echoue.");
            if (!plan.SequenceEqual(Plan(scene)))
                Debug.LogWarning($"[Lampe] {chemin} : la repartition des lightmaps differe entre les deux precalculs ; l'eclairage eteint risque d'etre decale.");
            if (lightmapsEteinte.Length != LightmapSettings.lightmaps.Length)
                Debug.LogWarning($"[Lampe] {chemin} : {lightmapsEteinte.Length} lightmap(s) eteinte(s) pour {LightmapSettings.lightmaps.Length} allumee(s).");

            // --- 3. Composant
            var go = new GameObject(NomRacine);
            SceneManager.MoveGameObjectToScene(go, scene);
            var composant = go.AddComponent<LampePiece>();
            var so = new SerializedObject(composant);
            so.FindProperty("allumeeAuDemarrage").boolValue = allumeeAuDemarrage;
            so.FindProperty("abatJour").objectReferenceValue = abatJour;
            Remplir(so.FindProperty("lightmapsEteinte"), lightmapsEteinte);
            Remplir(so.FindProperty("reflets"), reflets);
            Remplir(so.FindProperty("refletsEteinte"), refletsEteinte);
            SerializedProperty sondes = so.FindProperty("sondesEteinte");
            sondes.arraySize = sondesEteinte.Length;
            for (int i = 0; i < sondesEteinte.Length; i++) sondes.GetArrayElementAtIndex(i).floatValue = sondesEteinte[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            int relies = 0;
            foreach (Phase1Ambiance a in Object.FindObjectsByType<Phase1Ambiance>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var sa = new SerializedObject(a);
                sa.FindProperty("lampe").objectReferenceValue = composant;
                sa.ApplyModifiedPropertiesWithoutUndo();
                relies++;
            }

            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Lampe] {chemin} : {lightmapsEteinte.Length} lightmap(s), {sondesEteinte.Length / 27} sonde(s), {reflets.Length} reflet(s) " +
                      $"precalcules lampe eteinte ; {(allumeeAuDemarrage ? "allumee" : "eteinte")} au demarrage ; {relies} Phase1Ambiance relie(s).");
        }

        /// <summary>Repartition des objets dans les lightmaps (index + zone), pour verifier que les deux precalculs concordent.</summary>
        static List<Vector4> Plan(Scene scene)
        {
            var plan = new List<Vector4>();
            foreach (GameObject racine in scene.GetRootGameObjects())
                foreach (MeshRenderer r in racine.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.lightmapIndex >= 0) plan.Add(new Vector4(r.lightmapIndex, r.lightmapScaleOffset.x, r.lightmapScaleOffset.z, r.lightmapScaleOffset.w));
            return plan;
        }

        static T Copier<T>(Object source, string dossier) where T : Object
        {
            string chemin = source != null ? AssetDatabase.GetAssetPath(source) : null;
            if (string.IsNullOrEmpty(chemin)) return null;
            string cible = $"{dossier}/LampeEteinte_{Path.GetFileName(chemin)}";
            if (!AssetDatabase.CopyAsset(chemin, cible)) { Debug.LogWarning($"[Lampe] Copie impossible : {chemin}"); return null; }
            return AssetDatabase.LoadAssetAtPath<T>(cible);
        }

        static void Remplir(SerializedProperty p, Object[] valeurs)
        {
            p.arraySize = valeurs.Length;
            for (int i = 0; i < valeurs.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = valeurs[i];
        }

        static Transform Trouver(Scene scene, string chemin)
        {
            string[] parties = chemin.Split(new[] { '/' }, 2);
            GameObject racine = scene.GetRootGameObjects().FirstOrDefault(g => g.name == parties[0]);
            return racine == null ? null : parties.Length == 1 ? racine.transform : racine.transform.Find(parties[1]);
        }

        static void CreerDossier(string chemin)
        {
            string parent = Path.GetDirectoryName(chemin).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent)) CreerDossier(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(chemin));
        }
    }
}
#endif
