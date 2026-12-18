#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>
    /// Niveau de la riviere relie au lac du barrage : ajoute NiveauRiviere sur l'eau de la maquette (Maquette_Eau),
    /// le place sur le socle reserve au barrage et calcule le sens de l'amont. Remplace l'ancienne baisse d'un bloc
    /// de toute l'eau (Phase1World.surfaceLac). Idempotent : les reglages deja faits dans l'Inspector sont gardes.
    /// </summary>
    public static class NiveauRiviereBuilder
    {
        const string NomEau = "Maquette_Eau";

        [MenuItem("Vulg'elec/Phase 1/Niveau de la riviere (barrage)")]
        public static void Menu()
        {
            var monde = Object.FindFirstObjectByType<Phase1World>(FindObjectsInactive.Include);
            NiveauRiviere n = Construire(monde);
            if (n != null) { Selection.activeObject = n; Debug.Log("[Riviere] Niveau de la riviere en place. Sauvegarde la scene (Ctrl+S)."); }
        }

        public static NiveauRiviere Construire(Phase1World monde)
        {
            GameObject eau = GameObject.Find(NomEau);
            if (eau == null || !eau.TryGetComponent(out Renderer rendu)) { Debug.LogWarning("[Riviere] " + NomEau + " introuvable : rien fait."); return null; }
            if (rendu.sharedMaterial == null || rendu.sharedMaterial.shader.name != "Maquette/Water")
                Debug.LogWarning("[Riviere] L'eau n'utilise pas le shader Maquette/Water : la baisse ne s'affichera pas.");

            // Point du barrage : le socle qui lui est reserve, sinon le socle le plus proche de l'eau.
            var director = Object.FindFirstObjectByType<Phase1Director>(FindObjectsInactive.Include);
            var socles = director != null ? director.Socles.Where(s => s != null).ToList()
                                          : Object.FindObjectsByType<SourceSocket>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList();
            SourceSocket socle = socles.FirstOrDefault(s => s.EstReservePour(EnergySource.Hydraulique))
                                 ?? socles.OrderBy(s => Vector3.Distance(s.PointDeFixation.position, rendu.bounds.ClosestPoint(s.PointDeFixation.position))).FirstOrDefault();

            bool nouveau = !eau.TryGetComponent(out NiveauRiviere niveau);
            if (nouveau) niveau = Undo.AddComponent<NiveauRiviere>(eau);
            Transform point = niveau.PointBarrage != null ? niveau.PointBarrage : socle != null ? socle.PointDeFixation : null;
            Vector2 amont = point != null && eau.TryGetComponent(out MeshFilter mf) ? NiveauRiviere.CalculerDirectionAmont(mf, point.position) : Vector2.up;
            if (!nouveau && niveau.DirectionAmont != new Vector2(0f, 1f)) amont = niveau.DirectionAmont; // reglage existant garde
            Undo.RecordObject(niveau, "Niveau de la riviere");
            niveau.Definir(monde, rendu, point, amont);
            if (niveau.RayonLac <= 0f && eau.TryGetComponent(out MeshFilter mfLac)) niveau.CalibrerLac(mfLac); // lac en amont (reglage existant garde)
            EditorUtility.SetDirty(niveau);

            // L'ancienne baisse de toute l'eau d'un bloc ferait double emploi.
            if (monde != null)
            {
                var so = new SerializedObject(monde);
                SerializedProperty surface = so.FindProperty("surfaceLac");
                if (surface != null && surface.objectReferenceValue == eau.transform) { surface.objectReferenceValue = null; so.ApplyModifiedProperties(); }
            }
            EditorSceneManager.MarkSceneDirty(eau.scene);
            Debug.Log($"[Riviere] Barrage : {(point != null ? point.parent?.name + "/" + point.name : "aucun")}, amont ({amont.x:0.00}, {amont.y:0.00}).");
            return niveau;
        }
    }
}
#endif
