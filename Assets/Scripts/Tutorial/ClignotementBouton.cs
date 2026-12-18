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
        [SerializeField, Range(1,6)] int succesPourMaitrise = 3;
        [SerializeField, Range(0,1)] float plancher = .12f;
        int succes;
        Color[] origines;
        public void Ajuster(int delta) => succes = Mathf.Clamp(succes + delta, 0, succesPourMaitrise);

        public bool Actif => actif;

        void Awake()
        {
            if (pieces.Count == 0) pieces.AddRange(GetComponents<Renderer>());
            origines = pieces.ConvertAll(Phase1Visuals.CouleurDeBase).ToArray();
        }

        public void Clignoter(bool oui)
        {
            if (actif == oui) return;
            actif = oui;
            if (!oui) Restaurer();
        }

        void Update()
        {
            if (!actif || succes >= succesPourMaitrise) return;
            float onde = .5f - .5f * Mathf.Cos(Time.unscaledTime * 2 * Mathf.PI / periode);
            float k = Mathf.Pow(1f - (float)succes / succesPourMaitrise, 2) * Mathf.Lerp(plancher, 1, onde);
            for (int i = 0; i < pieces.Count; i++)
                if (pieces[i]) Phase1Visuals.Teinter(pieces[i], Color.Lerp(origines[i], couleur, k), emission * k);
        }

        void OnDisable() => Restaurer();

        void Restaurer()
        {
            foreach (var r in pieces) if (r) Phase1Visuals.RetirerTeinte(r);
        }
    }
}
