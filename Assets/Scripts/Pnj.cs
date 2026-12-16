using System.Collections;
using TMPro;
using UnityEngine;
using VulgElec.Phase1;

/// <summary>
/// PNJ « métier » d'un poste du parcours.
/// Caché au départ : le poste le fait apparaître, puis parler (sous-titre + voix 3D).
/// Son texte est dans Parcours_Repliques, sous l'identifiant « metier_N ».
/// </summary>
public class Pnj : MonoBehaviour
{
    [Tooltip("Numéro du métier dans le document de dialogues (1 à 15)")]
    [SerializeField] private int numeroMetier;

    [Tooltip("Nom du métier affiché sur l'étiquette et dans le sous-titre")]
    [SerializeField] private string metier = "Métier";

    [SerializeField] private TMP_Text etiquette;

    [Tooltip("Joue la voix (source 3D du PNJ) et affiche le sous-titre")]
    [SerializeField] private AlexSpeaker parole;

    [Min(0.05f)]
    [SerializeField] private float dureeApparition = 0.35f;

    public int NumeroMetier => numeroMetier;
    public string Metier => metier;

    private void Awake()
    {
        MettreAJourEtiquette();
    }

    private void OnValidate()
    {
        MettreAJourEtiquette();
    }

    public IEnumerator Apparaitre()
    {
        Vector3 echelle = transform.localScale;
        transform.localScale = Vector3.zero;
        gameObject.SetActive(true);

        for (float t = 0f; t < 1f; t += Time.deltaTime / dureeApparition)
        {
            transform.localScale = echelle * Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }

        transform.localScale = echelle;
    }

    public IEnumerator Parler(Replique replique)
    {
        if (replique == null || parole == null)
            yield break;

        // Le sous-titre rappelle qui parle ; la voix reste celle de la réplique.
        var affichee = new Replique("<b>" + metier + "</b> : " + replique.texte, replique.duree) { voix = replique.voix };
        yield return parole.Dire(affichee);
    }

    private void MettreAJourEtiquette()
    {
        if (etiquette != null)
            etiquette.text = metier;
    }
}
