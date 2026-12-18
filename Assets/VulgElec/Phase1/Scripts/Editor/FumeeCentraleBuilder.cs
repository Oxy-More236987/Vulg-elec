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
    /// Petite fumee blanche continue au-dessus des cheminees de la centrale nucleaire, sans asset externe :
    /// la texture (4 volutes) est generee par bruit de Perlin, le mouvement par un ParticleSystem par cheminee.
    /// La colonne de fumee a exactement la largeur de la cheminee (taille des volutes = diametre, ni vent ni turbulence),
    /// et suit l'echelle de la centrale (scaling Hierarchy : agrandir la centrale agrandit la fumee).
    /// Les emetteurs PH_Fumee_Tour_N sont enfants de Centrale_Nucleaire : la fumee suit la source quand on la saisit.
    /// Premiere execution : les sommets des tours sont detectes dans le maillage. Ensuite les positions des emetteurs
    /// existants sont conservees : deplacer un emetteur a la main puis relancer l'outil garde la correction.
    /// Menu : Vulg'elec > Phase 1 > Fumee de la centrale nucleaire.
    /// </summary>
    public static class FumeeCentraleBuilder
    {
        const string NomCentrale = "Centrale_Nucleaire";
        const string PrefixeEmetteur = "PH_Fumee_Tour_";
        const string CheminTexture = Phase1SceneBuilder.DossierMateriaux + "/PH_T_Fumee.png";
        const string CheminMateriau = Phase1SceneBuilder.DossierMateriaux + "/PH_M_FumeeVapeur.mat";
        /// <summary>
        /// Taille d'une volute / diametre de la cheminee. Les bords de la texture sont transparents (la volute visible
        /// occupe ~75 % du carre) : 1,3 donne une colonne de fumee aussi large que l'ouverture (verifie sur capture).
        /// </summary>
        const float FacteurLargeur = 1.3f;
        /// <summary>Rayon du cercle d'emission / rayon de la cheminee (sert aussi a relire le rayon d'un emetteur existant).</summary>
        const float PartRayon = 0.05f;

        [MenuItem("Vulg'elec/Phase 1/Fumee de la centrale nucleaire")]
        public static void Menu()
        {
            if (SceneManager.GetActiveScene().path != Phase1SceneBuilder.CheminScene)
            {
                if (!EditorUtility.DisplayDialog("Fumee", "Ouvrir « Phase1_MixEnergetique » et y ajouter la fumee de la centrale ?", "Oui", "Annuler")) return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(Phase1SceneBuilder.CheminScene, OpenSceneMode.Single);
            }
            Construire();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[Fumee] Terminee. Sauvegarde la scene (Ctrl+S).");
        }

        /// <summary>Point d'entree en ligne de commande (-executeMethod) : ouvre, ajoute la fumee et sauvegarde la scene.</summary>
        public static void ConstruireEnBatch()
        {
            var scene = EditorSceneManager.OpenScene(Phase1SceneBuilder.CheminScene, OpenSceneMode.Single);
            Construire();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Fumee] Terminee et scene sauvegardee.");
        }

        public static void Construire()
        {
            if (!AssetDatabase.IsValidFolder(Phase1SceneBuilder.DossierMateriaux))
                throw new System.Exception("[Fumee] Dossier " + Phase1SceneBuilder.DossierMateriaux + " absent : lance d'abord Vulg'elec > Phase 1 > Integrer la phase 1 dans la scene.");
            GameObject centrale = GameObject.Find(NomCentrale);
            if (centrale == null) throw new System.Exception("[Fumee] Source introuvable dans la scene : " + NomCentrale);
            Material mat = Materiau();

            // Ouvertures : celles des emetteurs deja places (eventuellement corriges a la main), sinon detection.
            var ouvertures = new List<(Vector3 centre, float rayon)>();
            var anciens = new List<GameObject>();
            foreach (Transform t in centrale.transform)
                if (t.name.StartsWith(PrefixeEmetteur)) anciens.Add(t.gameObject);
            foreach (GameObject go in anciens)
            {
                var ps = go.GetComponent<ParticleSystem>();
                float rayon = ps != null ? ps.shape.radius * go.transform.lossyScale.x / PartRayon : 0f;
                if (rayon > 0f) ouvertures.Add((go.transform.position, rayon));
                Object.DestroyImmediate(go);
            }
            if (ouvertures.Count == 0) ouvertures = DetecterOuvertures(centrale);

            for (int i = 0; i < ouvertures.Count; i++)
            {
                CreerEmetteur(centrale.transform, PrefixeEmetteur + (i + 1), ouvertures[i].centre, ouvertures[i].rayon, mat);
                Debug.Log($"[Fumee] {PrefixeEmetteur}{i + 1} : position {ouvertures[i].centre.ToString("F3")}, rayon {ouvertures[i].rayon:F4} m");
            }
        }

        // ================================================================== detection des tours

        /// <summary>
        /// Sommets des tours : sommets du maillage proches du point le plus haut, regroupes par proximite horizontale.
        /// Chaque groupe assez large (bord d'une tour, pas une antenne) donne une ouverture : centre et rayon.
        /// </summary>
        static List<(Vector3 centre, float rayon)> DetecterOuvertures(GameObject centrale)
        {
            var points = new List<Vector3>();
            foreach (MeshFilter mf in centrale.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                foreach (Vector3 v in mf.sharedMesh.vertices) points.Add(mf.transform.TransformPoint(v));
            }
            var resultat = new List<(Vector3 centre, float rayon)>();
            if (points.Count == 0) throw new System.Exception("[Fumee] Aucun maillage sous " + centrale.name);

            var b = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 p in points) b.Encapsulate(p);
            float empreinte = Mathf.Max(b.size.x, b.size.z);
            float bande = b.max.y - 0.05f * b.size.y;
            float lien = 0.06f * empreinte;

            List<Vector3> haut = points.Where(p => p.y >= bande).ToList();
            if (haut.Count > 4000) haut = haut.Where((p, i) => i % (haut.Count / 4000 + 1) == 0).ToList();

            // Regroupement simple (union-find) des points proches dans le plan horizontal.
            int n = haut.Count;
            var parent = Enumerable.Range(0, n).ToArray();
            int Racine(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                float dx = haut[i].x - haut[j].x, dz = haut[i].z - haut[j].z;
                if (dx * dx + dz * dz < lien * lien) parent[Racine(i)] = Racine(j);
            }

            foreach (var groupe in Enumerable.Range(0, n).GroupBy(Racine))
            {
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue, maxY = float.MinValue;
                foreach (int i in groupe)
                {
                    Vector3 p = haut[i];
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
                    maxY = Mathf.Max(maxY, p.y);
                }
                float rayon = 0.5f * Mathf.Max(maxX - minX, maxZ - minZ);
                resultat.Add((new Vector3((minX + maxX) * 0.5f, maxY, (minZ + maxZ) * 0.5f), rayon));
            }

            float plusLarge = resultat.Count > 0 ? resultat.Max(o => o.rayon) : 0f;
            resultat = resultat.Where(o => o.rayon > 0f && o.rayon >= 0.4f * plusLarge).OrderBy(o => o.centre.x).ToList();
            if (resultat.Count == 0)
            {
                Debug.LogWarning("[Fumee] Aucune tour detectee : un emetteur au sommet de la centrale. Deplace-le a la main puis relance l'outil.");
                resultat.Add((new Vector3(b.center.x, b.max.y, b.center.z), 0.08f * empreinte));
            }
            return resultat;
        }

        // ================================================================== emetteur

        static void CreerEmetteur(Transform centrale, string nom, Vector3 centre, float rayon, Material mat)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(centrale, false);
            go.transform.position = centre;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward); // le cone emet selon +Z local
            go.transform.localScale = Vector3.one;

            // Reglages exprimes dans l'echelle de la centrale (scaling Hierarchy) : la fumee suit la taille de l'objet.
            float r = rayon / centrale.lossyScale.x;   // rayon de la cheminee, en unites locales
            float diametre = 2f * r;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 3f;
            main.loop = true;
            main.prewarm = true;                       // fumee deja presente au chargement de la scene
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 2.8f);
            main.startSpeed = diametre;                // petite fumee : monte d'environ 2,5 diametres avant de disparaitre
            main.startSize = FacteurLargeur * diametre; // colonne aussi large que la cheminee
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 28;                    // 8/s x 2,8 s : peu de pixels transparents pour le Quest 2

            var emission = ps.emission;
            emission.rateOverTime = 8f;

            // Emission sur l'axe de la cheminee, tout droit vers le haut : la colonne ne s'elargit pas.
            var forme = ps.shape;
            forme.enabled = true;
            forme.shapeType = ParticleSystemShapeType.Cone;
            forme.angle = 0f;
            forme.radius = PartRayon * r;
            forme.radiusThickness = 1f;

            // Rotation lente des volutes : la fumee vit sans changer de largeur.
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

            // Apparait a la sortie de la cheminee, puis s'estompe en montant.
            var couleur = ps.colorOverLifetime;
            couleur.enabled = true;
            var degrade = new Gradient();
            degrade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.91f, 0.93f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            couleur.color = new ParticleSystem.MinMaxGradient(degrade);

            // 4 volutes dans la texture : chaque particule en tire une au hasard, sans animation.
            var feuille = ps.textureSheetAnimation;
            feuille.enabled = true;
            feuille.mode = ParticleSystemAnimationMode.Grid;
            feuille.numTilesX = 2;
            feuille.numTilesY = 2;
            feuille.animation = ParticleSystemAnimationType.WholeSheet;
            feuille.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            feuille.cycleCount = 1;

            var rendu = go.GetComponent<ParticleSystemRenderer>();
            rendu.sharedMaterial = mat;
            rendu.renderMode = ParticleSystemRenderMode.Billboard;
            rendu.sortMode = ParticleSystemSortMode.Distance;
            rendu.shadowCastingMode = ShadowCastingMode.Off;
            rendu.receiveShadows = false;
            rendu.lightProbeUsage = LightProbeUsage.Off;
            rendu.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // ================================================================== materiau et texture procedurale

        static Material Materiau()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Texture2D tex = Texture();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriau);
            if (mat == null)
            {
                mat = new Material(s) { name = "PH_M_FumeeVapeur" };
                AssetDatabase.CreateAsset(mat, CheminMateriau);
            }
            else mat.shader = s;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);                // alpha
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // Meme file que le voile de nuit, mais plus loin de la camera : dessinee avant lui, la vapeur s'assombrit la nuit.
            mat.renderQueue = Phase1SceneBuilder.FileVoile;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Planche 2 x 2 de volutes : chaque volute est une union de bosses douces (silhouette en chou-fleur),
        /// detaillee par un bruit de Perlin fractal et un peu plus claire sur le dessus. Generee une seule fois.
        /// </summary>
        static Texture2D Texture()
        {
            var existante = AssetDatabase.LoadAssetAtPath<Texture2D>(CheminTexture);
            if (existante != null) return existante;

            const int tuile = 128, n = tuile * 2;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var alea = new System.Random(7);
            float Alea() => (float)alea.NextDouble();

            for (int k = 0; k < 4; k++)
            {
                var bosses = new Vector3[5]; // x, y : centre ; z : rayon
                for (int i = 0; i < bosses.Length; i++)
                {
                    float a = Alea() * 2f * Mathf.PI, d = i == 0 ? 0f : 0.15f + Alea() * 0.2f;
                    bosses[i] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.32f + Alea() * 0.18f);
                }
                float ox = 50f + k * 17.3f, oy = 50f + k * 5.1f;
                int x0 = (k % 2) * tuile, y0 = (k / 2) * tuile;

                for (int y = 0; y < tuile; y++)
                for (int x = 0; x < tuile; x++)
                {
                    float u = (x + 0.5f) / tuile * 2f - 1f, v = (y + 0.5f) / tuile * 2f - 1f;
                    float densite = 0f;
                    foreach (Vector3 bo in bosses)
                    {
                        float d = Mathf.Sqrt((u - bo.x) * (u - bo.x) + (v - bo.y) * (v - bo.y)) / bo.z;
                        float c = Mathf.Clamp01(1f - d);
                        densite += c * c;
                    }
                    float detail = Fbm(u * 2.5f + ox, v * 2.5f + oy);
                    float bord = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) * 6f); // aucun pixel au bord de la tuile
                    float alpha = Mathf.Clamp01(densite * 1.6f) * (0.45f + 0.55f * detail) * bord;
                    float clair = 0.8f + 0.2f * Mathf.Clamp01(0.5f + 0.5f * v + (detail - 0.5f) * 0.6f);
                    t.SetPixel(x0 + x, y0 + y, new Color(clair, clair, clair, alpha));
                }
            }

            System.IO.File.WriteAllBytes(CheminTexture, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(CheminTexture);
            var imp = (TextureImporter)AssetImporter.GetAtPath(CheminTexture);
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(CheminTexture);
        }

        static float Fbm(float x, float y)
        {
            float somme = 0f, amplitude = 1f, total = 0f;
            for (int o = 0; o < 4; o++)
            {
                somme += Mathf.PerlinNoise(x, y) * amplitude;
                total += amplitude;
                x *= 2f; y *= 2f; amplitude *= 0.5f;
            }
            return somme / total;
        }
    }
}
#endif
