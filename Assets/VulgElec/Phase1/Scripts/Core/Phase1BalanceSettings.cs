using System;
using System.Collections.Generic;
using UnityEngine;

namespace VulgElec.Phase1
{
    public enum Ciel
    {
        Ensoleille,
        Nuageux,
    }

    [Serializable]
    public class DayWeather
    {
        [Tooltip("Aspect du ciel affiche pour ce jour. A garder coherent avec le pic solaire du jour.")]
        public Ciel ciel = Ciel.Ensoleille;
        [Tooltip("Pluie affichee entre ces deux heures (0 et 0 = pas de pluie). Purement visuel.")]
        public float pluieDebut;
        public float pluieFin;

        public bool Pleut(float heureDuJour) => pluieFin > pluieDebut && heureDuJour >= pluieDebut && heureDuJour < pluieFin;
    }

    /// <summary>
    /// Reglages d'equilibrage de la phase 1 « Mix energetique ».
    /// Toutes les valeurs sont des unites de jeu, pas des donnees reelles.
    /// Un buff ou un nerf se fait ici, sans toucher au code ni aux branchements de la scene.
    /// Pour chaque liste « par jour », l'element 0 est J1, l'element 1 est J2 ; un jour sans element reprend le dernier.
    /// </summary>
    [CreateAssetMenu(menuName = "Vulg'elec/Phase 1/Reglages d'equilibrage", fileName = "Phase1_Equilibrage")]
    public class Phase1BalanceSettings : ScriptableObject
    {
        [Header("Temps simule")]
        [Tooltip("Heure de depart de chaque essai, en heures depuis J1 00 h (12 = J1 midi).")]
        public float heureDebut = 12f;
        [Tooltip("Duree simulee d'un essai en heures (36 h : J1 midi -> J3 00 h).")]
        public float dureeSimuleeHeures = 36f;
        [Tooltip("Pas de calcul en minutes simulees. Le calcul ne depend pas du framerate.")]
        [Min(0.1f)] public float pasMinutes = 1f;
        [Tooltip("Duree reelle d'un essai complet en secondes.")]
        [Min(1f)] public float dureeReelleSecondes = 30f;

        [Header("Consommation de la ville (par jour)")]
        public List<HourlyCurve> consommationParJour = new List<HourlyCurve>();

        [Header("Nucleaire")]
        [Tooltip("Puissance constante disponible (avant eventuelle modulation en cas de surplus).")]
        public float nucleairePuissance = 65f;

        [Header("Solaire : cloche entre le lever et le coucher")]
        public float solaireLever = 6f;
        public float solaireHeurePic = 13f;
        public float solaireCoucher = 20f;
        [Tooltip("Puissance au pic, par jour (J1, J2...). Nulle la nuit.")]
        public List<float> solairePicParJour = new List<float>();
        [Tooltip("Forme de la cloche : 1 = sinus ; plus grand = cloche plus etroite.")]
        [Min(0.1f)] public float solaireExposantForme = 1f;

        [Header("Eolien (par jour)")]
        public List<HourlyCurve> eolienParJour = new List<HourlyCurve>();

        [Header("Hydraulique (barrage)")]
        [Tooltip("Puissance maximale que le barrage peut fournir a un instant donne.")]
        public float hydroDebitMax = 40f;
        [Tooltip("Reserve du lac au debut de chaque essai (puissance x heures). Pas de recharge pendant l'essai.")]
        public float hydroReserveInitiale = 400f;

        [Header("Meteo affichee (par jour)")]
        public List<DayWeather> meteoParJour = new List<DayWeather>();

        [Header("Detection")]
        [Tooltip("Ecart minimal entre production et consommation pour parler de surplus ou de deficit.")]
        [Min(0f)] public float tolerance = 0.001f;
        [Tooltip("L'eolien est dit « faible » sous cette fraction du maximum qu'il a fourni pendant l'essai.")]
        [Range(0f, 1f)] public float seuilVentFaible = 0.5f;

        // ------------------------------------------------------------------ evaluation

        public float PasHeures => pasMinutes / 60f;
        public int NombreDePas => Mathf.Max(1, Mathf.RoundToInt(dureeSimuleeHeures * 60f / pasMinutes));
        public float HeureFin => heureDebut + dureeSimuleeHeures;

        public static int Jour(float heureAbsolue) => Mathf.FloorToInt(heureAbsolue / 24f + 1e-6f);
        public static float HeureDuJour(float heureAbsolue) => heureAbsolue - 24f * Jour(heureAbsolue);

        static T ParJour<T>(List<T> liste, int jour)
        {
            if (liste == null || liste.Count == 0) return default;
            return liste[Mathf.Clamp(jour, 0, liste.Count - 1)];
        }

        public float Consommation(float heureAbsolue)
        {
            HourlyCurve c = ParJour(consommationParJour, Jour(heureAbsolue));
            return c != null ? c.Evaluate(HeureDuJour(heureAbsolue)) : 0f;
        }

        public float SolaireNormalise(float heureDuJour)
        {
            if (heureDuJour <= solaireLever || heureDuJour >= solaireCoucher) return 0f;
            float x = heureDuJour <= solaireHeurePic
                ? (heureDuJour - solaireLever) / Mathf.Max(0.01f, solaireHeurePic - solaireLever)
                : (solaireCoucher - heureDuJour) / Mathf.Max(0.01f, solaireCoucher - solaireHeurePic);
            float s = Mathf.Sin(Mathf.PI * 0.5f * Mathf.Clamp01(x));
            return Mathf.Pow(s, solaireExposantForme);
        }

        public float Solaire(float heureAbsolue)
        {
            return ParJour(solairePicParJour, Jour(heureAbsolue)) * SolaireNormalise(HeureDuJour(heureAbsolue));
        }

        public float Eolien(float heureAbsolue)
        {
            HourlyCurve c = ParJour(eolienParJour, Jour(heureAbsolue));
            return c != null ? c.Evaluate(HeureDuJour(heureAbsolue)) : 0f;
        }

        public bool EstNuit(float heureAbsolue)
        {
            float h = HeureDuJour(heureAbsolue);
            return h <= solaireLever || h >= solaireCoucher;
        }

        public DayWeather Meteo(float heureAbsolue) => ParJour(meteoParJour, Jour(heureAbsolue)) ?? new DayWeather();

        /// <summary>Plus grande valeur d'eolien sur l'horizon d'un essai (pour l'animation des pales).</summary>
        public float EolienMaxSurEssai()
        {
            float max = 0f;
            for (int i = 0; i <= NombreDePas; i += 15) max = Mathf.Max(max, Eolien(heureDebut + i * PasHeures));
            return max;
        }

        public float SolaireMax()
        {
            float max = 0f;
            if (solairePicParJour != null) foreach (float v in solairePicParJour) max = Mathf.Max(max, v);
            return max;
        }

        // ------------------------------------------------------------------ profil de reference

        /// <summary>Remplit l'asset avec le profil de reference de la phase 1.</summary>
        [ContextMenu("Restaurer le profil de reference")]
        public void AppliquerProfilReference()
        {
            heureDebut = 12f;
            dureeSimuleeHeures = 36f;
            pasMinutes = 1f;
            dureeReelleSecondes = 30f;

            var journee = new HourlyCurve(
                new CurvePoint(0f, 60f), new CurvePoint(6f, 60f), new CurvePoint(9f, 80f), new CurvePoint(17f, 80f),
                new CurvePoint(19f, 100f), new CurvePoint(21f, 100f), new CurvePoint(24f, 60f));
            consommationParJour = new List<HourlyCurve> { journee, new HourlyCurve(journee.points.ToArray()) };

            nucleairePuissance = 65f;

            solaireLever = 6f;
            solaireHeurePic = 13f;
            solaireCoucher = 20f;
            solairePicParJour = new List<float> { 110f, 40f };
            solaireExposantForme = 1f;

            eolienParJour = new List<HourlyCurve> { HourlyCurve.Constante(100f), HourlyCurve.Constante(5f) };

            hydroDebitMax = 40f;
            hydroReserveInitiale = 400f;

            meteoParJour = new List<DayWeather>
            {
                new DayWeather { ciel = Ciel.Ensoleille },
                new DayWeather { ciel = Ciel.Nuageux, pluieDebut = 9f, pluieFin = 12f },
            };

            tolerance = 0.001f;
            seuilVentFaible = 0.5f;
        }

        void OnValidate()
        {
            if (consommationParJour != null) foreach (var c in consommationParJour) c?.Trier();
            if (eolienParJour != null) foreach (var c in eolienParJour) c?.Trier();
            if (solaireHeurePic < solaireLever) solaireHeurePic = solaireLever;
            if (solaireCoucher < solaireHeurePic) solaireCoucher = solaireHeurePic;
        }
    }
}
