// Optimisation VR : reglages de rendu legers sur PC (Link) comme sur Quest
// Menu : Olivini > Optimiser le rendu VR
// Peut aussi etre declenche en creant Library/OptimisationVR.txt (lu au rechargement des scripts).
//
// Constat (diagnostic du 17/12/2026) : sur PC, le jeu utilisait le niveau de qualite "Ultra"
// (Quality URP Config : ombres 4096 px douces qualite moyenne jusqu'a 10 m, lumieres additionnelles par pixel,
// reflection probes temps reel autorisees), alors que le Quest utilise "Low" (Performance URP Config).
// Cet outil :
//   1. fait utiliser au PC le meme niveau que le Quest (Low / Performance URP Config), dans l'editeur et dans les builds ;
//   2. allege ce niveau : ombre du soleil 2048 px (au lieu de 4096), ombres douces en qualite basse.
// Tout est note dans la Console ; pour revenir en arriere : Edit > Project Settings > Quality.
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Olivini.EditorTools
{
    [InitializeOnLoad]
    public static class OptimisationVR
    {
        const string Declencheur = "Library/OptimisationVR.txt";
        const string CheminURP = "Assets/Settings/Project Configuration/Performance URP Config.asset";

        static OptimisationVR()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(Declencheur)) return;
                File.Delete(Declencheur);
                Optimiser();
            };
        }

        [MenuItem("Olivini/Optimiser le rendu VR")]
        static void Optimiser()
        {
            RenderPipelineAsset leger = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(CheminURP);
            if (leger == null) { Debug.LogError("[Optim] " + CheminURP + " introuvable."); return; }

            // 1. Niveau de qualite du Quest pour le PC aussi
            // de preference "Low" (celui du Quest) ; "Very Low" divise la resolution des textures par deux
            int niveau = -1;
            for (int i = 0; i < QualitySettings.names.Length; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) == leger && (niveau < 0 || QualitySettings.names[i] == "Low")) niveau = i;
            if (niveau < 0) { Debug.LogError("[Optim] Aucun niveau de qualite n'utilise " + CheminURP); return; }

            Object qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            var so = new SerializedObject(qs);
            SerializedProperty parPlateforme = so.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < parPlateforme.arraySize; i++)
            {
                SerializedProperty e = parPlateforme.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("first").stringValue != "Standalone") continue;
                Debug.Log("[Optim] PC : qualite " + QualitySettings.names[e.FindPropertyRelative("second").intValue] +
                          " -> " + QualitySettings.names[niveau]);
                e.FindPropertyRelative("second").intValue = niveau;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(niveau, true);

            // 2. Ombres plus legeres
            var urp = new SerializedObject(leger);
            Regler(urp, "m_MainLightShadowmapResolution", 2048);
            Regler(urp, "m_SoftShadowQuality", 1); // 1 = basse
            urp.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.SaveAssets();
            Debug.Log("[Optim] Termine : PC et Quest utilisent maintenant \"" + QualitySettings.names[niveau] + "\" (" + leger.name + ").");
        }

        static void Regler(SerializedObject so, string nom, int valeur)
        {
            SerializedProperty p = so.FindProperty(nom);
            if (p == null) { Debug.LogWarning("[Optim] Propriete " + nom + " absente."); return; }
            Debug.Log("[Optim] " + nom + " : " + p.intValue + " -> " + valeur);
            p.intValue = valeur;
        }
    }
}
#endif
