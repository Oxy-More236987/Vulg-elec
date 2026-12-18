using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Pluie bornee a l'emprise de la maquette : particules emises sous les nuages, qui s'arretent au niveau du sol
    /// (duree de vie calculee depuis la hauteur et la vitesse : pas de collision par goutte, et les gouttes ne
    /// traversent pas la table). Le vent incline la pluie ; la zone d'emission est decalee contre le vent pour que les
    /// gouttes restent dans l'emprise. Repere local des effets : la pluie ne suit pas le joueur.
    /// Hors pluie : plus d'emission, puis le systeme s'arrete (aucun cout).
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(ParticleSystem))]
    public class PluieMaquette : ModuleMeteo
    {
        [Header("Intensite et cout")]
        [Tooltip("Gouttes emises par seconde quand il pleut (intensite 1).")]
        [SerializeField, Range(0f, 800f)] float debitMax = 240f;
        [Tooltip("Plafond de gouttes simultanees.")]
        [SerializeField, Range(10, 1000)] int plafondParticules = 400;

        [Header("Chute")]
        [Tooltip("Vitesse de chute (m/s). La duree de vie en decoule : hauteur de chute / vitesse.")]
        [SerializeField, Range(0.3f, 4f)] float vitesseChute = 1.3f;
        [Tooltip("Hauteur d'emission, en part de la hauteur des nuages (1 = base des nuages).")]
        [SerializeField, Range(0.3f, 1.2f)] float hauteurEmission = 0.95f;
        [Tooltip("Niveau ou les gouttes disparaissent, en part du relief sous le sommet de la maquette (0 = sommet, 1 = point le plus bas).")]
        [SerializeField, Range(0f, 1f)] float niveauSol = 0.7f;
        [Tooltip("Inclinaison par vent maximal (vitesse horizontale / vitesse de chute).")]
        [SerializeField, Range(0f, 1.5f)] float inclinaisonMax = 0.6f;

        [Header("Aspect")]
        [SerializeField, Range(0.001f, 0.02f)] float epaisseurGoutte = 0.004f;
        [Tooltip("Longueur d'une goutte par rapport a son epaisseur.")]
        [SerializeField, Range(1f, 20f)] float etirement = 7f;
        [SerializeField] Material materiau;

        ParticleSystem ps;
        float debitApplique = -1f, dureeApplique = -1f;
        Vector3 ventApplique = new Vector3(float.NaN, 0f, 0f);
        Vector3 boiteAppliquee, centreApplique;

        ParticleSystem Systeme => ps != null ? ps : (ps = GetComponent<ParticleSystem>());

        void OnEnable() { Configurer(); debitApplique = -1f; }

#if UNITY_EDITOR
        void OnValidate() { UnityEditor.EditorApplication.delayCall += () => { if (this != null) { Configurer(); debitApplique = -1f; } }; }
#endif

        /// <summary>Reglages fixes du systeme de particules (pas de collision, pas d'ombre, repere local, echelle hierarchique).</summary>
        public void Configurer()
        {
            ParticleSystem p = Systeme;
            if (p == null) return;
            var main = p.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSpeed = 0f;
            main.startSize = epaisseurGoutte;
            main.maxParticles = plafondParticules;
            main.gravityModifier = 0f;
            var shape = p.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = Vector3.zero;
            var vel = p.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            var col = p.collision;
            col.enabled = false;
            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0f;
            r.lengthScale = etirement;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (materiau != null) r.sharedMaterial = materiau;
        }

        public override void Rafraichir(MeteoMaquette meteo, float dt)
        {
            ParticleSystem p = Systeme;
            if (p == null) return;
            float intensite = meteo.Affiche.pluie;
            float debit = debitMax * intensite;

            if (debit <= 0.01f)
            {
                if (p.isEmitting) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (!Application.isPlaying && p.particleCount > 0) p.Simulate(dt, true, false, false);
                return; // les gouttes deja tombees finissent leur chute, puis plus aucun travail
            }

            // Geometrie : emission sous les nuages, disparition au niveau du sol de la maquette.
            float haut = meteo.HauteurNuages * hauteurEmission;
            float bas = -meteo.Relief * niveauSol;
            float chute = Mathf.Max(0.02f, haut - bas);
            float duree = chute / vitesseChute;
            Vector3 dir = meteo.DirectionVent;
            Vector3 vent = dir * (inclinaisonMax * vitesseChute * meteo.Affiche.vent);
            Vector3 derive = vent * duree; // deplacement horizontal pendant la chute
            Vector2 emp = meteo.Empreinte;
            // Emission reduite de la derive et decalee contre le vent : depart et arrivee restent dans l'emprise.
            var boite = new Vector3(Mathf.Max(0.01f, emp.x - Mathf.Abs(derive.x)), 0.01f, Mathf.Max(0.01f, emp.y - Mathf.Abs(derive.z)));
            var centre = new Vector3(-derive.x / 2f, haut, -derive.z / 2f);

            if (!Mathf.Approximately(duree, dureeApplique))
            {
                dureeApplique = duree;
                var main = p.main;
                main.startLifetime = duree;
            }
            if (vent != ventApplique)
            {
                ventApplique = vent;
                var vel = p.velocityOverLifetime;
                vel.x = new ParticleSystem.MinMaxCurve(vent.x);
                vel.y = new ParticleSystem.MinMaxCurve(-vitesseChute);
                vel.z = new ParticleSystem.MinMaxCurve(vent.z);
            }
            if (boite != boiteAppliquee || centre != centreApplique)
            {
                boiteAppliquee = boite;
                centreApplique = centre;
                var shape = p.shape;
                shape.scale = boite;
                shape.position = centre;
            }
            if (!Mathf.Approximately(debit, debitApplique))
            {
                debitApplique = debit;
                var em = p.emission;
                em.rateOverTime = debit;
            }
            if (!p.isEmitting) p.Play(true);
            if (!Application.isPlaying) p.Simulate(dt, true, false, false); // apercu dans l'editeur
        }

        public override void Eteindre()
        {
            ParticleSystem p = Systeme;
            if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            debitApplique = -1f;
        }

        /// <summary>Gouttes actuellement affichees (verifications).</summary>
        public int Gouttes => Systeme != null ? Systeme.particleCount : 0;
    }
}
