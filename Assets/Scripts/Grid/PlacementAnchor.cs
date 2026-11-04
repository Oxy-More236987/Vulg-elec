using UnityEngine;

namespace VulgElec.Grid
{
    /// <summary>
    /// A fixed snap point for a valid energy source.
    /// must be restricted to a curated set of positions in the miniature city.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlacementAnchor : MonoBehaviour
    {
        [Header("Anchor configuration")]
        [Tooltip("If false, this anchor is ignored by the placement system.")]
        [SerializeField] private bool allowPlacement = true;

        [Tooltip("Rotation applied when a valid source snaps onto this anchor.")]
        [SerializeField] private Vector3 snapRotationEuler = Vector3.zero;

        [Tooltip("Editor gizmo radius used to visualize the anchor in the scene.")]
        [SerializeField] private float gizmoRadius = 0.08f;

        private bool occupied;
        private Transform cachedTransform;

        public bool AllowPlacement => allowPlacement;
        public bool IsOccupied => occupied;
        public Vector3 SnapPosition => cachedTransform != null ? cachedTransform.position : transform.position;
        public Quaternion SnapRotation => Quaternion.Euler(snapRotationEuler);

        private void Awake()
        {
            cachedTransform = transform;
        }

        /// <summary>
        /// Reserves this anchor for a single source.
        /// </summary>
        public bool TryOccupy()
        {
            if (!allowPlacement || occupied)
            {
                return false;
            }

            occupied = true;
            return true;
        }

        /// <summary>
        /// Releases this anchor so another source may use it.
        /// </summary>
        public void Release()
        {
            occupied = false;
        }

        private void OnDrawGizmosSelected()
        {
            if (!allowPlacement)
            {
                return;
            }

            Gizmos.color = occupied ? Color.red : Color.green;
            Gizmos.DrawWireSphere(SnapPosition, gizmoRadius);
        }
    }
}

