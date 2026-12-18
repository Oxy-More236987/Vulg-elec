using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Rectangle a coins coupes, dessine par le code (aucune texture) : surface pleine (fond de carte) ou contour seul (cadre).
    /// Il remplit son RectTransform. Couleur = champ Color ; biseau de chaque coin et epaisseur du contour reglables
    /// dans l'Inspector, y compris en Play Mode.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class CadreBiseaute : MaskableGraphic
    {
        public enum Mode { Surface, Contour }

        [SerializeField] Mode mode = Mode.Surface;
        [Tooltip("Coupe de chaque coin, en pixels du Canvas (0 = coin droit).")]
        [SerializeField, Min(0f)] float biseauHautGauche;
        [SerializeField, Min(0f)] float biseauHautDroite = 34f;
        [SerializeField, Min(0f)] float biseauBasDroite;
        [SerializeField, Min(0f)] float biseauBasGauche = 34f;
        [Tooltip("Epaisseur du contour, en pixels du Canvas (mode Contour seulement). Le trait reste a l'interieur du rectangle.")]
        [SerializeField, Min(0.1f)] float epaisseur = 2f;

        public Mode ModeDessin
        {
            get => mode;
            set { if (mode != value) { mode = value; SetVerticesDirty(); } }
        }

        public float Epaisseur
        {
            get => epaisseur;
            set { if (!Mathf.Approximately(epaisseur, value)) { epaisseur = value; SetVerticesDirty(); } }
        }

        /// <summary>Coupes des coins (haut gauche, haut droite, bas droite, bas gauche).</summary>
        public void Biseaux(float hautGauche, float hautDroite, float basDroite, float basGauche)
        {
            biseauHautGauche = hautGauche;
            biseauHautDroite = hautDroite;
            biseauBasDroite = basDroite;
            biseauBasGauche = basGauche;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (mode == Mode.Contour)
            {
                float d = epaisseur * 0.5f;
                r = new Rect(r.x + d, r.y + d, r.width - 2f * d, r.height - 2f * d);
            }
            List<Vector2> p = Contour(r);
            if (mode == Mode.Surface) TraceVectoriel.Surface(vh, p, color);
            else TraceVectoriel.Trait(vh, p, true, epaisseur * 0.5f, color);
        }

        /// <summary>Sommets dans le sens horaire depuis le coin haut gauche ; un coin biseaute donne deux sommets.</summary>
        List<Vector2> Contour(Rect r)
        {
            float max = Mathf.Min(r.width, r.height) * 0.5f;
            float hg = Mathf.Min(biseauHautGauche, max), hd = Mathf.Min(biseauHautDroite, max);
            float bd = Mathf.Min(biseauBasDroite, max), bg = Mathf.Min(biseauBasGauche, max);
            var p = new List<Vector2>();
            Coin(p, new Vector2(r.xMin, r.yMax), hg, Vector2.down, Vector2.right);
            Coin(p, new Vector2(r.xMax, r.yMax), hd, Vector2.left, Vector2.down);
            Coin(p, new Vector2(r.xMax, r.yMin), bd, Vector2.up, Vector2.left);
            Coin(p, new Vector2(r.xMin, r.yMin), bg, Vector2.right, Vector2.up);
            return p;
        }

        static void Coin(List<Vector2> p, Vector2 coin, float biseau, Vector2 versArrivee, Vector2 versDepart)
        {
            if (biseau <= 0.01f) { p.Add(coin); return; }
            p.Add(coin + versArrivee * biseau);
            p.Add(coin + versDepart * biseau);
        }
    }
}
