using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Indicateur discret du vent, visible meme sans pluie ni nuage : quelques traits fins qui filent au-dessus de la
    /// maquette, au ras du relief et a hauteur des eoliennes, dans le sens du vent. Leur nombre et leur vitesse suivent la force du vent ; sous le seuil, aucun trait.
    /// Purement visuel : ne touche ni au vent global ni a la physique.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(ParticleSystem))]
    public class VentMaquette : ModuleMeteo
    {
        [Header("Intensite et cout")]
        [Tooltip("Traits par seconde par vent maximal.")]
        [SerializeField, Range(0f, 60f)] float debitMax = 10f;
        [Tooltip("Plafond de traits simultanes.")]
        [SerializeField, Range(5, 120)] int plafondParticules = 30;
        [Tooltip("En dessous de cette force (0-1), aucun trait : un vent faible se lit par l'absence de traits.")]
        [SerializeField, Range(0f, 1f)] float seuil = 0.2f;

        [Header("Mouvement")]
        [Tooltip("Vitesse des traits par vent maximal (m/s).")]
        [SerializeField, Range(0.05f, 2f)] float vitesseMax = 0.6f;
        [Tooltip("Duree de vie d'un trait (s).")]
        [SerializeField, Range(0.2f, 3f)] float dureeVie = 0.9f;
        [Tooltip("Hauteur de la bande des traits au-dessus du sol de la maquette (m, min max) : " +
                 "au ras du relief, a hauteur des eoliennes (environ 9 cm), comme si le vent les frappait.")]
        [SerializeField] Vector2 bandeAuDessusDuSol = new Vector2(0.02f, 0.13f);

        [Header("Aspect")]
        [SerializeField, Range(0.001f, 0.01f)] float epaisseur = 0.0025f;
        [Tooltip("Longueur d'un trait (m).")]
        [SerializeField, Range(0.01f, 0.2f)] float longueur = 0.07f;
        [SerializeField] Material materiau;

        ParticleSystem ps;
        [Header("Ondulation discrète des filets d’air")]
        [SerializeField, Range(0, .1f)] float amplitude = .025f;
        [SerializeField, Min(.1f)] float periode = 3.8f;
        float debitApplique = -1f;
        Vector3 vitesseAppliquee = new Vector3(float.NaN, 0f, 0f);
        Vector3 boiteAppliquee, centreApplique;

        ParticleSystem Systeme => ps != null ? ps : (ps = GetComponent<ParticleSystem>());

        void OnEnable() { Configurer(); debitApplique = -1f; }

#if UNITY_EDITOR
        void OnValidate() { UnityEditor.EditorApplication.delayCall += () => { if (this != null) { Configurer(); debitApplique = -1f; } }; }
#endif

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
            main.startSize = epaisseur;
            main.startLifetime = dureeVie;
            main.maxParticles = plafondParticules;
            var shape = p.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            var vel = p.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            // Apparition et disparition en fondu (pas de trait qui surgit).
            var col = p.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0f;
            r.lengthScale = longueur / Mathf.Max(1e-4f, epaisseur);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (materiau != null) r.sharedMaterial = materiau;
        }

        public override void Rafraichir(MeteoMaquette meteo, float dt)
        {
            ParticleSystem p = Systeme;
            if (p == null) return;
            float force = meteo.Affiche.vent;
            float k = force <= seuil ? 0f : Mathf.InverseLerp(seuil, 1f, force);
            float debit = debitMax * k;
            if (debit <= 0.01f)
            {
                if (p.isEmitting) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (!Application.isPlaying && p.particleCount > 0) p.Simulate(dt, true, false, false);
                return;
            }

            Vector3 v = meteo.DirectionVent * (vitesseMax * force);
            if (k > 0 && amplitude > 0) v.y = amplitude * k * Mathf.Sin(Time.time * 2 * Mathf.PI / periode);
            Vector3 trajet = v * dureeVie;
            Vector2 emp = meteo.Empreinte;
            float bas = -meteo.Relief + bandeAuDessusDuSol.x, haut = -meteo.Relief + bandeAuDessusDuSol.y; // sol a y = -Relief
            var boite = new Vector3(Mathf.Max(0.01f, emp.x - Mathf.Abs(trajet.x)), Mathf.Max(0.01f, haut - bas), Mathf.Max(0.01f, emp.y - Mathf.Abs(trajet.z)));
            var centre = new Vector3(-trajet.x / 2f, (bas + haut) / 2f, -trajet.z / 2f);

            if (v != vitesseAppliquee)
            {
                vitesseAppliquee = v;
                var vel = p.velocityOverLifetime;
                vel.x = new ParticleSystem.MinMaxCurve(v.x);
                vel.y = new ParticleSystem.MinMaxCurve(v.y);
                vel.z = new ParticleSystem.MinMaxCurve(v.z);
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
            if (!Application.isPlaying) p.Simulate(dt, true, false, false);
        }

        public override void Eteindre()
        {
            ParticleSystem p = Systeme;
            if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            debitApplique = -1f;
        }

        public int Traits => Systeme != null ? Systeme.particleCount : 0;
    }
}
