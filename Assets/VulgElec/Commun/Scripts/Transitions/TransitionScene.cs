using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace VulgElec.Commun
{
    /// <summary>
    /// Charge une seule fois la destination configurée dans la scène. Le fondu est géré par SceneTransitionManager.
    /// </summary>
    [MovedFrom(true, sourceNamespace: "VulgElec.Phase1", sourceAssembly: "Assembly-CSharp", sourceClassName: "Phase1Transition")]
    public class TransitionScene : MonoBehaviour
    {
        [Tooltip("Chemin de la scène suivante dans la liste des scènes du build.")]
        [SerializeField] string sceneSuivante;
        [Tooltip("Signal de fin de phase (pour brancher autre chose sans toucher au code).")]
        [SerializeField] UnityEvent finDePhase = new UnityEvent();
        [Tooltip("Desactiver pour tester la phase seule sans changer de scene.")]
        [SerializeField] bool chargerLaScene = true;

        public bool Declenchee { get; private set; }
        public string SceneSuivante => sceneSuivante;
        public UnityEvent FinDePhase => finDePhase;

        public int IndexSceneSuivante => string.IsNullOrEmpty(sceneSuivante) ? -1 : SceneUtility.GetBuildIndexByScenePath(sceneSuivante);

        public void Declencher()
        {
            if (Declenchee) return;
            Declenchee = true;
            finDePhase?.Invoke();
            if (!chargerLaScene) return;

            int index = IndexSceneSuivante;
            if (index < 0)
            {
                Debug.LogWarning($"[Transition] : la scene suivante « {sceneSuivante} » n'est pas dans les Build Settings. " +
                                 "Ajoute-la ou renseigne le bon chemin sur TransitionScene.");
                return;
            }
            Debug.Log($"[Transition] : transition vers {sceneSuivante} (index {index}).");
            if (SceneTransitionManager.Instance != null) SceneTransitionManager.Instance.LoadSceneWithBlink(index);
            else SceneManager.LoadScene(index);
        }
    }
}
