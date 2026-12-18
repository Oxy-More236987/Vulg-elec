using System.Collections.Generic;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Memoire de la phase 1, conservee d'un essai a l'autre et uniquement pendant la phase :
    /// sources posees et leur ordre, resultats, cartes vues, aides et explications deja jouees.
    /// Rien n'est transmis a la phase 2.
    /// </summary>
    public class Phase1Progress
    {
        public const int NombreEssais = 4;

        readonly List<EnergySource> ordrePose = new List<EnergySource>();
        readonly List<TrialResult> resultats = new List<TrialResult>();
        readonly HashSet<EnergySource> cartesVues = new HashSet<EnergySource>();
        readonly HashSet<string> aidesJouees = new HashSet<string>();

        public IReadOnlyList<EnergySource> OrdrePose => ordrePose;
        public IReadOnlyList<TrialResult> Resultats => resultats;
        public int EssaiCourant => resultats.Count + 1;
        public int SourcesRestantes => NombreEssais - ordrePose.Count;
        public bool LeconEquilibreJouee { get; set; }
        public bool PhaseTerminee => resultats.Count >= NombreEssais;
        public EnergySource? DerniereSourcePosee => ordrePose.Count > 0 ? ordrePose[ordrePose.Count - 1] : (EnergySource?)null;

        /// <summary>Une source a ete posee pour l'essai courant (une seule par essai).</summary>
        public bool SourcePoseePourEssaiCourant => ordrePose.Count > resultats.Count;

        public bool EstPosee(EnergySource s) => ordrePose.Contains(s);
        public bool CarteVue(EnergySource s) => cartesVues.Contains(s);
        public void MarquerCarteVue(EnergySource s) => cartesVues.Add(s);

        /// <summary>Renvoie vrai la premiere fois seulement pour une cle d'aide donnee.</summary>
        public bool PremiereFois(string cleAide) => aidesJouees.Add(cleAide);

        public bool EnregistrerPose(EnergySource s)
        {
            if (PhaseTerminee || SourcePoseePourEssaiCourant || ordrePose.Contains(s)) return false;
            ordrePose.Add(s);
            return true;
        }

        public bool EnregistrerResultat(TrialResult r)
        {
            if (!SourcePoseePourEssaiCourant) return false;
            resultats.Add(r);
            return true;
        }

        public bool AuMoinsUneCoupure()
        {
            foreach (TrialResult r in resultats) if (!r.tient) return true;
            return false;
        }
    }

    /// <summary>Choix de la carte et de l'explication selon la cause reellement observee.</summary>
    public static class Phase1Narration
    {
        /// <summary>Sources qui expliquent la coupure, de la plus explicative a la moins explicative.</summary>
        public static List<EnergySource> SourcesExplicatives(DeficitCause causes, IReadOnlyList<EnergySource> mix)
        {
            var liste = new List<EnergySource>();
            void Ajouter(EnergySource s)
            {
                if (!liste.Contains(s) && Contient(mix, s)) liste.Add(s);
            }

            if ((causes & DeficitCause.LacEpuise) != 0) Ajouter(EnergySource.Hydraulique);
            if ((causes & (DeficitCause.SoleilEnBaisse | DeficitCause.Nuit)) != 0) Ajouter(EnergySource.Solaire);
            if ((causes & DeficitCause.VentFaible) != 0) Ajouter(EnergySource.Eolien);
            if ((causes & DeficitCause.DebitMaxAtteint) != 0) Ajouter(EnergySource.Hydraulique);
            if (liste.Count == 0 && (causes & DeficitCause.DesLeLancement) != 0)
            {
                // Puissance maximale insuffisante : toutes les sources presentes sont a fond.
                foreach (EnergySource s in mix) Ajouter(s);
            }
            return liste;
        }

        /// <summary>
        /// Carte a montrer apres un essai : d'abord une source explicative non vue,
        /// sinon la derniere source posee (meme si elle a deja ete vue).
        /// </summary>
        public static EnergySource ChoisirCarte(TrialResult resultat, Phase1Progress progres)
        {
            if (!resultat.tient)
            {
                foreach (EnergySource s in SourcesExplicatives(resultat.Causes, progres.OrdrePose))
                    if (!progres.CarteVue(s)) return s;
            }
            return progres.DerniereSourcePosee ?? EnergySource.Nucleaire;
        }

        static bool Contient(IReadOnlyList<EnergySource> mix, EnergySource s)
        {
            for (int i = 0; i < mix.Count; i++) if (mix[i] == s) return true;
            return false;
        }
    }
}
