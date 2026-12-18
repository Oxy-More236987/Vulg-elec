using UnityEngine;

/// <summary>
/// Élément qu'on peut allumer ou éteindre : maison (fenêtres) ou lampadaire (ampoule).
/// Allume ses lumières et remplace un matériau (fenêtre, ampoule) par sa version lumineuse.
/// Éteint au démarrage, sauf si « Allume Au Demarrage » est coché.
/// </summary>
public class Eclairage : MonoBehaviour
{
    [Tooltip("Lumières activées quand l'élément est allumé")]
    [SerializeField] private Light[] lumieres;

    [Tooltip("Rendus dont un matériau change (fenêtres, ampoule)")]
    [SerializeField] private Renderer[] rendus;

    [Tooltip("Index du matériau à remplacer dans chaque rendu")]
    [SerializeField] private int indexMateriau = 1;

    [SerializeField] private Material materiauAllume;

    [Tooltip("Vide = matériau d'origine du rendu")]
    [SerializeField] private Material materiauEteint;

    [SerializeField] private bool allumeAuDemarrage;

    public bool EstAllume { get; private set; }

    private Material[] originaux;

    private void Awake()
    {
        originaux = new Material[rendus != null ? rendus.Length : 0];

        for (int i = 0; i < originaux.Length; i++)
        {
            if (rendus[i] != null && indexMateriau < rendus[i].sharedMaterials.Length)
                originaux[i] = rendus[i].sharedMaterials[indexMateriau];
        }

        Appliquer(allumeAuDemarrage);
    }

    public void Allumer()
    {
        DefinirAllume(true);
    }

    public void Eteindre()
    {
        DefinirAllume(false);
    }

    public void DefinirAllume(bool allume)
    {
        if (allume == EstAllume)
            return;

        Appliquer(allume);
    }

    private void Appliquer(bool allume)
    {
        EstAllume = allume;

        if (lumieres != null)
        {
            foreach (Light lumiere in lumieres)
            {
                if (lumiere != null)
                    lumiere.enabled = allume;
            }
        }

        if (rendus == null)
            return;

        for (int i = 0; i < rendus.Length; i++)
        {
            Renderer rendu = rendus[i];

            if (rendu == null || indexMateriau >= rendu.sharedMaterials.Length)
                continue;

            Material eteint = materiauEteint != null ? materiauEteint : originaux[i];
            Material voulu = allume ? materiauAllume : eteint;

            if (voulu == null)
                continue;

            Material[] materiaux = rendu.sharedMaterials;
            materiaux[indexMateriau] = voulu;
            rendu.sharedMaterials = materiaux;
        }
    }
}
