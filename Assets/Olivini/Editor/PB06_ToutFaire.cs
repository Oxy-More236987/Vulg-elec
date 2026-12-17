// PB06 - Tout faire d'un coup dans les deux scenes
// Menu : Olivini > PB06 - Tout faire (Tutorial_VR puis Scene Olivini)
// Pour chaque scene : ouvre la scene, applique l'ambiance PB06 (sans fenetre), sauvegarde,
// precalcule la lumiere, sauvegarde encore. Quitte le mode Play si besoin.
// La scene ouverte avant de lancer est sauvegardee avant de changer de scene.
// Peut aussi etre declenche en creant le fichier Library/PB06_ToutFaire.txt (lu au rechargement des scripts).
// Journal : Library/PB06_journal.txt (et la Console).
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Olivini.EditorTools
{
    [InitializeOnLoad]
    public static class PB06_ToutFaire
    {
        static readonly string[] Scenes = { "Assets/Scenes/Tutorial_VR.unity", "Assets/Scenes/Scene Olivini.unity" };
        const string Declencheur = "Library/PB06_ToutFaire.txt";
        const string Journal = "Library/PB06_journal.txt";
        const string CleEtape = "PB06_ToutFaire_Etape";   // -1 : inactif ; sinon index de la scene
        const string CleBake = "PB06_ToutFaire_Bake";     // true : precalcul en cours pour la scene courante
        const string CleDebutBake = "PB06_ToutFaire_DebutBake";

        static PB06_ToutFaire()
        {
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(Declencheur))
                {
                    File.Delete(Declencheur);
                    Demarrer();
                }
                else if (SessionState.GetInt(CleEtape, -1) >= 0)
                    EditorApplication.update += Tic; // reprise apres un rechargement des scripts
            };
        }

        [MenuItem("Olivini/PB06 - Tout faire (Tutorial_VR puis Scene Olivini)")]
        static void Demarrer()
        {
            if (File.Exists(Journal)) File.Delete(Journal);
            Ecrire("Debut : " + string.Join(", ", Scenes));
            SessionState.SetInt(CleEtape, 0);
            SessionState.SetBool(CleBake, false);
            EditorApplication.update -= Tic;
            EditorApplication.update += Tic;
        }

        static void Tic()
        {
            int etape = SessionState.GetInt(CleEtape, -1);
            if (etape < 0) { EditorApplication.update -= Tic; return; }

            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            if (SessionState.GetBool(CleBake, false))
            {
                if (Lightmapping.isRunning) return;
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(CleDebutBake, 0f) < 3.0) return;
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
                Ecrire("Precalcul termine et scene sauvegardee : " + Scenes[etape]);
                SessionState.SetBool(CleBake, false);
                SessionState.SetInt(CleEtape, etape + 1);
                return;
            }

            if (etape >= Scenes.Length)
            {
                SessionState.SetInt(CleEtape, -1);
                EditorApplication.update -= Tic;
                Ecrire("FIN : les deux scenes sont pretes.");
                return;
            }

            try
            {
                if (EditorSceneManager.GetActiveScene().isDirty) EditorSceneManager.SaveOpenScenes();
                var scene = EditorSceneManager.OpenScene(Scenes[etape], OpenSceneMode.Single);
                bool ok = PB06_AmbianceVisuelle.AppliquerScene(false);
                EditorSceneManager.SaveScene(scene);
                Ecrire((ok ? "Ambiance appliquee : " : "ECHEC de l'ambiance : ") + Scenes[etape]);
                if (ok && Lightmapping.BakeAsync())
                {
                    SessionState.SetBool(CleBake, true);
                    SessionState.SetFloat(CleDebutBake, (float)EditorApplication.timeSinceStartup);
                    Ecrire("Precalcul lance : " + Scenes[etape]);
                }
                else
                {
                    Ecrire("Precalcul non lance : " + Scenes[etape]);
                    SessionState.SetInt(CleEtape, etape + 1);
                }
            }
            catch (System.Exception e)
            {
                Ecrire("ERREUR sur " + Scenes[etape] + " : " + e);
                SessionState.SetInt(CleEtape, etape + 1);
            }
        }

        static void Ecrire(string texte)
        {
            Debug.Log("[PB06 Tout faire] " + texte);
            File.AppendAllText(Journal, System.DateTime.Now.ToString("HH:mm:ss") + " " + texte + "\n");
        }
    }
}
#endif
