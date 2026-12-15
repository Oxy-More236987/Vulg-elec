using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Petite lueur fixe au-dessus de chaque lampe d'un quartier : une particule par lampe, toujours face a la camera,
    /// emise une fois a l'activation (pas de simulation ni d'emission continue). Un seul draw call par quartier,
    /// aucune lumiere temps reel : leger pour le Quest 2. Desactiver l'objet eteint les lueurs (CityLights le fait).
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class LueursLampadaires : MonoBehaviour
    {
        [Tooltip("Position des lampes, dans le repere de cet objet (calculee par l'integration de la phase 1).")]
        [SerializeField] Vector3[] positions = new Vector3[0];
        [SerializeField, Min(0.001f)] float taille = 0.032f;
        [SerializeField] Color couleur = new Color(1f, 0.86f, 0.55f, 1f);

        ParticleSystem systeme;

        public int NombreLueurs => positions != null ? positions.Length : 0;

        void OnEnable()
        {
            if (systeme == null) systeme = GetComponent<ParticleSystem>();
            systeme.Clear();
            var p = new ParticleSystem.EmitParams
            {
                startSize = taille,
                startColor = couleur,
                startLifetime = 1e6f,
                velocity = Vector3.zero,
                applyShapeToPosition = false,
            };
            foreach (Vector3 pos in positions)
            {
                p.position = pos;
                systeme.Emit(p, 1);
            }
        }
    }
}
