using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Les FBX de Assets/VulgElec/Phase2/EquipementsReseau/Models sortent de Blender sans UV : une texture ne peut pas s'y poser.
// A l'import, on leur calcule des UV "boite" (projection sur le plan le plus face a chaque triangle),
// en metres : 1 unite d'UV = 1 m, donc le Tiling d'un materiau vaut 1 / taille du motif en metres.
// Le calcul est fait a l'import (aucun cout en jeu) et ne touche pas aux meshes qui ont deja des UV.
public class ReseauBoxUV : AssetPostprocessor
{
    const string Dossier = "Assets/VulgElec/Phase2/EquipementsReseau/Models/";

    public override uint GetVersion() => 2;

    void OnPreprocessModel()
    {
        // Unity 6 interdit de lire/modifier un mesh non lisible, meme pendant l'import.
        // Ces modeles sont tres legers : les garder lisibles ne coute presque rien en memoire.
        if (assetPath.StartsWith(Dossier)) ((ModelImporter)assetImporter).isReadable = true;
    }

    void OnPostprocessModel(GameObject racine)
    {
        if (!assetPath.StartsWith(Dossier)) return;
        foreach (MeshFilter mf in racine.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && mf.sharedMesh.uv.Length == 0)
                AjouterUVBoite(mf.sharedMesh);
    }

    static void AjouterUVBoite(Mesh mesh)
    {
        Vector3[] pos = mesh.vertices;
        Vector3[] nor = mesh.normals;
        Color[] col = mesh.colors;
        bool aNormales = nor.Length == pos.Length;
        bool aCouleurs = col.Length == pos.Length;

        // Un sommet partage par des triangles projetes sur des plans differents est duplique,
        // sinon la texture s'etire sur les aretes (cylindres lisses par exemple).
        var nouvelIndex = new Dictionary<long, int>();
        var p = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>();
        var sousMeshes = new List<int[]>();

        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            int[] tri = mesh.GetTriangles(s);
            int[] nouveaux = new int[tri.Length];
            for (int t = 0; t < tri.Length; t += 3)
            {
                Vector3 a = pos[tri[t]], b = pos[tri[t + 1]], d = pos[tri[t + 2]];
                Vector3 fn = Vector3.Cross(b - a, d - a);
                float ax = Mathf.Abs(fn.x), ay = Mathf.Abs(fn.y), az = Mathf.Abs(fn.z);
                int axe = (ax >= ay && ax >= az) ? 0 : (ay >= az ? 1 : 2);

                for (int k = 0; k < 3; k++)
                {
                    int i = tri[t + k];
                    long cle = (long)i * 3 + axe;
                    if (!nouvelIndex.TryGetValue(cle, out int ni))
                    {
                        ni = p.Count;
                        nouvelIndex[cle] = ni;
                        Vector3 v = pos[i];
                        p.Add(v);
                        if (aNormales) n.Add(nor[i]);
                        if (aCouleurs) c.Add(col[i]);
                        uv.Add(axe == 0 ? new Vector2(v.z, v.y) : axe == 1 ? new Vector2(v.x, v.z) : new Vector2(v.x, v.y));
                    }
                    nouveaux[t + k] = ni;
                }
            }
            sousMeshes.Add(nouveaux);
        }

        mesh.Clear();
        if (p.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(p);
        if (aNormales) mesh.SetNormals(n);
        if (aCouleurs) mesh.SetColors(c);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = sousMeshes.Count;
        for (int s = 0; s < sousMeshes.Count; s++) mesh.SetTriangles(sousMeshes[s], s);
        if (!aNormales) mesh.RecalculateNormals();
        mesh.RecalculateTangents(); // necessaires aux normal maps

        mesh.RecalculateBounds();
    }
}
