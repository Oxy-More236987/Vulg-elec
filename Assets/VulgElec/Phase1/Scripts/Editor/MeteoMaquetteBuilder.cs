#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>
    /// Meteo visible au-dessus de la maquette de « Phase1_MixEnergetique » : cree (ou met a jour) PH_MeteoMaquette sous la racine
    /// de la phase 1, avec ses modules nuages / pluie / vent, la calibre sur la maquette (Maquette_Root / Maquette) et la
    /// raccorde a Phase1World. Remplace l'ancienne pluie PH_Pluie (non bornee, sans vent). Idempotent ; les reglages
    /// deja faits dans l'Inspector sont conserves (seules les references manquantes sont renseignees).
    /// </summary>
    public static class MeteoMaquetteBuilder
    {
        const string NomRacinePhase1 = "Phase1_MixEnergetique";
        const string NomMeteo = "PH_MeteoMaquette";
        const string NomMaquette = "Maquette_Root";
        const string NomSurface = "Maquette";
        static string CheminMaillage => Phase1SceneBuilder.DossierMateriaux + "/PH_Mesh_BouffeeNuage.asset";
        static string CheminMatNuage => Phase1SceneBuilder.DossierMateriaux + "/PH_M_NuageMaquette.mat";
        static string CheminMatVent => Phase1SceneBuilder.DossierMateriaux + "/PH_M_VentTrait.mat";
        static string CheminMatPluie => Phase1SceneBuilder.DossierMateriaux + "/PH_M_Pluie.mat";

        [MenuItem("Vulg'elec/Phase 1/Meteo au-dessus de la maquette")]
        public static void Menu()
        {
            if (SceneManager.GetActiveScene().path != Phase1SceneBuilder.CheminScene)
            {
                if (!EditorUtility.DisplayDialog("Meteo", "Ouvrir « Phase1_MixEnergetique » et y ajouter la meteo de la maquette ?", "Oui", "Annuler")) return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(Phase1SceneBuilder.CheminScene, OpenSceneMode.Single);
            }
            if (ConstruireDansScene() != null)
            {
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                Debug.Log("[Meteo] Meteo de la maquette en place. Sauvegarde la scene (Ctrl+S).");
            }
        }

        public static void ConstruireEnBatch()
        {
            Scene scene = EditorSceneManager.OpenScene(Phase1SceneBuilder.CheminScene, OpenSceneMode.Single);
            if (ConstruireDansScene() == null) return;
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        static MeteoMaquette ConstruireDansScene()
        {
            GameObject racine = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == NomRacinePhase1);
            Phase1World monde = racine != null ? racine.GetComponentInChildren<Phase1World>(true) : null;
            if (racine == null || monde == null)
            {
                Debug.LogError("[Meteo] Racine de la phase 1 ou Phase1World introuvable : integrer d'abord la phase 1.");
                return null;
            }
            return Construire(racine.transform, monde);
        }

        /// <summary>Cree ou met a jour la meteo sous « parent » et la raccorde a « monde » (aussi appele par Phase1SceneBuilder).</summary>
        public static MeteoMaquette Construire(Transform parent, Phase1World monde)
        {
            Mesh forme = MaillageBouffee();
            Material matNuage = MateriauNuage();
            Material matVent = MateriauVent();
            Material matPluie = AssetDatabase.LoadAssetAtPath<Material>(CheminMatPluie);

            // Ancienne pluie (un bloc fixe, sans vent ni bornage) : remplacee par le module Pluie.
            Transform ancienne = parent.Find("PH_Pluie");
            if (ancienne != null) Object.DestroyImmediate(ancienne.gameObject);
            var soMonde = new SerializedObject(monde);
            soMonde.FindProperty("pluie").objectReferenceValue = null;
            soMonde.ApplyModifiedPropertiesWithoutUndo();

            Transform t = parent.Find(NomMeteo);
            if (t == null)
            {
                t = new GameObject(NomMeteo).transform;
                t.SetParent(parent, false);
            }
            GameObject go = t.gameObject;
            if (!go.TryGetComponent(out MeteoMaquette meteo)) meteo = go.AddComponent<MeteoMaquette>();
            if (!go.TryGetComponent(out MeteoScenarioPhase1 lien)) lien = go.AddComponent<MeteoScenarioPhase1>();
            Renseigner(lien, "monde", monde);

            // Maquette de reference : Maquette_Root (scene) et son relief « Maquette » pour l'emprise.
            GameObject maquette = parent.gameObject.scene.GetRootGameObjects().FirstOrDefault(g => g.name == NomMaquette);
            if (maquette == null) Debug.LogError($"[Meteo] « {NomMaquette} » introuvable : renseigner « Maquette » et « Surface reference » a la main, puis « Calibrer ».");
            else
            {
                Transform surface = maquette.transform.Find(NomSurface);
                var so = new SerializedObject(meteo);
                if (so.FindProperty("maquette").objectReferenceValue == null) so.FindProperty("maquette").objectReferenceValue = maquette.transform;
                if (so.FindProperty("surfaceReference").objectReferenceValue == null && surface != null)
                    so.FindProperty("surfaceReference").objectReferenceValue = surface.GetComponent<Renderer>();
                so.ApplyModifiedPropertiesWithoutUndo();
                meteo.Calibrer();
            }

            var nuages = Module<NuagesMaquette>(t, "Nuages", false);
            Renseigner(nuages, "forme", forme);
            Renseigner(nuages, "materiau", matNuage);

            var pluie = Module<PluieMaquette>(t, "Pluie", true);
            Renseigner(pluie, "materiau", matPluie);
            pluie.Configurer();

            var vent = Module<VentMaquette>(t, "Vent", true);
            Renseigner(vent, "materiau", matVent);
            vent.Configurer();

            foreach (ParticleSystem ps in t.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            EditorUtility.SetDirty(go);
            Debug.Log($"[Meteo] {NomMeteo} : emprise {meteo.Empreinte.x:0.00} x {meteo.Empreinte.y:0.00} m, relief {meteo.Relief:0.00} m, " +
                      $"repere a {t.position}, raccorde a {monde.name}.");
            return meteo;
        }

        static T Module<T>(Transform parent, string nom, bool particules) where T : Component
        {
            Transform t = parent.Find(nom);
            if (t == null)
            {
                t = new GameObject(nom).transform;
                t.SetParent(parent, false);
            }
            if (particules && !t.TryGetComponent(out ParticleSystem _))
            {
                ParticleSystem ps = t.gameObject.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            return t.TryGetComponent(out T existant) ? existant : t.gameObject.AddComponent<T>();
        }

        /// <summary>Renseigne une reference seulement si elle est vide (les choix faits dans l'Inspector sont gardes).</summary>
        static void Renseigner(Object cible, string champ, Object valeur)
        {
            var so = new SerializedObject(cible);
            SerializedProperty p = so.FindProperty(champ);
            if (p.objectReferenceValue == null) p.objectReferenceValue = valeur;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ assets

        /// <summary>Icosaedre subdivise une fois, a facettes (80 triangles) : bouffee de nuage low-poly, peu couteuse.</summary>
        static Mesh MaillageBouffee()
        {
            var existant = AssetDatabase.LoadAssetAtPath<Mesh>(CheminMaillage);
            if (existant != null) return existant;

            float p = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
            };
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var tris = new List<Vector3>();
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 a = v[f[i]].normalized, b = v[f[i + 1]].normalized, c = v[f[i + 2]].normalized;
                Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                tris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            var sommets = tris.Select(x => x * 0.5f).ToArray(); // diametre 1
            var indices = Enumerable.Range(0, sommets.Length).ToArray();
            // Triangles orientes vers l'exterieur (ordre horaire vu de l'exterieur pour Unity).
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 n = Vector3.Cross(sommets[i + 1] - sommets[i], sommets[i + 2] - sommets[i]);
                if (Vector3.Dot(n, sommets[i]) > 0f) (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
            }
            var m = new Mesh { name = "PH_Mesh_BouffeeNuage", vertices = sommets, triangles = indices };
            m.RecalculateNormals();   // sommets non partages : facettes nettes
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, CheminMaillage);
            return m;
        }

        /// <summary>Nuages opaques eclaires (Simple Lit), sans ombre, avec une emission legere pour garder des dessous clairs.</summary>
        static Material MateriauNuage()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(CheminMatNuage);
            if (m != null) return m;
            Shader s = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(s) { name = "PH_M_NuageMaquette" };
            m.SetColor("_BaseColor", new Color(0.97f, 0.97f, 1f));
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.32f, 0.34f, 0.38f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, CheminMatNuage);
            return m;
        }

        /// <summary>Traits de vent : particules non eclairees, transparentes, blanches et discretes.</summary>
        static Material MateriauVent()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(CheminMatVent);
            if (m != null) return m;
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            m = new Material(s) { name = "PH_M_VentTrait" };
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.45f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            AssetDatabase.CreateAsset(m, CheminMatVent);
            return m;
        }
    }
}
#endif
