using System;
using System.Collections.Generic;
using Unity.VRTemplate;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Molette de lancement : reutilise XRKnob du template VR (0 -> 90 degres = un quart de tour).
    /// Ne declenche qu'une fois par armement ; refuse la saisie quand elle n'est pas utilisable.
    /// </summary>
    public class LaunchKnob : MonoBehaviour, IXRSelectFilter
    {
        [SerializeField] XRKnob molette;
        [Tooltip("Valeur de la molette (0..1) a atteindre pour lancer l'essai.")]
        [SerializeField, Range(0.5f, 1f)] float seuilLancement = 0.95f;
        [Tooltip("Renderers qui s'allument quand la molette indique la prochaine action.")]
        [SerializeField] List<Renderer> surbrillance = new List<Renderer>();
        [SerializeField] Color couleurEteinte = new Color(0.25f, 0.25f, 0.28f);
        [SerializeField] Color couleurAllumee = new Color(1f, 0.75f, 0.1f);

        bool arme;
        bool tentativeEnCours;

        public bool Utilisable { get; private set; }
        public bool Allumee { get; private set; }
        public event Action Tournee;
        public event Action TentativeRefusee;
        public event Action Saisie;

        public bool canProcess => isActiveAndEnabled;

        void Awake()
        {
            if (molette == null) molette = GetComponentInChildren<XRKnob>();
        }

        void OnEnable()
        {
            molette.selectFilters.Add(this);
            molette.onValueChange.AddListener(OnValeur);
            molette.selectEntered.AddListener(_ => Saisie?.Invoke());
        }

        void OnDisable()
        {
            molette.selectFilters.Remove(this);
            molette.onValueChange.RemoveListener(OnValeur);
        }

        void Start()
        {
            molette.value = 0f;
            Configurer(false, false);
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Utilisable;

        /// <summary>allumee : indique la prochaine action. utilisable : la saisie est acceptee.</summary>
        public void Configurer(bool allumee, bool utilisable)
        {
            Allumee = allumee;
            Utilisable = utilisable;
            arme = utilisable;
            if (!utilisable && molette.isSelected && molette.interactionManager != null)
                molette.interactionManager.CancelInteractableSelection((IXRSelectInteractable)molette);
            foreach (Renderer r in surbrillance) Phase1Visuals.Teinter(r, allumee ? couleurAllumee : couleurEteinte, allumee ? 2f : 0f);
        }

        public void Reinitialiser()
        {
            molette.value = 0f;
        }

        void OnValeur(float v)
        {
            if (!arme || !Utilisable || v < seuilLancement) return;
            arme = false; // un seul lancement par armement, meme si la valeur oscille autour du seuil
            Tournee?.Invoke();
        }

        void Update()
        {
            bool tente = false;
            if (!Utilisable)
            {
                foreach (IXRHoverInteractor h in molette.interactorsHovering)
                    if (h is IXRSelectInteractor s && s.isSelectActive) { tente = true; break; }
            }
            if (tente && !tentativeEnCours) TentativeRefusee?.Invoke();
            tentativeEnCours = tente;
        }
    }
}
