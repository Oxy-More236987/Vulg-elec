#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GogoGaga.OptimizedRopesAndCables;
using Unity.VRTemplate;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using VulgElec.Commun;
using Object = UnityEngine.Object;

namespace VulgElec.Tutoriel.EditorTools
{
    /// <summary>
    /// Applique le scenario « Brancher le telephone » a la scene Tutoriel_BrancherTelephone existante, sans la reconstruire
    /// (les autres outils — jardin, ambiance, lampes, polices — y ont deja fait leurs ajouts).
    /// Tout est fait en reglages Unity, visibles et modifiables dans l'Inspector :
    /// - joueur devant la table, etagere du cable a sa droite (hors de portee de main), teleporteur a cote de la table ;
    /// - cable du tutoriel = variante raidie de CableXR (le prefab de la phase 2 n'est pas modifie) ;
    /// - embout orange saisissable a distance (Far Attach Mode = Far), telephone saisissable et renvoye a sa place s'il est lache
    ///   avant d'etre branche (RopeEndSnap + « Socket Porteur ») ;
    /// - le TutorielBranchement est le « Starting Select Filter » des pieces ;
    /// - evenements persistants : CalloutGazeController (manettes, cable) -> RegardDebut / RegardFin, Teleport Anchor -> QuandTeleporte ;
    /// - clignotement jaune (ClignotementBouton) sur le bouton du cote, la gachette et le joystick des deux manettes ;
    /// - sous-titres affiches (Narrateur « Afficher Sous Titres »).
    /// Relancable sans risque : chaque reglage est remis a sa valeur, les ecouteurs ne sont jamais doubles.
    /// Menu : Vulg'elec > Tutoriel > Appliquer le scenario « Brancher le telephone ».
    /// </summary>
    public static class TutorielTelephoneSetup
    {
        const string CheminScene = TutorialVRBuilder.CheminScene;
        const string CheminCableBase = "Assets/VulgElec/Commun/Prefabs/CableXR.prefab";
        public const string CheminCableTutoriel = "Assets/VulgElec/Tutoriel/Cable_Tutoriel_Rigide.prefab";
        const string CheminActionsXRI = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/XRI Default Input Actions.inputactions";

        // Placement (repere de la chambre de Tutoriel_BrancherTelephone, mesure sur la scene) : caisse x 0.57 -> 2.15, face avant z = 12.09,
        // mur est interieur vers x = 3.1. Le joueur est face a la caisse (+Z) : sa droite est +X.
        const float ReculJoueur = 0.35f;                                            // distance entre le joueur et la face avant de la caisse
        static readonly Vector3 PositionEtagere = new Vector3(2.95f, 1.20f, 12.45f); // contre la partie pleine du mur est (pas devant la baie vitree), ~1,8 m a droite du joueur
        static readonly Quaternion RotationEtagere = Quaternion.Euler(0f, 90f, 0f);   // rebord tourne vers le joueur
        static readonly Vector3 PositionTeleporteur = new Vector3(0.00f, 0f, 12.25f); // a gauche de la caisse

        [MenuItem("Vulg'elec/Tutoriel/Appliquer le scenario « Brancher le telephone »")]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.OpenScene(CheminScene, OpenSceneMode.Single);
            Appliquer(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Tutoriel] Scenario « Brancher le telephone » applique a " + CheminScene);
        }

        /// <summary>Ligne de commande (-executeMethod), editeur ferme.</summary>
        public static void ConstruireEnBatch()
        {
            Scene scene = EditorSceneManager.OpenScene(CheminScene, OpenSceneMode.Single);
            Appliquer(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Applique le scenario a une scene Tutoriel_BrancherTelephone ouverte (appele aussi par TutorialVRBuilder).</summary>
        public static void Appliquer(Scene scene)
        {
            Transform[] Lister() => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform[] tout = Lister();
            Transform T(string nom) => tout.FirstOrDefault(t => t.name == nom) ?? throw new Exception($"[Tutoriel] « {nom} » introuvable dans {scene.name}.");

            var tuto = T("Tutoriel_BrancherTelephone").GetComponent<TutorielBranchement>();
            XROrigin rig = tout.Select(t => t.GetComponent<XROrigin>()).First(o => o != null);
            Transform tete = rig.Camera.transform;
            Bounds caisse = Bornes(T("WoodBox_01").gameObject);

            // --- 1. Joueur directement devant la table, face a elle
            rig.transform.SetPositionAndRotation(new Vector3(caisse.center.x, 0f, caisse.min.z - ReculJoueur), Quaternion.identity);
            Enregistrer(rig.transform);
            Transform zone = tout.FirstOrDefault(t => t.name == "ZoneApproche");
            if (zone != null) Object.DestroyImmediate(zone.gameObject); // plus d'etape « approche-toi »

            // --- 2. Cable : variante raidie propre au tutoriel, sur l'etagere a droite du joueur
            var so = new SerializedObject(tuto);
            var snapTel = (RopeEndSnap)so.FindProperty("cableCoteTelephone.piece").objectReferenceValue;
            var snapChg = (RopeEndSnap)so.FindProperty("cableCoteChargeur.piece").objectReferenceValue;
            var snapChargeur = (RopeEndSnap)so.FindProperty("chargeurDansPrise.piece").objectReferenceValue;
            Transform etagere = T("Etagere_Cable");
            etagere.SetPositionAndRotation(PositionEtagere, RotationEtagere);
            GameObject cable = UtiliserCableTutoriel(T("Cable_Telephone").gameObject);
            tout = Lister(); // le changement de prefab recree les objets du cable
            Rope corde = cable.GetComponentInChildren<Rope>(true);
            snapTel = corde.StartPoint.GetComponent<RopeEndSnap>();   // apres remplacement du prefab : memes objets, references relues
            snapChg = corde.EndPoint.GetComponent<RopeEndSnap>();
            Poser(snapTel.transform, etagere.TransformPoint(new Vector3(-0.09f, 0.048f, -0.01f)));
            Poser(snapChg.transform, etagere.TransformPoint(new Vector3(0.09f, 0.048f, -0.01f)));
            SetRef(so, "cableCoteTelephone.piece", snapTel);
            SetRef(so, "cableCoteChargeur.piece", snapChg);

            var grabChg = snapChg.GetComponent<XRGrabInteractable>();
            grabChg.farAttachMode = InteractableFarAttachMode.Far; // reste au bout du rayon : on le rapproche au joystick
            Enregistrer(grabChg);

            // --- 3. Telephone saisissable ; il revient a sa place s'il est lache sans etre branche
            Transform telephone = T("PH_Telephone");
            XRGrabInteractable grabTelephone = RendreSaisissable(telephone);
            SetRef(so, "telephone", grabTelephone);

            // --- 4. Seule la piece de l'etape en cours se prend a la main (filtre = le tutoriel)
            foreach (RopeEndSnap s in new[] { snapChargeur, snapChg, snapTel })
                AjouterFiltre(s.GetComponent<XRGrabInteractable>(), tuto);
            AjouterFiltre(grabTelephone, tuto);

            // --- 5. Regard : CalloutGazeController existants des manettes + un sur le cable
            var regardsManettes = tout.Select(t => t.GetComponent<CalloutGazeController>())
                .Where(g => g != null && g.transform.parent != null && g.transform.parent.name.EndsWith("Controller")).ToList();
            foreach (CalloutGazeController g in regardsManettes)
            {
                // Le Quest 2 n'a pas de suivi des yeux : le Gaze Interactor du rig est desactive au demarrage et reste fige.
                // Le regard vers la manette se mesure donc depuis la tete (camera).
                var sg = new SerializedObject(g);
                sg.FindProperty("m_GazeTransform").objectReferenceValue = tete;
                sg.ApplyModifiedPropertiesWithoutUndo();
                BrancherRegard(g, tuto);
            }
            SetListe(so, "regardsManettes", regardsManettes.Cast<Object>().ToList());
            CalloutGazeController regardCable = RegardCable(etagere, tete);
            BrancherRegard(regardCable, tuto);
            SetRef(so, "regardCable", regardCable);
            SetRef(so, "tete", tete);

            // --- 6. Clignotements (index 0 = gauche, 1 = droite) et joysticks de manipulation
            SetListe(so, "gachettesSaisie", Clignotants(tout, "Bumper"));
            SetListe(so, "joysticks", Clignotants(tout, "ThumbStick"));
            SetListe(so, "gachettesIndex", Clignotants(tout, "Trigger"));
            SetListe(so, "joysticksManipulation", Actions("XRI Left Interaction/Translate Manipulation", "XRI Right Interaction/Translate Manipulation"));
            SetListe(so, "gachettes", Actions("XRI Left Interaction/Activate", "XRI Right Interaction/Activate"));

            // --- 7. Teleporteur a cote de la table (Teleport Anchor existant)
            var ancre = tout.Select(t => t.GetComponent<TeleportationAnchor>()).First(a => a != null);
            ancre.transform.position = PositionTeleporteur;
            Enregistrer(ancre.transform);
            RetirerEcouteurs(ancre.teleporting, tuto);
            UnityEventTools.AddVoidPersistentListener(ancre.teleporting, tuto.QuandTeleporte);
            Enregistrer(ancre);
            SetRef(so, "teleporteur", ancre.teleportAnchorTransform != null ? ancre.teleportAnchorTransform : ancre.transform);

            // --- 8. Etiquettes des manettes : la teleportation se fait a la gachette sous l'index
            foreach (AideManette aide in tout.Select(t => t.GetComponent<AideManette>()).Where(a => a != null))
            {
                var sa = new SerializedObject(aide);
                sa.FindProperty("texteDeplacement").stringValue = "<b>Gâchette</b> (sous l'index) :\nvise le téléporteur,\npuis relâche = te déplacer";
                sa.ApplyModifiedPropertiesWithoutUndo();
            }

            // --- 9. Sous-titres affiches dans le tutoriel (reglage de la scene, garde entre deux Play Mode)
            var sousTitres = T("PH_SousTitres").GetComponent<Narrateur>();
            var st = new SerializedObject(sousTitres);
            st.FindProperty("afficherSousTitres").boolValue = true;
            st.ApplyModifiedPropertiesWithoutUndo();

            so.ApplyModifiedPropertiesWithoutUndo();
            ConfigurerSignaux(tuto);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        public static void ConfigurerSignaux(TutorielBranchement tuto)
        {
            var so = new SerializedObject(tuto);
            var signaux = Composant<SignauxTutoriel>(tuto.gameObject);
            var tel = (XRGrabInteractable)so.FindProperty("telephone").objectReferenceValue;
            signaux.ecran = tel.transform.Find("Visual/Ecran");
            signaux.destination = (Transform)so.FindProperty("teleporteur").objectReferenceValue;
            signaux.indicateur = AssetDatabase.LoadAssetAtPath<Material>("Assets/VulgElec/Tutoriel/Placeholders/Materiaux/PH_M_Repere.mat");
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/VulgElec/Commun/Chambre/Materials/Ambiance/M_Lisere.mat");
            foreach (var piece in new Component[] { tel, so.FindProperty("chargeurDansPrise.piece").objectReferenceValue as Component,
                       so.FindProperty("cableCoteChargeur.piece").objectReferenceValue as Component })
            {
                if (!piece) continue;
                var lisere = Composant<Olivini.LisereSaisissable>(piece.gameObject);
                lisere.MateriauLisere = mat;
                var sl = new SerializedObject(lisere);
                sl.FindProperty("intensiteRepos").floatValue = 0;
                sl.ApplyModifiedPropertiesWithoutUndo();
                var grab = piece.GetComponent<XRGrabInteractable>();
                grab.attachEaseInTime = .12f;
                Enregistrer(grab);
            }
            foreach (var aide in tuto.gameObject.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AideManette>(true)))
            {
                var a = new SerializedObject(aide);
                a.FindProperty("texteSaisie").stringValue = "<b>Bouton latéral</b>\n(sous ton majeur)\nserre pour saisir";
                a.FindProperty("texteLacher").stringValue = "Sur le port, relâche\nle bouton latéral";
                a.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(tuto.gameObject.scene);
        }

        // ================================================================== cable

        // Cable du tutoriel « rigide » : un cordon court et raide. Les deux embouts sont relies par un ConfigurableJoint
        // (limite douce) : quand le joueur tire l'embout orange, l'embout vert suit ; une fois l'orange branche au bloc,
        // le vert pend a cote, a portee de la table (etape 6).
        const float LongueurCordon = 0.30f;  // longueur affichee de la corde (m)
        const float EcartMaxEmbouts = 0.20f; // distance maximale entre les deux embouts (m)
        const float RayonCable = 0.005f;      // rayon du fil (m)
        const string CheminMateriauCable = "Assets/VulgElec/Tutoriel/Placeholders/Materiaux/PH_M_ChargeurCorps.mat";

        /// <summary>Variante de CableXR propre au tutoriel (creee si besoin, reglages remis a chaque passage).</summary>
        static GameObject PrefabCableTutoriel()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CheminCableTutoriel) == null)
            {
                var temp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CheminCableBase));
                PrefabUtility.SaveAsPrefabAsset(temp, CheminCableTutoriel); // instance d'un prefab -> Prefab Variant
                Object.DestroyImmediate(temp);
            }
            using (var edition = new PrefabUtility.EditPrefabContentsScope(CheminCableTutoriel))
            {
                Rope r = edition.prefabContentsRoot.GetComponentInChildren<Rope>(true);
                r.stiffness = 2500f;
                r.damping = 40f;
                r.extraSlack = 0.02f;
                var sr = new SerializedObject(r);
                sr.FindProperty("initialSlack").floatValue = 0.05f;
                sr.FindProperty("ropeLength").floatValue = LongueurCordon;
                sr.ApplyModifiedPropertiesWithoutUndo();
                // Cable blanc et plus epais, comme un vrai cable de chargeur : il se voit sur l'etagere
                // (le fil sombre de 3,5 mm de la phase 2 y est introuvable). RopeMesh impose son materiau au MeshRenderer.
                var maillage = r.GetComponent<RopeMesh>();
                maillage.material = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriauCable);
                maillage.ropeWidth = RayonCable;
                r.GetComponent<MeshRenderer>().sharedMaterial = maillage.material;

                // L'embout vert reste a distance limitee de l'orange ; l'orange n'est pas tire par le vert (masse ignoree).
                var joint = Composant<ConfigurableJoint>(r.StartPoint.gameObject);
                joint.connectedBody = r.EndPoint.GetComponent<Rigidbody>();
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedAnchor = Vector3.zero;
                joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
                joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
                joint.linearLimit = new SoftJointLimit { limit = EcartMaxEmbouts };
                joint.linearLimitSpring = new SoftJointLimitSpring { spring = 1500f, damper = 80f }; // rattrapage ferme, amorti sans rebond (masse 1)
                joint.connectedMassScale = 0f;
                joint.enableCollision = false;
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(CheminCableTutoriel);
        }

        static GameObject UtiliserCableTutoriel(GameObject instance)
        {
            GameObject variante = PrefabCableTutoriel();
            if (PrefabUtility.GetCorrespondingObjectFromSource(instance) != variante)
            {
                PrefabUtility.ReplacePrefabAssetOfPrefabInstance(instance, variante,
                    new PrefabReplacingSettings { changeRootNameToAssetName = false, objectMatchMode = ObjectMatchMode.ByHierarchy },
                    InteractionMode.AutomatedAction);
            }
            // Les reglages de raideur viennent de la variante : on retire les surcharges de l'instance.
            Rope r = instance.GetComponentInChildren<Rope>(true);
            var sr = new SerializedObject(r);
            foreach (string champ in new[] { "initialSlack", "stiffness", "damping", "extraSlack", "ropeLength" })
            {
                SerializedProperty p = sr.FindProperty(champ);
                if (p != null && p.prefabOverride) PrefabUtility.RevertPropertyOverride(p, InteractionMode.AutomatedAction);
            }
            // ... et l'aspect du cable (blanc, plus epais) : celui de la variante.
            var mats = new SerializedObject(r.GetComponent<MeshRenderer>()).FindProperty("m_Materials");
            if (mats.prefabOverride) PrefabUtility.RevertPropertyOverride(mats, InteractionMode.AutomatedAction);
            var sm = new SerializedObject(r.GetComponent<RopeMesh>());
            foreach (string champ in new[] { "material", "ropeWidth" })
            {
                SerializedProperty p = sm.FindProperty(champ);
                if (p != null && p.prefabOverride) PrefabUtility.RevertPropertyOverride(p, InteractionMode.AutomatedAction);
            }
            return instance;
        }

        static void Poser(Transform t, Vector3 position)
        {
            t.SetPositionAndRotation(position, Quaternion.identity);
            Enregistrer(t);
        }

        // ================================================================== telephone

        static XRGrabInteractable RendreSaisissable(Transform telephone)
        {
            var rb = Composant<Rigidbody>(telephone.gameObject);
            rb.isKinematic = true;
            rb.useGravity = false;
            var grab = Composant<XRGrabInteractable>(telephone.gameObject);
            grab.colliders.Clear();
            grab.colliders.Add(telephone.Find("Collider_Corps").GetComponent<Collider>()); // le trigger du port ne sert pas a saisir
            grab.useDynamicAttach = true;
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.attachEaseInTime = 0f;
            grab.throwOnDetach = false;
            grab.farAttachMode = InteractableFarAttachMode.Near;
            var snap = Composant<RopeEndSnap>(telephone.gameObject);
            var ss = new SerializedObject(snap);
            ss.FindProperty("socketPorteur").objectReferenceValue = telephone.Find("Port_Cable").GetComponent<XRSocketInteractor>();
            ss.ApplyModifiedPropertiesWithoutUndo();
            RetirerEcouteurs(grab.selectEntered, snap);
            RetirerEcouteurs(grab.selectExited, snap);
            UnityEventTools.AddPersistentListener(grab.selectEntered, snap.OnSelectEntered);
            UnityEventTools.AddPersistentListener(grab.selectExited, snap.OnSelectExited);
            Enregistrer(rb);
            Enregistrer(grab);
            Enregistrer(snap);
            return grab;
        }

        static void AjouterFiltre(XRBaseInteractable grab, TutorielBranchement tuto)
        {
            var s = new SerializedObject(grab);
            SerializedProperty liste = s.FindProperty("m_StartingSelectFilters");
            for (int i = 0; i < liste.arraySize; i++)
                if (liste.GetArrayElementAtIndex(i).objectReferenceValue == tuto) return;
            liste.arraySize++;
            liste.GetArrayElementAtIndex(liste.arraySize - 1).objectReferenceValue = tuto;
            s.ApplyModifiedPropertiesWithoutUndo();
            Enregistrer(grab);
        }

        // ================================================================== regard

        static CalloutGazeController RegardCable(Transform etagere, Transform tete)
        {
            Transform cible = etagere.Find("RegardCable");
            if (cible == null)
            {
                cible = new GameObject("RegardCable").transform;
                cible.SetParent(etagere, false);
            }
            cible.localPosition = new Vector3(0f, 0.05f, -0.01f); // milieu du cable pose sur l'etagere
            var g = Composant<CalloutGazeController>(cible.gameObject);
            var s = new SerializedObject(g);
            s.FindProperty("m_GazeTransform").objectReferenceValue = tete;
            s.FindProperty("m_FacingThreshold").floatValue = 0.9f; // cone d'environ 25 degres autour du regard
            s.ApplyModifiedPropertiesWithoutUndo();
            return g;
        }

        /// <summary>Facing Entered / Exited -> RegardDebut / RegardFin du tutoriel, avec le detecteur en argument.</summary>
        static void BrancherRegard(CalloutGazeController g, TutorielBranchement tuto)
        {
            foreach ((string champ, UnityAction<Object> appel) in new (string, UnityAction<Object>)[]
                     { ("m_FacingEntered", tuto.RegardDebut), ("m_FacingExited", tuto.RegardFin) })
            {
                var evt = (UnityEvent)typeof(CalloutGazeController).GetField(champ, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(g);
                RetirerEcouteurs(evt, tuto);
                UnityEventTools.AddObjectPersistentListener(evt, appel, g);
            }
            Enregistrer(g);
        }

        // ================================================================== manettes

        /// <summary>ClignotementBouton sur la piece « nom » du modele de chaque manette : [gauche, droite].</summary>
        static List<Object> Clignotants(Transform[] tout, string nom)
        {
            var res = new List<Object>();
            foreach (string manette in new[] { "Left Controller", "Right Controller" })
            {
                Transform piece = tout.FirstOrDefault(t => t.name == nom && t.GetComponent<Renderer>() != null && SousManette(t, manette));
                if (piece == null) { Debug.LogWarning($"[Tutoriel] Piece « {nom} » introuvable sous {manette} : pas de clignotement."); res.Add(null); continue; }
                var c = Composant<ClignotementBouton>(piece.gameObject);
                res.Add(c);
            }
            return res;
        }

        static bool SousManette(Transform t, string manette)
        {
            for (Transform p = t.parent; p != null; p = p.parent) if (p.name == manette) return true;
            return false;
        }

        static List<Object> Actions(params string[] noms)
        {
            var refs = AssetDatabase.LoadAllAssetsAtPath(CheminActionsXRI).OfType<InputActionReference>().ToList();
            return noms.Select(n => (Object)refs.FirstOrDefault(r => r.name == n)).ToList();
        }

        // ================================================================== utilitaires

        /// <summary>Composant existant, sinon ajoute (le ?? d Unity ne voit pas un composant absent).</summary>
        static T Composant<T>(GameObject go) where T : Component => go.TryGetComponent(out T c) ? c : go.AddComponent<T>();

        static void RetirerEcouteurs(UnityEventBase evt, Object cible)
        {
            for (int i = evt.GetPersistentEventCount() - 1; i >= 0; i--)
                if (evt.GetPersistentTarget(i) == cible) UnityEventTools.RemovePersistentListener(evt, i);
        }

        static void Enregistrer(Object o)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
            EditorUtility.SetDirty(o);
        }

        static void SetRef(SerializedObject so, string chemin, Object valeur)
        {
            SerializedProperty p = so.FindProperty(chemin) ?? throw new Exception("[Tutoriel] Champ introuvable : " + chemin);
            p.objectReferenceValue = valeur;
        }

        static void SetListe(SerializedObject so, string champ, List<Object> valeurs)
        {
            SerializedProperty p = so.FindProperty(champ) ?? throw new Exception("[Tutoriel] Champ introuvable : " + champ);
            p.arraySize = valeurs.Count;
            for (int i = 0; i < valeurs.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = valeurs[i];
        }

        static Bounds Bornes(GameObject go)
        {
            Renderer[] r = go.GetComponentsInChildren<Renderer>();
            Bounds b = r[0].bounds;
            foreach (Renderer x in r) b.Encapsulate(x.bounds);
            return b;
        }
    }
}
#endif
