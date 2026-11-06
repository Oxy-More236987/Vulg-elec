using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }

    [SerializeField] private Animator eyeAnimator;
    [SerializeField] private string closeStateName = "close";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void SetEyeAnimator(Animator animator)
    {
        eyeAnimator = animator;
    }

    public void LoadSceneWithBlink(int sceneIndex)
    {
        StartCoroutine(Transition(sceneIndex));
    }

    private IEnumerator Transition(int sceneIndex)
    {
        yield return PlayState(closeStateName);
        yield return new WaitForEndOfFrame();

        SceneManager.LoadScene(sceneIndex);

        yield return new WaitForSeconds(2f);

        eyeAnimator.SetBool("Finish", false);
        
    }

    private IEnumerator PlayState(string stateName)
    {
        eyeAnimator.Play(stateName, 0, 0f);
        eyeAnimator.Update(0f);
        yield return null;

        while (true)
        {
            AnimatorStateInfo info = eyeAnimator.GetCurrentAnimatorStateInfo(0);

            if (!eyeAnimator.IsInTransition(0) &&
                info.IsName(stateName) &&
                info.normalizedTime >= 1f)
            {
                eyeAnimator.SetBool("Finish", true);
                break;
            }

            yield return null;
        }
        
    }


}