using UnityEngine;

namespace VulgElec.Tutoriel
{
    /// <summary>
    /// Fleche qui flotte au-dessus de la cible de l'etape en cours (signalement) : elle monte et descend et se tourne vers le joueur.
    /// Le tutoriel choisit la cible ; sans cible, la fleche est cachee.
    /// </summary>
    public class RepereCible : MonoBehaviour
    {
        [Tooltip("Partie visible de la fleche (cachee sans cible).")]
        [SerializeField] GameObject visuel;
        [SerializeField] Transform tete;
        [SerializeField, Min(0f)] float amplitude = 0.03f;
        [SerializeField, Min(0f)] float frequence = 1.2f;

        Transform cible;
        float hauteur;

        void Awake() => Montrer(null, 0f);

        /// <summary>Place la fleche a <paramref name="hauteurAuDessus"/> m au-dessus de la cible (null = cachee).</summary>
        public void Montrer(Transform nouvelleCible, float hauteurAuDessus)
        {
            cible = nouvelleCible;
            hauteur = hauteurAuDessus;
            if (visuel != null) visuel.SetActive(cible != null);
            if (cible != null) LateUpdate();
        }

        void LateUpdate()
        {
            if (cible == null) return;
            float oscillation = amplitude * (0.5f + 0.5f * Mathf.Sin(Time.time * frequence * Mathf.PI * 2f));
            transform.position = cible.position + Vector3.up * (hauteur + oscillation);
            if (tete != null)
            {
                Vector3 regard = transform.position - tete.position;
                regard.y = 0f;
                if (regard.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(regard, Vector3.up);
            }
        }
    }
}
