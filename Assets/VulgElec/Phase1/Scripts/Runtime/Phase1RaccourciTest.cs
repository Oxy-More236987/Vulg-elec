using UnityEngine;
using UnityEngine.InputSystem;
using VulgElec.Commun;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Raccourci de test du scenario, sur le bouton principal de la manette (A a droite, X a gauche ;
    /// touche 1 dans le simulateur XR) :
    ///  - appui : passe la replique d'Alex ou la carte en cours ;
    ///  - maintien : le jeu avance plus vite (Time.timeScale) tant que le bouton reste enfonce.
    /// Decocher « Actif » pour le desactiver (version jouee par les eleves).
    /// </summary>
    public class Phase1RaccourciTest : MonoBehaviour
    {
        [Tooltip("Raccourci de test. Decocher pour la version jouee par les eleves.")]
        [SerializeField] bool actif = true;
        [SerializeField] InputAction bouton = new InputAction("Passer / accelerer", InputActionType.Button);
        [SerializeField] Narrateur alex;
        [SerializeField] SourceCardPanel cartes;

        [Header("Maintien : avance rapide")]
        [SerializeField, Min(0.1f)] float maintienAvantAcceleration = 0.5f;
        [SerializeField, Range(1f, 10f)] float vitesseAcceleree = 4f;

        float debutAppui = -1f;
        bool accelere;
        float echelleAvant = 1f;

        /// <summary>Active ou desactive le raccourci en cours de jeu.</summary>
        public bool Actif
        {
            get => actif;
            set
            {
                actif = value;
                if (!actif) Relacher();
            }
        }

        public bool Accelere => accelere;

        void Reset() => BoutonsParDefaut();

        /// <summary>Bouton A (main droite) et X (main gauche) ; touche 1 dans le simulateur XR.</summary>
        public void BoutonsParDefaut()
        {
            bouton = new InputAction("Passer / accelerer", InputActionType.Button);
            bouton.AddBinding("<XRController>{RightHand}/primaryButton");
            bouton.AddBinding("<XRController>{LeftHand}/primaryButton");
        }

        void OnEnable()
        {
            if (bouton == null || bouton.bindings.Count == 0) BoutonsParDefaut();
            bouton.Enable();
        }

        void OnDisable()
        {
            bouton.Disable();
            Relacher();
        }

        void Update()
        {
            if (!actif) return;
            if (bouton.WasPressedThisFrame())
            {
                debutAppui = Time.unscaledTime;
                alex?.Passer();
                cartes?.Passer();
            }
            if (bouton.IsPressed() && debutAppui >= 0f)
            {
                if (!accelere && Time.unscaledTime - debutAppui >= maintienAvantAcceleration)
                {
                    accelere = true;
                    echelleAvant = Time.timeScale;
                    Time.timeScale = vitesseAcceleree;
                }
            }
            else if (debutAppui >= 0f) Relacher();
        }

        void Relacher()
        {
            debutAppui = -1f;
            if (!accelere) return;
            accelere = false;
            Time.timeScale = echelleAvant;
        }
    }
}
