using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VulgElec.Phase1
{
    /// <summary>Symboles dessines par IconeVectorielle (criteres des cartes, medaillons des sources, anneaux).</summary>
    public enum FormeIcone
    {
        Aucune = 0,
        /// <summary>Eclair (puissance).</summary>
        Eclair = 1,
        /// <summary>Onde (pilotable).</summary>
        Onde = 2,
        /// <summary>Feuille (CO2 faible).</summary>
        Feuille = 3,
        /// <summary>Atome (nucleaire).</summary>
        Atome = 10,
        /// <summary>Goutte (hydraulique).</summary>
        Goutte = 11,
        /// <summary>Panneau sur son pied (solaire).</summary>
        PanneauSolaire = 12,
        /// <summary>Helice a quatre pales (eolien).</summary>
        Helice = 13,
        /// <summary>Usine et cheminee (charbon, gaz).</summary>
        Usine = 14,
        /// <summary>Anneau plein (contour du medaillon).</summary>
        Cercle = 20,
        /// <summary>Anneau en pointilles (halo du medaillon).</summary>
        CerclePointille = 21,
    }

    /// <summary>
    /// Icone d'interface dessinee en traits par le code (aucune texture) : un maillage uGUI construit a partir de
    /// quelques points, net a toutes les tailles. Couleur = champ Color du Graphic ; forme, epaisseur et echelle
    /// se reglent dans l'Inspector (y compris en Play Mode). Pour tourner ou deplacer l'icone : son RectTransform.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class IconeVectorielle : MaskableGraphic
    {
        [SerializeField] FormeIcone forme = FormeIcone.Eclair;
        [Tooltip("Epaisseur du trait, en part de la taille de l'icone.")]
        [SerializeField, Range(0.02f, 0.25f)] float epaisseur = 0.1f;
        [Tooltip("Taille du dessin dans son cadre (1 = remplit le carre, marge comprise).")]
        [SerializeField, Range(0.2f, 1.5f)] float echelle = 1f;

        public FormeIcone Forme
        {
            get => forme;
            set { if (forme != value) { forme = value; SetVerticesDirty(); } }
        }

        public float Epaisseur
        {
            get => epaisseur;
            set { if (!Mathf.Approximately(epaisseur, value)) { epaisseur = value; SetVerticesDirty(); } }
        }

        public float Echelle
        {
            get => echelle;
            set { if (!Mathf.Approximately(echelle, value)) { echelle = value; SetVerticesDirty(); } }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            List<Trait> traits = Traits(forme);
            if (traits == null) return;
            Rect r = GetPixelAdjustedRect();
            float demi = Mathf.Min(r.width, r.height) * 0.5f;
            float k = demi * 0.85f * echelle;           // marge : le trait ne deborde pas du carre
            float demiTrait = epaisseur * demi;
            var points = new List<Vector2>();
            foreach (Trait t in traits)
            {
                points.Clear();
                foreach (Vector2 p in t.points) points.Add(r.center + p * k);
                TraceVectoriel.Trait(vh, points, t.ferme, demiTrait, color);
            }
        }

        // ------------------------------------------------------------------ dessins (repere -1..1, y vers le haut)

        struct Trait
        {
            public Vector2[] points;
            public bool ferme;
            public Trait(IEnumerable<Vector2> p, bool f) { points = new List<Vector2>(p).ToArray(); ferme = f; }
        }

        static readonly Dictionary<FormeIcone, List<Trait>> cache = new Dictionary<FormeIcone, List<Trait>>();

        static List<Trait> Traits(FormeIcone f)
        {
            if (f == FormeIcone.Aucune) return null;
            if (cache.TryGetValue(f, out List<Trait> t)) return t;
            switch (f)
            {
                case FormeIcone.Eclair: t = Eclair(); break;
                case FormeIcone.Onde: t = Onde(); break;
                case FormeIcone.Feuille: t = Feuille(); break;
                case FormeIcone.Atome: t = Atome(); break;
                case FormeIcone.Goutte: t = Goutte(); break;
                case FormeIcone.PanneauSolaire: t = PanneauSolaire(); break;
                case FormeIcone.Helice: t = Helice(); break;
                case FormeIcone.Usine: t = Usine(); break;
                case FormeIcone.Cercle: t = new List<Trait> { new Trait(Arc(Vector2.zero, 1f, 1f, 0f, 0f, 360f, 64, false), true) }; break;
                case FormeIcone.CerclePointille: t = CerclePointille(); break;
                default: return null;
            }
            cache[f] = t;
            return t;
        }

        /// <summary>Contour d'eclair, pointe en bas a gauche.</summary>
        static List<Trait> Eclair() => new List<Trait>
        {
            new Trait(new[]
            {
                new Vector2(0.3f, 1.15f), new Vector2(-0.65f, -0.12f), new Vector2(0f, -0.12f),
                new Vector2(-0.3f, -1.15f), new Vector2(0.65f, 0.18f), new Vector2(0f, 0.18f),
            }, true),
        };

        /// <summary>Onde : un creux, une crete, un creux (1,5 periode de sinusoide).</summary>
        static List<Trait> Onde()
        {
            var p = new List<Vector2>();
            for (int i = 0; i <= 36; i++)
            {
                float x = -1f + 2f * i / 36f;
                p.Add(new Vector2(x * 1.1f, -0.7f * Mathf.Sin(1.5f * Mathf.PI * (x + 1f))));
            }
            return new List<Trait> { new Trait(p, false) };
        }

        /// <summary>Feuille inclinee vers le haut a droite : contour en amande ferme, tige prolongee par la nervure.</summary>
        static List<Trait> Feuille()
        {
            Vector2 tige = new Vector2(-1.1f, -1.1f), baseF = new Vector2(-0.7f, -0.7f), pointe = new Vector2(0.95f, 0.95f);
            Vector2 haut = new Vector2(-0.95f, 1f), bas = new Vector2(1f, -0.95f);
            var contour = new List<Vector2>();
            for (int i = 0; i < 16; i++) contour.Add(Bezier(baseF, haut, pointe, i / 16f));
            for (int i = 0; i < 16; i++) contour.Add(Bezier(pointe, bas, baseF, i / 16f));
            var nervure = new List<Vector2> { tige };
            for (int i = 0; i <= 8; i++) nervure.Add(Bezier(baseF, new Vector2(-0.06f, -0.3f), new Vector2(0.35f, 0.35f), i / 8f));
            return new List<Trait> { new Trait(contour, true), new Trait(nervure, false) };
        }

        /// <summary>Deux orbites croisees et le noyau.</summary>
        static List<Trait> Atome() => new List<Trait>
        {
            new Trait(Arc(Vector2.zero, 1.1f, 0.42f, 45f, 0f, 360f, 48, false), true),
            new Trait(Arc(Vector2.zero, 1.1f, 0.42f, -45f, 0f, 360f, 48, false), true),
            new Trait(Arc(Vector2.zero, 0.1f, 0.1f, 0f, 0f, 360f, 12, false), true),
        };

        /// <summary>Goutte : pointe en haut, fond rond tangent aux deux cotes.</summary>
        static List<Trait> Goutte()
        {
            Vector2 centre = new Vector2(0f, -0.35f);
            const float r = 0.72f;
            var p = new List<Vector2> { new Vector2(0f, 1.1f) };
            p.AddRange(Arc(centre, r, r, 0f, 30f, -210f, 40, true)); // de la tangente droite a la tangente gauche, par le bas
            return new List<Trait> { new Trait(p, true) };
        }

        /// <summary>Panneau en perspective (grille 3 x 2) sur un pied.</summary>
        static List<Trait> PanneauSolaire()
        {
            Vector2 hg = new Vector2(-0.7f, 0.7f), hd = new Vector2(0.7f, 0.7f), bd = new Vector2(1.05f, -0.05f), bg = new Vector2(-1.05f, -0.05f);
            var traits = new List<Trait> { new Trait(new[] { hg, hd, bd, bg }, true) };
            traits.Add(new Trait(new[] { Vector2.Lerp(hg, bg, 0.5f), Vector2.Lerp(hd, bd, 0.5f) }, false));
            for (int i = 1; i <= 2; i++)
                traits.Add(new Trait(new[] { Vector2.Lerp(hg, hd, i / 3f), Vector2.Lerp(bg, bd, i / 3f) }, false));
            traits.Add(new Trait(new[] { new Vector2(0f, -0.05f), new Vector2(0f, -0.75f) }, false));
            traits.Add(new Trait(new[] { new Vector2(-0.5f, -0.75f), new Vector2(0.5f, -0.75f) }, false));
            return traits;
        }

        /// <summary>Helice a quatre pales courbes autour d'un moyeu.</summary>
        static List<Trait> Helice()
        {
            var traits = new List<Trait>();
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f;
                var pale = new List<Vector2>();
                for (int i = 0; i <= 10; i++) pale.Add(Tourner(Bezier(new Vector2(0.12f, 0.12f), new Vector2(0.95f, 0.55f), new Vector2(0.25f, 1.1f), i / 10f), a));
                for (int i = 1; i < 10; i++) pale.Add(Tourner(Bezier(new Vector2(0.25f, 1.1f), new Vector2(-0.2f, 0.55f), new Vector2(0.12f, 0.12f), i / 10f), a));
                traits.Add(new Trait(pale, true));
            }
            traits.Add(new Trait(Arc(Vector2.zero, 0.14f, 0.14f, 0f, 0f, 360f, 12, false), true));
            return traits;
        }

        /// <summary>Usine a toits en dents de scie, cheminee et deux fenetres.</summary>
        static List<Trait> Usine() => new List<Trait>
        {
            new Trait(new[]
            {
                new Vector2(-1.05f, -0.9f), new Vector2(-1.05f, 0.15f), new Vector2(-0.55f, 0.5f), new Vector2(-0.55f, 0.15f),
                new Vector2(-0.05f, 0.5f), new Vector2(-0.05f, 0.15f), new Vector2(0.45f, 0.15f), new Vector2(0.45f, 1.05f),
                new Vector2(0.8f, 1.05f), new Vector2(0.8f, -0.9f),
            }, true),
            new Trait(new[] { new Vector2(-0.7f, -0.35f), new Vector2(-0.45f, -0.35f) }, false),
            new Trait(new[] { new Vector2(-0.2f, -0.35f), new Vector2(0.05f, -0.35f) }, false),
        };

        static List<Trait> CerclePointille()
        {
            var traits = new List<Trait>();
            const int tirets = 28;
            for (int i = 0; i < tirets; i++)
            {
                float debut = i * 360f / tirets;
                traits.Add(new Trait(Arc(Vector2.zero, 1.1f, 1.1f, 0f, debut, debut + 360f / tirets * 0.5f, 3, true), false));
            }
            return traits;
        }

        /// <summary>Points d'un arc d'ellipse (angles en degres), tournee de « rotation » degres.</summary>
        static List<Vector2> Arc(Vector2 centre, float rx, float ry, float rotation, float de, float a, int segments, bool inclureFin)
        {
            var p = new List<Vector2>();
            int n = inclureFin ? segments + 1 : segments;
            for (int i = 0; i < n; i++)
            {
                float t = Mathf.Deg2Rad * Mathf.Lerp(de, a, (float)i / segments);
                p.Add(centre + Tourner(new Vector2(Mathf.Cos(t) * rx, Mathf.Sin(t) * ry), rotation));
            }
            return p;
        }

        static Vector2 Tourner(Vector2 v, float degres)
        {
            float r = degres * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y);
        }

        static Vector2 Bezier(Vector2 a, Vector2 c, Vector2 b, float t) =>
            (1f - t) * (1f - t) * a + 2f * (1f - t) * t * c + t * t * b;
    }

    /// <summary>Construction de traits et de surfaces pour les Graphic dessines par le code.</summary>
    public static class TraceVectoriel
    {
        /// <summary>
        /// Bande d'epaisseur constante le long d'une ligne brisee : sommets partages aux angles (onglet borne pour
        /// les angles aigus), donc aucun recouvrement : un trait semi-transparent reste uniforme.
        /// </summary>
        public static void Trait(VertexHelper vh, List<Vector2> p, bool ferme, float h, Color32 c)
        {
            int n = p.Count;
            if (n < 2) return;
            int depart = vh.currentVertCount;
            for (int i = 0; i < n; i++)
            {
                bool premier = i == 0 && !ferme, dernier = i == n - 1 && !ferme;
                Vector2 avant = p[(i - 1 + n) % n], ici = p[i], apres = p[(i + 1) % n];
                Vector2 n1 = dernier ? Normale(ici - avant) : Normale(apres - ici);
                Vector2 n0 = premier ? n1 : Normale(ici - avant);
                Vector2 m = (n0 + n1).normalized;
                if (m == Vector2.zero) m = n1;
                float longueur = Mathf.Min(h / Mathf.Max(Vector2.Dot(m, n1), 0.2f), 2.5f * h);
                vh.AddVert(ici + m * longueur, c, Vector4.zero);
                vh.AddVert(ici - m * longueur, c, Vector4.zero);
            }
            int segments = ferme ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                int a = depart + 2 * i, b = depart + 2 * ((i + 1) % n);
                vh.AddTriangle(a, a + 1, b + 1);
                vh.AddTriangle(a, b + 1, b);
            }
        }

        /// <summary>Surface d'un polygone convexe (eventail depuis son centre).</summary>
        public static void Surface(VertexHelper vh, List<Vector2> p, Color32 c)
        {
            if (p.Count < 3) return;
            Vector2 centre = Vector2.zero;
            foreach (Vector2 q in p) centre += q;
            centre /= p.Count;
            int depart = vh.currentVertCount;
            vh.AddVert(centre, c, Vector4.zero);
            foreach (Vector2 q in p) vh.AddVert(q, c, Vector4.zero);
            for (int i = 0; i < p.Count; i++)
                vh.AddTriangle(depart, depart + 1 + i, depart + 1 + (i + 1) % p.Count);
        }

        static Vector2 Normale(Vector2 d)
        {
            d.Normalize();
            return new Vector2(-d.y, d.x);
        }
    }
}
