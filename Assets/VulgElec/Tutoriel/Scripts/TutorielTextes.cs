using UnityEngine;
using VulgElec.Commun;

namespace VulgElec.Tutoriel
{
    /// <summary>
    /// Textes du tutoriel « Brancher le telephone » (sous-titres d'Alex et tableau de mission), lus par TutorielBranchement.
    /// Ils se modifient dans Assets/VulgElec/Tutoriel/TEXTES_TUTORIEL.txt, comme ceux de la phase 1 ; aucun texte n'est ecrit dans le code.
    /// Chaque replique peut recevoir sa voix (champ Voix) : sans voix, seul le sous-titre s'affiche.
    /// </summary>
    [CreateAssetMenu(menuName = "Vulg'elec/Tutoriel/Textes du tutoriel", fileName = "Tutoriel_Textes")]
    public class TutorielTextes : ScriptableObject
    {
        [Header("Tableau de mission (dans l'ordre du scenario)")]
        public string titreMission;
        [Tooltip("Ligne 1 : le bloc d'alimentation dans la prise du mur.")]
        public string etapePrise;
        [Tooltip("Ligne 2 : le cable dans le bloc d'alimentation.")]
        public string etapeChargeur;
        [Tooltip("Ligne 3 : le telephone branche au cable.")]
        public string etapeTelephone;

        [Header("1 · Accueil")]
        public Replique accueil = new Replique();                 // AUDIO 01

        [Header("2 · Commandes")]
        public Replique regarderManettes = new Replique();        // AUDIO 02 (aussi le rappel)

        [Header("3 · Bloc d'alimentation")]
        public Replique brancherBloc = new Replique();            // AUDIO 03
        public Replique reussiteBloc = new Replique();            // AUDIO 04
        public Replique echecBloc = new Replique();               // AUDIO 05

        [Header("4 · Reperer le cable")]
        public Replique chercherCable = new Replique();           // AUDIO 06
        public Replique cableTrouve = new Replique();             // AUDIO 07

        [Header("5 · Cable a distance")]
        public Replique deplacerCable = new Replique();           // AUDIO 08
        public Replique reussiteCable = new Replique();           // AUDIO 09
        public Replique echecCable = new Replique();              // AUDIO 10

        [Header("6 · Telephone")]
        public Replique brancherTelephone = new Replique();       // AUDIO 11

        [Header("7 · Conclusion (AUDIO 12, en deux phrases)")]
        public Replique conclusionBranche = new Replique();
        public Replique conclusionCourant = new Replique();

        [Header("8 · Teleportation")]
        public Replique teleportation = new Replique();           // AUDIO 13
        public Replique chercherTeleporteur = new Replique();     // AUDIO 14 (aussi le rappel)
        public Replique reussiteTeleportation = new Replique();   // AUDIO 15

        [Header("9 · Fin")]
        [Tooltip("Derniere phrase : la transition vers la ville attend la fin de sa lecture.")]
        public Replique fin = new Replique();                     // AUDIO 16

        [Header("Retour immediat")]
        [Tooltip("Le joueur appuie sur la gachette (index) en visant une piece au lieu du bouton du cote.")]
        public Replique aideGachette = new Replique();

        /// <summary>Libelle de la ligne « index » du tableau de mission (0 = prise, 1 = cable, 2 = telephone).</summary>
        public string Etape(int index) => index == 0 ? etapePrise : index == 1 ? etapeChargeur : etapeTelephone;
    }
}
