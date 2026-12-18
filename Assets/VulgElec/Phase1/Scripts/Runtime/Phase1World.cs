using System.Collections.Generic;
using UnityEngine;
using VulgElec.Commun;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Synchronise le decor avec la simulation : ciel et lumiere (jour / nuit / nuages / pluie),
    /// niveau du lac, panneaux solaires, pales des eoliennes et cable d'interconnexion.
    /// N'affiche que ce que les donnees calculees justifient.
    /// </summary>
    public class Phase1World : MonoBehaviour
    {
        [Header("Ciel")]
        [SerializeField] Renderer fondCiel;
        [SerializeField] Color cielJour = new Color(0.45f, 0.7f, 1f);
        [SerializeField] Color cielNuageux = new Color(0.55f, 0.6f, 0.66f);
        [SerializeField] Color cielNuit = new Color(0.04f, 0.05f, 0.15f);
        [Tooltip("Pivot qui tourne avec l'heure ; le soleil est un enfant place au-dessus de l'horizon a midi.")]
        [SerializeField] Transform pivotSoleil;
        [SerializeField] Renderer soleil;
        [SerializeField] GameObject lune;
        [SerializeField] GameObject nuages;
        [SerializeField] ParticleSystem pluie;
        [Tooltip("Lumiere du soleil de la scene (optionnel). Son intensite suit le jour et la nuit.")]
        [SerializeField] Light lumiereSoleil;
        [SerializeField, Range(0f, 1f)] float intensiteNuitRelative = 0.15f;
        [Tooltip("Couleur de la lumiere la nuit (clair de lune).")]
        [SerializeField] Color couleurLune = new Color(0.55f, 0.65f, 1f);
        [Tooltip("Couleur au lever et au coucher du soleil.")]
        [SerializeField] Color couleurAube = new Color(1f, 0.62f, 0.35f);
        [Tooltip("Hauteur maximale du soleil dans le ciel (degres) ; il se leve a l'est et se couche a l'ouest.")]
        [SerializeField, Range(10f, 85f)] float hauteurSoleilMax = 60f;
        [Tooltip("Nuit et coupure sur toute la scene (voile autour de la camera).")]
        [SerializeField] Phase1Ambiance ambiance;
        [Tooltip("Materiau de ciel (shader VulgElec/Ciel Phase 1). Remplace la skybox pendant la phase : il reprend le ciel " +
                 "de jour de la scene et passe au crepuscule, aux nuages et a la nuit selon l'heure. Vide = skybox inchangee.")]
        [SerializeField] Material cielSkybox;
        [Tooltip("Largeur du crepuscule, en fraction de l'ensoleillement (0 = nuit, 1 = midi).")]
        [SerializeField, Range(0.05f, 1f)] float dureeCrepuscule = 0.45f;

        [Header("Lac du barrage")]
        [Tooltip("Surface de l'eau : descend entre la position pleine et la position vide selon la reserve.")]
        [SerializeField] Transform surfaceLac;
        [Tooltip("Baisse de la surface (en metres, espace monde) quand le lac est vide.")]
        [SerializeField] float baisseLacVide = 0.01f;
        [Tooltip("Jauge du lac (pivot en bas) : son echelle Y suit la reserve.")]
        [SerializeField] Transform remplissageLac;
        [SerializeField] TMPro.TMP_Text texteLac;

        [Header("Production visible")]
        [SerializeField] List<Renderer> panneauxSolaires = new List<Renderer>();
        [SerializeField] Color panneauEteint = new Color(0.1f, 0.12f, 0.2f);
        [SerializeField] Color panneauProduit = new Color(0.3f, 0.6f, 1f);
        [Tooltip("Pivots des rotors d'eoliennes (rotation autour de leur axe local Z).")]
        [SerializeField] List<Transform> rotors = new List<Transform>();
        [SerializeField] Vector3 axeRotor = Vector3.forward;
        [SerializeField] float vitesseRotorMax = 360f;

        [Header("Interconnexion")]
        [SerializeField] List<Renderer> cableInterconnexion = new List<Renderer>();
        [SerializeField] Transform flecheExport;
        [SerializeField] Color cableEteint = new Color(0.15f, 0.15f, 0.15f);
        [SerializeField] Color cableAllume = new Color(0.2f, 0.6f, 1f);

        Phase1BalanceSettings reglages;
        bool pret;
        float intensiteJour = 1f;
        Color couleurJour = Color.white;
        Quaternion rotationJour = Quaternion.identity;
        Vector3 positionLacPlein;
        float hauteurJaugeLac = 1f;
        [Header("Inertie et lumière")]
        [SerializeField, Min(.05f)] float acceleration = 1.3f;
        [SerializeField, Min(.05f)] float freinage = .85f;
        [SerializeField, Min(.05f)] float transitionCiel = .65f;
        [SerializeField, Range(0,3)] float emissionSolaire = 1.35f;
        float vitesseRotor, vitesseVisee, ventMax, couverture, jourAffiche, jourVise, heureVisee;
        bool couvert, cielInitialise, cielSale;
        public float DebitNormalise { get; private set; }
        public float VitesseRotor => vitesseRotor;
        bool export;
        Vector3 departFleche;
        bool barragePose;
        bool solairePose;
        Material ciel;              // copie de « cielSkybox » modifiee pendant la phase (l'asset n'est pas touche)
        Material skyboxOrigine;

        static readonly int IdNuit = Shader.PropertyToID("_Nuit");
        static readonly int IdCrepuscule = Shader.PropertyToID("_Crepuscule");
        static readonly int IdNuageux = Shader.PropertyToID("_Nuageux");
        static readonly int IdDirectionSoleil = Shader.PropertyToID("_DirectionSoleil");
        static readonly int IdCouleurCrepuscule = Shader.PropertyToID("_CouleurCrepuscule");
        static readonly int IdCouleurHorizonNuit = Shader.PropertyToID("_CouleurHorizonNuit");
        Color brouillardOrigine;

        public bool ExportAffiche => export;
        public float NiveauLac { get; private set; } = 1f;
        /// <summary>
        /// Reserve du lac du barrage (0 vide, 1 plein) a chaque changement ; immediat = remise a zero (pas de transition).
        /// Les visuels (ex. NiveauRiviere) s'y abonnent : la simulation reste la seule source de verite.
        /// </summary>
        public event System.Action<float, bool> NiveauLacChange;

        /// <summary>
        /// Meteo du scenario a l'heure affichee (lue dans les reglages, jamais recalculee ailleurs).
        /// Le booleen vaut true a la reinitialisation : l'affichage doit alors passer a l'etat sans transition.
        /// </summary>
        public event System.Action<EtatMeteo, bool> MeteoChangee;
        public EtatMeteo MeteoCourante { get; private set; }
        public bool MeteoConnue { get; private set; }

        void Awake() => Preparer();

        /// <summary>
        /// Memorise l'etat d'origine une seule fois, avant toute modification. Appele aussi par Initialiser :
        /// le directeur peut s'initialiser avant ce composant (sinon la jauge du lac prenait l'echelle 1 et sortait du cadre).
        /// </summary>
        void Preparer()
        {
            if (pret) return;
            pret = true;
            if (!ambiance) ambiance = null;
            if (lumiereSoleil != null)
            {
                intensiteJour = lumiereSoleil.intensity;
                couleurJour = lumiereSoleil.color;
                rotationJour = lumiereSoleil.transform.rotation;
            }
            if (surfaceLac != null) positionLacPlein = surfaceLac.position;
            if (remplissageLac != null) hauteurJaugeLac = remplissageLac.localScale.y;
            if (flecheExport != null) departFleche = flecheExport.localPosition;
            PreparerCiel();
        }

        /// <summary>Copie du materiau de ciel, avec le ciel de jour de la scene (cubemap, teinte, rotation) s'il est compatible.</summary>
        void PreparerCiel()
        {
            if (cielSkybox == null) return;
            skyboxOrigine = RenderSettings.skybox;
            brouillardOrigine = RenderSettings.fogColor;
            ciel = new Material(cielSkybox) { name = cielSkybox.name + " (phase 1)" };
            if (skyboxOrigine != null && skyboxOrigine.HasProperty("_Tex") && skyboxOrigine.GetTexture("_Tex") is Cubemap)
            {
                ciel.SetTexture("_Tex", skyboxOrigine.GetTexture("_Tex"));
                foreach (string p in new[] { "_Exposure", "_Rotation" })
                    if (skyboxOrigine.HasProperty(p)) ciel.SetFloat(p, skyboxOrigine.GetFloat(p));
                if (skyboxOrigine.HasProperty("_Tint")) ciel.SetColor("_Tint", skyboxOrigine.GetColor("_Tint"));
            }
            RenderSettings.skybox = ciel;
        }

        void OnEnable()
        {
            if (ciel != null) RenderSettings.skybox = ciel;
        }

        void OnDestroy()
        {
            if (ciel != null) Destroy(ciel);
        }

        void OnDisable()
        {
            if (ciel != null && RenderSettings.skybox == ciel)
            {
                RenderSettings.skybox = skyboxOrigine;
                RenderSettings.fogColor = brouillardOrigine;
            }
            if (lumiereSoleil != null)
            {
                lumiereSoleil.intensity = intensiteJour;
                lumiereSoleil.color = couleurJour;
                lumiereSoleil.transform.rotation = rotationJour;
            }
        }

        public void Initialiser(Phase1BalanceSettings r)
        {
            Preparer();
            reglages = r;
            ventMax = r ? Mathf.Max(.01f, r.EolienMaxSurEssai()) : 1;
            Reinitialiser();
        }

        /// <summary>
        /// Affiche une heure et un niveau de lac sans simulation (retour dans le temps a la relance).
        /// </summary>
        public void Previsualiser(float heure, float niveauLac)
        {
            if (reglages == null) return;
            AppliquerHeure(heure);
            AppliquerLac(niveauLac);
        }

        /// <summary>Relance : J1 midi, meteo du J1, lac plein, export eteint.</summary>
        public void Reinitialiser()
        {
            if (reglages == null) return;
            DebitNormalise = vitesseVisee = 0;
            AppliquerHeure(reglages.heureDebut, true);
            AppliquerLac(1f, true);
            AfficherExport(false);
        }

        /// <summary>Etat meteo du scenario a une heure donnee : ciel du jour, pluie aux heures prevues, vent relatif au maximum de l'essai.</summary>
        public EtatMeteo EtatMeteoA(float heure)
        {
            if (reglages == null) return default;
            DayWeather m = reglages.Meteo(heure);
            return new EtatMeteo(m.ciel == Ciel.Nuageux ? 1f : 0f,
                                 m.Pleut(Phase1BalanceSettings.HeureDuJour(heure)) ? 1f : 0f,
                                 reglages.Eolien(heure) / ventMax);
        }

        void SignalerMeteo(float heure, bool reinitialisation)
        {
            EtatMeteo e = EtatMeteoA(heure);
            if (!reinitialisation && MeteoConnue && e.Proche(MeteoCourante)) return;
            MeteoCourante = e;
            MeteoConnue = true;
            MeteoChangee?.Invoke(e, reinitialisation);
        }

        /// <summary>Sources posees : les panneaux ne suivent le soleil que si le solaire est pose (sinon la source reste assombrie).</summary>
        public void DefinirSourcesPosees(bool barrage, bool solaire)
        {
            barragePose = barrage;
            solairePose = solaire;
        }

        public void Appliquer(SimulationSample s)
        {
            DebitNormalise = Mathf.Clamp01(s.hydraulique / Mathf.Max(.001f, reglages.hydroDebitMax));
            vitesseVisee = vitesseRotorMax * Mathf.Clamp01(s.eolien / ventMax);
            AppliquerHeure(s.heure, false, s.solaire);
            if (barragePose && reglages.hydroReserveInitiale > 0f) AppliquerLac(s.reserveLac / reglages.hydroReserveInitiale);
        }

        void AppliquerHeure(float heure, bool reinitialisation = false, float production = -1)
        {
            SignalerMeteo(heure, reinitialisation);
            float h = Phase1BalanceSettings.HeureDuJour(heure);
            float jour = reglages.SolaireNormalise(h);                 // 0 la nuit, 1 au pic
            bool nuit = reglages.EstNuit(heure);
            DayWeather m = reglages.Meteo(heure);
            bool nuageux = m.ciel == Ciel.Nuageux;

            Color ciel = Color.Lerp(cielNuit, nuageux ? cielNuageux : cielJour, Mathf.Clamp01(jour * 2f));
            TeinteRendu.Teinter(fondCiel, ciel, 0.6f);
            if (pivotSoleil != null) pivotSoleil.localRotation = Quaternion.Euler(0f, 0f, (h - 12f) * -15f);
            if (soleil != null) soleil.enabled = !nuit;
            if (lune != null) lune.SetActive(nuit);
            if (nuages != null) nuages.SetActive(nuageux);
            if (pluie != null)
            {
                bool pleut = m.Pleut(h);
                if (pleut && !pluie.isPlaying) pluie.Play();
                if (!pleut && pluie.isPlaying) pluie.Stop();
            }
            cielSale = true;
            heureVisee = h;
            couvert = nuageux;
            jourVise = jour;
            if (!cielInitialise)
            {
                cielInitialise = true;
                jourAffiche = jour;
                couverture = couvert ? 1 : 0;
            }
            // Toute la scene suit l'heure : 0 en plein jour, 1 en pleine nuit (crepuscule progressif).
            ambiance?.DefinirNuit(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(jour / 0.3f)), nuageux);

            // Panneaux : eclat proportionnel au soleil disponible (donnees de la journee).
            float disponible = production < 0 ? reglages.Solaire(heure) : production;
            float soleilRelatif = nuit ? 0 : Mathf.Clamp01(disponible / Mathf.Max(.001f, reglages.SolaireMax()));
            if (solairePose)
                foreach (Renderer p in panneauxSolaires)
                    TeinteRendu.Teinter(p, Color.Lerp(panneauEteint, panneauProduit, soleilRelatif), soleilRelatif * emissionSolaire);


        }

        void AppliquerLumiere(float h, float jour, float nuageux)
        {
            if (lumiereSoleil == null) return;
            float k = Mathf.Clamp01(jour * 1.5f);
            lumiereSoleil.intensity = intensiteJour * Mathf.Lerp(intensiteNuitRelative, 1f, k) * (1f - .2f * nuageux);
            // Couleur : lune la nuit, orange a l'aube et au crepuscule, couleur d'origine en journee.
            Color c = Color.Lerp(couleurLune, Color.Lerp(couleurAube, couleurJour, Mathf.Clamp01(jour * 2.5f)), Mathf.SmoothStep(0,1,jour / .12f));
            lumiereSoleil.color = c;
            // Direction : le soleil traverse le ciel d'est en ouest ; la nuit, la lune reste haute.
            Vector3 e = rotationJour.eulerAngles;
            float hauteur;
            float azimut;
            if (jour > 0f)
            {
                float x = Mathf.InverseLerp(reglages.solaireLever, reglages.solaireCoucher, h);
                hauteur = Mathf.Lerp(4f, hauteurSoleilMax, Mathf.Sin(Mathf.PI * x));
                azimut = e.y + Mathf.Lerp(-80f, 80f, x);
            }
            else
            {
                hauteur = 40f;
                azimut = e.y + 150f;
            }
            lumiereSoleil.transform.rotation = Quaternion.Euler(hauteur, azimut, 0f);
        }

        /// <summary>
        /// Skybox : nuit des que le soleil est tres bas, crepuscule orange au lever et au coucher, gris par temps nuageux.
        /// La lueur du crepuscule se place du cote de la lumiere du soleil de la scene.
        /// </summary>
        void AppliquerCiel(float jour, float nuageux)
        {
            if (ciel == null) return;
            float nuit = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(jour / 0.15f));
            float crepuscule = (1f - nuit) * (1f - Mathf.SmoothStep(0,1,jour / dureeCrepuscule));
            ciel.SetFloat(IdNuit, nuit);
            ciel.SetFloat(IdCrepuscule, crepuscule);
            ciel.SetFloat(IdNuageux, nuageux);
            if (lumiereSoleil != null) ciel.SetVector(IdDirectionSoleil, -lumiereSoleil.transform.forward);

            // Le brouillard de la scene prend la couleur du ciel (sinon il reste clair la nuit et blanchit l'horizon).
            Color brouillard = Color.Lerp(brouillardOrigine, brouillardOrigine * ciel.GetColor(IdCouleurCrepuscule), crepuscule);
            RenderSettings.fogColor = Color.Lerp(brouillard, ciel.GetColor(IdCouleurHorizonNuit), nuit);
        }

        void AppliquerLac(float fraction, bool immediat = false)
        {
            float avant = NiveauLac;
            NiveauLac = Mathf.Clamp01(fraction);
            if (immediat || !Mathf.Approximately(avant, NiveauLac)) NiveauLacChange?.Invoke(NiveauLac, immediat);
            if (surfaceLac != null) surfaceLac.position = positionLacPlein + Vector3.down * (baisseLacVide * (1f - NiveauLac));
            if (remplissageLac != null)
            {
                Vector3 e = remplissageLac.localScale;
                e.y = Mathf.Max(0.001f, hauteurJaugeLac * NiveauLac);
                remplissageLac.localScale = e;
            }
            if (texteLac != null && reglages != null)
                texteLac.text = $"Lac du barrage\n{NiveauLac * reglages.hydroReserveInitiale:0} / {reglages.hydroReserveInitiale:0}";
        }

        public void AfficherExport(bool actif)
        {
            export = actif;
            foreach (Renderer r in cableInterconnexion) TeinteRendu.Teinter(r, actif ? cableAllume : cableEteint, actif ? 2f : 0f);
            if (flecheExport != null)
            {
                flecheExport.gameObject.SetActive(actif);
                flecheExport.localPosition = departFleche;
            }
        }

        /// <summary>Pales et fleche d'export animees en continu (horloge reelle, sans effet sur le calcul).</summary>
        public void Animer(bool simulationEnCours)
        {
            if (cielInitialise && cielSale)
            {
                float pas = Time.deltaTime / transitionCiel;
                couverture = Mathf.MoveTowards(couverture, couvert ? 1 : 0, pas);
                jourAffiche = Mathf.MoveTowards(jourAffiche, jourVise, pas);
                AppliquerLumiere(heureVisee, jourAffiche, couverture);
                AppliquerCiel(jourAffiche, couverture);
                cielSale = jourAffiche != jourVise || couverture != (couvert ? 1 : 0);
            }
            if (!simulationEnCours) DebitNormalise = 0;
            float cible = simulationEnCours ? vitesseVisee : 0;
            float inertie = cible > vitesseRotor ? acceleration : freinage;
            vitesseRotor = Mathf.MoveTowards(vitesseRotor, cible, vitesseRotorMax * Time.deltaTime / inertie);
            float v = vitesseRotor;
            foreach (Transform r in rotors) if (r != null) r.Rotate(axeRotor, v * Time.deltaTime, Space.Self);
            if (export && flecheExport != null)
                flecheExport.localPosition = departFleche + Vector3.right * Mathf.Repeat(Time.time * 0.15f, 0.3f);
        }
    }
}
