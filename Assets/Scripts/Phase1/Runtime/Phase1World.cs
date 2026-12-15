using System.Collections.Generic;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Synchronise le decor avec la simulation : ciel et lumiere (jour / nuit / nuages / pluie),
    /// niveau du lac, panneaux solaires, pales des eoliennes et cable d'interconnexion.
    /// N'affiche que ce que les donnees calculees justifient.
    /// </summary>
    public class Phase1World : MonoBehaviour
    {
        [Header("Ciel")]
        [SerializeField] Renderer fondCiel;
        [SerializeField] Color cielJour = new Color(0.45f, 0.7f, 1f);
        [SerializeField] Color cielNuageux = new Color(0.55f, 0.6f, 0.66f);
        [SerializeField] Color cielNuit = new Color(0.04f, 0.05f, 0.15f);
        [Tooltip("Pivot qui tourne avec l'heure ; le soleil est un enfant place au-dessus de l'horizon a midi.")]
        [SerializeField] Transform pivotSoleil;
        [SerializeField] Renderer soleil;
        [SerializeField] GameObject lune;
        [SerializeField] GameObject nuages;
        [SerializeField] ParticleSystem pluie;
        [Tooltip("Lumiere du soleil de la scene (optionnel). Son intensite suit le jour et la nuit.")]
        [SerializeField] Light lumiereSoleil;
        [SerializeField, Range(0f, 1f)] float intensiteNuitRelative = 0.35f;

        [Header("Lac du barrage")]
        [Tooltip("Surface de l'eau : descend entre la position pleine et la position vide selon la reserve.")]
        [SerializeField] Transform surfaceLac;
        [Tooltip("Baisse de la surface (en metres, espace monde) quand le lac est vide.")]
        [SerializeField] float baisseLacVide = 0.01f;
        [Tooltip("Jauge du lac (pivot en bas) : son echelle Y suit la reserve.")]
        [SerializeField] Transform remplissageLac;
        [SerializeField] TMPro.TMP_Text texteLac;

        [Header("Production visible")]
        [SerializeField] List<Renderer> panneauxSolaires = new List<Renderer>();
        [SerializeField] Color panneauEteint = new Color(0.1f, 0.12f, 0.2f);
        [SerializeField] Color panneauProduit = new Color(0.3f, 0.6f, 1f);
        [Tooltip("Pivots des rotors d'eoliennes (rotation autour de leur axe local Z).")]
        [SerializeField] List<Transform> rotors = new List<Transform>();
        [SerializeField] Vector3 axeRotor = Vector3.forward;
        [SerializeField] float vitesseRotorMax = 360f;

        [Header("Interconnexion")]
        [SerializeField] List<Renderer> cableInterconnexion = new List<Renderer>();
        [SerializeField] Transform flecheExport;
        [SerializeField] Color cableEteint = new Color(0.15f, 0.15f, 0.15f);
        [SerializeField] Color cableAllume = new Color(0.2f, 0.6f, 1f);

        Phase1BalanceSettings reglages;
        float intensiteJour = 1f;
        Vector3 positionLacPlein;
        float hauteurJaugeLac = 1f;
        float vitesseRotor;
        bool export;
        Vector3 departFleche;
        bool barragePose;
        bool solairePose;

        public bool ExportAffiche => export;
        public float NiveauLac { get; private set; } = 1f;

        void Awake()
        {
            if (lumiereSoleil != null) intensiteJour = lumiereSoleil.intensity;
            if (surfaceLac != null) positionLacPlein = surfaceLac.position;
            if (remplissageLac != null) hauteurJaugeLac = remplissageLac.localScale.y;
            if (flecheExport != null) departFleche = flecheExport.localPosition;
        }

        void OnDisable()
        {
            if (lumiereSoleil != null) lumiereSoleil.intensity = intensiteJour;
        }

        public void Initialiser(Phase1BalanceSettings r)
        {
            reglages = r;
            Reinitialiser();
        }

        /// <summary>Relance : J1 midi, meteo du J1, lac plein, export eteint.</summary>
        public void Reinitialiser()
        {
            if (reglages == null) return;
            AppliquerHeure(reglages.heureDebut);
            AppliquerLac(1f);
            AfficherExport(false);
        }

        /// <summary>Sources posees : les panneaux ne suivent le soleil que si le solaire est pose (sinon la source reste assombrie).</summary>
        public void DefinirSourcesPosees(bool barrage, bool solaire)
        {
            barragePose = barrage;
            solairePose = solaire;
        }

        public void Appliquer(SimulationSample s)
        {
            AppliquerHeure(s.heure);
            if (barragePose && reglages.hydroReserveInitiale > 0f) AppliquerLac(s.reserveLac / reglages.hydroReserveInitiale);
        }

        void AppliquerHeure(float heure)
        {
            float h = Phase1BalanceSettings.HeureDuJour(heure);
            float jour = reglages.SolaireNormalise(h);                 // 0 la nuit, 1 au pic
            bool nuit = reglages.EstNuit(heure);
            DayWeather m = reglages.Meteo(heure);
            bool nuageux = m.ciel == Ciel.Nuageux;

            Color ciel = Color.Lerp(cielNuit, nuageux ? cielNuageux : cielJour, Mathf.Clamp01(jour * 2f));
            Phase1Visuals.Teinter(fondCiel, ciel, 0.6f);
            if (pivotSoleil != null) pivotSoleil.localRotation = Quaternion.Euler(0f, 0f, (h - 12f) * -15f);
            if (soleil != null) soleil.enabled = !nuit;
            if (lune != null) lune.SetActive(nuit);
            if (nuages != null) nuages.SetActive(nuageux);
            if (pluie != null)
            {
                bool pleut = m.Pleut(h);
                if (pleut && !pluie.isPlaying) pluie.Play();
                if (!pleut && pluie.isPlaying) pluie.Stop();
            }
            if (lumiereSoleil != null)
                lumiereSoleil.intensity = intensiteJour * Mathf.Lerp(intensiteNuitRelative, 1f, Mathf.Clamp01(jour * 1.5f)) * (nuageux ? 0.8f : 1f);

            // Panneaux : eclat proportionnel au soleil disponible (donnees de la journee).
            float soleilRelatif = reglages.SolaireMax() > 0f ? reglages.Solaire(heure) / reglages.SolaireMax() : 0f;
            if (solairePose)
                foreach (Renderer p in panneauxSolaires)
                    Phase1Visuals.Teinter(p, Color.Lerp(panneauEteint, panneauProduit, soleilRelatif), soleilRelatif * 1.5f);

            // Pales : vitesse proportionnelle au vent du moment (vent nul = pales immobiles).
            float ventMax = Mathf.Max(0.01f, reglages.EolienMaxSurEssai());
            vitesseRotor = vitesseRotorMax * Mathf.Clamp01(reglages.Eolien(heure) / ventMax);
        }

        void AppliquerLac(float fraction)
        {
            NiveauLac = Mathf.Clamp01(fraction);
            if (surfaceLac != null) surfaceLac.position = positionLacPlein + Vector3.down * (baisseLacVide * (1f - NiveauLac));
            if (remplissageLac != null)
            {
                Vector3 e = remplissageLac.localScale;
                e.y = Mathf.Max(0.001f, hauteurJaugeLac * NiveauLac);
                remplissageLac.localScale = e;
            }
            if (texteLac != null && reglages != null)
                texteLac.text = $"Lac du barrage\n{NiveauLac * reglages.hydroReserveInitiale:0} / {reglages.hydroReserveInitiale:0}";
        }

        public void AfficherExport(bool actif)
        {
            export = actif;
            foreach (Renderer r in cableInterconnexion) Phase1Visuals.Teinter(r, actif ? cableAllume : cableEteint, actif ? 2f : 0f);
            if (flecheExport != null)
            {
                flecheExport.gameObject.SetActive(actif);
                flecheExport.localPosition = departFleche;
            }
        }

        /// <summary>Pales et fleche d'export animees en continu (horloge reelle, sans effet sur le calcul).</summary>
        public void Animer(bool simulationEnCours)
        {
            float v = simulationEnCours ? vitesseRotor : vitesseRotor * 0.25f;
            foreach (Transform r in rotors) if (r != null) r.Rotate(axeRotor, v * Time.deltaTime, Space.Self);
            if (export && flecheExport != null)
                flecheExport.localPosition = departFleche + Vector3.right * Mathf.Repeat(Time.time * 0.15f, 0.3f);
        }
    }
}
