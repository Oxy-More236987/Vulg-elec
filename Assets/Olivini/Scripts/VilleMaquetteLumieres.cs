// PB05.1 - Lumieres du village de la maquette
// Allume ou eteint les fenetres et les lampadaires de chaque quartier en echangeant le materiau
// partage (sharedMaterial) des renderers : aucune lumiere temps reel, donc tres leger pour le Quest 2.
// Le prefab P_Ville_Maquette est rempli automatiquement par le menu
//   Olivini > PB05.1 - Creer le prefab du village
// Utilisation depuis un autre script : AllumerQuartier(0, false) coupe le quartier 1, AllumerTout(true) rallume tout.
using System;
using UnityEngine;

namespace Olivini
{
    public class VilleMaquetteLumieres : MonoBehaviour
    {
        [Serializable]
        public class Quartier
        {
            public string nom;
            public Renderer[] fenetres;
            public Renderer[] lampes;
        }

        [Header("Materiaux")]
        [SerializeField] Material fenetreEteinte;
        [SerializeField] Material fenetreAllumee;
        [SerializeField] Material lampeEteinte;
        [SerializeField] Material lampeAllumee;

        [Header("Quartiers (index 0 = Quartier_1)")]
        [SerializeField] Quartier[] quartiers = new Quartier[0];

        [SerializeField] bool allumeAuDemarrage = true;

        bool[] etats = new bool[0];

        public int NombreQuartiers => quartiers != null ? quartiers.Length : 0;

        void Awake()
        {
            AllumerTout(allumeAuDemarrage);
        }

        public void AllumerTout(bool allume)
        {
            for (int i = 0; i < NombreQuartiers; i++) AllumerQuartier(i, allume);
        }

        public void AllumerQuartier(int index, bool allume)
        {
            if (index < 0 || index >= NombreQuartiers)
            {
                Debug.LogWarning("[VilleMaquetteLumieres] Quartier " + index + " inexistant (il y en a " + NombreQuartiers + ").", this);
                return;
            }
            VerifierEtats();
            Quartier q = quartiers[index];
            Appliquer(q.fenetres, allume ? fenetreAllumee : fenetreEteinte);
            Appliquer(q.lampes, allume ? lampeAllumee : lampeEteinte);
            etats[index] = allume;
        }

        public bool EstAllume(int index)
        {
            VerifierEtats();
            return index >= 0 && index < etats.Length && etats[index];
        }

        void VerifierEtats()
        {
            if (etats.Length != NombreQuartiers) Array.Resize(ref etats, NombreQuartiers);
        }

        static void Appliquer(Renderer[] renderers, Material mat)
        {
            if (renderers == null || mat == null) return;
            foreach (Renderer r in renderers)
                if (r != null) r.sharedMaterial = mat;
        }

        [ContextMenu("Test : tout allumer")]
        void TestToutAllumer() => AllumerTout(true);

        [ContextMenu("Test : tout eteindre")]
        void TestToutEteindre() => AllumerTout(false);

        [ContextMenu("Test : couper le quartier 1")]
        void TestCouperQuartier1() => AllumerQuartier(0, false);
    }
}
