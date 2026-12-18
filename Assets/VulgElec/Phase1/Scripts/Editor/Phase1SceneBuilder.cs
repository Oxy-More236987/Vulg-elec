#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.VRTemplate;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;
using VulgElec.Commun.EditorTools;
using VulgElec.Commun;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>
    /// Integre la phase 1 « Mix energetique » dans « Phase1_MixEnergetique » : assets de reglages, placeholders (PH_...),
    /// ville (le village P_Ville_Maquette de la scene, sinon le prefab de secours PH_Ville), composants sur les sources
    /// et les socles existants, et branchement des references.
    /// Idempotent : relancer l'outil reconstruit les placeholders sans toucher aux assets de reglages existants.
    /// Menu : Vulg'elec > Phase 1 > Integrer la phase 1 dans la scene.
    /// </summary>
    public static class Phase1SceneBuilder
    {
        public const string CheminScene = ScenesParcours.Phase1;
        public const string ScenePhase2 = ScenesParcours.Phase2;
        public const string Dossier = "Assets/VulgElec/Phase1";
        public const string DossierReglages = Dossier + "/Reglages";
        public const string DossierPlaceholders = Dossier + "/Placeholders";
        public const string DossierMateriaux = DossierPlaceholders + "/Materiaux";
        public const string CheminReglages = DossierReglages + "/Phase1_Equilibrage.asset";
        public const string CheminRepliques = DossierReglages + "/Phase1_Repliques.asset";
        public const string CheminVille = DossierPlaceholders + "/PH_Ville.prefab";
        const string CheminBootstrap = "Assets/VulgElec/Commun/Prefabs/DemarrageXR.prefab";
        const string NomRacine = "Phase1_MixEnergetique";

        // Repere de la maquette (mesures dans la scene) : plaine libre au nord des socles.
        static readonly Vector3 PositionVille = new Vector3(0.65f, 1.105f, 9.10f);
        static readonly Vector3 PositionTableau = new Vector3(1.62f, 1.56f, 8.76f);
        static readonly Vector3 PositionCiel = new Vector3(2.45f, 2.2f, 8.76f);
        static readonly Vector3 PositionBouton = new Vector3(-0.09f, 1.026f, 8.80f);
        static readonly Vector3 PositionAlex = new Vector3(-0.85f, 0f, 9.75f);
        static readonly Vector3 PositionCarte = new Vector3(1.55f, 1.45f, 10.05f);
        static readonly Vector3 PositionGaz = new Vector3(1.34f, 1.026f, 9.05f);
        static readonly Vector3 BordInterconnexion = new Vector3(1.34f, 1.06f, 9.80f);
        static readonly Vector3 PositionJoueurType = new Vector3(-0.55f, 1.5f, 8.3f);
        const string NomSocleCharbon = "SnapPoint (4)";
        const string NomUsineCharbon = "Usine_Charbon";
        /// <summary>Position (x, z) du socle de l'usine a charbon : zone libre entre les socles existants, cote riviere.</summary>
        static readonly Vector2 PositionSocleCharbon = new Vector2(0.55f, 8.62f);

        static readonly Dictionary<string, Material> materiaux = new Dictionary<string, Material>();

        [MenuItem("Vulg'elec/Phase 1/Integrer la phase 1 dans la scene")]
        public static void Menu()
        {
            if (SceneManager.GetActiveScene().path != CheminScene)
            {
                if (!EditorUtility.DisplayDialog("Phase 1", "Ouvrir « Phase1_MixEnergetique » et y integrer la phase 1 ?", "Oui", "Annuler")) return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(CheminScene, OpenSceneMode.Single);
            }
            Construire();
            Debug.Log("[Phase 1] Integration terminee. Sauvegarde la scene (Ctrl+S).");
        }

        /// <summary>Point d'entree en ligne de commande (-executeMethod) : ouvre, integre et sauvegarde la scene.</summary>
        public static void ConstruireEnBatch()
        {
            var scene = EditorSceneManager.OpenScene(CheminScene, OpenSceneMode.Single);
            Construire();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Phase 1] Integration terminee et scene sauvegardee.");
        }

        public static void Construire()
        {
            Scene scene = SceneManager.GetActiveScene();
            CreerDossiers();
            Phase1BalanceSettings reglages = ChargerOuCreer<Phase1BalanceSettings>(CheminReglages, r => r.AppliquerProfilReference());
            Phase1Dialogue dialogue = ChargerOuCreer<Phase1Dialogue>(CheminRepliques, d => d.AppliquerStructureReference());
            TextesDuJeu.CompleterDepuisFichier(TextesDuJeu.Etape.Phase1); // textes manquants (asset neuf) : pris dans TEXTES_PHASE1.txt
            CreerMateriaux();

            // Reconstruction propre des placeholders.
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == NomRacine || go.name == "PH_Epilogue" || go.name == "PH_SousTitres") Object.DestroyImmediate(go);

            var racine = new GameObject(NomRacine);
            var director = racine.AddComponent<Phase1Director>();
            var transition = racine.AddComponent<TransitionScene>();
            var guide = racine.AddComponent<AdaptiveGuide>();

            // --- Sources et socles existants
            var sources = new List<SourceToken>
            {
                PreparerSource("Centrale_Nucleaire", EnergySource.Nucleaire),
                PreparerSource("Barrage", EnergySource.Hydraulique),
                PreparerSource("Parc_Solaire", EnergySource.Solaire),
                PreparerSource("Parc_Eolien", EnergySource.Eolien),
            };
            var halos = sources.Select(s => CreerHalo(racine.transform, s)).ToList();

            BrancherVille(racine.transform, scene, out CityLights lumieresVille, out Transform ancrage, out GameObject toitsSolaires, out departInterconnexion);

            AssurerSocleCharbon(scene);
            var socles = new List<SourceSocket>();
            // Le socle de l'usine a charbon n'entre pas dans les essais : il est branche a part (BrancherUsineCharbon).
            foreach (XRSocketInteractor socket in Object.FindObjectsByType<XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID)
                         .Where(s => s.gameObject.scene == scene && s.name.StartsWith("SnapPoint") && s.name != NomSocleCharbon).OrderBy(s => s.name))
                socles.Add(PreparerSocle(socket));

            // --- Placeholders de presentation
            LaunchButton bouton = CreerBoutonLancement(racine.transform, out Transform haloBouton);
            Phase1Hud hud = CreerTableauDeBord(racine.transform, out Transform remplissageLac, out TMP_Text texteLac);
            Phase1World monde = CreerMonde(racine.transform, remplissageLac, texteLac);
            Phase1Ambiance ambiance = CreerAmbiance(racine.transform);
            Set(monde, "ambiance", ambiance);
            Set(monde, "cielSkybox", materiaux["PH_M_CielSkybox"]);
            MeteoMaquetteBuilder.Construire(racine.transform, monde); // nuages, pluie et vent au-dessus de la maquette
            SourceInfoPanel infos = CreerPanneauInfos(racine.transform);
            Narrateur alex = CreerAlex(racine.transform);
            SourceCardPanel cartes = CreerCarte(racine.transform);
            GameObject epilogue = CreerEpilogue(out GameObject interco, out GameObject gaz);

            // Raccourci de test (A / X) : passer les repliques, maintenir pour accelerer. Desactivable dans l'Inspector.
            var raccourci = racine.AddComponent<Phase1RaccourciTest>();
            raccourci.BoutonsParDefaut();
            Set(raccourci, "alex", alex);
            Set(raccourci, "cartes", cartes);

            // --- Branchements
            Set(guide, "alex", alex);
            Set(transition, "sceneSuivante", ScenePhase2);
            Set(director, "reglages", reglages);
            Set(director, "dialogue", dialogue);
            SetListe(director, "sources", sources.Cast<Object>().ToList());
            SetListe(director, "socles", socles.Cast<Object>().ToList());
            BrancherUsineCharbon(scene, director);
            NiveauRiviereBuilder.Construire(monde); // riviere : niveau cote amont du barrage, selon la reserve du lac
            Set(director, "boutonLancement", bouton);
            SetListe(director, "halosSources", halos.Cast<Object>().ToList());
            Set(director, "haloBouton", haloBouton);
            Set(director, "ville", lumieresVille);
            Set(director, "ancrageVille", ancrage);
            Set(director, "hud", hud);
            Set(director, "monde", monde);
            Set(director, "ambiance", ambiance);
            Set(director, "infosSources", infos);
            Set(director, "alex", alex);
            Set(director, "cartes", cartes);
            Set(director, "guide", guide);
            Set(director, "epilogueRacine", epilogue);
            Set(director, "epilogueInterconnexion", interco);
            Set(director, "epilogueToitsSolaires", toitsSolaires);
            Set(director, "epilogueCentraleGaz", gaz);
            Set(director, "transition", transition);

            AjouterBootstrap(scene);
            AjouterScenesAuBuild();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // ================================================================== assets

        static void CreerDossiers()
        {
            if (!AssetDatabase.IsValidFolder(Dossier)) AssetDatabase.CreateFolder("Assets", "Phase1");
            if (!AssetDatabase.IsValidFolder(DossierReglages)) AssetDatabase.CreateFolder(Dossier, "Reglages");
            if (!AssetDatabase.IsValidFolder(DossierPlaceholders)) AssetDatabase.CreateFolder(Dossier, "Placeholders");
            if (!AssetDatabase.IsValidFolder(DossierMateriaux)) AssetDatabase.CreateFolder(DossierPlaceholders, "Materiaux");
        }

        static T ChargerOuCreer<T>(string chemin, System.Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(chemin);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            init(asset);
            AssetDatabase.CreateAsset(asset, chemin);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static void CreerMateriaux()
        {
            materiaux.Clear();
            Mat("PH_M_Batiment", new Color(0.86f, 0.82f, 0.74f));
            Mat("PH_M_Toit", new Color(0.65f, 0.28f, 0.22f));
            Mat("PH_M_Sol", new Color(0.32f, 0.36f, 0.33f));
            Mat("PH_M_FenetreAllumee", new Color(1f, 0.86f, 0.45f), new Color(1f, 0.8f, 0.35f) * 2.2f);
            Mat("PH_M_FenetreEteinte", new Color(0.08f, 0.09f, 0.12f));
            Mat("PH_M_LampadaireAllume", new Color(1f, 0.95f, 0.7f), new Color(1f, 0.9f, 0.6f) * 2.5f);
            Mat("PH_M_Poteau", new Color(0.2f, 0.2f, 0.22f));
            Mat("PH_M_PanneauSolaireToit", new Color(0.1f, 0.18f, 0.45f), new Color(0.1f, 0.25f, 0.6f) * 0.6f);
            Mat("PH_M_Panneau", new Color(0.08f, 0.09f, 0.11f));
            Mat("PH_M_Socle", new Color(0.3f, 0.32f, 0.36f));
            Mat("PH_M_Bouton", new Color(0.45f, 0.12f, 0.1f));
            Mat("PH_M_Halo", new Color(0.2f, 0.9f, 1f), new Color(0.2f, 0.9f, 1f) * 1.5f);
            Mat("PH_M_Alex", new Color(0.95f, 0.55f, 0.2f));
            Mat("PH_M_Carte", new Color(0.97f, 0.95f, 0.88f));
            Mat("PH_M_Cable", new Color(0.15f, 0.15f, 0.15f));
            Mat("PH_M_Gaz", new Color(0.55f, 0.57f, 0.6f));
            Mat("PH_M_Fumee", new Color(0.45f, 0.45f, 0.45f));
            Mat("PH_M_Jauge", new Color(0.2f, 0.22f, 0.25f));
            Mat("PH_M_Bandeau", new Color(0.35f, 0.04f, 0.03f));
            Unlit("PH_M_Ciel", new Color(0.45f, 0.7f, 1f));
            Unlit("PH_M_Soleil", new Color(1f, 0.92f, 0.4f));
            Unlit("PH_M_Lune", new Color(0.85f, 0.9f, 1f));
            Unlit("PH_M_Nuage", new Color(0.8f, 0.82f, 0.85f));
            Unlit("PH_M_Ligne", Color.white);
            Unlit("PH_M_Fleche", new Color(0.2f, 0.6f, 1f));
            Particules("PH_M_Pluie", new Color(0.6f, 0.75f, 1f, 0.7f));
            Voile("PH_M_Voile");
            HaloAdditif("PH_M_LueurLampe", new Color(1f, 0.86f, 0.55f, 1f));
            // Skybox de la phase : le ciel de jour de la scene y est recopie au demarrage (Phase1World).
            Enregistrer("PH_M_CielSkybox", Shader.Find("VulgElec/Ciel Phase 1"), m =>
            {
                m.SetColor("_CouleurCrepuscule", new Color(1f, 0.5f, 0.22f));
                m.SetColor("_CouleurZenithNuit", new Color(0.01f, 0.015f, 0.05f));
                m.SetColor("_CouleurHorizonNuit", new Color(0.04f, 0.06f, 0.14f));
            });

            // Ce qui doit rester lisible ou lumineux la nuit et pendant une coupure est dessine apres le voile.
            foreach (string nom in new[] { "PH_M_Panneau", "PH_M_Jauge", "PH_M_Bandeau", "PH_M_Ligne", "PH_M_Fleche", "PH_M_Carte",
                                           "PH_M_Halo", "PH_M_Ciel", "PH_M_Soleil", "PH_M_Lune", "PH_M_Nuage", "PH_M_PanneauSolaireToit" })
                materiaux[nom].renderQueue = FileApresVoile;
            AssetDatabase.SaveAssets();
        }

        /// <summary>File de rendu du voile de nuit / coupure (premier objet transparent, juste apres le decor).</summary>
        public const int FileVoile = 2501;
        /// <summary>File des objets dessines par-dessus le voile (restent lumineux ou lisibles).</summary>
        const int FileApresVoile = 2502;

        static Material Voile(string nom)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            return Enregistrer(nom, s, m =>
            {
                m.SetColor("_BaseColor", new Color(0f, 0f, 0.05f, 0f));
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_Cull", 0f);             // visible de l'interieur de la sphere
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
                m.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = FileVoile;
            });
        }

        static Material HaloAdditif(string nom, Color c)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Texture2D tex = TextureHalo();
            return Enregistrer(nom, s, m =>
            {
                m.SetColor("_BaseColor", c);
                m.SetTexture("_BaseMap", tex);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);            // additif
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.One);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = FileApresVoile + 1;
            });
        }

        /// <summary>Degrade radial (blanc au centre, transparent au bord) pour les halos de la ville.</summary>
        static Texture2D TextureHalo()
        {
            string chemin = DossierMateriaux + "/PH_T_Halo.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
            if (tex != null) return tex;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            System.IO.File.WriteAllBytes(chemin, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(chemin);
            var imp = (TextureImporter)AssetImporter.GetAtPath(chemin);
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        }

        /// <summary>
        /// Materiau « allume » du village : non eclaire (Unlit), donc toujours a pleine luminosite, jour comme nuit,
        /// et dessine apres le voile de nuit. Sans post-process sur Quest 2, une emission HDR ne brillerait pas davantage.
        /// Le materiau d'origine de l'equipe n'est pas modifie.
        /// </summary>
        static Material AllumeIntense(string nom, Color couleur)
        {
            Material m = Unlit(nom, couleur);
            m.renderQueue = FileApresVoile;
            return m;
        }

        static Shader ShaderLit()
        {
            Shader s = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.defaultShader : null;
            return s != null ? s : Shader.Find("Universal Render Pipeline/Lit");
        }

        static Material Enregistrer(string nom, Shader shader, System.Action<Material> config)
        {
            string chemin = DossierMateriaux + "/" + nom + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat == null)
            {
                mat = new Material(shader) { name = nom };
                AssetDatabase.CreateAsset(mat, chemin);
            }
            else mat.shader = shader;
            config(mat);
            EditorUtility.SetDirty(mat);
            materiaux[nom] = mat;
            return mat;
        }

        static Material Mat(string nom, Color c, Color? emission = null)
        {
            return Enregistrer(nom, ShaderLit(), m =>
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                m.color = c;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);
                if (emission.HasValue)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emission.Value);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                else
                {
                    m.EnableKeyword("_EMISSION"); // permet aux placeholders de briller via MaterialPropertyBlock
                    m.SetColor("_EmissionColor", Color.black);
                }
            });
        }

        static Material Unlit(string nom, Color c)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            return Enregistrer(nom, s, m =>
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                m.color = c;
            });
        }

        static Material Particules(string nom, Color c)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            return Enregistrer(nom, s, m =>
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            });
        }

        // ================================================================== primitives

        static GameObject Prim(PrimitiveType type, string nom, Transform parent, Vector3 posLocale, Vector3 echelle, string materiau, bool collider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = nom;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = posLocale;
            go.transform.localScale = echelle;
            if (materiau != null) go.GetComponent<Renderer>().sharedMaterial = materiaux[materiau];
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static GameObject Vide(string nom, Transform parent, Vector3 posLocale)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = posLocale;
            return go;
        }

        static TextMeshPro Texte(string nom, Transform parent, Vector3 posLocale, string contenu, float taille, Vector2 cadre, Color couleur,
                                 TextAlignmentOptions alignement = TextAlignmentOptions.Center)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = posLocale;
            var t = go.AddComponent<TextMeshPro>();
            t.text = contenu;
            t.fontSize = taille;
            t.color = couleur;
            t.alignment = alignement;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.rectTransform.sizeDelta = cadre;
            t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            ChartePolicesBuilder.Attacher(t); // police selon le role (charte ChartePolices)
            return t;
        }

        /// <summary>Barre a pivot en bas : on fait varier l'echelle Y du pivot.</summary>
        static Transform Barre(string nom, Transform parent, Vector3 posLocale, float largeur, float hauteur, string materiau, out Renderer rendu)
        {
            GameObject pivot = Vide(nom, parent, posLocale);
            pivot.transform.localScale = new Vector3(largeur, hauteur, 0.01f);
            rendu = Prim(PrimitiveType.Cube, nom + "_Visuel", pivot.transform, new Vector3(0f, 0.5f, 0f), Vector3.one, materiau).GetComponent<Renderer>();
            return pivot.transform;
        }

        static void Orienter(Transform t, Vector3 versLeJoueurDepuis)
        {
            Vector3 dir = t.position - versLeJoueurDepuis;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        // ================================================================== ambiance (nuit, coupure) et infos des sources

        static Phase1Ambiance CreerAmbiance(Transform parent)
        {
            var go = Vide("PH_Ambiance", parent, Vector3.zero);
            var voile = Prim(PrimitiveType.Sphere, "PH_VoileNuit", go.transform, Vector3.zero, Vector3.one * 0.5f, "PH_M_Voile");
            var r = voile.GetComponent<Renderer>();
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var ambiance = go.AddComponent<Phase1Ambiance>();
            Set(ambiance, "voile", r);
            return ambiance;
        }

        static SourceInfoPanel CreerPanneauInfos(Transform parent)
        {
            var go = Vide("PH_InfoSource", parent, Vector3.zero);
            // Carte de source (prefab PH_CarteSource + asset Phase1_CartesSources : crees une fois, jamais ecrases).
            // Le panneau est oriente comme le regard (+Z vers l'avant), pivot en bas : la carte se pose au-dessus de la source.
            var prefabCarte = CarteSourceBuilder.ChargerOuCreerPrefab();
            var carte = (GameObject)PrefabUtility.InstantiatePrefab(prefabCarte, go.transform);
            carte.name = "Panneau";
            var panneau = carte.transform;
            var info = go.AddComponent<SourceInfoPanel>();
            Set(info, "panneau", panneau);
            Set(info, "carte", carte.GetComponent<CarteSourceUI>());
            Set(info, "style", CarteSourceBuilder.ChargerOuCreerStyle());
            panneau.gameObject.SetActive(false);
            return info;
        }

        // ================================================================== ville

        static Vector3 departInterconnexion;

        /// <summary>
        /// Branche la ville de la scene. Priorite au village de la maquette (PB05.1, composant VilleMaquetteLumieres) :
        /// il n'est pas modifie, un objet Phase1_LumieresVille le pilote. Sinon, le prefab de secours PH_Ville est instancie.
        /// </summary>
        static void BrancherVille(Transform racine, Scene scene, out CityLights lumieres, out Transform ancrage, out GameObject toits, out Vector3 depart)
        {
            Olivini.VilleMaquetteLumieres village = Object.FindObjectsByType<Olivini.VilleMaquetteLumieres>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID)
                .FirstOrDefault(v => v.gameObject.scene == scene);
            if (village == null)
            {
                Debug.LogWarning("[Phase 1] Village P_Ville_Maquette introuvable dans la scene : utilisation du prefab de secours PH_Ville.");
                var ville = (GameObject)PrefabUtility.InstantiatePrefab(CreerPrefabVille(), scene);
                ville.transform.SetParent(racine, false);
                ville.transform.position = PositionVille;
                lumieres = ville.GetComponent<CityLights>();
                ancrage = ville.transform.Find("Ancrage");
                toits = ville.transform.Find("ToitsSolaires").gameObject;
                depart = PositionVille + new Vector3(0.28f, 0.01f, 0.1f);
                return;
            }

            Transform tv = village.transform;
            Bounds plateau = BoundsEnfant(tv, "Plateau", out bool plateauTrouve);
            if (!plateauTrouve) plateau = BoundsDe(tv);

            var go = Vide("Phase1_LumieresVille", racine, Vector3.zero);
            go.transform.position = plateau.center;
            lumieres = go.AddComponent<CityLights>();

            // Fenetres et lampes allumees : materiaux Unlit a pleine luminosite, dessines par-dessus la nuit
            // (override sur l'instance de scene ; le prefab et les materiaux de l'equipe ne sont pas modifies).
            var soVillage = new SerializedObject(village);
            soVillage.FindProperty("fenetreAllumee").objectReferenceValue = AllumeIntense("PH_M_Ville_FenetreAllumeeForte", new Color(1f, 0.9f, 0.55f));
            soVillage.FindProperty("lampeAllumee").objectReferenceValue = AllumeIntense("PH_M_Ville_LampeAllumeeForte", new Color(1f, 0.96f, 0.8f));
            soVillage.ApplyModifiedPropertiesWithoutUndo();

            // Une petite lueur nette autour de chaque lampe (pas de halo au sol, qui faisait un effet de brouillard).
            var halos = new List<Object>();
            for (int q = 1; q <= village.NombreQuartiers; q++)
                halos.Add(CreerLueurs(go.transform, Trouver(tv, "Lampes_Q" + q), "PH_LueursQuartier_" + q));

            var so = new SerializedObject(lumieres);
            so.FindProperty("villeMaquette").objectReferenceValue = village;
            so.FindProperty("materiauEteint").objectReferenceValue = materiaux["PH_M_FenetreEteinte"];
            so.FindProperty("origineOnde").objectReferenceValue = Trouver(tv, "Ancre_CableInterconnexion");
            SerializedProperty listeHalos = so.FindProperty("halosQuartiers");
            listeHalos.arraySize = halos.Count;
            for (int i = 0; i < halos.Count; i++) listeHalos.GetArrayElementAtIndex(i).objectReferenceValue = halos[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            // Ancrage des liens source -> ville : bord du plateau cote socles.
            ancrage = Vide("PH_AncrageVille", racine, Vector3.zero).transform;
            ancrage.position = new Vector3(plateau.center.x, plateau.max.y + 0.01f, plateau.min.z + 0.04f);

            Transform cable = Trouver(tv, "Ancre_CableInterconnexion");
            depart = cable != null ? cable.position + new Vector3(0f, 0.01f, 0f) : new Vector3(plateau.max.x, plateau.max.y + 0.01f, plateau.center.z);

            toits = CreerToitsSolaires(racine, tv, plateau);
        }

        /// <summary>
        /// Lueurs des lampes d'un quartier : les sommets du mesh « Lampes_Qn » sont regroupes par proximite
        /// (un groupe = une tete de lampe) et chaque lampe recoit une particule fixe (LueursLampadaires).
        /// </summary>
        static GameObject CreerLueurs(Transform parent, Transform lampes, string nom)
        {
            MeshFilter mf = lampes != null ? lampes.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return null;
            const float rayon = 0.008f;
            var centres = new List<Vector3>();
            var nombres = new List<int>();
            foreach (Vector3 local in mf.sharedMesh.vertices)
            {
                Vector3 w = lampes.TransformPoint(local);
                int i = centres.FindIndex(c => (c - w).sqrMagnitude < rayon * rayon);
                if (i < 0) { centres.Add(w); nombres.Add(1); continue; }
                centres[i] = (centres[i] * nombres[i] + w) / (nombres[i] + 1);
                nombres[i]++;
            }

            var go = Vide(nom, parent, Vector3.zero);
            go.transform.position = lampes.GetComponent<Renderer>().bounds.center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startSpeed = 0f;
            main.startLifetime = 1e6f;
            main.gravityModifier = 0f;
            main.maxParticles = Mathf.Max(1, centres.Count);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.enabled = false;
            var forme = ps.shape;
            forme.enabled = false;
            var rendu = go.GetComponent<ParticleSystemRenderer>();
            rendu.sharedMaterial = materiaux["PH_M_LueurLampe"];
            rendu.renderMode = ParticleSystemRenderMode.Billboard;
            rendu.shadowCastingMode = ShadowCastingMode.Off;
            rendu.receiveShadows = false;
            rendu.lightProbeUsage = LightProbeUsage.Off;
            rendu.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var lueurs = go.AddComponent<LueursLampadaires>();
            var so = new SerializedObject(lueurs);
            SerializedProperty liste = so.FindProperty("positions");
            liste.arraySize = centres.Count;
            for (int i = 0; i < centres.Count; i++) liste.GetArrayElementAtIndex(i).vector3Value = go.transform.InverseTransformPoint(centres[i]);
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        /// <summary>
        /// 5e socle, pour l'usine a charbon : copie du dernier socle de l'equipe, posee sur le terrain de la maquette
        /// (meme hauteur au-dessus du sol que le socle copie). Rien n'est fait s'il existe deja.
        /// </summary>
        static void AssurerSocleCharbon(Scene scene)
        {
            List<XRSocketInteractor> sockets = Object.FindObjectsByType<XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID)
                .Where(s => s.gameObject.scene == scene && s.name.StartsWith("SnapPoint")).OrderBy(s => s.name).ToList();
            if (sockets.Count == 0 || sockets.Any(s => s.name == NomSocleCharbon)) return;
            Transform modele = sockets[sockets.Count - 1].transform;
            GameObject copie = Object.Instantiate(modele.gameObject, modele.parent);
            copie.name = NomSocleCharbon;
            Physics.SyncTransforms();
            float sol(Vector3 p) => Physics.Raycast(new Vector3(p.x, p.y + 1f, p.z), Vector3.down, out RaycastHit h, 2f) ? h.point.y : p.y;
            Vector3 cible = new Vector3(PositionSocleCharbon.x, modele.position.y, PositionSocleCharbon.y);
            cible.y = modele.position.y + (sol(cible) - sol(modele.position));
            copie.transform.SetPositionAndRotation(cible, modele.rotation);
        }

        /// <summary>
        /// Usine a charbon posee par le joueur en fin de phase : SourceToken (Charbon) sur Usine_Charbon, socle SnapPoint (4)
        /// reserve a elle seule et retire de la liste des socles des essais. Idempotent.
        /// </summary>
        public static bool BrancherUsineCharbon(Scene scene, Phase1Director director)
        {
            XRSocketInteractor socket = Object.FindObjectsByType<XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID)
                .FirstOrDefault(s => s.gameObject.scene == scene && s.name == NomSocleCharbon);
            GameObject usine = GameObject.Find(NomUsineCharbon);
            if (socket == null || usine == null)
            {
                Debug.LogWarning($"[Phase 1] Usine a charbon non branchee : {(socket == null ? NomSocleCharbon : NomUsineCharbon)} introuvable.");
                return false;
            }
            // Reconstruction complete : socle prepare comme les autres. Branchement seul : socle deja prepare, garde tel quel.
            SourceSocket socle = materiaux.ContainsKey("PH_M_Halo") ? PreparerSocle(socket) : socket.GetComponent<SourceSocket>();
            if (socle == null) { Debug.LogWarning($"[Phase 1] {NomSocleCharbon} n'est pas encore un socle de la phase 1 : relancer l'integration complete."); return false; }
            socle.DefinirRestriction(RestrictionSocle.SeulementLaListe, new[] { EnergySource.Charbon }, true);
            EditorUtility.SetDirty(socle);
            SourceToken token = PreparerSource(NomUsineCharbon, EnergySource.Charbon);

            var so = new SerializedObject(director);
            SerializedProperty liste = so.FindProperty("socles");
            for (int i = liste.arraySize - 1; i >= 0; i--)
                if (liste.GetArrayElementAtIndex(i).objectReferenceValue == socle) liste.DeleteArrayElementAtIndex(i);
            so.FindProperty("usineCharbon").objectReferenceValue = token;
            so.FindProperty("socleCharbon").objectReferenceValue = socle;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        [MenuItem("Vulg'elec/Phase 1/Brancher l'usine a charbon (fin de phase)")]
        public static void MenuUsineCharbon()
        {
            if (SceneManager.GetActiveScene().path != CheminScene) { Debug.LogWarning("[Phase 1] Ouvrir « Phase1_MixEnergetique » d'abord."); return; }
            var director = Object.FindFirstObjectByType<Phase1Director>(FindObjectsInactive.Include);
            if (director == null) { Debug.LogWarning("[Phase 1] Aucun Phase1Director dans la scene."); return; }
            if (BrancherUsineCharbon(SceneManager.GetActiveScene(), director))
            {
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                Debug.Log("[Phase 1] Usine a charbon branchee : sauvegarder la scene (Ctrl+S).");
            }
        }

        /// <summary>Panneaux solaires de l'epilogue, poses sur les toits du village (lancer de rayons sur les batiments).</summary>
        static GameObject CreerToitsSolaires(Transform racine, Transform village, Bounds plateau)
        {
            var toits = Vide("PH_ToitsSolaires", racine, Vector3.zero);
            toits.transform.position = plateau.center;
            var temporaires = new List<MeshCollider>();
            var cibles = new List<Collider>();
            foreach (MeshFilter mf in village.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.name.StartsWith("Batiments_Q") && mf.name != "Mairie" && mf.name != "Ecole") continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                temporaires.Add(mc);
                cibles.Add(mc);
            }
            Physics.SyncTransforms();

            float cote = Mathf.Max(0.012f, Mathf.Min(plateau.size.x, plateau.size.z) * 0.04f);
            var poses = new List<Vector3>();
            int n = 0;
            const int grille = 18;
            for (int i = 0; i < grille && n < 14; i++)
            for (int j = 0; j < grille && n < 14; j++)
            {
                // Grille decalee pour repartir les panneaux sur tout le village.
                float u = (i + 0.5f) / grille, v = ((j * 7 + i * 3) % grille + 0.5f) / grille;
                Vector3 haut = new Vector3(Mathf.Lerp(plateau.min.x, plateau.max.x, u), plateau.max.y + 0.5f, Mathf.Lerp(plateau.min.z, plateau.max.z, v));
                RaycastHit meilleur = default;
                bool touche = false;
                foreach (Collider c in cibles)
                    if (c.Raycast(new Ray(haut, Vector3.down), out RaycastHit h, 1f) && (!touche || h.distance < meilleur.distance)) { meilleur = h; touche = true; }
                if (!touche || meilleur.point.y < plateau.max.y + 0.015f || Vector3.Angle(meilleur.normal, Vector3.up) > 50f) continue;
                if (poses.Any(p => Vector3.Distance(p, meilleur.point) < cote * 3f)) continue;
                poses.Add(meilleur.point);
                var p2 = Prim(PrimitiveType.Cube, "PanneauToit_" + n, toits.transform, Vector3.zero, new Vector3(cote, 0.002f, cote * 1.4f), "PH_M_PanneauSolaireToit");
                p2.transform.position = meilleur.point + meilleur.normal * 0.002f;
                p2.transform.rotation = Quaternion.FromToRotation(Vector3.up, meilleur.normal);
                n++;
            }
            foreach (MeshCollider mc in temporaires) Object.DestroyImmediate(mc);
            if (n == 0) Debug.LogWarning("[Phase 1] Aucun toit trouve pour les panneaux solaires de l'epilogue.");
            toits.SetActive(false);
            return toits;
        }

        static Transform Trouver(Transform parent, string nom)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true)) if (t.name == nom) return t;
            return null;
        }

        static Bounds BoundsEnfant(Transform parent, string nom, out bool trouve)
        {
            Transform t = Trouver(parent, nom);
            Renderer r = t != null ? t.GetComponent<Renderer>() : null;
            trouve = r != null;
            return trouve ? r.bounds : default;
        }

        static Bounds BoundsDe(Transform racine)
        {
            Renderer[] rs = racine.GetComponentsInChildren<Renderer>(true);
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(racine.position, Vector3.zero);
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------ prefab de secours PH_Ville

        static GameObject CreerPrefabVille()
        {
            var racine = new GameObject("PH_Ville");
            var lights = racine.AddComponent<CityLights>();
            Prim(PrimitiveType.Cube, "Sol", racine.transform, new Vector3(0f, 0.0025f, 0f), new Vector3(0.56f, 0.005f, 0.46f), "PH_M_Sol");
            Vide("Ancrage", racine.transform, new Vector3(-0.2f, 0.03f, -0.2f));

            var groupes = new List<CityLights.LightGroup>
            {
                new CityLights.LightGroup { nom = "Quartier ouest (s'eteint)", sEteintEnCoupure = true },
                new CityLights.LightGroup { nom = "Quartier est (s'eteint)", sEteintEnCoupure = true },
                new CityLights.LightGroup { nom = "Centre - hopital (reste allume)", sEteintEnCoupure = false },
            };
            var visuels = Vide("Visuels", racine.transform, Vector3.zero).transform;
            var toits = Vide("ToitsSolaires", racine.transform, Vector3.zero);

            // Quartier ouest (cote joueur)
            Maison(visuels, toits.transform, groupes[0], "Maison_O1", new Vector3(-0.2f, 0f, -0.14f), 0.07f, 0.06f, true);
            Maison(visuels, toits.transform, groupes[0], "Maison_O2", new Vector3(-0.2f, 0f, 0.0f), 0.07f, 0.07f, false);
            Maison(visuels, toits.transform, groupes[0], "Maison_O3", new Vector3(-0.2f, 0f, 0.14f), 0.07f, 0.06f, true);
            Lampadaire(visuels, groupes[0], "Lampadaire_O1", new Vector3(-0.12f, 0f, -0.07f));
            Lampadaire(visuels, groupes[0], "Lampadaire_O2", new Vector3(-0.12f, 0f, 0.07f));
            // Quartier est
            Immeuble(visuels, groupes[1], "Immeuble_E1", new Vector3(0.17f, 0f, -0.12f), 0.07f, 0.16f);
            Maison(visuels, toits.transform, groupes[1], "Maison_E2", new Vector3(0.18f, 0f, 0.03f), 0.07f, 0.06f, false);
            Maison(visuels, toits.transform, groupes[1], "Maison_E3", new Vector3(0.18f, 0f, 0.16f), 0.07f, 0.06f, false);
            Lampadaire(visuels, groupes[1], "Lampadaire_E1", new Vector3(0.09f, 0f, -0.03f));
            Lampadaire(visuels, groupes[1], "Lampadaire_E2", new Vector3(0.09f, 0f, 0.1f));
            // Centre : hopital (reste alimente en priorite)
            Immeuble(visuels, groupes[2], "Hopital_C1", new Vector3(0f, 0f, 0.04f), 0.1f, 0.1f);
            Prim(PrimitiveType.Cube, "Croix_H", visuels, new Vector3(-0.051f, 0.085f, 0.04f), new Vector3(0.002f, 0.025f, 0.008f), "PH_M_Halo");
            Prim(PrimitiveType.Cube, "Croix_V", visuels, new Vector3(-0.051f, 0.085f, 0.04f), new Vector3(0.002f, 0.008f, 0.025f), "PH_M_Halo");
            Lampadaire(visuels, groupes[2], "Lampadaire_C1", new Vector3(0f, 0f, -0.1f));
            Lampadaire(visuels, groupes[2], "Lampadaire_C2", new Vector3(0.0f, 0f, 0.17f));

            var label = Texte("Nom", racine.transform, new Vector3(0f, 0.2f, 0f), "Ville", 0.35f, new Vector2(0.4f, 0.08f), Color.white);
            label.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            toits.SetActive(false);

            var so = new SerializedObject(lights);
            so.FindProperty("materiauEteint").objectReferenceValue = materiaux["PH_M_FenetreEteinte"];
            so.ApplyModifiedPropertiesWithoutUndo();
            // Les groupes contiennent des listes de references : on les assigne directement puis on enregistre.
            var champ = typeof(CityLights).GetField("groupes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            champ.SetValue(lights, groupes);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(racine, CheminVille);
            Object.DestroyImmediate(racine);
            return prefab;
        }

        static void Maison(Transform parent, Transform toits, CityLights.LightGroup groupe, string nom, Vector3 pos, float cote, float hauteur, bool toitSolaire)
        {
            var m = Vide(nom, parent, pos).transform;
            Prim(PrimitiveType.Cube, "Murs", m, new Vector3(0f, hauteur / 2f + 0.005f, 0f), new Vector3(cote, hauteur, cote), "PH_M_Batiment");
            var toit = Prim(PrimitiveType.Cube, "Toit", m, new Vector3(0f, hauteur + 0.005f, 0f), new Vector3(cote * 0.72f, cote * 0.72f, cote * 1.05f), "PH_M_Toit");
            toit.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Fenetres(m, groupe, cote, hauteur, 1);
            if (toitSolaire)
            {
                var p = Prim(PrimitiveType.Cube, nom + "_PanneauToit", toits, pos + new Vector3(-cote * 0.2f, hauteur + 0.022f, 0f),
                    new Vector3(cote * 0.45f, 0.003f, cote * 0.8f), "PH_M_PanneauSolaireToit");
                p.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
        }

        static void Immeuble(Transform parent, CityLights.LightGroup groupe, string nom, Vector3 pos, float cote, float hauteur)
        {
            var m = Vide(nom, parent, pos).transform;
            Prim(PrimitiveType.Cube, "Murs", m, new Vector3(0f, hauteur / 2f + 0.005f, 0f), new Vector3(cote, hauteur, cote), "PH_M_Batiment");
            Prim(PrimitiveType.Cube, "Toit", m, new Vector3(0f, hauteur + 0.007f, 0f), new Vector3(cote * 1.05f, 0.005f, cote * 1.05f), "PH_M_Poteau");
            Fenetres(m, groupe, cote, hauteur, Mathf.Max(1, Mathf.RoundToInt(hauteur / 0.04f)));
        }

        /// <summary>Deux fenetres par face et par etage, sur les quatre faces.</summary>
        static void Fenetres(Transform m, CityLights.LightGroup groupe, float cote, float hauteur, int etages)
        {
            float f = cote * 0.22f;
            for (int e = 0; e < etages; e++)
            {
                float y = 0.005f + hauteur * (e + 0.55f) / etages;
                for (int face = 0; face < 4; face++)
                {
                    Quaternion rot = Quaternion.Euler(0f, 90f * face, 0f);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector3 p = rot * new Vector3(k * cote * 0.22f, 0f, -cote / 2f - 0.0015f);
                        p.y = y;
                        var w = Prim(PrimitiveType.Cube, $"Fenetre_{e}_{face}_{k}", m, p, Vector3.one, "PH_M_FenetreAllumee");
                        w.transform.localRotation = rot;
                        w.transform.localScale = new Vector3(f, f * 1.1f, 0.003f);
                        groupe.renderers.Add(w.GetComponent<Renderer>());
                    }
                }
            }
        }

        static void Lampadaire(Transform parent, CityLights.LightGroup groupe, string nom, Vector3 pos)
        {
            var l = Vide(nom, parent, pos).transform;
            Prim(PrimitiveType.Cylinder, "Poteau", l, new Vector3(0f, 0.04f, 0f), new Vector3(0.006f, 0.04f, 0.006f), "PH_M_Poteau");
            var tete = Prim(PrimitiveType.Sphere, "Lampe", l, new Vector3(0f, 0.085f, 0f), Vector3.one * 0.018f, "PH_M_LampadaireAllume");
            groupe.renderers.Add(tete.GetComponent<Renderer>());
        }

        // ================================================================== sources et socles

        static SourceToken PreparerSource(string nom, EnergySource type)
        {
            GameObject go = GameObject.Find(nom);
            if (go == null) throw new System.Exception("[Phase 1] Source introuvable dans la scene : " + nom);
            var token = go.GetComponent<SourceToken>();
            if (token == null) token = go.AddComponent<SourceToken>();
            Set(token, "source", type);
            return token;
        }

        static Transform CreerHalo(Transform parent, SourceToken s)
        {
            Bounds b = s.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            float d = Mathf.Max(b.size.x, b.size.z) + 0.03f;
            var halo = Prim(PrimitiveType.Cylinder, "PH_Halo_" + s.Source, parent, Vector3.zero, new Vector3(d, 0.0008f, d), "PH_M_Halo");
            halo.transform.position = new Vector3(b.center.x, b.min.y - 0.0004f, b.center.z);
            return halo.transform;
        }

        static SourceSocket PreparerSocle(XRSocketInteractor socket)
        {
            var socle = socket.GetComponent<SourceSocket>();
            if (socle == null) socle = socket.gameObject.AddComponent<SourceSocket>();
            Transform marqueur = socket.transform.Find("SnapMarker");
            Transform ancien = socket.transform.Find("PH_LienVille");
            if (ancien != null) Object.DestroyImmediate(ancien.gameObject);
            var lien = new GameObject("PH_LienVille");
            lien.transform.SetParent(socket.transform, false);
            var lr = lien.AddComponent<LineRenderer>();
            lr.sharedMaterial = materiaux["PH_M_Halo"];
            lr.widthMultiplier = 0.006f;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.enabled = false;
            if (marqueur != null) Set(socle, "indicateur", marqueur.GetComponent<Renderer>());
            Set(socle, "lienVille", lr);
            Transform attache = socket.attachTransform != null ? socket.attachTransform : socket.transform.Find("SnapAttach");
            Set(socle, "pointDeFixation", attache);
            // Socle sans collider ni zone de detection : la pose se fait par la distance, au relachement.
            foreach (Collider c in socket.GetComponents<Collider>()) Object.DestroyImmediate(c);
            socket.enabled = false;
            return socle;
        }

        // ================================================================== bouton de lancement

        static LaunchButton CreerBoutonLancement(Transform parent, out Transform halo)
        {
            var racine = Vide("PH_BoutonLancement", parent, Vector3.zero);
            racine.transform.position = PositionBouton;
            Prim(PrimitiveType.Cylinder, "Socle", racine.transform, new Vector3(0f, 0.008f, 0f), new Vector3(0.1f, 0.008f, 0.1f), "PH_M_Socle");
            var haloGo = Prim(PrimitiveType.Cylinder, "PH_HaloBouton", racine.transform, new Vector3(0f, 0.0006f, 0f), new Vector3(0.13f, 0.0005f, 0.13f), "PH_M_Halo");
            halo = haloGo.transform;

            // Capuchon : partie mobile qui s'enfonce. Collider genereux pour viser ou pousser facilement.
            var capuchon = Vide("Capuchon", racine.transform, new Vector3(0f, 0.016f, 0f));
            var dessus = Prim(PrimitiveType.Cylinder, "Dessus", capuchon.transform, new Vector3(0f, 0.008f, 0f), new Vector3(0.065f, 0.008f, 0.065f), "PH_M_Bouton");
            var col = capuchon.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.008f, 0f);
            col.size = new Vector3(0.075f, 0.02f, 0.075f);

            var t = Texte("Etiquette", racine.transform, new Vector3(0f, 0.095f, 0f), "Lancer la journée\n(appuie)", 0.2f, new Vector2(0.25f, 0.06f), Color.white);
            t.transform.localRotation = Quaternion.Euler(30f, 90f, 0f);

            // Appui au doigt (poke, vers le bas) ou au rayon + gachette.
            var interactable = capuchon.AddComponent<XRSimpleInteractable>();
            var filtre = capuchon.AddComponent<XRPokeFilter>();
            var so = new SerializedObject(filtre);
            SerializedProperty direction = so.FindProperty("m_PokeConfiguration.m_ConstantValue.m_PokeDirection");
            int bas = System.Array.IndexOf(direction.enumNames, "NegativeY");
            if (bas >= 0) direction.enumValueIndex = bas;
            so.FindProperty("m_PokeConfiguration.m_ConstantValue.m_PokeAngleThreshold").floatValue = 60f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var bouton = racine.AddComponent<LaunchButton>();
            Set(bouton, "interactable", interactable);
            Set(bouton, "capuchon", capuchon.transform);
            SetListe(bouton, "surbrillance", new List<Object> { dessus.GetComponent<Renderer>() });
            return bouton;
        }

        // ================================================================== tableau de bord

        static Phase1Hud CreerTableauDeBord(Transform parent, out Transform remplissageLac, out TMP_Text texteLac)
        {
            var racine = Vide("PH_TableauDeBord", parent, Vector3.zero).transform;
            racine.position = PositionTableau;
            racine.rotation = Quaternion.Euler(0f, 90f, 0f); // lisible depuis le cote des sources (vers +X)
            Prim(PrimitiveType.Quad, "Fond", racine, new Vector3(0f, 0f, 0.01f), new Vector3(1.4f, 0.8f, 1f), "PH_M_Panneau");

            var horloge = Texte("Horloge", racine, new Vector3(-0.38f, 0.32f, 0f), "J1 12 h 00", 0.7f, new Vector2(0.6f, 0.11f), Color.white, TextAlignmentOptions.Left);
            var meteo = Texte("Meteo", racine, new Vector3(0.3f, 0.32f, 0f), "Ensoleillé · vent fort", 0.38f, new Vector2(0.75f, 0.1f), new Color(0.8f, 0.9f, 1f), TextAlignmentOptions.Right);

            // Graphe : origine en bas a gauche.
            var graphe = Vide("Graphe", racine, new Vector3(-0.64f, -0.33f, -0.002f)).transform;
            var axeX = Prim(PrimitiveType.Quad, "AxeX", graphe, new Vector3(0.4f, -0.003f, 0f), new Vector3(0.8f, 0.004f, 1f), "PH_M_Ligne");
            var axeY = Prim(PrimitiveType.Quad, "AxeY", graphe, new Vector3(-0.002f, 0.21f, 0f), new Vector3(0.004f, 0.42f, 1f), "PH_M_Ligne");
            Texte("Legende", graphe, new Vector3(0.4f, 0.47f, 0f), "<color=#40D959>Production</color>   <color=#FFD966>Consommation</color>", 0.26f, new Vector2(0.8f, 0.06f), Color.white);
            Texte("Debut", graphe, new Vector3(0.05f, -0.03f, 0f), "J1 12 h", 0.2f, new Vector2(0.2f, 0.04f), Color.gray);
            Texte("Fin", graphe, new Vector3(0.75f, -0.03f, 0f), "J3 00 h", 0.2f, new Vector2(0.2f, 0.04f), Color.gray);
            LineRenderer courbe(string nom)
            {
                var go = Vide(nom, graphe, Vector3.zero);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.sharedMaterial = materiaux["PH_M_Ligne"];
                lr.widthMultiplier = 0.007f;
                lr.positionCount = 0;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.alignment = LineAlignment.TransformZ;
                return lr;
            }
            var lrProd = courbe("CourbeProduction");
            var lrConso = courbe("CourbeConsommation");

            // Jauge production / consommation.
            var jauge = Vide("Jauge", racine, new Vector3(0.33f, -0.33f, -0.002f)).transform;
            var cadre = Prim(PrimitiveType.Quad, "Cadre", jauge, new Vector3(0f, 0.22f, 0.004f), new Vector3(0.3f, 0.5f, 1f), "PH_M_Jauge");
            var barreProd = Barre("BarreProduction", jauge, new Vector3(-0.07f, 0f, 0f), 0.08f, 0.2f, "PH_M_Jauge", out Renderer rProd);
            var barreConso = Barre("BarreConsommation", jauge, new Vector3(0.07f, 0f, 0f), 0.08f, 0.2f, "PH_M_Jauge", out Renderer rConso);
            var vProd = Texte("ValeurProduction", jauge, new Vector3(-0.07f, -0.05f, 0f), "Production\n0", 0.17f, new Vector2(0.14f, 0.07f), Color.white);
            var vConso = Texte("ValeurConsommation", jauge, new Vector3(0.07f, -0.05f, 0f), "Consommation\n0", 0.17f, new Vector2(0.14f, 0.07f), Color.white);

            // Jauge du lac.
            var lac = Vide("Lac", racine, new Vector3(0.6f, -0.33f, -0.002f)).transform;
            Prim(PrimitiveType.Quad, "Cuve", lac, new Vector3(0f, 0.2f, 0.004f), new Vector3(0.1f, 0.42f, 1f), "PH_M_Jauge");
            remplissageLac = Barre("Eau", lac, new Vector3(0f, 0f, 0f), 0.08f, 0.4f, "PH_M_Fleche", out _);
            texteLac = Texte("TexteLac", lac, new Vector3(0f, -0.05f, 0f), "Lac du barrage", 0.15f, new Vector2(0.18f, 0.07f), Color.white);

            // Bandeau d'evenement (coupure).
            var bandeau = Vide("Evenement", racine, new Vector3(-0.24f, 0.07f, -0.006f));
            Prim(PrimitiveType.Quad, "Fond", bandeau.transform, new Vector3(0f, 0f, 0.002f), new Vector3(0.82f, 0.25f, 1f), "PH_M_Bandeau");
            var texteEvt = Texte("Texte", bandeau.transform, Vector3.zero, "COUPURE !", 0.3f, new Vector2(0.78f, 0.23f), Color.white);
            bandeau.SetActive(false);

            var hud = racine.gameObject.AddComponent<Phase1Hud>();
            Set(hud, "horloge", horloge);
            Set(hud, "meteo", meteo);
            Set(hud, "barreProduction", barreProd);
            Set(hud, "barreConsommation", barreConso);
            Set(hud, "rendererProduction", rProd);
            Set(hud, "rendererConsommation", rConso);
            Set(hud, "cadreJauge", cadre.GetComponent<Renderer>());
            Set(hud, "valeurProduction", vProd);
            Set(hud, "valeurConsommation", vConso);
            Set(hud, "hauteurBarre", 0.42f);
            Set(hud, "courbeProduction", lrProd);
            Set(hud, "courbeConsommation", lrConso);
            Set(hud, "tailleGraphe", new Vector2(0.8f, 0.42f));
            Set(hud, "bandeauEvenement", bandeau);
            Set(hud, "texteEvenement", texteEvt);
            return hud;
        }

        // ================================================================== ciel, lac, production, interconnexion

        static Phase1World CreerMonde(Transform parent, Transform remplissageLac, TMP_Text texteLac)
        {
            var racine = Vide("PH_Ciel", parent, Vector3.zero).transform;
            racine.position = PositionCiel;
            racine.rotation = Quaternion.Euler(0f, 90f, 0f);
            var fond = Prim(PrimitiveType.Quad, "Fond", racine, new Vector3(0f, 0f, 0.02f), new Vector3(2.6f, 1.1f, 1f), "PH_M_Ciel");
            var pivot = Vide("PivotSoleil", racine, new Vector3(0f, -0.55f, 0f)).transform;
            var soleil = Prim(PrimitiveType.Sphere, "Soleil", pivot, new Vector3(0f, 0.95f, -0.01f), Vector3.one * 0.14f, "PH_M_Soleil");
            var lune = Prim(PrimitiveType.Sphere, "Lune", racine, new Vector3(0.7f, 0.3f, -0.01f), Vector3.one * 0.09f, "PH_M_Lune");
            var nuages = Vide("Nuages", racine, Vector3.zero);
            for (int i = 0; i < 6; i++)
                Prim(PrimitiveType.Sphere, "Nuage" + i, nuages.transform, new Vector3(-1.0f + i * 0.4f, 0.32f + 0.06f * Mathf.Sin(i * 2.1f), -0.03f),
                    new Vector3(0.32f, 0.12f, 0.05f), "PH_M_Nuage");
            nuages.SetActive(false);

            // La pluie, les nuages et le vent au-dessus de la maquette sont crees par MeteoMaquetteBuilder (voir Construire).

            // Interconnexion : de la ville vers le bord de la maquette (« pays voisins »).
            var interco = Vide("PH_Interconnexion", parent, Vector3.zero).transform;
            Vector3 a = departInterconnexion;
            Vector3 b = BordInterconnexion;
            interco.position = a;
            interco.rotation = Quaternion.LookRotation(b - a, Vector3.up) * Quaternion.Euler(0f, -90f, 0f); // +X local = vers l'exterieur
            float longueur = Vector3.Distance(a, b);
            var cable = Prim(PrimitiveType.Cylinder, "Cable", interco, new Vector3(longueur / 2f, 0f, 0f), new Vector3(0.008f, longueur / 2f, 0.008f), "PH_M_Cable");
            cable.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var fleche = Prim(PrimitiveType.Cube, "FlecheExport", interco, new Vector3(0.05f, 0.015f, 0f), new Vector3(0.04f, 0.01f, 0.02f), "PH_M_Fleche");
            fleche.SetActive(false);
            var borne = Prim(PrimitiveType.Cube, "Borne", interco, new Vector3(longueur, 0.02f, 0f), new Vector3(0.03f, 0.05f, 0.03f), "PH_M_Gaz");
            var etiquette = Texte("Etiquette", interco, new Vector3(longueur, 0.08f, 0f), "Vers les pays voisins", 0.18f, new Vector2(0.3f, 0.05f), Color.white);
            etiquette.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            var monde = racine.gameObject.AddComponent<Phase1World>();
            Set(monde, "fondCiel", fond.GetComponent<Renderer>());
            Set(monde, "pivotSoleil", pivot);
            Set(monde, "soleil", soleil.GetComponent<Renderer>());
            Set(monde, "lune", lune);
            Set(monde, "nuages", nuages);
            var lumiere = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID).FirstOrDefault(l => l.type == LightType.Directional);
            Set(monde, "lumiereSoleil", lumiere);

            // L'eau ne baisse plus d'un bloc : NiveauRiviere la baisse cote amont du barrage (NiveauRiviereBuilder).
            Set(monde, "surfaceLac", null);
            Set(monde, "remplissageLac", remplissageLac);
            Set(monde, "texteLac", texteLac);

            GameObject solaire = GameObject.Find("Parc_Solaire");
            if (solaire != null) SetListe(monde, "panneauxSolaires", solaire.GetComponentsInChildren<Renderer>().Cast<Object>().ToList());
            GameObject eolien = GameObject.Find("Parc_Eolien");
            if (eolien != null)
            {
                var pivots = eolien.GetComponentsInChildren<Transform>().Where(t => t.name.EndsWith("_Pivot")).ToList();
                SetListe(monde, "rotors", pivots.Cast<Object>().ToList());
                Set(monde, "axeRotor", AxeRotor(pivots));
            }
            SetListe(monde, "cableInterconnexion", new List<Object> { cable.GetComponent<Renderer>(), borne.GetComponent<Renderer>() });
            Set(monde, "flecheExport", fleche.transform);
            return monde;
        }

        /// <summary>Axe de rotation des pales = direction la plus fine du maillage du rotor (dans le repere du pivot).</summary>
        static Vector3 AxeRotor(List<Transform> pivots)
        {
            foreach (Transform p in pivots)
            {
                var mf = p.GetComponentInChildren<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                Vector3 s = Vector3.Scale(b.size, mf.transform.localScale);
                Vector3 axeMaillage = s.x <= s.y && s.x <= s.z ? Vector3.right : (s.y <= s.z ? Vector3.up : Vector3.forward);
                Vector3 monde = mf.transform.TransformDirection(axeMaillage);
                return p.InverseTransformDirection(monde).normalized;
            }
            return Vector3.forward;
        }

        // ================================================================== Alex et sous-titres

        static Narrateur CreerAlex(Transform parent)
        {
            var alex = Vide("PH_Alex", parent, Vector3.zero).transform;
            alex.position = PositionAlex;
            alex.rotation = Quaternion.LookRotation(new Vector3(PositionJoueurType.x - PositionAlex.x, 0f, PositionJoueurType.z - PositionAlex.z).normalized);
            Prim(PrimitiveType.Capsule, "Corps", alex, new Vector3(0f, 0.62f, 0f), new Vector3(0.36f, 0.6f, 0.3f), "PH_M_Alex");
            var tete = Prim(PrimitiveType.Sphere, "Tete", alex, new Vector3(0f, 1.38f, 0f), Vector3.one * 0.24f, "PH_M_Batiment");
            var nom = Texte("Nom", alex, new Vector3(0f, 1.62f, 0f), "Alex", 0.4f, new Vector2(0.4f, 0.08f), Color.white);
            nom.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var audio = alex.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0.6f;      // on entend d'ou parle Alex, sans perdre l'intelligibilite
            audio.priority = 0;             // la voix pedagogique n'est jamais coupee par le moteur audio
            audio.dopplerLevel = 0f;
            audio.bypassReverbZones = true;
            audio.minDistance = 2f;         // volume plein a la distance de jeu

            // Sous-titres : suivent doucement le regard (LazyFollow du XRI, comme les panneaux du template).
            var st = new GameObject("PH_SousTitres");
            st.transform.position = PositionJoueurType + new Vector3(1f, -0.3f, 0f);
            var lazy = st.AddComponent<LazyFollow>();
            Camera cam = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID).FirstOrDefault(c => c.CompareTag("MainCamera"));
            if (cam != null) lazy.target = cam.transform;
            lazy.targetOffset = new Vector3(0f, -0.28f, 1.1f);
            lazy.rotationFollowMode = LazyFollow.RotationFollowMode.LookAtWithWorldUp;
            // Plus de bulles de dialogue : sous-titres de debug au style des cartes, masques par defaut (case dans l'Narrateur).
            SousTitresDebugBuilder.Elements panneau = SousTitresDebugBuilder.Construire(st.transform);

            var speaker = alex.gameObject.AddComponent<Narrateur>();
            SousTitresDebugBuilder.Relier(speaker, panneau);
            Set(speaker, "voix", audio);
            Set(speaker, "visuel", tete.transform);
            return speaker;
        }

        // ================================================================== carte pedagogique

        static SourceCardPanel CreerCarte(Transform parent)
        {
            var racine = Vide("PH_Carte", parent, Vector3.zero).transform;
            racine.position = PositionCarte;
            Orienter(racine, PositionJoueurType);
            var carte = Vide("Carte", racine, Vector3.zero);
            Prim(PrimitiveType.Quad, "Fond", carte.transform, new Vector3(0f, 0f, 0.005f), new Vector3(0.62f, 0.46f, 1f), "PH_M_Carte");
            var titre = Texte("Titre", carte.transform, new Vector3(0f, 0.17f, 0f), "Source", 0.42f, new Vector2(0.56f, 0.08f), new Color(0.1f, 0.15f, 0.3f));
            var texte = Texte("Texte", carte.transform, new Vector3(0f, -0.05f, 0f), "", 0.22f, new Vector2(0.56f, 0.32f), new Color(0.1f, 0.1f, 0.1f), TextAlignmentOptions.TopLeft);
            var illu = Vide("Illustration", carte.transform, new Vector3(0.22f, 0.17f, -0.002f)).AddComponent<SpriteRenderer>();
            illu.enabled = false;
            var panel = racine.gameObject.AddComponent<SourceCardPanel>();
            Set(panel, "racine", carte);
            Set(panel, "titre", titre);
            Set(panel, "texte", texte);
            Set(panel, "illustration", illu);
            return panel;
        }

        // ================================================================== epilogue

        static GameObject CreerEpilogue(out GameObject interco, out GameObject gaz)
        {
            var racine = new GameObject("PH_Epilogue");

            interco = Vide("PH_InterconnexionDeuxSens", racine.transform, Vector3.zero);
            interco.transform.position = BordInterconnexion + new Vector3(0f, 0.06f, -0.12f);
            var export = Prim(PrimitiveType.Cube, "Export", interco.transform, new Vector3(0f, 0.02f, 0.05f), new Vector3(0.012f, 0.012f, 0.08f), "PH_M_Fleche");
            var import = Prim(PrimitiveType.Cube, "Import", interco.transform, new Vector3(0f, -0.02f, 0.05f), new Vector3(0.012f, 0.012f, 0.08f), "PH_M_LampadaireAllume");
            Prim(PrimitiveType.Cube, "PointeExport", interco.transform, new Vector3(0f, 0.02f, 0.1f), new Vector3(0.025f, 0.025f, 0.012f), "PH_M_Fleche");
            Prim(PrimitiveType.Cube, "PointeImport", interco.transform, new Vector3(0f, -0.02f, 0f), new Vector3(0.025f, 0.025f, 0.012f), "PH_M_LampadaireAllume");
            var t1 = Texte("Etiquette", interco.transform, new Vector3(0f, 0.09f, 0.05f), "Export ⇄ Import", 0.2f, new Vector2(0.3f, 0.05f), Color.white);
            t1.text = "Export / Import";
            t1.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            gaz = Vide("PH_CentraleGaz", racine.transform, Vector3.zero);
            gaz.transform.position = PositionGaz;
            Prim(PrimitiveType.Cube, "Batiment", gaz.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.07f, 0.04f, 0.05f), "PH_M_Gaz");
            Prim(PrimitiveType.Cylinder, "Cheminee", gaz.transform, new Vector3(0.02f, 0.06f, 0f), new Vector3(0.016f, 0.04f, 0.016f), "PH_M_Poteau");
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Sphere, "Fumee" + i, gaz.transform, new Vector3(0.02f + 0.01f * i, 0.11f + 0.025f * i, 0f), Vector3.one * (0.022f + 0.008f * i), "PH_M_Fumee");
            var t2 = Texte("Etiquette", gaz.transform, new Vector3(0f, 0.2f, 0f), "Centrale au gaz\nappoint rapide, émet du CO<sub>2</sub>", 0.18f, new Vector2(0.32f, 0.08f), Color.white);
            t2.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            racine.SetActive(false);
            return racine;
        }

        // ================================================================== transition existante

        static void AjouterBootstrap(Scene scene)
        {
            if (Object.FindObjectsByType<BootstrapManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 0) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminBootstrap);
            if (prefab == null)
            {
                Debug.LogWarning("[Phase 1] Prefab de transition introuvable : " + CheminBootstrap);
                return;
            }
            PrefabUtility.InstantiatePrefab(prefab, scene);
        }

        static void AjouterScenesAuBuild()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            bool modifie = false;
            foreach (string chemin in new[] { CheminScene, ScenePhase2 })
            {
                if (scenes.Any(s => s.path == chemin)) continue;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(chemin) == null) continue;
                scenes.Add(new EditorBuildSettingsScene(chemin, true)); // ajoutees a la fin : les index existants ne bougent pas
                modifie = true;
            }
            if (modifie) EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ================================================================== SerializedObject

        static void Set(Object cible, string champ, object valeur)
        {
            var so = new SerializedObject(cible);
            SerializedProperty p = so.FindProperty(champ);
            if (p == null) throw new System.Exception($"[Phase 1] Champ introuvable : {cible.GetType().Name}.{champ}");
            switch (valeur)
            {
                case null: p.objectReferenceValue = null; break;
                case Object o: p.objectReferenceValue = o; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Vector2 v2: p.vector2Value = v2; break;
                case Vector3 v3: p.vector3Value = v3; break;
                case System.Enum e: p.enumValueIndex = System.Array.IndexOf(System.Enum.GetValues(e.GetType()), e); break;
                default: throw new System.Exception("Type non gere : " + valeur.GetType());
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetListe(Object cible, string champ, List<Object> valeurs)
        {
            var so = new SerializedObject(cible);
            SerializedProperty p = so.FindProperty(champ);
            p.arraySize = valeurs.Count;
            for (int i = 0; i < valeurs.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = valeurs[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
