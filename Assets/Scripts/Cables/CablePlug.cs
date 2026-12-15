using UnityEngine;

/// <summary>
/// Posé sur l'extrémité attrapable d'un câble. Permet à une CableSocket de retrouver
/// le câble (et donc son type), même quand la main a détaché l'extrémité de son parent.
/// </summary>
public class CablePlug : MonoBehaviour
{
    [SerializeField] private Cable cable;

    public Cable Cable => cable;
}
