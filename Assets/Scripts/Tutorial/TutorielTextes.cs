using UnityEngine;
using VulgElec.Phase1;

namespace VulgElec.Tutoriel
{
    /// <summary>
    /// Textes du tutoriel de branchement (sous-titres d'Alex et tableau de mission), lus par TutorielBranchement.
    /// Ils se modifient dans Assets/Contenu/TEXTES_DU_JEU.txt, comme ceux de la phase 1 ; aucun texte n'est ecrit dans le code.
    /// </summary>
    [CreateAssetMenu(menuName = "Vulg'elec/Tutoriel/Textes du tutoriel", fileName = "Tutoriel_Textes")]
    public class TutorielTextes : ScriptableObject
    {
        [Header("Tableau de mission")]
        public string titreMission;
        public string etapeTelephone;
        public string etapeChargeur;
        public string etapePrise;

        [Header("Consignes")]
        public Replique consigneApproche = new Replique();
        public Replique consigneBranchement = new Replique();
        public Replique consigneSaisie = new Replique();
        public Replique consignePrendreVert = new Replique();
        public Replique consignePoserVert = new Replique();
        public Replique consignePrendreOrange = new Replique();
        public Replique consignePoserOrange = new Replique();
        public Replique consignePrendreChargeur = new Replique();
        public Replique consignePoserChargeur = new Replique();

        [Header("Conclusion")]
        public Replique conclusionBranche = new Replique();
        [Tooltip("Derniere phrase : sa duree laisse le temps de lire pendant le fondu.")]
        public Replique conclusionCourant = new Replique("", 8f);

        [Header("Retours immediats")]
        public Replique aideReussite = new Replique();
        public Replique aideGachette = new Replique();
        public Replique aideLache = new Replique();

        /// <summary>Libelle de la ligne « index » du tableau de mission (0 = telephone, 1 = chargeur, 2 = prise).</summary>
        public string Etape(int index) => index == 0 ? etapeTelephone : index == 1 ? etapeChargeur : etapePrise;
    }
}
