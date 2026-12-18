using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using VulgElec.Commun;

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

        [Header("Animation de construction")]
        [Tooltip("Hauteur d'ou la source tombe sur son socle (m).")]
        [SerializeField, Min(0f)] float hauteurChute = 0.04f;
        [SerializeField, Min(0.02f)] float dureeChute = 0.09f;
        [Tooltip("Ecrasement a l'impact (0 = aucun, 0,3 = la source perd 30 % de sa hauteur).")]
        [SerializeField, Range(0f, 0.5f)] float ecrasement = 0.28f;
        [SerializeField, Min(0.05f)] float dureeRebond = 0.5f;
        [SerializeField] Color couleurOnde = new Color(1f, 1f, 1f, 0.9f);

        XRGrabInteractable grab;
        Rigidbody corps;
        Vector3 positionInitiale;
        Quaternion rotationInitiale;
        Color[] couleursOrigine;
        Coroutine retour;
        [SerializeField] RetourInteraction retourSensoriel = new RetourInteraction();
        [SerializeField, Min(0)] float dureeSaisie = .14f;
        [SerializeField, Min(0)] float attenteRetour = .16f;
        [SerializeField] AnimationCurve glissement = AnimationCurve.EaseInOut(0,0,1,1);
        InteractorHandedness main;
        public void SignalerRefus() => retourSensoriel.Jouer(this, default, 2);
        void OnDestroy() => retourSensoriel.Liberer();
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
            for (int i = 0; i < renderersAssombris.Count; i++) couleursOrigine[i] = TeinteRendu.CouleurDeBase(renderersAssombris[i]);

            // Les sources restent immobiles quand on ne les tient pas : pas de chute ni de rebond sur la table.
            if (corps != null)
            {
                corps.isKinematic = true;
                corps.useGravity = false;
            }
            grab.throwOnDetach = false;
            grab.attachEaseInTime = dureeSaisie;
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
            if (tente && !tentativeEnCours) { retourSensoriel.Jouer(this, default, 2); TentativeRefusee?.Invoke(this); }
            tentativeEnCours = tente;
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor) return;
            if (retour != null) { StopCoroutine(retour); retour = null; }
            main = args.interactorObject.handedness;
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
        /// Pose finale sur un point de fixation, comme le faisait le XRSocketInteractor : le point d'accroche
        /// de la source (attachTransform du grab, sinon son pivot) rejoint le point de fixation.
        /// Sert aussi a placer le fantome de la source sur les socles.
        /// </summary>
        public void PoseSur(Transform cible, out Vector3 pos, out Quaternion rot)
        {
            Transform accroche = grab.attachTransform != null ? grab.attachTransform : transform;
            Quaternion relRot = Quaternion.Inverse(transform.rotation) * accroche.rotation;
            Vector3 relPos = transform.InverseTransformPoint(accroche.position);
            rot = cible.rotation * Quaternion.Inverse(relRot);
            pos = cible.position - rot * Vector3.Scale(relPos, transform.lossyScale);
        }

        /// <summary>
        /// Construction sur le socle (animation procedurale, facon jeu de construction « cozy ») :
        /// la source file au-dessus de sa place, tombe, s'ecrase un peu a l'impact puis rebondit jusqu'a sa forme,
        /// pendant qu'un anneau s'elargit au sol.
        /// </summary>
        public void Construire(Transform cible)
        {
            if (retour != null) StopCoroutine(retour);
            PoseSur(cible, out Vector3 pos, out Quaternion rot);
            retour = StartCoroutine(AnimerConstruction(pos, rot));
        }

        public void RevenirASaPlace()
        {
            if (EstPosee || EstTenueEnMain) return;
            if (retour != null) StopCoroutine(retour);
            retour = StartCoroutine(Glisser(positionInitiale, rotationInitiale, dureeRetour));
        }

        IEnumerator Glisser(Vector3 pos, Quaternion rot, float duree)
        {
            yield return new WaitForSeconds(attenteRetour);
            yield return Deplacer(pos, rot, duree, false);
            retour = null;
        }

        IEnumerator Deplacer(Vector3 pos, Quaternion rot, float duree, bool accelerer)
        {
            Vector3 p0 = transform.position;
            Quaternion r0 = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duree)
            {
                float k = accelerer ? t * t : glissement.Evaluate(t);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, pos, k), Quaternion.Slerp(r0, rot, k));
                yield return null;
            }
            transform.SetPositionAndRotation(pos, rot);
        }

        IEnumerator AnimerConstruction(Vector3 pos, Quaternion rot)
        {
            Vector3 echelle = transform.localScale;
            yield return Deplacer(pos + Vector3.up * hauteurChute, rot, dureeAimantation, false);
            yield return Deplacer(pos, rot, dureeChute, true);

            // Impact : ancre au pied de la source, qui reste collee au sol pendant l'ecrasement.
            retourSensoriel.Jouer(this, main, 1);
            Bounds b = Bornes;
            Vector3 ancre = new Vector3(b.center.x, b.min.y, b.center.z);
            FantomeSource.JouerOnde(this, ancre + Vector3.up * 0.002f, Mathf.Max(b.extents.x, b.extents.z), couleurOnde);
            Vector3 versPivot = Quaternion.Inverse(rot) * (pos - ancre);
            for (float t = 0f; t < dureeRebond; t += Time.deltaTime)
            {
                // Ressort amorti : ecrase a l'impact (y < 1), depasse, puis se stabilise ; volume a peu pres conserve.
                float y = 1f - ecrasement * Mathf.Exp(-7f * t) * Mathf.Cos(17f * t);
                var k = new Vector3(1f / Mathf.Sqrt(y), y, 1f / Mathf.Sqrt(y));
                transform.localScale = Vector3.Scale(echelle, k);
                transform.position = ancre + rot * Vector3.Scale(k, versPivot);
                yield return null;
            }
            transform.localScale = echelle;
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
                    if (r != null) TeinteRendu.Teinter(r, couleurPosePossible, 0.8f);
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
                    TeinteRendu.Teinter(r, c);
                }
                else TeinteRendu.RetirerTeinte(r);
            }
        }
    }
}
