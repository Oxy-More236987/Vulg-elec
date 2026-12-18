// PB06 - Palette de couleurs partagee
// Une seule liste de couleurs pour tout le jeu. L'outil Olivini > PB06 en tire :
//   - la texture T_Palette (256 px, une case de 32 px par couleur) et le materiau M_Palette :
//     beaucoup d'objets low-poly peuvent partager ce seul materiau (fenetre "PB06 - Palette") ;
//   - la couleur de la lampe, de l'abat-jour, du lisere des objets saisissables et du bois du jardin.
// Changer une couleur ici puis relancer le menu PB06 met tout a jour.
using System;
using UnityEngine;

namespace Olivini
{
    [CreateAssetMenu(fileName = "PaletteOlivini", menuName = "Vulg'elec/Chambre/Palette de couleurs")]
    public class PaletteOlivini : ScriptableObject
    {
        public const int Colonnes = 8;   // 8 x 8 cases de 32 px = 256 px
        public const int TailleCase = 32;

        [Serializable]
        public struct Teinte
        {
            public string nom;
            public Color couleur;
            public Teinte(string nom, Color couleur) { this.nom = nom; this.couleur = couleur; }
        }

        public Teinte[] teintes = ParDefaut();

        public Color Couleur(string nom, Color siAbsente)
        {
            foreach (Teinte t in teintes)
                if (t.nom == nom) return t.couleur;
            return siAbsente;
        }

        public int Index(string nom)
        {
            for (int i = 0; i < teintes.Length; i++)
                if (teintes[i].nom == nom) return i;
            return -1;
        }

        // Centre de la case i dans la texture (coordonnees UV)
        public static Vector2 UVCase(int i)
        {
            int x = i % Colonnes, y = i / Colonnes;
            return new Vector2((x + 0.5f) / Colonnes, 1f - (y + 0.5f) / Colonnes);
        }

        // Tons chauds de la maison, verts du jardin, une couleur "electrique" pour ce qui se manipule
        public static Teinte[] ParDefaut() => new[]
        {
            new Teinte("Lampe", new Color(1f, 0.8f, 0.58f)),
            new Teinte("Abat-jour", new Color(1f, 0.86f, 0.66f)),
            new Teinte("Electrique", new Color(1f, 0.78f, 0.1f)),
            new Teinte("Lisere", new Color(1f, 0.86f, 0.42f)),
            new Teinte("Mur clair", new Color(0.93f, 0.9f, 0.84f)),
            new Teinte("Mur accent", new Color(0.55f, 0.66f, 0.72f)),
            new Teinte("Parquet", new Color(0.62f, 0.45f, 0.3f)),
            new Teinte("Bois sombre", new Color(0.45f, 0.3f, 0.18f)),
            new Teinte("Tissu bleu", new Color(0.28f, 0.38f, 0.55f)),
            new Teinte("Tissu terracotta", new Color(0.76f, 0.43f, 0.3f)),
            new Teinte("Metal", new Color(0.62f, 0.64f, 0.66f)),
            new Teinte("Plastique noir", new Color(0.12f, 0.12f, 0.13f)),
            new Teinte("Blanc", new Color(0.96f, 0.96f, 0.95f)),
            new Teinte("Feuillage", new Color(0.2f, 0.38f, 0.13f)),
            new Teinte("Herbe", new Color(0.3f, 0.48f, 0.16f)),
            new Teinte("Fleur rose", new Color(0.92f, 0.45f, 0.6f)),
            new Teinte("Fleur jaune", new Color(0.98f, 0.82f, 0.3f)),
            new Teinte("Pierre", new Color(0.6f, 0.58f, 0.54f)),
            new Teinte("Solaire", new Color(0.98f, 0.7f, 0.15f)),
            new Teinte("Eolien", new Color(0.55f, 0.8f, 0.92f)),
            new Teinte("Hydraulique", new Color(0.2f, 0.5f, 0.85f)),
            new Teinte("Nucleaire", new Color(0.6f, 0.45f, 0.85f)),
            new Teinte("Gaz", new Color(0.9f, 0.45f, 0.2f)),
            new Teinte("Charbon", new Color(0.3f, 0.28f, 0.27f)),
        };
    }
}
