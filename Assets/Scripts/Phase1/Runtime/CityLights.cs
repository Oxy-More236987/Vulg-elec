using System;
using System.Collections.Generic;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Recoit les ordres d'allumage de la ville (PH_Ville). Ne connait ni la simulation ni les interactions VR.
    /// Pour remplacer la maquette : garder ce composant sur la racine et reassigner les groupes dans l'Inspector.
    /// Chaque groupe liste les renderers des fenetres / lampadaires et, si besoin, des Light.
    /// Allume = materiau d'origine du renderer ; eteint = « materiauEteint ».
    /// </summary>
    public class CityLights : MonoBehaviour
    {
        [Serializable]
        public class LightGroup
        {
            public string nom = "Quartier";
            [Tooltip("Ce groupe s'eteint lors d'une coupure. Laisser au moins un groupe allume pour une extinction partielle.")]
            public bool sEteintEnCoupure = true;
            public List<Renderer> renderers = new List<Renderer>();
            public List<Light> lumieres = new List<Light>();

            [NonSerialized] public Material[] materiauxAllumes;
            [NonSerialized] public bool allume = true;
        }

        [SerializeField] List<LightGroup> groupes = new List<LightGroup>();
        [Tooltip("Materiau des fenetres et lampadaires eteints (sombre).")]
        [SerializeField] Material materiauEteint;

        public IReadOnlyList<LightGroup> Groupes => groupes;
        public int GroupesEteints
        {
            get
            {
                int n = 0;
                foreach (LightGroup g in groupes) if (!g.allume) n++;
                return n;
            }
        }

        void Awake()
        {
            foreach (LightGroup g in groupes)
            {
                g.materiauxAllumes = new Material[g.renderers.Count];
                for (int i = 0; i < g.renderers.Count; i++)
                    if (g.renderers[i] != null) g.materiauxAllumes[i] = g.renderers[i].sharedMaterial;
            }
        }

        public void ToutAllumer()
        {
            foreach (LightGroup g in groupes) Appliquer(g, true);
        }

        /// <summary>Coupure : eteint uniquement les groupes marques « s'eteint en coupure ».</summary>
        public void CouperPartiellement()
        {
            foreach (LightGroup g in groupes) Appliquer(g, !g.sEteintEnCoupure);
        }

        void Appliquer(LightGroup g, bool allume)
        {
            if (g.materiauxAllumes == null) Awake();
            g.allume = allume;
            for (int i = 0; i < g.renderers.Count; i++)
            {
                Renderer r = g.renderers[i];
                if (r == null) continue;
                Material m = allume ? g.materiauxAllumes[i] : materiauEteint;
                if (m != null) r.sharedMaterial = m;
            }
            foreach (Light l in g.lumieres) if (l != null) l.enabled = allume;
        }
    }
}
