using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Ambiance visuelle legere (Quest 2) pour la scene ouverte, avec les shaders deja utilises dans
// Phase1_MixEnergetique / Tutoriel_BrancherTelephone (PB06) :
//   - "Olivini/Vegetation au vent" sur le feuillage des arbres et buissons (eclairage par sommet, 1 texture) ;
//   - "Olivini/Lisere fresnel" : bord lumineux sur chaque objet saisissable (composant LisereSaisissable).
// Les materiaux des maisons ne sont pas touches : le feuillage au vent utilise une copie "_Vent" du materiau.
// Relancer l'outil ne duplique rien.
public static class AmbianceChaineElectrique
{
    const string DossierSortie = "Assets/VulgElec/Phase2/Decor/Ambiance";
    const string CheminLisere = DossierSortie + "/M_Lisere.mat";
    const string ShaderVent = "Olivini/Vegetation au vent";
    const string ShaderLisere = "Olivini/Lisere fresnel";

    [MenuItem("Vulg'elec/Phase 2/Décor/Appliquer le vent et les liserés")]
    public static void Appliquer()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.isDirty)
        {
            EditorUtility.DisplayDialog("Ambiance", "La scene \"" + scene.name + "\" a des modifications non sauvegardees.\n" +
                "Sauvegarde-la (Ctrl+S) ou annule-les avant de lancer l'outil.", "OK");
            return;
        }
        if (Shader.Find(ShaderVent) == null || Shader.Find(ShaderLisere) == null)
        {
            EditorUtility.DisplayDialog("Ambiance", "Shaders Olivini introuvables (Assets/VulgElec/Commun/Chambre/Shaders).", "OK");
            return;
        }
        Directory.CreateDirectory(DossierSortie);

        int vegetation = PasserVegetationAuVent(scene);
        int liseres = AjouterLiseres(scene, MateriauLisere());

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Ambiance] " + scene.name + " : vegetation au vent sur " + vegetation + " objets, lisere sur " + liseres + " objets saisissables.");
    }

    static bool EstVegetation(Mesh m)
    {
        if (m == null) return false;
        string n = m.name.ToLowerInvariant();
        return n.Contains("tree-type") || n.Contains("bush-type");
    }

    static int PasserVegetationAuVent(UnityEngine.SceneManagement.Scene scene)
    {
        var copies = new Dictionary<Material, Material>();
        int n = 0;
        foreach (MeshRenderer mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mr.gameObject.scene != scene) continue;
            MeshFilter mf = mr.GetComponent<MeshFilter>();
            if (mf == null || !EstVegetation(mf.sharedMesh)) continue;

            Material[] mats = mr.sharedMaterials;
            bool change = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || !m.name.StartsWith("Feuillage_")) continue;
                if (!copies.TryGetValue(m, out Material vent))
                {
                    vent = MateriauVent(m);
                    copies[m] = vent;
                }
                if (mats[i] != vent) { mats[i] = vent; change = true; }
            }

            // Le batching statique fusionne les maillages : l'origine de l'objet (pied de l'arbre) serait perdue.
            StaticEditorFlags f = GameObjectUtility.GetStaticEditorFlags(mr.gameObject);
            bool statique = (f & StaticEditorFlags.BatchingStatic) != 0;
            if (!change && !statique) continue;

            Undo.RecordObject(mr, "Ambiance");
            mr.sharedMaterials = mats;
            if (statique) GameObjectUtility.SetStaticEditorFlags(mr.gameObject, f & ~StaticEditorFlags.BatchingStatic);
            n++;
        }
        return n;
    }

    static Material MateriauVent(Material source)
    {
        if (source.name.EndsWith("_Vent")) return source;
        string chemin = DossierSortie + "/" + source.name + "_Vent.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        bool nouveau = m == null;
        if (nouveau) m = new Material(Shader.Find(ShaderVent)) { name = source.name + "_Vent" };
        m.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
        m.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
        m.SetColor("_BaseColor", source.GetColor("_BaseColor"));
        m.SetFloat("_Enveloppe", 0.45f);
        m.SetFloat("_AmplitudeVent", 0.06f);   // arbres de 4 a 6 m : mouvement discret, sans inconfort en VR
        m.SetFloat("_VitesseVent", 1.0f);
        m.SetFloat("_EchelleRafales", 10f);
        m.SetFloat("_HauteurRef", 3f);
        m.enableInstancing = true;
        if (nouveau) AssetDatabase.CreateAsset(m, chemin); else EditorUtility.SetDirty(m);
        return m;
    }

    static Material MateriauLisere()
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(CheminLisere);
        if (m != null) return m;
        m = new Material(Shader.Find(ShaderLisere)) { name = "M_Lisere" };
        m.SetColor("_Couleur", new Color(1f, 0.82f, 0.3f, 1f));
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, CheminLisere);
        return m;
    }

    static int AjouterLiseres(UnityEngine.SceneManagement.Scene scene, Material lisere)
    {
        int n = 0;
        foreach (XRGrabInteractable g in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (g.gameObject.scene != scene) continue;
            var l = g.GetComponent<Olivini.LisereSaisissable>();
            if (l == null) l = Undo.AddComponent<Olivini.LisereSaisissable>(g.gameObject);
            else Undo.RecordObject(l, "Ambiance");
            l.MateriauLisere = lisere;
            EditorUtility.SetDirty(l);
            n++;
        }
        return n;
    }
}
