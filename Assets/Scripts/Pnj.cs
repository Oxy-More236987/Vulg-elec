using System.Collections;
using TMPro;
using UnityEngine;
using VulgElec.Phase1;

/// <summary>
/// PNJ « métier » d'un poste du parcours, avec son ancre de téléportation juste devant lui.
/// Caché au départ (lui et son ancre) : le poste le fait apparaître ; il parle quand le joueur
/// arrive sur son ancre (sous-titre + voix 3D), puis s'en va.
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

    [Tooltip("Ancre de téléportation placée devant le PNJ")]
    [SerializeField] private Transform ancre;

    [Tooltip("Distance (au sol) entre le joueur et l'ancre pour que le PNJ parle")]
    [Min(0.1f)]
    [SerializeField] private float rayonEcoute = 0.75f;

    [Min(0.05f)]
    [SerializeField] private float dureeApparition = 0.35f;

    public int NumeroMetier => numeroMetier;
    public string Metier => metier;
    public Transform Ancre => ancre;

    public void Cacher()
    {
        gameObject.SetActive(false);

        if (ancre != null)
            ancre.gameObject.SetActive(false);
    }

    /// <summary>Le joueur se tient sur l'ancre du PNJ (après s'y être téléporté ou en marchant).</summary>
    public bool JoueurDevant(Vector3 positionJoueur)
    {
        if (ancre == null || !gameObject.activeInHierarchy)
            return false;

        Vector2 a = new Vector2(ancre.position.x, ancre.position.z);
        Vector2 j = new Vector2(positionJoueur.x, positionJoueur.z);
        return Vector2.Distance(a, j) <= rayonEcoute;
    }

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

        if (ancre != null)
            ancre.gameObject.SetActive(true);

        for (float t = 0f; t < 1f; t += Time.deltaTime / dureeApparition)
        {
            transform.localScale = echelle * Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }

        transform.localScale = echelle;
    }

    /// <summary>Le PNJ s'en va une fois qu'il a parlé : il rétrécit puis disparaît avec son ancre.</summary>
    public IEnumerator Partir()
    {
        if (ancre != null)
            ancre.gameObject.SetActive(false);

        Vector3 echelle = transform.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / dureeApparition)
        {
            transform.localScale = echelle * Mathf.SmoothStep(1f, 0f, t);
            yield return null;
        }

        gameObject.SetActive(false);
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
