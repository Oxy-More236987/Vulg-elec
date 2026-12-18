using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Raccord de fin de phase 1 : envoie uniquement le signal de fin et charge la scene suivante, une seule fois.
    /// Utilise le SceneTransitionManager du projet (fondu « clignement ») s'il est present.
    /// Aucune donnee de la phase 1 (sources, ordre, resultats) n'est transmise.
    /// </summary>
    public class Phase1Transition : MonoBehaviour
    {
        public const string CheminSceneParDefaut = "Assets/Scenes/TestChaineElectrique.unity";
        [Tooltip("Chemin de la scene suivante (phase 2). Elle doit figurer dans les Build Profiles / Build Settings.")]
        [SerializeField] string sceneSuivante = CheminSceneParDefaut;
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
                Debug.LogWarning($"[Phase 1] Fin de phase : la scene suivante « {sceneSuivante} » n'est pas dans les Build Settings. " +
                                 "Ajoute-la ou renseigne le bon chemin sur Phase1Transition.");
                return;
            }
            Debug.Log($"[Phase 1] Fin de phase : transition vers {sceneSuivante} (index {index}).");
            if (SceneTransitionManager.Instance != null) SceneTransitionManager.Instance.LoadSceneWithBlink(index);
            else SceneManager.LoadScene(index);
        }
    }
}
