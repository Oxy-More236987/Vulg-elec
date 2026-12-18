using UnityEngine;

/// <summary>
/// Fait pivoter le départ du câble vers l'extrémité tirée, comme un passe-câble orientable.
/// La corde doit partir d'un point enfant du pivot, placé un peu devant lui (Rope.startPoint) :
/// en tournant, ce point se place du côté de la traction, et la courbe ne repasse plus
/// à travers la prise.
/// L'angle est limité autour de la direction de repos, pour ne jamais viser tout droit
/// vers le haut ou vers le bas (où la courbe et le maillage dégénèrent).
/// </summary>
public class RopeStartPivot : MonoBehaviour
{
    [Tooltip("Objet qui tourne (le départ du câble). Son axe Z (bleu) est la direction de sortie.")]
    [SerializeField] private Transform pivot;

    [Tooltip("Extrémité tirée du câble")]
    [SerializeField] private Transform target;

    [Tooltip("Angle maximum (°) par rapport à la direction de repos")]
    [Range(0f, 85f)]
    [SerializeField] private float maxAngle = 70f;

    [Tooltip("Vitesse de rotation (plus grand = plus réactif)")]
    [Min(0.1f)]
    [SerializeField] private float turnSpeed = 12f;

    private Quaternion restLocalRotation;

    private void Awake()
    {
        if (pivot == null)
            pivot = transform;

        restLocalRotation = pivot.localRotation;
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        Vector3 toTarget = target.position - pivot.position;

        if (toTarget.sqrMagnitude < 0.0001f)
            return;

        Quaternion restRotation = pivot.parent != null
            ? pivot.parent.rotation * restLocalRotation
            : restLocalRotation;

        Vector3 restForward = restRotation * Vector3.forward;
        Vector3 restUp = restRotation * Vector3.up;

        // Direction voulue, bornée à maxAngle autour de la direction de repos.
        Vector3 direction = Vector3.RotateTowards(
            restForward,
            toTarget.normalized,
            maxAngle * Mathf.Deg2Rad,
            0f
        );

        Quaternion desired = Quaternion.LookRotation(direction, restUp);

        float t = 1f - Mathf.Exp(-turnSpeed * Time.deltaTime);
        pivot.rotation = Quaternion.Slerp(pivot.rotation, desired, t);
    }
}
