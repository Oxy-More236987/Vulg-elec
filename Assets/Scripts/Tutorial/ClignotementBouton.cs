using System.Collections.Generic;
using UnityEngine;
using VulgElec.Phase1;

namespace VulgElec.Tutoriel
{
    /// <summary>
    /// Fait clignoter une piece du modele de manette (gachette, bouton du cote, joystick) pour montrer le bouton a utiliser.
    /// A placer sur la piece (ou n'importe ou) et a piloter par Clignoter(true/false) : depuis le tutoriel ou un UnityEvent.
    /// La teinte passe par un MaterialPropertyBlock : le materiau partage de la manette n'est jamais modifie.
    /// </summary>
    public class ClignotementBouton : MonoBehaviour
    {
        [Tooltip("Pieces du modele a faire clignoter (vide = les renderers de cet objet).")]
        [SerializeField] List<Renderer> pieces = new List<Renderer>();
        [SerializeField] Color couleur = new Color(1f, 0.85f, 0.1f);
        [Tooltip("Intensite lumineuse de la couleur allumee (emission).")]
        [SerializeField, Min(0f)] float emission = 2f;
        [Tooltip("Duree d'un cycle allume + eteint (s).")]
        [SerializeField, Min(0.1f)] float periode = 0.8f;

        bool actif;
        bool allume;

        public bool Actif => actif;

        void Awake()
        {
            if (pieces.Count == 0) pieces.AddRange(GetComponents<Renderer>());
        }

        public void Clignoter(bool oui)
        {
            if (actif == oui) return;
            actif = oui;
            if (!oui) Teinter(false);
        }

        void Update()
        {
            if (!actif) return;
            Teinter(Mathf.Repeat(Time.unscaledTime, periode) < periode * 0.5f);
        }

        void OnDisable()
        {
            if (allume) Teinter(false);
        }

        void Teinter(bool oui)
        {
            allume = oui;
            foreach (Renderer r in pieces)
            {
                if (r == null) continue;
                if (oui) Phase1Visuals.Teinter(r, couleur, emission);
                else Phase1Visuals.RetirerTeinte(r);
            }
        }
    }
}
