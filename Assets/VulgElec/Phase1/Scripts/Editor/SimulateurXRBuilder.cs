#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VulgElec.Commun;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>
    /// Jouer sans casque : ajoute le simulateur officiel d'XRI (XR Interaction Simulator) a la scene ouverte.
    /// Clavier / souris pilotent la tete et les deux manettes (aide affichee a l'ecran en Play Mode).
    /// L'objet est marque EditorOnly : il est retire de tous les builds, le Quest n'est pas concerne.
    /// </summary>
    public static class SimulateurXRBuilder
    {
        const string CheminPrefab = "Assets/Samples/XR Interaction Toolkit/3.5.1/XR Interaction Simulator/XR Interaction Simulator.prefab";
        const string Nom = "Simulateur XR (sans casque, editeur seulement)";
        const string CheminOlivini = ScenesParcours.Phase1;

        [MenuItem("Vulg'elec/Simulateur XR/Ajouter a la scene ouverte")]
        public static void AjouterMenu() => Ajouter(SceneManager.GetActiveScene());

        [MenuItem("Vulg'elec/Simulateur XR/Retirer de la scene ouverte")]
        public static void RetirerMenu()
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject racine in scene.GetRootGameObjects())
                if (racine.name == Nom) Undo.DestroyObjectImmediate(racine);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        public static GameObject Ajouter(Scene scene)
        {
            foreach (GameObject racine in scene.GetRootGameObjects())
                if (racine.name == Nom) { Debug.Log("[Simulateur XR] Deja present dans " + scene.name); return racine; }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
            if (prefab == null) { Debug.LogError("[Simulateur XR] Prefab introuvable : " + CheminPrefab + " (Package Manager > XR Interaction Toolkit > Samples)."); return null; }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = Nom;
            instance.tag = "EditorOnly";
            Undo.RegisterCreatedObjectUndo(instance, "Simulateur XR");
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Simulateur XR] Ajoute a " + scene.name);
            return instance;
        }

        /// <summary>Ligne de commande : ajoute le simulateur a la scene Olivini et l'enregistre.</summary>
        public static void AjouterOliviniEnBatch()
        {
            Scene scene = EditorSceneManager.OpenScene(CheminOlivini, OpenSceneMode.Single);
            if (Ajouter(scene) != null) EditorSceneManager.SaveScene(scene);
        }
    }
}
#endif
