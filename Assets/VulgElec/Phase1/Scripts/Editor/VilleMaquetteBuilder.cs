// PB05.1 - Village de la maquette (phase 1)
// Outil d'editeur : transforme le modele Blender Assets/VulgElec/Phase1/Maquette/Ville/Modeles/Ville_Maquette.fbx en prefab
// pret a l'emploi, puis le pose sur la maquette de "Phase1_MixEnergetique" (et UNIQUEMENT elle).
// Menus :
//   Olivini > PB05.1 - Creer le prefab du village
//   Olivini > PB05.1 - Placer le village dans la scene
// Le premier menu ne touche a aucune scene (il travaille dans une scene de preview invisible).
// Le second passe par l'Undo (Ctrl+Z) ; rien n'est sauvegarde tant que tu ne fais pas Ctrl+S.
//
// Le village (Blender, projet ptut.blend, collection Ville_Maquette) :
//   1 unite = 1 m, carre de 0,96 m, exporte a l'origine, avant du village = -Y Blender (cote joueur).
//   Dans ptut.blend il est pose sur la maquette en (0 ; 0,05 ; 0,025) : au centre de la plaine,
//   entre les montagnes (+Y) et la riviere (-Y). Les ancres Ancre_Socle_1..4 sont sur le rebord
//   de la table cote joueur, Ancre_CableInterconnexion au milieu du bord arriere du village.
//   Batiments publics (objets a part, ranges sous leur quartier) : Mairie, Eglise, Ecole, Parc, Terrain_Sport.
//   Leurs fenetres sont dans Fenetres_Qn de leur quartier : elles s'allument avec lui.
//   Le menu de placement retrouve cette position sur la maquette Unity, quelle que soit son echelle.
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VulgElec.Commun;

namespace Olivini.EditorTools
{
    public static class VilleMaquetteBuilder
    {
        const string NomScene = ScenesParcours.NomPhase1;
        const string CheminFbx = "Assets/VulgElec/Phase1/Maquette/Ville/Modeles/Ville_Maquette.fbx";
        const string DossierMat = "Assets/VulgElec/Phase1/Maquette/Ville/Materials";
        const string DossierPrefab = "Assets/VulgElec/Phase1/Maquette/Ville/Prefabs";
        const string CheminPrefab = DossierPrefab + "/P_Ville_Maquette.prefab";
        const string NomInstance = "P_Ville_Maquette";
        const int NbQuartiers = 4;

        // Reperes releves dans ptut.blend (en metres Blender) pour retrouver la position sur la maquette Unity.
        const string NomMaquetteRacine = "Maquette_Root";
        const string NomCadre = "Maquette_Cadre";   // cadre en bois : 4,178 x 2,678 m, Z de -0,15 a 0,045
        const string NomEau = "Maquette_Eau";       // riviere : cote -Y de la maquette
        const float CadreLongueurBlender = 4.178f;
        const float CadreCentreZBlender = -0.0525f;
        static readonly Vector3 PositionVillageBlender = new Vector3(0f, 0.05f, 0.025f); // X, Y, Z (Z = haut)

        // Couleurs des materiaux, reprises de Blender (valeurs lineaires, converties plus bas)
        static readonly Dictionary<string, Color> CouleursBlender = new Dictionary<string, Color>
        {
            { "M_Ville_Plateau",      new Color(0.32f, 0.45f, 0.25f) },
            { "M_Ville_Route",        new Color(0.18f, 0.18f, 0.20f) },
            { "M_Ville_Mur",          new Color(0.85f, 0.78f, 0.65f) },
            { "M_Ville_Mur_Immeuble", new Color(0.70f, 0.72f, 0.75f) },
            { "M_Ville_Toit",         new Color(0.60f, 0.22f, 0.15f) },
            { "M_Ville_Lampadaire",   new Color(0.15f, 0.15f, 0.17f) },
            { "M_Ville_PoteauBeton",  new Color(0.42f, 0.42f, 0.40f) },
            { "M_Ville_TerrainFoot",  new Color(0.10f, 0.30f, 0.06f) },   // pelouse rayee + lignes (texture TerrainFoot_Color.png)
            { "M_Ville_LigneBlanche", new Color(0.85f, 0.85f, 0.83f) },   // cages de but   // poteaux electriques basse tension
            { "M_Ville_Cable",        new Color(0.015f, 0.015f, 0.015f) }, // cables torsades noirs (Cables_Qn, animables plus tard)
            { "M_Ville_Tronc",        new Color(0.35f, 0.22f, 0.12f) },
            { "M_Ville_Feuillage",    new Color(0.20f, 0.50f, 0.20f) },
            { "M_Ville_MaisonJoueur", new Color(0.55f, 0.75f, 0.95f) },
            { "M_Ville_Mur_2",        new Color(0.90f, 0.70f, 0.50f) },  // facades ocre
            { "M_Ville_Mur_3",        new Color(0.95f, 0.93f, 0.88f) },  // facades blanches
            { "M_Ville_Mur_Public",   new Color(0.90f, 0.88f, 0.82f) },  // mairie, eglise, fontaine
            { "M_Ville_Toit_Ardoise", new Color(0.22f, 0.24f, 0.30f) },
            { "M_Ville_Place",        new Color(0.55f, 0.52f, 0.48f) },  // place centrale, cour d'ecole
            { "M_Ville_Chemin",       new Color(0.62f, 0.55f, 0.40f) },  // allees du parc, terrain de sport
            { "M_Ville_Parc",         new Color(0.25f, 0.55f, 0.20f) },  // pelouses
            { "M_Ville_Eau",          new Color(0.15f, 0.35f, 0.60f) },  // bassin, fontaine
            // Fenetre et Lampe : dans Blender elles sont allumees. Ici la version "eteinte" est sombre,
            // les versions allumees sont M_Ville_Fenetre_Allumee et M_Ville_Lampe_Allumee.
            { "M_Ville_Fenetre",      new Color(0.10f, 0.12f, 0.16f) },
            { "M_Ville_Lampe",        new Color(0.25f, 0.24f, 0.22f) },
        };
        // Textures AmbientCG (CC0, 1K, couleur seule) copiees dans DossierTex. Les UV du FBX sont deja a la bonne
        // echelle (une tuile de toit = quelques mm), donc le tiling reste a 1. La teinte multiplie la texture,
        // comme dans Blender. Fenetres et lampes ne sont pas texturees (Unity echange leur materiau).
        const string DossierTex = "Assets/VulgElec/Phase1/Maquette/Ville/Textures";
        static readonly Dictionary<string, KeyValuePair<string, Color>> Textures = new Dictionary<string, KeyValuePair<string, Color>>
        {
            // Sol et pelouses : la MEME herbe que le terrain de la maquette (Grass002 de Assets/VulgElec/Phase1/Maquette),
            // repetee tous les 0,4 m Blender (= _Tiling herbe 0,05 de Mat_Terrain) pour que le motif raccorde.
            { "M_Ville_Plateau",      new KeyValuePair<string, Color>(HerbeMaquette, Color.white) },
            { "M_Ville_Parc",         new KeyValuePair<string, Color>(HerbeMaquette, Color.white) },
            { "M_Ville_Route",        T("Asphalt010",      1f, 1f, 1f) },
            { "M_Ville_Place",        T("PavingStones047", 1f, 1f, 1f) },
            { "M_Ville_Chemin",       T("Gravel031",       1f, 1f, 1f) },
            { "M_Ville_Mur",          T("Plaster001",      0.95f, 0.86f, 0.72f) },
            { "M_Ville_Mur_2",        T("Plaster001",      1f, 0.74f, 0.50f) },
            { "M_Ville_Mur_3",        T("Plaster002",      1f, 1f, 1f) },
            { "M_Ville_MaisonJoueur", T("Plaster001",      0.55f, 0.75f, 1f) },
            { "M_Ville_Mur_Immeuble", T("Plaster004",      1f, 1f, 1f) },
            { "M_Ville_Mur_Public",   T("Bricks019",       1f, 1f, 1f) },
            { "M_Ville_Toit",         T("RoofingTiles006", 1f, 1f, 1f) },
            { "M_Ville_Toit_Ardoise", T("RoofingTiles001", 1f, 1f, 1f) },
            { "M_Ville_Tronc",        T("Bark014",         1f, 1f, 1f) },
            { "M_Ville_Feuillage",    new KeyValuePair<string, Color>(HerbeMaquette, Color.white) },
            { "M_Ville_TerrainFoot",  new KeyValuePair<string, Color>(DossierTex + "/TerrainFoot_Color.png", Color.white) },
            { "M_Ville_Lampadaire",   T("PaintedMetal012", 0.25f, 0.25f, 0.27f) },
            { "M_Ville_Eau",          T("Ice003",          0.35f, 0.55f, 0.85f) },
        };
        static KeyValuePair<string, Color> T(string nom, float r, float g, float b) =>
            new KeyValuePair<string, Color>(DossierTex + "/" + nom + "_1K-JPG_Color.jpg", new Color(r, g, b));
        const string HerbeMaquette = "Assets/VulgElec/Phase1/Maquette/asset maquette texture/Grass002_1K-PNG_Color.png";

        static readonly Color EmissionFenetre = new Color(1f, 0.85f, 0.45f);
        static readonly Color EmissionLampe = new Color(1f, 0.9f, 0.6f);

        // ------------------------------------------------------------------ prefab
        [MenuItem("Vulg'elec/Phase 1/Village/Créer le prefab")]
        static void CreerPrefab()
        {
            GameObject modele = AssetDatabase.LoadAssetAtPath<GameObject>(CheminFbx);
            if (modele == null)
            {
                EditorUtility.DisplayDialog("PB05.1", "Modele introuvable :\n" + CheminFbx +
                    "\n\nExporte d'abord la collection Ville_Maquette depuis Blender.", "OK");
                return;
            }

            // 1. Materiaux URP Simple Lit
            CreerDossier(DossierMat);
            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            foreach (KeyValuePair<string, Color> kv in CouleursBlender)
            {
                if (Textures.TryGetValue(kv.Key, out KeyValuePair<string, Color> tex))
                    mats[kv.Key] = Mat(kv.Key, tex.Value.gamma, Color.black, ChargerTexture(tex.Key));
                else
                    mats[kv.Key] = Mat(kv.Key, kv.Value.gamma, Color.black);
            }
            Material fenetreAllumee = Mat("M_Ville_Fenetre_Allumee", EmissionFenetre.gamma, EmissionFenetre * 2f);
            Material lampeAllumee = Mat("M_Ville_Lampe_Allumee", EmissionLampe.gamma, EmissionLampe * 3f);

            // Sol et pelouses : meme shader et memes reglages que le terrain de la maquette (voir SolCommeLaMaquette)
            Material terrain = AssetDatabase.LoadAssetAtPath<Material>(CheminMatTerrain);
            if (terrain != null)
            {
                mats["M_Ville_Plateau"] = SolCommeLaMaquette("M_Ville_Plateau", terrain, "Splat_Ville_Plaine", SplatPlaine);
                mats["M_Ville_Parc"] = SolCommeLaMaquette("M_Ville_Parc", terrain, "Splat_Ville_Herbe", new Color(1f, 0f, 0f, 0f));
            }
            else Debug.LogWarning("[PB05.1] " + CheminMatTerrain + " introuvable : le sol du village garde un materiau URP simple.");

            // 2. Reglages d'import + remappage des materiaux du FBX par leur nom
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(CheminFbx);
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.bakeAxisConversion = true;   // Blender (Z en haut) -> Unity (Y en haut) converti dans les maillages
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            List<string> nonTrouves = new List<string>();
            foreach (string nom in NomsMateriauxDuFbx(modele))
            {
                AssetImporter.SourceAssetIdentifier id = new AssetImporter.SourceAssetIdentifier(typeof(Material), nom);
                importer.RemoveRemap(id);
                if (mats.TryGetValue(nom, out Material m)) importer.AddRemap(id, m);
                else nonTrouves.Add(nom);
            }
            importer.SaveAndReimport();
            if (nonTrouves.Count > 0)
                Debug.LogWarning("[PB05.1] Materiaux du FBX sans equivalent dans l'outil : " + string.Join(", ", nonTrouves));
            modele = AssetDatabase.LoadAssetAtPath<GameObject>(CheminFbx);
            if (terrain != null) RegleTilingSol(terrain, modele, mats["M_Ville_Plateau"], mats["M_Ville_Parc"]);

            // 3. Montage du prefab dans une scene de preview (la scene ouverte n'est pas touchee)
            CreerDossier(DossierPrefab);
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modele, preview);
                inst.name = NomInstance;
                if (terrain != null)
                {
                    // Bords verticaux : la projection vue du dessus les etirerait. Ils passent sur un materiau
                    // URP qui utilise les UV du FBX (meme herbe, repetee tous les 0,4 m comme le dessus).
                    Material bord = Mat("M_Ville_Sol_Bord", TeinteBord, Color.black, ChargerTexture(HerbeMaquette));
                    bord.SetFloat("_Smoothness", 0f);
                    bord.SetFloat("_SpecularHighlights", 0f);
                    bord.EnableKeyword("_SPECULAR_HIGHLIGHTS_OFF");
                    bord.SetFloat("_EnvironmentReflections", 0f);
                    bord.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                    EditorUtility.SetDirty(bord);
                    RedresserSol(inst.transform, "Plateau", bord);
                    RedresserSol(inst.transform, "Parc", bord);
                }

                // Plateau et Parc restent hors static batching : le shader du terrain repete l'herbe selon la
                // position en espace objet, que le batching remplacerait par la position monde.
                foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                    if (t.name != "Plateau" && t.name != "Parc")
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

                VilleMaquetteLumieres lumieres = inst.AddComponent<VilleMaquetteLumieres>();
                Transform maison = Trouver(inst.transform, "Maison_Joueur");
                int quartierMaison = QuartierLePlusProche(inst.transform, maison);

                SerializedObject so = new SerializedObject(lumieres);
                so.FindProperty("fenetreEteinte").objectReferenceValue = mats["M_Ville_Fenetre"];
                so.FindProperty("fenetreAllumee").objectReferenceValue = fenetreAllumee;
                so.FindProperty("lampeEteinte").objectReferenceValue = mats["M_Ville_Lampe"];
                so.FindProperty("lampeAllumee").objectReferenceValue = lampeAllumee;
                so.FindProperty("allumeAuDemarrage").boolValue = true;
                SerializedProperty quartiers = so.FindProperty("quartiers");
                quartiers.arraySize = NbQuartiers;
                for (int i = 0; i < NbQuartiers; i++)
                {
                    int n = i + 1;
                    List<Renderer> fenetres = Renderers(inst.transform, "Fenetres_Q" + n);
                    if (i == quartierMaison) fenetres.AddRange(Renderers(inst.transform, "Fenetres_MaisonJoueur"));
                    List<Renderer> lampes = Renderers(inst.transform, "Lampes_Q" + n);
                    foreach (Renderer r in fenetres) r.shadowCastingMode = ShadowCastingMode.Off;
                    foreach (Renderer r in lampes) r.shadowCastingMode = ShadowCastingMode.Off;

                    SerializedProperty q = quartiers.GetArrayElementAtIndex(i);
                    q.FindPropertyRelative("nom").stringValue = "Quartier_" + n;
                    Remplir(q.FindPropertyRelative("fenetres"), fenetres);
                    Remplir(q.FindPropertyRelative("lampes"), lampes);
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(inst, CheminPrefab, out bool ok);
                if (!ok)
                {
                    EditorUtility.DisplayDialog("PB05.1", "La sauvegarde du prefab a echoue (voir la console).", "OK");
                    return;
                }
                Debug.Log("[PB05.1] Prefab cree : " + CheminPrefab + " (variante du FBX). Maison du joueur dans le Quartier_" +
                          (quartierMaison + 1) + ". Menu Olivini > PB05.1 - Placer le village dans la scene pour le poser sur la maquette.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
        }

        // ------------------------------------------------------------------ placement
        [MenuItem("Vulg'elec/Phase 1/Village/Placer dans la scène")]
        static void Placer()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!VerifierScene(scene)) return;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("PB05.1", "Cree d'abord le prefab (menu Olivini > PB05.1 - Creer le prefab du village).", "OK");
                return;
            }

            GameObject maquette = GameObject.Find(NomMaquetteRacine);
            Bounds cadre, eau;
            if (maquette == null || !BoundsDe(maquette.transform, NomCadre, out cadre) || !BoundsDe(maquette.transform, NomEau, out eau))
            {
                EditorUtility.DisplayDialog("PB05.1", "Maquette introuvable : il faut \"" + NomMaquetteRacine + "\" avec \"" +
                    NomCadre + "\" et \"" + NomEau + "\" dans la scene.", "OK");
                return;
            }

            GameObject ancienne = GameObject.Find(NomInstance);
            if (ancienne != null)
            {
                if (!EditorUtility.DisplayDialog("PB05.1",
                        "Le village est deja dans la scene. Le remplacer (l'ancien est supprime, Ctrl+Z pour revenir) ?",
                        "Remplacer", "Annuler"))
                    return;
                Undo.DestroyObjectImmediate(ancienne);
            }

            // Axes de la maquette dans Unity : X Blender = grand cote du cadre, -Y Blender = cote de la riviere.
            Vector3 haut = Vector3.up;
            bool grandCoteX = cadre.size.x >= cadre.size.z;
            float longueur = grandCoteX ? cadre.size.x : cadre.size.z;
            Vector3 yMaquette = grandCoteX ? Vector3.forward : Vector3.right;
            Vector3 versEau = eau.center - cadre.center;
            if (Vector3.Dot(versEau, yMaquette) > 0f) yMaquette = -yMaquette;
            float k = longueur / CadreLongueurBlender; // metres Unity par metre Blender

            GameObject village = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(village, "PB05.1 Placer le village");
            village.name = NomInstance;
            Transform tv = village.transform;
            // On garde la rotation et l'echelle que l'import donne a la racine du prefab (ne jamais les ecraser) :
            // on ne fait que tourner autour de la verticale, mettre a l'echelle et deplacer.
            Quaternion rot0 = tv.rotation;
            Vector3 echelle0 = tv.localScale;
            tv.position = Vector3.zero;

            // Oriente le village : son +Y Blender (vers Ancre_CableInterconnexion) suit le +Y de la maquette
            Transform cable = Trouver(tv, "Ancre_CableInterconnexion");
            if (cable != null)
            {
                Vector3 yVillage = Vector3.ProjectOnPlane(cable.position - tv.position, haut);
                tv.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(yVillage, yMaquette, haut), haut) * rot0;
            }

            // Echelle : on mesure le plateau tel qu'il est vraiment importe, pour ne dependre d'aucune unite
            Renderer plateau = Trouver(tv, "Plateau") != null ? Trouver(tv, "Plateau").GetComponent<Renderer>() : null;
            if (plateau == null)
            {
                Undo.DestroyObjectImmediate(village);
                EditorUtility.DisplayDialog("PB05.1", "Objet \"Plateau\" introuvable dans le prefab du village.", "OK");
                return;
            }
            Bounds bp = plateau.bounds;
            if (bp.size.y > 0.5f * Mathf.Max(bp.size.x, bp.size.z))
                Debug.LogWarning("[PB05.1] Le plateau du village n'est pas a plat (hauteur " + bp.size.y.ToString("F3") +
                                 ") : verifie l'import du FBX (Bake Axis Conversion).");
            float largeurVoulue = k * PlateauLargeurBlender;
            tv.localScale = echelle0 * (largeurVoulue / Mathf.Max(bp.size.x, bp.size.z));

            // Position : centre du plateau au-dessus du point releve dans Blender, dessous du plateau a la hauteur relevee
            bp = plateau.bounds;
            Vector3 centreVoulu = cadre.center + k * (PositionVillageBlender.y * yMaquette);
            float basVoulu = cadre.center.y + k * (PositionVillageBlender.z + PlateauBasBlender - CadreCentreZBlender);
            tv.position += new Vector3(centreVoulu.x - bp.center.x, basVoulu - bp.min.y, centreVoulu.z - bp.center.z);
            tv.SetParent(maquette.transform, true);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = village;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            Debug.Log("[PB05.1] Village pose sur la maquette en " + tv.position.ToString("F3") + " (" + k.ToString("F3") + " m Unity par m Blender" +
                      ", soit " + (0.96f * k).ToString("F2") + " m de cote). Ctrl+Z pour annuler, Ctrl+S pour garder.");
        }

        // ------------------------------------------------------------------ outils
        static bool VerifierScene(Scene scene)
        {
            if (scene.name == NomScene) return true;
            EditorUtility.DisplayDialog("PB05.1",
                "La scene ouverte est \"" + scene.name + "\".\n\nOuvre \"" + NomScene +
                "\" avant de lancer cet outil : on ne touche a aucune autre scene.", "OK");
            return false;
        }

        static void CreerDossier(string chemin)
        {
            string[] parties = chemin.Split('/');
            string courant = parties[0];
            for (int i = 1; i < parties.Length; i++)
            {
                string suivant = courant + "/" + parties[i];
                if (!AssetDatabase.IsValidFolder(suivant)) AssetDatabase.CreateFolder(courant, parties[i]);
                courant = suivant;
            }
        }

        // Charge une texture du dossier et regle son import pour le Quest 2 (1024 max, mipmaps, compression par defaut)
        // ------------------------------------------------------------------ sol identique a la maquette
        // Le terrain de la maquette (Mat_Terrain, shader Maquette/Terrain) n'est pas eclaire comme un materiau URP :
        // Lambert + ambiance, sans speculaire ni ombres recues, avec 95 % d'herbe et 5 % de terre sur la plaine.
        // Le sol du village utilise donc le MEME shader avec les MEMES textures et reglages (copies de Mat_Terrain,
        // qui n'est pas modifie). Seuls changent : une petite splat map uniforme (la plaine n'a pas besoin de la
        // carte complete) et le tiling, recalcule pour que l'herbe ait la meme taille que sur le terrain.
        // Le FBX du village porte des couleurs de sommets (0, 1, 0) = pas de neige, AO plein, sec, comme la plaine.
        const string CheminMatTerrain = "Assets/VulgElec/Phase1/Maquette/Mat_Terrain.mat";
        const string CheminFbxTerrain = "Assets/VulgElec/Phase1/Maquette/Maquette.fbx";
        const float TerrainLargeurBlender = 4f;          // terrain de la maquette : 4 m dans ptut.blend
        const float PlateauLargeurBlender = 0.93981f;    // plateau du village : largeur en X dans ptut.blend
        const float PlateauBasBlender = -0.05714f;       // dessous du plateau, sous l'origine du village (s'enfonce dans le terrain)
        static readonly Color SplatPlaine = new Color(0.953f, 0f, 0f, 0.047f); // moyenne de Maquette_Splat.png sous le village

        // Le shader du terrain projette l'herbe sur le plan XZ de l'ESPACE OBJET du maillage. Or les maillages
        // venant de Blender restent en Z-haut dans leur propre espace (la conversion d'axes est une rotation
        // de -90 deg sur la racine) : le shader projetait alors sur un plan vertical -> herbe tres etiree.
        // On enregistre donc une copie du maillage dont les sommets sont exprimes avec Y vers le haut, et on
        // annule la rotation de l'objet : rendu identique, mais posOS.xz est bien le plan horizontal.
        static readonly Color TeinteBord = new Color(0.94f, 0.94f, 0.94f); // Simple Lit un peu plus clair que le shader du terrain

        static void RedresserSol(Transform racine, string nom, Material bord)
        {
            Transform t = Trouver(racine, nom);
            MeshFilter mf = t != null ? t.GetComponent<MeshFilter>() : null;
            MeshRenderer mr = t != null ? t.GetComponent<MeshRenderer>() : null;
            if (mf == null || mf.sharedMesh == null || mr == null) return;
            Quaternion q = t.rotation;

            Mesh src = mf.sharedMesh;
            string chemin = DossierMat + "/Mesh_Ville_" + nom + ".asset";
            Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            bool nouveau = m == null;
            if (nouveau) m = new Mesh();
            else m.Clear();
            m.name = "Mesh_Ville_" + nom;
            m.indexFormat = src.indexFormat;
            Vector3[] v = src.vertices, n = src.normals;
            for (int i = 0; i < v.Length; i++) v[i] = q * v[i];
            for (int i = 0; i < n.Length; i++) n[i] = q * n[i];
            m.vertices = v;
            if (n.Length == v.Length) m.normals = n;
            m.uv = src.uv;
            if (src.colors.Length == v.Length) m.colors = src.colors;
            // Les triangles quasi verticaux des sous-maillages au shader du terrain partent dans un sous-maillage "bord"
            Material[] matsSrc = mr.sharedMaterials;
            List<int[]> sous = new List<int[]>();
            List<Material> mats = new List<Material>();
            List<int> bords = new List<int>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] tri = src.GetTriangles(s);
                Material ms = s < matsSrc.Length ? matsSrc[s] : null;
                if (ms != null && ms.shader != null && ms.shader.name == "Maquette/Terrain")
                {
                    List<int> dessus = new List<int>();
                    for (int i = 0; i < tri.Length; i += 3)
                    {
                        Vector3 fn = Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]);
                        bool vertical = fn.sqrMagnitude > 1e-14f && Mathf.Abs(fn.normalized.y) < 0.5f;
                        List<int> cible = vertical ? bords : dessus;
                        cible.Add(tri[i]); cible.Add(tri[i + 1]); cible.Add(tri[i + 2]);
                    }
                    tri = dessus.ToArray();
                }
                sous.Add(tri);
                mats.Add(ms);
            }
            if (bords.Count > 0) { sous.Add(bords.ToArray()); mats.Add(bord); }
            m.subMeshCount = sous.Count;
            for (int s = 0; s < sous.Count; s++) m.SetTriangles(sous[s], s);
            m.RecalculateBounds();
            if (n.Length != v.Length) m.RecalculateNormals();
            m.RecalculateTangents();
            if (nouveau) AssetDatabase.CreateAsset(m, chemin);
            else EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            mf.sharedMesh = m;
            mr.sharedMaterials = mats.ToArray();
            t.rotation = Quaternion.identity;
            MeshCollider mc = t.GetComponent<MeshCollider>();
            if (mc != null) mc.sharedMesh = m;
        }

        static Material SolCommeLaMaquette(string nom, Material terrain, string nomSplat, Color splat)
        {
            string chemin = DossierMat + "/" + nom + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            bool nouveau = mat == null;
            if (nouveau) mat = new Material(terrain.shader) { name = nom };
            else mat.shader = terrain.shader;
            mat.CopyPropertiesFromMaterial(terrain);
            mat.shaderKeywords = terrain.shaderKeywords;
            mat.SetTexture("_Splat", TextureUnie(nomSplat, splat));
            if (nouveau) AssetDatabase.CreateAsset(mat, chemin);
            else EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        // Petite texture 4x4 d'une seule couleur, lineaire (comme une splat map), enregistree a cote des materiaux
        static Texture2D TextureUnie(string nom, Color c)
        {
            string chemin = DossierMat + "/" + nom + ".asset";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
            if (tex == null)
            {
                tex = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = nom, wrapMode = TextureWrapMode.Clamp };
                AssetDatabase.CreateAsset(tex, chemin);
            }
            Color[] px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            tex.SetPixels(px);
            tex.Apply(false);
            EditorUtility.SetDirty(tex);
            AssetDatabase.SaveAssets();
            return tex;
        }

        // Le shader repete l'herbe selon la position en espace objet : on mesure les deux maillages
        // (terrain et plateau) pour connaitre leurs unites par metre Blender et on met le tiling a l'echelle.
        static void RegleTilingSol(Material terrain, GameObject modeleVille, params Material[] sols)
        {
            float uTerrain = UnitesParMetre(AssetDatabase.LoadAssetAtPath<GameObject>(CheminFbxTerrain), null, TerrainLargeurBlender);
            float uVille = UnitesParMetre(modeleVille, "Plateau", PlateauLargeurBlender);
            if (uTerrain <= 0f || uVille <= 0f)
            {
                Debug.LogWarning("[PB05.1] Impossible de mesurer le terrain ou le plateau : tiling du sol laisse tel quel.");
                return;
            }
            float f = uTerrain / uVille;
            foreach (Material m in sols)
            {
                m.SetVector("_Tiling", terrain.GetVector("_Tiling") * f);
                m.SetFloat("_SnowTiling", terrain.GetFloat("_SnowTiling") * f);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[PB05.1] Sol du village : tiling de Mat_Terrain x " + f.ToString("F2") +
                      " (terrain " + uTerrain.ToString("F1") + " u/m, village " + uVille.ToString("F2") + " u/m).");
        }

        static float UnitesParMetre(GameObject modele, string nomObjet, float largeurBlender)
        {
            if (modele == null) return 0f;
            Mesh mesh = null;
            float meilleur = 0f;
            foreach (MeshFilter mf in modele.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                if (nomObjet != null && mf.name != nomObjet) continue;
                float l = Mathf.Max(mf.sharedMesh.bounds.size.x, mf.sharedMesh.bounds.size.z);
                if (l > meilleur) { meilleur = l; mesh = mf.sharedMesh; }
            }
            return mesh == null ? 0f : meilleur / largeurBlender;
        }

        // Les reglages d'import ne sont touches que pour nos textures (DossierTex), jamais pour celles de la maquette.
        static Texture2D ChargerTexture(string chemin)
        {
            TextureImporter ti = AssetImporter.GetAtPath(chemin) as TextureImporter;
            if (ti == null)
            {
                Debug.LogWarning("[PB05.1] Texture introuvable : " + chemin + " (le materiau reste en couleur unie).");
                return null;
            }
            if (chemin.StartsWith(DossierTex + "/") && (ti.maxTextureSize != 1024 || !ti.mipmapEnabled || ti.textureType != TextureImporterType.Default ||
                !ti.sRGBTexture || ti.textureCompression != TextureImporterCompression.Compressed || ti.wrapMode != TextureWrapMode.Repeat))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.maxTextureSize = 1024;
                ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        }

        static Material Mat(string nom, Color couleur, Color emission, Texture2D texture = null)
        {
            string chemin = DossierMat + "/" + nom + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            bool nouveau = mat == null;
            if (nouveau)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Simple Lit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader) { name = nom };
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleur); else mat.color = couleur;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", texture);
                mat.SetTextureScale("_BaseMap", Vector2.one);
                mat.SetTextureOffset("_BaseMap", Vector2.zero);
            }
            if (emission.maxColorComponent > 0f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }
            if (nouveau) AssetDatabase.CreateAsset(mat, chemin);
            else EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        static HashSet<string> NomsMateriauxDuFbx(GameObject modele)
        {
            HashSet<string> noms = new HashSet<string>();
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(CheminFbx))
                if (o is Material m) noms.Add(m.name);
            foreach (Renderer r in modele.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m != null) noms.Add(m.name);
            foreach (string nom in CouleursBlender.Keys) noms.Add(nom); // au cas ou un materiau est deja remappe
            return noms;
        }

        static Transform Trouver(Transform parent, string nom)
        {
            if (parent.name == nom) return parent;
            foreach (Transform enfant in parent)
            {
                Transform t = Trouver(enfant, nom);
                if (t != null) return t;
            }
            return null;
        }

        static List<Renderer> Renderers(Transform racine, string nom)
        {
            Transform t = Trouver(racine, nom);
            List<Renderer> liste = new List<Renderer>();
            if (t == null) Debug.LogWarning("[PB05.1] Objet introuvable dans le FBX : " + nom);
            else liste.AddRange(t.GetComponentsInChildren<Renderer>(true));
            return liste;
        }

        static void Remplir(SerializedProperty tableau, List<Renderer> renderers)
        {
            tableau.arraySize = renderers.Count;
            for (int i = 0; i < renderers.Count; i++)
                tableau.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        }

        static int QuartierLePlusProche(Transform racine, Transform cible)
        {
            if (cible == null) return 0;
            int meilleur = 0;
            float dMin = float.MaxValue;
            for (int i = 0; i < NbQuartiers; i++)
            {
                Transform q = Trouver(racine, "Quartier_" + (i + 1));
                if (q == null) continue;
                float d = (q.position - cible.position).sqrMagnitude;
                if (d < dMin) { dMin = d; meilleur = i; }
            }
            return meilleur;
        }

        static bool BoundsDe(Transform racine, string nom, out Bounds b)
        {
            b = default;
            Transform t = Trouver(racine, nom);
            if (t == null) return false;
            Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return false;
            b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return true;
        }
    }
}
#endif
