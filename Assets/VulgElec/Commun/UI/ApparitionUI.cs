using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace VulgElec.Commun
{
    /// <summary>
    /// Anime l'apparition et la disparition d'une interface : opacite (CanvasGroup), taille et petite montee de la cible,
    /// puis cascade optionnelle d'elements (icones) qui « poppent » l'un apres l'autre. Reglages : asset ReglagesApparition.
    /// Interruptible : une disparition lancee pendant l'apparition repart de l'etat visible a cet instant (pas de saut).
    /// A placer sur la racine de l'interface ; l'objet est desactive a la fin de la disparition.
    /// S'execute apres les scripts qui placent l'interface (ordre 100) : le decalage vertical s'ajoute a leur position.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [MovedFrom(true, sourceNamespace: "VulgElec.Phase1", sourceAssembly: "Assembly-CSharp", sourceClassName: "ApparitionUI")]
    public class ApparitionUI : MonoBehaviour
    {
        [Tooltip("Durees, courbes, tailles, cascade : modifiables en direct.")]
        [SerializeField] ReglagesApparition reglages;
        [Tooltip("Opacite globale (vide = CanvasGroup de cet objet, ajoute si besoin).")]
        [SerializeField] CanvasGroup groupe;
        [Tooltip("Objet agrandi et deplace (vide = cet objet). Il grandit autour de son pivot.")]
        [SerializeField] Transform cible;
        [Tooltip("Elements qui apparaissent en cascade, dans cet ordre (icones...). Leur taille est animee, pas leur opacite.")]
        [SerializeField] Transform[] cascade = new Transform[0];
        [Tooltip("Desactiver l'objet a la fin de la disparition.")]
        [SerializeField] bool desactiverQuandCache = true;

        enum Etat { Cache, Apparition, Visible, Disparition }

        Etat etat = Etat.Cache;
        float temps;              // depuis le debut de la transition en cours
        float tempsCascade;       // depuis le debut de la cascade en cours
        bool cascadeEnCours;
        // Etat visuel au debut de la transition (pour repartir de l'etat courant si on interrompt).
        float alphaDebut, echelleDebut, decalageDebut;
        float alpha = 1f, echelle = 1f, decalage;
        Vector3 echelleBase;
        Vector3[] echellesElements;
        bool initialise;
        Vector3 positionApresDecalage;
        float decalageApplique;

        public bool Visible => etat == Etat.Apparition || etat == Etat.Visible;
        public ReglagesApparition Reglages { get => reglages; set => reglages = value; }

        void Awake() => Initialiser();

        void Initialiser()
        {
            if (initialise) return;
            initialise = true;
            if (cible == null) cible = transform;
            if (groupe == null && !TryGetComponent(out groupe)) groupe = gameObject.AddComponent<CanvasGroup>();
            echelleBase = cible.localScale;
            echellesElements = new Vector3[cascade.Length];
            for (int i = 0; i < cascade.Length; i++) echellesElements[i] = cascade[i] != null ? cascade[i].localScale : Vector3.one;
            positionApresDecalage = cible.position;
        }

        /// <summary>
        /// Affiche l'interface. Deja visible : « contenuChange » applique le reglage de changement de contenu
        /// (rejouer la cascade, tout rejouer ou rien).
        /// </summary>
        public void Montrer(bool contenuChange = false)
        {
            Initialiser();
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (reglages == null) { Appliquer(1f, 1f, 0f); etat = Etat.Visible; return; }

            if (Visible)
            {
                if (!contenuChange) return;
                switch (reglages.changementDeContenu)
                {
                    case ReglagesApparition.Changement.RejouerCascade: LancerCascade(); return;
                    case ReglagesApparition.Changement.Aucune: return;
                }
                // RejouerTout : repart de l'etat de depart.
                Appliquer(reglages.opaciteDepart, reglages.echelleDepart, reglages.decalageDepart);
            }
            else if (etat == Etat.Cache)
            {
                Appliquer(reglages.opaciteDepart, reglages.echelleDepart, reglages.decalageDepart);
            }
            // Depuis une disparition en cours : on repart de l'etat visible actuel.
            DemarrerTransition(Etat.Apparition);
            LancerCascade();
        }

        /// <summary>Masque l'interface (animation de disparition, puis desactivation).</summary>
        public void Cacher()
        {
            Initialiser();
            if (etat == Etat.Cache || etat == Etat.Disparition) return;
            if (reglages == null || !gameObject.activeInHierarchy) { Terminer(); return; }
            DemarrerTransition(Etat.Disparition);
        }

        void DemarrerTransition(Etat e)
        {
            etat = e;
            temps = 0f;
            alphaDebut = alpha;
            echelleDebut = echelle;
            decalageDebut = decalage;
        }

        void LancerCascade()
        {
            cascadeEnCours = reglages != null && reglages.cascade && cascade.Length > 0;
            tempsCascade = 0f;
            if (!cascadeEnCours) { RestaurerElements(); return; }
            for (int i = 0; i < cascade.Length; i++)
                if (cascade[i] != null) cascade[i].localScale = echellesElements[i] * reglages.echelleDepartElement;
        }

        void LateUpdate()
        {
            if (reglages == null) return;
            float dt = reglages.tempsReel ? Time.unscaledDeltaTime : Time.deltaTime;

            switch (etat)
            {
                case Etat.Apparition:
                {
                    temps += dt;
                    float t = Avancement(temps - reglages.delaiApparition, reglages.dureeApparition);
                    float k = reglages.courbeApparition.Evaluate(t);
                    Appliquer(Mathf.LerpUnclamped(alphaDebut, 1f, k), Mathf.LerpUnclamped(echelleDebut, 1f, k), Mathf.LerpUnclamped(decalageDebut, 0f, k));
                    if (t >= 1f) { etat = Etat.Visible; Appliquer(1f, 1f, 0f); }
                    break;
                }
                case Etat.Disparition:
                {
                    temps += dt;
                    float t = Avancement(temps, reglages.dureeDisparition);
                    float k = reglages.courbeDisparition.Evaluate(t);
                    Appliquer(Mathf.LerpUnclamped(alphaDebut, 0f, k), Mathf.LerpUnclamped(echelleDebut, reglages.echelleFin, k), Mathf.LerpUnclamped(decalageDebut, reglages.decalageFin, k));
                    if (t >= 1f) { Terminer(); return; }
                    break;
                }
                default:
                    Appliquer(alpha, echelle, decalage); // garde le decalage malgre les scripts qui replacent l'interface
                    break;
            }

            if (cascadeEnCours) AnimerCascade(dt);
        }

        void AnimerCascade(float dt)
        {
            tempsCascade += dt;
            bool fini = true;
            for (int i = 0; i < cascade.Length; i++)
            {
                if (cascade[i] == null) continue;
                float debut = reglages.delaiApparition + reglages.delaiCascade + i * reglages.intervalleCascade;
                float t = Avancement(tempsCascade - debut, reglages.dureeElement);
                if (t < 1f) fini = false;
                float k = Mathf.LerpUnclamped(reglages.echelleDepartElement, 1f, reglages.courbeElement.Evaluate(t));
                cascade[i].localScale = echellesElements[i] * k;
            }
            if (fini) { cascadeEnCours = false; RestaurerElements(); }
        }

        static float Avancement(float ecoule, float duree) => duree <= 0f ? (ecoule >= 0f ? 1f : 0f) : Mathf.Clamp01(ecoule / duree);

        void Appliquer(float a, float e, float d)
        {
            alpha = a;
            echelle = e;
            decalage = d;
            if (groupe != null) groupe.alpha = Mathf.Clamp01(a);
            cible.localScale = echelleBase * Mathf.Max(0f, e);

            // Decalage vertical : si un autre script a replace l'objet depuis la derniere image, sa position fait foi ;
            // sinon on retire l'ancien decalage avant d'appliquer le nouveau (pas d'accumulation).
            Vector3 position = cible.position;
            Vector3 sansDecalage = (position - positionApresDecalage).sqrMagnitude < 1e-10f ? position - Vector3.up * decalageApplique : position;
            cible.position = sansDecalage + Vector3.up * d;
            decalageApplique = d;
            positionApresDecalage = cible.position;
        }

        void RestaurerElements()
        {
            for (int i = 0; i < cascade.Length; i++)
                if (cascade[i] != null) cascade[i].localScale = echellesElements[i];
        }

        void Terminer()
        {
            etat = Etat.Cache;
            cascadeEnCours = false;
            RestaurerElements();
            Appliquer(reglages != null ? reglages.opaciteDepart : 0f, 1f, 0f);
            if (desactiverQuandCache) gameObject.SetActive(false);
        }

        void OnDisable()
        {
            // Desactive de l'exterieur pendant une animation : on repart proprement au prochain affichage.
            if (etat != Etat.Cache) { etat = Etat.Cache; cascadeEnCours = false; RestaurerElements(); }
        }
    }
}
