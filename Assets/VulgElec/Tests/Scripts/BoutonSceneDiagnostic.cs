using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting.APIUpdating;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[MovedFrom(true, sourceNamespace: "", sourceAssembly: "Assembly-CSharp", sourceClassName: "ButtonUI")]
public class BoutonSceneDiagnostic : MonoBehaviour
{
    [SerializeField] private string cheminScene;

    public void PlayGame()
    {
        var transition = SceneTransitionManager.Instance;
        int index = SceneUtility.GetBuildIndexByScenePath(cheminScene);
        if (index >= 0)
        {
            if (transition != null) transition.LoadSceneWithBlink(index);
            else SceneManager.LoadSceneAsync(index);
            return;
        }

#if UNITY_EDITOR
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(cheminScene) != null)
        {
            if (transition != null) transition.ChargerAvecFondu(ChargerDansEditeur);
            else ChargerDansEditeur();
            return;
        }
#endif
        Debug.LogWarning($"[Diagnostic] Scène introuvable « {cheminScene} ».", this);
    }

#if UNITY_EDITOR
    private AsyncOperation ChargerDansEditeur() =>
        EditorSceneManager.LoadSceneAsyncInPlayMode(cheminScene, new LoadSceneParameters(LoadSceneMode.Single));
#endif

    public void QuitGame()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
