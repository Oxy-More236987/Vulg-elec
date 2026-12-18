// PB06 - Lisere lumineux sur un objet saisissable
// Ajoute au demarrage une passe "Olivini/Lisere fresnel" par-dessus les materiaux de l'objet
// (sans toucher aux materiaux eux-memes), puis fait varier son intensite :
//   au repos : lisere discret (on voit ce qu'on peut prendre) ;
//   survole par une main : lisere vif ;
//   tenu : lisere eteint (il ne gene pas la manipulation).
// Pose automatiquement sur tous les XRGrabInteractable par le menu Olivini > PB06.
// Cout : un draw call additif de plus par objet saisissable, et rien quand l'intensite ne change pas.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Olivini
{
    [DisallowMultipleComponent]
    public class LisereSaisissable : MonoBehaviour
    {
        [SerializeField] Material materiauLisere;
        [SerializeField, Range(0f, 3f)] float intensiteRepos = 0.35f;
        [SerializeField, Range(0f, 3f)] float intensiteSurvol = 1.4f;
        [SerializeField, Range(0f, 3f)] float intensiteTenu = 0f;
        [SerializeField, Tooltip("Unites d'intensite par seconde")] float vitesse = 8f;

        static readonly int IdIntensite = Shader.PropertyToID("_Intensite");

        XRBaseInteractable interactable;
        Material instance;
        float courant = -1f;
        public float Guidage { get; set; }
        public bool Bloque { get; set; }
        [SerializeField] Color couleurBloquee = new Color(.9f,.36f,.18f);
        bool etaitBloque;

        public Material MateriauLisere { get => materiauLisere; set => materiauLisere = value; }

        void Awake()
        {
            interactable = GetComponentInParent<XRBaseInteractable>();
            if (materiauLisere == null) { enabled = false; return; }

            instance = new Material(materiauLisere) { name = materiauLisere.name + " (" + name + ")" };
            foreach (Renderer r in RendusDeLObjet())
            {
                Material[] mats = r.sharedMaterials;
                var liste = new List<Material>(mats) { instance };
                r.sharedMaterials = liste.ToArray();
            }
            Appliquer(intensiteRepos);
        }

        // Les rendus de cet objet, sans ceux d'un autre objet saisissable range dedans
        IEnumerable<Renderer> RendusDeLObjet()
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform.IsChildOf(transform) && r.name.StartsWith("Jauge_")) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (interactable != null && r.GetComponentInParent<XRBaseInteractable>() != interactable) continue;
                yield return r;
            }
        }

        void Update()
        {
            float cible = Mathf.Max(Guidage, intensiteRepos);
            if (etaitBloque != Bloque)
            {
                instance.SetColor("_Couleur", Bloque ? couleurBloquee : materiauLisere.GetColor("_Couleur"));
                etaitBloque = Bloque;
            }
            if (interactable != null)
            {
                if (interactable.isSelected) cible = intensiteTenu;
                else if (interactable.isHovered) cible = Bloque ? Mathf.Max(Guidage, intensiteSurvol * .35f) : intensiteSurvol;
            }
            if (Mathf.Approximately(courant, cible)) return;
            Appliquer(Mathf.MoveTowards(courant, cible, vitesse * Time.deltaTime));
        }

        void Appliquer(float valeur)
        {
            courant = valeur;
            if (instance != null) instance.SetFloat(IdIntensite, valeur);
        }

        void OnDestroy()
        {
            if (instance != null) Destroy(instance);
        }
    }
}
