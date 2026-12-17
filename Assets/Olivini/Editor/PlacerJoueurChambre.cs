// Fait apparaitre le joueur dans la chambre de "Scene Olivini" (Chambre_Greybox)
// Menu : Olivini > Placer le joueur dans la chambre (Scene Olivini)
// Peut aussi etre declenche en creant Library/PlacerJoueur.txt (lu au rechargement des scripts) :
// ouvre alors Scene Olivini, place le XR Origin et sauvegarde la scene.
// Meme point de depart que Tutorial_VR (TutorialVRBuilder) : la chambre est au meme endroit dans les deux scenes.
#if UNITY_EDITOR
using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Olivini.EditorTools
{
    [InitializeOnLoad]
    public static class PlacerJoueurChambre
    {
        const string CheminScene = "Assets/Scenes/Scene Olivini.unity";
        const string Declencheur = "Library/PlacerJoueur.txt";
        static readonly Vector3 Depart = new Vector3(0.30f, 0f, 10.60f);
        static readonly Vector3 Regard = new Vector3(0.60f, 0f, 12.50f);

        static PlacerJoueurChambre()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(Declencheur)) return;
                File.Delete(Declencheur);
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
                Scene active = SceneManager.GetActiveScene();
                if (active.path != CheminScene)
                {
                    if (active.isDirty) { Debug.LogError("[Joueur] La scene ouverte a des changements non sauvegardes : rien fait."); return; }
                    EditorSceneManager.OpenScene(CheminScene, OpenSceneMode.Single);
                }
                if (Placer()) EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            };
        }

        [MenuItem("Olivini/Placer le joueur dans la chambre (Scene Olivini)")]
        static void Menu() => Placer();

        static bool Placer()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != CheminScene) { Debug.LogError("[Joueur] Ouvre d'abord Scene Olivini."); return false; }
            XROrigin[] rigs = Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (rigs.Length == 0) { Debug.LogError("[Joueur] Aucun XR Origin dans la scene."); return false; }

            // sol de la chambre : bas des murs de Chambre_Greybox
            Vector3 pos = Depart;
            GameObject chambre = GameObject.Find("Chambre_Greybox");
            if (chambre != null)
            {
                bool ok = false; Bounds b = new Bounds();
                foreach (Renderer r in chambre.GetComponentsInChildren<Renderer>())
                    if (r.name.StartsWith("Walls")) { if (!ok) { b = r.bounds; ok = true; } else b.Encapsulate(r.bounds); }
                if (ok) pos.y = b.min.y;
            }
            Vector3 dir = Regard - Depart; dir.y = 0f;

            Transform t = rigs[0].transform;
            Undo.RecordObject(t, "Placer le joueur dans la chambre");
            t.SetPositionAndRotation(pos, Quaternion.LookRotation(dir.normalized, Vector3.up));
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Joueur] XR Origin place dans la chambre a " + pos.ToString("F2") + ".");
            return true;
        }
    }
}
#endif
