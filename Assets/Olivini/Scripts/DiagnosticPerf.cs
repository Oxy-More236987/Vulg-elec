// Diagnostic de performance (editeur uniquement, rien dans le build)
// En mode Play, mesure toutes les 5 secondes : images par seconde, images trop lentes pour le casque,
// temps du thread principal et du rendu, nombre de draw calls et de triangles, et le pire pic.
// Ecrit dans Library/DiagnosticPerf.txt (et la Console si les images sont trop lentes).
// Pour le couper : Olivini > Diagnostic perf (activer / couper).
#if UNITY_EDITOR
using System.IO;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Olivini
{
    public class DiagnosticPerf : MonoBehaviour
    {
        const string Cle = "Olivini_DiagnosticPerf";
        const string Fichier = "Library/DiagnosticPerf.txt";
        const float Periode = 5f;

        ProfilerRecorder principal, rendu, attenteGpu, batches, setPass, triangles;
        float debut, pire, cumul;
        int images, lentes;
        double sPrincipal, sRendu, sAttente;
        long maxBatches, maxSetPass, maxTri;
        readonly FrameTiming[] timings = new FrameTiming[1];
        int nGpu;

        [MenuItem("Olivini/Diagnostic perf (activer - couper)")]
        static void Basculer()
        {
            bool actif = !EditorPrefs.GetBool(Cle, true);
            EditorPrefs.SetBool(Cle, actif);
            Debug.Log("[Perf] Diagnostic " + (actif ? "active" : "coupe") + " pour les prochains Play.");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Demarrer()
        {
            if (!EditorPrefs.GetBool(Cle, true)) return;
            var go = new GameObject("DiagnosticPerf") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<DiagnosticPerf>();
            File.AppendAllText(Fichier, "\n=== Play " + System.DateTime.Now.ToString("HH:mm:ss") +
                " | cible casque : " + (1000f / Mathf.Max(60f, XRFrequence())).ToString("0.0") + " ms par image\n");
        }

        static float XRFrequence()
        {
            return 72f; // frequence par defaut du Quest 2 avec Link
        }

        void OnEnable()
        {
            principal = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            rendu = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", 15);
            attenteGpu = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread", 15);
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            debut = Time.unscaledTime;
        }

        void OnDisable()
        {
            principal.Dispose(); rendu.Dispose(); attenteGpu.Dispose();
            batches.Dispose(); setPass.Dispose(); triangles.Dispose();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float cible = 1f / XRFrequence();
            images++;
            cumul += dt;
            if (dt > cible * 1.5f) lentes++;
            if (dt > pire) pire = dt;
            sPrincipal += principal.LastValue * 1e-6;
            sRendu += rendu.LastValue * 1e-6;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0) { sAttente += timings[0].gpuFrameTime; nGpu++; }
            maxBatches = System.Math.Max(maxBatches, batches.LastValue);
            maxSetPass = System.Math.Max(maxSetPass, setPass.LastValue);
            maxTri = System.Math.Max(maxTri, triangles.LastValue);

            if (Time.unscaledTime - debut < Periode) return;
            string ligne = System.DateTime.Now.ToString("HH:mm:ss") + " " + SceneManager.GetActiveScene().name +
                " | " + (images / cumul).ToString("0") + " img/s, " + (100f * lentes / images).ToString("0") + "% trop lentes, pire " +
                (pire * 1000f).ToString("0") + " ms | principal " + (sPrincipal / images).ToString("0.0") + " ms, rendu " +
                (sRendu / images).ToString("0.0") + " ms, carte graphique " + (nGpu > 0 ? (sAttente / nGpu).ToString("0.0") + " ms" : "n/d") + " | batches " +
                maxBatches + ", setpass " + maxSetPass + ", triangles " + maxTri;
            File.AppendAllText(Fichier, ligne + "\n");
            if (lentes > images / 10) Debug.LogWarning("[Perf] " + ligne);

            debut = Time.unscaledTime; images = 0; lentes = 0; pire = 0; cumul = 0;
            sPrincipal = sRendu = sAttente = 0; nGpu = 0; maxBatches = maxSetPass = maxTri = 0;
        }
    }
}
#endif
