using UnityEngine;

namespace VulgElec.Commun
{
    /// <summary>Applique une teinte et une émission à un Renderer via son bloc de propriétés.</summary>
    public static class TeinteRendu
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Color = Shader.PropertyToID("_Color");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static MaterialPropertyBlock bloc;

        /// <summary>Teinte un renderer sans dupliquer son materiau (couleur de base + emission).</summary>
        public static void Teinter(Renderer r, Color couleur, float emission = 0f)
        {
            if (r == null) return;
            bloc ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(bloc);
            bloc.SetColor(BaseColor, couleur);
            bloc.SetColor(Color, couleur);
            bloc.SetColor(EmissionColor, couleur * emission);
            r.SetPropertyBlock(bloc);
        }

        public static void RetirerTeinte(Renderer r)
        {
            if (r != null) r.SetPropertyBlock(null);
        }

        /// <summary>Couleur de base du premier materiau (pour assombrir sans perdre la couleur d'origine).</summary>
        public static Color CouleurDeBase(Renderer r)
        {
            if (r == null || r.sharedMaterial == null) return UnityEngine.Color.white;
            Material m = r.sharedMaterial;
            if (m.HasProperty(BaseColor)) return m.GetColor(BaseColor);
            if (m.HasProperty(Color)) return m.GetColor(Color);
            return UnityEngine.Color.white;
        }
    }
}
