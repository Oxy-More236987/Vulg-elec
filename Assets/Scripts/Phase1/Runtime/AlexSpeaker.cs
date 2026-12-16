using System.Collections;
using TMPro;
using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Alex : joue une replique (voix optionnelle, pre-generee : menu Vulg'elec > Phase 1 > Voix d'Alex) et affiche son sous-titre.
    /// Sans voix, le sous-titre reste affiche pendant la duree de la replique (ou une duree calculee).
    /// Une seconde zone affiche les aides courtes sans interrompre la replique en cours.
    /// </summary>
    public class AlexSpeaker : MonoBehaviour
    {
        [SerializeField] TMP_Text sousTitre;
        [SerializeField] GameObject fondSousTitre;
        [SerializeField] AudioSource voix;
        [Tooltip("Zone des aides courtes (gestes refuses, guide).")]
        [SerializeField] TMP_Text texteAide;
        [SerializeField] GameObject fondAide;
        [Tooltip("Visuel d'Alex anime quand il parle (optionnel).")]
        [SerializeField] Transform visuel;

        [Header("Duree de lecture sans voix")]
        [SerializeField, Min(0.5f)] float dureeMinimale = 2.2f;
        [SerializeField, Min(0.05f)] float secondesParMot = 0.38f;
        [SerializeField, Min(0f)] float pauseEntreRepliques = 0.35f;
        [SerializeField, Min(0.5f)] float dureeAide = 4f;

        Coroutine aideEnCours;
        Vector3 echelleVisuel = Vector3.one;

        public bool EnParole { get; private set; }

        bool passer;

        /// <summary>Raccourci de test : termine tout de suite la replique en cours (sans effet si Alex ne parle pas).</summary>
        public void Passer()
        {
            if (EnParole) passer = true;
        }

        void Awake()
        {
            if (visuel != null) echelleVisuel = visuel.localScale;
            Afficher(sousTitre, fondSousTitre, null);
            Afficher(texteAide, fondAide, null);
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
            Afficher(sousTitre, fondSousTitre, r.texte);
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
            Afficher(sousTitre, fondSousTitre, null);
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
            Afficher(texteAide, fondAide, null);
        }

        IEnumerator AfficherAide(Replique r)
        {
            Afficher(texteAide, fondAide, r.texte);
            // Pendant une replique, l'aide reste ecrite : deux voix d'Alex en meme temps seraient incomprehensibles.
            bool parlee = !EnParole && r.voix != null;
            if (parlee) Jouer(r.voix);
            yield return new WaitForSeconds(Mathf.Max(dureeAide, parlee ? r.voix.length : 0f));
            Afficher(texteAide, fondAide, null);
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
            if (texte != null)
            {
                texte.text = contenu ?? string.Empty;
                texte.gameObject.SetActive(visible);
            }
            if (fond != null) fond.SetActive(visible);
        }
    }
}
