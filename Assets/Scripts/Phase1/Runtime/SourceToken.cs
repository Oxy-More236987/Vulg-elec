using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Source saisissable de la phase 1 (a placer sur le prefab de la source, a cote de son XRGrabInteractable).
    /// Une main ne peut la saisir que si le directeur l'autorise et qu'elle n'est pas encore posee.
    /// Une tentative refusee est signalee (pour une aide courte) sans rien changer a l'etat de la phase.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class SourceToken : MonoBehaviour, IXRSelectFilter
    {
        [SerializeField] EnergySource source;
        [Tooltip("Renderers assombris quand la source est verrouillee (vide = tous les renderers enfants).")]
        [SerializeField] List<Renderer> renderersAssombris = new List<Renderer>();
        [SerializeField, Range(0f, 1f)] float facteurAssombri = 0.3f;
        [SerializeField, Min(0.05f)] float dureeRetour = 0.35f;
        [Tooltip("Couleur de la source quand on la tient pres d'un socle libre (on peut la poser).")]
        [SerializeField] Color couleurPosePossible = new Color(0.3f, 1f, 0.45f);
        [SerializeField, Min(0.02f)] float dureeAimantation = 0.15f;

        XRGrabInteractable grab;
        Rigidbody corps;
        Vector3 positionInitiale;
        Quaternion rotationInitiale;
        Color[] couleursOrigine;
        Coroutine retour;
        bool tentativeEnCours;
        bool posePossible;
        bool assombrie;

        public EnergySource Source => source;
        public XRGrabInteractable Grab => grab;
        public bool SaisieAutorisee { get; set; }
        public SourceSocket Socle { get; private set; }
        public bool EstPosee => Socle != null;
        public bool EnRetour => retour != null;
        public bool PosePossibleIndiquee => posePossible;

        /// <summary>Survolee par une manette ou une main (pointeur ou contact), hors socles.</summary>
        public bool EstSurvolee
        {
            get
            {
                if (grab == null) return false;
                foreach (IXRHoverInteractor h in grab.interactorsHovering) if (!(h is XRSocketInteractor)) return true;
                return false;
            }
        }
        public bool EstTenueEnMain
        {
            get
            {
                if (grab == null) return false;
                foreach (IXRSelectInteractor i in grab.interactorsSelecting) if (!(i is XRSocketInteractor)) return true;
                return false;
            }
        }

        /// <summary>Centre de la source (boites des colliders), utilise pour le seuil de fixation.</summary>
        public Vector3 Centre
        {
            get
            {
                bool init = false;
                Bounds b = default;
                foreach (Collider c in grab.colliders)
                {
                    if (c == null || !c.enabled) continue;
                    if (!init) { b = c.bounds; init = true; }
                    else b.Encapsulate(c.bounds);
                }
                return init ? b.center : transform.position;
            }
        }

        /// <summary>Boite englobante visible de la source (renderers), pour placer le panneau d'informations.</summary>
        public Bounds Bornes
        {
            get
            {
                bool init = false;
                Bounds b = default;
                foreach (Renderer r in renderersAssombris)
                {
                    if (r == null || !r.enabled) continue;
                    if (!init) { b = r.bounds; init = true; }
                    else b.Encapsulate(r.bounds);
                }
                return init ? b : new Bounds(Centre, Vector3.one * 0.05f);
            }
        }

        public event Action<SourceToken> Saisie;
        public event Action<SourceToken> Relachee;
        /// <summary>Le joueur a essaye de saisir la source alors que ce n'etait pas permis.</summary>
        public event Action<SourceToken> TentativeRefusee;

        public bool canProcess => isActiveAndEnabled;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            corps = GetComponent<Rigidbody>();
            positionInitiale = transform.position;
            rotationInitiale = transform.rotation;
            // Les particules (fumee de la centrale...) ne sont ni assombries ni comptees dans les bornes de la source.
            if (renderersAssombris.Count == 0)
                foreach (Renderer r in GetComponentsInChildren<Renderer>())
                    if (!(r is ParticleSystemRenderer)) renderersAssombris.Add(r);
            couleursOrigine = new Color[renderersAssombris.Count];
            for (int i = 0; i < renderersAssombris.Count; i++) couleursOrigine[i] = Phase1Visuals.CouleurDeBase(renderersAssombris[i]);

            // Les sources restent immobiles quand on ne les tient pas : pas de chute ni de rebond sur la table.
            if (corps != null)
            {
                corps.isKinematic = true;
                corps.useGravity = false;
            }
            grab.throwOnDetach = false;
        }

        void OnEnable()
        {
            grab.selectFilters.Add(this);
            grab.selectEntered.AddListener(OnSelectEntered);
            grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            grab.selectFilters.Remove(this);
            grab.selectEntered.RemoveListener(OnSelectEntered);
            grab.selectExited.RemoveListener(OnSelectExited);
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            // Les socles de la phase n'utilisent plus de XRSocketInteractor : aucun socle XR ne prend une source.
            if (interactor is XRSocketInteractor) return false;
            return SaisieAutorisee && !EstPosee;
        }

        void Update()
        {
            // Tentative de saisie refusee : une main survole la source et serre la gachette.
            bool tente = false;
            if (!SaisieAutorisee || EstPosee)
            {
                foreach (IXRHoverInteractor h in grab.interactorsHovering)
                    if (!(h is XRSocketInteractor) && h is IXRSelectInteractor s && s.isSelectActive) { tente = true; break; }
            }
            if (tente && !tentativeEnCours) TentativeRefusee?.Invoke(this);
            tentativeEnCours = tente;
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor) return;
            if (retour != null) { StopCoroutine(retour); retour = null; }
            Saisie?.Invoke(this);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor) return;
            if (corps != null)
            {
                corps.isKinematic = true;
                corps.useGravity = false;
            }
            IndiquerPosePossible(false);
            Relachee?.Invoke(this);
        }

        /// <summary>Appele par le socle quand il prend la source. Elle n'en bouge plus pendant la phase.</summary>
        public void MarquerPosee(SourceSocket socle)
        {
            if (retour != null) { StopCoroutine(retour); retour = null; }
            Socle = socle;
        }

        /// <summary>
        /// Place la source sur un point de fixation, comme le faisait le XRSocketInteractor : le point d'accroche
        /// de la source (attachTransform du grab, sinon son pivot) rejoint le point de fixation, en douceur.
        /// </summary>
        public void AllerSur(Transform cible)
        {
            if (retour != null) StopCoroutine(retour);
            Transform accroche = grab.attachTransform != null ? grab.attachTransform : transform;
            Quaternion relRot = Quaternion.Inverse(transform.rotation) * accroche.rotation;
            Vector3 relPos = transform.InverseTransformPoint(accroche.position);
            Quaternion rot = cible.rotation * Quaternion.Inverse(relRot);
            Vector3 pos = cible.position - rot * Vector3.Scale(relPos, transform.lossyScale);
            retour = StartCoroutine(Glisser(pos, rot, dureeAimantation));
        }

        public void RevenirASaPlace()
        {
            if (EstPosee || EstTenueEnMain) return;
            if (retour != null) StopCoroutine(retour);
            retour = StartCoroutine(Glisser(positionInitiale, rotationInitiale, dureeRetour));
        }

        IEnumerator Glisser(Vector3 pos, Quaternion rot, float duree)
        {
            Vector3 p0 = transform.position;
            Quaternion r0 = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duree)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, pos, k), Quaternion.Slerp(r0, rot, k));
                yield return null;
            }
            transform.SetPositionAndRotation(pos, rot);
            retour = null;
        }

        /// <summary>Teinte la source quand elle est tenue assez pres d'un socle libre pour y etre posee.</summary>
        public void IndiquerPosePossible(bool possible)
        {
            if (posePossible == possible) return;
            posePossible = possible;
            if (possible)
            {
                foreach (Renderer r in renderersAssombris)
                    if (r != null) Phase1Visuals.Teinter(r, couleurPosePossible, 0.8f);
            }
            else Assombrir(assombrie);
        }

        public void Assombrir(bool sombre)
        {
            assombrie = sombre;
            if (posePossible) return;
            for (int i = 0; i < renderersAssombris.Count; i++)
            {
                Renderer r = renderersAssombris[i];
                if (r == null) continue;
                if (sombre)
                {
                    Color c = couleursOrigine[i] * facteurAssombri;
                    c.a = couleursOrigine[i].a;
                    Phase1Visuals.Teinter(r, c);
                }
                else Phase1Visuals.RetirerTeinte(r);
            }
        }
    }
}
