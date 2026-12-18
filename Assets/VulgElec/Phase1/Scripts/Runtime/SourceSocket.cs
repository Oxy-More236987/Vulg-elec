using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using VulgElec.Commun;

namespace VulgElec.Phase1
{
    public enum RestrictionSocle
    {
        [InspectorName("Toutes les sources")] ToutesLesSources,
        [InspectorName("Seulement la liste")] SeulementLaListe,
        [InspectorName("Toutes sauf la liste")] ToutesSaufLaListe,
    }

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

        [Header("Fantome de la source tenue")]
        [Tooltip("Contour de la source tenue, a sa place sur ce socle : on peut la poser ici.")]
        [SerializeField] Color couleurFantome = Color.white;
        [Tooltip("Contour quand la source est assez pres : la relacher maintenant la construit ici.")]
        [SerializeField] Color couleurFantomeCible = new Color(0.25f, 1f, 0.4f);

        [Header("Restrictions de pose")]
        [Tooltip("Quelles sources peuvent se poser sur ce socle.\n" +
                 "Toutes les sources : aucune restriction.\n" +
                 "Seulement la liste : uniquement les sources de la liste (ex. socle de la rivière : Hydraulique).\n" +
                 "Toutes sauf la liste : les sources de la liste sont refusées ici.")]
        [SerializeField] RestrictionSocle restriction = RestrictionSocle.ToutesLesSources;
        [Tooltip("Sources concernées par la restriction ci-dessus.")]
        [SerializeField] List<EnergySource> sourcesListe = new List<EnergySource>();
        [Tooltip("Avec « Seulement la liste » : coché, ce socle est le SEUL emplacement possible pour ces sources " +
                 "(elles sont refusées sur tous les autres socles). Ex. : le barrage ne se pose que sur l'eau.")]
        [SerializeField] bool emplacementExclusif = true;

        [SerializeField] Color couleurIncompatible = new Color(.82f,.35f,.2f);
        [SerializeField, Min(.2f)] float periodeCible = 1.25f;
        [SerializeField, Range(0,1)] float amplitudeCible = .45f;

        public void IndiquerIncompatible()
        {
            if (EstLibre) TeinteRendu.Teinter(indicateur, couleurIncompatible, .25f);
        }

        void Update()
        {
            if (cible && EstLibre && amplitudeCible > 0 && indicateur && indicateur.isVisible)
                TeinteRendu.Teinter(indicateur, couleurCible, 2 + amplitudeCible * Mathf.Sin(Time.time * 2 * Mathf.PI / periodeCible));
        }

        bool enValeur;
        bool cible;
        readonly Dictionary<SourceToken, FantomeSource> fantomes = new Dictionary<SourceToken, FantomeSource>();
        FantomeSource fantomeActif;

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

        /// <summary>Restriction propre a ce socle (sans tenir compte des emplacements exclusifs des autres socles).</summary>
        public bool AutoriseSource(EnergySource source)
        {
            switch (restriction)
            {
                case RestrictionSocle.SeulementLaListe: return sourcesListe.Contains(source);
                case RestrictionSocle.ToutesSaufLaListe: return !sourcesListe.Contains(source);
                default: return true;
            }
        }

        /// <summary>Ce socle est-il l'emplacement exclusif de cette source (elle n'a le droit d'aller nulle part ailleurs) ?</summary>
        public bool EstReservePour(EnergySource source) =>
            emplacementExclusif && restriction == RestrictionSocle.SeulementLaListe && sourcesListe.Contains(source);

        /// <summary>Configuration par les outils d'editeur.</summary>
        public void DefinirRestriction(RestrictionSocle mode, IEnumerable<EnergySource> liste, bool exclusif)
        {
            restriction = mode;
            sourcesListe = new List<EnergySource>(liste);
            emplacementExclusif = exclusif;
        }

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
            CacherFantome();
            s.MarquerPosee(this);
            s.Construire(PointDeFixation);
            TeinteRendu.Teinter(indicateur, couleurOccupe, 1.5f);
            SourcePosee?.Invoke(this, s);
            return true;
        }

        /// <summary>Retour visuel : une source tenue est assez pres de ce socle pour y etre posee.</summary>
        public void IndiquerCible(bool actif)
        {
            if (cible == actif) return;
            cible = actif;
            if (fantomeActif != null) fantomeActif.Colorer(actif ? couleurFantomeCible : couleurFantome);
            if (!EstLibre) return;
            if (actif) TeinteRendu.Teinter(indicateur, couleurCible, 2.5f);
            else MettreEnValeur(enValeur);
        }

        /// <summary>
        /// Montre la source tenue a sa place sur ce socle, en contour (cree a la premiere demande, puis reutilise).
        /// </summary>
        public void AfficherFantome(SourceToken s)
        {
            CacherFantome();
            if (s == null || !EstLibre) return;
            if (!fantomes.TryGetValue(s, out FantomeSource f) || f == null)
            {
                f = FantomeSource.Creer(s, transform);
                fantomes[s] = f;
                if (f == null) return;
            }
            s.PoseSur(PointDeFixation, out Vector3 pos, out Quaternion rot);
            f.Placer(pos, rot, s.transform.lossyScale);
            f.Colorer(cible ? couleurFantomeCible : couleurFantome);
            f.gameObject.SetActive(true);
            fantomeActif = f;
        }

        public void CacherFantome()
        {
            if (fantomeActif != null) fantomeActif.gameObject.SetActive(false);
            fantomeActif = null;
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
            TeinteRendu.Teinter(indicateur, actif ? couleurLibre : couleurRepos, actif ? 1.2f : 0f);
        }
    }
}
