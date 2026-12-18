using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }

    [SerializeField] private Animator eyeAnimator;
    [SerializeField, Min(0)] float fermeture = .32f;
    [SerializeField, Min(0)] float ouverture = .42f;
    [SerializeField, Min(0)] float pause = .08f;
    [SerializeField] Color couleur = Color.black;
    [SerializeField] AnimationCurve fondu = AnimationCurve.EaseInOut(0,0,1,1);
    Image[] volets;
    bool chargement;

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
        if (!eyeAnimator) return;
        eyeAnimator.enabled = false;
        volets = eyeAnimator.GetComponentsInChildren<Image>(true);
        Opacite(chargement ? 1 : 0);
    }

    public void LoadSceneWithBlink(int sceneIndex)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneIndex)) return;
        ChargerAvecFondu(() => SceneManager.LoadSceneAsync(sceneIndex));
    }

    // Les scènes de diagnostic utilisent le même fondu avec le chargeur de scènes de l’éditeur.
    internal void ChargerAvecFondu(Func<AsyncOperation> chargerScene)
    {
        if (chargement) return;
        chargement = true;
        StartCoroutine(Transition(chargerScene));
    }

    private IEnumerator Transition(Func<AsyncOperation> chargerScene)
    {
        try
        {
            yield return Animer(fermeture, true);
            yield return chargerScene();
            if (pause > 0) yield return new WaitForSecondsRealtime(pause);
            yield return Animer(ouverture, false);
        }
        finally
        {
            Opacite(0);
            chargement = false;
        }
    }

    void Opacite(float alpha)
    {
        if (volets == null) return;
        var c = couleur;
        c.a *= alpha;
        foreach (var volet in volets)
        {
            if (!volet) continue;
            volet.color = c;
            volet.raycastTarget = alpha > 0;
        }
    }

    IEnumerator Animer(float duree, bool fermer)
    {
        if (volets == null) yield break;
        for (float t = 0; t < duree; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(fondu.Evaluate(t / duree));
            Opacite(fermer ? k : 1-k);
            yield return null;
        }
        Opacite(fermer ? 1 : 0);
    }
}
