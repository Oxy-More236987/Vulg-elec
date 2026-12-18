using UnityEngine;
using VulgElec.Phase1;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace VulgElec.Tutoriel
{
    public sealed class SignauxTutoriel : MonoBehaviour
    {
        public Transform ecran, destination;
        public Material indicateur;
        [Header("Batterie hors tension")]
        [SerializeField] Color faible = new Color(.9f,.09f,.06f);
        [SerializeField] Color cadre = new Color(.38f,.43f,.48f);
        [SerializeField, Range(.03f,.25f)] float niveau = .14f;
        [SerializeField, Min(.2f)] float periode = 1.7f;
        [SerializeField, Min(.05f)] float reaction = .45f;
        [Header("Destination")]
        [SerializeField] Color valide = new Color(.15f,.78f,.95f);
        [SerializeField] Color arrivee = new Color(.28f,.95f,.6f);
        [SerializeField] Color indisponible = new Color(.89f,.42f,.22f);
        [SerializeField, Min(.05f)] float rayon = .28f;
        [SerializeField, Min(.001f)] float epaisseur = .009f;
        [SerializeField, Min(.05f)] float disparition = .55f;
        Mesh cube;
        Renderer jauge;
        GameObject croix;
        LineRenderer cercle;
        TeleportationAnchor ancre;
        float branche = -100, fin = -1;

        Renderer Barre(float x, float z, float w, float h, float angle = 0)
        {
            var go = new GameObject("Jauge_Batterie");
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            go.transform.SetParent(ecran.parent, false);
            go.transform.localPosition = ecran.localPosition + new Vector3(x,.0009f,z);
            go.transform.localRotation = Quaternion.Euler(0,angle,0);
            go.transform.localScale = new Vector3(w,.00035f,h);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = indicateur;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Phase1Visuals.Teinter(r, cadre);
            return r;
        }

        void Start()
        {
            if (!indicateur || !ecran || !ecran.TryGetComponent<MeshFilter>(out var filtre)) return;
            cube = filtre.sharedMesh;
            foreach (float signe in new[]{-1f,1f})
            {
                Barre(0, signe*.011f,.041f,.002f);
                Barre(signe*.02f,0,.002f,.022f);
            }
            Barre(.023f,0,.003f,.009f);
            jauge = Barre(-.017f*(1-niveau),0,.034f*niveau,.016f);
            croix = Barre(0,.026f,.018f,.002f,45).gameObject;
            var autre = Barre(0,.026f,.018f,.002f,-45);
            var groupe = new GameObject("Jauge_Croix").transform;
            groupe.SetParent(ecran.parent, false);
            croix.transform.SetParent(groupe, true);
            autre.transform.SetParent(groupe, true);
            croix = groupe.gameObject;
            croix.SetActive(false);
        }

        public void SansCourant()
        {
            branche = Time.time;
            if (croix) croix.SetActive(true);
        }

        public void Destination(bool active)
        {
            if (!destination || !indicateur) return;
            if (!active) { fin = Time.time; return; }
            fin = -1;
            ancre = destination.GetComponentInParent<TeleportationAnchor>();
            if (!cercle)
            {
                cercle = new GameObject("Destination").AddComponent<LineRenderer>();
                cercle.transform.SetParent(transform, false);
                cercle.sharedMaterial = indicateur;
                cercle.loop = true;
                cercle.positionCount = 40;
                for (int i=0; i<40; i++)
                {
                    float a = i * Mathf.PI / 20;
                    cercle.SetPosition(i, destination.position + Vector3.up*.008f + rayon*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)));
                }
            }
            cercle.enabled = true;
        }

        void Update()
        {
            float onde = .5f + .5f * Mathf.Cos(Time.time * 2 * Mathf.PI / periode);
            if (jauge && jauge.isVisible)
                Phase1Visuals.Teinter(jauge, faible * (.64f + .36f*onde + .5f*Mathf.Clamp01(1-(Time.time-branche)/reaction)));
            if (!cercle || !cercle.enabled) return;
            float k = fin < 0 ? 1 : Mathf.Clamp01(1-(Time.time-fin)/disparition);
            cercle.widthMultiplier = epaisseur*k*(1+.35f*onde);
            Phase1Visuals.Teinter(cercle, fin >= 0 ? arrivee : ancre && !ancre.isActiveAndEnabled ? indisponible : valide);
            if (k <= 0) cercle.enabled = false;
        }
    }
}
