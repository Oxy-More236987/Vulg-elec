// PB05.5 - Embout du chargeur (fiche secteur ou fiche USB-C)
// Reprend le systeme de cable de la scene "Test Wire With Decor" (GogoGaga Rope + scripts Rope* de l'equipe) :
//   - RopeConstrainedGrabInteractable : l'embout se prend au grip, la longueur du cable est limitee (RopeDistanceLimiter)
//   - RopeEndSnap : une fois pris par son XRSocketInteractor, l'embout est verrouille (plus attrapable)
// Ce script ajoute ce qui manque pour un chargeur :
//   - il relaie le Select Entered du grab vers RopeEndSnap (au lieu d'un evenement branche a la main sur chaque socket) ;
//   - une fois branche, l'embout est rattache au socket : il suit le telephone si on le deplace ;
//     ses colliders passent en trigger pour ne pas pousser le telephone ou la prise ;
//   - s'il tombe (lache trop bas sous son point de depart), il revient a sa place ;
//   - s'il est fige (pose sans support, Rigidbody cinematique), il revient a sa place des qu'on le lache sans le brancher
//     (comportement d'origine de RopeEndSnap).
using GogoGaga.OptimizedRopesAndCables;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Olivini
{
    [RequireComponent(typeof(XRGrabInteractable))]
    [RequireComponent(typeof(RopeEndSnap))]
    public class ChargeurEmbout : MonoBehaviour
    {
        [Tooltip("Hauteur de chute (m) sous le point de depart au-dela de laquelle l'embout revient a sa place")]
        [SerializeField] float chuteMax = 0.5f;

        [Tooltip("Appele quand l'embout est branche (prise murale ou telephone)")]
        public UnityEvent onBranche;

        public bool EstBranche => snap != null && snap.IsSnapped;

        XRGrabInteractable grab;
        RopeEndSnap snap;
        float yDepart;
        bool rattache;
        bool fige;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            snap = GetComponent<RopeEndSnap>();
            yDepart = transform.position.y;
            Rigidbody rb = GetComponent<Rigidbody>();
            fige = rb != null && rb.isKinematic;
        }

        void OnEnable()
        {
            grab.selectEntered.AddListener(QuandPris);
            grab.selectExited.AddListener(QuandLache);
        }
        void OnDisable()
        {
            grab.selectEntered.RemoveListener(QuandPris);
            grab.selectExited.RemoveListener(QuandLache);
        }

        void QuandLache(SelectExitEventArgs args)
        {
            if (fige && !rattache && !(args.interactorObject is XRSocketInteractor))
                snap.OnSelectExited(args); // retour a sa place si aucun socket ne le prend
        }

        void QuandPris(SelectEnterEventArgs args)
        {
            snap.OnSelectEntered(args);
            if (args.interactorObject is XRSocketInteractor socket && !rattache)
                StartCoroutine(Rattacher(socket.attachTransform != null ? socket.attachTransform : socket.transform));
        }

        IEnumerator Rattacher(Transform cible)
        {
            // RopeEndSnap verrouille l'embout a la frame suivante (grab desactive, Rigidbody cinematique)
            yield return null;
            yield return null;
            rattache = true;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.isTrigger = true;
            // Le grab est verrouille avant d'avoir fini de rejoindre le socket : on emboite exactement
            // (point d'attache de l'embout = point d'attache du socket, position et orientation)
            Transform attache = grab.attachTransform != null ? grab.attachTransform : transform;
            Quaternion rotLocale = Quaternion.Inverse(transform.rotation) * attache.rotation;
            transform.rotation = cible.rotation * Quaternion.Inverse(rotLocale);
            transform.position += cible.position - attache.position;
            transform.SetParent(cible, true);
            onBranche?.Invoke();
        }

        void Update()
        {
            if (rattache || snap.IsSnapped || grab.isSelected) return;
            if (transform.position.y < yDepart - chuteMax) snap.ResetEnd();
        }
    }
}
