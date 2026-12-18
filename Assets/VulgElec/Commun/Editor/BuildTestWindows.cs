// Build Windows de test (pour jouer avec Link sans le cout de l'editeur)
// Construit les scènes cochées dans Build Settings vers Builds/Windows, ignoré par Git.
// Peut aussi etre declenche en creant Library/Build_Windows.txt (lu au rechargement des scripts).
// Resultat : Library/Build_resultat.txt
// Le build se fait en Mono (IL2CPP n'est pas installe) ; le reglage du projet est remis a la fin.
#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Olivini.EditorTools
{
    [InitializeOnLoad]
    public static class BuildTestWindows
    {
        const string Declencheur = "Library/Build_Windows.txt";
        const string Resultat = "Library/Build_resultat.txt";
        static readonly string Sortie = Path.GetFullPath("Builds/Windows/Vulg-elec.exe");

        static BuildTestWindows()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(Declencheur)) return;
                File.Delete(Declencheur);
                Construire();
            };
        }

        [MenuItem("Vulg'elec/Build et diagnostic/Générer un build Windows")]
        public static void Construire()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; }
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(Sortie));
            File.WriteAllText(Resultat, System.DateTime.Now.ToString("HH:mm:ss") + " Build lance : " + string.Join(", ", scenes) + "\n");
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Sortie,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            // IL2CPP n'est pas installe sur ce PC : build de test en Mono, puis on remet le reglage d'origine
            var cible = UnityEditor.Build.NamedBuildTarget.Standalone;
            ScriptingImplementation avant = PlayerSettings.GetScriptingBackend(cible);
            PlayerSettings.SetScriptingBackend(cible, ScriptingImplementation.Mono2x);
            BuildReport r;
            try { r = BuildPipeline.BuildPlayer(options); }
            finally { PlayerSettings.SetScriptingBackend(cible, avant); AssetDatabase.SaveAssets(); }
            string bilan = System.DateTime.Now.ToString("HH:mm:ss") + " " + r.summary.result + " en " +
                           r.summary.totalTime.TotalMinutes.ToString("0.0") + " min, " + r.summary.totalErrors + " erreur(s) -> " + Sortie;
            File.AppendAllText(Resultat, bilan + "\n");
            foreach (var etape in r.steps)
                foreach (var m in etape.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception)
                        File.AppendAllText(Resultat, "  " + m.content + "\n");
            Debug.Log("[Build] " + bilan);
        }
    }
}
#endif
