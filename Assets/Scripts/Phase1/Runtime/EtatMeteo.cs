using System;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Etat meteo a afficher, normalise entre 0 et 1. Ne contient aucune regle : il decrit seulement ce que
    /// le scenario (Phase1BalanceSettings, lu par Phase1World) a decide pour l'heure courante.
    /// </summary>
    [Serializable]
    public struct EtatMeteo
    {
        [Tooltip("0 = ciel degage, 1 = ciel couvert.")]
        [Range(0f, 1f)] public float couverture;
        [Tooltip("0 = pas de pluie, 1 = pluie.")]
        [Range(0f, 1f)] public float pluie;
        [Tooltip("Force du vent : 0 = calme, 1 = le vent le plus fort de l'essai.")]
        [Range(0f, 1f)] public float vent;

        public EtatMeteo(float couverture, float pluie, float vent)
        {
            this.couverture = Mathf.Clamp01(couverture);
            this.pluie = Mathf.Clamp01(pluie);
            this.vent = Mathf.Clamp01(vent);
        }

        public bool Proche(EtatMeteo o, float tolerance = 0.005f) =>
            Mathf.Abs(couverture - o.couverture) <= tolerance && Mathf.Abs(pluie - o.pluie) <= tolerance && Mathf.Abs(vent - o.vent) <= tolerance;

        public override string ToString() => $"couverture {couverture:0.00}, pluie {pluie:0.00}, vent {vent:0.00}";
    }
}
