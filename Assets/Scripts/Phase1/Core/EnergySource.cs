using System;

namespace VulgElec.Phase1
{
    /// <summary>Les quatre sources que le joueur pose pendant la phase 1.</summary>
    public enum EnergySource
    {
        Nucleaire = 0,
        Hydraulique = 1,
        Solaire = 2,
        Eolien = 3,
    }

    /// <summary>Etat instantane du reseau a un pas de simulation.</summary>
    public enum BalanceState
    {
        Equilibre,
        Surplus,
        Deficit,
    }

    /// <summary>
    /// Causes observees au moment d'un deficit. Elles sont deduites des valeurs calculees,
    /// jamais d'une combinaison de sources ou d'une heure codee en dur.
    /// </summary>
    [Flags]
    public enum DeficitCause
    {
        Aucune = 0,
        /// <summary>Deficit des le premier pas : la puissance maximale du mix ne couvre pas la demande.</summary>
        DesLeLancement = 1 << 0,
        /// <summary>La consommation augmente a ce moment-la.</summary>
        DemandeEnHausse = 1 << 1,
        /// <summary>L'eolien est present et produit moins de la moitie de ce qu'il a fourni pendant l'essai.</summary>
        VentFaible = 1 << 2,
        /// <summary>Le solaire est present et sa production diminue.</summary>
        SoleilEnBaisse = 1 << 3,
        /// <summary>Le solaire est present et il fait nuit.</summary>
        Nuit = 1 << 4,
        /// <summary>Le barrage est present et fournit deja son debit maximal.</summary>
        DebitMaxAtteint = 1 << 5,
        /// <summary>Le barrage est present mais la reserve du lac ne suffit plus.</summary>
        LacEpuise = 1 << 6,
    }

    public static class EnergySourceNames
    {
        public static string Nom(EnergySource source)
        {
            switch (source)
            {
                case EnergySource.Nucleaire: return "nucléaire";
                case EnergySource.Hydraulique: return "hydraulique";
                case EnergySource.Solaire: return "solaire";
                case EnergySource.Eolien: return "éolien";
                default: return source.ToString();
            }
        }

        public static char Lettre(EnergySource source)
        {
            switch (source)
            {
                case EnergySource.Nucleaire: return 'N';
                case EnergySource.Hydraulique: return 'H';
                case EnergySource.Solaire: return 'S';
                default: return 'E';
            }
        }
    }
}
