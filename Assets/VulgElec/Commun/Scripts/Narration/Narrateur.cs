using System.Collections;
using UnityEngine.Scripting.APIUpdating;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VulgElec.Commun
{
    /// <summary>
    /// Joue une réplique et affiche son sous-titre. Chaque scène fournit ses répliques et ses références d’interface.
    /// Sans voix, le sous-titre reste affiche pendant la duree de la replique (ou une duree calculee).
    /// Une seconde zone affiche les aides courtes sans interrompre la replique en cours.
    /// Sous-titres masques par defaut (outil de debug) : cocher « Afficher Sous Titres » dans l'Inspector, y compris en Play Mode.
    /// </summary>
    [MovedFrom(true, sourceNamespace: "VulgElec.Phase1", sourceAssembly: "Assembly-CSharp", sourceClassName: "AlexSpeaker")]
    public class Narrateur : MonoBehaviour
    {
        [SerializeField] TMP_Text sousTitre;
        [SerializeField] GameObject fondSousTitre;
        [SerializeField] AudioSource voix;
        [Tooltip("Zone des aides courtes (gestes refuses, guide).")]
        [SerializeField] TMP_Text texteAide;
        [SerializeField] GameObject fondAide;
        [Tooltip("Visuel d'Alex anime quand il parle (optionnel).")]
        [SerializeField] Transform visuel;

        [Header("Sous-titres (debug)")]
        [Tooltip("Affiche en texte les repliques d'Alex et les aides courtes. Decoche = aucun texte a l'ecran (la voix seule guide le joueur). Modifiable en Play Mode.")]
        [SerializeField] bool afficherSousTitres;
        [Tooltip("Fond des sous-titres : noir peu opaque, en fondu sur les cotes.")]
        [SerializeField] Color couleurFond = new Color(0f, 0f, 0f, 0.35f);

        [Header("Duree de lecture sans voix")]
        [SerializeField, Min(0.5f)] float dureeMinimale = 2.2f;
        [SerializeField, Min(0.05f)] float secondesParMot = 0.38f;
        [SerializeField, Min(0f)] float pauseEntreRepliques = 0.35f;
        [SerializeField, Min(0.5f)] float dureeAide = 4f;

        Coroutine aideEnCours;
        Vector3 echelleVisuel = Vector3.one;

        public bool EnParole { get; private set; }

        bool passer;
        string contenuSousTitre, contenuAide; // gardes pour reafficher si on coche la case en cours de partie

        /// <summary>Affiche ou masque les sous-titres (debug).</summary>
        public bool AfficherSousTitres
        {
            get => afficherSousTitres;
            set { afficherSousTitres = value; Rafraichir(); }
        }

        /// <summary>Raccourci de test : termine tout de suite la replique en cours (sans effet si Alex ne parle pas).</summary>
        public void Passer()
        {
            if (EnParole) passer = true;
        }

        void Awake()
        {
            if (visuel != null) echelleVisuel = visuel.localScale;
            AppliquerCouleurFond();
            MontrerSousTitre(null);
            MontrerAide(null);
        }

        void OnValidate()
        {
            AppliquerCouleurFond();
            if (Application.isPlaying) Rafraichir();
        }

        void Rafraichir()
        {
            MontrerSousTitre(contenuSousTitre);
            MontrerAide(contenuAide);
        }

        void AppliquerCouleurFond()
        {
            foreach (GameObject f in new[] { fondSousTitre, fondAide })
                if (f != null && f.TryGetComponent(out Graphic g)) g.color = couleurFond;
        }

        void MontrerSousTitre(string contenu)
        {
            contenuSousTitre = contenu;
            Afficher(sousTitre, fondSousTitre, afficherSousTitres ? contenu : null);
        }

        void MontrerAide(string contenu)
        {
            contenuAide = contenu;
            Afficher(texteAide, fondAide, afficherSousTitres ? contenu : null);
        }

        public float Duree(Replique r)
        {
            if (r == null) return 0f;
            if (r.voix != null) return r.voix.length;
            if (r.duree > 0f) return r.duree;
            int mots = string.IsNullOrEmpty(r.texte) ? 0 : r.texte.Split(' ').Length;
            return Mathf.Max(dureeMinimale, 0.8f + mots * secondesParMot);
        }

        public IEnumerator Dire(Replique r)
        {
            if (r == null || r.EstVide) yield break;
            EnParole = true;
            MontrerSousTitre(r.texte);
            Jouer(r.voix); // coupe une aide vocale en cours : la replique principale est prioritaire
            float fin = Time.time + Duree(r);
            passer = false;
            while (Time.time < fin && !passer)
            {
                if (visuel != null) visuel.localScale = echelleVisuel * (1f + 0.03f * Mathf.Sin(Time.time * 18f));
                yield return null;
            }
            if (visuel != null) visuel.localScale = echelleVisuel;
            if (passer && voix != null) voix.Stop();
            passer = false;
            MontrerSousTitre(null);
            EnParole = false;
            if (pauseEntreRepliques > 0f) yield return new WaitForSeconds(pauseEntreRepliques);
        }

        /// <summary>Aide courte affichee a part, sans couper Alex.</summary>
        public void Aider(Replique r)
        {
            if (r == null || r.EstVide) return;
            if (aideEnCours != null) StopCoroutine(aideEnCours);
            aideEnCours = StartCoroutine(AfficherAide(r));
        }

        public void EffacerAide()
        {
            if (aideEnCours != null) StopCoroutine(aideEnCours);
            aideEnCours = null;
            MontrerAide(null);
        }

        IEnumerator AfficherAide(Replique r)
        {
            MontrerAide(r.texte);
            // Pendant une replique, l'aide reste ecrite : deux voix d'Alex en meme temps seraient incomprehensibles.
            bool parlee = !EnParole && r.voix != null;
            if (parlee) Jouer(r.voix);
            yield return new WaitForSeconds(Mathf.Max(dureeAide, parlee ? r.voix.length : 0f));
            MontrerAide(null);
            aideEnCours = null;
        }

        /// <summary>Une seule voix a la fois sur la source d'Alex (pas de PlayOneShot, qui empilerait les voix).</summary>
        void Jouer(AudioClip clip)
        {
            if (voix == null) return;
            voix.Stop();
            if (clip == null) return;
            voix.clip = clip;
            voix.Play();
        }

        static void Afficher(TMP_Text texte, GameObject fond, string contenu)
        {
            bool visible = !string.IsNullOrEmpty(contenu);
            // Animation des cartes de source (ApparitionUI sur le fond) : le texte reste ecrit pendant la disparition.
            if (fond != null && fond.TryGetComponent(out ApparitionUI apparition))
            {
                if (!visible) { apparition.Cacher(); return; }
                if (texte != null) { texte.text = contenu; texte.gameObject.SetActive(true); }
                apparition.Montrer(true);
                return;
            }
            if (texte != null)
            {
                texte.text = contenu ?? string.Empty;
                texte.gameObject.SetActive(visible);
            }
            if (fond != null) fond.SetActive(visible);
        }
    }
}
