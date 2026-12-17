
using UnityEngine;

namespace GogoGaga.OptimizedRopesAndCables
{
    public class RopeSlackController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Rope rope;
        [SerializeField] private RopeEndSnap startSnap;
        [SerializeField] private RopeEndSnap endSnap;

        private bool previousState;

private void Update()
{
    if (rope == null || startSnap == null || endSnap == null)
        return;

    bool bothSnapped = startSnap.IsSnapped && endSnap.IsSnapped;

    rope.BothEndsSnapped = bothSnapped;

    // (log seulement au changement : un Debug.Log a chaque image fait ramer la VR dans l'editeur)
    if (bothSnapped != previousState)
    {
        Debug.Log($"Start: {startSnap.IsSnapped} | End: {endSnap.IsSnapped}");
        previousState = bothSnapped;
        rope.RecalculateRope();
    }
}


        private void OnDisable()
        {
            if (rope != null)
            {
                rope.BothEndsSnapped = false;
                rope.RecalculateRope();
            }
        }
    }
}
