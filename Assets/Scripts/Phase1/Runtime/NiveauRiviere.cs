using UnityEngine;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Niveau de la riviere de la maquette : plus le barrage puise dans la reserve du lac, plus l'eau baisse
    /// du cote amont du barrage (le cote aval ne bouge pas). Le courant, lui, est deja anime par le shader Maquette/Water.
    ///
    /// Leger : rien n'est recalcule sur le CPU. Le composant transmet 8 valeurs au shader (MaterialPropertyBlock)
    /// seulement quand le niveau affiche change ; la baisse est faite par le GPU, sommet par sommet.
    /// Modulaire : la source du niveau est Phase1World (evenement NiveauLacChange) ; sans lui, appeler Appliquer(niveau).
    /// Le materiau partage n'est pas modifie (rien a annuler en sortie de Play Mode).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class NiveauRiviere : MonoBehaviour
    {
        [Header("Liens")]
        [Tooltip("Source du niveau du lac. Vide = piloter a la main avec Appliquer(niveau).")]
        [SerializeField] Phase1World monde;
        [Tooltip("Rendu de l'eau (shader Maquette/Water). Vide = celui de cet objet.")]
        [SerializeField] Renderer rendu;
        [Tooltip("Position du barrage : la limite entre l'eau qui baisse (amont) et celle qui ne bouge pas (aval). " +
                 "En general le point de fixation du socle reserve au barrage.")]
        [SerializeField] Transform pointBarrage;
        [Tooltip("Direction de l'amont vue du dessus (monde, x z) : le cote qui se vide. Bouton « Calibrer » pour la recalculer.")]
        [SerializeField] Vector2 directionAmont = new Vector2(0f, 1f);
        [Tooltip("Lac en amont (vu du dessus, monde) : centre x z et rayon. Il se resserre vers ce centre quand la reserve baisse. " +
                 "Rayon 0 = pas de lac. Bouton « Calibrer » pour le recalculer depuis l'eau (sommets marques « lac »).")]
        [SerializeField] Vector2 centreLac;
        [SerializeField, Min(0f)] float rayonLac;

        [Header("Aspect a vide")]
        [Tooltip("Baisse de l'eau quand le lac est vide (metres, a l'echelle de la maquette).")]
        [SerializeField, Min(0f)] float baisseAVide = 0.007f;
        [Tooltip("Retrecissement a vide : la riviere se resserre vers son centre et les berges se decouvrent " +
                 "(0 = largeur inchangee, 1 = plus rien). C'est le signe le plus visible de la baisse.")]
        [SerializeField, Range(0f, 1f)] float retrecissementAVide = 0.8f;
        [Tooltip("Transparence ajoutee a vide : l'eau devient plus fine, le lit apparait (0 = aucune).")]
        [SerializeField, Range(0f, 1f)] float transparenceAVide = 0.35f;
        [Tooltip("Largeur de la zone de transition autour du barrage (metres).")]
        [SerializeField, Min(0.001f)] float largeurTransition = 0.04f;
        [Tooltip("Forme de la baisse selon la reserve (x = part videe, y = part de la baisse affichee). " +
                 "Par defaut bombee : la baisse se voit des le debut (un essai vide rarement plus de la moitie du lac).")]
        [SerializeField] AnimationCurve courbe = CourbeParDefaut();

        [Header("Animation")]
        [Tooltip("Temps pour rattraper un changement de niveau (s). Le niveau suit la simulation en douceur.")]
        [SerializeField, Min(0f)] float dureeTransition = 0.6f;
        [Tooltip("Niveau tant que le scenario n'a rien envoye (1 = lac plein).")]
        [SerializeField, Range(0f, 1f)] float niveauInitial = 1f;

        [Header("Apercu dans l'editeur")]
        [SerializeField] bool apercu;
        [SerializeField, Range(0f, 1f)] float niveauApercu = 0.3f;

        static readonly int IdQuantite = Shader.PropertyToID("_DrainAmount");
        static readonly int IdProfondeur = Shader.PropertyToID("_DrainDepth");
        static readonly int IdTransparence = Shader.PropertyToID("_DrainFade");
        static readonly int IdLargeur = Shader.PropertyToID("_DrainSoftness");
        static readonly int IdRetrecissement = Shader.PropertyToID("_DrainNarrow");
        static readonly int IdOrigine = Shader.PropertyToID("_DrainOrigin");
        static readonly int IdDirection = Shader.PropertyToID("_DrainDir");
        static readonly int IdLac = Shader.PropertyToID("_DrainLake");

        /// <summary>1 - (1 - x)^2 : forte reponse aux premieres baisses, puis plus douce jusqu'a vide.</summary>
        public static AnimationCurve CourbeParDefaut() =>
            new AnimationCurve(new Keyframe(0f, 0f, 2f, 2f), new Keyframe(1f, 1f, 0f, 0f));

        MaterialPropertyBlock bloc;
        float affiche = 1f, cible = 1f, vitesse;
        [Header("Réserve en amont et débit en aval")]
        [SerializeField, Range(1,2)] float contrasteNiveau = 1.35f;
        [SerializeField, Min(.01f)] float dureeDebit = .35f;
        [SerializeField] bool lisserRemplissage = true;
        static readonly int IdDebit = Shader.PropertyToID("_Debit");
        float dernierEnvoye = -1f, debit, dernierDebit = -1;
        bool abonne;

        /// <summary>Niveau affiche (0 vide, 1 plein), apres lissage.</summary>
        public float NiveauAffiche => affiche;
        public float NiveauCible => cible;
        public Transform PointBarrage => pointBarrage;
        public Vector2 DirectionAmont => directionAmont;
        public float RayonLac => rayonLac;

        void OnEnable()
        {
            if (rendu == null) TryGetComponent(out rendu);
            affiche = cible = niveauInitial;
            if (monde != null && Application.isPlaying)
            {
                monde.NiveauLacChange += Appliquer;
                abonne = true;
                affiche = cible = monde.NiveauLac;
            }
            Envoyer(true);
        }

        void OnDisable()
        {
            if (abonne && monde != null) monde.NiveauLacChange -= Appliquer;
            abonne = false;
            // Rendu d'origine : aucune baisse.
            if (rendu != null) { rendu.SetPropertyBlock(null); dernierEnvoye = -1f; }
        }

        /// <summary>Nouveau niveau du lac (0 vide, 1 plein). immediat = sans transition (remise a zero).</summary>
        public void Appliquer(float niveau, bool immediat = false)
        {
            cible = Mathf.Clamp01(niveau);
            if ((immediat && (!lisserRemplissage || cible < affiche)) || dureeTransition <= 0f) { affiche = cible; vitesse = 0f; }
            Envoyer(immediat);
        }

        void Update()
        {
            if (!Application.isPlaying)
            {
                affiche = cible = apercu ? niveauApercu : niveauInitial;
                Envoyer(false);
                return;
            }
            debit = Mathf.MoveTowards(debit, monde ? monde.DebitNormalise : 0, Time.deltaTime / dureeDebit);
            if (Mathf.Abs(affiche - cible) < 0.0005f) { affiche = cible; Envoyer(false); return; }
            affiche = Mathf.SmoothDamp(affiche, cible, ref vitesse, Mathf.Max(0.01f, dureeTransition * 0.5f));
            Envoyer(false);
        }

        void Envoyer(bool force)
        {
            if (rendu == null) return;
            float quantite = Mathf.Clamp01(courbe.Evaluate(1f - affiche));
            bool point = pointBarrage != null;
            if (!force && Mathf.Approximately(debit, dernierDebit) && Mathf.Abs(quantite - dernierEnvoye) < 0.001f && Application.isPlaying) return;
            dernierEnvoye = quantite;
            dernierDebit = debit;
            bloc ??= new MaterialPropertyBlock();
            rendu.GetPropertyBlock(bloc);
            Vector2 d = directionAmont.sqrMagnitude > 1e-6f ? directionAmont.normalized : Vector2.up;
            Vector3 o = point ? pointBarrage.position : transform.position;
            bloc.SetFloat(IdQuantite, point ? quantite : 0f);
            bloc.SetFloat(IdDebit, debit);
            bloc.SetFloat(IdProfondeur, baisseAVide * contrasteNiveau);
            bloc.SetFloat(IdTransparence, transparenceAVide);
            bloc.SetFloat(IdLargeur, largeurTransition);
            bloc.SetFloat(IdRetrecissement, retrecissementAVide);
            bloc.SetVector(IdOrigine, new Vector4(o.x, o.y, o.z, 0f));
            bloc.SetVector(IdDirection, new Vector4(d.x, 0f, d.y, 0f));
            bloc.SetVector(IdLac, new Vector4(centreLac.x, centreLac.y, rayonLac, 0f));
            rendu.SetPropertyBlock(bloc);
        }

        void OnValidate() { if (isActiveAndEnabled) Envoyer(true); }

        /// <summary>Configuration par les outils d'editeur.</summary>
        public void Definir(Phase1World source, Renderer eau, Transform barrage, Vector2 amont)
        {
            monde = source;
            rendu = eau;
            pointBarrage = barrage;
            directionAmont = amont;
            Envoyer(true);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Direction de l'amont au niveau du barrage : axe de la riviere autour du point (sommets proches, vus du dessus),
        /// oriente vers l'eau la plus haute (l'amont est en haut de la pente).
        /// </summary>
        [ContextMenu("Calibrer la direction amont")]
        public void Calibrer()
        {
            if (rendu == null) TryGetComponent(out rendu);
            if (rendu == null || pointBarrage == null || !rendu.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) return;
            UnityEditor.Undo.RecordObject(this, "Calibrer la riviere");
            directionAmont = CalculerDirectionAmont(mf, pointBarrage.position);
            CalibrerLac(mf);
            UnityEditor.EditorUtility.SetDirty(this);
            Envoyer(true);
        }

        /// <summary>Centre et rayon du lac en amont : sommets marques « lac » (couleur rouge du mesh) du cote amont du barrage.</summary>
        public void CalibrerLac(MeshFilter mf)
        {
            Vector3[] v = mf.sharedMesh.vertices;
            Color[] c = mf.sharedMesh.colors;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            Vector2 o = pointBarrage != null ? new Vector2(pointBarrage.position.x, pointBarrage.position.z) : Vector2.zero;
            Vector2 d = directionAmont.sqrMagnitude > 1e-6f ? directionAmont.normalized : Vector2.up;
            var lac = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < v.Length && i < c.Length; i++)
            {
                if (c[i].r < 0.5f) continue;
                Vector3 w = m.MultiplyPoint3x4(v[i]);
                var p = new Vector2(w.x, w.z);
                if (pointBarrage == null || Vector2.Dot(p - o, d) > 0f) lac.Add(p);
            }
            if (lac.Count < 3) { centreLac = Vector2.zero; rayonLac = 0f; return; }
            Vector2 centre = Vector2.zero;
            foreach (Vector2 p in lac) centre += p;
            centre /= lac.Count;
            float r = 0f;
            foreach (Vector2 p in lac) r = Mathf.Max(r, Vector2.Distance(p, centre));
            centreLac = centre;
            rayonLac = r;
        }

        public static Vector2 CalculerDirectionAmont(MeshFilter mf, Vector3 point, float rayon = 0.15f)
        {
            Vector3[] v = mf.sharedMesh.vertices;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            Vector2 p = new Vector2(point.x, point.z), centre = Vector2.zero;
            var proches = new System.Collections.Generic.List<Vector3>();
            foreach (Vector3 s in v)
            {
                Vector3 w = m.MultiplyPoint3x4(s);
                if (Vector2.Distance(new Vector2(w.x, w.z), p) <= rayon) { proches.Add(w); centre += new Vector2(w.x, w.z); }
            }
            if (proches.Count < 3) return Vector2.up;
            centre /= proches.Count;
            // Axe principal (analyse en composantes principales 2x2).
            float xx = 0f, xz = 0f, zz = 0f;
            foreach (Vector3 w in proches) { float dx = w.x - centre.x, dz = w.z - centre.y; xx += dx * dx; xz += dx * dz; zz += dz * dz; }
            float angle = 0.5f * Mathf.Atan2(2f * xz, xx - zz);
            Vector2 axe = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            // Sens : vers la moyenne la plus haute (pente de la riviere).
            float haut = 0f, bas = 0f; int nh = 0, nb = 0;
            foreach (Vector3 w in proches)
            {
                if (Vector2.Dot(new Vector2(w.x, w.z) - centre, axe) >= 0f) { haut += w.y; nh++; } else { bas += w.y; nb++; }
            }
            if (nh > 0 && nb > 0 && haut / nh < bas / nb) axe = -axe;
            return axe.normalized;
        }
#endif

        void OnDrawGizmosSelected()
        {
            if (pointBarrage == null) return;
            Vector3 o = pointBarrage.position;
            Vector2 d2 = directionAmont.sqrMagnitude > 1e-6f ? directionAmont.normalized : Vector2.up;
            Vector3 d = new Vector3(d2.x, 0f, d2.y), cote = new Vector3(-d.z, 0f, d.x);
            // Limite amont / aval, zone de transition et sens de l'amont.
            Gizmos.color = new Color(0.2f, 0.8f, 1f);
            Gizmos.DrawLine(o - cote * 0.15f, o + cote * 0.15f);
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
            Gizmos.DrawLine(o - cote * 0.15f + d * largeurTransition, o + cote * 0.15f + d * largeurTransition);
            Gizmos.DrawLine(o - cote * 0.15f - d * largeurTransition, o + cote * 0.15f - d * largeurTransition);
            Gizmos.color = new Color(1f, 0.6f, 0.1f);
            Gizmos.DrawLine(o, o + d * 0.12f);
            Gizmos.DrawLine(o + d * 0.12f, o + d * 0.09f + cote * 0.02f);
            Gizmos.DrawLine(o + d * 0.12f, o + d * 0.09f - cote * 0.02f);
            Gizmos.DrawWireSphere(o + Vector3.down * baisseAVide, 0.01f);
        }
    }
}
