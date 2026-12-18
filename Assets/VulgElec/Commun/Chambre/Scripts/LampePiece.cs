using System.Collections;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine;
using UnityEngine.Rendering;

namespace VulgElec.Commun
{
    /// <summary>
    /// Lampe de la chambre (StandingLamp_01) allumee ou eteinte selon le courant.
    /// Sa lumiere est precalculee (PB06) : couper la Light ne changerait rien. La chambre est donc precalculee deux fois
    /// (menu Vulg'elec > Phase 1 > Lampe de la piece : precalculer allumee / eteinte) et on bascule entre les deux eclairages :
    /// lightmaps, Light Probes, reflets, et lueur de l'abat-jour. Aucune lumiere temps reel : cout nul sur le Quest 2.
    /// - Eteindre(true) : petite animation de coupure (gresillement) puis noir.
    /// - Allumer() : instantane.
    /// A refaire apres tout nouveau precalcul de la lumiere (sinon l'eclairage « eteint » ne correspond plus).
    /// </summary>
    [MovedFrom(true, sourceNamespace: "VulgElec.Phase1", sourceAssembly: "Assembly-CSharp", sourceClassName: "LampePiece")]
    public class LampePiece : MonoBehaviour
    {
        [Tooltip("Etat au lancement de la scene. Decoche dans Tutoriel_BrancherTelephone : au debut du jeu, il n'y a pas de courant.")]
        [SerializeField] bool allumeeAuDemarrage = true;
        [Tooltip("Abat-jour lumineux (Cover_01) : sa lueur s'eteint avec la lampe.")]
        [SerializeField] Renderer abatJour;

        [Header("Eclairage precalcule lampe eteinte (rempli par l'outil)")]
        [SerializeField] Texture2D[] lightmapsEteinte = new Texture2D[0];
        [Tooltip("Coefficients des Light Probes, 27 nombres par sonde.")]
        [SerializeField, HideInInspector] float[] sondesEteinte = new float[0];
        [SerializeField] ReflectionProbe[] reflets = new ReflectionProbe[0];
        [SerializeField] Texture[] refletsEteinte = new Texture[0];

        [Header("Animation de coupure")]
        [Tooltip("Alternance eteint / allume (secondes) avant le noir : la lampe gresille comme une ampoule qui lache.")]
        [SerializeField] float[] gresillement = { 0.07f, 0.06f, 0.12f, 0.05f, 0.05f, 0.09f };

        static readonly int IdEmission = Shader.PropertyToID("_EmissionColor");

        LightmapData[] lightmapsAllumee, lightmapsEteinteData;
        SphericalHarmonicsL2[] sondesAllumee, sondesEteinteSH;
        Texture[] refletsAllumee;
        MaterialPropertyBlock bloc;
        Coroutine anim;
        bool pret;

        public bool Allumee { get; private set; } = true;

        void Awake()
        {
            Preparer();
            Appliquer(allumeeAuDemarrage);
        }

        void Preparer()
        {
            if (pret) return;
            pret = true;
            bloc = new MaterialPropertyBlock();

            // Etat « allume » : l'eclairage precalcule charge avec la scene.
            lightmapsAllumee = LightmapSettings.lightmaps;
            if (lightmapsEteinte.Length == lightmapsAllumee.Length && lightmapsEteinte.Length > 0)
            {
                lightmapsEteinteData = new LightmapData[lightmapsEteinte.Length];
                for (int i = 0; i < lightmapsEteinte.Length; i++)
                    lightmapsEteinteData[i] = new LightmapData { lightmapColor = lightmapsEteinte[i], lightmapDir = lightmapsAllumee[i].lightmapDir, shadowMask = lightmapsAllumee[i].shadowMask };
            }
            else Debug.LogWarning($"[Lampe] Eclairage « lampe eteinte » absent ou perime ({lightmapsEteinte.Length} lightmap(s) pour {lightmapsAllumee.Length}) : " +
                                  "seule la lueur de l'abat-jour s'eteint. Relancer Vulg'elec > Phase 1 > Lampe de la piece.", this);

            LightProbes sondes = LightmapSettings.lightProbes;
            if (sondes != null)
            {
                sondesAllumee = sondes.bakedProbes;
                if (sondesEteinte.Length == sondesAllumee.Length * 27)
                {
                    sondesEteinteSH = VersSH(sondesEteinte);
                    // Copie : on ne modifie jamais l'asset precalcule (il serait altere en Play Mode dans l'editeur).
                    LightmapSettings.lightProbes = Instantiate(sondes);
                }
            }

            refletsAllumee = new Texture[reflets.Length];
            for (int i = 0; i < reflets.Length; i++) if (reflets[i] != null) refletsAllumee[i] = reflets[i].bakedTexture;
        }

        /// <summary>Le courant revient : la lampe s'allume tout de suite.</summary>
        public void Allumer()
        {
            Preparer();
            Arreter();
            Appliquer(true);
        }

        /// <summary>Le courant est coupe : gresillement (si anime) puis noir.</summary>
        public void Eteindre(bool anime = true)
        {
            Preparer();
            Arreter();
            if (anime && Allumee && isActiveAndEnabled) anim = StartCoroutine(Gresiller());
            else Appliquer(false);
        }

        void Arreter()
        {
            if (anim != null) StopCoroutine(anim);
            anim = null;
        }

        IEnumerator Gresiller()
        {
            bool etat = true;
            foreach (float d in gresillement)
            {
                etat = !etat;
                Appliquer(etat);
                yield return new WaitForSeconds(d);
            }
            Appliquer(false);
            anim = null;
        }

        void Appliquer(bool allumee)
        {
            Allumee = allumee;
            if (lightmapsEteinteData != null) LightmapSettings.lightmaps = allumee ? lightmapsAllumee : lightmapsEteinteData;
            if (sondesEteinteSH != null && LightmapSettings.lightProbes != null)
                LightmapSettings.lightProbes.bakedProbes = allumee ? sondesAllumee : sondesEteinteSH;
            for (int i = 0; i < reflets.Length; i++)
            {
                if (reflets[i] == null) continue;
                Texture t = allumee ? refletsAllumee[i] : (i < refletsEteinte.Length ? refletsEteinte[i] : null);
                if (t != null) reflets[i].bakedTexture = t;
            }
            if (abatJour != null)
            {
                abatJour.GetPropertyBlock(bloc);
                if (allumee) bloc.Clear(); // couleur d'emission du materiau
                else bloc.SetColor(IdEmission, Color.black);
                abatJour.SetPropertyBlock(bloc);
            }
        }

        static SphericalHarmonicsL2[] VersSH(float[] f)
        {
            var sh = new SphericalHarmonicsL2[f.Length / 27];
            for (int p = 0; p < sh.Length; p++)
                for (int c = 0; c < 3; c++)
                    for (int k = 0; k < 9; k++)
                        sh[p][c, k] = f[p * 27 + c * 9 + k];
            return sh;
        }

#if UNITY_EDITOR
        /// <summary>Utilise par l'outil de precalcul : enregistre l'eclairage « lampe eteinte ».</summary>
        public static float[] DepuisSH(SphericalHarmonicsL2[] sh)
        {
            var f = new float[sh.Length * 27];
            for (int p = 0; p < sh.Length; p++)
                for (int c = 0; c < 3; c++)
                    for (int k = 0; k < 9; k++)
                        f[p * 27 + c * 9 + k] = sh[p][c, k];
            return f;
        }
#endif
    }
}
