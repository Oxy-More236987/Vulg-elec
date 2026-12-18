using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using VulgElec.Commun;

namespace VulgElec.Phase1
{
    /// <summary>Etat affiche par le bouton (couleur + animation).</summary>
    public enum EtatBouton
    {
        /// <summary>Rien a faire avec le bouton : gris neutre, eteint.</summary>
        Indisponible,
        /// <summary>Prochaine action, mais pas encore (Alex parle) : orange, lumiere fixe.</summary>
        Attente,
        /// <summary>On peut appuyer : vert bleute, lumineux et pulsant.</summary>
        Pret,
        /// <summary>Appui accepte, la journee tourne : bleu, bouton maintenu enfonce.</summary>
        EnCours
    }

    /// <summary>
    /// Bouton de lancement de la journee. Trois facons de l'actionner :
    /// le frapper avec la manette (ou la main) en venant du dessus, l'enfoncer du doigt (poke),
    /// ou le viser et appuyer sur la gachette.
    /// Ne declenche qu'une fois par armement. Un appui quand le bouton n'est pas utilisable est signale
    /// (TentativeRefusee) pour qu'Alex explique pourquoi, au lieu de ne rien faire.
    ///
    /// Couleurs (palette Okabe-Ito, lisible par les daltoniens) : le vert « pret » est distingue de l'orange
    /// « attente » aussi par la luminosite et la pulsation, pas seulement par la teinte. Le rouge est evite :
    /// il signifie danger / arret d'urgence (IEC 60204-1) et serait lu comme une erreur.
    /// </summary>
    public class LaunchButton : MonoBehaviour
    {
        [SerializeField] XRSimpleInteractable interactable;
        [Tooltip("Partie mobile du bouton : elle s'enfonce a l'appui.")]
        [SerializeField] Transform capuchon;
        [SerializeField, Min(0f)] float course = 0.008f;
        [Tooltip("Renderers teintes selon l'etat du bouton.")]
        [SerializeField] List<Renderer> surbrillance = new List<Renderer>();

        [Header("Couleurs par etat")]
        [SerializeField] Color couleurIndisponible = new Color(0.36f, 0.36f, 0.38f);
        [SerializeField] Color couleurAttente = new Color(0.90f, 0.62f, 0.0f);  // orange Okabe-Ito #E69F00
        [SerializeField] Color couleurPret = new Color(0.0f, 0.80f, 0.58f);     // vert bleute Okabe-Ito #009E73, eclairci
        [SerializeField] Color couleurEnCours = new Color(0.34f, 0.71f, 0.91f); // bleu ciel Okabe-Ito #56B4E9
        [Tooltip("Emission min / max de la pulsation en etat Pret.")]
        [SerializeField] Vector2 emissionPret = new Vector2(1.2f, 3f);
        [SerializeField, Min(0.1f)] float periodePulsation = 1.1f;

        [Header("Frappe a la manette")]
        [Tooltip("Declenche l'appui quand une manette ou une main traverse le dessus du bouton en venant d'en haut.")]
        [SerializeField] bool frappeActivee = true;
        [Tooltip("Marge ajoutee autour du capuchon pour accepter une frappe un peu decentree (m).")]
        [SerializeField, Min(0f)] float margeFrappe = 0.03f;
        [Tooltip("Delai minimal entre deux appuis physiques (evite qu'une frappe compte deux fois : frappe + poke).")]
        [SerializeField, Min(0f)] float delaiEntreAppuis = 0.4f;
        [SerializeField, Range(0f, 1f)] float vibrationAmplitude = 0.7f;
        [SerializeField, Min(0f)] float vibrationDuree = 0.08f;

        bool arme;
        Vector3 positionHaute;
        Coroutine animationBouton;
        float hauteurSurface = 0.03f; // dessus du capuchon, dans le repere du bouton
        float rayonFrappe = 0.06f;
        float dernierAppuiPhysique = -10f;
        readonly List<IXRInteractor> interacteurs = new List<IXRInteractor>();
        readonly Dictionary<Transform, Vector3> positionsPrecedentes = new Dictionary<Transform, Vector3>();

        public EtatBouton Etat { get; private set; }
        public bool Utilisable { get; private set; }
        public bool Allumee { get; private set; }
        public event Action Appuye;
        public event Action TentativeRefusee;

        void Awake()
        {
            if (interactable == null) interactable = GetComponentInChildren<XRSimpleInteractable>();
            if (capuchon != null) positionHaute = capuchon.localPosition;
            MesurerZoneDeFrappe();
        }

        void OnEnable()
        {
            if (interactable != null) interactable.selectEntered.AddListener(OnSelection);
        }

        void OnDisable()
        {
            if (interactable != null) interactable.selectEntered.RemoveListener(OnSelection);
            if (capuchon != null) capuchon.localPosition = positionHaute;
            animationBouton = null;
            positionsPrecedentes.Clear();
        }

        void Start() => Configurer(false, false);

        void Update()
        {
            if (Etat == EtatBouton.Pret) AppliquerCouleur();
            if (frappeActivee) DetecterFrappes();
        }

        /// <summary>allumee : indique la prochaine action. utilisable : l'appui est accepte.</summary>
        public void Configurer(bool allumee, bool utilisable)
        {
            Allumee = allumee;
            Utilisable = utilisable;
            arme = utilisable;
            Etat = utilisable ? EtatBouton.Pret : allumee ? EtatBouton.Attente : EtatBouton.Indisponible;
            AppliquerCouleur();
        }

        /// <summary>Appui accepte : le bouton reste enfonce et bleu pendant que la journee tourne.</summary>
        public void MarquerEnCours()
        {
            Allumee = false;
            Utilisable = false;
            arme = false;
            Etat = EtatBouton.EnCours;
            AppliquerCouleur();
            if (animationBouton == null) Enfoncer();
        }

        /// <summary>Remet le bouton en position haute (relance).</summary>
        public void Reinitialiser()
        {
            if (animationBouton != null) StopCoroutine(animationBouton);
            animationBouton = null;
            if (capuchon != null) capuchon.localPosition = positionHaute;
        }

        /// <summary>Appui, quelle que soit sa source (frappe, poke, rayon, ou verification automatique).</summary>
        public void Appuyer()
        {
            Enfoncer();
            if (!Utilisable)
            {
                TentativeRefusee?.Invoke();
                return;
            }
            if (!arme) return; // un seul lancement par armement
            arme = false;
            Appuye?.Invoke();
        }

        void OnSelection(SelectEnterEventArgs args) => AppuiPhysique(args.interactorObject);

        /// <summary>Appui venant du joueur : anti-rebond (frappe + poke simultanes) et vibration de la manette.</summary>
        void AppuiPhysique(IXRInteractor source)
        {
            if (Time.unscaledTime - dernierAppuiPhysique < delaiEntreAppuis) return;
            dernierAppuiPhysique = Time.unscaledTime;
            Vibrer(source);
            Appuyer();
        }

        // ------------------------------------------------------------------ frappe

        /// <summary>Zone de frappe deduite du collider du capuchon (dessus + rayon), dans le repere du bouton.</summary>
        void MesurerZoneDeFrappe()
        {
            if (capuchon == null || !capuchon.TryGetComponent(out BoxCollider box)) return;
            Vector3 dessus = transform.InverseTransformPoint(capuchon.TransformPoint(box.center + Vector3.up * box.size.y * 0.5f));
            Vector3 bord = transform.InverseTransformPoint(capuchon.TransformPoint(box.center + Vector3.right * box.size.x * 0.5f));
            hauteurSurface = dessus.y;
            rayonFrappe = new Vector2(bord.x - dessus.x, bord.z - dessus.z).magnitude + margeFrappe;
        }

        /// <summary>
        /// Suit le bout de chaque manette / main (poke) et le corps de la manette (near-far) :
        /// s'il traverse le plan du dessus du bouton de haut en bas a l'interieur de la zone, c'est une frappe.
        /// Le test sur le segment entre deux images rattrape les gestes rapides qui sauteraient le bouton.
        /// </summary>
        void DetecterFrappes()
        {
            XRInteractionManager manager = interactable != null ? interactable.interactionManager : null;
            if (manager == null) return;
            manager.GetRegisteredInteractors(interacteurs);
            foreach (IXRInteractor i in interacteurs)
            {
                Transform point;
                if (i is XRPokeInteractor poke) point = poke.GetAttachTransform(null);
                else if (i is NearFarInteractor nearFar) point = nearFar.transform;
                else continue;
                if (point == null || !((Behaviour)i).isActiveAndEnabled) continue;

                Vector3 courant = transform.InverseTransformPoint(point.position);
                if (positionsPrecedentes.TryGetValue(point, out Vector3 precedent) && Traverse(precedent, courant))
                    AppuiPhysique(i);
                positionsPrecedentes[point] = courant;
            }
        }

        bool Traverse(Vector3 a, Vector3 b)
        {
            if (a.y <= hauteurSurface || b.y > hauteurSurface) return false; // doit venir du dessus
            if ((b - a).sqrMagnitude > 0.25f) return false;                  // saut (teleportation), pas un geste
            float t = (a.y - hauteurSurface) / (a.y - b.y);
            Vector3 p = Vector3.Lerp(a, b, t);
            return new Vector2(p.x, p.z).sqrMagnitude <= rayonFrappe * rayonFrappe;
        }

        void Vibrer(IXRInteractor source)
        {
            if (source == null || vibrationAmplitude <= 0f) return;
            // Le poke n'a pas de retour haptique : on passe par l'interacteur manette voisin (meme parent).
            var entree = source as XRBaseInputInteractor;
            if (entree == null && source.transform.parent != null)
                entree = source.transform.parent.GetComponentInChildren<XRBaseInputInteractor>();
            if (entree != null) entree.SendHapticImpulse(vibrationAmplitude, vibrationDuree);
        }

        // ------------------------------------------------------------------ affichage

        void AppliquerCouleur()
        {
            Color c;
            float emission;
            switch (Etat)
            {
                case EtatBouton.Pret:
                    c = couleurPret;
                    float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / periodePulsation);
                    emission = Mathf.Lerp(emissionPret.x, emissionPret.y, k);
                    break;
                case EtatBouton.Attente: c = couleurAttente; emission = 0.6f; break;
                case EtatBouton.EnCours: c = couleurEnCours; emission = 1f; break;
                default: c = couleurIndisponible; emission = 0f; break;
            }
            foreach (Renderer r in surbrillance) TeinteRendu.Teinter(r, c, emission);
        }

        void Enfoncer()
        {
            if (capuchon == null || !isActiveAndEnabled) return;
            if (animationBouton != null) StopCoroutine(animationBouton);
            animationBouton = StartCoroutine(Animer());
        }

        IEnumerator Animer()
        {
            Vector3 bas = positionHaute + Vector3.down * course;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.06f)
            {
                capuchon.localPosition = Vector3.Lerp(positionHaute, bas, t);
                yield return null;
            }
            capuchon.localPosition = bas;
            // Reste enfonce tant qu'on appuie dessus ou que la journee tourne, puis remonte.
            while (Etat == EtatBouton.EnCours || (interactable != null && interactable.isSelected)) yield return null;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.12f)
            {
                capuchon.localPosition = Vector3.Lerp(bas, positionHaute, t);
                yield return null;
            }
            capuchon.localPosition = positionHaute;
            animationBouton = null;
        }
    }
}
