using UnityEngine;

namespace VulgElec.Interaction
{
    /// <summary>
    /// Marker component for the only object type allowed to snap onto placement anchors.
    /// This keeps the placement logic explicit and prevents accidental placement of any
    /// random interactable object in the miniature city.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class EnergySource : MonoBehaviour
    {
        [Header("Energy source settings")]
        [Tooltip("The logical family of the energy source.")]
        [SerializeField] private string sourceType = "Power";

        [Tooltip("If false, this object cannot be placed on any anchor.")]
        [SerializeField] private bool canSnapToAnchor = true;

        public string SourceType => sourceType;
        public bool CanSnapToAnchor => canSnapToAnchor;
    }
}

