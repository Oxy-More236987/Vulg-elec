using System.Text;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Fiche courte d'une source de production (panneau d'informations quand on la vise ou qu'on la regarde en main).
    /// Les chiffres viennent des reglages d'equilibrage : changer l'asset change la fiche.
    /// Volontairement sans prevision meteo du J2, pour ne pas donner la reponse avant l'essai.
    /// </summary>
    public static class SourceFiche
    {
        public static string Titre(EnergySource s)
        {
            switch (s)
            {
                case EnergySource.Nucleaire: return "Centrale nucléaire";
                case EnergySource.Hydraulique: return "Barrage hydraulique";
                case EnergySource.Solaire: return "Parc solaire";
                case EnergySource.Charbon: return "Usine à charbon";
                default: return "Parc éolien";
            }
        }

        /// <summary>Texte riche TextMeshPro : titre puis 4 lignes (puissance, pilotable, depend de, CO2).</summary>
        public static string Texte(EnergySource s, Phase1BalanceSettings r)
        {
            var t = new StringBuilder();
            t.Append("<b>").Append(Titre(s)).Append("</b>\n");
            switch (s)
            {
                case EnergySource.Nucleaire:
                    Ligne(t, "Puissance", $"{r.nucleairePuissance:0}, constante jour et nuit");
                    Ligne(t, "Pilotable", "non, production fixe");
                    Ligne(t, "Dépend de", "son combustible");
                    break;
                case EnergySource.Hydraulique:
                    Ligne(t, "Puissance", $"jusqu'à {r.hydroDebitMax:0}, à la demande");
                    Ligne(t, "Pilotable", "oui, suit la demande");
                    Ligne(t, "Dépend de", $"l'eau du lac (réserve {r.hydroReserveInitiale:0})");
                    break;
                case EnergySource.Solaire:
                    Ligne(t, "Puissance", $"jusqu'à {r.SolaireMax():0} en plein soleil, 0 la nuit");
                    Ligne(t, "Pilotable", "non, suit le soleil");
                    Ligne(t, "Dépend de", "l'heure et les nuages");
                    break;
                default:
                    Ligne(t, "Puissance", $"jusqu'à {r.EolienMaxSurEssai():0} par vent fort");
                    Ligne(t, "Pilotable", "non, suit le vent");
                    Ligne(t, "Dépend de", "la force du vent");
                    break;
            }
            Ligne(t, "CO<sub>2</sub>", "très faible", true);
            return t.ToString();
        }

        static void Ligne(StringBuilder t, string nom, string valeur, bool derniere = false)
        {
            t.Append("<color=#9FD3FF>").Append(nom).Append(" :</color> ").Append(valeur);
            if (!derniere) t.Append('\n');
        }
    }
}
