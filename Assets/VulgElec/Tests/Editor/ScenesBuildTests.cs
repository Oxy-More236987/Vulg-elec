using System.Linq;
using NUnit.Framework;
using UnityEditor;
using VulgElec.Commun;

public class ScenesBuildTests
{
    [Test]
    public void LeBuildContientLeParcoursDansLOrdre()
    {
        var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path);
        CollectionAssert.AreEqual(new[] { ScenesParcours.Tutoriel, ScenesParcours.Phase1, ScenesParcours.Phase2 }, scenes);
    }
}
