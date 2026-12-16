using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Bouton de lancement de la journee : on l'enfonce du doigt (poke) ou on le vise et on appuie sur la gachette.
    /// Ne declenche qu'une fois par armement. Un appui quand le bouton n'est pas utilisable est signale
    /// (TentativeRefusee) pour qu'Alex explique pourquoi, au lieu de ne rien faire.
    /// </summary>
    public class LaunchButton : MonoBehaviour
    {
        [SerializeField] XRSimpleInteractable interactable;
        [Tooltip("Partie mobile du bouton : elle s'enfonce a l'appui.")]
        [SerializeField] Transform capuchon;
        [SerializeField, Min(0f)] float course = 0.008f;
        [Tooltip("Renderers qui s'allument quand le bouton indique la prochaine action.")]
        [SerializeField] List<Renderer> surbrillance = new List<Renderer>();
        [SerializeField] Color couleurEteinte = new Color(0.45f, 0.12f, 0.1f);
        [SerializeField] Color couleurAllumee = new Color(1f, 0.25f, 0.15f);

        bool arme;
        Vector3 positionHaute;
        Coroutine animation;

        public bool Utilisable { get; private set; }
        public bool Allumee { get; private set; }
        public event Action Appuye;
        public event Action TentativeRefusee;

        void Awake()
        {
            if (interactable == null) interactable = GetComponentInChildren<XRSimpleInteractable>();
            if (capuchon != null) positionHaute = capuchon.localPosition;
        }

        void OnEnable()
        {
            if (interactable != null) interactable.selectEntered.AddListener(OnSelection);
        }

        void OnDisable()
        {
            if (interactable != null) interactable.selectEntered.RemoveListener(OnSelection);
            if (capuchon != null) capuchon.localPosition = positionHaute;
            animation = null;
        }

        void Start() => Configurer(false, false);

        /// <summary>allumee : indique la prochaine action. utilisable : l'appui est accepte.</summary>
        public void Configurer(bool allumee, bool utilisable)
        {
            Allumee = allumee;
            Utilisable = utilisable;
            arme = utilisable;
            foreach (Renderer r in surbrillance) Phase1Visuals.Teinter(r, allumee ? couleurAllumee : couleurEteinte, allumee ? 2f : 0f);
        }

        /// <summary>Remet le bouton en position haute (relance).</summary>
        public void Reinitialiser()
        {
            if (animation != null) StopCoroutine(animation);
            animation = null;
            if (capuchon != null) capuchon.localPosition = positionHaute;
        }

        /// <summary>Appui, quelle que soit sa source (poke, rayon, ou verification automatique).</summary>
        public void Appuyer()
        {
            Enfoncer();
            if (!Utilisable)
            {
                TentativeRefusee?.Invoke();
                return;
            }
            if (!arme) return; // un seul lancement par armement
            arme = false;
            Appuye?.Invoke();
        }

        void OnSelection(SelectEnterEventArgs args) => Appuyer();

        void Enfoncer()
        {
            if (capuchon == null || !isActiveAndEnabled) return;
            if (animation != null) StopCoroutine(animation);
            animation = StartCoroutine(Animer());
        }

        IEnumerator Animer()
        {
            Vector3 bas = positionHaute + Vector3.down * course;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.06f)
            {
                capuchon.localPosition = Vector3.Lerp(positionHaute, bas, t);
                yield return null;
            }
            // Reste enfonce tant qu'on appuie dessus, puis remonte.
            while (interactable != null && interactable.isSelected) yield return null;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.12f)
            {
                capuchon.localPosition = Vector3.Lerp(bas, positionHaute, t);
                yield return null;
            }
            capuchon.localPosition = positionHaute;
            animation = null;
        }
    }
}
