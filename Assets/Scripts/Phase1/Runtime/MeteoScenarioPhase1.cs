using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Raccorde la meteo visible au scenario de la phase 1 : recoit les changements de Phase1World
    /// (seule source de verite) et les transmet a MeteoMaquette. Aucune regle ni horloge ici.
    /// A l'activation, l'etat courant du scenario est applique tout de suite, sans attendre le prochain changement.
    /// </summary>
    [RequireComponent(typeof(MeteoMaquette))]
    public class MeteoScenarioPhase1 : MonoBehaviour
    {
        [Tooltip("Decor de la phase 1, qui lit la meteo du scenario a l'heure affichee.")]
        [SerializeField] Phase1World monde;

        MeteoMaquette meteo;

        public Phase1World Monde { get => monde; set { OnDisable(); monde = value; if (isActiveAndEnabled) OnEnable(); } }

        void OnEnable()
        {
            if (meteo == null) meteo = GetComponent<MeteoMaquette>();
            if (monde == null) return;
            monde.MeteoChangee -= Recevoir;
            monde.MeteoChangee += Recevoir;
            if (monde.MeteoConnue) meteo.Appliquer(monde.MeteoCourante, true);
        }

        void OnDisable()
        {
            if (monde != null) monde.MeteoChangee -= Recevoir;
        }

        void Recevoir(EtatMeteo etat, bool reinitialisation) => meteo.Appliquer(etat, reinitialisation);
    }
}
