
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class RopeConstrainedGrabInteractable : XRGrabInteractable
{
    [SerializeField]
    private RopeDistanceLimiter distanceLimiter;

    public override void ProcessInteractable(
        XRInteractionUpdateOrder.UpdatePhase updatePhase)
    {
        // En phase physique, contraint la cible avant
        // que XRGrabInteractable applique le déplacement.
        if (updatePhase == XRInteractionUpdateOrder.UpdatePhase.Fixed)
        {
            ConstrainTarget();
        }

        base.ProcessInteractable(updatePhase);

        // En phase dynamique, contraint la nouvelle cible
        // calculée par le système de grab.
        if (updatePhase == XRInteractionUpdateOrder.UpdatePhase.Dynamic)
        {
            ConstrainTarget();
        }
    }

    private void ConstrainTarget()
    {
        if (distanceLimiter == null || !isSelected)
            return;

        Pose targetPose = GetTargetPose();

        Vector3 constrainedPosition =
            distanceLimiter.ConstrainTargetPosition(
                this,
                targetPose.position
            );

        targetPose.position = constrainedPosition;
        SetTargetPose(targetPose);
    }

    public void SetDistanceLimiter(RopeDistanceLimiter limiter)
    {
        distanceLimiter = limiter;
    }
}
