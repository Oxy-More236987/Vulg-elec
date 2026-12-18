// PB04.1 - Saisir un objet avec la gachette laterale (grip)
// Outil d'editeur : cree dans "Phase1_MixEnergetique" (et UNIQUEMENT elle) un cube
// soumis a la gravite que l'on peut prendre au grip, deplacer et lacher.
// Ce script ne s'execute que quand on clique sur le menu ; il ne touche a aucune autre scene.
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VulgElec.Commun;

namespace Olivini.EditorTools
{
    public static class ObjetSaisissableMaquette
    {
        const string NomScene = ScenesParcours.NomPhase1;
        const string NomObjet = "PB04.1 Objet saisissable";
        const string DossierMateriau = "Assets/VulgElec/Commun/Chambre/Materials";
        const string CheminMateriau = DossierMateriau + "/M_ObjetSaisissable.mat";

        [MenuItem("Vulg'elec/Phase 1/Prototypage/Créer un objet saisissable")]
        static void Creer()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != NomScene)
            {
                EditorUtility.DisplayDialog("PB04.1",
                    "La scene ouverte est \"" + scene.name + "\".\n\nOuvre \"" + NomScene +
                    "\" avant de lancer cet outil : on ne touche a aucune autre scene.", "OK");
                return;
            }

            GameObject existant = GameObject.Find(NomObjet);
            if (existant != null)
            {
                Selection.activeGameObject = existant;
                EditorGUIUtility.PingObject(existant);
                EditorUtility.DisplayDialog("PB04.1", "L'objet existe deja dans la scene, il est selectionne.", "OK");
                return;
            }

            // 1. Le cube visible (MeshRenderer + BoxCollider fournis par la primitive)
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(cube, "PB04.1 Objet saisissable");
            cube.name = NomObjet;
            cube.transform.localScale = Vector3.one * 0.1f; // 10 cm, facile a tenir
            cube.transform.position = TrouverPosition();

            Material mat = ChargerOuCreerMateriau();
            if (mat != null) cube.GetComponent<MeshRenderer>().sharedMaterial = mat;

            // 2. Physique : soumis a la gravite
            Rigidbody rb = cube.AddComponent<Rigidbody>();
            rb.mass = 0.5f;
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // ne traverse pas la table quand on le lache vite

            // 3. Interaction XR : prendre au grip, deplacer, lacher
            XRGrabInteractable grab = cube.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking; // suit la main sans traverser les objets
            grab.throwOnDetach = true;      // garde l'elan quand on le lache
            grab.useDynamicAttach = true;   // reste tenu la ou on l'a attrape (pas de "saut" dans la main)
            grab.selectMode = InteractableSelectMode.Single;

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = cube;
            EditorGUIUtility.PingObject(cube);
            Debug.Log("[PB04.1] Objet saisissable cree a " + cube.transform.position +
                      ". Sauvegarde la scene (Ctrl+S) puis teste en Play / sur le casque.");
        }

        // Pose le cube a cote d'un objet saisissable deja present (sur la table du template),
        // sinon 1 m devant la camera principale, sinon a une position par defaut.
        static Vector3 TrouverPosition()
        {
            XRGrabInteractable[] autres = Object.FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);
            if (autres.Length > 0)
                return autres[0].transform.position + new Vector3(0.25f, 0.15f, 0f);

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 avant = cam.transform.forward; avant.y = 0f;
                if (avant.sqrMagnitude < 0.01f) avant = Vector3.forward;
                return cam.transform.position + avant.normalized * 0.8f + Vector3.down * 0.4f;
            }
            return new Vector3(0f, 1.2f, 0.8f);
        }

        static Material ChargerOuCreerMateriau()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriau);
            if (mat != null) return mat;

            Shader shader = null;
            if (GraphicsSettings.currentRenderPipeline != null)
                shader = GraphicsSettings.currentRenderPipeline.defaultShader;
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;

            if (!AssetDatabase.IsValidFolder("Assets/VulgElec/Commun/Chambre")) AssetDatabase.CreateFolder("Assets", "Olivini");
            if (!AssetDatabase.IsValidFolder(DossierMateriau)) AssetDatabase.CreateFolder("Assets/VulgElec/Commun/Chambre", "Materials");

            mat = new Material(shader) { name = "M_ObjetSaisissable" };
            Color jaune = new Color(1f, 0.78f, 0.1f); // jaune "electrique"
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", jaune);
            else mat.color = jaune;
            AssetDatabase.CreateAsset(mat, CheminMateriau);
            AssetDatabase.SaveAssets();
            return mat;
        }
    }
}
#endif
