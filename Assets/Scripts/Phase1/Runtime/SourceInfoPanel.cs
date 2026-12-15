using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Petit panneau d'informations sur une source de production (puissance, pilotable, depend de, CO2).
    /// Il apparait quand le pointeur d'une manette (ou une main) survole la source, ou quand on tient la source
    /// et qu'on la regarde directement. Un seul panneau, place au-dessus de la source et tourne vers le joueur.
    /// Le texte vient de SourceFiche (chiffres des reglages d'equilibrage).
    /// </summary>
    public class SourceInfoPanel : MonoBehaviour
    {
        [SerializeField] Transform panneau;
        [SerializeField] TMP_Text texte;
        [Tooltip("Angle maximal (degres) entre le regard et la source tenue pour afficher ses informations.")]
        [SerializeField, Range(5f, 60f)] float angleRegard = 22f;
        [SerializeField, Min(0.1f)] float distanceRegardMax = 1.2f;
        [Tooltip("Hauteur du panneau au-dessus du haut de la source (m).")]
        [SerializeField] float marge = 0.06f;
        [Tooltip("Le panneau reste encore un instant apres la fin du survol (evite le clignotement).")]
        [SerializeField, Min(0f)] float delaiMasquage = 0.25f;

        readonly List<SourceToken> sources = new List<SourceToken>();
        Phase1BalanceSettings reglages;
        Transform tete;
        SourceToken affichee;
        float derniereVue;

        public SourceToken SourceAffichee => affichee;
        public string Texte => texte != null ? texte.text : "";

        void Awake()
        {
            if (panneau != null) panneau.gameObject.SetActive(false);
        }

        public void Initialiser(Phase1BalanceSettings r, IEnumerable<SourceToken> liste)
        {
            reglages = r;
            sources.Clear();
            foreach (SourceToken s in liste) if (s != null) sources.Add(s);
        }

        void LateUpdate()
        {
            if (reglages == null || panneau == null) return;
            if (tete == null && Camera.main != null) tete = Camera.main.transform;

            SourceToken cible = Choisir();
            if (cible != null) derniereVue = Time.time;
            else if (affichee != null && Time.time - derniereVue < delaiMasquage) cible = affichee;
            Montrer(cible);
        }

        SourceToken Choisir()
        {
            // Priorite a la source tenue et regardee, puis a la source survolee par un pointeur.
            SourceToken survolee = null;
            foreach (SourceToken s in sources)
            {
                if (s.EstTenueEnMain && Regardee(s)) return s;
                if (survolee == null && s.EstSurvolee && !s.EstTenueEnMain) survolee = s;
            }
            return survolee;
        }

        bool Regardee(SourceToken s)
        {
            if (tete == null) return false;
            Vector3 vers = s.Centre - tete.position;
            return vers.magnitude <= distanceRegardMax && Vector3.Angle(tete.forward, vers) <= angleRegard;
        }

        /// <summary>Affiche la fiche d'une source (null = masquer).</summary>
        public void Montrer(SourceToken s)
        {
            if (s != affichee)
            {
                affichee = s;
                panneau.gameObject.SetActive(s != null);
                if (s != null && texte != null) texte.text = SourceFiche.Texte(s.Source, reglages);
            }
            if (s == null) return;

            Bounds b = s.Bornes;
            Vector3 pos = new Vector3(b.center.x, b.max.y + marge, b.center.z);
            panneau.position = pos;
            if (tete != null)
            {
                Vector3 dir = pos - tete.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 1e-4f) panneau.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }
    }
}
