// PB05.3 - Greybox de la chambre (prologue F01 et final F14)
// Outil d'editeur : construit dans "Phase1_MixEnergetique" (et UNIQUEMENT elle) la chambre du prologue
// en primitives grises, aux bonnes dimensions pour la VR, sous un objet racine "Greybox_Chambre".
// Menus :
//   Olivini > PB05.3 - Construire la greybox de la chambre
//   Olivini > PB05.3 - Placer le joueur dans la chambre
// Tout passe par l'Undo (Ctrl+Z) ; rien n'est sauvegarde tant que tu ne fais pas Ctrl+S.
//
// Plan (repere local de la chambre, 1 unite = 1 m, le joueur regarde vers +Z au depart) :
//   Interieur 4 m (X) x 3,5 m (Z), hauteur 2,6 m. Murs de 10 cm a l'exterieur de ce volume.
//   Mur nord (+Z) : bureau, telephone, chargeur, prise murale a 1 m du sol (pas besoin de se baisser).
//   Mur est (+X)  : fenetre 1,4 x 1,2 m (allege 0,9 m) qui donne sur la ville (P_VueVille_Fenetre plus tard).
//   Mur ouest (-X): porte lumineuse 0,9 x 2,1 m, poignee a 1 m (sortie vers la phase 1).
//   Sud-est : lit ; sud-ouest : cartons ; a droite du bureau : lampe de chantier ; Alex devant la fenetre.
//   Le joueur demarre a 50 cm du bureau : telephone et chargeur a portee de main sans marcher.
#if UNITY_EDITOR
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VulgElec.Commun;

namespace Olivini.EditorTools
{
    public static class ChambrePhase1Builder
    {
        const string NomScene = ScenesParcours.NomPhase1;
        const string NomRacine = "Greybox_Chambre";
        const string NomDepart = "PointDepart_Joueur";
        const string DossierMat = "Assets/VulgElec/Commun/Chambre/Materials/Greybox";

        // La chambre est posee a l'ecart du decor du template et de la maquette.
        static readonly Vector3 PositionChambre = new Vector3(30f, 0f, 0f);

        const float L = 4f;     // largeur interieure (X)
        const float P = 3.5f;   // profondeur interieure (Z)
        const float H = 2.6f;   // hauteur sous plafond
        const float E = 0.1f;   // epaisseur des murs

        static Material mMur, mSol, mMeuble, mInteractif, mPorte, mAlex, mVille, mTissu;

        // ------------------------------------------------------------------ construction
        [MenuItem("Vulg'elec/Phase 1/Prototypage/Recréer la chambre")]
        static void Construire()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!VerifierScene(scene)) return;

            GameObject ancienne = GameObject.Find(NomRacine);
            if (ancienne != null)
            {
                if (!EditorUtility.DisplayDialog("PB05.3",
                        "La greybox existe deja. La reconstruire (l'ancienne est supprimee, Ctrl+Z pour revenir) ?",
                        "Reconstruire", "Annuler"))
                    return;
                Undo.DestroyObjectImmediate(ancienne);
            }

            ChargerMateriaux();

            GameObject racine = new GameObject(NomRacine);
            Undo.RegisterCreatedObjectUndo(racine, "PB05.3 Greybox chambre");
            racine.transform.position = PositionChambre;
            Transform r = racine.transform;

            Transform structure = Groupe("Structure", r);
            Transform mobilier = Groupe("Mobilier", r);
            Transform interactifs = Groupe("Interactifs", r);
            Transform reperes = Groupe("Reperes", r);
            Transform exterieur = Groupe("Exterieur", r);

            ConstruireStructure(structure);
            ConstruireMobilier(mobilier);
            ConstruireInteractifs(interactifs);
            ConstruireReperes(reperes);
            ConstruireExterieur(exterieur);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = racine;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            Debug.Log("[PB05.3] Greybox de la chambre construite a " + PositionChambre +
                      ". Menu Olivini > PB05.3 - Placer le joueur dans la chambre pour la tester, puis Ctrl+S.");
        }

        static void ConstruireStructure(Transform t)
        {
            float hx = L / 2f, hz = P / 2f;

            Bloc("Sol", t, new Vector3(0f, -E / 2f, 0f), new Vector3(L + 2 * E, E, P + 2 * E), mSol);
            Bloc("Plafond", t, new Vector3(0f, H + E / 2f, 0f), new Vector3(L + 2 * E, E, P + 2 * E), mMur);

            // Murs nord et sud, pleins
            Bloc("Mur_Nord", t, new Vector3(0f, H / 2f, hz + E / 2f), new Vector3(L + 2 * E, H, E), mMur);
            Bloc("Mur_Sud", t, new Vector3(0f, H / 2f, -hz - E / 2f), new Vector3(L + 2 * E, H, E), mMur);

            // Mur est avec fenetre : Z de -0,2 a 1,2 ; Y de 0,9 a 2,1
            float xe = hx + E / 2f;
            float fz0 = -0.2f, fz1 = 1.2f, fy0 = 0.9f, fy1 = 2.1f;
            MurZ("Mur_Est_A", t, xe, -hz, fz0, 0f, H);
            MurZ("Mur_Est_B", t, xe, fz1, hz, 0f, H);
            MurZ("Mur_Est_Allege", t, xe, fz0, fz1, 0f, fy0);
            MurZ("Mur_Est_Linteau", t, xe, fz0, fz1, fy1, H);
            Transform fenetre = Groupe("Fenetre", t);
            fenetre.localPosition = new Vector3(xe, (fy0 + fy1) / 2f, (fz0 + fz1) / 2f);
            Bloc("Montant_Central", fenetre, Vector3.zero, new Vector3(0.06f, fy1 - fy0, 0.05f), mMeuble);
            Bloc("Traverse", fenetre, Vector3.zero, new Vector3(0.06f, 0.05f, fz1 - fz0), mMeuble);
            Bloc("Rebord", fenetre, new Vector3(-0.08f, -(fy1 - fy0) / 2f, 0f), new Vector3(0.2f, 0.03f, fz1 - fz0 + 0.1f), mMeuble);

            // Mur ouest avec porte : Z de -0,25 a 0,65 ; Y de 0 a 2,1
            float xo = -hx - E / 2f;
            float pz0 = -0.25f, pz1 = 0.65f, py1 = 2.1f;
            MurZ("Mur_Ouest_A", t, xo, -hz, pz0, 0f, H);
            MurZ("Mur_Ouest_B", t, xo, pz1, hz, 0f, H);
            MurZ("Mur_Ouest_Linteau", t, xo, pz0, pz1, py1, H);

            Light plafonnier = new GameObject("Plafonnier").AddComponent<Light>();
            plafonnier.transform.SetParent(t, false);
            plafonnier.transform.localPosition = new Vector3(0f, H - 0.3f, 0f);
            plafonnier.type = LightType.Point;
            plafonnier.range = 6f;
            plafonnier.intensity = 3f;
            plafonnier.color = new Color(1f, 0.95f, 0.85f);
            plafonnier.shadows = LightShadows.None; // Quest 2 : pas d'ombres temps reel
        }

        static void ConstruireMobilier(Transform t)
        {
            float hz = P / 2f;

            // Bureau contre le mur nord, plateau a 75 cm
            Transform bureau = Groupe("P_Bureau", t);
            bureau.localPosition = new Vector3(-0.6f, 0f, hz - 0.35f);
            Bloc("Plateau", bureau, new Vector3(0f, 0.73f, 0f), new Vector3(1.2f, 0.04f, 0.6f), mMeuble);
            foreach (Vector2 p in new[] { new Vector2(-0.56f, -0.26f), new Vector2(0.56f, -0.26f), new Vector2(-0.56f, 0.26f), new Vector2(0.56f, 0.26f) })
                Bloc("Pied", bureau, new Vector3(p.x, 0.355f, p.y), new Vector3(0.05f, 0.71f, 0.05f), mMeuble);

            // Lit dans le coin sud-est, tete contre le mur est
            Transform lit = Groupe("P_Lit", t);
            lit.localPosition = new Vector3(L / 2f - 1.0f, 0f, -hz + 0.7f);
            Bloc("Sommier", lit, new Vector3(0f, 0.15f, 0f), new Vector3(2.0f, 0.3f, 1.4f), mMeuble);
            Bloc("Matelas", lit, new Vector3(-0.02f, 0.39f, 0f), new Vector3(1.94f, 0.18f, 1.36f), mTissu);
            Bloc("Oreiller", lit, new Vector3(0.75f, 0.53f, 0f), new Vector3(0.35f, 0.1f, 1.1f), mMur);
            Bloc("TeteDeLit", lit, new Vector3(0.97f, 0.45f, 0f), new Vector3(0.06f, 0.9f, 1.4f), mMeuble);

            // Cartons de demenagement dans le coin sud-ouest
            Transform cartons = Groupe("Cartons", t);
            cartons.localPosition = new Vector3(-L / 2f + 0.35f, 0f, -hz + 0.35f);
            Bloc("Carton_1", cartons, new Vector3(0f, 0.2f, 0f), new Vector3(0.4f, 0.4f, 0.4f), mMeuble);
            Bloc("Carton_2", cartons, new Vector3(0.02f, 0.55f, -0.02f), new Vector3(0.32f, 0.3f, 0.32f), mMeuble).transform.localRotation = Quaternion.Euler(0f, 12f, 0f);
            Bloc("Carton_3", cartons, new Vector3(0.48f, 0.15f, 0.02f), new Vector3(0.3f, 0.3f, 0.3f), mMeuble).transform.localRotation = Quaternion.Euler(0f, -8f, 0f);

            // Tapis : materialise la zone de jeu (le joueur n'a pas besoin d'en sortir)
            Bloc("P_Tapis_ZoneJeu", t, new Vector3(-0.4f, 0.005f, 0.4f), new Vector3(1.6f, 0.01f, 1.2f), mTissu, false);
        }

        static void ConstruireInteractifs(Transform t)
        {
            float hz = P / 2f;
            float yPlateau = 0.75f;

            // Telephone pose sur le bureau, ecran vers le haut (7 x 15 cm)
            GameObject tel = Bloc("P_Telephone", t, new Vector3(-0.85f, yPlateau + 0.006f, hz - 0.4f), new Vector3(0.075f, 0.012f, 0.155f), mInteractif);
            RendreSaisissable(tel, 0.2f);

            // Chargeur (bloc + fiche) pose a cote
            GameObject chargeur = Bloc("P_Chargeur", t, new Vector3(-0.35f, yPlateau + 0.025f, hz - 0.4f), new Vector3(0.05f, 0.05f, 0.05f), mInteractif);
            RendreSaisissable(chargeur, 0.1f);

            // Prise murale au-dessus du bureau, a 1 m du sol, sur le mur nord
            Transform prise = Groupe("P_PriseMurale", t);
            prise.localPosition = new Vector3(-0.1f, 1.0f, hz - 0.01f);
            Bloc("Plaque", prise, Vector3.zero, new Vector3(0.085f, 0.085f, 0.02f), mInteractif);
            GameObject socket = new GameObject("Socket_Fiche"); // emplacement du futur XRSocketInteractor (PB04.2 / P_Socle_Aimant)
            socket.transform.SetParent(prise, false);
            socket.transform.localPosition = new Vector3(0f, 0f, -0.04f);

            // Porte lumineuse dans l'ouverture du mur ouest, poignee cote chambre
            Transform porte = Groupe("P_PorteLumineuse", t);
            porte.localPosition = new Vector3(-L / 2f - E / 2f, 0f, 0.2f);
            Bloc("Battant", porte, new Vector3(0f, 1.05f, 0f), new Vector3(0.05f, 2.1f, 0.9f), mPorte);
            Bloc("Poignee", porte, new Vector3(0.07f, 1.0f, 0.33f), new Vector3(0.04f, 0.04f, 0.14f), mInteractif);

            // Lampe de chantier sur trepied, a droite du bureau (eteinte au prologue)
            Transform lampe = Groupe("P_LampeChantier", t);
            lampe.localPosition = new Vector3(0.55f, 0f, hz - 0.45f);
            for (int i = 0; i < 3; i++)
            {
                GameObject pied = Primitive(PrimitiveType.Cylinder, "Pied_" + (i + 1), lampe, mMeuble, false);
                float a = i * 120f;
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                pied.transform.localPosition = new Vector3(0f, 0.6f, 0f) + dir * 0.12f;
                pied.transform.localRotation = Quaternion.AngleAxis(-11f, Vector3.Cross(Vector3.up, dir));
                pied.transform.localScale = new Vector3(0.02f, 0.61f, 0.02f);
            }
            Bloc("Projecteur", lampe, new Vector3(0f, 1.3f, 0f), new Vector3(0.22f, 0.18f, 0.12f), mInteractif);
        }

        static void ConstruireReperes(Transform t)
        {
            float hz = P / 2f;

            // Point de depart : 50 cm devant le bureau, face au mur nord (+Z)
            GameObject depart = new GameObject(NomDepart);
            depart.transform.SetParent(t, false);
            depart.transform.localPosition = new Vector3(-0.6f, 0f, hz - 0.65f - 0.5f);

            // Alex en hologramme devant la fenetre (place reservee, desactivable)
            Transform alex = Groupe("Alex_Hologramme", t);
            alex.localPosition = new Vector3(1.1f, 0f, 0.5f);
            alex.localRotation = Quaternion.Euler(0f, -110f, 0f); // tourne vers le joueur
            GameObject socle = Primitive(PrimitiveType.Cylinder, "Socle", alex, mAlex, false);
            socle.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            socle.transform.localScale = new Vector3(0.8f, 0.01f, 0.8f);
            GameObject corps = Primitive(PrimitiveType.Capsule, "Silhouette", alex, mAlex, false);
            corps.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            corps.transform.localScale = new Vector3(0.45f, 0.85f, 0.3f);
        }

        static void ConstruireExterieur(Transform t)
        {
            // Placeholder de P_VueVille_Fenetre : un fond et quelques immeubles vus par la fenetre
            Bloc("Fond_Ciel", t, new Vector3(14f, 4f, 0.5f), new Vector3(0.1f, 12f, 30f), mVille, false);
            float[] hauteurs = { 6f, 9f, 4f, 11f, 7f, 5f, 8f };
            for (int i = 0; i < hauteurs.Length; i++)
            {
                float z = -6f + i * 2.2f;
                Bloc("Immeuble_" + (i + 1), t, new Vector3(9f + (i % 2) * 1.5f, hauteurs[i] / 2f - 4f, z),
                     new Vector3(1.6f, hauteurs[i], 1.6f), mMeuble, false);
            }
        }

        // ------------------------------------------------------------------ joueur
        [MenuItem("Vulg'elec/Phase 1/Placer le joueur dans la chambre")]
        static void PlacerJoueur()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!VerifierScene(scene)) return;

            GameObject depart = GameObject.Find(NomRacine + "/Reperes/" + NomDepart);
            if (depart == null)
            {
                EditorUtility.DisplayDialog("PB05.3", "Construis d'abord la greybox (menu Olivini > PB05.3 - Construire...).", "OK");
                return;
            }
            XROrigin[] origines = Object.FindObjectsByType<XROrigin>(FindObjectsSortMode.None);
            if (origines.Length == 0)
            {
                EditorUtility.DisplayDialog("PB05.3", "Aucun XR Origin trouve dans la scene.", "OK");
                return;
            }
            Transform o = origines[0].transform;
            Undo.RecordObject(o, "PB05.3 Placer le joueur");
            o.SetPositionAndRotation(depart.transform.position, depart.transform.rotation);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = o.gameObject;
            Debug.Log("[PB05.3] XR Origin place au point de depart de la chambre. Ctrl+Z pour annuler.");
        }

        // ------------------------------------------------------------------ outils
        static bool VerifierScene(Scene scene)
        {
            if (scene.name == NomScene) return true;
            EditorUtility.DisplayDialog("PB05.3",
                "La scene ouverte est \"" + scene.name + "\".\n\nOuvre \"" + NomScene +
                "\" avant de lancer cet outil : on ne touche a aucune autre scene.", "OK");
            return false;
        }

        static Transform Groupe(string nom, Transform parent)
        {
            GameObject g = new GameObject(nom);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        static GameObject Primitive(PrimitiveType type, string nom, Transform parent, Material mat, bool collider)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.name = nom;
            g.transform.SetParent(parent, false);
            if (mat != null) g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        static GameObject Bloc(string nom, Transform parent, Vector3 pos, Vector3 taille, Material mat, bool collider = true)
        {
            GameObject g = Primitive(PrimitiveType.Cube, nom, parent, mat, collider);
            g.transform.localPosition = pos;
            g.transform.localScale = taille;
            return g;
        }

        // Pan de mur oriente selon Z (murs est / ouest), de z0 a z1 et de y0 a y1
        static void MurZ(string nom, Transform parent, float x, float z0, float z1, float y0, float y1)
        {
            if (z1 - z0 <= 0.001f || y1 - y0 <= 0.001f) return;
            Bloc(nom, parent, new Vector3(x, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(E, y1 - y0, z1 - z0), mMur);
        }

        // Meme reglage que PB04.1 : on peut deja prendre le telephone et le chargeur pour tester les distances
        static void RendreSaisissable(GameObject g, float masse)
        {
            Rigidbody rb = g.AddComponent<Rigidbody>();
            rb.mass = masse;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            XRGrabInteractable grab = g.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = true;
            grab.useDynamicAttach = true;
        }

        static void ChargerMateriaux()
        {
            mMur = Mat("M_Grey_Mur", new Color(0.82f, 0.82f, 0.82f));
            mSol = Mat("M_Grey_Sol", new Color(0.55f, 0.55f, 0.55f));
            mMeuble = Mat("M_Grey_Meuble", new Color(0.68f, 0.68f, 0.68f));
            mTissu = Mat("M_Grey_Tissu", new Color(0.45f, 0.5f, 0.6f));
            mInteractif = Mat("M_Grey_Interactif", new Color(1f, 0.5f, 0.15f));   // orange = on peut agir dessus
            mPorte = Mat("M_Grey_PorteLumineuse", new Color(1f, 0.85f, 0.35f), true);
            mAlex = Mat("M_Grey_Alex", new Color(0.4f, 0.85f, 1f), true);
            mVille = Mat("M_Grey_Ciel", new Color(0.12f, 0.17f, 0.3f));
        }

        static Material Mat(string nom, Color couleur, bool emissif = false)
        {
            string chemin = DossierMat + "/" + nom + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat != null) return mat;

            Shader shader = null;
            if (GraphicsSettings.currentRenderPipeline != null) shader = GraphicsSettings.currentRenderPipeline.defaultShader;
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;

            if (!AssetDatabase.IsValidFolder("Assets/VulgElec/Commun/Chambre")) AssetDatabase.CreateFolder("Assets", "Olivini");
            if (!AssetDatabase.IsValidFolder("Assets/VulgElec/Commun/Chambre/Materials")) AssetDatabase.CreateFolder("Assets/VulgElec/Commun/Chambre", "Materials");
            if (!AssetDatabase.IsValidFolder(DossierMat)) AssetDatabase.CreateFolder("Assets/VulgElec/Commun/Chambre/Materials", "Greybox");

            mat = new Material(shader) { name = nom };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleur); else mat.color = couleur;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
            if (emissif && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", couleur * 0.6f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            AssetDatabase.CreateAsset(mat, chemin);
            AssetDatabase.SaveAssets();
            return mat;
        }
    }
}
#endif
