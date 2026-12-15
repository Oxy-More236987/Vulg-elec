using UnityEngine;

/// <summary>
/// Décrit un type de câble (très haute tension, moyenne tension, basse tension).
/// Un asset par type : la donnée est partagée par le sélecteur, le câble et les prises.
/// </summary>
[CreateAssetMenu(menuName = "Vulg-elec/Type de câble", fileName = "CableType")]
public class CableType : ScriptableObject
{
    [Tooltip("Nom affiché à l'élève")]
    public string displayName = "Basse tension";

    [Tooltip("Tension affichée à l'élève")]
    public string voltageLabel = "230 V / 400 V";

    [Tooltip("Rayon du câble en mètres (exagéré pour rester lisible dans le casque)")]
    [Min(0.002f)]
    public float radius = 0.012f;

    [Tooltip("Couleur du câble et de son bouton dans le sélecteur (convention du jeu)")]
    public Color color = Color.black;
}
