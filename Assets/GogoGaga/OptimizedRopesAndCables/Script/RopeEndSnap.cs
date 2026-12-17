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
        private InteractionLayerMask originLayers;
        private bool originKinematic;
        private bool porteurBranche;   // le socketPorteur a pris une piece (elle peut ensuite se verrouiller et liberer le socket)

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            rb = GetComponent<Rigidbody>();
            originLayers = grab.interactionLayers;
            if (rb) originKinematic = rb.isKinematic;

            originParent = transform.parent;
            originLocalPosition = transform.localPosition;
            originLocalRotation = transform.localRotation;

            if (socketPorteur) socketPorteur.selectEntered.AddListener(QuandPorteurBranche);
        }

        private void OnDestroy()
        {
            if (socketPorteur) socketPorteur.selectEntered.RemoveListener(QuandPorteurBranche);
        }

        private void QuandPorteurBranche(SelectEnterEventArgs args) => porteurBranche = true;

        public void OnSelectEntered(SelectEnterEventArgs args)
        {
            StopAllCoroutines();

            if (args.interactorObject is XRSocketInteractor && !snapped)
            {
                snapped = true;
                grab.interactionLayers = 0;       // plus personne ne peut le prendre
                StartCoroutine(LockRoutine());
            }
        }

        public void OnSelectExited(SelectExitEventArgs args)
        {
            if (snapped) return;
            StartCoroutine(ReturnIfNotSnappedRoutine());
        }

        /// <summary>
        /// Réinitialise l'extrémité : retour au point d'origine, et elle redevient attrapable
        /// (même si elle avait été snappée). A appeler depuis un autre script ou un UnityEvent.
        /// </summary>
        public void ResetEnd()
        {
            StopAllCoroutines();

            // Si une main ou un socket la tient encore, on la libère
            if (grab.isSelected && grab.interactionManager)
            {
                grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            }

            snapped = false;
            porteurBranche = false;
            grab.interactionLayers = originLayers;
            grab.enabled = true;
            if (rb) rb.isKinematic = originKinematic;

            MoveToOrigin();
        }

        private IEnumerator LockRoutine()
        {
            yield return null;
            grab.enabled = false;                 // définitivement plus grabbable
            if (rb) rb.isKinematic = true;        // reste à la position donnée par le socket
        }

        private IEnumerator ReturnIfNotSnappedRoutine()
        {
            yield return new WaitForSeconds(snapGraceTime);   // le socket a-t-il pris l'objet ?

            if (grab.isSelected || snapped) yield break;

            if (socketPorteur != null && (socketPorteur.hasSelection || porteurBranche))
            {
                // Branché par sa propre prise : même verrouillage que s'il avait été pris par un socket.
                snapped = true;
                grab.interactionLayers = 0;
                StartCoroutine(LockRoutine());
                yield break;
            }

            MoveToOrigin();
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