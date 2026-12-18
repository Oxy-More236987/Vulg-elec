using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace VulgElec.Commun
{
    /// <summary>
    /// Reglages d'une animation d'apparition / disparition d'interface (voir ApparitionUI). Un asset peut etre partage
    /// par plusieurs interfaces ; les modifications s'appliquent en direct, y compris en Play Mode, et sont conservees.
    ///
    /// Choix par defaut (VR) : fondu + leger agrandissement + petite montee, et le « pop » reserve aux petites icones.
    /// - Une carte qui grandit vite depuis 0 dans le champ proche ressemble a un objet qui fonce vers soi (stimulus
    ///   « looming »), qui declenche des reflexes de defense : la carte part donc de 90 % de sa taille, pas de 0.
    /// - Un fondu seul est doux mais peu lisible : une apparition nette attire l'attention (effet d'« abrupt onset ») ;
    ///   le leger mouvement d'echelle et de montee montre d'ou vient la carte (la source pointee).
    /// - Durees courtes : ~200-300 ms pour une apparition (repere courant en conception d'interface), sortie plus
    ///   rapide que l'entree pour que l'interface reste reactive ; courbe qui decelere a l'entree, qui accelere a la sortie.
    /// - Les icones de notes apparaissent en cascade, dans l'ordre de lecture : le regard est guide ligne par ligne.
    /// </summary>
    [CreateAssetMenu(menuName = "Vulg'elec/Reglages d'apparition d'interface", fileName = "ReglagesApparition")]
    [MovedFrom(true, sourceNamespace: "VulgElec.Phase1", sourceAssembly: "Assembly-CSharp", sourceClassName: "ReglagesApparition")]
    public class ReglagesApparition : ScriptableObject
    {
        public enum Changement
        {
            [Tooltip("La carte reste affichee ; seule la cascade des icones est rejouee.")]
            RejouerCascade,
            [Tooltip("Toute l'animation d'apparition est rejouee depuis le debut.")]
            RejouerTout,
            [Tooltip("Le contenu change sans animation.")]
            Aucune,
        }

        [Header("Apparition")]
        [Tooltip("Duree de l'apparition (secondes).")]
        [Min(0f)] public float dureeApparition = 0.22f;
        [Tooltip("Attente avant le debut de l'apparition (secondes).")]
        [Min(0f)] public float delaiApparition = 0f;
        [Tooltip("Progression de l'apparition dans le temps (0 -> 1). Une valeur au-dessus de 1 donne un depassement (« pop »).")]
        public AnimationCurve courbeApparition = new AnimationCurve(new Keyframe(0f, 0f, 2.6f, 2.6f), new Keyframe(1f, 1f, 0f, 0f));
        [Tooltip("Opacite au debut de l'apparition.")]
        [Range(0f, 1f)] public float opaciteDepart = 0f;
        [Tooltip("Taille au debut de l'apparition (1 = taille normale). Eviter de partir de 0 en VR (effet d'objet qui fonce vers soi).")]
        [Range(0f, 1.5f)] public float echelleDepart = 0.9f;
        [Tooltip("Decalage vertical au debut de l'apparition (metres, negatif = la carte monte vers sa place).")]
        public float decalageDepart = -0.015f;

        [Header("Disparition")]
        [Tooltip("Duree de la disparition (secondes). Plus courte que l'apparition : l'interface reste reactive.")]
        [Min(0f)] public float dureeDisparition = 0.14f;
        [Tooltip("Progression de la disparition dans le temps (0 -> 1).")]
        public AnimationCurve courbeDisparition = new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));
        [Tooltip("Taille a la fin de la disparition.")]
        [Range(0f, 1.5f)] public float echelleFin = 0.95f;
        [Tooltip("Decalage vertical a la fin de la disparition (metres).")]
        public float decalageFin = -0.008f;

        [Header("Cascade des elements (icones)")]
        [Tooltip("Les elements listes dans ApparitionUI (icones) apparaissent l'un apres l'autre.")]
        public bool cascade = true;
        [Tooltip("Attente entre le debut de l'apparition et le premier element (secondes).")]
        [Min(0f)] public float delaiCascade = 0.08f;
        [Tooltip("Ecart entre deux elements (secondes).")]
        [Min(0f)] public float intervalleCascade = 0.025f;
        [Tooltip("Duree d'apparition d'un element (secondes).")]
        [Min(0.01f)] public float dureeElement = 0.2f;
        [Tooltip("Taille de depart d'un element (0 = pop depuis rien).")]
        [Range(0f, 1.5f)] public float echelleDepartElement = 0.3f;
        [Tooltip("Progression d'un element : la bosse au-dessus de 1 donne le petit rebond (« pop »).")]
        public AnimationCurve courbeElement = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 4.5f), new Keyframe(0.6f, 1.12f, 0f, 0f), new Keyframe(1f, 1f, 0f, 0f));

        [Header("Comportement")]
        [Tooltip("Quand l'interface affiche un autre contenu sans avoir ete masquee (passage d'une source a l'autre).")]
        public Changement changementDeContenu = Changement.RejouerCascade;
        [Tooltip("Ignorer Time.timeScale (l'animation garde sa vitesse si le jeu est accelere ou en pause).")]
        public bool tempsReel = true;
    }
}
