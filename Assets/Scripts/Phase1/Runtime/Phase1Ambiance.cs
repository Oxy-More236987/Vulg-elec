using System.Collections;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Ambiance de toute la scene : nuit simulee et coupure de courant dans la piece.
    /// La scene est eclairee par des lightmaps precalculees (et le post-process est coupe sur Quest 2) :
    /// baisser les lumieres ne suffit pas. Un voile sombre entoure donc la camera (une sphere transparente, comme
    /// le fondu du template VR), dessine juste apres le decor. Ce qui doit rester lisible ou lumineux (fenetres de la
    /// ville, tableau de bord, textes, halos) est dessine apres le voile grace a sa file de rendu (Render Queue > 2501).
    /// On voit toujours un peu le decor : l'opacite est plafonnee.
    /// </summary>
    public class Phase1Ambiance : MonoBehaviour
    {
        [Tooltip("Sphere du voile (materiau transparent, file 2501). Rattachee a la camera principale au demarrage.")]
        [SerializeField] Renderer voile;
        [SerializeField, Min(0.05f)] float rayonVoile = 0.25f;

        [Header("Nuit")]
        [SerializeField] Color couleurNuit = new Color(0.01f, 0.02f, 0.07f);
        [SerializeField, Range(0f, 1f)] float opaciteNuit = 0.62f;
        [SerializeField, Range(0f, 1f)] float opaciteNuageux = 0.12f;

        [Header("Coupure de courant dans la piece")]
        [SerializeField] Color couleurCoupure = new Color(0f, 0f, 0.01f);
        [SerializeField, Range(0f, 1f)] float opaciteCoupure = 0.6f;
        [Tooltip("Opacite maximale du voile : le decor reste un peu visible, meme de nuit pendant une coupure.")]
        [SerializeField, Range(0f, 1f)] float opaciteMax = 0.86f;
        [SerializeField, Min(0.05f)] float dureeRetour = 0.8f;
        [Tooltip("Lampe de la chambre : gresille et s'eteint a la coupure, se rallume d'un coup au retour du courant.")]
        [SerializeField] LampePiece lampe;

        static readonly int IdCouleur = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock bloc;
        float nuit;
        float coupure;       // 0 = courant, 1 = coupure
        Coroutine anim;
        Transform cameraSuivie;

        public bool EnCoupure { get; private set; }
        public float Opacite { get; private set; }

        void Awake()
        {
            bloc = new MaterialPropertyBlock();
            if (voile != null) voile.enabled = false;
        }

        void LateUpdate()
        {
            RattacherALaCamera();
            Appliquer();
        }

        void OnDisable()
        {
            if (voile != null) voile.enabled = false;
        }

        void OnDestroy()
        {
            // Le voile est enfant de la camera : il ne doit pas survivre a la phase (camera persistante possible).
            if (voile != null && voile.transform.parent != transform) Destroy(voile.gameObject);
        }

        void RattacherALaCamera()
        {
            if (voile == null || cameraSuivie != null) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            cameraSuivie = cam.transform;
            voile.transform.SetParent(cameraSuivie, false);
            voile.transform.localPosition = Vector3.zero;
            voile.transform.localRotation = Quaternion.identity;
            voile.transform.localScale = Vector3.one * (rayonVoile * 2f);
        }

        /// <summary>0 = plein jour, 1 = nuit noire. Appele par Phase1World a chaque heure simulee.</summary>
        public void DefinirNuit(float facteurNuit, bool nuageux)
        {
            nuit = Mathf.Clamp01(facteurNuit + (nuageux ? opaciteNuageux * (1f - facteurNuit) : 0f));
        }

        /// <summary>Coupure dans la piece : clignotement puis noir (le decor reste devinable).</summary>
        public void Couper()
        {
            EnCoupure = true;
            if (lampe != null) lampe.Eteindre(true);
            Lancer(Clignoter(true));
        }

        /// <summary>Le courant revient (relance, epilogue).</summary>
        public void Retablir(bool immediat = false)
        {
            EnCoupure = false;
            if (lampe != null) lampe.Allumer(); // toujours instantane, meme quand le voile revient en douceur
            if (immediat)
            {
                if (anim != null) StopCoroutine(anim);
                anim = null;
                coupure = 0f;
                return;
            }
            Lancer(Clignoter(false));
        }

        void Lancer(IEnumerator routine)
        {
            if (anim != null) StopCoroutine(anim);
            anim = isActiveAndEnabled ? StartCoroutine(routine) : null;
            if (anim == null) coupure = EnCoupure ? 1f : 0f;
        }

        IEnumerator Clignoter(bool versNoir)
        {
            // Quelques battements comme un neon qui lache (ou qui redemarre), puis transition douce.
            float[] etats = versNoir ? new[] { 1f, 0.2f, 0.85f, 0f, 0.6f } : new[] { 0.3f, 1f, 0.5f };
            foreach (float e in etats)
            {
                coupure = 1f - e; // e = niveau de lumiere
                yield return new WaitForSeconds(0.07f);
            }
            float depart = coupure, cible = versNoir ? 1f : 0f;
            float duree = versNoir ? 0.3f : dureeRetour;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duree)
            {
                coupure = Mathf.Lerp(depart, cible, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            coupure = cible;
            anim = null;
        }

        void Appliquer()
        {
            float aNuit = nuit * opaciteNuit;
            float aCoupure = coupure * opaciteCoupure;
            Opacite = Mathf.Min(opaciteMax, 1f - (1f - aNuit) * (1f - aCoupure));
            if (voile == null) return;
            voile.enabled = cameraSuivie != null && Opacite > 0.003f;
            if (!voile.enabled) return;
            float poidsCoupure = aCoupure / Mathf.Max(0.0001f, aNuit + aCoupure);
            Color c = Color.Lerp(couleurNuit, couleurCoupure, poidsCoupure);
            c.a = Opacite;
            voile.GetPropertyBlock(bloc);
            bloc.SetColor(IdCouleur, c);
            voile.SetPropertyBlock(bloc);
        }
    }
}
