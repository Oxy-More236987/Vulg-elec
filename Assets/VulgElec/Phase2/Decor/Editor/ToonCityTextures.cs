using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VulgElec.Commun;

// Remplace, dans la scene ouverte, les couleurs unies du Toon City Pack (maisons, arbres, usines, objets urbains)
// par des textures AmbientCG teintees de la couleur d'origine.
//
// Le pack colore ses modeles avec une palette (color-palette-2.png) : chaque triangle pointe sur une case de couleur.
// Pour chaque mesh, l'outil :
//   1. lit la couleur de palette de chaque triangle et en deduit une matiere (toit, mur, bois, feuillage, ecorce...),
//      selon le type de modele, la couleur et l'orientation de la face ;
//   2. cree un nouveau mesh (Assets/VulgElec/Phase2/Decor/ToonTextures/Meshes) decoupe en un sous-mesh par (matiere, couleur),
//      avec des UV "boite" en metres pour que les textures aient partout la meme echelle ;
//   3. cree un materiau URP Lit par (matiere, couleur) : texture neutre (gris) x couleur de la palette.
// Les prefabs et les FBX du pack ne sont pas modifies : seuls les renderers de la scene changent (overrides),
// donc les autres scenes qui utilisent le pack gardent leur aspect.
public static class ToonCityTextures
{
    const string DossierPack = "Assets/Loading Games/Toon City Pack/";
    const string CheminPalette = DossierPack + "Textures/color-palette-2.png";
    const string DossierSortie = "Assets/VulgElec/Phase2/Decor/ToonTextures";
    const string DossierTextures = "Assets/VulgElec/Phase2/TexturesSources/AmbientCG/";
    const float MoyenneNeutre = 0.8f; // luminosite moyenne des textures *_Neutre.jpg

    enum Matiere { Uni, Toit, Mur, Bois, Beton, Metal, Feuillage, Ecorce, Roche }
    enum Genre { Batiment, Industriel, Vegetation, Roche, Objet }

    // Naturel : la texture garde sa vraie couleur (pas de teinte de palette), pour le bois de charpente.
    struct Reglage { public string Texture; public float Motif; public float Lissage; public float Metal; public bool Naturel; }

    static readonly Dictionary<Matiere, Reglage> Reglages = new Dictionary<Matiere, Reglage>
    {
        { Matiere.Toit,      new Reglage { Texture = "RoofingTiles006",   Motif = 1.5f, Lissage = 0.30f } },
        { Matiere.Mur,       new Reglage { Texture = "PaintedPlaster017", Motif = 2f,   Lissage = 0.30f } },
        { Matiere.Bois,      new Reglage { Texture = "Wood063",           Motif = 1.5f, Lissage = 0.35f, Naturel = true } },
        { Matiere.Beton,     new Reglage { Texture = "Concrete034",       Motif = 2f,   Lissage = 0.30f } },
        { Matiere.Metal,     new Reglage { Texture = "Metal009",          Motif = 1f,   Lissage = 0.50f, Metal = 0.3f } },
        { Matiere.Feuillage, new Reglage { Texture = "Moss002",           Motif = 1.5f, Lissage = 0.20f } },
        { Matiere.Ecorce,    new Reglage { Texture = "Bark002",           Motif = 1f,   Lissage = 0.20f } },
        { Matiere.Roche,     new Reglage { Texture = "Rock030",           Motif = 2f,   Lissage = 0.25f } },
    };

    [MenuItem("Vulg'elec/Phase 2/Décor/Texturer la scène ouverte")]
    public static void Texturer()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.isDirty)
        {
            EditorUtility.DisplayDialog("Textures Toon City",
                "La scene \"" + scene.name + "\" a des modifications non sauvegardees.\n" +
                "Sauvegarde-la (Ctrl+S) ou annule-les avant de lancer l'outil.", "OK");
            return;
        }

        var palette = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        palette.LoadImage(File.ReadAllBytes(CheminPalette));
        Texture paletteAsset = AssetDatabase.LoadAssetAtPath<Texture>(CheminPalette);

        Directory.CreateDirectory(DossierSortie + "/Meshes");
        Directory.CreateDirectory(DossierSortie + "/Materials");

        var meshesFaits = new Dictionary<Mesh, KeyValuePair<Mesh, Material[]>>();
        int renderers = 0;

        foreach (MeshRenderer mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mr.gameObject.scene != scene) continue;
            MeshFilter mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            string chemin = AssetDatabase.GetAssetPath(mf.sharedMesh);
            if (!chemin.StartsWith(DossierPack + "Models/") || chemin.Contains("/Vehicles/")) continue;

            Material[] mats = mr.sharedMaterials;
            bool utilisePalette = false;
            foreach (Material m in mats) if (m != null && m.mainTexture == paletteAsset) utilisePalette = true;
            if (!utilisePalette) continue;

            if (!meshesFaits.TryGetValue(mf.sharedMesh, out var resultat))
            {
                resultat = Convertir(mf.sharedMesh, mats, mr.transform, GenreDe(chemin), palette, paletteAsset);
                meshesFaits[mf.sharedMesh] = resultat;
            }
            if (resultat.Key == null) continue;

            Undo.RecordObject(mf, "Textures Toon City");
            Undo.RecordObject(mr, "Textures Toon City");
            mf.sharedMesh = resultat.Key;
            mr.sharedMaterials = resultat.Value;
            renderers++;
        }

        Object.DestroyImmediate(palette);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Textures Toon City] " + meshesFaits.Count + " modeles convertis, " + renderers + " objets mis a jour dans " + scene.name + ".");
    }

    // Ordre des sous-meshes tel que chaque materiau hors palette de la source retrouve son index d'origine.
    static int[] OrdreDOrigine(Material[] mats, Material[] origine, Texture paletteAsset)
    {
        var ordre = Enumerable.Range(0, mats.Length).ToArray();
        for (int k = 0; k < origine.Length && k < mats.Length; k++)
        {
            Material o = origine[k];
            if (o == null || o.mainTexture == paletteAsset) continue;
            int j = System.Array.FindIndex(ordre, i => mats[i] == o);
            if (j < 0 || j == k) continue;
            (ordre[j], ordre[k]) = (ordre[k], ordre[j]);
        }
        return ordre;
    }

    // Repare les meshes deja convertis : avant ce correctif, la vitre des maisons n'etait plus au n°1 et
    // Eclairage remplacait un mur ou une poutre par le materiau "fenetre allumee" (blanc vif).
    [MenuItem("Vulg'elec/Phase 2/Décor/Rétablir les matériaux des vitres")]
    public static void ReparerOrdre()
    {
        const string cheminScene = ScenesParcours.Phase2;
        var precedente = EditorSceneManager.GetActiveScene();
        if (precedente.isDirty)
        {
            EditorUtility.DisplayDialog("Textures Toon City", "La scene \"" + precedente.name + "\" a des modifications non sauvegardees.\n" +
                "Sauvegarde-la (Ctrl+S) ou annule-les avant de lancer l'outil.", "OK");
            return;
        }
        string cheminPrecedente = precedente.path;
        var scene = precedente.path == cheminScene ? precedente : EditorSceneManager.OpenScene(cheminScene, OpenSceneMode.Single);
        Texture paletteAsset = AssetDatabase.LoadAssetAtPath<Texture>(CheminPalette);
        var ordres = new Dictionary<Mesh, int[]>();
        int objets = 0;

        foreach (MeshRenderer mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mr.gameObject.scene != scene) continue;
            MeshFilter mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith(DossierSortie + "/Meshes/")) continue;
            MeshRenderer src = PrefabUtility.GetCorrespondingObjectFromSource(mr);
            if (src == null) continue;

            Mesh mesh = mf.sharedMesh;
            Material[] mats = mr.sharedMaterials;
            if (!ordres.TryGetValue(mesh, out int[] ordre))
            {
                // La scene peut avoir remplace la vitre du prefab (ex. maison A avec la vitre de la maison C) :
                // on prend alors le materiau non genere de l'objet.
                Material[] origine = src.sharedMaterials;
                Material horsTextures = mats.FirstOrDefault(x => x != null && !AssetDatabase.GetAssetPath(x).StartsWith(DossierSortie + "/"));
                for (int k = 0; k < origine.Length; k++)
                    if (origine[k] != null && origine[k].mainTexture != paletteAsset && System.Array.IndexOf(mats, origine[k]) < 0)
                        origine[k] = horsTextures;
                ordre = OrdreDOrigine(mats, origine, paletteAsset);
                ordres[mesh] = ordre;
                if (!EstIdentite(ordre))
                {
                    var tris = Enumerable.Range(0, mesh.subMeshCount).Select(s => mesh.GetTriangles(s)).ToArray();
                    for (int s = 0; s < ordre.Length; s++) mesh.SetTriangles(tris[ordre[s]], s, false);
                    EditorUtility.SetDirty(mesh);
                }
            }
            if (EstIdentite(ordre) || mats.Length != ordre.Length) continue;
            Undo.RecordObject(mr, "Textures Toon City");
            mr.sharedMaterials = ordre.Select(i => mats[i]).ToArray();
            objets++;
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Textures Toon City] vitres remises a leur index sur " + objets + " objets (" + ordres.Values.Count(o => !EstIdentite(o)) + " meshes corriges).");
        if (cheminPrecedente != cheminScene && !string.IsNullOrEmpty(cheminPrecedente))
            EditorSceneManager.OpenScene(cheminPrecedente, OpenSceneMode.Single);
    }

    static bool EstIdentite(int[] ordre)
    {
        for (int i = 0; i < ordre.Length; i++) if (ordre[i] != i) return false;
        return true;
    }

    static Genre GenreDe(string chemin)
    {
        string nom = Path.GetFileName(chemin).ToLowerInvariant();
        if (chemin.Contains("/Vegetation/")) return nom.StartsWith("rock") ? Genre.Roche : Genre.Vegetation;
        if (chemin.Contains("/Infrastructure Buildings/") || nom.Contains("power-plant") || nom.Contains("factory")) return Genre.Industriel;
        if (chemin.Contains("/Buildings/")) return Genre.Batiment;
        return Genre.Objet;
    }

    static KeyValuePair<Mesh, Material[]> Convertir(Mesh source, Material[] matsSource, Transform exemple, Genre genre, Texture2D palette, Texture paletteAsset)
    {
        Vector3[] pos = source.vertices;
        Vector3[] nor = source.normals;
        Vector2[] uvPal = source.uv;
        if (pos.Length == 0 || uvPal.Length != pos.Length)
        {
            Debug.LogWarning("[Textures Toon City] Mesh illisible ou sans UV, ignore : " + source.name, source);
            return default;
        }
        bool aNormales = nor.Length == pos.Length;

        // Orientation et echelle de l'objet dans la scene (sans la position) : UV en metres et "haut" du monde.
        Matrix4x4 m = exemple.localToWorldMatrix;
        m.SetColumn(3, new Vector4(0, 0, 0, 1));

        var groupes = new List<string>();
        var matsGroupe = new List<Material>();
        var indicesGroupe = new List<List<int>>();
        var cles = new Dictionary<long, int>();
        var p = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();

        for (int s = 0; s < source.subMeshCount; s++)
        {
            Material matSource = s < matsSource.Length ? matsSource[s] : null;
            bool estPalette = matSource != null && matSource.mainTexture == paletteAsset;
            int[] tri = source.GetTriangles(s);

            for (int t = 0; t < tri.Length; t += 3)
            {
                Vector3 a = m.MultiplyPoint3x4(pos[tri[t]]), b = m.MultiplyPoint3x4(pos[tri[t + 1]]), c = m.MultiplyPoint3x4(pos[tri[t + 2]]);
                Vector3 fn = Vector3.Cross(b - a, c - a);
                if (fn.sqrMagnitude < 1e-12f) fn = Vector3.up;
                fn.Normalize();
                int axe = Mathf.Abs(fn.x) >= Mathf.Abs(fn.y) && Mathf.Abs(fn.x) >= Mathf.Abs(fn.z) ? 0 : (Mathf.Abs(fn.y) >= Mathf.Abs(fn.z) ? 1 : 2);

                string cleGroupe; Material mat;
                if (estPalette)
                {
                    Vector2 uvc = (uvPal[tri[t]] + uvPal[tri[t + 1]] + uvPal[tri[t + 2]]) / 3f;
                    int px = Mathf.Clamp((int)(Mathf.Repeat(uvc.x, 1f) * palette.width), 0, palette.width - 1);
                    int py = Mathf.Clamp((int)(Mathf.Repeat(uvc.y, 1f) * palette.height), 0, palette.height - 1);
                    Color32 couleur = palette.GetPixel(px, py);
                    Matiere matiere = Choisir(genre, couleur, fn);
                    string hex = ColorUtility.ToHtmlStringRGB(couleur);
                    cleGroupe = matiere + "_" + hex;
                    mat = null; // cree plus bas, une seule fois par groupe
                }
                else
                {
                    cleGroupe = "src" + s;
                    mat = matSource;
                }

                int g = groupes.IndexOf(cleGroupe);
                if (g < 0)
                {
                    g = groupes.Count;
                    groupes.Add(cleGroupe);
                    indicesGroupe.Add(new List<int>());
                    matsGroupe.Add(estPalette ? Materiau(cleGroupe) : mat);
                }

                for (int k = 0; k < 3; k++)
                {
                    int i = tri[t + k];
                    long cle = ((long)i * 4 + axe) * 4096 + g;
                    if (!cles.TryGetValue(cle, out int ni))
                    {
                        ni = p.Count;
                        cles[cle] = ni;
                        Vector3 w = m.MultiplyPoint3x4(pos[i]);
                        p.Add(pos[i]);
                        if (aNormales) n.Add(nor[i]);
                        uv.Add(axe == 0 ? new Vector2(w.z, w.y) : axe == 1 ? new Vector2(w.x, w.z) : new Vector2(w.x, w.y));
                    }
                    indicesGroupe[g].Add(ni);
                }
            }
        }

        // Les materiaux hors palette (vitres...) gardent leur index d'origine : des scripts comme Eclairage
        // remplacent "le materiau n°1" pour allumer les fenetres.
        int[] ordre = OrdreDOrigine(matsGroupe.ToArray(), matsSource, paletteAsset);
        matsGroupe = ordre.Select(i => matsGroupe[i]).ToList();
        indicesGroupe = ordre.Select(i => indicesGroupe[i]).ToList();

        var mesh = new Mesh { name = source.name + "_Texture" };
        if (p.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(p);
        if (aNormales) mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = groupes.Count;
        for (int g = 0; g < groupes.Count; g++) mesh.SetTriangles(indicesGroupe[g], g);
        if (!aNormales) mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        string id = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source)).Substring(0, 8);
        string chemin = DossierSortie + "/Meshes/" + Nettoyer(source.name) + "_" + id + ".asset";
        Mesh existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (existant != null) { EditorUtility.CopySerialized(mesh, existant); Object.DestroyImmediate(mesh); mesh = existant; }
        else AssetDatabase.CreateAsset(mesh, chemin);

        return new KeyValuePair<Mesh, Material[]>(mesh, matsGroupe.ToArray());
    }

    static Matiere Choisir(Genre genre, Color32 c32, Vector3 normaleMonde)
    {
        Color c = c32;
        Color.RGBToHSV(c, out float h, out float s, out float v);
        float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
        bool vert = c.g > c.r * 1.1f && c.g > c.b * 1.05f && s > 0.25f;
        float hDeg = h * 360f;
        bool bois = hDeg >= 0f && hDeg <= 40f && s >= 0.2f && s <= 0.65f && v >= 0.35f && v <= 0.9f;
        float ny = normaleMonde.y;

        if (lum < 0.18f) return Matiere.Uni; // vitres, cadres, details sombres : couleur unie
        switch (genre)
        {
            case Genre.Vegetation: return vert ? Matiere.Feuillage : Matiere.Ecorce;
            case Genre.Roche: return vert ? Matiere.Feuillage : Matiere.Roche;
            case Genre.Objet: return bois ? Matiere.Bois : (vert ? Matiere.Uni : Matiere.Metal);
            case Genre.Industriel:
                if (vert) return Matiere.Uni;
                if (ny > 0.2f && ny < 0.95f) return Matiere.Toit;
                return bois ? Matiere.Bois : Matiere.Beton;
            default: // maisons
                if (vert) return Matiere.Feuillage;
                if (ny > 0.2f && ny < 0.95f) return Matiere.Toit;
                if (ny >= 0.95f) return bois ? Matiere.Bois : Matiere.Beton;
                return bois ? Matiere.Bois : Matiere.Mur;
        }
    }

    static Material Materiau(string cleGroupe)
    {
        string chemin = DossierSortie + "/Materials/" + cleGroupe + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        bool nouveau = mat == null;
        if (nouveau) mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = cleGroupe };

        // Les reglages sont reappliques a chaque passage : changer une texture ci-dessus puis relancer l'outil suffit.
        string[] morceaux = cleGroupe.Split('_');
        Matiere matiere = (Matiere)System.Enum.Parse(typeof(Matiere), morceaux[0]);
        ColorUtility.TryParseHtmlString("#" + morceaux[1], out Color couleur);

        if (matiere == Matiere.Uni)
        {
            mat.SetColor("_BaseColor", couleur);
            mat.SetFloat("_Smoothness", 0.3f);
        }
        else
        {
            Reglage r = Reglages[matiere];
            string dossier = DossierTextures + r.Texture + "/" + r.Texture;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture>(dossier + (r.Naturel ? "_Color.jpg" : "_Neutre.jpg")));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture>(dossier + "_NormalGL.jpg"));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTextureScale("_BaseMap", Vector2.one / r.Motif);
            // teinte = couleur de la palette / luminosite moyenne de la texture neutre : la couleur d'origine est conservee
            Color teinte = r.Naturel ? Color.white
                : new Color(Mathf.Min(1f, couleur.r / MoyenneNeutre), Mathf.Min(1f, couleur.g / MoyenneNeutre), Mathf.Min(1f, couleur.b / MoyenneNeutre), 1f);
            mat.SetColor("_BaseColor", teinte);
            mat.SetFloat("_Smoothness", r.Lissage);
            mat.SetFloat("_Metallic", r.Metal);
        }
        mat.enableInstancing = true;
        if (nouveau) AssetDatabase.CreateAsset(mat, chemin);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    static string Nettoyer(string nom)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) nom = nom.Replace(c, '_');
        return nom;
    }
}
