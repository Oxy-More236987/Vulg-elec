using GogoGaga.OptimizedRopesAndCables;
using TMPro;
using UnityEngine;

/// <summary>
/// Effets visuels sur le câble branché, pendant l'explication d'un mauvais choix :
///  - Surchauffer : le câble devient progressivement rouge (section trop petite, il chauffe) ;
///  - TropCher : des « $ » avec une flèche rouge descendent lentement autour du câble
///    (section trop grosse, elle coûte plus cher que nécessaire).
/// A mettre sur la corde (objet qui porte Rope + MeshRenderer).
/// </summary>
public class EffetsCable : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private Rope corde;
    [SerializeField] private MeshRenderer rendu;

    [Header("Surchauffe")]
    [SerializeField] private Color couleurChaude = new Color(1f, 0.12f, 0.02f);
    [Tooltip("Temps pour passer de la couleur normale au rouge (s)")]
    [Min(0.1f)]
    [SerializeField] private float dureeChauffe = 3f;
    [Min(0.1f)]
    [SerializeField] private float dureeRefroidissement = 0.6f;

    [Header("Trop cher")]
    [SerializeField] private string texteDollar = "<color=#2FBF4A>$</color><color=#E52222>↓</color>";
    [Tooltip("Nombre de symboles visibles en même temps")]
    [Range(4, 40)]
    [SerializeField] private int nombreSymboles = 18;
    [SerializeField] private float tailleSymbole = 2.2f;
    [Tooltip("Vitesse de descente (m/s)")]
    [SerializeField] private float vitesseDescente = 0.22f;
    [Tooltip("Durée de vie d'un symbole (s)")]
    [SerializeField] private float dureeSymbole = 2.5f;
    [Tooltip("Distance des symboles autour du câble (m)")]
    [SerializeField] private Vector2 ecartAutour = new Vector2(0.12f, 0.35f);

    private MaterialPropertyBlock bloc;
    private Color couleurNormale = Color.black;
    private float chaleur;
    private bool chauffe;
    private bool cher;

    private TextMeshPro[] symboles;
    private float[] ages;
    private float prochainSymbole;
    private Transform tete;

    private void Awake()
    {
        if (corde == null)
            corde = GetComponent<Rope>();
        if (rendu == null)
            rendu = GetComponent<MeshRenderer>();

        bloc = new MaterialPropertyBlock();
        if (rendu != null && rendu.sharedMaterial != null && rendu.sharedMaterial.HasProperty(BaseColorId))
            couleurNormale = rendu.sharedMaterial.GetColor(BaseColorId);
    }

    /// <summary>Le câble chauffe : il rougit progressivement.</summary>
    public void Surchauffer()
    {
        chauffe = true;
        cher = false;
    }

    /// <summary>Le câble est surdimensionné : des « $ » qui baissent tombent autour de lui.</summary>
    public void TropCher()
    {
        cher = true;
        chauffe = false;
        CreerSymboles();
    }

    /// <summary>Fin de l'explication : le câble refroidit, les symboles finissent de tomber.</summary>
    public void Arreter()
    {
        chauffe = false;
        cher = false;
    }

    private void Update()
    {
        MettreAJourChaleur();
        MettreAJourSymboles();
    }

    private void MettreAJourChaleur()
    {
        float cible = chauffe ? 1f : 0f;
        if (Mathf.Approximately(chaleur, cible))
            return;

        float vitesse = chauffe ? 1f / dureeChauffe : 1f / dureeRefroidissement;
        chaleur = Mathf.MoveTowards(chaleur, cible, vitesse * Time.deltaTime);

        if (rendu == null)
            return;

        if (chaleur <= 0f)
        {
            rendu.SetPropertyBlock(null);
            return;
        }

        rendu.GetPropertyBlock(bloc);
        bloc.SetColor(BaseColorId, Color.Lerp(couleurNormale, couleurChaude, chaleur));
        rendu.SetPropertyBlock(bloc);
    }

    private void CreerSymboles()
    {
        if (symboles != null)
            return;

        symboles = new TextMeshPro[nombreSymboles];
        ages = new float[nombreSymboles];

        for (int i = 0; i < nombreSymboles; i++)
        {
            var go = new GameObject("Dollar");
            go.transform.SetParent(transform, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = texteDollar;
            tmp.fontSize = tailleSymbole;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(0.4f, 0.3f);
            go.SetActive(false);
            symboles[i] = tmp;
        }
    }

    private void MettreAJourSymboles()
    {
        if (symboles == null)
            return;

        if (tete == null && Camera.main != null)
            tete = Camera.main.transform;

        // Nouveaux symboles, régulièrement répartis dans le temps.
        if (cher && corde != null && Time.time >= prochainSymbole)
        {
            prochainSymbole = Time.time + dureeSymbole / nombreSymboles;
            for (int i = 0; i < symboles.Length; i++)
            {
                if (symboles[i].gameObject.activeSelf)
                    continue;

                Vector3 surCorde = corde.GetPointAt(Random.Range(0.15f, 0.95f));
                Vector2 autour = Random.insideUnitCircle.normalized * Random.Range(ecartAutour.x, ecartAutour.y);
                symboles[i].transform.position = surCorde + new Vector3(autour.x, Random.Range(0.1f, 0.3f), autour.y);
                symboles[i].alpha = 0f;
                ages[i] = 0f;
                symboles[i].gameObject.SetActive(true);
                break;
            }
        }

        for (int i = 0; i < symboles.Length; i++)
        {
            TextMeshPro s = symboles[i];
            if (!s.gameObject.activeSelf)
                continue;

            ages[i] += Time.deltaTime;
            float t = ages[i] / dureeSymbole;
            if (t >= 1f)
            {
                s.gameObject.SetActive(false);
                continue;
            }

            s.transform.position += Vector3.down * (vitesseDescente * Time.deltaTime);
            s.alpha = Mathf.Min(1f, t * 5f) * Mathf.Min(1f, (1f - t) * 3f); // apparaît puis s'efface

            if (tete != null)
            {
                Vector3 loin = s.transform.position - tete.position;
                loin.y = 0f;
                if (loin.sqrMagnitude > 0.0001f)
                    s.transform.rotation = Quaternion.LookRotation(loin, Vector3.up);
            }
        }
    }
}
