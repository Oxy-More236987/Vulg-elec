using System.Collections.Generic;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>Valeurs calculees a un pas de simulation.</summary>
    public struct SimulationSample
    {
        public int pas;
        /// <summary>Heure absolue depuis J1 00 h.</summary>
        public float heure;
        public float consommation;
        public float nucleaire;
        public float solaire;
        public float eolien;
        public float hydraulique;
        /// <summary>Production disponible hors barrage (avant export ou ecretement).</summary>
        public float productionHorsBarrage;
        /// <summary>Production totale fournie (hors barrage + barrage).</summary>
        public float production;
        /// <summary>Production disponible - consommation (positif = surplus).</summary>
        public float marge;
        public float reserveLac;
        public BalanceState etat;
        public bool entreeEnSurplus;
        public DeficitCause causes;

        public int Jour => Phase1BalanceSettings.Jour(heure);
        public float HeureDuJour => Phase1BalanceSettings.HeureDuJour(heure);
    }

    /// <summary>Resultat complet d'un essai.</summary>
    public struct TrialResult
    {
        public bool tient;
        /// <summary>Echantillon du premier deficit (si coupure).</summary>
        public SimulationSample coupure;
        public float reserveFinale;
        public bool surplusObserve;

        public DeficitCause Causes => tient ? DeficitCause.Aucune : coupure.causes;
    }

    /// <summary>
    /// Calcul energetique d'un essai, a pas fixe de temps simule, sans dependance au framerate ni a la scene.
    /// Le resultat ne depend que de l'ensemble des sources presentes, pas de leur ordre de pose.
    /// Dispatch : nucleaire, solaire et eolien d'abord ; le barrage ne couvre que le manque restant,
    /// dans la limite de son debit maximal et de la reserve du lac.
    /// </summary>
    public class EnergySimulation
    {
        readonly Phase1BalanceSettings reglages;
        readonly bool aNucleaire, aHydro, aSolaire, aEolien;

        float picEolienVu;
        float solairePrecedent = float.NaN;
        float consommationPrecedente = float.NaN;
        BalanceState etatPrecedent = BalanceState.Equilibre;

        public int PasCourant { get; private set; }
        public float ReserveLac { get; private set; }
        public bool Termine => Coupure || PasCourant >= reglages.NombreDePas;
        public bool Coupure { get; private set; }
        public bool SurplusObserve { get; private set; }
        public SimulationSample DernierEchantillon { get; private set; }
        public float HeureCourante => reglages.heureDebut + PasCourant * reglages.PasHeures;
        public Phase1BalanceSettings Reglages => reglages;

        public EnergySimulation(Phase1BalanceSettings reglages, IEnumerable<EnergySource> mix)
        {
            this.reglages = reglages;
            foreach (EnergySource s in mix)
            {
                switch (s)
                {
                    case EnergySource.Nucleaire: aNucleaire = true; break;
                    case EnergySource.Hydraulique: aHydro = true; break;
                    case EnergySource.Solaire: aSolaire = true; break;
                    case EnergySource.Eolien: aEolien = true; break;
                }
            }
            ReserveLac = aHydro ? reglages.hydroReserveInitiale : 0f;
        }

        /// <summary>Calcule le pas courant (bilan a l'instant courant) puis avance d'un pas.</summary>
        public SimulationSample Avancer()
        {
            if (Termine) return DernierEchantillon;

            float dt = reglages.PasHeures;
            float tol = reglages.tolerance;
            var s = new SimulationSample { pas = PasCourant, heure = HeureCourante };

            s.consommation = reglages.Consommation(s.heure);
            s.nucleaire = aNucleaire ? reglages.nucleairePuissance : 0f;
            s.solaire = aSolaire ? reglages.Solaire(s.heure) : 0f;
            s.eolien = aEolien ? reglages.Eolien(s.heure) : 0f;
            s.productionHorsBarrage = s.nucleaire + s.solaire + s.eolien;

            float manque = s.consommation - s.productionHorsBarrage;
            bool limiteeParReserve = false;
            if (aHydro && manque > tol)
            {
                float possibleReserve = ReserveLac / dt;
                float hydro = Mathf.Min(reglages.hydroDebitMax, manque);
                if (possibleReserve < hydro)
                {
                    hydro = possibleReserve;
                    limiteeParReserve = true;
                }
                s.hydraulique = Mathf.Max(0f, hydro);
                ReserveLac = Mathf.Max(0f, ReserveLac - s.hydraulique * dt);
            }
            s.reserveLac = ReserveLac;
            s.production = s.productionHorsBarrage + s.hydraulique;
            s.marge = s.production - s.consommation;

            if (s.marge < -tol) s.etat = BalanceState.Deficit;
            else if (s.productionHorsBarrage - s.consommation > tol) s.etat = BalanceState.Surplus;
            else s.etat = BalanceState.Equilibre;

            s.entreeEnSurplus = s.etat == BalanceState.Surplus && etatPrecedent != BalanceState.Surplus;
            if (s.etat == BalanceState.Surplus) SurplusObserve = true;

            picEolienVu = Mathf.Max(picEolienVu, s.eolien);
            if (s.etat == BalanceState.Deficit)
            {
                s.causes = Diagnostiquer(s, limiteeParReserve);
                Coupure = true;
            }

            solairePrecedent = s.solaire;
            consommationPrecedente = s.consommation;
            etatPrecedent = s.etat;
            DernierEchantillon = s;
            if (!Coupure) PasCourant++;
            return s;
        }

        DeficitCause Diagnostiquer(SimulationSample s, bool limiteeParReserve)
        {
            DeficitCause c = DeficitCause.Aucune;
            float tol = reglages.tolerance;
            if (s.pas == 0) c |= DeficitCause.DesLeLancement;
            if (!float.IsNaN(consommationPrecedente) && s.consommation > consommationPrecedente + 1e-5f) c |= DeficitCause.DemandeEnHausse;
            if (aEolien && picEolienVu > tol && s.eolien < reglages.seuilVentFaible * picEolienVu) c |= DeficitCause.VentFaible;
            if (aSolaire)
            {
                if (s.solaire <= tol && reglages.EstNuit(s.heure)) c |= DeficitCause.Nuit;
                else if (!float.IsNaN(solairePrecedent) && s.solaire < solairePrecedent - 1e-5f) c |= DeficitCause.SoleilEnBaisse;
            }
            if (aHydro)
            {
                if (limiteeParReserve) c |= DeficitCause.LacEpuise;
                else if (s.hydraulique >= reglages.hydroDebitMax - tol) c |= DeficitCause.DebitMaxAtteint;
            }
            return c;
        }

        /// <summary>Execute un essai complet d'un coup (tests, outils, previsualisation).</summary>
        public static TrialResult Executer(Phase1BalanceSettings reglages, IEnumerable<EnergySource> mix)
        {
            var sim = new EnergySimulation(reglages, mix);
            while (!sim.Termine) sim.Avancer();
            return sim.Resultat();
        }

        public TrialResult Resultat()
        {
            return new TrialResult
            {
                tient = !Coupure,
                coupure = Coupure ? DernierEchantillon : default,
                reserveFinale = ReserveLac,
                surplusObserve = SurplusObserve,
            };
        }

        public static string Signature(IEnumerable<EnergySource> mix)
        {
            var lettres = new List<char>();
            foreach (EnergySource s in mix) lettres.Add(EnergySourceNames.Lettre(s));
            var ordre = "NHSE";
            lettres.Sort((a, b) => ordre.IndexOf(a).CompareTo(ordre.IndexOf(b)));
            return new string(lettres.ToArray());
        }

        public static string FormatHeure(float heureAbsolue)
        {
            int minutes = Mathf.RoundToInt(heureAbsolue * 60f);
            int jour = minutes / (24 * 60);
            int m = minutes - jour * 24 * 60;
            return $"J{jour + 1} {m / 60:00} h {m % 60:00}";
        }
    }
}
