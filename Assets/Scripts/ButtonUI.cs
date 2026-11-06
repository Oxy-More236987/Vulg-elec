using UnityEngine;

public class ButtonUI : MonoBehaviour
{

    public int index;
    public void QuitGame()
    {

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

        public void PlayGame()
    {
        SceneTransitionManager.Instance.LoadSceneWithBlink(index);
    }
}