using System.Collections.Generic;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Racine de la meteo visible au-dessus de la maquette : se cale sur la maquette (emprise, hauteur, echelle),
    /// recoit l'etat meteo vise, fait les transitions et anime les modules enfants (nuages, pluie, vent).
    /// Ne decide rien : l'etat vient du scenario (MeteoScenarioPhase1), ou de l'apercu dans l'editeur.
    ///
    /// Repere des effets (ce GameObject) : origine au centre de l'emprise, au niveau du point le plus haut de la maquette,
    /// axes de la maquette (lacet seul), 1 unite = 1 m a l'echelle de reference ; il suit la maquette si elle est
    /// deplacee ou redimensionnee.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public class MeteoMaquette : MonoBehaviour
    {
        [Header("Maquette")]
        [Tooltip("Transform de reference de la maquette. Les effets la suivent si elle bouge ou change d'echelle.")]
        [SerializeField] Transform maquette;
        [Tooltip("Renderer dont les limites definissent l'emprise (le relief de la maquette, sans la table). " +
                 "Sert seulement au calibrage (bouton « Calibrer sur la maquette »).")]
        [SerializeField] Renderer surfaceReference;
        [Tooltip("Emprise dans le repere local de la maquette (calculee par le calibrage).")]
        [SerializeField] Bounds empriseLocale = new Bounds(Vector3.zero, Vector3.one);
        [SerializeField, HideInInspector] float echelleReference = 1f;
        [Tooltip("Retrait des effets par rapport au bord de l'emprise (m).")]
        [SerializeField, Min(0f)] float marge = 0.05f;

        [Header("Hauteur des effets (m, au-dessus du point le plus haut de la maquette)")]
        [Tooltip("Base de la couche de nuages.")]
        [SerializeField, Range(0.05f, 1f)] float hauteurNuages = 0.28f;
        [Tooltip("Epaisseur de la couche de nuages.")]
        [SerializeField, Range(0f, 0.4f)] float epaisseurNuages = 0.07f;

        [Header("Vent")]
        [Tooltip("Direction vers laquelle souffle le vent, en degres dans le repere de la maquette (0 = axe +Z local). " +
                 "Le scenario ne donne que la force du vent.")]
        [SerializeField, Range(0f, 360f)] float directionVent = 90f;

        [Header("Transitions (s)")]
        [SerializeField, Min(0f)] float dureeNuages = 1.2f;
        [SerializeField, Min(0f)] float dureePluie = 0.6f;
        [SerializeField, Min(0f)] float dureeVent = 0.8f;
        [Tooltip("Progression de chaque transition (0 -> 1). Elle demarre des la reception du changement.")]
        [SerializeField] AnimationCurve courbe = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Etat sans scenario")]
        [Tooltip("Etat affiche tant que le scenario n'a rien envoye (et dans l'editeur hors apercu).")]
        [SerializeField] EtatMeteo etatInitial = new EtatMeteo(0f, 0f, 0.3f);

        [Header("Apercu (editeur, hors Play Mode)")]
        [Tooltip("Affiche « Etat apercu » dans la scene pour regler les effets. Sans effet en Play Mode : le scenario garde la main.")]
        [SerializeField] bool apercu;
        [SerializeField] EtatMeteo etatApercu = new EtatMeteo(1f, 1f, 1f);

        struct Canal
        {
            public float depart, cible, valeur, t;
            public void Viser(float c, bool immediat)
            {
                if (immediat) { depart = cible = valeur = c; t = 1f; return; }
                if (Mathf.Abs(c - cible) < 1e-4f) return;
                depart = valeur;
                cible = c;
                t = 0f;
            }
            public bool Avancer(float duree, float dt, AnimationCurve courbe)
            {
                if (t >= 1f) return false;
                t = duree <= 0f ? 1f : Mathf.Min(1f, t + dt / duree);
                valeur = Mathf.LerpUnclamped(depart, cible, courbe != null && courbe.length > 0 ? courbe.Evaluate(t) : t);
                if (t >= 1f) valeur = cible;
                return true;
            }
        }

        Canal couverture, pluie, vent;
        bool initialise;
        bool pilote;                 // le scenario a envoye au moins un etat
        EtatMeteo cibleScenario;
        readonly List<ModuleMeteo> modules = new List<ModuleMeteo>();
        bool modulesAJour;
        Matrix4x4 poseMaquette;
        double horlogeEdition;

        // ------------------------------------------------------------------ lecture pour les modules

        /// <summary>Etat actuellement affiche (pendant une transition : valeur intermediaire).</summary>
        public EtatMeteo Affiche => new EtatMeteo(couverture.valeur, pluie.valeur, vent.valeur);
        /// <summary>Etat vise (fin des transitions en cours).</summary>
        public EtatMeteo Cible => new EtatMeteo(couverture.cible, pluie.cible, vent.cible);
        /// <summary>Taille de l'emprise utile (x, z), marge retiree, en m dans le repere des effets.</summary>
        public Vector2 Empreinte
        {
            get
            {
                Vector3 s = empriseLocale.size * echelleReference;
                return new Vector2(Mathf.Max(0.01f, Mathf.Abs(s.x) - 2f * marge), Mathf.Max(0.01f, Mathf.Abs(s.z) - 2f * marge));
            }
        }
        /// <summary>Hauteur du relief (du bas au sommet de l'emprise), en m : le sol est a y = -Relief.</summary>
        public float Relief => Mathf.Abs(empriseLocale.size.y * echelleReference);
        public float HauteurNuages => hauteurNuages;
        public float EpaisseurNuages => epaisseurNuages;
        /// <summary>Direction du vent dans le repere des effets (plan horizontal, norme 1).</summary>
        public Vector3 DirectionVent => Quaternion.Euler(0f, directionVent, 0f) * Vector3.forward;
        public bool ApercuActif => apercu && !Application.isPlaying;

        // ------------------------------------------------------------------ entree

        /// <summary>
        /// Etat vise par le scenario. « immediat » (reinitialisation) : pas de transition.
        /// Les transitions demarrent tout de suite, depuis la valeur affichee.
        /// </summary>
        public void Appliquer(EtatMeteo etat, bool immediat)
        {
            pilote = true;
            cibleScenario = etat;
            Initialiser();
            if (ApercuActif) return; // l'apercu garde la main dans l'editeur
            Viser(etat, immediat);
        }

        /// <summary>Revient a l'etat sans scenario (l'etat initial s'affiche jusqu'au prochain envoi).</summary>
        public void Liberer()
        {
            pilote = false;
            Viser(etatInitial, true);
        }

        void Viser(EtatMeteo e, bool immediat)
        {
            couverture.Viser(e.couverture, immediat);
            pluie.Viser(e.pluie, immediat);
            vent.Viser(e.vent, immediat);
        }

        // ------------------------------------------------------------------ cycle de vie

        void Initialiser()
        {
            if (initialise) return;
            initialise = true;
            Viser(pilote ? cibleScenario : etatInitial, true);
        }

        void OnEnable()
        {
            Initialiser();
            Caler(true);
            modulesAJour = false;
            horlogeEdition = Horloge();
        }

        void OnDisable()
        {
            foreach (ModuleMeteo m in Modules()) if (m != null) m.Eteindre();
        }

        void OnTransformChildrenChanged() => modulesAJour = false;

#if UNITY_EDITOR
        void OnValidate()
        {
            modulesAJour = false;
            if (!isActiveAndEnabled) return;
            Initialiser();
            if (!Application.isPlaying) Viser(apercu ? etatApercu : (pilote ? cibleScenario : etatInitial), !apercu);
            Caler(true);
        }
#endif

        void Update()
        {
            float dt;
            if (Application.isPlaying) dt = Time.deltaTime;
            else
            {
                double h = Horloge();
                dt = Mathf.Clamp((float)(h - horlogeEdition), 0f, 0.1f);
                horlogeEdition = h;
                if (apercu) Viser(etatApercu, false);
            }
            Avancer(dt);
#if UNITY_EDITOR
            if (!Application.isPlaying && (apercu || EnTransition)) UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif
        }

        /// <summary>Avance les transitions et les modules (appele chaque image ; public pour les verifications hors Play Mode).</summary>
        public void Avancer(float dt)
        {
            Initialiser();
            Caler(false);
            couverture.Avancer(dureeNuages, dt, courbe);
            pluie.Avancer(dureePluie, dt, courbe);
            vent.Avancer(dureeVent, dt, courbe);
            foreach (ModuleMeteo m in Modules())
                if (m != null && m.isActiveAndEnabled) m.Rafraichir(this, dt);
        }

        public bool EnTransition => couverture.t < 1f || pluie.t < 1f || vent.t < 1f;

        List<ModuleMeteo> Modules()
        {
            if (!modulesAJour)
            {
                modules.Clear();
                GetComponentsInChildren(true, modules);
                modulesAJour = true;
            }
            return modules;
        }

        static double Horloge()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorApplication.timeSinceStartup;
#else
            return Time.realtimeSinceStartupAsDouble;
#endif
        }

        // ------------------------------------------------------------------ calage sur la maquette

        /// <summary>Place le repere des effets sur la maquette (seulement si elle a bouge, sauf « force »).</summary>
        void Caler(bool force)
        {
            if (maquette == null) return;
            Matrix4x4 pose = maquette.localToWorldMatrix;
            if (!force && pose == poseMaquette) return;
            poseMaquette = pose;
            Vector3 c = empriseLocale.center;
            transform.SetPositionAndRotation(maquette.TransformPoint(new Vector3(c.x, empriseLocale.max.y, c.z)),
                                             Quaternion.Euler(0f, maquette.eulerAngles.y, 0f));
            float facteur = echelleReference > 0f ? Mathf.Abs(maquette.lossyScale.x) / echelleReference : 1f;
            float parent = transform.parent != null ? Mathf.Abs(transform.parent.lossyScale.x) : 1f;
            transform.localScale = Vector3.one * (facteur / Mathf.Max(1e-6f, parent));
        }

        /// <summary>Recalcule l'emprise a partir de « Surface reference » (limites du renderer, dans le repere de la maquette).</summary>
        [ContextMenu("Calibrer sur la maquette")]
        public void Calibrer()
        {
            if (maquette == null || surfaceReference == null) { Debug.LogWarning("[Meteo] Renseigner « Maquette » et « Surface reference »."); return; }
            Bounds b = surfaceReference.bounds;
            var local = new Bounds(maquette.InverseTransformPoint(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 coin = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                local.Encapsulate(maquette.InverseTransformPoint(coin));
            }
            empriseLocale = local;
            echelleReference = Mathf.Abs(maquette.lossyScale.x);
            Caler(true);
        }

        /// <summary>Reference de la maquette (pour l'outil de construction).</summary>
        public void DefinirMaquette(Transform racine, Renderer surface)
        {
            maquette = racine;
            surfaceReference = surface;
        }

        // ------------------------------------------------------------------ gizmo

        void OnDrawGizmos()
        {
            if (maquette == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Vector2 e = Empreinte;
            float bas = -Relief, haut = hauteurNuages + epaisseurNuages;
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireCube(new Vector3(0f, (bas + haut) / 2f, 0f), new Vector3(e.x, haut - bas, e.y));
            Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
            Gizmos.DrawWireCube(new Vector3(0f, hauteurNuages + epaisseurNuages / 2f, 0f), new Vector3(e.x, epaisseurNuages, e.y));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Vector3 d = DirectionVent;
            Vector3 o = new Vector3(0f, hauteurNuages * 0.5f, 0f);
            float l = Mathf.Min(Empreinte.x, Empreinte.y) * 0.4f;
            Gizmos.color = new Color(1f, 0.9f, 0.3f);
            Vector3 bout = o + d * l;
            Gizmos.DrawLine(o - d * l, bout);
            Vector3 cote = Vector3.Cross(Vector3.up, d) * l * 0.15f;
            Gizmos.DrawLine(bout, bout - d * l * 0.2f + cote);
            Gizmos.DrawLine(bout, bout - d * l * 0.2f - cote);
        }

        // ------------------------------------------------------------------ apercu

        /// <summary>Apercu dans l'editeur (boutons de l'Inspector). En Play Mode, sans effet.</summary>
        public void DefinirApercu(bool actif, EtatMeteo etat)
        {
            apercu = actif;
            etatApercu = etat;
            if (!Application.isPlaying) Viser(actif ? etat : (pilote ? cibleScenario : etatInitial), false);
        }
    }

    /// <summary>Module d'effet meteo (nuages, pluie, vent), anime par MeteoMaquette ; desactivable seul.</summary>
    public abstract class ModuleMeteo : MonoBehaviour
    {
        /// <summary>Appele chaque image par la racine quand le module est actif.</summary>
        public abstract void Rafraichir(MeteoMaquette meteo, float dt);
        /// <summary>Coupe l'effet et tout travail recurrent (module ou racine desactive).</summary>
        public abstract void Eteindre();
        protected virtual void OnDisable() => Eteindre();
    }
}
