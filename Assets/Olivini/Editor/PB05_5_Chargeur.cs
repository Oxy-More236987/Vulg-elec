// PB05.5 - Chargeur de telephone : fiche secteur + cable etirable + embout USB-C
// Outil d'editeur : transforme les modeles Blender (ptut.blend, collection Chargeur_USBC)
//   Assets/Olivini/Modeles/Chargeur/Chargeur_Bloc.fbx        (bloc 38 x 26 x 42 mm, fiche Europlug 2 broches)
//   Assets/Olivini/Modeles/Chargeur/Chargeur_EmboutUSBC.fbx  (surmoulage + coque USB-C 8,25 x 2,4 mm)
// en un prefab saisissable, puis le pose dans "Scene Olivini" (et UNIQUEMENT elle).
// Menus :
//   Olivini > PB05.5 - Creer le prefab du chargeur
//   Olivini > PB05.5 - Placer le chargeur dans la scene
// Le premier menu ne touche a aucune scene (scene de preview invisible).
// Le second passe par l'Undo (Ctrl+Z) ; rien n'est sauvegarde tant que tu ne fais pas Ctrl+S.
//
// Le cable reprend le systeme de la scene "Test Wire With Decor" (prefab Assets/Prefab/SystemRope_model) :
//   Rope + RopeMesh (GogoGaga)        : courbe de Bezier qui pend, longueur = distance entre les 2 sockets + mou
//   RopeConstrainedGrabInteractable    : chaque embout se prend au grip (XRI)
//   RopeDistanceLimiter                : on ne peut pas tirer un embout plus loin que la longueur du cable
//   RopeEndSnap + SocketObjectFilter   : chaque embout ne rentre que dans SON socket, puis reste branche
// + ChargeurEmbout (Assets/Olivini/Scripts) : branche, l'embout suit le telephone ; tombe, il revient a sa place.
//
// Sockets : la fiche secteur va dans la "Prise murale" deja posee dans la scene (socket "Socket_Chargeur"
// ajoute au fond de l'alveole) ; l'embout USB-C va dans le port du telephone (socket "Socket_USBC" du prefab PB05.4).
#if UNITY_EDITOR
using System.Collections.Generic;
using GogoGaga.OptimizedRopesAndCables;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Olivini.EditorTools
{
    public static class PB05_5_Chargeur
    {
        const string NomScene = "Scene Olivini";
        const string CheminBloc = "Assets/Olivini/Modeles/Chargeur/Chargeur_Bloc.fbx";
        const string CheminEmbout = "Assets/Olivini/Modeles/Chargeur/Chargeur_EmboutUSBC.fbx";
        const string CheminEtiquette = "Assets/Olivini/Textures/Chargeur/T_Chg_Etiquette.png";
        const string DossierMat = "Assets/Olivini/Materials/Chargeur";
        const string DossierPrefab = "Assets/Olivini/Prefabs/Phase1";
        const string CheminPrefab = DossierPrefab + "/P_Chargeur_USBC.prefab";
        const string NomInstance = "P_Chargeur_USBC";
        const string NomTelephone = "P_Telephone_iPhone13";
        const string NomPrise = "Prise murale";
        const string NomSocketPrise = "Socket_Chargeur";

        // Fond de l'alveole de la "Prise murale" (Assets/greybox_chambre/Prise/Models/Prise_murale.fbx), repere du maillage :
        // trous a z = 42,3 mm, fond de l'alveole a y = 8,1 mm, face avant vers -Y.
        static readonly Vector3 FondAlveole = new Vector3(0f, 0.0081f, 0.0423f);
        static readonly Vector3 TaillePrise = new Vector3(0.1793f, 0.0661f, 0.1793f);

        struct Reglage { public Color c; public float lisse, metal; public Reglage(float r, float g, float b, float l, float m) { c = new Color(r, g, b); lisse = l; metal = m; } }
        static readonly Dictionary<string, Reglage> Materiaux = new Dictionary<string, Reglage>
        {
            { "M_Chg_Plastique", new Reglage(0.80f, 0.80f, 0.78f, 0.55f, 0f) },  // plastique blanc satine
            { "M_Chg_Metal",     new Reglage(0.80f, 0.80f, 0.78f, 0.70f, 1f) },  // broches + coque USB-C (nickel)
            { "M_Chg_Isolant",   new Reglage(0.035f, 0.035f, 0.04f, 0.35f, 0f) }, // manchons des broches, fond de la fiche USB-C
            { "M_Chg_Etiquette", new Reglage(1f, 1f, 1f, 0.55f, 0f) },          // marquages imprimes (texture)
            { "M_Chg_Cable",     new Reglage(0.80f, 0.80f, 0.78f, 0.45f, 0f) },  // gaine du cable (RopeMesh)
        };

        // ------------------------------------------------------------------ prefab
        [MenuItem("Olivini/PB05.5 - Creer le prefab du chargeur")]
        static void CreerPrefab()
        {
            GameObject bloc = AssetDatabase.LoadAssetAtPath<GameObject>(CheminBloc);
            GameObject embout = AssetDatabase.LoadAssetAtPath<GameObject>(CheminEmbout);
            if (bloc == null || embout == null)
            {
                EditorUtility.DisplayDialog("PB05.5", "Modeles introuvables :\n" + CheminBloc + "\n" + CheminEmbout +
                    "\n\nExporte d'abord la collection Chargeur_USBC depuis Blender.", "OK");
                return;
            }

            // 1. Texture de l'etiquette
            TextureImporter ti = AssetImporter.GetAtPath(CheminEtiquette) as TextureImporter;
            Texture2D etiquette = null;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.maxTextureSize = 512;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
                etiquette = AssetDatabase.LoadAssetAtPath<Texture2D>(CheminEtiquette);
            }
            else Debug.LogWarning("[PB05.5] Texture de l'etiquette introuvable : " + CheminEtiquette);

            // 2. Materiaux URP Lit
            CreerDossier(DossierMat);
            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            foreach (KeyValuePair<string, Reglage> kv in Materiaux)
                mats[kv.Key] = Mat(kv.Key, kv.Value, kv.Key == "M_Chg_Etiquette" ? etiquette : null);

            // 3. Import des FBX + remappage des materiaux par leur nom
            Importer(CheminBloc, mats);
            Importer(CheminEmbout, mats);
            bloc = AssetDatabase.LoadAssetAtPath<GameObject>(CheminBloc);
            embout = AssetDatabase.LoadAssetAtPath<GameObject>(CheminEmbout);

            // 4. Prefab
            CreerDossier(DossierPrefab);
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject racine = new GameObject(NomInstance);
                SceneManager.MoveGameObjectToScene(racine, preview);

                GameObject secteur = (GameObject)PrefabUtility.InstantiatePrefab(bloc, preview);
                secteur.name = "Embout_Secteur";
                secteur.transform.SetParent(racine.transform, false);
                RopeConstrainedGrabInteractable grabSecteur = ConfigurerEmbout(secteur, "Ancre_Fiche", "Ancre_Fiche_Haut", "Attach_Fiche", 0.060f);

                GameObject usbc = (GameObject)PrefabUtility.InstantiatePrefab(embout, preview);
                usbc.name = "Embout_USBC";
                usbc.transform.SetParent(racine.transform, false);
                usbc.transform.localPosition = new Vector3(0.15f, 0f, 0f);
                RopeConstrainedGrabInteractable grabUsbc = ConfigurerEmbout(usbc, "Ancre_USBC", "Ancre_USBC_Haut", "Attach_USBC", 0.010f);

                if (grabSecteur == null || grabUsbc == null) return;

                Transform debut = Trouver(secteur.transform, "Ancre_Cable_Bloc");
                Transform fin = Trouver(usbc.transform, "Ancre_Cable_Embout");
                if (debut == null || fin == null)
                {
                    EditorUtility.DisplayDialog("PB05.5", "Ancre_Cable_Bloc / Ancre_Cable_Embout introuvables dans les FBX (reexporte avec les objets vides).", "OK");
                    return;
                }

                // Cable : memes composants que SystemRope_model
                GameObject cable = new GameObject("Cable");
                cable.transform.SetParent(racine.transform, false);
                Rope rope = cable.AddComponent<Rope>(); // ajoute aussi le LineRenderer
                SerializedObject so = new SerializedObject(rope);
                so.FindProperty("startPoint").objectReferenceValue = debut;
                so.FindProperty("endPoint").objectReferenceValue = fin;
                so.FindProperty("initialSlack").floatValue = 0.5f; // 50 cm de mou en plus de la distance prise -> telephone
                so.ApplyModifiedPropertiesWithoutUndo();
                rope.linePoints = 24;
                rope.ropeLength = 1.2f;
                rope.ropeWidth = 0.0036f;
                rope.stiffness = 350f;
                rope.damping = 15f;
                rope.enableGroundCollision = true;
                rope.groundOffset = 0.002f;
                rope.groundCheckHeight = 3f; // le mou (plusieurs metres) se pose sur la table / le sol au lieu de les traverser
                LineRenderer lr = cable.GetComponent<LineRenderer>();
                lr.enabled = false; // le maillage du cable est fait par RopeMesh
                lr.startWidth = lr.endWidth = 0.0036f;

                RopeMesh maillage = cable.AddComponent<RopeMesh>();
                maillage.ropeWidth = 0.0018f; // rayon : cable de 3,6 mm
                maillage.OverallDivision = 24;
                maillage.radialDivision = 8;
                maillage.material = mats["M_Chg_Cable"];
                maillage.tilingPerMeter = 1f;
                cable.GetComponent<MeshRenderer>().sharedMaterial = mats["M_Chg_Cable"];

                RopeDistanceLimiter limite = cable.AddComponent<RopeDistanceLimiter>();
                SerializedObject sl = new SerializedObject(limite);
                sl.FindProperty("rope").objectReferenceValue = rope;
                sl.FindProperty("startGrab").objectReferenceValue = grabSecteur;
                sl.FindProperty("endGrab").objectReferenceValue = grabUsbc;
                sl.ApplyModifiedPropertiesWithoutUndo();
                // anchorA / anchorB (les sockets) sont relies au placement dans la scene

                PrefabUtility.SaveAsPrefabAsset(racine, CheminPrefab, out bool ok);
                if (!ok)
                {
                    EditorUtility.DisplayDialog("PB05.5", "La sauvegarde du prefab a echoue (voir la console).", "OK");
                    return;
                }
                Debug.Log("[PB05.5] Prefab cree : " + CheminPrefab + ". Menu Olivini > PB05.5 - Placer le chargeur dans la scene pour le poser.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
        }

        // Un embout : Rigidbody + collider du corps (pas les broches) + grab XRI contraint par la longueur du cable
        static RopeConstrainedGrabInteractable ConfigurerEmbout(GameObject go, string nomAncre, string nomHaut, string nomAttach, float masse)
        {
            Transform ancre = Trouver(go.transform, nomAncre);
            Transform haut = Trouver(go.transform, nomHaut);
            MeshFilter mf = go.GetComponentInChildren<MeshFilter>();
            if (ancre == null || haut == null || mf == null || mf.sharedMesh == null)
            {
                EditorUtility.DisplayDialog("PB05.5", go.name + " : " + nomAncre + " / " + nomHaut + " ou maillage introuvable (reexporte depuis Blender).", "OK");
                return null;
            }
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // trop petit pour une ombre utile

            // Repere de branchement : forward = de la pointe vers le corps (meme sens que la sortie du socket), up = "haut" de la fiche
            Vector3 up = (haut.position - ancre.position).normalized;
            Vector3 versCorps = Vector3.ProjectOnPlane(mf.GetComponent<Renderer>().bounds.center - ancre.position, up).normalized;
            GameObject attach = new GameObject(nomAttach);
            attach.transform.SetParent(go.transform, false);
            attach.transform.SetPositionAndRotation(ancre.position, Quaternion.LookRotation(versCorps, up));

            // Collider : seulement la partie derriere le point de branchement (corps / surmoulage, sans broches ni coque)
            Vector3[] vs = mf.sharedMesh.vertices;
            bool premier = true;
            Bounds b = new Bounds();
            foreach (Vector3 v in vs)
            {
                Vector3 w = mf.transform.TransformPoint(v);
                if (Vector3.Dot(w - ancre.position, versCorps) < 0.0005f) continue;
                Vector3 l = go.transform.InverseTransformPoint(w);
                if (premier) { b = new Bounds(l, Vector3.zero); premier = false; } else b.Encapsulate(l);
            }
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = b.size;

            Rigidbody body = go.AddComponent<Rigidbody>();
            body.mass = masse;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            RopeConstrainedGrabInteractable grab = go.AddComponent<RopeConstrainedGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking; // comme SystemRope_model
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;  // la main garde la prise ou elle a saisi ; les sockets utilisent attachTransform
            grab.attachTransform = attach.transform;
            grab.colliders.Add(col);

            go.AddComponent<RopeEndSnap>();
            go.AddComponent<ChargeurEmbout>();
            return grab;
        }

        // ------------------------------------------------------------------ placement
        [MenuItem("Olivini/PB05.5 - Placer le chargeur dans la scene")]
        static void Placer()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != NomScene)
            {
                EditorUtility.DisplayDialog("PB05.5", "La scene ouverte est \"" + scene.name + "\".\n\nOuvre \"" + NomScene +
                    "\" avant de lancer cet outil : on ne touche a aucune autre scene.", "OK");
                return;
            }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("PB05.5", "Cree d'abord le prefab (menu Olivini > PB05.5 - Creer le prefab du chargeur).", "OK");
                return;
            }
            GameObject tel = GameObject.Find(NomTelephone);
            Transform portTel = tel != null ? Trouver(tel.transform, PB05_4_Telephone.NomSocket) : null;
            if (portTel == null)
            {
                EditorUtility.DisplayDialog("PB05.5", tel == null
                    ? "Le telephone \"" + NomTelephone + "\" n'est pas dans la scene (menu Olivini > PB05.4 - Placer le telephone dans la scene)."
                    : "Le telephone n'a pas encore de port USB-C : relance Olivini > PB05.4 - Creer le prefab du telephone.", "OK");
                return;
            }
            GameObject prise = GameObject.Find(NomPrise);
            if (prise == null)
            {
                EditorUtility.DisplayDialog("PB05.5", "La \"" + NomPrise + "\" est introuvable dans la scene.", "OK");
                return;
            }

            GameObject ancien = GameObject.Find(NomInstance);
            if (ancien != null)
            {
                if (!EditorUtility.DisplayDialog("PB05.5", "Le chargeur est deja dans la scene. Le remplacer (Ctrl+Z pour revenir) ?", "Remplacer", "Annuler"))
                    return;
                Undo.DestroyObjectImmediate(ancien);
            }

            // 1. Socket au fond de l'alveole de la prise murale
            Transform socketPrise = SocketPrise(prise);

            // 2. Chargeur
            GameObject chg = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(chg, "PB05.5 Placer le chargeur");
            chg.name = NomInstance;
            chg.transform.SetParent(tel.transform.parent, false);
            chg.transform.position = tel.transform.position;
            Transform secteur = chg.transform.Find("Embout_Secteur");
            Transform usbc = chg.transform.Find("Embout_USBC");
            Transform cable = chg.transform.Find("Cable");

            // Les deux embouts sont poses a cote du telephone, a sa hauteur, du cote de la prise
            Vector3 versPrise = Vector3.ProjectOnPlane(socketPrise.position - tel.transform.position, Vector3.up);
            versPrise = versPrise.sqrMagnitude > 1e-6f ? versPrise.normalized : tel.transform.right;
            Vector3 placeUsbc = PlaceLibre(tel.transform, versPrise, 0.06f, null);
            Vector3 placeSecteur = PlaceLibre(tel.transform, versPrise, 0.16f, placeUsbc);
            Physics.SyncTransforms();
            BoxCollider boiteTel = tel.GetComponent<BoxCollider>();
            float yBas = boiteTel != null ? boiteTel.bounds.min.y : tel.transform.position.y;

            // Embout USB-C : couche, pointe orientee comme le port (pret a etre branche)
            Transform attUsbc = Trouver(usbc, "Attach_USBC");
            PoserParAttach(usbc, attUsbc, placeUsbc, portTel.rotation);
            Poser(usbc, chg.transform, tel.transform, yBas);

            // Bloc secteur : broches tournees vers la prise, cable vers le bas
            Transform attSecteur = Trouver(secteur, "Attach_Fiche");
            PoserParAttach(secteur, attSecteur, placeSecteur, Quaternion.LookRotation(-versPrise, Vector3.up));
            Poser(secteur, chg.transform, tel.transform, yBas);

            // 3. Liaisons cable <-> sockets (references de scene)
            Rope rope = cable.GetComponent<Rope>();
            SerializedObject so = new SerializedObject(rope);
            so.FindProperty("startAnchor").objectReferenceValue = socketPrise;
            so.FindProperty("endAnchor").objectReferenceValue = portTel;
            so.ApplyModifiedProperties();
            SerializedObject sl = new SerializedObject(cable.GetComponent<RopeDistanceLimiter>());
            sl.FindProperty("anchorA").objectReferenceValue = socketPrise;
            sl.FindProperty("anchorB").objectReferenceValue = portTel;
            sl.ApplyModifiedProperties();
            Filtrer(socketPrise, secteur.GetComponent<XRBaseInteractable>());
            Filtrer(portTel, usbc.GetComponent<XRBaseInteractable>());

            // Meme calcul que Rope.Start (longueur = distance entre les sockets + mou), pour voir le cable dans l'editeur
            float longueur = Vector3.Distance(socketPrise.position, portTel.position) + so.FindProperty("initialSlack").floatValue;
            rope.ropeLength = longueur;
            RopeMesh maillage = cable.GetComponent<RopeMesh>();
            if (maillage != null) // OnValidate abonne le maillage a la corde (sinon rien n'est dessine avant le Play)
                typeof(RopeMesh).GetMethod("OnValidate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(maillage, null);
            rope.RecalculateRope();
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = chg;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            Debug.Log("[PB05.5] Chargeur pose a cote du telephone ; cable de " + longueur.ToString("F2") +
                      " m (prise -> telephone + mou). Fiche -> \"" + NomPrise + "\", USB-C -> port du telephone. Ctrl+Z pour annuler, Ctrl+S pour garder.");
        }

        // Socket ajoute dans la prise murale existante (au fond de l'alveole, sortie = face avant)
        static Transform SocketPrise(GameObject prise)
        {
            Transform t = prise.transform;
            Transform s = t.Find(NomSocketPrise);
            if (s == null)
            {
                GameObject go = new GameObject(NomSocketPrise);
                Undo.RegisterCreatedObjectUndo(go, "PB05.5 Socket prise");
                go.transform.SetParent(t, false);
                s = go.transform;
            }
            MeshFilter mf = prise.GetComponent<MeshFilter>();
            Vector3 local = FondAlveole;
            if (mf == null || mf.sharedMesh == null || (mf.sharedMesh.bounds.size - TaillePrise).magnitude > 0.01f)
            {
                // Autre modele de prise : centre de la face avant du maillage
                Bounds bm = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one * 0.05f);
                local = new Vector3(bm.center.x, bm.min.y, bm.center.z);
                Debug.LogWarning("[PB05.5] Maillage de prise inattendu : socket pose au centre de sa face avant, a verifier.");
            }
            // Sortie de la prise = -Y local ; "haut" de la fiche = l'axe +/-Z local le plus proche du haut du monde
            Vector3 sortie = -t.up;
            Vector3 haut = Vector3.Dot(t.forward, Vector3.up) >= 0f ? t.forward : -t.forward;
            Undo.RecordObject(s, "PB05.5 Socket prise");
            s.localPosition = local;
            s.rotation = Quaternion.LookRotation(sortie, haut);
            s.localScale = Vector3.one;

            float echelle = Mathf.Max(1e-6f, s.lossyScale.x);
            SphereCollider zone = s.GetComponent<SphereCollider>();
            if (zone == null) zone = Undo.AddComponent<SphereCollider>(s.gameObject);
            zone.isTrigger = true;
            zone.radius = 0.03f / echelle; // 3 cm dans le monde
            XRSocketInteractor socket = s.GetComponent<XRSocketInteractor>();
            if (socket == null) socket = Undo.AddComponent<XRSocketInteractor>(s.gameObject);
            socket.hoverSocketSnapping = true;
            socket.socketSnappingRadius = 0.06f;
            if (s.GetComponent<SocketObjectFilter>() == null) Undo.AddComponent<SocketObjectFilter>(s.gameObject);
            return s;
        }

        static void Filtrer(Transform socket, XRBaseInteractable attendu)
        {
            SocketObjectFilter f = socket.GetComponent<SocketObjectFilter>();
            if (f == null) { Debug.LogWarning("[PB05.5] Pas de SocketObjectFilter sur " + socket.name); return; }
            SerializedObject so = new SerializedObject(f);
            so.FindProperty("expectedObject").objectReferenceValue = attendu;
            so.ApplyModifiedProperties();
        }

        // Place l'objet pour que son point d'attache soit a la pose demandee
        static void PoserParAttach(Transform obj, Transform attach, Vector3 pos, Quaternion rot)
        {
            Quaternion r = rot * Quaternion.Inverse(Quaternion.Inverse(obj.rotation) * attach.rotation);
            obj.rotation = r;
            obj.position = pos - (attach.position - obj.position);
        }

        // Cherche une place a cote du telephone, a sa hauteur, de preference du cote de la prise
        // (d'abord dans l'axe du telephone, pour rester sur le meme rebord / bureau que lui)
        static Vector3 PlaceLibre(Transform tel, Vector3 versPrise, float distance, Vector3? eviter)
        {
            Vector3 av = Vector3.ProjectOnPlane(tel.forward, Vector3.up).normalized;
            Vector3 dr = Vector3.ProjectOnPlane(tel.right, Vector3.up).normalized;
            Vector3 dirAxe = Vector3.Dot(av, versPrise) >= 0f ? av : -av;
            Vector3 dirCote = Vector3.Dot(dr, versPrise) >= 0f ? dr : -dr;
            Vector3 p = tel.position + dirAxe * (0.075f + distance);
            if (eviter.HasValue && Vector3.Distance(p, eviter.Value) < 0.07f) p = tel.position + dirCote * (0.035f + distance);
            return p;
        }

        // Pose l'objet a la hauteur du dessous du telephone. S'il y a un support juste en dessous, l'embout est
        // soumis a la gravite (et revient a sa place s'il tombe) ; sinon il est fige comme le telephone
        // (et revient a sa place quand on le lache sans le brancher).
        static void Poser(Transform obj, Transform racine, Transform tel, float yBas)
        {
            Physics.SyncTransforms();
            BoxCollider col = obj.GetComponent<BoxCollider>();
            obj.position += Vector3.up * (yBas + 0.001f - col.bounds.min.y);
            Physics.SyncTransforms();
            Bounds b = col.bounds;
            bool support = false;
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(b.center.x, b.max.y, b.center.z), Vector3.down, b.size.y + 0.02f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(racine) || h.collider.transform.IsChildOf(tel)) continue;
                support = true;
            }
            obj.GetComponent<Rigidbody>().isKinematic = !support;
            if (!support)
                Debug.Log("[PB05.5] Rien sous " + obj.name + " (comme le telephone) : Rigidbody cinematique, l'embout revient a sa place si on le lache sans le brancher.");
        }

        // ------------------------------------------------------------------ outils
        static void Importer(string chemin, Dictionary<string, Material> mats)
        {
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(chemin);
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.bakeAxisConversion = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off; // pieces de quelques mm : pas de compression
            importer.importNormals = ModelImporterNormals.Import;
            foreach (KeyValuePair<string, Material> kv in mats)
            {
                AssetImporter.SourceAssetIdentifier id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                importer.RemoveRemap(id);
                importer.AddRemap(id, kv.Value);
            }
            importer.SaveAndReimport();
        }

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
    }
}
#endif
