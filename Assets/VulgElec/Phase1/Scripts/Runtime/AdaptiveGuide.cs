using System.Collections.Generic;
using UnityEngine;
using VulgElec.Commun;

namespace VulgElec.Phase1
{
    public enum ActionAttendue
    {
        Aucune,
        Prendre,
        Poser,
        Appuyer,
    }

    /// <summary>
    /// Guide adaptatif sur l'action attendue (prendre, poser, appuyer), par paliers 0 / 15 / 30 / 45 s :
    /// 0 s : la cible est mise en valeur ; 15, 30 et 45 s : une aide de plus en plus explicite.
    /// Suspendu pendant les simulations et les explications.
    /// </summary>
    public class AdaptiveGuide : MonoBehaviour
    {
        [SerializeField] Narrateur alex;
        [Tooltip("Paliers en secondes apres le debut de l'attente (le premier, 0 s, met seulement la cible en valeur).")]
        [SerializeField] float[] paliers = { 0f, 15f, 30f, 45f };
        [Tooltip("Pulsation des cibles mises en valeur.")]
        [SerializeField] float frequencePulsation = 1.2f;

        Phase1Dialogue dialogue;
        readonly List<Transform> cibles = new List<Transform>();
        readonly Dictionary<Transform, Vector3> echelles = new Dictionary<Transform, Vector3>();
        float debut;
        int prochainPalier;

        public ActionAttendue Action { get; private set; }
        public bool Suspendu { get; private set; } = true;
        public int DernierPalierJoue => prochainPalier - 1;

        public void Initialiser(Phase1Dialogue d) => dialogue = d;

        /// <summary>Nouvelle action attendue : le delai repart de zero.</summary>
        public void Attendre(ActionAttendue action, IEnumerable<Transform> nouvellesCibles)
        {
            RestaurerCibles();
            Action = action;
            cibles.Clear();
            if (nouvellesCibles != null)
                foreach (Transform t in nouvellesCibles)
                    if (t != null) { cibles.Add(t); echelles[t] = t.localScale; }
            debut = Time.time;
            prochainPalier = 0;
            Suspendu = action == ActionAttendue.Aucune;
        }

        /// <summary>Pas d'aide pendant une simulation ou une explication.</summary>
        public void Suspendre()
        {
            Suspendu = true;
            Action = ActionAttendue.Aucune;
            RestaurerCibles();
            cibles.Clear();
        }

        void Update()
        {
            if (Suspendu) return;
            if (alex != null && alex.EnParole)
            {
                debut += Time.deltaTime; // le delai ne court pas pendant qu'Alex parle
                return;
            }
            float t = Time.time - debut;
            while (prochainPalier < paliers.Length && t >= paliers[prochainPalier])
            {
                JouerPalier(prochainPalier);
                prochainPalier++;
            }

            // Mise en valeur : pulsation qui s'accentue a chaque palier.
            float amplitude = 0.04f + 0.03f * Mathf.Max(0, prochainPalier - 1);
            float k = 1f + amplitude * (0.5f + 0.5f * Mathf.Sin(Time.time * frequencePulsation * Mathf.PI * 2f));
            foreach (Transform c in cibles) if (c != null) c.localScale = echelles[c] * k;
        }

        void JouerPalier(int index)
        {
            if (index == 0 || dialogue == null || alex == null) return;
            List<Replique> lignes = Action == ActionAttendue.Prendre ? dialogue.guidePrendre
                : Action == ActionAttendue.Poser ? dialogue.guidePoser
                : Action == ActionAttendue.Appuyer ? dialogue.guideTourner : null;
            if (lignes == null || lignes.Count == 0) return;
            alex.Aider(lignes[Mathf.Min(index - 1, lignes.Count - 1)]);
        }

        void RestaurerCibles()
        {
            foreach (Transform c in cibles)
                if (c != null && echelles.TryGetValue(c, out Vector3 e)) c.localScale = e;
        }
    }
}
