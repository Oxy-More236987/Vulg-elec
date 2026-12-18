// PB06 - Ambiance visuelle legere pour le Quest 2 (premier lot)
// Outil d'editeur : fait EXACTEMENT les memes ajouts dans "Phase1_MixEnergetique" et "Tutoriel_BrancherTelephone" (et UNIQUEMENT elles).
// Menus :
//   Olivini > PB06 - Appliquer l'ambiance visuelle      (a lancer une fois dans chaque scene, puis Ctrl+S)
//   Olivini > PB06 - Precalculer la lumiere             (lightmaps + Light Probes + Reflection Probe, quelques minutes)
//   Olivini > PB06 - Palette (peindre la selection)     (fenetre : donne une couleur de la palette aux objets choisis)
// Tout passe par l'Undo (Ctrl+Z) ; la scene n'est jamais sauvegardee par l'outil.
//
// Ce que fait "Appliquer" :
//   1. Lumiere de la lampe : une Point Light "Baked" (precalculee, cout nul en jeu) dans l'abat-jour de
//      StandingLamp_01, et un abat-jour qui brille doucement (materiau copie, l'original n'est pas touche).
//   2. Le soleil (lumiere directionnelle) passe en "Realtime" : la phase 1 fait varier son intensite
//      (jour / nuit), il ne doit donc pas etre fige dans les lightmaps. C'est la seule ombre temps reel.
//   3. Chambre : les meubles fixes deviennent "Contribute GI" (ils recoivent les lightmaps et les ombres douces
//      de la lampe). Tout ce qui bouge (objets saisissables, Rigidbody, animes) et le verre restent dynamiques
//      et sont eclaires par les Light Probes.
//   4. Light Probes (grille dans la chambre + couronne dans le jardin) et une Reflection Probe precalculee
//      de 128 px dans la chambre : le telephone, les vitres et le metal refletent la piece.
//   5. Reglages de precalcul communs aux deux scenes (Assets/VulgElec/Commun/Chambre/Reglages/LS_Olivini_Quest.lighting) :
//      lightmaps 1024 px max compressees, non directionnelles, occlusion ambiante precalculee (gratuite en jeu).
//   6. Vegetation au vent : la haie, les arbustes et les massifs passent au shader "Olivini/Vegetation au vent".
//   7. Lisere fresnel : un composant LisereSaisissable sur chaque XRGrabInteractable.
//   8. Palette partagee (Assets/VulgElec/Commun/Chambre/Reglages/PaletteOlivini.asset) : couleurs de la lampe, du lisere, du bois.
// Pas de bloom, pas de SSAO, pas de lumiere temps reel en plus : rien d'ajoute au cout par image, sauf
// un draw call additif par objet saisissable.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VulgElec.Commun;

namespace Olivini.EditorTools
{
    public static class AmbianceChambre
    {
        static readonly string[] ScenesAutorisees = { ScenesParcours.NomPhase1, ScenesParcours.NomTutoriel };
        const string NomChambre = "Chambre_Greybox";
        const string NomJardin = "Exterieur_Jardin";
        const string NomLampe = "StandingLamp_01";
        const string CheminLampe = "Interior/Misc/StandingLamp_01";
        const string NomAbatJour = "Cover_01";
        const string NomRacine = "Ambiance_PB06";

        const string DossierShaders = "Assets/VulgElec/Commun/Chambre/Shaders";
        const string DossierMat = "Assets/VulgElec/Commun/Chambre/Materials/Ambiance";
        const string DossierTex = "Assets/VulgElec/Commun/Chambre/Textures/Ambiance";
        const string DossierReglages = "Assets/VulgElec/Commun/Chambre/Reglages";
        const string CheminPalette = DossierReglages + "/PaletteOlivini.asset";
        const string CheminLighting = DossierReglages + "/LS_Olivini_Quest.lighting";
        const string CheminTexPalette = DossierTex + "/T_Palette.png";
        const string CheminMatPalette = DossierMat + "/M_Palette.mat";
        const string CheminMatLisere = DossierMat + "/M_Lisere.mat";
        const string CheminMatAbatJour = DossierMat + "/M_Lampe_AbatJour.mat";
        const string CheminFeuillage = "Assets/VulgElec/Commun/Chambre/Materials/Jardin/M_Jardin_Feuillage.mat";
        const string CheminMassif = "Assets/VulgElec/Commun/Chambre/Materials/Jardin/M_Jardin_Massif.mat";
        const string CheminBois = "Assets/VulgElec/Commun/Chambre/Materials/Jardin/M_Jardin_Bois.mat";
        const string ShaderVent = "Olivini/Vegetation au vent";
        const string ShaderLisere = "Olivini/Lisere fresnel";

        // ------------------------------------------------------------------ menu principal
        [MenuItem("Vulg'elec/Chambre/Appliquer l’ambiance visuelle")]
        static void Appliquer() => AppliquerScene(true);

        // interactif = false : aucune fenetre (utilise par PB06 - Tout faire, qui enchaine les deux scenes)
        internal static bool AppliquerScene(bool interactif)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!VerifierScene(scene, interactif)) return false;

            GameObject chambre = GameObject.Find(NomChambre);
            if (chambre == null)
            {
                Message(interactif, "Objet \"" + NomChambre + "\" introuvable dans la scene.");
                return false;
            }
            if (!MesurerChambre(chambre, out Bounds murs))
            {
                Message(interactif, "Impossible de mesurer les murs de la chambre (aucun rendu sous " + NomChambre + "/Exterior).");
                return false;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("PB06 Ambiance visuelle");
            int groupe = Undo.GetCurrentGroup();

            CreerDossiers();
            PaletteOlivini palette = ChargerPalette();
            MateriauPalette(palette);
            Material matLisere = MateriauLisere(palette);
            AppliquerPaletteAuxMateriaux(palette);
            int vegetation = PasserVegetationAuVent();

            // Racine de tous les objets ajoutes (reconstruite a chaque fois)
            GameObject ancien = GameObject.Find(NomRacine);
            if (ancien != null) Undo.DestroyObjectImmediate(ancien);
            GameObject racine = new GameObject(NomRacine);
            Undo.RegisterCreatedObjectUndo(racine, "PB06 Ambiance visuelle");

            // Interieur de la piece : les murs mesures, moins leur epaisseur
            Bounds piece = murs;
            piece.Expand(new Vector3(-0.3f, 0f, -0.3f));
            float sol = murs.min.y;
            float plafond = Mathf.Max(sol + 2.2f, murs.max.y - 0.15f);

            string lampe = AjouterLumiereLampe(chambre, racine.transform, palette, piece);
            int soleils = SoleilEnTempsReel();
            ReglerStatiques(chambre, out int gi, out int exclus);
            AjouterLightProbes(racine.transform, piece, sol, plafond);
            AjouterReflectionProbe(racine.transform, piece, sol, plafond);
            int lisere = AjouterLiseres(matLisere);

            LightingSettings reglages = ReglagesPrecalcul();
            Lightmapping.lightingSettings = reglages;

            Undo.CollapseUndoOperations(groupe);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = racine;

            string resume =
                "Ambiance ajoutee dans \"" + scene.name + "\" :\n" +
                "- lampe : " + lampe + "\n" +
                "- soleil passe en Realtime : " + soleils + " lumiere(s)\n" +
                "- chambre : " + gi + " objets en lightmaps, " + exclus + " laisses dynamiques (Light Probes)\n" +
                "- vegetation au vent : " + vegetation + " objets\n" +
                "- lisere : " + lisere + " objets saisissables\n\n" +
                "Il reste a precalculer la lumiere (quelques minutes), puis Ctrl+S.\nLancer le precalcul maintenant ?";
            Debug.Log("[PB06] " + resume.Replace("\n", " "));
            if (interactif && EditorUtility.DisplayDialog("PB06", resume, "Precalculer", "Plus tard"))
                Precalculer();
            return true;
        }

        static void Message(bool interactif, string texte)
        {
            if (interactif) EditorUtility.DisplayDialog("PB06", texte, "OK");
            else Debug.LogError("[PB06] " + texte);
        }

        [MenuItem("Vulg'elec/Chambre/Précalculer la lumière")]
        static void Precalculer()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!VerifierScene(scene)) return;
            if (Lightmapping.isRunning) { Debug.Log("[PB06] Un precalcul est deja en cours."); return; }
            LightingSettings reglages = AssetDatabase.LoadAssetAtPath<LightingSettings>(CheminLighting);
            if (reglages != null) Lightmapping.lightingSettings = reglages;
            Lightmapping.bakeCompleted -= FinPrecalcul;
            Lightmapping.bakeCompleted += FinPrecalcul;
            if (Lightmapping.BakeAsync())
                Debug.Log("[PB06] Precalcul de la lumiere lance pour \"" + scene.name + "\" (barre de progression en bas a droite).");
        }

        static void FinPrecalcul()
        {
            Lightmapping.bakeCompleted -= FinPrecalcul;
            Debug.Log("[PB06] Precalcul termine. Sauvegarde la scene (Ctrl+S) pour garder les lightmaps.");
        }

        // ------------------------------------------------------------------ 1. lampe
        static string AjouterLumiereLampe(GameObject chambre, Transform racine, PaletteOlivini palette, Bounds piece)
        {
            // La lampe voulue : Chambre_Greybox > Interior > Misc > StandingLamp_01 (sinon, la premiere trouvee)
            Transform lampe = chambre.transform.Find(CheminLampe);
            if (lampe == null) lampe = Chercher(chambre.transform, NomLampe);
            Renderer abatJour = null;
            if (lampe != null)
            {
                Transform t = Chercher(lampe, NomAbatJour);
                if (t != null) abatJour = t.GetComponent<Renderer>();
            }

            Vector3 pos;
            string info;
            if (abatJour != null)
            {
                Bounds b = abatJour.bounds;
                pos = b.center - new Vector3(0f, b.extents.y * 0.3f, 0f);
                info = "dans l'abat-jour de " + NomChambre + "/" + CheminLampe;
                AbatJourLumineux(abatJour, palette);
            }
            else if (lampe != null)
            {
                pos = lampe.position + Vector3.up * 1.45f;
                info = NomLampe + " trouvee, mais pas son abat-jour : lumiere posee a 1,45 m";
            }
            else
            {
                pos = new Vector3(piece.center.x, piece.min.y + 2.2f, piece.center.z);
                info = NomLampe + " introuvable : lumiere posee au plafond, au centre";
            }

            GameObject go = new GameObject("Lumiere_Lampe");
            Undo.RegisterCreatedObjectUndo(go, "PB06 Lumiere lampe");
            go.transform.SetParent(racine, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.lightmapBakeType = LightmapBakeType.Baked;  // precalculee : aucun cout en jeu
            l.color = palette.Couleur("Lampe", new Color(1f, 0.8f, 0.58f));
            l.intensity = 2.2f;
            l.range = Mathf.Max(5f, piece.size.magnitude * 0.6f);
            l.bounceIntensity = 1.3f;                     // lumiere renvoyee par les murs : piece chaleureuse
            l.shadows = LightShadows.Soft;                // ombres douces, precalculees elles aussi
            l.shadowRadius = 0.12f;
            return info;
        }

        static void AbatJourLumineux(Renderer abatJour, PaletteOlivini palette)
        {
            Material source = abatJour.sharedMaterial;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CheminMatAbatJour);
            if (mat == null)
            {
                if (source == null) return;
                mat = new Material(source) { name = "M_Lampe_AbatJour" };
                AssetDatabase.CreateAsset(mat, CheminMatAbatJour);
            }
            Color c = palette.Couleur("Abat-jour", new Color(1f, 0.86f, 0.66f));
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", c * 1.2f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(mat);
            if (abatJour.sharedMaterial != mat)
            {
                Undo.RecordObject(abatJour, "PB06 Abat-jour");
                abatJour.sharedMaterial = mat;
            }
        }

        // ------------------------------------------------------------------ 2. soleil
        static int SoleilEnTempsReel()
        {
            int n = 0;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional || l.lightmapBakeType == LightmapBakeType.Realtime) continue;
                Undo.RecordObject(l, "PB06 Soleil temps reel");
                l.lightmapBakeType = LightmapBakeType.Realtime;
                n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ 3. drapeaux statiques
        static void ReglerStatiques(GameObject chambre, out int gi, out int exclus)
        {
            gi = 0; exclus = 0;
            foreach (MeshRenderer r in chambre.GetComponentsInChildren<MeshRenderer>(true))
            {
                GameObject g = r.gameObject;
                StaticEditorFlags f = GameObjectUtility.GetStaticEditorFlags(g);
                bool fixe = EstFixe(r, chambre.transform);
                StaticEditorFlags voulu = fixe
                    ? f | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic
                    : f & ~StaticEditorFlags.ContributeGI;
                if (fixe) gi++; else exclus++;
                if (voulu != f)
                {
                    Undo.RecordObject(g, "PB06 Statiques");
                    GameObjectUtility.SetStaticEditorFlags(g, voulu);
                }
                if (fixe && r.receiveGI != ReceiveGI.Lightmaps)
                {
                    Undo.RecordObject(r, "PB06 Statiques");
                    r.receiveGI = ReceiveGI.Lightmaps;
                }
            }

            // Le jardin se voit dans le reflet des vitres
            GameObject jardin = GameObject.Find(NomJardin);
            if (jardin != null)
                foreach (MeshRenderer r in jardin.GetComponentsInChildren<MeshRenderer>(true))
                {
                    StaticEditorFlags f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                    if ((f & StaticEditorFlags.ReflectionProbeStatic) != 0) continue;
                    Undo.RecordObject(r.gameObject, "PB06 Statiques");
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, f | StaticEditorFlags.ReflectionProbeStatic);
                }
        }

        // Un objet est "fixe" s'il ne bouge jamais, est opaque et a des UV de lightmap
        static bool EstFixe(MeshRenderer r, Transform chambre)
        {
            if (!r.enabled) return false;
            for (Transform t = r.transform; t != null && t != chambre.parent; t = t.parent)
                if (t.GetComponent<Rigidbody>() != null || t.GetComponent<XRBaseInteractable>() != null ||
                    t.GetComponent<Animator>() != null || t.GetComponent<Animation>() != null)
                    return false;
            foreach (Material m in r.sharedMaterials)
                if (m == null || m.renderQueue >= (int)RenderQueue.AlphaTest + 50) return false; // verre, transparents
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return false;
            return mf.sharedMesh.uv2 != null && mf.sharedMesh.uv2.Length > 0
                   || ModeleGenereUVLightmap(mf.sharedMesh);
        }

        static bool ModeleGenereUVLightmap(Mesh m)
        {
            var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(m)) as ModelImporter;
            return imp != null && imp.generateSecondaryUV;
        }

        // ------------------------------------------------------------------ 4. probes
        static void AjouterLightProbes(Transform racine, Bounds piece, float sol, float plafond)
        {
            var pts = new List<Vector3>();
            int nx = Mathf.Max(2, Mathf.CeilToInt(piece.size.x / 1.3f) + 1);
            int nz = Mathf.Max(2, Mathf.CeilToInt(piece.size.z / 1.3f) + 1);
            float[] hauteurs = { 0.25f, 1.2f, Mathf.Min(2.1f, plafond - sol - 0.2f) };
            foreach (float h in hauteurs)
                for (int i = 0; i < nx; i++)
                    for (int k = 0; k < nz; k++)
                        pts.Add(new Vector3(Mathf.Lerp(piece.min.x, piece.max.x, (float)i / (nx - 1)), sol + h,
                                            Mathf.Lerp(piece.min.z, piece.max.z, (float)k / (nz - 1))));

            // Couronne dans le jardin (lumiere du ciel pour ce qui sort de la chambre)
            float m = 2.5f;
            for (int c = 0; c < 8; c++)
            {
                float a = c * Mathf.PI / 4f;
                Vector3 p = piece.center + new Vector3(Mathf.Cos(a) * (piece.extents.x + m), 0f, Mathf.Sin(a) * (piece.extents.z + m));
                pts.Add(new Vector3(p.x, sol + 0.5f, p.z));
                pts.Add(new Vector3(p.x, sol + 2.2f, p.z));
            }

            GameObject go = new GameObject("LightProbes_Chambre");
            Undo.RegisterCreatedObjectUndo(go, "PB06 Light Probes");
            go.transform.SetParent(racine, false);
            LightProbeGroup g = go.AddComponent<LightProbeGroup>();
            g.probePositions = pts.ToArray(); // positions locales : la racine est a l'origine
        }

        static void AjouterReflectionProbe(Transform racine, Bounds piece, float sol, float plafond)
        {
            GameObject go = new GameObject("ReflectionProbe_Chambre");
            Undo.RegisterCreatedObjectUndo(go, "PB06 Reflection Probe");
            go.transform.SetParent(racine, false);
            go.transform.position = new Vector3(piece.center.x, sol + 1.3f, piece.center.z);
            ReflectionProbe p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Baked;
            p.resolution = 128;
            p.hdr = false;
            p.boxProjection = false;
            p.blendDistance = 0.5f;
            p.importance = 1;
            p.size = new Vector3(piece.size.x, plafond - sol, piece.size.z) + new Vector3(0.4f, 0f, 0.4f);
            p.center = new Vector3(0f, (sol + (plafond - sol) * 0.5f) - go.transform.position.y, 0f);
            p.clearFlags = ReflectionProbeClearFlags.Skybox;
        }

        // ------------------------------------------------------------------ 5. reglages de precalcul
        static LightingSettings ReglagesPrecalcul()
        {
            LightingSettings s = AssetDatabase.LoadAssetAtPath<LightingSettings>(CheminLighting);
            if (s != null) return s;
            s = new LightingSettings { name = "LS_Olivini_Quest" };
            s.bakedGI = true;
            s.realtimeGI = false;
            s.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            s.mixedBakeMode = MixedLightingMode.IndirectOnly;
            s.lightmapResolution = 12f;      // texels par metre : assez pour des ombres douces
            s.lightmapMaxSize = 1024;
            s.lightmapPadding = 2;
            s.lightmapCompression = LightmapCompression.NormalQuality;
            s.directionalityMode = LightmapsMode.NonDirectional; // moitie moins de textures
            s.ao = true;                      // occlusion ambiante precalculee (gratuite en jeu)
            s.aoMaxDistance = 0.5f;
            s.aoExponentIndirect = 1f;
            s.aoExponentDirect = 0f;
            s.directSampleCount = 32;
            s.indirectSampleCount = 256;
            s.environmentSampleCount = 256;
            s.maxBounces = 2;
            s.filteringMode = LightingSettings.FilterMode.Auto;
            AssetDatabase.CreateAsset(s, CheminLighting);
            AssetDatabase.SaveAssets();
            return s;
        }

        // ------------------------------------------------------------------ 6. vegetation
        static int PasserVegetationAuVent()
        {
            Shader vent = Shader.Find(ShaderVent);
            if (vent == null) { Debug.LogWarning("[PB06] Shader \"" + ShaderVent + "\" introuvable."); return 0; }

            Material feuillage = AssetDatabase.LoadAssetAtPath<Material>(CheminFeuillage);
            Material massif = AssetDatabase.LoadAssetAtPath<Material>(CheminMassif);
            // haie de 3,6 m et arbustes : plein vent a partir de 1,5 m ; massifs bas : plus vifs
            RegleVent(feuillage, vent, 0.045f, 1.1f, 1.5f);
            RegleVent(massif, vent, 0.03f, 1.6f, 0.4f);

            int n = 0;
            GameObject jardin = GameObject.Find(NomJardin);
            if (jardin == null) return 0;
            foreach (MeshRenderer r in jardin.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material m = r.sharedMaterial;
                if (m == null || (m != feuillage && m != massif)) continue;
                n++;
                // le batching statique fusionne les maillages : le vent perdrait le pied de la plante
                StaticEditorFlags f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                if ((f & StaticEditorFlags.BatchingStatic) == 0) continue;
                Undo.RecordObject(r.gameObject, "PB06 Vegetation");
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, f & ~StaticEditorFlags.BatchingStatic);
            }
            return n;
        }

        static void RegleVent(Material m, Shader vent, float amplitude, float vitesse, float hauteur)
        {
            if (m == null) return;
            if (m.shader != vent)
            {
                Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                Vector2 tiling = m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap") : Vector2.one;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                m.shader = vent;
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", tiling);
                m.SetColor("_BaseColor", c);
            }
            m.SetFloat("_AmplitudeVent", amplitude);
            m.SetFloat("_VitesseVent", vitesse);
            m.SetFloat("_HauteurRef", hauteur);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }

        // ------------------------------------------------------------------ 7. lisere
        static int AjouterLiseres(Material matLisere)
        {
            if (matLisere == null) return 0;
            int n = 0;
            foreach (XRGrabInteractable g in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                LisereSaisissable l = g.GetComponent<LisereSaisissable>();
                if (l == null) l = Undo.AddComponent<LisereSaisissable>(g.gameObject);
                else Undo.RecordObject(l, "PB06 Lisere");
                l.MateriauLisere = matLisere;
                EditorUtility.SetDirty(l);
                n++;
            }
            return n;
        }

        static Material MateriauLisere(PaletteOlivini palette)
        {
            Shader s = Shader.Find(ShaderLisere);
            if (s == null) { Debug.LogWarning("[PB06] Shader \"" + ShaderLisere + "\" introuvable."); return null; }
            Material m = AssetDatabase.LoadAssetAtPath<Material>(CheminMatLisere);
            if (m == null)
            {
                m = new Material(s) { name = "M_Lisere" };
                AssetDatabase.CreateAsset(m, CheminMatLisere);
            }
            m.SetColor("_Couleur", palette.Couleur("Lisere", new Color(1f, 0.86f, 0.42f)));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ 8. palette
        static PaletteOlivini ChargerPalette()
        {
            var p = AssetDatabase.LoadAssetAtPath<PaletteOlivini>(CheminPalette);
            if (p != null) return p;
            p = ScriptableObject.CreateInstance<PaletteOlivini>();
            p.teintes = PaletteOlivini.ParDefaut();
            AssetDatabase.CreateAsset(p, CheminPalette);
            AssetDatabase.SaveAssets();
            return p;
        }

        // Texture 256 px (une case de 32 px par couleur) + materiau Simple Lit qui l'utilise
        internal static Material MateriauPalette(PaletteOlivini palette)
        {
            int n = PaletteOlivini.Colonnes * PaletteOlivini.TailleCase;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = (PaletteOlivini.Colonnes - 1 - y / PaletteOlivini.TailleCase) * PaletteOlivini.Colonnes + x / PaletteOlivini.TailleCase;
                    px[y * n + x] = i < palette.teintes.Length ? palette.teintes[i].couleur : Color.magenta;
                }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(CheminTexPalette, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(CheminTexPalette);
            if (AssetImporter.GetAtPath(CheminTexPalette) is TextureImporter ti)
            {
                bool change = ti.filterMode != FilterMode.Point || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed;
                ti.filterMode = FilterMode.Point;          // couleurs franches, pas de bavure entre cases
                ti.mipmapEnabled = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed; // 192 Ko, couleurs exactes
                ti.wrapMode = TextureWrapMode.Clamp;
                if (change) ti.SaveAndReimport();
            }
            Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(CheminTexPalette);

            Material m = AssetDatabase.LoadAssetAtPath<Material>(CheminMatPalette);
            if (m == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Simple Lit");
                if (s == null) return null;
                m = new Material(s) { name = "M_Palette" };
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
                m.enableInstancing = true;
                AssetDatabase.CreateAsset(m, CheminMatPalette);
            }
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void AppliquerPaletteAuxMateriaux(PaletteOlivini palette)
        {
            Material bois = AssetDatabase.LoadAssetAtPath<Material>(CheminBois);
            if (bois != null && bois.HasProperty("_BaseColor"))
            {
                bois.SetColor("_BaseColor", palette.Couleur("Bois sombre", new Color(0.45f, 0.3f, 0.18f)));
                EditorUtility.SetDirty(bois);
            }
        }

        // ------------------------------------------------------------------ outils
        static bool VerifierScene(Scene scene, bool interactif = true)
        {
            if (System.Array.IndexOf(ScenesAutorisees, scene.name) >= 0) return true;
            Message(interactif,
                "La scene ouverte est \"" + scene.name + "\".\n\nOuvre \"" + string.Join("\" ou \"", ScenesAutorisees) +
                "\" avant de lancer cet outil : on ne touche a aucune autre scene.");
            return false;
        }

        static void CreerDossiers()
        {
            foreach (string d in new[] { DossierMat, DossierTex, DossierReglages, "Assets/VulgElec/Commun/Chambre/Modeles/Palette" })
            {
                string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                if (!AssetDatabase.IsValidFolder(d)) AssetDatabase.CreateFolder(parent, Path.GetFileName(d));
            }
        }

        static Transform Chercher(Transform parent, string nom)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == nom || t.name.StartsWith(nom + " ")) return t;
            return null;
        }

        // Meme mesure que PB05.6 : les murs exterieurs de la chambre
        static bool MesurerChambre(GameObject chambre, out Bounds b)
        {
            b = new Bounds();
            Transform ext = chambre.transform.Find("Exterior");
            Renderer[] rs = (ext != null ? ext.gameObject : chambre).GetComponentsInChildren<Renderer>(true);
            bool ok = false;
            foreach (Renderer rd in rs)
            {
                if (!rd.name.StartsWith("Walls") && ext != null) continue;
                if (!ok) { b = rd.bounds; ok = true; } else b.Encapsulate(rd.bounds);
            }
            if (!ok)
                foreach (Renderer rd in rs) { if (!ok) { b = rd.bounds; ok = true; } else b.Encapsulate(rd.bounds); }
            return ok;
        }
    }

    // ------------------------------------------------------------------ fenetre palette
    // Donne a chaque objet selectionne le materiau partage M_Palette et une couleur de la palette :
    // on copie son maillage (dans Assets/VulgElec/Commun/Chambre/Modeles/Palette) en placant tous ses UV au centre de la case.
    // Tous ces objets partagent alors UN materiau : le SRP Batcher et le batching statique les dessinent ensemble.
    public class PB06_FenetrePalette : EditorWindow
    {
        const string DossierMaillages = "Assets/VulgElec/Commun/Chambre/Modeles/Palette";
        Vector2 defil;

        [MenuItem("Vulg'elec/Chambre/Peindre la sélection avec la palette")]
        static void Ouvrir() => GetWindow<PB06_FenetrePalette>("Palette Olivini");

        void OnGUI()
        {
            var palette = AssetDatabase.LoadAssetAtPath<PaletteOlivini>("Assets/VulgElec/Commun/Chambre/Reglages/PaletteOlivini.asset");
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/VulgElec/Commun/Chambre/Materials/Ambiance/M_Palette.mat");
            if (palette == null || mat == null)
            {
                EditorGUILayout.HelpBox("Lance d'abord le menu Olivini > PB06 - Appliquer l'ambiance visuelle (il cree la palette).", MessageType.Info);
                return;
            }
            EditorGUILayout.HelpBox("Selectionne des objets dans la scene puis clique une couleur.\n" +
                                    "Apres avoir modifie la palette, relance le menu PB06 pour regenerer la texture.", MessageType.None);
            defil = EditorGUILayout.BeginScrollView(defil);
            for (int i = 0; i < palette.teintes.Length && i < PaletteOlivini.Colonnes * PaletteOlivini.Colonnes; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUI.DrawRect(GUILayoutUtility.GetRect(28, 18, GUILayout.Width(28)), palette.teintes[i].couleur);
                GUI.enabled = Selection.gameObjects.Length > 0;
                if (GUILayout.Button(palette.teintes[i].nom)) Peindre(i, palette.teintes[i].nom, mat);
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
        }

        void OnSelectionChange() => Repaint();

        static void Peindre(int index, string nom, Material mat)
        {
            if (!AssetDatabase.IsValidFolder(DossierMaillages)) AssetDatabase.CreateFolder("Assets/VulgElec/Commun/Chambre/Modeles", "Palette");
            Vector2 uv = PaletteOlivini.UVCase(index);
            int n = 0;
            foreach (GameObject g in Selection.gameObjects)
                foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
                {
                    MeshRenderer r = mf.GetComponent<MeshRenderer>();
                    Mesh source = mf.sharedMesh;
                    if (r == null || source == null) continue;
                    if (!source.isReadable && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(source))) continue;

                    string nomBase = source.name.Split(new[] { "__P" }, System.StringSplitOptions.None)[0];
                    string chemin = DossierMaillages + "/" + Nettoyer(nomBase) + "__P" + index + ".asset";
                    Mesh copie = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
                    if (copie == null)
                    {
                        copie = Object.Instantiate(source);
                        copie.name = nomBase + "__P" + index;
                        var uvs = new Vector2[copie.vertexCount];
                        for (int k = 0; k < uvs.Length; k++) uvs[k] = uv;
                        copie.uv = uvs;
                        AssetDatabase.CreateAsset(copie, chemin);
                    }
                    Undo.RecordObject(mf, "Palette " + nom);
                    mf.sharedMesh = copie;
                    Undo.RecordObject(r, "Palette " + nom);
                    var mats = new Material[Mathf.Max(1, copie.subMeshCount)];
                    for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                    r.sharedMaterials = mats;
                    n++;
                }
            AssetDatabase.SaveAssets();
            Debug.Log("[PB06] Palette \"" + nom + "\" appliquee a " + n + " objet(s). Ctrl+S pour garder.");
        }

        static string Nettoyer(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }
    }
}
#endif
