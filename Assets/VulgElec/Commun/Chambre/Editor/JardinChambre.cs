// PB05.6 - Exterieur de la chambre : petit jardin ferme par une haute haie
// Outil d'editeur : construit dans "Phase1_MixEnergetique" ou "Tutoriel_BrancherTelephone" (et UNIQUEMENT elles) un jardin autour de la chambre
// ("Chambre_Greybox"), sous un objet racine "Exterieur_Jardin".
// Tout passe par l'Undo (Ctrl+Z) ; rien n'est sauvegarde tant que tu ne fais pas Ctrl+S.
//
// Idee : depuis l'interieur (yeux a ~1,6 m), la haie de 3,6 m cache completement l'horizon,
// mais elle ne monte qu'a ~10-25 degres au-dessus de l'oeil : le haut des baies vitrees ne montre
// que le ciel (skybox de la phase 1), donc on voit bien le temps qu'il fait et l'heure.
//
// Leger pour le Quest 2 :
//   - tout est genere ici (maillages et textures 256 px tuilables), aucun asset lourd ;
//   - ~6 000 triangles en tout, 5 materiaux Simple Lit, pas d'ombres portees, objets "Batching Static" ;
//   - la haie n'a que la face interieure et le dessus (personne ne la voit de l'exterieur) ;
//   - pas de colliders (le joueur reste dans la chambre).
// La taille du jardin suit la chambre : on mesure les murs (Chambre_Greybox/Exterior) au moment de construire.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VulgElec.Commun;

namespace Olivini.EditorTools
{
    public static class JardinChambre
    {
        // Les deux scenes ont la meme chambre au meme endroit : le jardin y est identique.
        static readonly string[] ScenesAutorisees = { ScenesParcours.NomPhase1, ScenesParcours.NomTutoriel };
        const string NomChambre = "Chambre_Greybox";
        const string NomRacine = "Exterieur_Jardin";
        const string DossierModeles = "Assets/VulgElec/Commun/Chambre/Modeles/Jardin";
        const string DossierMat = "Assets/VulgElec/Commun/Chambre/Materials/Jardin";
        const string DossierTex = "Assets/VulgElec/Commun/Chambre/Textures/Jardin";

        const float Marge = 4.5f;          // pelouse entre les murs et le pied de la haie
        const float HauteurHaie = 3.6f;    // > hauteur des yeux : l'horizon disparait
        const float EpaisseurHaie = 1.4f;
        const float RayonCoin = 2.5f;      // coins arrondis, plus naturels
        const float Pas = 0.35f;           // espacement des sections de la haie
        const int Graine = 2026;

        static Material mFeuillage, mHerbe, mMassif, mPierre, mBois;

        // ------------------------------------------------------------------ construction
        [MenuItem("Vulg'elec/Chambre/Construire le jardin et la haie")]
        static void Construire()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!VerifierScene(scene)) return;

            GameObject chambre = GameObject.Find(NomChambre);
            if (chambre == null)
            {
                EditorUtility.DisplayDialog("PB05.6", "Objet \"" + NomChambre + "\" introuvable dans la scene.", "OK");
                return;
            }
            if (!MesurerChambre(chambre, out Bounds murs))
            {
                EditorUtility.DisplayDialog("PB05.6", "Impossible de mesurer les murs de la chambre (aucun rendu sous " + NomChambre + "/Exterior).", "OK");
                return;
            }

            GameObject ancien = GameObject.Find(NomRacine);
            if (ancien != null)
            {
                if (!EditorUtility.DisplayDialog("PB05.6",
                        "Le jardin existe deja. Le reconstruire (l'ancien est supprime, Ctrl+Z pour revenir) ?",
                        "Reconstruire", "Annuler"))
                    return;
                Undo.DestroyObjectImmediate(ancien);
            }

            CreerDossiers();
            ChargerMateriaux();
            Mesh haie = SauverMesh(MeshHaie(murs), "M_Haie");
            Mesh buisson = SauverMesh(MeshBuisson(), "M_Buisson");
            Mesh dalle = SauverMesh(MeshDalle(), "M_Dalle");

            float sol = murs.min.y;
            GameObject racine = new GameObject(NomRacine);
            Undo.RegisterCreatedObjectUndo(racine, "PB05.6 Jardin et haie");
            racine.transform.position = new Vector3(murs.center.x, sol, murs.center.z);
            Transform r = racine.transform;

            float hx = murs.extents.x, hz = murs.extents.z;
            var rnd = new System.Random(Graine);

            // Pelouse : un seul quad sous tout le jardin (la chambre est posee dessus)
            float px = hx + Marge + EpaisseurHaie, pz = hz + Marge + EpaisseurHaie;
            Objet("Pelouse", r, SauverMesh(MeshQuad(px, pz, 2f), "M_Pelouse"), mHerbe, new Vector3(0f, -0.005f, 0f), Quaternion.identity, Vector3.one);

            // Haie (maillage deja en coordonnees du jardin)
            Objet("Haie", r, haie, mFeuillage, Vector3.zero, Quaternion.identity, Vector3.one);

            // Massifs fleuris le long des deux grands murs (ceux des baies vitrees)
            Transform massifs = Groupe("Massifs", r);
            bool longEnX = hx >= hz;
            float longueur = (longEnX ? hx : hz) * 2f * 0.8f;
            float cote = (longEnX ? hz : hx) + 1.0f;
            int n = Mathf.Max(2, Mathf.RoundToInt(longueur / 0.9f));
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < n; i++)
                {
                    float t = Mathf.Lerp(-longueur / 2f, longueur / 2f, (i + 0.5f) / n);
                    float j = Aleat(rnd, -0.12f, 0.12f);
                    Vector3 pos = longEnX ? new Vector3(t, 0f, s * (cote + j)) : new Vector3(s * (cote + j), 0f, t);
                    Vector3 taille = new Vector3(Aleat(rnd, 1.0f, 1.25f), Aleat(rnd, 0.35f, 0.5f), Aleat(rnd, 0.7f, 0.85f));
                    if (!longEnX) taille = new Vector3(taille.z, taille.y, taille.x);
                    Objet("Massif", massifs, buisson, mMassif, pos, Quaternion.Euler(0f, Aleat(rnd, -8f, 8f), 0f), taille);
                }

            // Arbustes : bouquets dans les coins + quelques-uns contre la haie pour casser sa ligne
            Transform arbustes = Groupe("Arbustes", r);
            float ix = hx + Marge, iz = hz + Marge; // face interieure de la haie
            for (int c = 0; c < 4; c++)
            {
                float sx = (c & 1) == 0 ? -1f : 1f, sz = (c & 2) == 0 ? -1f : 1f;
                Vector3 coin = new Vector3(sx * (ix - 1.6f), 0f, sz * (iz - 1.6f));
                for (int k = 0; k < 3; k++)
                {
                    Vector3 d = new Vector3(Aleat(rnd, -0.9f, 0.9f), 0f, Aleat(rnd, -0.9f, 0.9f));
                    float e = Aleat(rnd, 0.9f, 1.5f);
                    Objet("Arbuste", arbustes, buisson, mFeuillage, coin + d, Quaternion.Euler(0f, Aleat(rnd, 0f, 360f), 0f), new Vector3(e, e * Aleat(rnd, 0.8f, 1.1f), e));
                }
            }
            for (int k = 0; k < 10; k++)
            {
                // point au hasard sur le pourtour interieur
                bool surX = rnd.NextDouble() < (ix / (ix + iz));
                float sgn = rnd.NextDouble() < 0.5 ? -1f : 1f;
                Vector3 p = surX
                    ? new Vector3(Aleat(rnd, -ix + 3f, ix - 3f), 0f, sgn * (iz - 0.35f))
                    : new Vector3(sgn * (ix - 0.35f), 0f, Aleat(rnd, -iz + 3f, iz - 3f));
                float e = Aleat(rnd, 0.8f, 1.3f);
                Objet("Arbuste", arbustes, buisson, mFeuillage, p, Quaternion.Euler(0f, Aleat(rnd, 0f, 360f), 0f), new Vector3(e * 1.3f, e, e * 1.3f));
            }

            // Chemin de dalles depuis la porte-fenetre coulissante, jusqu'a un banc
            ConstruireChemin(chambre, murs, r, dalle, rnd);

            foreach (Renderer rd in racine.GetComponentsInChildren<Renderer>())
            {
                rd.shadowCastingMode = ShadowCastingMode.Off;
                rd.receiveShadows = false;
                rd.lightProbeUsage = LightProbeUsage.Off;
                rd.reflectionProbeUsage = ReflectionProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(rd.gameObject, StaticEditorFlags.BatchingStatic);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = racine;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            Debug.Log("[PB05.6] Murs mesures : centre " + murs.center.ToString("F2") + ", taille " + murs.size.ToString("F2"));
            Debug.Log("[PB05.6] Jardin construit autour de " + NomChambre + " (" + (2 * ix).ToString("0.0") + " x " + (2 * iz).ToString("0.0") +
                      " m a l'interieur de la haie, haie de " + HauteurHaie + " m). Ctrl+S pour garder.");
        }

        // Place la vue Scene a hauteur d'yeux (1,6 m) au centre de la chambre ; chaque appel tourne de 90 degres.
        static int vueCap;
        [MenuItem("Vulg'elec/Chambre/Placer la vue dans la chambre")]
        static void VueDepuisChambre()
        {
            GameObject chambre = GameObject.Find(NomChambre);
            SceneView sv = SceneView.lastActiveSceneView;
            if (chambre == null || sv == null || !MesurerChambre(chambre, out Bounds murs)) return;
            var tmp = new GameObject("PB05_6_Vue") { hideFlags = HideFlags.HideAndDontSave };
            tmp.transform.position = new Vector3(murs.center.x, murs.min.y + 1.6f, murs.center.z);
            tmp.transform.rotation = Quaternion.Euler(-8f, 90f * vueCap, 0f);
            sv.AlignViewToObject(tmp.transform);
            Object.DestroyImmediate(tmp);
            vueCap = (vueCap + 1) % 4;
        }

        static void ConstruireChemin(GameObject chambre, Bounds murs, Transform r, Mesh dalle, System.Random rnd)
        {
            Transform porte = null;
            foreach (Transform t in chambre.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("SlidingDoor")) { porte = t; break; }
            if (porte == null) return;

            Vector3 c = murs.center;
            Vector3 p = porte.position - c;
            // cote du mur le plus proche de la porte
            float dx = murs.extents.x - Mathf.Abs(p.x), dz = murs.extents.z - Mathf.Abs(p.z);
            Vector3 dir, depart;
            float dispo;
            if (dx < dz) { dir = new Vector3(Mathf.Sign(p.x), 0f, 0f); depart = new Vector3(dir.x * murs.extents.x, 0f, p.z); }
            else { dir = new Vector3(0f, 0f, Mathf.Sign(p.z)); depart = new Vector3(p.x, 0f, dir.z * murs.extents.z); }
            dispo = Marge - 1.9f;

            Transform chemin = Groupe("Chemin", r);
            Vector3 lat = Vector3.Cross(Vector3.up, dir);
            int n = Mathf.Max(2, Mathf.FloorToInt(dispo / 0.62f));
            for (int i = 0; i < n; i++)
            {
                Vector3 pos = depart + dir * (0.45f + i * 0.62f) + lat * ((i % 2 == 0 ? 1f : -1f) * 0.09f);
                float e = Aleat(rnd, 0.85f, 1.05f);
                Objet("Dalle", chemin, dalle, mPierre, pos + Vector3.up * 0.012f, Quaternion.Euler(0f, Aleat(rnd, 0f, 360f), 0f), new Vector3(e, 1f, e));
            }

            // Banc en bois au bout du chemin, tourne vers la maison
            Transform banc = Groupe("Banc", chemin);
            banc.localPosition = depart + dir * (Marge - 0.9f);
            banc.localRotation = Quaternion.LookRotation(-dir, Vector3.up);
            Bloc("Assise", banc, new Vector3(0f, 0.44f, 0f), new Vector3(1.4f, 0.05f, 0.42f), mBois);
            Bloc("Dossier", banc, new Vector3(0f, 0.78f, -0.19f), new Vector3(1.4f, 0.3f, 0.04f), mBois);
            Bloc("Pied_G", banc, new Vector3(-0.6f, 0.21f, 0f), new Vector3(0.06f, 0.42f, 0.4f), mBois);
            Bloc("Pied_D", banc, new Vector3(0.6f, 0.21f, 0f), new Vector3(0.06f, 0.42f, 0.4f), mBois);
        }

        static bool MesurerChambre(GameObject chambre, out Bounds b)
        {
            b = new Bounds();
            Transform ext = chambre.transform.Find("Exterior");
            Renderer[] rs = (ext != null ? ext.gameObject : chambre).GetComponentsInChildren<Renderer>(true);
            bool ok = false;
            foreach (Renderer rd in rs)
            {
                if (!rd.name.StartsWith("Walls") && ext != null) continue;
                if (!ok) { b = rd.bounds; ok = true; } else b.Encapsulate(rd.bounds);
            }
            if (!ok)
                foreach (Renderer rd in rs) { if (!ok) { b = rd.bounds; ok = true; } else b.Encapsulate(rd.bounds); }
            return ok;
        }

        // ------------------------------------------------------------------ maillages
        // Haie : extrusion d'un profil (face interieure + dessus bossele) le long d'un rectangle a coins arrondis.
        static Mesh MeshHaie(Bounds murs)
        {
            float hx = murs.extents.x + Marge + EpaisseurHaie / 2f;
            float hz = murs.extents.z + Marge + EpaisseurHaie / 2f;
            float rc = Mathf.Min(RayonCoin, Mathf.Min(hx, hz) - 0.1f);

            var P = new List<Vector2>();
            var N = new List<Vector2>();
            void Ligne(Vector2 a, Vector2 b2, Vector2 nn)
            {
                int k = Mathf.Max(1, Mathf.CeilToInt((b2 - a).magnitude / Pas));
                for (int i = 0; i < k; i++) { P.Add(Vector2.Lerp(a, b2, (float)i / k)); N.Add(nn); }
            }
            void Arc(Vector2 c, float a0, float a1)
            {
                int k = Mathf.Max(2, Mathf.CeilToInt(rc * Mathf.Abs(a1 - a0) * Mathf.Deg2Rad / Pas));
                for (int i = 0; i < k; i++)
                {
                    float a = Mathf.Lerp(a0, a1, (float)i / k) * Mathf.Deg2Rad;
                    Vector2 nn = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    P.Add(c + nn * rc); N.Add(nn);
                }
            }
            Ligne(new Vector2(-hx + rc, -hz), new Vector2(hx - rc, -hz), Vector2.down);
            Arc(new Vector2(hx - rc, -hz + rc), -90f, 0f);
            Ligne(new Vector2(hx, -hz + rc), new Vector2(hx, hz - rc), Vector2.right);
            Arc(new Vector2(hx - rc, hz - rc), 0f, 90f);
            Ligne(new Vector2(hx - rc, hz), new Vector2(-hx + rc, hz), Vector2.up);
            Arc(new Vector2(-hx + rc, hz - rc), 90f, 180f);
            Ligne(new Vector2(-hx, hz - rc), new Vector2(-hx, -hz + rc), Vector2.left);
            Arc(new Vector2(-hx + rc, -hz + rc), 180f, 270f);

            // Profil (d = decalage vers l'exterieur depuis l'axe, y = hauteur) : du pied interieur au dessus
            float e = EpaisseurHaie / 2f, H = HauteurHaie;
            Vector2[] profil =
            {
                new Vector2(-e + 0.12f, -0.05f), new Vector2(-e - 0.04f, 0.5f), new Vector2(-e - 0.08f, 1.3f),
                new Vector2(-e - 0.02f, 2.1f), new Vector2(-e + 0.06f, 2.8f), new Vector2(-e + 0.22f, H - 0.3f),
                new Vector2(-e + 0.55f, H - 0.05f), new Vector2(0f, H + 0.05f), new Vector2(e - 0.45f, H - 0.08f),
                new Vector2(e - 0.1f, H - 0.45f),
            };
            // normales 2D du profil (vers l'interieur du jardin / le haut)
            var np = new Vector2[profil.Length];
            for (int j = 0; j < profil.Length; j++)
            {
                Vector2 t = profil[Mathf.Min(j + 1, profil.Length - 1)] - profil[Mathf.Max(j - 1, 0)];
                np[j] = new Vector2(-t.y, t.x).normalized; // rotation +90 : cote interieur/dessus
            }
            var vprof = new float[profil.Length];
            for (int j = 1; j < profil.Length; j++) vprof[j] = vprof[j - 1] + (profil[j] - profil[j - 1]).magnitude;

            int nr = P.Count + 1, nc = profil.Length;
            var verts = new Vector3[nr * nc];
            var uvs = new Vector2[nr * nc];
            float s = 0f;
            for (int i = 0; i < nr; i++)
            {
                int ii = i % P.Count;
                if (i > 0) s += (P[ii] - P[i - 1]).magnitude;
                for (int j = 0; j < nc; j++)
                {
                    Vector2 q = P[ii] + N[ii] * profil[j].x;
                    float y = profil[j].y;
                    // bosses : bruit sur la position monde (identique aux deux bouts de la boucle)
                    float b = Mathf.PerlinNoise(q.x * 0.55f + 13.1f + y * 0.35f, q.y * 0.55f + 7.3f - y * 0.3f) - 0.5f;
                    float b2 = Mathf.PerlinNoise(q.x * 1.7f + 3.3f, q.y * 1.7f + y * 1.4f + 1.9f) - 0.5f;
                    float amp = 0.45f * b + 0.14f * b2;
                    if (j == 0) amp *= 0.3f;
                    Vector2 d = np[j] * amp;
                    Vector2 qq = q + N[ii] * d.x;
                    float yy = y + d.y + (y > H - 0.6f ? 0.35f * b : 0f);
                    verts[i * nc + j] = new Vector3(qq.x, yy, qq.y);
                    uvs[i * nc + j] = new Vector2(s / 1.6f, vprof[j] / 1.6f);
                }
            }
            var tris = new List<int>();
            for (int i = 0; i < nr - 1; i++)
                for (int j = 0; j < nc - 1; j++)
                {
                    int a = i * nc + j, b = a + 1, c = a + nc, d = c + 1;
                    // face visible depuis l'interieur du jardin (sens horaire vu de face, convention Unity)
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            var m = new Mesh { name = "M_Haie" };
            m.indexFormat = verts.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.vertices = verts; m.uv = uvs; m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            // soudure des normales a la jonction de la boucle
            Vector3[] nrm = m.normals;
            for (int j = 0; j < nc; j++)
            {
                Vector3 moy = (nrm[j] + nrm[(nr - 1) * nc + j]).normalized;
                nrm[j] = moy; nrm[(nr - 1) * nc + j] = moy;
            }
            m.normals = nrm;
            m.RecalculateBounds();
            return m;
        }

        // Boule de feuillage basse resolution, aplatie a la base (pivot au sol)
        static Mesh MeshBuisson()
        {
            const int lat = 6, lon = 10;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= lat; i++)
            {
                float th = Mathf.PI * i / lat; // 0 = haut
                for (int j = 0; j <= lon; j++)
                {
                    float ph = 2f * Mathf.PI * (j % lon) / lon;
                    Vector3 dir = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    float rr = 0.5f * (1f + 0.22f * (Mathf.PerlinNoise(dir.x * 1.8f + 4f, dir.z * 1.8f + dir.y * 1.3f + 2f) - 0.5f) * 2f);
                    Vector3 p = dir * rr;
                    p.y = Mathf.Max(p.y, -0.15f) + 0.15f; // base plate posee au sol
                    p.y *= 1.3f;
                    v.Add(p); uv.Add(new Vector2(2f * j / lon, 1.2f * i / lat));
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = i * (lon + 1) + j, b = a + 1, c = a + lon + 1, d = c + 1;
                    t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
                }
            var m = new Mesh { name = "M_Buisson" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            // soudure de la couture verticale
            Vector3[] n = m.normals;
            for (int i = 0; i <= lat; i++)
            {
                int a = i * (lon + 1), b = a + lon;
                Vector3 moy = (n[a] + n[b]).normalized; n[a] = moy; n[b] = moy;
            }
            m.normals = n;
            m.RecalculateBounds();
            return m;
        }

        // Dalle de pierre : octogone irregulier plat (~45 cm)
        static Mesh MeshDalle()
        {
            const int k = 8;
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) }; var t = new List<int>();
            var rnd = new System.Random(7);
            for (int i = 0; i < k; i++)
            {
                float a = 2f * Mathf.PI * i / k;
                float rr = 0.23f * (0.85f + 0.3f * (float)rnd.NextDouble());
                v.Add(new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr));
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * rr, 0.5f + Mathf.Sin(a) * rr));
            }
            for (int i = 0; i < k; i++) { t.Add(0); t.Add(1 + (i + 1) % k); t.Add(1 + i); }
            var m = new Mesh { name = "M_Dalle" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh MeshQuad(float hx, float hz, float tuile)
        {
            var m = new Mesh { name = "M_Pelouse" };
            m.vertices = new[] { new Vector3(-hx, 0f, -hz), new Vector3(-hx, 0f, hz), new Vector3(hx, 0f, hz), new Vector3(hx, 0f, -hz) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 2f * hz / tuile), new Vector2(2f * hx / tuile, 2f * hz / tuile), new Vector2(2f * hx / tuile, 0f) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh SauverMesh(Mesh m, string nom)
        {
            string chemin = DossierModeles + "/" + nom + ".asset";
            Mesh existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (existant != null)
            {
                EditorUtility.CopySerialized(m, existant);
                EditorUtility.SetDirty(existant);
                AssetDatabase.SaveAssets();
                return existant;
            }
            m.name = nom;
            AssetDatabase.CreateAsset(m, chemin);
            AssetDatabase.SaveAssets();
            return m;
        }

        // ------------------------------------------------------------------ textures (256 px, tuilables)
        static void ChargerMateriaux()
        {
            mFeuillage = Mat("M_Jardin_Feuillage", Texture("T_Feuillage", Feuillage), Color.white);
            mHerbe = Mat("M_Jardin_Herbe", Texture("T_Herbe", Herbe), Color.white);
            mMassif = Mat("M_Jardin_Massif", Texture("T_Massif", Massif), Color.white);
            mPierre = Mat("M_Jardin_Pierre", Texture("T_Pierre", Pierre), Color.white);
            mBois = Mat("M_Jardin_Bois", null, new Color(0.45f, 0.3f, 0.18f));
        }

        const int TailleTex = 256;

        static Color[] Feuillage()
        {
            var g1 = new Bruit(8, 4, 11); var g2 = new Bruit(32, 2, 12);
            var c = new Color[TailleTex * TailleTex];
            Color sombre = new Color(0.05f, 0.14f, 0.05f), clair = new Color(0.22f, 0.42f, 0.13f), reflet = new Color(0.36f, 0.56f, 0.2f);
            for (int y = 0; y < TailleTex; y++)
                for (int x = 0; x < TailleTex; x++)
                {
                    float u = (float)x / TailleTex, v = (float)y / TailleTex;
                    float n = g1.Val(u, v), f = g2.Val(u, v);
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.75f, 0.65f * f + 0.35f * n));
                    Color col = Color.Lerp(sombre, clair, k);
                    if (f > 0.7f) col = Color.Lerp(col, reflet, Mathf.InverseLerp(0.7f, 0.85f, f));
                    c[y * TailleTex + x] = col;
                }
            return c;
        }

        static Color[] Herbe()
        {
            var g1 = new Bruit(4, 3, 21); var g2 = new Bruit(64, 1, 22);
            var c = new Color[TailleTex * TailleTex];
            Color a = new Color(0.17f, 0.32f, 0.1f), b = new Color(0.32f, 0.5f, 0.17f);
            for (int y = 0; y < TailleTex; y++)
                for (int x = 0; x < TailleTex; x++)
                {
                    float u = (float)x / TailleTex, v = (float)y / TailleTex;
                    c[y * TailleTex + x] = Color.Lerp(a, b, 0.55f * g1.Val(u, v) + 0.45f * g2.Val(u, v));
                }
            return c;
        }

        static Color[] Massif()
        {
            Color[] c = Feuillage();
            Color[] fleurs = { new Color(0.85f, 0.15f, 0.2f), new Color(0.95f, 0.8f, 0.2f), new Color(0.95f, 0.95f, 0.92f), new Color(0.6f, 0.35f, 0.85f), new Color(0.98f, 0.55f, 0.7f) };
            var rnd = new System.Random(31);
            for (int i = 0; i < 260; i++)
            {
                int cx = rnd.Next(TailleTex), cy = rnd.Next(TailleTex), rr = 2 + rnd.Next(2);
                Color f = fleurs[rnd.Next(fleurs.Length)];
                for (int dy = -rr; dy <= rr; dy++)
                    for (int dx = -rr; dx <= rr; dx++)
                    {
                        if (dx * dx + dy * dy > rr * rr) continue;
                        int x = (cx + dx + TailleTex) % TailleTex, y = (cy + dy + TailleTex) % TailleTex;
                        c[y * TailleTex + x] = Color.Lerp(f, Color.white, (dx * dx + dy * dy == 0) ? 0.3f : 0f);
                    }
            }
            return c;
        }

        static Color[] Pierre()
        {
            var g1 = new Bruit(4, 4, 41);
            var c = new Color[TailleTex * TailleTex];
            for (int y = 0; y < TailleTex; y++)
                for (int x = 0; x < TailleTex; x++)
                {
                    float k = g1.Val((float)x / TailleTex, (float)y / TailleTex);
                    c[y * TailleTex + x] = Color.Lerp(new Color(0.42f, 0.41f, 0.39f), new Color(0.66f, 0.64f, 0.6f), k);
                }
            return c;
        }

        // Bruit de valeur periodique (fbm) : la texture se repete sans couture
        class Bruit
        {
            readonly int p0, oct; readonly float[][] g;
            public Bruit(int periode, int octaves, int graine)
            {
                p0 = periode; oct = octaves; g = new float[octaves][];
                var rnd = new System.Random(graine);
                for (int o = 0; o < octaves; o++)
                {
                    int p = periode << o; g[o] = new float[p * p];
                    for (int i = 0; i < g[o].Length; i++) g[o][i] = (float)rnd.NextDouble();
                }
            }
            public float Val(float u, float v)
            {
                float s = 0f, a = 1f, tot = 0f;
                for (int o = 0; o < oct; o++)
                {
                    int p = p0 << o;
                    float x = u * p, y = v * p;
                    int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
                    float fx = x - x0, fy = y - y0;
                    fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
                    int i0 = ((x0 % p) + p) % p, i1 = (i0 + 1) % p, j0 = ((y0 % p) + p) % p, j1 = (j0 + 1) % p;
                    float[] t = g[o];
                    float v0 = Mathf.Lerp(t[j0 * p + i0], t[j0 * p + i1], fx), v1 = Mathf.Lerp(t[j1 * p + i0], t[j1 * p + i1], fx);
                    s += a * Mathf.Lerp(v0, v1, fy); tot += a; a *= 0.5f;
                }
                return s / tot;
            }
        }

        static Texture2D Texture(string nom, System.Func<Color[]> gen)
        {
            string chemin = DossierTex + "/" + nom + ".png";
            if (!File.Exists(chemin))
            {
                var tex = new Texture2D(TailleTex, TailleTex, TextureFormat.RGB24, false);
                tex.SetPixels(gen());
                tex.Apply();
                File.WriteAllBytes(chemin, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(chemin);
                var imp = (TextureImporter)AssetImporter.GetAtPath(chemin);
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;        // indispensable en VR : evite le scintillement au loin
                imp.anisoLevel = 4;
                imp.maxTextureSize = TailleTex;
                imp.textureCompression = TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        }

        static Material Mat(string nom, Texture2D tex, Color couleur)
        {
            string chemin = DossierMat + "/" + nom + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat != null) return mat;
            Shader shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null && GraphicsSettings.currentRenderPipeline != null) shader = GraphicsSettings.currentRenderPipeline.defaultShader;
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader) { name = nom };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleur); else mat.color = couleur;
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);
            if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 0f);
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, chemin);
            AssetDatabase.SaveAssets();
            return mat;
        }

        // ------------------------------------------------------------------ outils
        static bool VerifierScene(Scene scene)
        {
            if (System.Array.IndexOf(ScenesAutorisees, scene.name) >= 0) return true;
            EditorUtility.DisplayDialog("PB05.6",
                "La scene ouverte est \"" + scene.name + "\".\n\nOuvre \"" + string.Join("\" ou \"", ScenesAutorisees) +
                "\" avant de lancer cet outil : on ne touche a aucune autre scene.", "OK");
            return false;
        }

        static void CreerDossiers()
        {
            foreach (string d in new[] { DossierModeles, DossierMat, DossierTex })
            {
                string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                if (!AssetDatabase.IsValidFolder(d)) AssetDatabase.CreateFolder(parent, Path.GetFileName(d));
            }
        }

        static float Aleat(System.Random rnd, float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        static Transform Groupe(string nom, Transform parent)
        {
            GameObject g = new GameObject(nom);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        static GameObject Objet(string nom, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 taille)
        {
            GameObject g = new GameObject(nom);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localRotation = rot; g.transform.localScale = taille;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        static void Bloc(string nom, Transform parent, Vector3 pos, Vector3 taille, Material mat)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = nom;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = taille;
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
#endif
