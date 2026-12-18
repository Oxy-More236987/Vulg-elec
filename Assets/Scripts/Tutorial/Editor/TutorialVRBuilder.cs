#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using GogoGaga.OptimizedRopesAndCables;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using VulgElec.Phase1;
using VulgElec.Phase1.EditorTools;
using Object = UnityEngine.Object;

namespace VulgElec.Tutoriel.EditorTools
{
    /// <summary>
    /// Construit la scene « Tutorial_VR » a partir de « Scene Olivini » : on copie la scene (decor de la chambre, rig VR,
    /// sous-titres, transition), on retire tout le contenu de jeu, puis on installe le poste de branchement
    /// (PH_Telephone, PH_Chargeur, PH_Prise, cable SystemRope_model) et le controleur TutorielBranchement.
    /// Les trois prefabs PH_ ne sont crees que s'ils n'existent pas : un modele definitif deja integre n'est jamais ecrase.
    /// La scene, elle, est reconstruite a chaque lancement.
    /// Menu : Vulg'elec > Tutoriel > Construire la scene Tutorial_VR.
    /// </summary>
    public static class TutorialVRBuilder
    {
        public const string SceneSource = "Assets/Scenes/Scene Olivini.unity";
        public const string CheminScene = "Assets/Scenes/Tutorial_VR.unity";
        const string Dossier = "Assets/Tutorial";
        const string DossierPlaceholders = Dossier + "/Placeholders";
        const string DossierMateriaux = DossierPlaceholders + "/Materiaux";
        const string DossierVoix = Dossier + "/Voix";
        public const string CheminTelephone = DossierPlaceholders + "/PH_Telephone.prefab";
        public const string CheminChargeur = DossierPlaceholders + "/PH_Chargeur.prefab";
        public const string CheminPrise = DossierPlaceholders + "/PH_Prise.prefab";
        const string CheminCable = "Assets/Prefab/SystemRope_model.prefab";

        // Noms des enfants fonctionnels (stables : ne pas les renommer, l'outil les retrouve par leur chemin).
        const string PortTelephone = "Port_Cable";
        const string PortChargeur = "Port_Sortie";
        const string PortPrise = "Port_Prise";
        const string Attache = "Attache";
        const string AttacheChargeur = "Attache_Prise";

        /// <summary>Racines de « Scene Olivini » reprises : decor de la chambre, rig, eclairage, sous-titres, transition.</summary>
        static readonly string[] RacinesConservees =
        {
            "XR Origin Hands (XR Rig)", "Hands Permissions Manager", "EventSystem", "==Boostrap==",
            "Environment", "Lighting", "Teleport Area Setup", "Chambre_Greybox", "WoodBox_01", "PH_SousTitres",
        };
        const string NomCaisse = "WoodBox_01";

        // Repere de la chambre (mesures dans Scene Olivini) : mur nord interieur en z = 12.78,
        // caisse en bois contre ce mur (x 0.57 -> 2.14, z 12.09 -> 12.78, plateau a 1.13 m).
        const float MurNordZ = 12.78f;
        static readonly Vector3 PositionPrise = new Vector3(1.85f, 1.30f, MurNordZ);
        static readonly Vector2 PositionTelephone = new Vector2(1.00f, 12.38f);    // (x, z) sur la caisse
        static readonly Vector2 PositionChargeur = new Vector2(1.50f, 12.30f);
        static readonly Vector3 PositionEtagere = new Vector3(-0.45f, 1.20f, 12.665f); // a gauche, hors de portee de main depuis la zone
        static readonly Vector3 DepartJoueur = new Vector3(0.30f, 0f, 10.60f);
        static readonly Vector3 CibleRegardDepart = new Vector3(0.60f, 0f, 12.50f);

        static readonly Dictionary<string, Material> materiaux = new Dictionary<string, Material>();

        [MenuItem("Vulg'elec/Tutoriel/Construire la scene Tutorial_VR")]
        public static void Menu()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CheminScene) != null &&
                !EditorUtility.DisplayDialog("Tutoriel VR",
                    "La scene Tutorial_VR existe deja. La reconstruire depuis Scene Olivini ? (les prefabs PH_ existants sont conserves)",
                    "Reconstruire", "Annuler"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Construire();
        }

        /// <summary>Point d'entree en ligne de commande (-executeMethod).</summary>
        public static void ConstruireEnBatch() => Construire();

        /// <summary>Ligne de commande : relie les voix d'Alex (phase 1, fichiers generes a la main sur le site ElevenLabs)
        /// en les marquant a jour, puis reconstruit le tutoriel avec ses voix.</summary>
        public static void RelierVoixEnBatch()
        {
            MarquerVoixAlexAJour();
            Debug.Log("[Voix d'Alex] " + Phase1VoixAlex.RelierVoix());
            Construire();
        }

        /// <summary>Note dans Tools/VoixAlex/etat.json l'empreinte actuelle de chaque replique dont le fichier Alex_{id}.mp3 existe
        /// (meme format que le script Node), pour que Phase1VoixAlex les considere a jour.</summary>
        static void MarquerVoixAlexAJour()
        {
            Phase1VoixAlex.ExporterManifeste();
            string manifeste = System.IO.File.ReadAllText(Phase1VoixAlex.DossierScript + "/repliques.json");
            var b = new System.Text.StringBuilder("{\n");
            bool premier = true;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                         manifeste, "\"id\":\\s*\"([^\"]+)\",\\s*\"empreinte\":\\s*\"([0-9A-Fa-f]+)\""))
            {
                string id = m.Groups[1].Value;
                if (!System.IO.File.Exists($"{Phase1VoixAlex.DossierVoix}/Alex_{id}.mp3")) continue;
                b.Append(premier ? "" : ",\n").Append($"  \"{id}\": \"{m.Groups[2].Value}\"");
                premier = false;
            }
            System.IO.File.WriteAllText(Phase1VoixAlex.DossierScript + "/etat.json", b.Append("\n}\n").ToString(), new System.Text.UTF8Encoding(false));
            AssetDatabase.Refresh();
        }

        public static void Construire()
        {
            CreerDossiers();
            CreerMateriaux();
            GameObject prefabTelephone = ChargerOuCreerPrefab(CheminTelephone, CreerTelephone);
            GameObject prefabChargeur = ChargerOuCreerPrefab(CheminChargeur, CreerChargeur);
            GameObject prefabPrise = ChargerOuCreerPrefab(CheminPrise, CreerPrise);
            var prefabCable = AssetDatabase.LoadAssetAtPath<GameObject>(CheminCable);
            if (prefabCable == null) throw new Exception("[Tutoriel] Cable introuvable : " + CheminCable);

            // --- Scene : copie de Scene Olivini, puis on ne garde que le decor et les systemes reutilises.
            if (System.IO.File.Exists(CheminScene))
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); // la scene ne doit pas etre ouverte pendant qu'on l'ecrase
                // On ecrase le contenu sans toucher au .meta : le GUID reste celui reference par les Build Settings.
                System.IO.File.Copy(SceneSource, CheminScene, true);
                AssetDatabase.ImportAsset(CheminScene, ImportAssetOptions.ForceUpdate);
            }
            else if (!AssetDatabase.CopyAsset(SceneSource, CheminScene)) throw new Exception("[Tutoriel] Copie impossible de " + SceneSource);
            Scene scene = EditorSceneManager.OpenScene(CheminScene, OpenSceneMode.Single);
            foreach (GameObject racine in scene.GetRootGameObjects())
                if (!RacinesConservees.Contains(racine.name)) Object.DestroyImmediate(racine);

            Bounds caisse = BornesRendu(scene.GetRootGameObjects().First(g => g.name == NomCaisse));
            float plateau = caisse.max.y;

            // --- Joueur
            XROrigin rig = Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None).First();
            Vector3 regard = CibleRegardDepart - DepartJoueur;
            regard.y = 0f;
            rig.transform.SetPositionAndRotation(DepartJoueur, Quaternion.LookRotation(regard.normalized, Vector3.up));
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig.transform);
            Transform tete = rig.Camera.transform;

            // --- Poste de branchement
            var poste = new GameObject("PosteBranchement").transform;
            var prise = Instancier(prefabPrise, poste, PositionPrise, Quaternion.identity);
            var telephone = Instancier(prefabTelephone, poste, new Vector3(PositionTelephone.x, plateau, PositionTelephone.y), Quaternion.Euler(0f, 90f, 0f));
            var chargeur = Instancier(prefabChargeur, poste, new Vector3(PositionChargeur.x, plateau + 0.025f, PositionChargeur.y), Quaternion.identity);
            Transform etagere = CreerEtagere(poste);

            Transform attacheTelephone = Trouver(telephone, PortTelephone + "/" + Attache);
            Transform attacheSortie = Trouver(chargeur, PortChargeur + "/" + Attache);
            Transform attachePrise = Trouver(prise, PortPrise + "/" + Attache);
            var grabChargeur = chargeur.GetComponent<XRGrabInteractable>();
            var snapChargeur = chargeur.GetComponent<RopeEndSnap>();
            VenirDansLaMain(grabChargeur);

            // --- Cable existant (SystemRope_model), surcharges locales a l'instance uniquement
            var cable = (GameObject)PrefabUtility.InstantiatePrefab(prefabCable, scene);
            cable.name = "Cable_Telephone";
            cable.transform.SetParent(poste, true);
            var corde = cable.GetComponentInChildren<Rope>(true);
            // Largeur d'un cable de chargeur : 3,5 mm de diametre (RopeMesh.ropeWidth est un rayon, en metres).
            Set(corde.GetComponent<RopeMesh>(), "ropeWidth", 0.00175f);
            var limiteur = cable.GetComponentInChildren<RopeDistanceLimiter>(true);
            Transform emboutTel = corde.StartPoint;   // extremite A -> telephone
            Transform emboutChg = corde.EndPoint;     // extremite B -> sortie du chargeur
            float hauteurEmbout = PositionEtagere.y + 0.015f + 0.033f; // plateau de l'etagere + rayon de la sphere de l'embout
            Placer(emboutTel, new Vector3(PositionEtagere.x - 0.07f, hauteurEmbout, PositionEtagere.z - 0.01f));
            Placer(emboutChg, new Vector3(PositionEtagere.x + 0.07f, hauteurEmbout, PositionEtagere.z - 0.01f));

            // Les sockets d'origine du cable (Anchor_A / Anchor_B) sont remplaces par les ports du telephone et du chargeur.
            var soLimiteur = new SerializedObject(limiteur);
            foreach (string champ in new[] { "anchorA", "anchorB" })
            {
                var ancre = soLimiteur.FindProperty(champ).objectReferenceValue as Transform;
                if (ancre == null) continue;
                ancre.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(ancre.gameObject);
            }
            Set(limiteur, "anchorA", attacheTelephone);
            Set(limiteur, "anchorB", attacheSortie);
            Set(corde, "startAnchor", attacheTelephone);
            Set(corde, "endAnchor", attacheSortie);
            Set(corde, "initialSlack", 0.6f);

            // RopeDistanceLimiter suppose que les ancres sont les points FIXES du cable (anchorA -> embout A -> embout B -> anchorB).
            // Ici les ancres sont les ports de destination, loin de l'etagere : la limite, calculee a la prise, enferme l'embout
            // dans une ellipse tres fine autour de sa position de depart, et il ne suit plus la main. Desactive, le limiteur
            // laisse passer la position demandee (RopeConstrainedGrabInteractable -> ConstrainTargetPosition).
            limiteur.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(limiteur);

            var grabTel = emboutTel.GetComponent<XRGrabInteractable>();
            var grabChg = emboutChg.GetComponent<XRGrabInteractable>();
            // Saisie au rayon : l'objet vient dans la main (sinon il reste au bout du rayon, a 2 m, impossible a brancher pour un debutant).
            VenirDansLaMain(grabTel);
            VenirDansLaMain(grabChg);
            var snapTel = emboutTel.GetComponent<RopeEndSnap>();
            var snapChg = emboutChg.GetComponent<RopeEndSnap>();
            // Usage documente de RopeEndSnap : sur les evenements de l'embout (verrouillage dans un socket, retour a l'etagere si lache).
            BrancherSnap(grabTel, snapTel);
            BrancherSnap(grabChg, snapChg);
            AjouterEmbout(emboutTel, "PH_M_PortTelephone");
            AjouterEmbout(emboutChg, "PH_M_PortChargeur");

            // Compatibilites : chaque port n'accepte que sa piece (SocketObjectFilter existant).
            var socketTel = Trouver(telephone, PortTelephone).GetComponent<XRSocketInteractor>();
            var socketSortie = Trouver(chargeur, PortChargeur).GetComponent<XRSocketInteractor>();
            var socketPrise = Trouver(prise, PortPrise).GetComponent<XRSocketInteractor>();
            Set(socketTel.GetComponent<SocketObjectFilter>(), "expectedObject", grabTel);
            Set(socketSortie.GetComponent<SocketObjectFilter>(), "expectedObject", grabChg);
            Set(socketPrise.GetComponent<SocketObjectFilter>(), "expectedObject", grabChargeur);

            // Une fois branche, l'embout suit son port (le chargeur peut etre deplace avec le cable deja branche).
            Suivre(emboutTel, attacheTelephone, socketTel);
            Suivre(emboutChg, attacheSortie, socketSortie);

            // --- Zone d'approche devant la caisse
            var zone = new GameObject("ZoneApproche");
            zone.transform.SetParent(poste, false);
            zone.layer = 2; // Ignore Raycast : les rayons de saisie et de teleportation l'ignorent
            zone.transform.position = new Vector3(caisse.center.x, 1.1f, caisse.min.z - 0.45f);
            var boite = zone.AddComponent<BoxCollider>();
            boite.isTrigger = true;
            boite.size = new Vector3(caisse.size.x, 2.2f, 0.9f);

            // --- Sous-titres existants (PH_SousTitres) pilotes par AlexSpeaker, sans voix ni personnage
            GameObject st = scene.GetRootGameObjects().First(g => g.name == "PH_SousTitres");
            st.transform.position = DepartJoueur + new Vector3(0f, 1.2f, 1f);
            var sousTitres = st.AddComponent<AlexSpeaker>();
            // Plus de bulles : sous-titres de debug (style des cartes), masques tant que « Afficher Sous Titres » est decoche.
            SousTitresDebugBuilder.Relier(sousTitres, SousTitresDebugBuilder.Construire(st.transform));
            // Voix d'Alex (fichiers Assets/Tutorial/Voix/Tuto_<champ>.mp3) : source 2D, le panneau suit deja la tete.
            var voix = st.AddComponent<AudioSource>();
            voix.playOnAwake = false;
            voix.spatialBlend = 0f;
            voix.priority = 0;
            voix.bypassReverbZones = true;
            Set(sousTitres, "voix", voix);

            // --- Controleur du tutoriel et transition existante
            var racineTuto = new GameObject("Tutorial_VR");
            var transition = racineTuto.AddComponent<Phase1Transition>();
            Set(transition, "sceneSuivante", SceneSource);
            var tuto = racineTuto.AddComponent<TutorielBranchement>();
            SetConnexion(tuto, "cableCoteTelephone", snapTel, attacheTelephone, null);
            SetConnexion(tuto, "cableCoteChargeur", snapChg, attacheSortie, null);
            SetConnexion(tuto, "chargeurDansPrise", snapChargeur, attachePrise, Trouver(chargeur, AttacheChargeur));
            Set(tuto, "tete", tete);
            Set(tuto, "sousTitres", sousTitres);
            Set(tuto, "transition", transition);
            // Textes dans un asset (modifiables via Assets/Contenu/TEXTES_DU_JEU.txt). Les voix Tuto_*.mp3 ne sont reliees
            // qu'a la creation de l'asset : ensuite, une replique modifiee garde sa voix retiree (sinon Alex dirait l'ancien texte).
            Set(tuto, "textes", ChargerOuCreerTextes());

            // --- Guidage : fleche sur l'objet utile, nom des boutons sur les manettes, tableau de mission
            Set(tuto, "repere", CreerRepere(poste, tete));
            SetListe(tuto, "aidesManettes", CreerAidesManettes(rig, tete));
            Set(tuto, "tableauMission", CreerTableauMission(poste, caisse, plateau));
            SetListe(tuto, "gachettes", TrouverGachettes());

            // --- Scenario « Brancher le telephone » : placement, cable raidi, regard, clignotements, teleporteur, sous-titres
            TutorielTelephoneSetup.Appliquer(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AjouterAuBuildEnPremier();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Tutoriel] Scene construite : {CheminScene} (plateau {plateau:F2} m, etagere {etagere.position}).");
        }

        // ================================================================== prefabs PH_

        static GameObject CreerTelephone()
        {
            // Telephone pose a plat, ecran vers le haut ; le port est au bout +Z (pivot sous le telephone).
            var racine = new GameObject("PH_Telephone");
            var visuel = Vide("Visual", racine.transform, Vector3.zero);
            Prim(PrimitiveType.Cube, "Corps", visuel, new Vector3(0f, 0.005f, 0f), new Vector3(0.075f, 0.01f, 0.155f), "PH_M_TelephoneCorps");
            Prim(PrimitiveType.Cube, "Ecran", visuel, new Vector3(0f, 0.0103f, -0.004f), new Vector3(0.066f, 0.0006f, 0.13f), "PH_M_TelephoneEcran");
            Prim(PrimitiveType.Cube, "RepereCable", visuel, new Vector3(0f, 0.005f, 0.0778f), new Vector3(0.022f, 0.006f, 0.003f), "PH_M_PortTelephone");

            Boite("Collider_Corps", racine.transform, new Vector3(0f, 0.005f, 0f), new Vector3(0.075f, 0.01f, 0.155f));
            Port(PortTelephone, racine.transform, new Vector3(0f, 0.005f, 0.0775f), Quaternion.Euler(0f, 180f, 0f),
                 new Vector3(0f, 0f, 0.035f), new Vector3(0.08f, 0.06f, 0.08f));
            return racine;
        }

        static GameObject CreerChargeur()
        {
            // Bloc secteur : broches en +Z (vers le mur), sortie du cable en -Z.
            var racine = new GameObject("PH_Chargeur");
            var visuel = Vide("Visual", racine.transform, Vector3.zero);
            Prim(PrimitiveType.Cube, "Corps", visuel, Vector3.zero, new Vector3(0.05f, 0.05f, 0.04f), "PH_M_ChargeurCorps");
            Prim(PrimitiveType.Cube, "Broche_G", visuel, new Vector3(-0.009f, 0f, 0.029f), new Vector3(0.004f, 0.004f, 0.018f), "PH_M_Broche");
            Prim(PrimitiveType.Cube, "Broche_D", visuel, new Vector3(0.009f, 0f, 0.029f), new Vector3(0.004f, 0.004f, 0.018f), "PH_M_Broche");
            Prim(PrimitiveType.Cube, "RepereSortie", visuel, new Vector3(0f, 0f, -0.0205f), new Vector3(0.02f, 0.009f, 0.002f), "PH_M_PortChargeur");

            var corps = Boite("Collider_Corps", racine.transform, Vector3.zero, new Vector3(0.05f, 0.05f, 0.04f));
            var attache = Vide(AttacheChargeur, racine.transform, new Vector3(0f, 0f, 0.02f)).transform;
            Port(PortChargeur, racine.transform, new Vector3(0f, 0f, -0.02f), Quaternion.identity,
                 new Vector3(0f, 0f, -0.035f), new Vector3(0.07f, 0.07f, 0.07f));

            var rb = racine.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var grab = racine.AddComponent<XRGrabInteractable>();
            grab.colliders.Clear();
            grab.colliders.Add(corps);              // le trigger du port de sortie ne sert pas a saisir le chargeur
            grab.attachTransform = attache;         // pose dans la prise (les sockets utilisent toujours ce point)
            grab.useDynamicAttach = true;           // la main garde sa prise la ou elle a saisi
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.attachEaseInTime = 0f;
            grab.throwOnDetach = false;
            var snap = racine.AddComponent<RopeEndSnap>();
            BrancherSnap(grab, snap);
            return racine;
        }

        static GameObject CreerPrise()
        {
            // Prise murale : dos contre le mur en z = 0, la piece s'enfonce selon +Z.
            var racine = new GameObject("PH_Prise");
            var visuel = Vide("Visual", racine.transform, Vector3.zero);
            Prim(PrimitiveType.Cube, "Plaque", visuel, new Vector3(0f, 0f, -0.005f), new Vector3(0.08f, 0.08f, 0.01f), "PH_M_PrisePlaque");
            var tg = Prim(PrimitiveType.Cylinder, "Trou_G", visuel, new Vector3(-0.009f, 0f, -0.0102f), new Vector3(0.007f, 0.0005f, 0.007f), "PH_M_PriseTrou");
            var td = Prim(PrimitiveType.Cylinder, "Trou_D", visuel, new Vector3(0.009f, 0f, -0.0102f), new Vector3(0.007f, 0.0005f, 0.007f), "PH_M_PriseTrou");
            tg.transform.localRotation = td.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            Boite("Collider_Plaque", racine.transform, new Vector3(0f, 0f, -0.005f), new Vector3(0.08f, 0.08f, 0.01f));
            Port(PortPrise, racine.transform, new Vector3(0f, 0f, -0.01f), Quaternion.identity,
                 new Vector3(0f, 0f, -0.05f), new Vector3(0.1f, 0.1f, 0.1f));
            return racine;
        }

        /// <summary>Port = socket XRI existant + filtre de compatibilite + trigger ; son enfant « Attache » donne la pose de la piece branchee
        /// (axe +Z = sens d'enfoncement).</summary>
        static void Port(string nom, Transform parent, Vector3 position, Quaternion rotationAttache, Vector3 centreTrigger, Vector3 tailleTrigger)
        {
            var port = Vide(nom, parent, position);
            var trigger = port.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = centreTrigger;
            trigger.size = tailleTrigger;
            var attache = Vide(Attache, port.transform, Vector3.zero).transform;
            attache.localRotation = rotationAttache;
            var socket = port.AddComponent<XRSocketInteractor>();
            socket.attachTransform = attache;
            port.AddComponent<SocketObjectFilter>();
        }

        static GameObject ChargerOuCreerPrefab(string chemin, Func<GameObject> creer)
        {
            var existant = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
            if (existant != null) return existant;
            GameObject temp = creer();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, chemin);
            Object.DestroyImmediate(temp);
            return prefab;
        }

        // ================================================================== scene

        static Transform Instancier(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(position, rotation);
            return go.transform;
        }

        static Transform CreerEtagere(Transform parent)
        {
            var etagere = Vide("Etagere_Cable", parent, Vector3.zero).transform;
            etagere.position = PositionEtagere;
            Prim(PrimitiveType.Cube, "Plateau", etagere, Vector3.zero, new Vector3(0.5f, 0.03f, 0.23f), "PH_M_Etagere", collider: true);
            Prim(PrimitiveType.Cube, "Rebord", etagere, new Vector3(0f, 0.025f, -0.11f), new Vector3(0.5f, 0.02f, 0.01f), "PH_M_Etagere", collider: true);
            Prim(PrimitiveType.Cube, "Equerre_G", etagere, new Vector3(-0.2f, -0.07f, 0.1f), new Vector3(0.02f, 0.12f, 0.03f), "PH_M_Etagere");
            Prim(PrimitiveType.Cube, "Equerre_D", etagere, new Vector3(0.2f, -0.07f, 0.1f), new Vector3(0.02f, 0.12f, 0.03f), "PH_M_Etagere");
            return etagere;
        }

        static void Placer(Transform t, Vector3 position)
        {
            t.position = position;
            t.rotation = Quaternion.identity;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }

        static void BrancherSnap(XRGrabInteractable grab, RopeEndSnap snap)
        {
            UnityEventTools.AddPersistentListener(grab.selectEntered, snap.OnSelectEntered);
            UnityEventTools.AddPersistentListener(grab.selectExited, snap.OnSelectExited);
            if (PrefabUtility.IsPartOfPrefabInstance(grab)) PrefabUtility.RecordPrefabInstancePropertyModifications(grab);
        }

        /// <summary>Fiche visible sur l'embout (couleur de son port), orientee vers l'arriere de l'axe d'enfoncement.</summary>
        static void AjouterEmbout(Transform embout, string materiau)
        {
            Prim(PrimitiveType.Cube, "Visual_Embout", embout, new Vector3(0f, 0f, -0.015f), new Vector3(0.014f, 0.009f, 0.03f), materiau);
        }

        /// <summary>ParentConstraint (composant Unity) active par le socket a la connexion : l'embout reste aligne sur son port.</summary>
        static void Suivre(Transform embout, Transform attache, XRSocketInteractor socket)
        {
            var contrainte = embout.gameObject.AddComponent<ParentConstraint>();
            contrainte.AddSource(new ConstraintSource { sourceTransform = attache, weight = 1f });
            contrainte.SetTranslationOffset(0, Vector3.zero);
            contrainte.SetRotationOffset(0, Vector3.zero);
            contrainte.translationAtRest = embout.localPosition;
            contrainte.rotationAtRest = embout.localEulerAngles;
            contrainte.weight = 1f;
            contrainte.locked = true;
            contrainte.constraintActive = false;
            var activer = (UnityAction<bool>)Delegate.CreateDelegate(typeof(UnityAction<bool>), contrainte, "set_constraintActive");
            UnityEventTools.AddBoolPersistentListener(socket.selectEntered, activer, true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(socket);
        }

        /// <summary>Repliques du tutoriel reliees a Assets/Tutorial/Voix/Tuto_{champ}.mp3 quand le fichier existe (sinon : sous-titre seul).</summary>
        static readonly string[] ChampsVoix =
        {
            "accueil", "regarderManettes", "brancherBloc", "reussiteBloc", "echecBloc", "chercherCable", "cableTrouve",
            "deplacerCable", "reussiteCable", "echecCable", "brancherTelephone", "conclusionBranche", "conclusionCourant",
            "teleportation", "chercherTeleporteur", "reussiteTeleportation", "fin", "aideGachette",
        };

        const string CheminActionsXRI = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/XRI Default Input Actions.inputactions";

        /// <summary>Saisie au rayon : la piece vient dans la main au lieu de rester au bout du rayon.</summary>
        static void VenirDansLaMain(XRGrabInteractable grab)
        {
            grab.farAttachMode = InteractableFarAttachMode.Near;
            if (PrefabUtility.IsPartOfPrefabInstance(grab)) PrefabUtility.RecordPrefabInstancePropertyModifications(grab);
        }

        /// <summary>Chevron lumineux (non eclaire) qui pointe vers le bas, au-dessus de la cible de l'etape.</summary>
        static RepereCible CreerRepere(Transform parent, Transform tete)
        {
            var racine = Vide("Repere", parent, Vector3.zero);
            var visuel = Vide("Visual", racine.transform, Vector3.zero);
            foreach (float cote in new[] { -1f, 1f })
            {
                var branche = Prim(PrimitiveType.Cube, cote < 0 ? "Branche_G" : "Branche_D", visuel.transform,
                                   new Vector3(0.022f * cote, 0.035f, 0f), new Vector3(0.018f, 0.085f, 0.018f), "PH_M_Repere");
                branche.transform.localRotation = Quaternion.Euler(0f, 0f, 32f * cote);
                branche.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            var repere = racine.AddComponent<RepereCible>();
            Set(repere, "visuel", visuel);
            Set(repere, "tete", tete);
            return repere;
        }

        /// <summary>Etiquette sur chaque manette (« Left Controller » / « Right Controller » du rig).
        /// Le deplacement (teleportation) n'est indique que sur la manette droite : un seul moyen, le plus confortable.</summary>
        static List<Object> CreerAidesManettes(XROrigin rig, Transform tete)
        {
            var aides = new List<Object>();
            Transform[] tous = rig.GetComponentsInChildren<Transform>(true);
            foreach ((string nom, bool droite) in new[] { ("Left Controller", false), ("Right Controller", true) })
            {
                Transform manette = tous.FirstOrDefault(t => t.name == nom);
                if (manette == null)
                {
                    Debug.LogWarning($"[Tutoriel] « {nom} » introuvable dans le rig : pas d'etiquette de boutons sur cette manette.");
                    continue;
                }
                var racine = Vide("AideManette", manette, new Vector3(0f, 0.09f, 0f));
                var fond = Prim(PrimitiveType.Quad, "Fond", racine.transform, new Vector3(0f, 0f, 0.002f), new Vector3(0.16f, 0.075f, 1f), "PH_M_FondAide");
                fond.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                TMPro.TextMeshPro texte = Texte("Texte", racine.transform, Vector3.zero, 0.13f, new Vector2(0.15f, 0.07f), Color.white);
                var aide = racine.AddComponent<AideManette>();
                Set(aide, "texte", texte);
                Set(aide, "fond", fond);
                Set(aide, "tete", tete);
                if (droite) Set(aide, "texteDeplacement", "<b>Joystick</b> : pousse vers l'avant,\nvise le sol, puis lâche\n= te déplacer");
                aides.Add(aide);
            }
            return aides;
        }

        /// <summary>Tableau de mission au mur, au-dessus du poste : les trois branchements, coches au fur et a mesure.</summary>
        static TMPro.TMP_Text CreerTableauMission(Transform parent, Bounds caisse, float plateau)
        {
            var racine = Vide("TableauMission", parent, Vector3.zero);
            racine.transform.position = new Vector3(caisse.center.x - 0.15f, plateau + 0.6f, MurNordZ - 0.01f);
            Prim(PrimitiveType.Quad, "Fond", racine.transform, new Vector3(0f, 0f, 0.003f), new Vector3(0.72f, 0.3f, 1f), "PH_M_FondAide")
                .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return Texte("Texte", racine.transform, Vector3.zero, 0.3f, new Vector2(0.66f, 0.26f), Color.white, TMPro.TextAlignmentOptions.Left);
        }

        /// <summary>Actions « Activate » (gachette) des deux mains, dans les actions XRI utilisees par le rig.</summary>
        static List<Object> TrouverGachettes()
        {
            var noms = new[] { "XRI Left Interaction/Activate", "XRI Right Interaction/Activate" };
            List<Object> refs = AssetDatabase.LoadAllAssetsAtPath(CheminActionsXRI)
                .OfType<UnityEngine.InputSystem.InputActionReference>()
                .Where(r => noms.Contains(r.name))
                .GroupBy(r => r.name).Select(g => g.First()) // l'asset contient des references en double pour une meme action
                .Cast<Object>().ToList();
            if (refs.Count != noms.Length)
                Debug.LogWarning($"[Tutoriel] Gachettes trouvees : {refs.Count}/{noms.Length} dans {CheminActionsXRI}. L'aide « mauvais bouton » sera incomplete.");
            return refs;
        }

        static TMPro.TextMeshPro Texte(string nom, Transform parent, Vector3 posLocale, float taille, Vector2 cadre, Color couleur,
                                       TMPro.TextAlignmentOptions alignement = TMPro.TextAlignmentOptions.Center)
        {
            var go = Vide(nom, parent, posLocale);
            var t = go.AddComponent<TMPro.TextMeshPro>();
            t.text = "";
            t.fontSize = taille;
            t.color = couleur;
            t.alignment = alignement;
            t.textWrappingMode = TMPro.TextWrappingModes.Normal;
            t.rectTransform.sizeDelta = cadre;
            t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            VulgElec.Phase1.EditorTools.ChartePolicesBuilder.Attacher(t); // police selon le role (charte Phase1_ChartePolices)
            return t;
        }

        static void SetConnexion(TutorielBranchement tuto, string champ, RopeEndSnap piece, Transform port, Transform contact)
        {
            var so = new SerializedObject(tuto);
            SerializedProperty p = so.FindProperty(champ);
            p.FindPropertyRelative("piece").objectReferenceValue = piece;
            p.FindPropertyRelative("port").objectReferenceValue = port;
            p.FindPropertyRelative("contact").objectReferenceValue = contact;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Relie Tuto_{champ}.mp3 a la replique du meme nom, avec les reglages d'import des voix d'Alex (mono, Vorbis, 22 kHz).</summary>
        public const string CheminTextes = Dossier + "/Tutoriel_Textes.asset";

        /// <summary>Asset des textes du tutoriel ; a sa creation, il reprend les voix Tuto_*.mp3 existantes.</summary>
        public static TutorielTextes ChargerOuCreerTextes()
        {
            var textes = AssetDatabase.LoadAssetAtPath<TutorielTextes>(CheminTextes);
            if (textes != null) return textes;
            textes = ScriptableObject.CreateInstance<TutorielTextes>();
            AssetDatabase.CreateAsset(textes, CheminTextes);
            TextesDuJeu.CompleterDepuisFichier(); // les textes viennent de TEXTES_DU_JEU.txt (aucune copie dans le code)
            foreach (string champ in ChampsVoix) RelierVoixTutoriel(textes, champ); // apres les textes : une voix suit son texte
            EditorUtility.SetDirty(textes);
            AssetDatabase.SaveAssets();
            return textes;
        }

        static void RelierVoixTutoriel(Object tuto, string champ)
        {
            string chemin = $"{DossierVoix}/Tuto_{champ}.mp3";
            if (!System.IO.File.Exists(chemin)) return; // pas de voix : sous-titre seul
            if (AssetImporter.GetAtPath(chemin) is AudioImporter imp && !imp.forceToMono)
            {
                imp.forceToMono = true;
                imp.loadInBackground = true;
                var s = imp.defaultSampleSettings;
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.45f;
                s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                s.sampleRateOverride = 22050;
                s.preloadAudioData = true;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }
            var so = new SerializedObject(tuto);
            so.FindProperty(champ).FindPropertyRelative("voix").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(chemin);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AjouterAuBuildEnPremier()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == CheminScene)) return;
            // Index 0 = scene lancee au demarrage du jeu. Les index des autres scenes sont decales de 1.
            scenes.Insert(0, new EditorBuildSettingsScene(CheminScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ================================================================== utilitaires

        static Transform Trouver(Transform racine, string chemin)
        {
            Transform t = racine.Find(chemin);
            if (t == null) throw new Exception($"[Tutoriel] Enfant « {chemin} » introuvable sous {racine.name}. Ne renomme pas les enfants fonctionnels des prefabs PH_.");
            return t;
        }

        static Bounds BornesRendu(GameObject go)
        {
            var rendus = go.GetComponentsInChildren<Renderer>();
            Bounds b = rendus[0].bounds;
            foreach (Renderer r in rendus) b.Encapsulate(r.bounds);
            return b;
        }

        static void CreerDossiers()
        {
            if (!AssetDatabase.IsValidFolder(Dossier)) AssetDatabase.CreateFolder("Assets", "Tutorial");
            if (!AssetDatabase.IsValidFolder(DossierPlaceholders)) AssetDatabase.CreateFolder(Dossier, "Placeholders");
            if (!AssetDatabase.IsValidFolder(DossierMateriaux)) AssetDatabase.CreateFolder(DossierPlaceholders, "Materiaux");
        }

        static void CreerMateriaux()
        {
            materiaux.Clear();
            Mat("PH_M_TelephoneCorps", new Color(0.18f, 0.19f, 0.22f));
            Mat("PH_M_TelephoneEcran", new Color(0.02f, 0.02f, 0.03f));   // ecran eteint : aucune icone de charge
            Mat("PH_M_PortTelephone", new Color(0.2f, 0.75f, 0.35f), new Color(0.1f, 0.5f, 0.2f));
            Mat("PH_M_ChargeurCorps", new Color(0.92f, 0.92f, 0.9f));
            Mat("PH_M_PortChargeur", new Color(1f, 0.55f, 0.1f), new Color(0.6f, 0.3f, 0.05f));
            Mat("PH_M_Broche", new Color(0.7f, 0.7f, 0.72f));
            Mat("PH_M_PrisePlaque", new Color(0.95f, 0.94f, 0.9f));
            Mat("PH_M_PriseTrou", new Color(0.05f, 0.05f, 0.05f));
            Mat("PH_M_Etagere", new Color(0.55f, 0.4f, 0.26f));
            // Guidage : non eclaire, donc toujours bien visible
            Mat("PH_M_Repere", new Color(1f, 0.84f, 0.2f), unlit: true);
            Mat("PH_M_FondAide", new Color(0.07f, 0.08f, 0.12f), unlit: true);
        }

        static void Mat(string nom, Color couleur, Color? emission = null, bool unlit = false)
        {
            string chemin = $"{DossierMateriaux}/{nom}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (m == null)
            {
                Shader shader = unlit ? Shader.Find("Universal Render Pipeline/Unlit")
                    : GraphicsSettings.currentRenderPipeline != null
                    ? GraphicsSettings.currentRenderPipeline.defaultShader
                    : Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(shader);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", couleur);
                m.color = couleur;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
                if (emission.HasValue)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emission.Value);
                }
                AssetDatabase.CreateAsset(m, chemin);
            }
            materiaux[nom] = m;
        }

        static GameObject Prim(PrimitiveType type, string nom, Transform parent, Vector3 posLocale, Vector3 echelle, string materiau, bool collider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = nom;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = posLocale;
            go.transform.localScale = echelle;
            go.GetComponent<Renderer>().sharedMaterial = materiaux[materiau];
            return go;
        }

        static Transform Prim(PrimitiveType type, string nom, GameObject parent, Vector3 posLocale, Vector3 echelle, string materiau) =>
            Prim(type, nom, parent.transform, posLocale, echelle, materiau).transform;

        static GameObject Vide(string nom, Transform parent, Vector3 posLocale)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = posLocale;
            return go;
        }

        static BoxCollider Boite(string nom, Transform parent, Vector3 centre, Vector3 taille)
        {
            var go = Vide(nom, parent, Vector3.zero);
            var b = go.AddComponent<BoxCollider>();
            b.center = centre;
            b.size = taille;
            return b;
        }

        static void Set(Object cible, string champ, object valeur)
        {
            var so = new SerializedObject(cible);
            SerializedProperty p = so.FindProperty(champ);
            if (p == null) throw new Exception($"[Tutoriel] Champ introuvable : {cible.GetType().Name}.{champ}");
            switch (valeur)
            {
                case null: p.objectReferenceValue = null; break;
                case Object o: p.objectReferenceValue = o; break;
                case float f: p.floatValue = f; break;
                case string s: p.stringValue = s; break;
                default: throw new Exception("Type non gere : " + valeur.GetType());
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
