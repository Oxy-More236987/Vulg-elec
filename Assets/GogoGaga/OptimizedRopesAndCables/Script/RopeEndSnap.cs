using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
// XRI 3.x. Avec XRI 2.x, supprimer les deux lignes "using ...Interactables;" et "using ...Interactors;"
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace GogoGaga.OptimizedRopesAndCables
{
    /// <summary>
    /// A mettre sur l'extrémité de la corde (avec le XRGrabInteractable).
    /// Select Entered -> OnSelectEntered, Select Exited -> OnSelectExited.
    ///
    /// - Pris par un XRSocketInteractor : le socket le place, et il n'est plus attrapable.
    /// - Relâché par la main sans être pris par un socket : retour au point d'origine.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class RopeEndSnap : MonoBehaviour
    {
        [Tooltip("Délai laissé au socket pour prendre l'objet après le relâchement de la main")]
        [SerializeField] private float snapGraceTime = 0.1f;

        [Tooltip("Optionnel : objet qui porte lui-même la prise (ex. un téléphone et son port). " +
                 "S'il est relâché alors que ce socket tient déjà une pièce, il est branché : il reste là et se verrouille " +
                 "au lieu de revenir à son point d'origine.")]
        [SerializeField] private XRSocketInteractor socketPorteur;

        public bool IsSnapped => snapped;

        private XRGrabInteractable grab;
        private Rigidbody rb;
        private Transform originParent;
        private Vector3 originLocalPosition;
        private Quaternion originLocalRotation;
        private bool snapped;
        bool verrouillage;
        InteractorHandedness main;
        float derniereSortie = -100;
        RopeEndSnap fiche;
        UnityEngine.Animations.ParentConstraint suivi;
        [Header("Insertion après acceptation par la prise XRI")]
        [SerializeField, Min(.01f)] float dureeInsertion = .14f;
        [SerializeField, Min(.01f)] float distanceDouce = .08f;
        [SerializeField, Range(1,180)] float angleDoux = 75;
        [SerializeField] AnimationCurve attraction = AnimationCurve.EaseInOut(0,0,1,1);
        [Header("Retour après le délai de capture")]
        [SerializeField, Min(.01f)] float dureeRetour = .48f;
        [SerializeField, Min(0)] float hauteurArc = .035f;
        [SerializeField] AnimationCurve retour = AnimationCurve.EaseInOut(0,0,1,1);
        [SerializeField] RetourInteraction retourSensoriel = new RetourInteraction();

        public bool Verrouillage => verrouillage;
        public void Refuser() => retourSensoriel.Jouer(this, default, 2);
        private InteractionLayerMask originLayers;
        private bool originKinematic;
        private bool porteurBranche;   // le socketPorteur a pris une piece (elle peut ensuite se verrouiller et liberer le socket)

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            rb = GetComponent<Rigidbody>();
            suivi = GetComponent<UnityEngine.Animations.ParentConstraint>();
            if (socketPorteur && socketPorteur.TryGetComponent<SocketObjectFilter>(out var filtre))
                fiche = filtre.Fiche;
            originLayers = grab.interactionLayers;
            if (rb) originKinematic = rb.isKinematic;

            originParent = transform.parent;
            originLocalPosition = transform.localPosition;
            originLocalRotation = transform.localRotation;

            if (socketPorteur) socketPorteur.selectEntered.AddListener(QuandPorteurBranche);
        }

        private void OnDestroy()
        {
            retourSensoriel.Liberer();
            if (socketPorteur) socketPorteur.selectEntered.RemoveListener(QuandPorteurBranche);
        }

        private void QuandPorteurBranche(SelectEnterEventArgs args) => porteurBranche = true;

        public void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (snapped || verrouillage) return;
            StopAllCoroutines();
            if (args.interactorObject is XRSocketInteractor prise)
            {
                verrouillage = true;
                var cible = prise.GetAttachTransform(grab);
                if (suivi) suivi.constraintActive = false;
                StartCoroutine(Inserer(cible));
            }
            else main = args.interactorObject.handedness;
        }

        public void OnSelectExited(SelectExitEventArgs args)
        {
            if (snapped || verrouillage || args.interactorObject is XRSocketInteractor) return;
            derniereSortie = Time.time;
            StartCoroutine(Retourner());
        }

        public void ResetEnd()
        {
            verrouillage = true;
            if (grab.isSelected && grab.interactionManager)
                grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            StopAllCoroutines();
            porteurBranche = snapped = verrouillage = false;
            main = default;
            if (suivi) suivi.constraintActive = false;
            grab.interactionLayers = originLayers;
            grab.enabled = true;
            if (rb) rb.isKinematic = originKinematic;
            MoveToOrigin();
        }

        void Immobiliser()
        {
            grab.interactionLayers = 0;
            grab.enabled = false;
            if (rb) rb.isKinematic = true;
        }

        IEnumerator Inserer(Transform cible)
        {
            var depart = transform.position;
            var rotation = transform.rotation;
            var point = grab.attachTransform ? grab.attachTransform : transform;
            var decalage = Quaternion.Inverse(rotation) * (point.position - depart);
            var relatif = Quaternion.Inverse(point.rotation) * rotation;
            float ecart = cible ? Vector3.Distance(point.position, cible.position) : 0;
            float angle = cible ? Quaternion.Angle(point.rotation, cible.rotation) : 0;
            float duree = dureeInsertion * (1 + .5f * Mathf.Clamp01(Mathf.Max(ecart / distanceDouce, angle / angleDoux)));
            yield return null; // laisser XRI terminer SelectEntered avant de désactiver la saisie
            Immobiliser();
            for (float t = 0; cible; t += Time.deltaTime)
            {
                var fin = cible.rotation * relatif;
                float k = t >= duree ? 1 : attraction.Evaluate(t / duree);
                transform.SetPositionAndRotation(Vector3.Lerp(depart, cible.position - fin * decalage, k),
                                                 Quaternion.Slerp(rotation, fin, k));
                if (t >= duree) break;
                yield return null;
            }
            if (!cible) { ResetEnd(); yield break; }
            if (suivi) suivi.constraintActive = true;
            snapped = true;
            verrouillage = false;
            var porteur = cible.GetComponentInParent<RopeEndSnap>();
            if (porteur && porteur.socketPorteur && porteur.fiche == this)
                porteur.retourSensoriel.Jouer(porteur, porteur.main);
            else retourSensoriel.Jouer(this, Time.time - derniereSortie < 1 ? main : default);
        }

        bool Connecte => porteurBranche || (fiche && (fiche.IsSnapped || fiche.Verrouillage)) || (socketPorteur && socketPorteur.hasSelection);

        IEnumerator Retourner()
        {
            yield return new WaitForSeconds(snapGraceTime);
            var depart = transform.position;
            var rotation = transform.rotation;
            for (float t = 0; ; t += Time.deltaTime)
            {
                if (grab.isSelected || snapped || verrouillage) yield break;
                if (Connecte)
                {
                    snapped = true;
                    Immobiliser();
                    yield break;
                }
                if (rb) rb.isKinematic = true;
                if (t >= dureeRetour) break;
                float k = Mathf.Clamp01(retour.Evaluate(t / dureeRetour));
                var fin = originParent ? originParent.TransformPoint(originLocalPosition) : originLocalPosition;
                var rot = originParent ? originParent.rotation * originLocalRotation : originLocalRotation;
                transform.SetPositionAndRotation(Vector3.Lerp(depart, fin, k) + Vector3.up * (4 * hauteurArc * k * (1-k)),
                                                 Quaternion.Slerp(rotation, rot, k));
                yield return null;
            }
            MoveToOrigin();
            if (rb) rb.isKinematic = originKinematic;
        }

        private void MoveToOrigin()
        {
            if (originParent)
            {
                transform.SetPositionAndRotation(
                    originParent.TransformPoint(originLocalPosition),
                    originParent.rotation * originLocalRotation);
            }
            else
            {
                transform.SetPositionAndRotation(originLocalPosition, originLocalRotation);
            }

            if (rb)
            {
                // Avec l'interpolation, le Rigidbody reecrit le Transform a l'image suivante : on le place lui aussi.
                rb.position = transform.position;
                rb.rotation = transform.rotation;
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;     // Unity 6. Sur Unity 2022 : rb.velocity
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }
    }
}