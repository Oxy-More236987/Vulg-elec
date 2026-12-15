using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Socle de la maquette : complete le XRSocketInteractor existant (SnapPoint).
    /// Le socle ne prend qu'une source de la phase 1, s'il est libre, si le directeur autorise la pose
    /// et si le centre de la source est a moins du seuil de fixation (10 cm par defaut, reglable sur le directeur).
    /// </summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    public class SourceSocket : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
    {
        [Tooltip("Visuel du socle : brille quand il est libre et qu'une pose est attendue.")]
        [SerializeField] Renderer indicateur;
        [Tooltip("Lien visuel entre la source posee et la ville (s'allume a la pose).")]
        [SerializeField] LineRenderer lienVille;
        [SerializeField] Color couleurLibre = new Color(0.2f, 0.9f, 1f);
        [SerializeField] Color couleurRepos = new Color(0.25f, 0.3f, 0.35f);
        [SerializeField] Color couleurOccupe = new Color(1f, 0.85f, 0.2f);

        XRSocketInteractor socket;

        public XRSocketInteractor Socket => socket;
        public Transform PointDeFixation => socket.attachTransform != null ? socket.attachTransform : transform;
        public SourceToken Occupant { get; private set; }
        public bool EstLibre => Occupant == null;

        /// <summary>Renseigne par le directeur : la pose de cette source sur ce socle est-elle permise maintenant ?</summary>
        public Func<SourceToken, SourceSocket, bool> PoseAutorisee { get; set; }
        public float Seuil { get; set; } = 0.10f;
        public event Action<SourceSocket, SourceToken> SourcePosee;

        public bool canProcess => isActiveAndEnabled;

        void Awake()
        {
            socket = GetComponent<XRSocketInteractor>();
            if (lienVille != null) lienVille.enabled = false;
            MettreEnValeur(false);
        }

        void OnEnable()
        {
            socket.selectFilters.Add(this);
            socket.hoverFilters.Add(this);
            socket.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            socket.selectFilters.Remove(this);
            socket.hoverFilters.Remove(this);
            socket.selectEntered.RemoveListener(OnSelectEntered);
        }

        /// <summary>Agrandit au besoin la zone de detection du socle pour couvrir le seuil.</summary>
        public void AppliquerSeuil(float seuil)
        {
            Seuil = seuil;
            var sphere = GetComponent<SphereCollider>();
            if (sphere != null) sphere.radius = Mathf.Max(sphere.radius, seuil + 0.05f);
        }

        public float Distance(SourceToken source) => Vector3.Distance(PointDeFixation.position, source.Centre);

        SourceToken Source(IXRInteractable interactable)
        {
            var c = interactable as Component;
            return c != null ? c.GetComponent<SourceToken>() : null;
        }

        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
        {
            SourceToken s = Source(interactable);
            return s != null && (s == Occupant || (EstLibre && !s.EstPosee));
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            SourceToken s = Source(interactable);
            if (s == null) return false;
            if (s == Occupant) return true; // garde la source posee
            if (!EstLibre || s.EstPosee) return false;
            if (PoseAutorisee == null || !PoseAutorisee(s, this)) return false;
            return Distance(s) <= Seuil;
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            SourceToken s = Source(args.interactableObject);
            if (s == null || Occupant != null) return;
            Occupant = s;
            s.MarquerPosee(this);
            Phase1Visuals.Teinter(indicateur, couleurOccupe, 1.5f);
            SourcePosee?.Invoke(this, s);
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
            if (!EstLibre) return;
            Phase1Visuals.Teinter(indicateur, actif ? couleurLibre : couleurRepos, actif ? 1.2f : 0f);
        }
    }
}
