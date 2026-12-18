using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VulgElec.Commun;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Tableau de bord de la phase 1 : horloge, meteo, jauge production / consommation, courbes, evenement.
    /// Ne fait qu'afficher les echantillons que lui transmet le directeur.
    /// </summary>
    public class Phase1Hud : MonoBehaviour
    {
        [Header("Horloge et meteo")]
        [SerializeField] TMP_Text horloge;
        [SerializeField] TMP_Text meteo;

        [Header("Jauge (barres verticales, pivot en bas)")]
        [SerializeField] Transform barreProduction;
        [SerializeField] Transform barreConsommation;
        [SerializeField] Renderer rendererProduction;
        [SerializeField] Renderer rendererConsommation;
        [SerializeField] Renderer cadreJauge;
        [SerializeField] TMP_Text valeurProduction;
        [SerializeField] TMP_Text valeurConsommation;
        [Tooltip("Valeur affichee en haut de la jauge et du graphe.")]
        [SerializeField] float valeurMax = 160f;
        [SerializeField] float hauteurBarre = 0.4f;

        [Header("Courbes (LineRenderer en espace local du graphe)")]
        [SerializeField] LineRenderer courbeProduction;
        [SerializeField] LineRenderer courbeConsommation;
        [SerializeField] Vector2 tailleGraphe = new Vector2(0.8f, 0.4f);
        [Tooltip("Un point de courbe toutes les N minutes simulees.")]
        [SerializeField, Min(1)] int minutesParPoint = 10;

        [Header("Evenement")]
        [SerializeField] GameObject bandeauEvenement;
        [SerializeField] TMP_Text texteEvenement;

        [Header("Couleurs")]
        [SerializeField] Color couleurProduction = new Color(0.25f, 0.85f, 0.35f);
        [SerializeField] Color couleurConsommation = new Color(1f, 0.85f, 0.4f);
        [SerializeField] Color couleurCoupure = new Color(1f, 0.15f, 0.1f);
        [SerializeField] Color couleurCadre = new Color(0.2f, 0.22f, 0.25f);
        [SerializeField] Color couleurSurplus = new Color(0.2f, 0.55f, 1f);
        [SerializeField, Min(0.1f)] float dureeFlashSurplus = 1f;

        readonly List<Vector3> pointsProd = new List<Vector3>();
        readonly List<Vector3> pointsConso = new List<Vector3>();
        Phase1BalanceSettings reglages;
        Coroutine flash;

        public int NombreDePointsCourbe => pointsProd.Count;

        public void Initialiser(Phase1BalanceSettings r)
        {
            reglages = r;
            Reinitialiser();
        }

        /// <summary>Relance : efface courbes et signaux temporaires, remet l'horloge a J1 midi.</summary>
        public void Reinitialiser()
        {
            pointsProd.Clear();
            pointsConso.Clear();
            Tracer(courbeProduction, pointsProd);
            Tracer(courbeConsommation, pointsConso);
            if (bandeauEvenement != null) bandeauEvenement.SetActive(false);
            if (flash != null) { StopCoroutine(flash); flash = null; }
            TeinteRendu.Teinter(cadreJauge, couleurCadre);
            TeinteRendu.Teinter(rendererProduction, couleurProduction, 0.6f);
            TeinteRendu.Teinter(rendererConsommation, couleurConsommation, 0.6f);
            Teinter(courbeProduction, couleurProduction);
            Teinter(courbeConsommation, couleurConsommation);
            if (reglages != null)
            {
                float h = reglages.heureDebut;
                AfficherHeure(h);
                AfficherBarres(0f, reglages.Consommation(h));
            }
        }

        public void Afficher(SimulationSample s)
        {
            AfficherHeure(s.heure);
            AfficherBarres(s.production, s.consommation);
            int minutes = Mathf.RoundToInt((s.heure - reglages.heureDebut) * 60f);
            if (minutes % minutesParPoint == 0 || s.etat == BalanceState.Deficit)
            {
                float x = (s.heure - reglages.heureDebut) / reglages.dureeSimuleeHeures * tailleGraphe.x;
                pointsProd.Add(new Vector3(x, Hauteur(s.production, tailleGraphe.y), 0f));
                pointsConso.Add(new Vector3(x, Hauteur(s.consommation, tailleGraphe.y), -0.002f));
                Tracer(courbeProduction, pointsProd);
                Tracer(courbeConsommation, pointsConso);
            }
        }

        public void FlashSurplus()
        {
            if (flash != null) StopCoroutine(flash);
            flash = StartCoroutine(Flash());
        }

        IEnumerator Flash()
        {
            float fin = Time.time + dureeFlashSurplus;
            while (Time.time < fin)
            {
                bool on = Mathf.Repeat(Time.time * 6f, 1f) < 0.5f;
                TeinteRendu.Teinter(cadreJauge, on ? couleurSurplus : couleurCadre, on ? 2.5f : 0f);
                yield return null;
            }
            TeinteRendu.Teinter(cadreJauge, couleurCadre);
            flash = null;
        }

        /// <summary>Coupure : consommation en rouge au-dessus de la production, evenement affiche.</summary>
        public void AfficherCoupure(SimulationSample s, string evenement)
        {
            AfficherBarres(s.production, s.consommation);
            TeinteRendu.Teinter(rendererConsommation, couleurCoupure, 1.5f);
            Teinter(courbeConsommation, couleurCoupure);
            if (bandeauEvenement != null) bandeauEvenement.SetActive(true);
            if (texteEvenement != null)
                texteEvenement.text = $"COUPURE ! {EnergySimulation.FormatHeure(s.heure)}\n{evenement}\nConsommation {s.consommation:0} > production {s.production:0}";
        }

        public void AfficherHeure(float heure)
        {
            if (horloge != null) horloge.text = EnergySimulation.FormatHeure(heure);
            if (meteo != null && reglages != null) meteo.text = TexteMeteo(reglages, heure);
        }

        public static string TexteMeteo(Phase1BalanceSettings r, float heure)
        {
            DayWeather m = r.Meteo(heure);
            string ciel = r.EstNuit(heure) ? "Nuit" : (m.ciel == Ciel.Nuageux ? "Nuageux" : "Ensoleillé");
            if (m.Pleut(Phase1BalanceSettings.HeureDuJour(heure))) ciel += ", pluie";
            float vent = r.Eolien(heure);
            float ventMax = Mathf.Max(1f, r.EolienMaxSurEssai());
            string texteVent = vent >= 0.6f * ventMax ? "vent fort" : vent >= 0.2f * ventMax ? "vent modéré" : "presque pas de vent";
            return ciel + " · " + texteVent;
        }

        void AfficherBarres(float production, float consommation)
        {
            Echelle(barreProduction, production);
            Echelle(barreConsommation, consommation);
            if (valeurProduction != null) valeurProduction.text = $"Production\n{production:0}";
            if (valeurConsommation != null) valeurConsommation.text = $"Consommation\n{consommation:0}";
        }

        void Echelle(Transform barre, float valeur)
        {
            if (barre == null) return;
            Vector3 e = barre.localScale;
            e.y = Mathf.Max(0.001f, Hauteur(valeur, hauteurBarre));
            barre.localScale = e;
        }

        float Hauteur(float valeur, float hauteur) => Mathf.Clamp01(valeur / Mathf.Max(1f, valeurMax)) * hauteur;

        static void Tracer(LineRenderer l, List<Vector3> pts)
        {
            if (l == null) return;
            l.useWorldSpace = false;
            l.positionCount = pts.Count;
            if (pts.Count > 0) l.SetPositions(pts.ToArray());
        }

        static void Teinter(LineRenderer l, Color c)
        {
            if (l == null) return;
            l.startColor = c;
            l.endColor = c;
            TeinteRendu.Teinter(l, c, 1f);
        }
    }
}
