using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using VulgElec.Commun;
using VulgElec.Phase1;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

public class ParcoursVRTests
{
    // Les MonoBehaviour restent dans Assembly-CSharp, hors de portée des asmdef.
    static MonoBehaviour Trouver(string nom) => Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
        .First(x => x && x.GetType().Name == nom);
    const BindingFlags Champs = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static object Lire(object o, string nom) => o.GetType().GetField(nom, Champs).GetValue(o);
    static void Appeler(object o, string nom, params object[] args) => o.GetType().GetMethod(nom, Champs).Invoke(o, args);
    static float Valeur(object o, string nom) => (float)o.GetType().GetProperty(nom).GetValue(o);

    static IEnumerator AttendreFinFondu()
    {
        var transition = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .FirstOrDefault(x => x && x.GetType().Name == "SceneTransitionManager");
        bool FonduEnCours() => transition && (bool)Lire(transition, "chargement");
        float limite = Time.realtimeSinceStartup + 10f;
        while (FonduEnCours() && Time.realtimeSinceStartup < limite)
            yield return null;

        Assert.IsFalse(FonduEnCours(), "Le fondu doit rendre la main avant la prochaine action.");
    }

    [UnityTest]
    public IEnumerator MontageEtRetour()
    {
        yield return SceneManager.LoadSceneAsync(ScenesParcours.NomTutoriel);
        yield return null;
#if UNITY_EDITOR
        if (Application.isBatchMode)
        {
            // Les sélections manuelles du test ne dépendent pas du suivi des manettes.
            var modalite = Object.FindFirstObjectByType<XRInputModalityManager>();
            Assert.IsNotNull(modalite);
            modalite.enabled = false;
            modalite.leftController.SetActive(true);
            modalite.rightController.SetActive(true);
        }
        else
        {
            var simulateur = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Samples/XR Interaction Toolkit/3.5.1/XR Device Simulator/XR Device Simulator.prefab");
            if (simulateur && !Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Any(x => x && x.GetType().Name == "XRDeviceSimulator"))
                Object.Instantiate(simulateur);
        }
        yield return null;
#endif
        var tuto = Trouver("TutorielBranchement");
        var alex = Lire(tuto, "sousTitres");
        tuto.GetType().GetField("limiteRegard", Champs).SetValue(tuto, .25f);
        foreach (var id in new [] { "chargeurDansPrise", "cableCoteChargeur", "cableCoteTelephone" })
        {
            var c = Lire(tuto, id);
            var piece = (Component)Lire(c, "piece");
            var port = (Transform)Lire(c, "port");
            var socket = port.GetComponentInParent<XRSocketInteractor>();
            IXRSelectInteractable grab = piece.GetComponent<XRGrabInteractable>();
            string etape = id == "chargeurDansPrise" ? "Bloc" : id == "cableCoteChargeur" ? "Cable" : "Telephone";
            float debut = Time.time;
            while (Lire(tuto,"etape").ToString() != etape && Time.time-debut < 15)
            {
                Appeler(alex, "Passer");
                yield return null;
            }
            Assert.AreEqual(etape, Lire(tuto,"etape").ToString());
            if (etape == "Bloc")
            {
                var mauvais = (Transform)Lire(Lire(tuto,"cableCoteChargeur"),"port");
                Assert.IsFalse(socket.interactionManager.IsSelectPossible(mauvais.GetComponentInParent<XRSocketInteractor>(), grab));
                Vector3 origine = piece.transform.position;
                piece.transform.position += Vector3.right * .16f;
                ((MonoBehaviour)piece).StartCoroutine("Retourner");
                yield return new WaitForSeconds(.24f);
                var mains = Object.FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None);
                foreach (var cote in new[]{InteractorHandedness.Left, InteractorHandedness.Right})
                {
                    var main = mains.First(x => x.handedness == cote);
                    Assert.IsTrue(socket.interactionManager.IsSelectPossible(main, grab), cote.ToString());
                    main.StartManualInteraction(grab);
                    Assert.IsTrue(grab.isSelected);
                    yield return null;
                    main.EndManualInteraction();
                    yield return new WaitForSeconds(.22f);
                }
                yield return new WaitForSeconds(.85f);
                Assert.Less(Vector3.Distance(origine,piece.transform.position), .005f);
            }
            if (etape == "Telephone")
                ((Component)Lire(tuto,"telephone")).transform.position += piece.transform.position - port.position;
            Assert.IsTrue(socket.interactionManager.IsSelectPossible(socket, grab), id);
            socket.interactionManager.SelectEnter(socket, grab);
            yield return new WaitForSeconds(.5f);
            Assert.IsTrue((bool)c.GetType().GetMethod("Branchee").Invoke(c, new object[]{ .005f }), id);
        }
        yield return new WaitForSeconds(6);
        Assert.IsNotNull(GameObject.Find("Jauge_Croix"));
        Assert.IsNotNull(GameObject.Find("Jauge_Batterie"));
    }

    [UnityTest]
    public IEnumerator TransitionDuTutorielVersLaPhase1()
    {
        yield return SceneManager.LoadSceneAsync(ScenesParcours.NomTutoriel);
        var transition = Trouver("TransitionScene");
        Assert.AreEqual(ScenesParcours.Phase1, Propriete(transition, "SceneSuivante"));

        Appeler(transition, "Declencher");
        float limite = Time.realtimeSinceStartup + 15f;
        while (SceneManager.GetActiveScene().path != ScenesParcours.Phase1 && Time.realtimeSinceStartup < limite)
            yield return null;

        Assert.AreEqual(ScenesParcours.Phase1, SceneManager.GetActiveScene().path);
        yield return AttendreFinFondu();
    }

    [UnityTest]
    public IEnumerator ProductionEtReserve()
    {
        yield return SceneManager.LoadSceneAsync(ScenesParcours.NomPhase1);
        yield return null;
        var monde = Trouver("Phase1World");
        var lac = Trouver("NiveauRiviere");
        var r = (Phase1BalanceSettings)Lire(Trouver("Phase1Director"), "reglages");
        Appeler(monde, "Initialiser", r);
        Appeler(monde, "DefinirSourcesPosees", true, true);
        Appeler(monde, "Appliquer", new SimulationSample { heure=12, hydraulique=r.hydroDebitMax, eolien=r.EolienMaxSurEssai() });
        Assert.AreEqual(1, Valeur(monde, "DebitNormalise"));
        Appeler(monde, "Animer", true);
        Assert.Greater(Valeur(monde,"VitesseRotor"),0);
        yield return new WaitForSeconds(2);
        Assert.Less(Valeur(lac,"NiveauAffiche"),.05f);
        Appeler(monde,"Reinitialiser");
        Assert.Zero(Valeur(monde,"DebitNormalise"));
        yield return new WaitForSeconds(2);
        Assert.Greater(Valeur(lac,"NiveauAffiche"),.95f);
        Assert.Zero(Valeur(monde,"VitesseRotor"));
    }

    static object Propriete(object o, string nom) => o.GetType().GetProperty(nom).GetValue(o);

    static bool Poser(Component source, Component socle)
    {
        var cible = (Transform)Propriete(socle, "PointDeFixation");
        source.transform.position += cible.position - (Vector3)Propriete(source, "Centre");
        Physics.SyncTransforms();
        return (bool)socle.GetType().GetMethod("Poser").Invoke(socle, new object[]{source});
    }

    [UnityTest]
    public IEnumerator QuatreEssaisEtConclusion()
    {
        yield return SceneManager.LoadSceneAsync(ScenesParcours.NomPhase1);
        yield return null;
        var d = Trouver("Phase1Director");
        var alex = Lire(d,"alex");
        var mix = ((IEnumerable)Lire(d,"sources")).Cast<Component>().ToArray();
        var socles = ((IEnumerable)Lire(d,"socles")).Cast<Component>().ToArray();
        var progres = (Phase1Progress)Propriete(d,"Progres");
        var profil = Object.Instantiate((Phase1BalanceSettings)Lire(d,"reglages"));
        profil.dureeReelleSecondes = 3;
        d.GetType().GetField("reglages", Champs).SetValue(d, profil);
        Appeler(d,"DemarrerPhase");
        int poses = 0;
        bool refus = false, charbon = false;
        float depart = Time.realtimeSinceStartup;
        try
        {
            Time.timeScale = 4;
            while (d && Time.realtimeSinceStartup - depart < 95)
            {
                Appeler(alex, "Passer");
                string etat = Propriete(d,"Etat").ToString();
                if (etat == "AttentePose")
                {
                    var s = mix[poses];
                    var libres = socles.Where(x => (bool)Propriete(x,"EstLibre")).ToArray();
                    bool Admis(Component x) => (bool)d.GetType().GetMethod("SourceAdmise").Invoke(d,new object[]{s,x});
                    var incompatible = libres.FirstOrDefault(x => !Admis(x));
                    if (incompatible)
                    {
                        Assert.IsFalse(Poser(s, incompatible));
                        refus = true;
                    }
                    var bon = libres.First(Admis);
                    Assert.IsTrue(Poser(s, bon));
                    Assert.IsFalse(Poser(s, bon));
                    poses++;
                }
                else if (etat == "AttenteLancement") Appeler(Lire(d,"boutonLancement"),"Appuyer");
                else if (!charbon && (bool)Propriete(d,"AttenteUsineCharbon"))
                {
                    charbon = Poser((Component)Lire(d,"usineCharbon"),(Component)Lire(d,"socleCharbon"));
                    Assert.IsTrue(charbon);
                }
                if (etat == "Terminee") break;
                yield return null;
            }
            Assert.AreEqual(4, poses);
            Assert.IsTrue(progres.PhaseTerminee);
            Assert.IsTrue(refus, "socle incompatible");
            Assert.IsTrue(charbon, "charbon");
            Assert.IsTrue(!d || Propriete(d,"Etat").ToString()=="Terminee");
            const string sceneParcours = ScenesParcours.NomPhase2;
            float limite = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().name != sceneParcours && Time.realtimeSinceStartup < limite)
                yield return null;
            Assert.AreEqual(sceneParcours, SceneManager.GetActiveScene().name);
            var parcours = Trouver("ParcoursReseau");
            Assert.AreEqual(3, ((System.Array)Lire(parcours, "postes")).Length);
            yield return new WaitForSecondsRealtime(1);
        }
        finally
        {
            Time.timeScale = 1;
            Object.Destroy(profil);
        }
    }

#if UNITY_EDITOR
    const string DiagnosticCables = "Assets/VulgElec/Tests/Scenes/DiagnosticCables.unity";
    const string DiagnosticFondu = "Assets/VulgElec/Tests/Scenes/DiagnosticFondu.unity";
    const string DiagnosticRaccordement = "Assets/VulgElec/Tests/Scenes/DiagnosticRaccordement.unity";

    [UnityTest]
    public IEnumerator TransitionEntreDiagnosticsHorsBuild()
    {
        Assert.AreEqual(-1, SceneUtility.GetBuildIndexByScenePath(DiagnosticCables));
        Assert.AreEqual(-1, SceneUtility.GetBuildIndexByScenePath(DiagnosticFondu));
        yield return ChargerDiagnostic(DiagnosticCables);
        yield return CliquerEtAttendre(DiagnosticFondu);
        yield return CliquerEtAttendre(DiagnosticCables);
    }

    static IEnumerator CliquerEtAttendre(string destination)
    {
        var commande = Trouver("BoutonSceneDiagnostic");
        var clic = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(x => x && x.GetType().FullName == "UnityEngine.UI.Button")
            .Select(x => (UnityEvent)Propriete(x, "onClick"))
            .FirstOrDefault(e => Enumerable.Range(0, e.GetPersistentEventCount()).Any(i =>
                e.GetPersistentTarget(i) == commande && e.GetPersistentMethodName(i) == "PlayGame"));

        Assert.IsNotNull(clic, "Le bouton de diagnostic doit appeler la transition via son événement Inspector.");
        clic.Invoke();
        float limite = Time.realtimeSinceStartup + 15f;
        while (SceneManager.GetActiveScene().path != destination && Time.realtimeSinceStartup < limite)
            yield return null;

        Assert.AreEqual(destination, SceneManager.GetActiveScene().path);
        yield return AttendreFinFondu();
    }

    static AsyncOperation ChargerDiagnostic(string scene) =>
        EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));

    [UnityTest]
    public IEnumerator RaccordementEtRelance()
    {
        for (int i=0; i<2; i++)
        {
            yield return ChargerDiagnostic(DiagnosticRaccordement);
            yield return null;
            var piece = Trouver("RopeEndSnap");
            var grab = piece.GetComponent<XRGrabInteractable>();
            if (!grab.enabled)
                piece = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                    .First(x => x && x.GetType().Name=="RopeEndSnap" && x.GetComponent<XRGrabInteractable>().enabled);
            IXRSelectInteractable bout = piece.GetComponent<XRGrabInteractable>();
            var prise = Object.FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None)
                .First(x => x.interactionManager.IsSelectPossible(x, bout));
            prise.interactionManager.SelectEnter(prise, bout);
            float limite = Time.time + 2;
            while (!(bool)Propriete(piece, "IsSnapped") && Time.time < limite) yield return null;
            Assert.IsTrue((bool)Propriete(piece, "IsSnapped"), piece.name + " / " + prise.name);
            Assert.IsFalse(piece.GetComponent<XRGrabInteractable>().enabled);
            Appeler(piece, "ResetEnd");
            Assert.IsFalse((bool)Propriete(piece, "IsSnapped"));
            Assert.IsNotEmpty(Object.FindObjectsByType<XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        }
    }
#endif
}
