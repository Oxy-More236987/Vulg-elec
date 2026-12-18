using System.Collections.Generic;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Nuages stylises au-dessus de la maquette : quelques nuages faits de « bouffees » low-poly opaques
    /// (vraie geometrie : correcte en stereo et de tous les angles, sans superposition de grandes surfaces transparentes).
    /// Disposition reproductible a partir de la graine, generee a l'activation ou quand un reglage de generation change,
    /// jamais a chaque image (objets non sauvegardes dans la scene). Chaque image : deplacement et taille seulement.
    /// La couverture du ciel fait apparaitre plus ou moins de nuages ; le vent les fait deriver.
    /// </summary>
    [ExecuteAlways]
    public class NuagesMaquette : ModuleMeteo
    {
        [Header("Generation")]
        [Tooltip("Meme graine = meme disposition.")]
        [SerializeField] int graine = 7;
        [Tooltip("Nombre maximal de nuages (plafond de cout).")]
        [SerializeField, Range(1, 16)] int nombreNuages = 8;
        [Tooltip("Bouffees par nuage (min, max). Cout : nuages x bouffees objets.")]
        [SerializeField, Range(1, 6)] int bouffeesMin = 3;
        [SerializeField, Range(1, 6)] int bouffeesMax = 5;
        [Tooltip("Longueur d'un nuage (m), min et max.")]
        [SerializeField] Vector2 longueurNuage = new Vector2(0.14f, 0.26f);
        [Tooltip("Hauteur des bouffees par rapport a leur largeur.")]
        [SerializeField, Range(0.2f, 1f)] float aplatissement = 0.6f;
        [Tooltip("Maillage d'une bouffee (low-poly).")]
        [SerializeField] Mesh forme;
        [SerializeField] Material materiau;

        [Header("Couverture")]
        [Tooltip("Part des nuages visibles par beau temps (0 = ciel vide : le vent ne se voit alors qu'avec le module Vent).")]
        [SerializeField, Range(0f, 1f)] float partBeauTemps = 0.35f;
        [Tooltip("Part des nuages visibles par ciel couvert.")]
        [SerializeField, Range(0f, 1f)] float partCouvert = 1f;
        [Tooltip("Taille des nuages par beau temps (1 = taille par ciel couvert).")]
        [SerializeField, Range(0.3f, 1f)] float tailleBeauTemps = 0.7f;

        [Header("Couleur (Play Mode)")]
        [SerializeField] Color couleurClaire = new Color(0.97f, 0.97f, 1f);
        [Tooltip("Couleur sous la pluie (nuages plus sombres).")]
        [SerializeField] Color couleurPluie = new Color(0.55f, 0.58f, 0.64f);

        [Header("Vent")]
        [Tooltip("Vitesse de derive par vent maximal (m/s).")]
        [SerializeField, Range(0f, 0.3f)] float vitesseDerive = 0.05f;
        [Tooltip("Zone de bord (part de l'emprise) ou les nuages retrecissent avant de reapparaitre de l'autre cote.")]
        [SerializeField, Range(0.02f, 0.4f)] float bordFondu = 0.15f;

        class Nuage
        {
            public Transform t;
            public Vector3 position;      // position de base dans le repere des effets
            public float echelle;
            public float rang;            // ordre d'apparition (0 = premier visible)
            public bool visible;
        }

        readonly List<Nuage> nuages = new List<Nuage>();
        Transform conteneur;
        int signature;
        Vector2 derive;
        Material instance;
        Color couleurAppliquee;
        bool toutCache;

        void OnEnable() => signature = 0; // regeneration au prochain rafraichissement

        public override void Rafraichir(MeteoMaquette meteo, float dt)
        {
            int s = Signature(meteo);
            if (s != signature || conteneur == null) Generer(meteo, s);

            EtatMeteo e = meteo.Affiche;
            float part = Mathf.Lerp(partBeauTemps, partCouvert, e.couverture) * nuages.Count;
            if (part <= 0f && toutCache) return; // rien a montrer : aucun travail
            float taille = Mathf.Lerp(tailleBeauTemps, 1f, e.couverture);

            Vector3 d = meteo.DirectionVent;
            derive += new Vector2(d.x, d.z) * (vitesseDerive * e.vent * dt);
            Vector2 emp = meteo.Empreinte;
            derive.x = Mathf.Repeat(derive.x, emp.x);
            derive.y = Mathf.Repeat(derive.y, emp.y);
            float bord = bordFondu * Mathf.Min(emp.x, emp.y);

            toutCache = true;
            foreach (Nuage n in nuages)
            {
                float x = Mathf.Repeat(n.position.x + derive.x + emp.x / 2f, emp.x) - emp.x / 2f;
                float z = Mathf.Repeat(n.position.z + derive.y + emp.y / 2f, emp.y) - emp.y / 2f;
                float distBord = Mathf.Min(emp.x / 2f - Mathf.Abs(x), emp.y / 2f - Mathf.Abs(z));
                float k = Mathf.Clamp01(part - n.rang) * Mathf.SmoothStep(0f, 1f, distBord / Mathf.Max(1e-4f, bord)) * taille;
                bool visible = k > 0.01f;
                if (visible != n.visible) { n.t.gameObject.SetActive(visible); n.visible = visible; }
                if (!visible) continue;
                toutCache = false;
                n.t.localPosition = new Vector3(x, n.position.y, z);
                n.t.localScale = Vector3.one * (n.echelle * k);
            }

            if (Application.isPlaying && materiau != null)
            {
                Color c = Color.Lerp(couleurClaire, couleurPluie, e.pluie);
                if (instance == null)
                {
                    instance = new Material(materiau) { name = materiau.name + " (meteo)" };
                    foreach (Renderer r in conteneur.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = instance;
                    couleurAppliquee = new Color(-1f, 0f, 0f);
                }
                if (c != couleurAppliquee)
                {
                    couleurAppliquee = c;
                    if (instance.HasProperty("_BaseColor")) instance.SetColor("_BaseColor", c);
                    else instance.color = c;
                }
            }
        }

        int Signature(MeteoMaquette m)
        {
            unchecked
            {
                int h = graine;
                h = h * 31 + nombreNuages;
                h = h * 31 + bouffeesMin * 7 + bouffeesMax;
                h = h * 31 + longueurNuage.GetHashCode();
                h = h * 31 + aplatissement.GetHashCode();
                h = h * 31 + m.Empreinte.GetHashCode();
                h = h * 31 + m.HauteurNuages.GetHashCode() + m.EpaisseurNuages.GetHashCode() * 3;
                h = h * 31 + (forme != null ? forme.GetInstanceID() : 0) + (materiau != null ? materiau.GetInstanceID() * 7 : 0);
                return h == 0 ? 1 : h;
            }
        }

        /// <summary>Cree les nuages a partir de la graine (objets non sauvegardes, ombres desactivees).</summary>
        void Generer(MeteoMaquette meteo, int s)
        {
            Detruire();
            signature = s;
            var alea = new System.Random(graine);
            float R(float a, float b) => a + (float)alea.NextDouble() * (b - a);

            conteneur = new GameObject("Nuages (generes)").transform;
            conteneur.gameObject.hideFlags = HideFlags.DontSave;
            conteneur.SetParent(transform, false);

            Vector2 emp = meteo.Empreinte;
            var places = new List<Vector2>();
            float ecartMin = Mathf.Min(emp.x, emp.y) / Mathf.Max(2f, Mathf.Sqrt(nombreNuages) * 1.6f);
            for (int i = 0; i < nombreNuages; i++)
            {
                // Tirage avec ecart minimal entre nuages (quelques essais), pour une repartition reguliere.
                Vector2 p = Vector2.zero;
                for (int essai = 0; essai < 12; essai++)
                {
                    p = new Vector2(R(-emp.x / 2f, emp.x / 2f), R(-emp.y / 2f, emp.y / 2f));
                    bool libre = true;
                    foreach (Vector2 q in places) if ((p - q).sqrMagnitude < ecartMin * ecartMin) { libre = false; break; }
                    if (libre) break;
                }
                places.Add(p);

                var n = new Nuage
                {
                    position = new Vector3(p.x, meteo.HauteurNuages + R(0f, meteo.EpaisseurNuages), p.y),
                    echelle = 1f,
                    rang = i,
                };
                n.t = new GameObject("Nuage_" + i).transform;
                n.t.gameObject.hideFlags = HideFlags.DontSave;
                n.t.SetParent(conteneur, false);
                n.t.localPosition = n.position;
                n.t.localRotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                n.t.gameObject.SetActive(false);

                // Bouffees le long du nuage : la plus grosse au centre, les autres decroissent vers les bouts.
                float longueur = R(longueurNuage.x, longueurNuage.y);
                int nb = alea.Next(Mathf.Min(bouffeesMin, bouffeesMax), Mathf.Max(bouffeesMin, bouffeesMax) + 1);
                for (int b = 0; b < nb; b++)
                {
                    float u = nb == 1 ? 0f : b / (nb - 1f) * 2f - 1f;           // -1 .. 1
                    float largeur = longueur * (0.55f - 0.25f * Mathf.Abs(u)) * R(0.85f, 1.15f);
                    var bouffee = new GameObject("Bouffee_" + b, typeof(MeshFilter), typeof(MeshRenderer));
                    bouffee.hideFlags = HideFlags.DontSave;
                    bouffee.transform.SetParent(n.t, false);
                    bouffee.transform.localPosition = new Vector3(u * longueur * 0.38f, largeur * aplatissement * R(0f, 0.25f), R(-0.12f, 0.12f) * longueur);
                    bouffee.transform.localRotation = Quaternion.Euler(R(0f, 360f), R(0f, 360f), R(0f, 360f));
                    bouffee.transform.localScale = new Vector3(largeur, largeur * aplatissement, largeur * R(0.75f, 1f));
                    bouffee.GetComponent<MeshFilter>().sharedMesh = forme;
                    var r = bouffee.GetComponent<MeshRenderer>();
                    r.sharedMaterial = instance != null ? instance : materiau;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                }
                nuages.Add(n);
            }

            // Ordre d'apparition aleatoire (sinon les nuages apparaitraient toujours du meme cote).
            for (int i = nuages.Count - 1; i > 0; i--)
            {
                int j = alea.Next(i + 1);
                (nuages[i].rang, nuages[j].rang) = (nuages[j].rang, nuages[i].rang);
            }
            toutCache = true;
        }

        void Detruire()
        {
            nuages.Clear();
            if (conteneur != null)
            {
                if (Application.isPlaying) Destroy(conteneur.gameObject);
                else DestroyImmediate(conteneur.gameObject);
            }
            conteneur = null;
            toutCache = true;
        }

        public override void Eteindre()
        {
            Detruire();
            signature = 0;
        }

        void OnDestroy()
        {
            Detruire();
            if (instance != null)
            {
                if (Application.isPlaying) Destroy(instance);
                else DestroyImmediate(instance);
            }
        }

        /// <summary>Nombre de nuages actuellement affiches (verifications).</summary>
        public int NuagesVisibles { get { int n = 0; foreach (Nuage x in nuages) if (x.visible) n++; return n; } }
    }
}
