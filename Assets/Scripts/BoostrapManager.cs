using UnityEngine;

public class BootstrapManager : MonoBehaviour
{
    [Header("Manager Prefabs")]
    [SerializeField] private SceneTransitionManager sceneTransitionManagerPrefab;

    [SerializeField] private GameObject blinkCanvasPrefab;

    public static GameObject BlinkCanvasInstance { get; private set; }

    private void Awake()
    {
        EnsureManagers();
    }

    private void EnsureManagers()
    {
        if (SceneTransitionManager.Instance == null && sceneTransitionManagerPrefab != null)
        {
            Instantiate(sceneTransitionManagerPrefab);
        }

        if (BlinkCanvasInstance == null && blinkCanvasPrefab != null)
        {
            BlinkCanvasInstance = Instantiate(blinkCanvasPrefab);
            BlinkCanvasInstance.name = "BlinkCanvas";
            DontDestroyOnLoad(BlinkCanvasInstance);
        }

        if (SceneTransitionManager.Instance != null && BlinkCanvasInstance != null)
        {
            SceneTransitionManager.Instance.SetEyeAnimator(
                BlinkCanvasInstance.GetComponentInChildren<Animator>(true)
            );
        }
    }
}