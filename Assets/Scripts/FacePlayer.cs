using UnityEngine;

/// <summary>
/// Tourne l'objet (ex. un panneau d'UI en World Space) vers le joueur,
/// uniquement autour de l'axe vertical : le panneau reste droit.
/// </summary>
public class FacePlayer : MonoBehaviour
{
    [Tooltip("Caméra du joueur. Vide = Camera.main.")]
    [SerializeField] private Transform playerCamera;

    [Tooltip("Vitesse de rotation (plus grand = plus réactif)")]
    [Min(0.1f)]
    [SerializeField] private float turnSpeed = 6f;

    private void LateUpdate()
    {
        if (playerCamera == null)
        {
            Camera main = Camera.main;

            if (main == null)
                return;

            playerCamera = main.transform;
        }

        // Un Canvas en World Space se lit quand son axe Z s'éloigne du joueur.
        Vector3 away = transform.position - playerCamera.position;
        away.y = 0f;

        if (away.sqrMagnitude < 0.0001f)
            return;

        Quaternion desired = Quaternion.LookRotation(away, Vector3.up);
        float t = 1f - Mathf.Exp(-turnSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, desired, t);
    }
}
