using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Socle de la maquette (SnapPoint), sans collider : la pose est decidee par la distance, au relachement.
    /// Le socle prend une source de la phase 1 s'il est libre, si le directeur autorise la pose et si le centre
    /// de la source est a moins du seuil de fixation (10 cm par defaut, reglable sur le directeur).
    /// Pendant que la source est tenue pres d'un socle libre, la source et le socle changent de couleur.
    /// L'ancien XRSocketInteractor du SnapPoint est desactive : il ne sert plus et n'a plus de zone de detection.
    /// </summary>
    public class SourceSocket : MonoBehaviour
    {
        [Tooltip("Point ou se place la source (SnapAttach). Vide = ce transform.")]
        [SerializeField] Transform pointDeFixation;
        [Tooltip("Visuel du socle : brille quand il est libre et qu'une pose est attendue.")]
        [SerializeField] Renderer indicateur;
        [Tooltip("Lien visuel entre la source posee et la ville (s'allume a la pose).")]
        [SerializeField] LineRenderer lienVille;
        [SerializeField] Color couleurLibre = new Color(0.2f, 0.9f, 1f);
        [SerializeField] Color couleurRepos = new Color(0.25f, 0.3f, 0.35f);
        [SerializeField] Color couleurOccupe = new Color(1f, 0.85f, 0.2f);
        [SerializeField] Color couleurCible = new Color(0.25f, 1f, 0.4f);

        bool enValeur;
        bool cible;

        public Transform PointDeFixation => pointDeFixation != null ? pointDeFixation : transform;
        public SourceToken Occupant { get; private set; }
        public bool EstLibre => Occupant == null;
        public bool EstCible => cible;

        /// <summary>Renseigne par le directeur : la pose de cette source sur ce socle est-elle permise maintenant ?</summary>
        public Func<SourceToken, SourceSocket, bool> PoseAutorisee { get; set; }
        public float Seuil { get; set; } = 0.10f;
        public event Action<SourceSocket, SourceToken> SourcePosee;

        void Awake()
        {
            if (pointDeFixation == null) pointDeFixation = transform.Find("SnapAttach");
            // Plus de zone de detection : ni trigger, ni XRSocketInteractor actif sur le socle.
            var ancien = GetComponent<XRSocketInteractor>();
            if (ancien != null) ancien.enabled = false;
            foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
            if (lienVille != null) lienVille.enabled = false;
            MettreEnValeur(false);
        }

        public void AppliquerSeuil(float seuil) => Seuil = seuil;

        public float Distance(SourceToken source) => Vector3.Distance(PointDeFixation.position, source.Centre);

        /// <summary>Le socle accepterait-il cette source si elle etait relachee maintenant ?</summary>
        public bool Accepte(SourceToken s)
        {
            if (s == null || !EstLibre || s.EstPosee) return false;
            if (PoseAutorisee == null || !PoseAutorisee(s, this)) return false;
            return Distance(s) <= Seuil;
        }

        /// <summary>Pose la source : elle glisse sur le point de fixation et n'en bouge plus pendant la phase.</summary>
        public bool Poser(SourceToken s)
        {
            if (!Accepte(s)) return false;
            Occupant = s;
            IndiquerCible(false);
            s.MarquerPosee(this);
            s.AllerSur(PointDeFixation);
            Phase1Visuals.Teinter(indicateur, couleurOccupe, 1.5f);
            SourcePosee?.Invoke(this, s);
            return true;
        }

        /// <summary>Retour visuel : une source tenue est assez pres de ce socle pour y etre posee.</summary>
        public void IndiquerCible(bool actif)
        {
            if (cible == actif) return;
            cible = actif;
            if (!EstLibre) return;
            if (actif) Phase1Visuals.Teinter(indicateur, couleurCible, 2.5f);
            else MettreEnValeur(enValeur);
        }

        public void RelierALaVille(Transform ancrageVille)
        {
            if (lienVille == null || ancrageVille == null) return;
            lienVille.useWorldSpace = true;
            lienVille.positionCount = 3;
            Vector3 a = PointDeFixation.position;
            Vector3 b = ancrageVille.position;
            Vector3 milieu = (a + b) * 0.5f + Vector3.up * (0.05f + 0.15f * Vector3.Distance(a, b));
            lienVille.SetPosition(0, a);
            lienVille.SetPosition(1, milieu);
            lienVille.SetPosition(2, b);
            lienVille.enabled = true;
        }

        /// <summary>Socle libre mis en valeur quand le joueur doit poser une source.</summary>
        public void MettreEnValeur(bool actif)
        {
            enValeur = actif;
            if (!EstLibre || cible) return;
            Phase1Visuals.Teinter(indicateur, actif ? couleurLibre : couleurRepos, actif ? 1.2f : 0f);
        }
    }
}
