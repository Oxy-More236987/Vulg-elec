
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

    Debug.Log($"Start: {startSnap.IsSnapped} | End: {endSnap.IsSnapped}");

    if (bothSnapped != previousState)
    {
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
