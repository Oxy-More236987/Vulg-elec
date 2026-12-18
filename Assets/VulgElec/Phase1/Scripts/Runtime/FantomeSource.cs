using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VulgElec.Phase1
{
    /// <summary>
    /// Fantome d'une source sur un socle : la silhouette de la source, a sa place finale, en contour (blanc = on peut
    /// la poser ici, vert = relacher maintenant la construit ici). Genere a l'execution a partir des meshes de la
    /// source (aucun asset a preparer) : un voile tres leger qui masque l'interieur + une coque inversee pour le contour.
    /// </summary>
    public class FantomeSource : MonoBehaviour
    {
        const float AlphaVoile = 0.12f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static Material matVoile, matContour, matOnde;
        static readonly Dictionary<Mesh, Mesh> meshesContour = new Dictionary<Mesh, Mesh>();

        readonly List<Renderer> voiles = new List<Renderer>();
        readonly List<Renderer> contours = new List<Renderer>();
        MaterialPropertyBlock bloc;

        /// <summary>Copie les meshes visibles de la source (memes positions relatives) sous un nouveau fantome cache.</summary>
        public static FantomeSource Creer(SourceToken source, Transform parent)
        {
            if (!Materiaux()) return null;
            var go = new GameObject($"Fantome_{source.Source}");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<FantomeSource>();
            Transform racine = source.transform;
            foreach (MeshFilter mf in source.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || !r.enabled || mf.sharedMesh == null) continue;
                Vector3 lp = racine.InverseTransformPoint(mf.transform.position);
                Quaternion lr = Quaternion.Inverse(racine.rotation) * mf.transform.rotation;
                Vector3 ls = Diviser(mf.transform.lossyScale, racine.lossyScale);
                f.voiles.Add(f.Partie("Voile", mf.sharedMesh, matVoile, lp, lr, ls));
                f.contours.Add(f.Partie("Contour", MeshContour(mf.sharedMesh), matContour, lp, lr, ls));
            }
            return f;
        }

        /// <summary>Place le fantome la ou la source arrivera, avec son echelle.</summary>
        public void Placer(Vector3 position, Quaternion rotation, Vector3 echelleMonde)
        {
            transform.SetPositionAndRotation(position, rotation);
            Transform p = transform.parent;
            transform.localScale = p != null ? Diviser(echelleMonde, p.lossyScale) : echelleMonde;
        }

        public void Colorer(Color couleur)
        {
            bloc ??= new MaterialPropertyBlock();
            Color voile = couleur;
            voile.a = AlphaVoile;
            bloc.SetColor(BaseColor, voile);
            foreach (Renderer r in voiles) r.SetPropertyBlock(bloc);
            bloc.SetColor(BaseColor, couleur);
            foreach (Renderer r in contours) r.SetPropertyBlock(bloc);
        }

        Renderer Partie(string nom, Mesh mesh, Material mat, Vector3 lp, Quaternion lr, Vector3 ls)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(transform, false);
            go.transform.SetLocalPositionAndRotation(lp, lr);
            go.transform.localScale = ls;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var mats = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        // ------------------------------------------------------------------ onde de pose

        /// <summary>Anneau qui s'elargit et s'efface au sol, a l'impact de la construction.</summary>
        public static void JouerOnde(MonoBehaviour hote, Vector3 centre, float rayon, Color couleur, float duree = 0.45f)
        {
            if (hote == null || !Materiaux()) return;
            hote.StartCoroutine(Onde(centre, rayon, couleur, duree));
        }

        static IEnumerator Onde(Vector3 centre, float rayon, Color couleur, float duree)
        {
            const int points = 40;
            var go = new GameObject("OndePose");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = matOnde;
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = points;
            lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var positions = new Vector3[points];
            for (float t = 0f; t < 1f; t += Time.deltaTime / duree)
            {
                float k = 1f - (1f - t) * (1f - t); // ralentit en s'ouvrant
                float r = Mathf.Lerp(rayon * 0.9f, rayon * 1.9f, k);
                for (int i = 0; i < points; i++)
                {
                    float a = i * Mathf.PI * 2f / points;
                    positions[i] = centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                }
                lr.SetPositions(positions);
                Color c = couleur;
                c.a = couleur.a * (1f - t);
                lr.startColor = lr.endColor = c;
                lr.widthMultiplier = Mathf.Lerp(0.012f, 0.002f, t);
                yield return null;
            }
            Destroy(go);
        }

        // ------------------------------------------------------------------ ressources partagees

        static bool Materiaux()
        {
            if (matVoile != null) return true;
            var shader = Resources.Load<Shader>("Phase1Fantome");
            if (shader == null)
            {
                Debug.LogWarning("[Phase 1] Shader Resources/Phase1Fantome introuvable : pas de fantome de pose.");
                return false;
            }
            // Ordre fixe : tous les voiles (qui ecrivent la profondeur), puis les contours, puis l'onde.
            matVoile = Materiau(shader, "Fantome_Voile", 3001, CullMode.Back, true, 0f, 0f);
            matContour = Materiau(shader, "Fantome_Contour", 3002, CullMode.Front, false, 0.0015f, 0f);
            matOnde = Materiau(shader, "Fantome_Onde", 3003, CullMode.Off, false, 0f, 1f);
            return true;
        }

        static Material Materiau(Shader shader, string nom, int file, CullMode cull, bool zWrite, float epaisseur, float couleurSommet)
        {
            var m = new Material(shader) { name = nom, renderQueue = file, enableInstancing = true };
            m.SetFloat("_Cull", (float)cull);
            m.SetFloat("_ZWrite", zWrite ? 1f : 0f);
            m.SetFloat("_Epaisseur", epaisseur);
            m.SetFloat("_CouleurSommet", couleurSommet);
            return m;
        }

        /// <summary>
        /// Copie du mesh aux normales lissees par position : la coque gonflee reste fermee aux aretes vives
        /// (modeles low poly). Si le mesh n'est pas lisible a l'execution (Read/Write decoche a l'import), on garde
        /// l'original : le contour peut presenter de petites coupures (au plus son epaisseur) aux angles vifs.
        /// </summary>
        static Mesh MeshContour(Mesh mesh)
        {
            if (meshesContour.TryGetValue(mesh, out Mesh m) && m != null) return m;
            m = mesh;
            if (mesh.isReadable)
            {
                Vector3[] v = mesh.vertices;
                Vector3[] n = mesh.normals;
                if (n.Length == v.Length)
                {
                    var sommes = new Dictionary<Vector3Int, Vector3>();
                    for (int i = 0; i < v.Length; i++)
                    {
                        Vector3Int cle = Cle(v[i]);
                        sommes[cle] = (sommes.TryGetValue(cle, out Vector3 s) ? s : Vector3.zero) + n[i];
                    }
                    for (int i = 0; i < v.Length; i++)
                    {
                        Vector3 s = sommes[Cle(v[i])];
                        if (s.sqrMagnitude > 1e-8f) n[i] = s.normalized;
                    }
                    m = Instantiate(mesh);
                    m.name = mesh.name + "_Contour";
                    m.normals = n;
                }
            }
            meshesContour[mesh] = m;
            return m;
        }

        static Vector3Int Cle(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));

        static Vector3 Diviser(Vector3 a, Vector3 b) => new Vector3(
            b.x != 0f ? a.x / b.x : 0f, b.y != 0f ? a.y / b.y : 0f, b.z != 0f ? a.z / b.z : 0f);
    }
}
