// PB05.4 - Telephone portable (type iPhone 13, ecran eteint, logo au dos)
// Outil d'editeur : transforme le modele Blender Assets/Olivini/Modeles/Telephone/Telephone_iPhone13.fbx en prefab
// saisissable, puis le pose dans "Scene Olivini" (et UNIQUEMENT elle).
// Menus :
//   Olivini > PB05.4 - Creer le prefab du telephone
//   Olivini > PB05.4 - Placer le telephone dans la scene
// Le premier menu ne touche a aucune scene (scene de preview invisible).
// Le second passe par l'Undo (Ctrl+Z) ; rien n'est sauvegarde tant que tu ne fais pas Ctrl+S.
//
// Le telephone (Blender, projet ptut.blend, collection Telephone_Portable) :
//   1 unite = 1 m, taille reelle 71,5 x 146,7 x 7,65 mm (10 mm avec le bloc photo), origine au centre du boitier.
//   Pose a plat, ecran vers le haut. Un seul maillage (616 triangles), 6 materiaux :
//   M_Tel_Coque (dos), M_Tel_Cadre (tranche + boutons), M_Tel_Ecran (ecran eteint), M_Tel_Objectif, M_Tel_Logo,
//   M_Tel_Port (interieur du port de charge USB-C, 8,4 x 2,6 mm, creuse sur 5,5 mm au milieu de la tranche du bas),
//   M_Tel_Languette (languette centrale du port USB-C, 6,6 x 0,7 mm).
//   L'objet vide Ancre_Charge est a l'entree du port : son axe Z (forward) sort du port. Il porte le
//   XRSocketInteractor "Socket_USBC" ou s'emboite l'embout USB-C du chargeur (PB05.5).
//   Le logo est un plan colle au dos, texture T_Tel_Logo.png detouree (fond transparent, alpha clip).
//
// Placement : si la greybox de la chambre (PB05.3) est dans la scene, le telephone remplace le bloc "P_Telephone"
// sur le bureau. Sinon il est pose sur le rebord de la maquette, cote joueur (cote riviere), au milieu.
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Olivini.EditorTools
{
    public static class PB05_4_Telephone
    {
        const string NomScene = "Scene Olivini";
        const string CheminFbx = "Assets/Olivini/Modeles/Telephone/Telephone_iPhone13.fbx";
        const string CheminLogo = "Assets/Olivini/Textures/Telephone/T_Tel_Logo.png";
        const string DossierMat = "Assets/Olivini/Materials/Telephone";
        const string DossierPrefab = "Assets/Olivini/Prefabs/Phase1";
        const string CheminPrefab = DossierPrefab + "/P_Telephone_iPhone13.prefab";
        const string NomInstance = "P_Telephone_iPhone13";
        const float Masse = 0.173f; // iPhone 13 : 173 g
        public const string NomSocket = "Socket_USBC";

        const string NomGreyboxTel = "P_Telephone";
        const string NomMaquetteRacine = "Maquette_Root";
        const string NomCadre = "Maquette_Cadre";
        const string NomEau = "Maquette_Eau";

        // Couleurs reprises de Blender (lineaires), lissage URP Lit, metal
        struct Reglage { public Color c; public float lisse, metal; public Reglage(float r, float g, float b, float l, float m) { c = new Color(r, g, b); lisse = l; metal = m; } }
        static readonly Dictionary<string, Reglage> Materiaux = new Dictionary<string, Reglage>
        {
            { "M_Tel_Coque",    new Reglage(0.035f, 0.040f, 0.050f, 0.75f, 0f) },   // verre du dos, minuit
            { "M_Tel_Cadre",    new Reglage(0.060f, 0.065f, 0.075f, 0.65f, 0.9f) }, // aluminium
            { "M_Tel_Ecran",    new Reglage(0.004f, 0.004f, 0.005f, 0.95f, 0f) },   // ecran eteint : noir brillant
            { "M_Tel_Objectif", new Reglage(0.010f, 0.010f, 0.012f, 0.95f, 0f) },
            { "M_Tel_Logo",     new Reglage(1f, 1f, 1f, 0.6f, 0f) },
            { "M_Tel_Port",     new Reglage(0.003f, 0.003f, 0.003f, 0.1f, 0f) },  // fond du port de charge, noir mat
            { "M_Tel_Languette", new Reglage(0.020f, 0.020f, 0.022f, 0.5f, 0f) }, // languette centrale du port USB-C
        };

        // ------------------------------------------------------------------ prefab
        [MenuItem("Olivini/PB05.4 - Creer le prefab du telephone")]
        static void CreerPrefab()
        {
            GameObject modele = AssetDatabase.LoadAssetAtPath<GameObject>(CheminFbx);
            if (modele == null)
            {
                EditorUtility.DisplayDialog("PB05.4", "Modele introuvable :\n" + CheminFbx +
                    "\n\nExporte d'abord la collection Telephone_Portable depuis Blender.", "OK");
                return;
            }

            // 1. Texture du logo (petite, detouree)
            TextureImporter ti = AssetImporter.GetAtPath(CheminLogo) as TextureImporter;
            Texture2D logo = null;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = true;
                ti.maxTextureSize = 512;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
                logo = AssetDatabase.LoadAssetAtPath<Texture2D>(CheminLogo);
            }
            else Debug.LogWarning("[PB05.4] Texture du logo introuvable : " + CheminLogo);

            // 2. Materiaux URP Lit
            CreerDossier(DossierMat);
            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            foreach (KeyValuePair<string, Reglage> kv in Materiaux)
                mats[kv.Key] = Mat(kv.Key, kv.Value, kv.Key == "M_Tel_Logo" ? logo : null);

            // 3. Import du FBX + remappage des materiaux par leur nom
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(CheminFbx);
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.bakeAxisConversion = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.importNormals = ModelImporterNormals.Import;
            foreach (KeyValuePair<string, Material> kv in mats)
            {
                AssetImporter.SourceAssetIdentifier id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                importer.RemoveRemap(id);
                importer.AddRemap(id, kv.Value);
            }
            importer.SaveAndReimport();
            modele = AssetDatabase.LoadAssetAtPath<GameObject>(CheminFbx);

            // 4. Prefab : collider boite + Rigidbody + XRGrabInteractable (memes reglages que PB04.1 / PB05.3)
            CreerDossier(DossierPrefab);
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modele, preview);
                inst.name = NomInstance;
                Renderer[] rs = inst.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0)
                {
                    EditorUtility.DisplayDialog("PB05.4", "Le FBX ne contient aucun maillage.", "OK");
                    return;
                }
                foreach (Renderer r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // trop petit pour une ombre utile

                // Boite englobante en local de la racine
                Bounds b = new Bounds(inst.transform.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
                foreach (Renderer r in rs)
                {
                    Bounds rb = r.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 coin = rb.center + Vector3.Scale(rb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        b.Encapsulate(inst.transform.InverseTransformPoint(coin));
                    }
                }
                // Ancre de charge : forward = sortie du port (du centre du telephone vers l'ancre)
                Transform ancre = Trouver(inst.transform, "Ancre_Charge");
                if (ancre != null)
                {
                    Vector3 sortie = ancre.position - inst.transform.TransformPoint(b.center);
                    if (sortie.sqrMagnitude > 1e-8f) ancre.rotation = Quaternion.LookRotation(sortie.normalized, inst.transform.up);
                }
                else Debug.LogWarning("[PB05.4] Ancre_Charge introuvable dans le FBX (reexporte avec les objets vides).");

                BoxCollider col = inst.AddComponent<BoxCollider>();
                col.center = b.center;
                col.size = b.size;

                Rigidbody body = inst.AddComponent<Rigidbody>();
                body.mass = Masse;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                XRGrabInteractable grab = inst.AddComponent<XRGrabInteractable>();
                grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                grab.throwOnDetach = true;
                grab.useDynamicAttach = true;
                grab.colliders.Add(col); // seulement le boitier : pas le trigger du port de charge

                // Port USB-C : socket ou s'emboite l'embout du chargeur (PB05.5). Le filtre (SocketObjectFilter,
                // meme systeme que la scene Test Wire With Decor) est relie a l'embout au placement du chargeur.
                if (ancre != null)
                {
                    GameObject port = new GameObject(NomSocket);
                    port.transform.SetParent(ancre, false);
                    SphereCollider zone = port.AddComponent<SphereCollider>();
                    zone.isTrigger = true;
                    zone.radius = 0.02f;
                    XRSocketInteractor socket = port.AddComponent<XRSocketInteractor>();
                    socket.hoverSocketSnapping = true;
                    socket.socketSnappingRadius = 0.05f;
                    port.AddComponent<SocketObjectFilter>();
                }

                PrefabUtility.SaveAsPrefabAsset(inst, CheminPrefab, out bool ok);
                if (!ok)
                {
                    EditorUtility.DisplayDialog("PB05.4", "La sauvegarde du prefab a echoue (voir la console).", "OK");
                    return;
                }
                Debug.Log("[PB05.4] Prefab cree : " + CheminPrefab + " (" + (b.size * 1000f).ToString("F1") +
                          " mm). Menu Olivini > PB05.4 - Placer le telephone dans la scene pour le poser.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
        }

        // ------------------------------------------------------------------ placement
        [MenuItem("Olivini/PB05.4 - Placer le telephone dans la scene")]
        static void Placer()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != NomScene)
            {
                EditorUtility.DisplayDialog("PB05.4", "La scene ouverte est \"" + scene.name + "\".\n\nOuvre \"" + NomScene +
                    "\" avant de lancer cet outil : on ne touche a aucune autre scene.", "OK");
                return;
            }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("PB05.4", "Cree d'abord le prefab (menu Olivini > PB05.4 - Creer le prefab du telephone).", "OK");
                return;
            }

            GameObject ancien = GameObject.Find(NomInstance);
            if (ancien != null)
            {
                if (!EditorUtility.DisplayDialog("PB05.4", "Le telephone est deja dans la scene. Le remplacer (Ctrl+Z pour revenir) ?", "Remplacer", "Annuler"))
                    return;
                Undo.DestroyObjectImmediate(ancien);
            }

            GameObject tel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(tel, "PB05.4 Placer le telephone");
            tel.name = NomInstance;
            Transform tt = tel.transform;
            Quaternion rot0 = tt.rotation;
            BoxCollider col = tel.GetComponent<BoxCollider>();
            // Grand cote du telephone dans son repere local (horizontal)
            Vector3 grandCoteLocal = col != null && col.size.x > col.size.z ? Vector3.right : Vector3.forward;
            float demiEpaisseur = col != null ? col.size.y * 0.5f - col.center.y : 0.005f;

            string ou;
            GameObject greybox = GameObject.Find(NomGreyboxTel);
            GameObject maquette = GameObject.Find(NomMaquetteRacine);
            Bounds cadre, eau;
            if (greybox != null)
            {
                // Remplace le bloc orange de la greybox de la chambre (meme place, meme orientation)
                Bounds bg = greybox.GetComponent<Renderer>() != null ? greybox.GetComponent<Renderer>().bounds : new Bounds(greybox.transform.position, Vector3.zero);
                tt.rotation = Quaternion.FromToRotation(rot0 * grandCoteLocal, greybox.transform.forward) * rot0;
                tt.position = new Vector3(bg.center.x, bg.min.y + demiEpaisseur + 0.001f, bg.center.z);
                tt.SetParent(greybox.transform.parent, true);
                Undo.RecordObject(greybox, "PB05.4 Placer le telephone");
                greybox.SetActive(false);
                ou = "sur le bureau de la chambre (le bloc greybox \"" + NomGreyboxTel + "\" est desactive)";
            }
            else if (maquette != null && BoundsDe(maquette.transform, NomCadre, out cadre) && BoundsDe(maquette.transform, NomEau, out eau))
            {
                // Rebord de la maquette cote joueur (cote riviere), au milieu, grand cote parallele au bord
                bool grandCoteX = cadre.size.x >= cadre.size.z;
                Vector3 versJoueur = grandCoteX ? Vector3.forward : Vector3.right;
                if (Vector3.Dot(eau.center - cadre.center, versJoueur) < 0f) versJoueur = -versJoueur;
                float demiProfondeur = grandCoteX ? cadre.extents.z : cadre.extents.x;
                float k = (grandCoteX ? cadre.size.x : cadre.size.z) / 4.178f; // metres Unity par metre Blender
                float rebord = 0.089f * k;                                       // largeur du rebord du cadre
                Vector3 bord = cadre.center + versJoueur * (demiProfondeur - rebord * 0.5f);
                tt.rotation = Quaternion.FromToRotation(rot0 * grandCoteLocal, Vector3.Cross(Vector3.up, versJoueur)) * rot0;
                tt.position = new Vector3(bord.x, cadre.max.y + demiEpaisseur + 0.002f, bord.z);
                if (rebord < 0.075f)
                    Debug.LogWarning("[PB05.4] Le rebord de la maquette (" + (rebord * 100f).ToString("F1") +
                                     " cm) est plus etroit que le telephone : deplace-le a la main si besoin.");
                ou = "sur le rebord de la maquette, cote joueur";
            }
            else
            {
                tt.position = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.up;
                ou = "au centre de la vue de scene (ni greybox de chambre, ni maquette trouvee)";
            }

            // Si rien ne le retient en dessous, il ne tombe pas au lancement (il redevient libre une fois lache)
            Rigidbody body = tel.GetComponent<Rigidbody>();
            if (body != null && !Physics.Raycast(tt.position, Vector3.down, 0.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                body.isKinematic = true;
                Debug.LogWarning("[PB05.4] Aucun collider sous le telephone : Rigidbody mis en cinematique pour qu'il ne tombe pas au lancement.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = tel;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            Debug.Log("[PB05.4] Telephone pose " + ou + " en " + tt.position.ToString("F3") + ". Ctrl+Z pour annuler, Ctrl+S pour garder.");
        }

        // ------------------------------------------------------------------ outils
        static Material Mat(string nom, Reglage r, Texture2D texture)
        {
            string chemin = DossierMat + "/" + nom + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            bool nouveau = mat == null;
            if (nouveau)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader) { name = nom };
            }
            Color c = r.c.gamma;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c); else mat.color = c;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", r.lisse);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", r.metal);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
            if (texture != null)
            {
                // Logo detoure : alpha clip (moins cher que la transparence sur Quest 2)
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.5f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                mat.SetOverrideTag("RenderType", "TransparentCutout");
            }
            mat.DisableKeyword("_EMISSION");
            if (nouveau) AssetDatabase.CreateAsset(mat, chemin);
            EditorUtility.SetDirty(mat);
            return mat;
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
