using System;
using System.Collections.Generic;
using UnityEngine;

namespace VulgElec.Phase1
{
    [Serializable]
    public struct CurvePoint
    {
        [Tooltip("Heure de la journee (0 a 24).")]
        public float heure;
        public float valeur;

        public CurvePoint(float heure, float valeur)
        {
            this.heure = heure;
            this.valeur = valeur;
        }
    }

    /// <summary>
    /// Courbe d'une journee definie par des points (heure, valeur) relies en lignes droites.
    /// Editable dans l'Inspector ; evaluation deterministe (pas d'AnimationCurve ni de tangentes).
    /// </summary>
    [Serializable]
    public class HourlyCurve
    {
        [Tooltip("Points tries par heure croissante. Avant le premier / apres le dernier point, la valeur est maintenue.")]
        public List<CurvePoint> points = new List<CurvePoint>();

        public HourlyCurve() { }

        public HourlyCurve(params CurvePoint[] pts)
        {
            points = new List<CurvePoint>(pts);
        }

        public static HourlyCurve Constante(float valeur)
        {
            return new HourlyCurve(new CurvePoint(0f, valeur), new CurvePoint(24f, valeur));
        }

        public float Evaluate(float heure)
        {
            if (points == null || points.Count == 0) return 0f;
            if (heure <= points[0].heure) return points[0].valeur;
            for (int i = 0; i < points.Count - 1; i++)
            {
                CurvePoint a = points[i];
                CurvePoint b = points[i + 1];
                if (heure <= b.heure)
                {
                    float span = b.heure - a.heure;
                    if (span <= 0f) return b.valeur;
                    return a.valeur + (heure - a.heure) / span * (b.valeur - a.valeur);
                }
            }
            return points[points.Count - 1].valeur;
        }

        public void Trier()
        {
            if (points != null) points.Sort((a, b) => a.heure.CompareTo(b.heure));
        }
    }
}
