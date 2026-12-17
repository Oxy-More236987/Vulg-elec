#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>Inspector de MeteoMaquette : apercu des etats du scenario en un clic, calibrage, etat affiche.</summary>
    [CustomEditor(typeof(MeteoMaquette))]
    public class MeteoMaquetteEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var m = (MeteoMaquette)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Outils", EditorStyles.boldLabel);
            if (GUILayout.Button("Calibrer sur la maquette"))
            {
                Undo.RecordObject(m, "Calibrer la meteo");
                m.Calibrer();
                EditorUtility.SetDirty(m);
            }

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                EditorGUILayout.LabelField("Apercu (hors Play Mode)", EditorStyles.miniBoldLabel);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("J1 : soleil, vent fort")) Apercu(m, new EtatMeteo(0f, 0f, 1f));
                if (GUILayout.Button("J2 : couvert, vent faible")) Apercu(m, new EtatMeteo(1f, 0f, 0.05f));
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("J2 : pluie")) Apercu(m, new EtatMeteo(1f, 1f, 0.05f));
                if (GUILayout.Button("Le plus couteux")) Apercu(m, new EtatMeteo(1f, 1f, 1f));
                if (GUILayout.Button("Arreter")) { Undo.RecordObject(m, "Apercu meteo"); m.DefinirApercu(false, default); EditorUtility.SetDirty(m); }
                EditorGUILayout.EndHorizontal();
            }
            if (Application.isPlaying) EditorGUILayout.HelpBox("En Play Mode, le scenario pilote la meteo (l'apercu est ignore).", MessageType.Info);

            EditorGUILayout.LabelField("Affiche", m.Affiche.ToString());
            EditorGUILayout.LabelField("Vise", m.Cible.ToString());
            if (m.EnTransition || Application.isPlaying) Repaint();
        }

        static void Apercu(MeteoMaquette m, EtatMeteo e)
        {
            Undo.RecordObject(m, "Apercu meteo");
            m.DefinirApercu(true, e);
            EditorUtility.SetDirty(m);
        }
    }
}
#endif
