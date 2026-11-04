using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using VulgElec.Grid;

namespace VulgElec.Interaction
{
    /// <summary>
    /// Handles snapping a grabbed energy source onto a valid placement anchor when the user
    /// releases it near a designated spot in the miniature city.
    /// </summary>
    [RequireComponent(typeof(EnergySource))]
    [RequireComponent(typeof(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable))]
    [DisallowMultipleComponent]
    public class EnergySourcePlacementController : MonoBehaviour
    {
        [Header("Anchor setup")]
        [Tooltip("Root transform containing all valid placement anchors for the miniature city.")]
        [SerializeField] private Transform anchorsRoot;

        [Header("Placement tuning")]
        [Tooltip("Maximum distance from an anchor to accept a snap.")]
        [SerializeField] private float snapRadius = 0.22f;

        [Tooltip("If true, the source returns to its previous grab pose if the drop is invalid.")]
        [SerializeField] private bool revertOnInvalidDrop = true;

        private readonly List<PlacementAnchor> anchors = new List<PlacementAnchor>(16);

        private EnergySource energySource;
        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grabInteractable;

        private PlacementAnchor currentAnchor;
        private Vector3 grabbedPosition;
        private Quaternion grabbedRotation;

        private void Awake()
        {
            energySource = GetComponent<EnergySource>();
            grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();

            CacheAnchors();
        }

        private void OnEnable()
        {
            if (grabInteractable != null)
            {
                grabInteractable.selectEntered.AddListener(HandleSelectEntered);
                grabInteractable.selectExited.AddListener(HandleSelectExited);
            }
        }

        private void OnDisable()
        {
            if (grabInteractable != null)
            {
                grabInteractable.selectEntered.RemoveListener(HandleSelectEntered);
                grabInteractable.selectExited.RemoveListener(HandleSelectExited);
            }
        }

        /// <summary>
        /// Collects valid anchor references once at startup. This avoids searching the whole scene
        /// every frame and keeps the runtime cost low for Quest 2.
        /// </summary>
        private void CacheAnchors()
        {
            anchors.Clear();

            if (anchorsRoot == null)
            {
                return;
            }

            PlacementAnchor[] foundAnchors = anchorsRoot.GetComponentsInChildren<PlacementAnchor>(true);

            for (int i = 0; i < foundAnchors.Length; i++)
            {
                PlacementAnchor anchor = foundAnchors[i];

                if (anchor != null && anchor.AllowPlacement)
                {
                    anchors.Add(anchor);
                }
            }
        }

        /// <summary>
        /// Stores the initial transform when the player picks up the source. This is used as a safe
        /// fallback when the drop is not valid.
        /// </summary>
        private void HandleSelectEntered(SelectEnterEventArgs args)
        {
            if (currentAnchor != null)
            {
                currentAnchor.Release();
                currentAnchor = null;
            }

            grabbedPosition = transform.position;
            grabbedRotation = transform.rotation;
        }

        /// <summary>
        /// Validates snap when the user releases the object. This is the exact place to run the
        /// placement logic, not during Update.
        /// </summary>
        private void HandleSelectExited(SelectExitEventArgs args)
        {
            if (energySource == null || !energySource.CanSnapToAnchor)
            {
                return;
            }

            TrySnapToAnchor();
        }

        /// <summary>
        /// Finds the nearest free anchor within the allowed radius and snaps the source onto it.
        /// If no valid anchor exists, the object can either remain in its free-floating state or
        /// revert to the grabbed position depending on the design choice.
        /// </summary>
        private void TrySnapToAnchor()
        {
            if (anchors.Count == 0)
            {
                RevertToGrabPosition();
                return;
            }

            PlacementAnchor bestAnchor = null;
            float bestDistanceSquared = snapRadius * snapRadius;
            Vector3 currentPosition = transform.position;

            for (int i = 0; i < anchors.Count; i++)
            {
                PlacementAnchor anchor = anchors[i];

                if (anchor == null || anchor.IsOccupied || !anchor.AllowPlacement)
                {
                    continue;
                }

                Vector3 offset = anchor.SnapPosition - currentPosition;
                float distanceSquared = offset.sqrMagnitude;

                if (distanceSquared <= bestDistanceSquared)
                {
                    bestDistanceSquared = distanceSquared;
                    bestAnchor = anchor;
                }
            }

            if (bestAnchor == null)
            {
                RevertToGrabPosition();
                return;
            }

            if (!bestAnchor.TryOccupy())
            {
                RevertToGrabPosition();
                return;
            }

            if (currentAnchor != null && currentAnchor != bestAnchor)
            {
                currentAnchor.Release();
            }

            currentAnchor = bestAnchor;

            transform.SetPositionAndRotation(bestAnchor.SnapPosition, bestAnchor.SnapRotation);

            Rigidbody rigidbody = GetComponent<Rigidbody>();
            if (rigidbody != null)
            {
                rigidbody.linearVelocity = Vector3.zero;
                rigidbody.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>
        /// Returns the source to the transform it had when it was grabbed. This is a clear fallback
        /// for invalid placement decisions and keeps the player feedback readable.
        /// </summary>
        private void RevertToGrabPosition()
        {
            if (!revertOnInvalidDrop)
            {
                return;
            }

            transform.SetPositionAndRotation(grabbedPosition, grabbedRotation);
        }
    }
}

