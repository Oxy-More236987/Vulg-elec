using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Recoit les ordres d'allumage de la ville. Ne connait ni la simulation ni les interactions VR.
    /// Deux sources possibles, cumulables :
    ///  - « villeMaquette » : le village P_Ville_Maquette (PB05.1) ; ses quartiers listes dans « quartiersCoupes »
    ///    s'eteignent lors d'une coupure, les autres restent allumes ;
    ///  - « groupes » : renderers / Light assignes a la main (allume = materiau d'origine, eteint = « materiauEteint »).
    /// La coupure se propage en onde, zone par zone, depuis « origineOnde » (avec un petit clignotement).
    /// </summary>
    public class CityLights : MonoBehaviour
    {
        [Serializable]
        public class LightGroup
        {
            public string nom = "Quartier";
            [Tooltip("Ce groupe s'eteint lors d'une coupure.")]
            public bool sEteintEnCoupure = true;
            public List<Renderer> renderers = new List<Renderer>();
            public List<Light> lumieres = new List<Light>();

            [NonSerialized] public Material[] materiauxAllumes;
            [NonSerialized] public bool allume = true;
        }

        [Header("Village de la maquette (PB05.1)")]
        [SerializeField] Olivini.VilleMaquetteLumieres villeMaquette;
        [Tooltip("Index des quartiers du village (0 = Quartier_1) eteints lors d'une coupure.")]
        [SerializeField] List<int> quartiersCoupes = new List<int> { 0, 1, 2, 3 };
        [Tooltip("Lueurs des lampadaires de chaque quartier (meme index que les quartiers), allumees avec lui.")]
        [SerializeField] List<GameObject> halosQuartiers = new List<GameObject>();

        [Header("Groupes assignes a la main (optionnel)")]
        [SerializeField] List<LightGroup> groupes = new List<LightGroup>();
        [Tooltip("Materiau des fenetres et lampadaires eteints (sombre).")]
        [SerializeField] Material materiauEteint;

        [Header("Onde de coupure")]
        [Tooltip("Point de depart de l'onde (ex. arrivee du reseau). Vide = le centre de la ville.")]
        [SerializeField] Transform origineOnde;
        [Tooltip("Delai entre deux zones qui s'eteignent (secondes).")]
        [SerializeField, Min(0f)] float delaiOnde = 0.45f;
        [Tooltip("Delai entre deux zones qui se rallument (secondes).")]
        [SerializeField, Min(0f)] float delaiRallumage = 0.15f;

        Coroutine onde;

        public IReadOnlyList<LightGroup> Groupes => groupes;
        public Olivini.VilleMaquetteLumieres VilleMaquette => villeMaquette;
        public bool OndeEnCours => onde != null;

        /// <summary>Nombre total de zones pilotees (groupes + quartiers du village).</summary>
        public int NombreGroupes => groupes.Count + NombreQuartiers;
        int NombreQuartiers => villeMaquette != null ? villeMaquette.NombreQuartiers : 0;

        public int GroupesEteints
        {
            get
            {
                int n = 0;
                foreach (LightGroup g in groupes) if (!g.allume) n++;
                for (int i = 0; i < NombreQuartiers; i++) if (!villeMaquette.EstAllume(i)) n++;
                return n;
            }
        }

        void Awake()
        {
            if (!villeMaquette) villeMaquette = null;
            foreach (LightGroup g in groupes)
            {
                g.materiauxAllumes = new Material[g.renderers.Count];
                for (int i = 0; i < g.renderers.Count; i++)
                    if (g.renderers[i] != null) g.materiauxAllumes[i] = g.renderers[i].sharedMaterial;
            }
        }

        /// <summary>Tout rallumer d'un coup.</summary>
        public void ToutAllumer()
        {
            Arreter();
            foreach (Zone z in Zones()) z.Allumer(true);
        }

        /// <summary>Rallumage rapide zone par zone (retour du courant).</summary>
        public void Rallumer()
        {
            Arreter();
            if (isActiveAndEnabled) onde = StartCoroutine(Onde(true));
            else ToutAllumer();
        }

        /// <summary>Coupure : les zones concernees s'eteignent une a une, en onde depuis « origineOnde ».</summary>
        public void Couper()
        {
            Arreter();
            if (isActiveAndEnabled) onde = StartCoroutine(Onde(false));
            else CouperPartiellement();
        }

        /// <summary>Coupure immediate (sans onde) des zones concernees.</summary>
        public void CouperPartiellement()
        {
            Arreter();
            foreach (Zone z in Zones()) if (z.coupee) z.Allumer(false);
        }

        void Arreter()
        {
            if (onde != null) StopCoroutine(onde);
            onde = null;
        }

        IEnumerator Onde(bool allumer)
        {
            List<Zone> zones = Zones();
            Vector3 origine = origineOnde != null ? origineOnde.position : transform.position;
            // De la zone la plus proche de l'origine vers la plus lointaine.
            zones.Sort((a, b) => Vector3.Distance(a.centre, origine).CompareTo(Vector3.Distance(b.centre, origine)));
            foreach (Zone z in zones)
            {
                if (allumer)
                {
                    z.Allumer(true);
                    yield return new WaitForSeconds(delaiRallumage);
                    continue;
                }
                if (!z.coupee) continue;
                // La zone vacille avant de s'eteindre.
                z.Allumer(false); yield return new WaitForSeconds(0.06f);
                z.Allumer(true); yield return new WaitForSeconds(0.05f);
                z.Allumer(false); yield return new WaitForSeconds(0.08f);
                z.Allumer(true); yield return new WaitForSeconds(0.04f);
                z.Allumer(false);
                yield return new WaitForSeconds(delaiOnde);
            }
            onde = null;
        }

        // ------------------------------------------------------------------ zones (quartier du village ou groupe)

        class Zone
        {
            public Vector3 centre;
            public bool coupee;
            public Action<bool> Allumer;
        }

        List<Zone> Zones()
        {
            var zones = new List<Zone>();
            for (int i = 0; i < NombreQuartiers; i++)
            {
                int index = i;
                GameObject halo = index < halosQuartiers.Count ? halosQuartiers[index] : null;
                zones.Add(new Zone
                {
                    centre = halo != null ? halo.transform.position : villeMaquette.transform.position,
                    coupee = quartiersCoupes.Contains(index),
                    Allumer = on =>
                    {
                        villeMaquette.AllumerQuartier(index, on);
                        if (halo != null) halo.SetActive(on);
                    },
                });
            }
            foreach (LightGroup g in groupes)
            {
                LightGroup groupe = g;
                zones.Add(new Zone
                {
                    centre = Centre(groupe),
                    coupee = groupe.sEteintEnCoupure,
                    Allumer = on => Appliquer(groupe, on),
                });
            }
            return zones;
        }

        Vector3 Centre(LightGroup g)
        {
            Vector3 somme = Vector3.zero;
            int n = 0;
            foreach (Renderer r in g.renderers) if (r != null) { somme += r.bounds.center; n++; }
            return n > 0 ? somme / n : transform.position;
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
