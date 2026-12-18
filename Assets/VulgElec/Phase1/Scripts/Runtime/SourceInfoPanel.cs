using System.Collections.Generic;
using UnityEngine;
using VulgElec.Commun;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Carte d'une source de production (titre, icone, notes puissance / pilotable / CO2 : voir CarteSourceStyle).
    /// Il apparait quand le pointeur d'une manette (ou une main) survole la source, ou quand on tient la source
    /// et qu'on la regarde directement. Un seul panneau, place au-dessus de la source et tourne vers le joueur.
    /// Contenu et style : asset CarteSourceStyle ; mise en page : prefab de la carte (CarteSourceUI).
    /// </summary>
    public class SourceInfoPanel : MonoBehaviour
    {
        [SerializeField] Transform panneau;
        [SerializeField] CarteSourceUI carte;
        [Tooltip("Contenu des cartes (titres, couleurs, icones, notes, police).")]
        [SerializeField] CarteSourceStyle style;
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
        public CarteSourceUI Carte => carte;

        ApparitionUI apparition;

        void Awake()
        {
            if (panneau == null) return;
            // Animation optionnelle (composant ApparitionUI sur la carte) ; sans elle, affichage instantane.
            apparition = panneau.GetComponent<ApparitionUI>();
            panneau.gameObject.SetActive(false);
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
                bool changement = affichee != null && s != null;
                affichee = s;
                if (s != null && carte != null) carte.Afficher(s.Source, style);
                if (apparition != null)
                {
                    if (s != null) apparition.Montrer(changement);
                    else apparition.Cacher(); // la carte reste a sa place le temps de disparaitre
                }
                else panneau.gameObject.SetActive(s != null);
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
