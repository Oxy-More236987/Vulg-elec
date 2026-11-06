using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Prise murale (reprise du projet Liminal).
/// Version autonome : ne depend plus de ConfigLoader ni de FlashlightController.
/// Branchez la recharge de la lampe via l'evenement onRecharge (Inspector),
/// et appelez Interact() depuis votre systeme d'interaction (ex. XR Simple Interactable > Select Entered).
/// </summary>
public class WallSocket : MonoBehaviour
{
    [Header("Recharge Settings")]
    public float rechargeAmount = 50f;
    public AudioSource rechargeSound;
    public bool isUsed = false; // Une prise peut etre a usage unique

    [Header("Events")]
    [Tooltip("Appele avec rechargeAmount quand on utilise la prise (ex. lampe.Recharge(float)).")]
    public UnityEvent<float> onRecharge;

    public void Interact()
    {
        if (isUsed)
        {
            Debug.Log("<color=orange>Cette prise est d\u00e9j\u00e0 vide.</color>");
            return;
        }

        onRecharge?.Invoke(rechargeAmount);

        if (rechargeSound != null) rechargeSound.Play();

        // Optionnel : marquer la prise comme utilisee (selon le gameplay)
        // isUsed = true;
    }
}
