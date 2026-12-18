using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VulgElec.Commun;

namespace VulgElec.Phase1.Tests
{
    public class Phase1SimulationTests
    {
        public const string CheminReglages = "Assets/VulgElec/Phase1/Reglages/Phase1_Equilibrage.asset";
        public const string CheminRepliques = "Assets/VulgElec/Phase1/Reglages/Phase1_Repliques.asset";

        static Phase1BalanceSettings ChargerReference()
        {
            var asset = AssetDatabase.LoadAssetAtPath<Phase1BalanceSettings>(CheminReglages);
            Assert.IsNotNull(asset, "Asset d'equilibrage introuvable : " + CheminReglages);
            return asset;
        }

        static IEnumerable<EnergySource> Mix(string lettres)
        {
            foreach (char c in lettres)
            {
                switch (c)
                {
                    case 'N': yield return EnergySource.Nucleaire; break;
                    case 'H': yield return EnergySource.Hydraulique; break;
                    case 'S': yield return EnergySource.Solaire; break;
                    case 'E': yield return EnergySource.Eolien; break;
                }
            }
        }

        // Matrice d'acceptation du profil de reference : resultat attendu (critere) + reperes indicatifs.
        [TestCase("N", false, DeficitCause.DesLeLancement)]
        [TestCase("H", false, DeficitCause.DesLeLancement | DeficitCause.DebitMaxAtteint)]
        [TestCase("S", false, DeficitCause.SoleilEnBaisse)]
        [TestCase("E", false, DeficitCause.VentFaible)]
        [TestCase("NH", false, DeficitCause.LacEpuise)]
        [TestCase("NS", false, DeficitCause.SoleilEnBaisse)]
        [TestCase("NE", false, DeficitCause.VentFaible)]
        [TestCase("HS", false, DeficitCause.SoleilEnBaisse | DeficitCause.DebitMaxAtteint)]
        [TestCase("HE", false, DeficitCause.VentFaible | DeficitCause.DebitMaxAtteint)]
        [TestCase("SE", false, DeficitCause.VentFaible | DeficitCause.Nuit)]
        [TestCase("NSE", false, DeficitCause.SoleilEnBaisse | DeficitCause.VentFaible)]
        [TestCase("HSE", false, DeficitCause.VentFaible | DeficitCause.Nuit | DeficitCause.DebitMaxAtteint)]
        [TestCase("NHS", true, DeficitCause.Aucune)]
        [TestCase("NHE", true, DeficitCause.Aucune)]
        [TestCase("NHSE", true, DeficitCause.Aucune)]
        public void MatriceReference(string mix, bool tientAttendu, DeficitCause causesAttendues)
        {
            var reglages = ChargerReference();
            TrialResult r = EnergySimulation.Executer(reglages, Mix(mix));
            string detail = r.tient
                ? $"{mix} : tient, reserve finale {r.reserveFinale:F1}"
                : $"{mix} : coupure a {EnergySimulation.FormatHeure(r.coupure.heure)} (conso {r.coupure.consommation:F1} > prod {r.coupure.production:F1}), causes {r.Causes}";
            Debug.Log("[Phase1 matrice] " + detail);

            Assert.AreEqual(tientAttendu, r.tient, detail);
            if (!tientAttendu)
                Assert.AreEqual(causesAttendues, r.Causes & causesAttendues, "Causes observees : " + r.Causes);
        }

        [Test]
        public void ReservesIndicativesDesMixQuiTiennent()
        {
            var reglages = ChargerReference();
            Assert.AreEqual(165f, EnergySimulation.Executer(reglages, Mix("NHS")).reserveFinale, 2f);
            Assert.AreEqual(179f, EnergySimulation.Executer(reglages, Mix("NHE")).reserveFinale, 2f);
            Assert.AreEqual(299f, EnergySimulation.Executer(reglages, Mix("NHSE")).reserveFinale, 2f);
        }

        [Test]
        public void ResultatIndependantDeLOrdreDePose()
        {
            var reglages = ChargerReference();
            var sources = new[] { EnergySource.Nucleaire, EnergySource.Hydraulique, EnergySource.Solaire, EnergySource.Eolien };
            foreach (var perm in Permutations(sources))
            {
                for (int n = 1; n <= 4; n++)
                {
                    var mix = perm.Take(n).ToList();
                    var reference = EnergySimulation.Executer(reglages, mix.OrderBy(s => (int)s));
                    var r = EnergySimulation.Executer(reglages, mix);
                    Assert.AreEqual(reference.tient, r.tient);
                    Assert.AreEqual(reference.coupure.pas, r.coupure.pas);
                    Assert.AreEqual(reference.reserveFinale, r.reserveFinale, 1e-4f);
                }
            }
        }

        [Test]
        public void BilanVerifieDesJ1Midi()
        {
            var r = EnergySimulation.Executer(ChargerReference(), Mix("N"));
            Assert.IsFalse(r.tient);
            Assert.AreEqual(0, r.coupure.pas);
            Assert.AreEqual(12f, r.coupure.heure, 1e-4f);
        }

        [Test]
        public void LeCalculReagitAUnChangementDePuissance()
        {
            // Copie temporaire : l'asset de reference n'est jamais modifie par ce test.
            var copie = Object.Instantiate(ChargerReference());
            try
            {
                Assert.IsFalse(EnergySimulation.Executer(copie, Mix("N")).tient);
                copie.nucleairePuissance = 100f; // buff temporaire
                Assert.IsTrue(EnergySimulation.Executer(copie, Mix("N")).tient, "Un nucleaire a 100 doit tenir seul");
                copie.nucleairePuissance = 65f;  // retour au profil de reference
                Assert.IsFalse(EnergySimulation.Executer(copie, Mix("N")).tient);

                copie.hydroReserveInitiale = 100f; // nerf temporaire du lac
                Assert.IsFalse(EnergySimulation.Executer(copie, Mix("NHS")).tient, "NHS doit couper avec un petit lac");
            }
            finally
            {
                Object.DestroyImmediate(copie);
            }
            Assert.AreEqual(65f, ChargerReference().nucleairePuissance);
            Assert.AreEqual(400f, ChargerReference().hydroReserveInitiale);
        }

        [Test]
        public void ProfilDeLAssetEgalAuProfilDeReference()
        {
            var asset = ChargerReference();
            var reference = ScriptableObject.CreateInstance<Phase1BalanceSettings>();
            try
            {
                reference.AppliquerProfilReference();
                Assert.AreEqual(JsonUtility.ToJson(reference), JsonUtility.ToJson(asset),
                    "L'asset d'equilibrage a ete modifie par rapport au profil de reference.");
            }
            finally
            {
                Object.DestroyImmediate(reference);
            }
        }

        [Test]
        public void SurplusDetecteUneSeuleFoisAEntree()
        {
            var sim = new EnergySimulation(ChargerReference(), Mix("NHSE"));
            int entrees = 0, pasEnSurplus = 0;
            while (!sim.Termine)
            {
                var s = sim.Avancer();
                if (s.entreeEnSurplus) entrees++;
                if (s.etat == BalanceState.Surplus) pasEnSurplus++;
            }
            Assert.Greater(pasEnSurplus, 10);
            Assert.Less(entrees, pasEnSurplus / 10, "Le flash ne doit pas se redeclencher a chaque pas");
        }

        [Test]
        public void CarteNSEPrivilegieSolaireOuEolienNonVu()
        {
            var reglages = ChargerReference();
            var progres = new Phase1Progress();
            progres.EnregistrerPose(EnergySource.Nucleaire); progres.EnregistrerResultat(EnergySimulation.Executer(reglages, Mix("N")));
            progres.EnregistrerPose(EnergySource.Solaire); progres.EnregistrerResultat(EnergySimulation.Executer(reglages, Mix("NS")));
            progres.EnregistrerPose(EnergySource.Eolien);
            TrialResult nse = EnergySimulation.Executer(reglages, Mix("NSE"));

            progres.MarquerCarteVue(EnergySource.Solaire);
            Assert.AreEqual(EnergySource.Eolien, Phase1Narration.ChoisirCarte(nse, progres));

            progres.MarquerCarteVue(EnergySource.Eolien);
            Assert.AreEqual(EnergySource.Eolien, Phase1Narration.ChoisirCarte(nse, progres), "Les deux vues : derniere source posee");
        }

        [Test]
        public void CarteSourceExplicativeNonVueSinonDernierePosee()
        {
            var reglages = ChargerReference();
            var progres = new Phase1Progress();
            progres.EnregistrerPose(EnergySource.Nucleaire);
            progres.EnregistrerResultat(EnergySimulation.Executer(reglages, Mix("N")));
            progres.EnregistrerPose(EnergySource.Hydraulique);
            TrialResult nh = EnergySimulation.Executer(reglages, Mix("NH"));
            Assert.AreEqual(EnergySource.Hydraulique, Phase1Narration.ChoisirCarte(nh, progres));
            progres.MarquerCarteVue(EnergySource.Hydraulique);
            Assert.AreEqual(EnergySource.Hydraulique, Phase1Narration.ChoisirCarte(nh, progres));
        }

        [Test]
        public void UneSeulePoseParEssai()
        {
            var progres = new Phase1Progress();
            Assert.IsTrue(progres.EnregistrerPose(EnergySource.Nucleaire));
            Assert.IsFalse(progres.EnregistrerPose(EnergySource.Solaire), "Deuxieme source avant la relance");
            Assert.AreEqual(1, progres.OrdrePose.Count);
            Assert.IsTrue(progres.EnregistrerResultat(new TrialResult()));
            Assert.IsFalse(progres.EnregistrerResultat(new TrialResult()), "Double lancement du meme essai");
            Assert.IsFalse(progres.EnregistrerPose(EnergySource.Nucleaire), "Source deja posee");
            Assert.IsTrue(progres.EnregistrerPose(EnergySource.Solaire));
        }

        [Test]
        public void RepliquesDeQuinzeMotsMaximum()
        {
            var dialogue = AssetDatabase.LoadAssetAtPath<Phase1Dialogue>(CheminRepliques);
            Assert.IsNotNull(dialogue, "Asset de repliques introuvable : " + CheminRepliques);
            var trop = new List<string>();
            foreach (var field in typeof(Phase1Dialogue).GetFields())
            {
                object v = field.GetValue(dialogue);
                if (v is Replique r) Verifier(r, trop);
                else if (v is List<Replique> l) l.ForEach(x => Verifier(x, trop));
                else if (v is List<RegleExplication> e) e.ForEach(x => Verifier(x.replique, trop));
            }
            Assert.IsEmpty(trop, string.Join("\n", trop));
        }

        [Test]
        public void ChaqueCauseDeLaMatriceAUneExplicationSpecifique()
        {
            var dialogue = AssetDatabase.LoadAssetAtPath<Phase1Dialogue>(CheminRepliques);
            var reglages = ChargerReference();
            foreach (string mix in new[] { "N", "H", "S", "E", "NH", "NS", "NE", "HS", "HE", "SE", "NSE", "HSE" })
            {
                var r = EnergySimulation.Executer(reglages, Mix(mix));
                var regle = dialogue.Explication(r.Causes);
                Assert.IsNotNull(regle, mix);
                Assert.AreNotEqual(DeficitCause.Aucune, regle.causesRequises, mix + " tombe sur la regle generique");
                Debug.Log($"[Phase1 explication] {mix} -> {regle.nom} : {regle.replique.texte}");
            }
        }

        [Test]
        public void ReserveEtDebitRestentDistincts()
        {
            var reglages = ChargerReference();
            var essai = new EnergySimulation(reglages, Mix("NHSE"));
            bool repos = false, debit = false;
            while (!essai.Termine)
            {
                float avant = essai.ReserveLac;
                var s = essai.Avancer();
                Assert.That(s.hydraulique, Is.InRange(0f, reglages.hydroDebitMax));
                Assert.That(s.reserveLac, Is.InRange(0f, reglages.hydroReserveInitiale));
                if (s.hydraulique == 0 && s.reserveLac > 0) repos = true;
                if (s.hydraulique > 0 && s.reserveLac < avant) debit = true;
                if (reglages.EstNuit(s.heure)) Assert.Zero(s.solaire);
            }
            Assert.IsTrue(repos && debit);
        }

        static void Verifier(Replique r, List<string> trop)
        {
            if (r == null || string.IsNullOrWhiteSpace(r.texte)) return;
            int mots = r.texte.Split(new[] { ' ', '\n' }, System.StringSplitOptions.RemoveEmptyEntries).Count(m => m.Any(char.IsLetterOrDigit));
            if (mots > 15) trop.Add($"{mots} mots : {r.texte}");
        }

        [Test]
        public void FicheDesSourcesSuitLesReglages()
        {
            var r = ChargerReference();
            StringAssert.Contains("65", SourceFiche.Texte(EnergySource.Nucleaire, r));
            StringAssert.Contains("40", SourceFiche.Texte(EnergySource.Hydraulique, r));
            StringAssert.Contains("400", SourceFiche.Texte(EnergySource.Hydraulique, r));
            StringAssert.Contains("110", SourceFiche.Texte(EnergySource.Solaire, r));
            StringAssert.Contains("100", SourceFiche.Texte(EnergySource.Eolien, r));
            foreach (EnergySource s in new[] { EnergySource.Nucleaire, EnergySource.Hydraulique, EnergySource.Solaire, EnergySource.Eolien })
            {
                string t = SourceFiche.Texte(s, r);
                StringAssert.Contains("Puissance", t);
                StringAssert.Contains("Pilotable", t);
                StringAssert.Contains(SourceFiche.Titre(s), t);
            }
            var copie = Object.Instantiate(r);
            try
            {
                copie.nucleairePuissance = 90f;
                StringAssert.Contains("90", SourceFiche.Texte(EnergySource.Nucleaire, copie));
            }
            finally { Object.DestroyImmediate(copie); }
        }

        static IEnumerable<EnergySource[]> Permutations(EnergySource[] items)
        {
            if (items.Length <= 1) { yield return items; yield break; }
            for (int i = 0; i < items.Length; i++)
            {
                var reste = items.Where((_, j) => j != i).ToArray();
                foreach (var p in Permutations(reste))
                    yield return new[] { items[i] }.Concat(p).ToArray();
            }
        }
    }
}
