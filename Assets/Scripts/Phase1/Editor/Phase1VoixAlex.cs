#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace VulgElec.Phase1.EditorTools
{
    /// <summary>
    /// Voix d'Alex pre-generee (ElevenLabs) : chaque replique de Phase1_Repliques devient un petit clip audio
    /// rangé dans Assets/Phase1/Voix et assigne a son champ « voix ». Rien n'est synthetise sur le casque :
    /// le Quest 2 ne fait que decoder un clip Vorbis mono, comme n'importe quel son.
    /// La cle d'API reste sur ce poste (EditorPrefs ou variable ELEVENLABS_API_KEY), jamais dans le depot.
    /// Menu : Vulg'elec > Phase 1 > Voix d'Alex.
    /// </summary>
    public class Phase1VoixAlex : EditorWindow
    {
        public const string DossierVoix = "Assets/Phase1/Voix";
        const string CheminRepliques = "Assets/Phase1/Reglages/Phase1_Repliques.asset";
        const string CleApiPrefs = "VulgElec.Phase1.ElevenLabsApiKey";
        const string Api = "https://api.elevenlabs.io/v1";
        const string FormatSortie = "wav_24000"; // WAV avec en-tete, 24 kHz : largement suffisant pour la voix

        public enum EtatVoix { Manquante, Obsolete, AJour }

        /// <summary>Une replique a doubler, reperee par son chemin dans l'asset (ex. accueil.Array.data[0]).</summary>
        public class Ligne
        {
            public string chemin, id, texte, precedent, suivant;
            public AudioClip clip;
            public EtatVoix Etat;
        }

        [Serializable] class ListeVoix { public VoixApi[] voices; }
        [Serializable] class VoixApi { public string voice_id, name, preview_url, category; public Libelles labels; }
        [Serializable] class Libelles { public string gender, age, accent, language, description, use_case; }

        Phase1Dialogue dialogue;
        List<Ligne> lignes = new List<Ligne>();
        VoixApi[] voixCompte;
        Vector2 defilement;
        bool occupe;
        string message;
        bool annuler;

        [MenuItem("Vulg'elec/Phase 1/Voix d'Alex")]
        static void Ouvrir() => GetWindow<Phase1VoixAlex>("Voix d'Alex");

        void OnEnable() => Recharger();

        static string CleApi
        {
            get
            {
                string k = EditorPrefs.GetString(CleApiPrefs, "");
                return string.IsNullOrWhiteSpace(k) ? Environment.GetEnvironmentVariable("ELEVENLABS_API_KEY") ?? "" : k;
            }
        }

        void Recharger()
        {
            dialogue = AssetDatabase.LoadAssetAtPath<Phase1Dialogue>(CheminRepliques);
            lignes = dialogue != null ? Lister(dialogue) : new List<Ligne>();
            var r = Phase1VoixReglages.instance;
            foreach (Ligne l in lignes) l.Etat = EtatDe(l, r);
        }

        // ================================================================== interface

        void OnGUI()
        {
            var r = Phase1VoixReglages.instance;
            if (dialogue == null)
            {
                EditorGUILayout.HelpBox($"Introuvable : {CheminRepliques}. Lance d'abord « Integrer la phase 1 dans la scene ».", MessageType.Error);
                return;
            }

            EditorGUILayout.LabelField("Compte ElevenLabs", EditorStyles.boldLabel);
            string cle = EditorGUILayout.PasswordField(new GUIContent("Cle d'API", "Enregistree sur ce poste uniquement (EditorPrefs). Variable ELEVENLABS_API_KEY acceptee."), EditorPrefs.GetString(CleApiPrefs, ""));
            if (GUI.changed) EditorPrefs.SetString(CleApiPrefs, cle.Trim());

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Voix (partagee avec l'equipe : ProjectSettings/Phase1VoixAlex.asset)", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            using (new EditorGUILayout.HorizontalScope())
            {
                r.voiceId = EditorGUILayout.TextField("Voice ID", r.voiceId);
                using (new EditorGUI.DisabledScope(occupe || string.IsNullOrEmpty(CleApi)))
                    if (GUILayout.Button("Voix du compte", GUILayout.Width(110))) _ = ChargerVoix();
            }
            if (voixCompte != null && voixCompte.Length > 0)
            {
                string[] noms = voixCompte.Select(Decrire).ToArray();
                int i = Array.FindIndex(voixCompte, v => v.voice_id == r.voiceId);
                int j = EditorGUILayout.Popup("Choisir", i, noms);
                if (j != i && j >= 0) { r.voiceId = voixCompte[j].voice_id; r.nomVoix = voixCompte[j].name; }
                if (j >= 0 && !string.IsNullOrEmpty(voixCompte[j].preview_url) && GUILayout.Button("Ecouter l'apercu officiel (navigateur)"))
                    Application.OpenURL(voixCompte[j].preview_url);
            }
            r.modele = EditorGUILayout.TextField(new GUIContent("Modele", "eleven_multilingual_v2 : le plus stable pour une voix narrative en francais. eleven_v3 : plus expressif."), r.modele);
            r.stabilite = EditorGUILayout.Slider(new GUIContent("Stabilite", "Plus haut = plus regulier d'une replique a l'autre ; plus bas = plus vivant."), r.stabilite, 0f, 1f);
            r.similarite = EditorGUILayout.Slider("Fidelite a la voix", r.similarite, 0f, 1f);
            r.style = EditorGUILayout.Slider(new GUIContent("Style", "Exageration du ton. Garder bas pour rester clair."), r.style, 0f, 1f);
            r.vitesse = EditorGUILayout.Slider(new GUIContent("Vitesse", "Un peu sous 1 pour des collegiens qui decouvrent le sujet."), r.vitesse, 0.7f, 1.2f);
            if (EditorGUI.EndChangeCheck())
            {
                r.Enregistrer();
                foreach (Ligne l in lignes) l.Etat = EtatDe(l, r);
            }

            EditorGUILayout.Space();
            int manquantes = lignes.Count(l => l.Etat != EtatVoix.AJour);
            int caracteres = lignes.Where(l => l.Etat != EtatVoix.AJour).Sum(l => l.texte.Length);
            EditorGUILayout.LabelField($"{lignes.Count} repliques, {lignes.Count - manquantes} a jour, {manquantes} a generer ({caracteres} caracteres ≈ credits).");

            bool pret = !occupe && !string.IsNullOrEmpty(CleApi) && !string.IsNullOrEmpty(r.voiceId);
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(!pret))
            {
                if (GUILayout.Button("Essai (1re replique, hors projet)")) _ = Essayer();
                using (new EditorGUI.DisabledScope(manquantes == 0))
                    if (GUILayout.Button($"Generer les {manquantes} voix manquantes ou obsoletes")) _ = GenererTout();
            }
            if (occupe && GUILayout.Button("Arreter apres la replique en cours")) annuler = true;
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);

            EditorGUILayout.Space();
            defilement = EditorGUILayout.BeginScrollView(defilement);
            foreach (Ligne l in lignes)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string pastille = l.Etat == EtatVoix.AJour ? "OK" : l.Etat == EtatVoix.Obsolete ? "Obsolete" : "Manquante";
                    GUILayout.Label(pastille, GUILayout.Width(70));
                    GUILayout.Label(l.texte, EditorStyles.wordWrappedMiniLabel);
                    using (new EditorGUI.DisabledScope(!pret))
                        if (GUILayout.Button("Generer", GUILayout.Width(65))) _ = GenererListe(new List<Ligne> { l });
                    using (new EditorGUI.DisabledScope(l.clip == null))
                        if (GUILayout.Button("Voir", GUILayout.Width(40))) EditorGUIUtility.PingObject(l.clip);
                }
            }
            EditorGUILayout.EndScrollView();
        }

        static string Decrire(VoixApi v)
        {
            Libelles l = v.labels ?? new Libelles();
            string details = string.Join(", ", new[] { l.gender, l.age, l.accent, l.language, l.description }.Where(s => !string.IsNullOrEmpty(s)));
            return details.Length > 0 ? $"{v.name}  ({details})" : v.name;
        }

        // ================================================================== repliques

        /// <summary>Toutes les repliques non vides de l'asset, avec un identifiant stable tire de leur chemin.</summary>
        public static List<Ligne> Lister(Phase1Dialogue dialogue)
        {
            var resultat = new List<Ligne>();
            var so = new SerializedObject(dialogue);
            SerializedProperty p = so.GetIterator();
            bool entrer = true;
            while (p.Next(entrer))
            {
                entrer = true;
                // Unity 6 donne aussi le type « Replique » a la liste elle-meme : seuls les elements comptent.
                if (p.propertyType != SerializedPropertyType.Generic || p.isArray || p.type != nameof(Replique)) continue;
                entrer = false; // pas besoin de descendre dans les champs d'une replique
                string texte = p.FindPropertyRelative(nameof(Replique.textePrononce)).stringValue;
                if (string.IsNullOrWhiteSpace(texte)) texte = p.FindPropertyRelative(nameof(Replique.texte)).stringValue;
                if (string.IsNullOrWhiteSpace(texte)) continue;
                resultat.Add(new Ligne
                {
                    chemin = p.propertyPath,
                    id = Identifiant(p.propertyPath),
                    texte = texte.Trim(),
                    clip = p.FindPropertyRelative(nameof(Replique.voix)).objectReferenceValue as AudioClip,
                });
            }
            // Contexte pour une intonation continue entre les repliques d'une meme liste (accueil, conclusion...).
            for (int i = 0; i < resultat.Count; i++)
            {
                string liste = Liste(resultat[i].chemin);
                if (liste == null) continue;
                if (i > 0 && Liste(resultat[i - 1].chemin) == liste) resultat[i].precedent = resultat[i - 1].texte;
                if (i + 1 < resultat.Count && Liste(resultat[i + 1].chemin) == liste) resultat[i].suivant = resultat[i + 1].texte;
            }
            return resultat;
        }

        static string Liste(string chemin)
        {
            int k = chemin.IndexOf(".Array.data[", StringComparison.Ordinal);
            return k > 0 && chemin.EndsWith("]") ? chemin.Substring(0, k) : null;
        }

        /// <summary>« explications.Array.data[2].replique » -> « explications_2_replique ».</summary>
        public static string Identifiant(string chemin) =>
            chemin.Replace(".Array.data[", "_").Replace("]", "").Replace('.', '_');

        static string CheminClip(Ligne l) => $"{DossierVoix}/Alex_{l.id}.wav";

        /// <summary>Empreinte du texte et des reglages : un clip dont l'empreinte differe est obsolete.</summary>
        static string Empreinte(string texte, Phase1VoixReglages r)
        {
            string s = string.Join("|", texte, r.voiceId, r.modele, r.stabilite.ToString("0.00"), r.similarite.ToString("0.00"), r.style.ToString("0.00"), r.vitesse.ToString("0.00"));
            using var sha = SHA1.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").Substring(0, 16);
        }

        static EtatVoix EtatDe(Ligne l, Phase1VoixReglages r)
        {
            if (l.clip == null) return EtatVoix.Manquante;
            var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(l.clip));
            return imp != null && imp.userData == Empreinte(l.texte, r) ? EtatVoix.AJour : EtatVoix.Obsolete;
        }

        // ================================================================== generation

        async Task Essayer()
        {
            Ligne l = lignes.FirstOrDefault();
            if (l == null) return;
            occupe = true;
            try
            {
                byte[] wav = await Synthetiser(l, Phase1VoixReglages.instance);
                string chemin = Path.GetFullPath("Temp/VoixAlex_Essai.wav");
                File.WriteAllBytes(chemin, wav);
                message = $"Essai : « {l.texte} ». Ouvert dans le lecteur du systeme.";
                EditorUtility.OpenWithDefaultApp(chemin);
            }
            catch (Exception e) { message = e.Message; }
            finally { occupe = false; Repaint(); }
        }

        Task GenererTout() => GenererListe(lignes.Where(l => l.Etat != EtatVoix.AJour).ToList());

        async Task GenererListe(List<Ligne> aFaire)
        {
            if (aFaire.Count == 0) return;
            int caracteres = aFaire.Sum(l => l.texte.Length);
            if (aFaire.Count > 1 && !EditorUtility.DisplayDialog("Voix d'Alex",
                    $"Generer {aFaire.Count} repliques ({caracteres} caracteres, a deduire des credits ElevenLabs) ?", "Generer", "Annuler"))
                return;

            occupe = true;
            annuler = false;
            var r = Phase1VoixReglages.instance;
            Directory.CreateDirectory(DossierVoix);
            int faites = 0;
            try
            {
                foreach (Ligne l in aFaire)
                {
                    if (annuler) break;
                    message = $"Generation {faites + 1}/{aFaire.Count} : {l.texte}";
                    Repaint();
                    byte[] wav = await Synthetiser(l, r);
                    string chemin = CheminClip(l);
                    File.WriteAllBytes(chemin, wav);
                    AssetDatabase.ImportAsset(chemin, ImportAssetOptions.ForceUpdate); // reglages Quest : Phase1VoixImport
                    var imp = AssetImporter.GetAtPath(chemin);
                    imp.userData = Empreinte(l.texte, r);
                    imp.SaveAndReimport();
                    Assigner(l, AssetDatabase.LoadAssetAtPath<AudioClip>(chemin));
                    faites++;
                }
                message = $"{faites} voix generee(s) et assignee(s)." + (annuler ? " Arret demande." : "");
            }
            catch (Exception e)
            {
                message = $"Arret apres {faites} voix : {e.Message}";
                Debug.LogError("[Voix d'Alex] " + e.Message);
            }
            finally
            {
                AssetDatabase.SaveAssets();
                occupe = false;
                Recharger();
                Repaint();
            }
        }

        void Assigner(Ligne l, AudioClip clip)
        {
            var so = new SerializedObject(dialogue);
            so.FindProperty(l.chemin).FindPropertyRelative(nameof(Replique.voix)).objectReferenceValue = clip;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dialogue);
            l.clip = clip;
        }

        static async Task<byte[]> Synthetiser(Ligne l, Phase1VoixReglages r)
        {
            var json = new StringBuilder("{");
            json.Append("\"text\":").Append(Json(l.texte));
            json.Append(",\"model_id\":").Append(Json(r.modele));
            if (!string.IsNullOrEmpty(l.precedent)) json.Append(",\"previous_text\":").Append(Json(l.precedent));
            if (!string.IsNullOrEmpty(l.suivant)) json.Append(",\"next_text\":").Append(Json(l.suivant));
            json.Append(",\"voice_settings\":{")
                .Append("\"stability\":").Append(Nombre(r.stabilite))
                .Append(",\"similarity_boost\":").Append(Nombre(r.similarite))
                .Append(",\"style\":").Append(Nombre(r.style))
                .Append(",\"speed\":").Append(Nombre(r.vitesse))
                .Append(",\"use_speaker_boost\":true}}");

            using var req = new UnityWebRequest($"{Api}/text-to-speech/{UnityWebRequest.EscapeURL(r.voiceId)}?output_format={FormatSortie}", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json.ToString()));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("xi-api-key", CleApi);
            req.timeout = 90;
            await Envoyer(req);
            if (req.result != UnityWebRequest.Result.Success)
                throw new Exception($"ElevenLabs {req.responseCode} : {req.downloadHandler?.text ?? req.error}");
            byte[] donnees = req.downloadHandler.data;
            if (donnees == null || donnees.Length < 44 || Encoding.ASCII.GetString(donnees, 0, 4) != "RIFF")
                throw new Exception("Reponse inattendue (pas un fichier WAV).");
            return donnees;
        }

        async Task ChargerVoix()
        {
            occupe = true;
            try
            {
                using var req = UnityWebRequest.Get($"{Api}/voices");
                req.SetRequestHeader("xi-api-key", CleApi);
                await Envoyer(req);
                if (req.result != UnityWebRequest.Result.Success)
                    throw new Exception($"ElevenLabs {req.responseCode} : {req.downloadHandler?.text ?? req.error}");
                voixCompte = JsonUtility.FromJson<ListeVoix>(req.downloadHandler.text).voices ?? Array.Empty<VoixApi>();
                message = $"{voixCompte.Length} voix dans le compte. Pour une autre voix, ajoute-la depuis la Voice Library du site puis recharge.";
            }
            catch (Exception e) { message = e.Message; }
            finally { occupe = false; Repaint(); }
        }

        static async Task Envoyer(UnityWebRequest req)
        {
            UnityWebRequestAsyncOperation op = req.SendWebRequest();
            while (!op.isDone) await Task.Delay(50);
        }

        static string Nombre(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        static string Json(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                        else b.Append(c);
                        break;
                }
            }
            return b.Append('"').ToString();
        }
    }

    /// <summary>Reglages de la voix, communs a l'equipe (pas de secret ici : la cle d'API n'y est pas).</summary>
    [FilePath("ProjectSettings/Phase1VoixAlex.asset", FilePathAttribute.Location.ProjectFolder)]
    public class Phase1VoixReglages : ScriptableSingleton<Phase1VoixReglages>
    {
        public string voiceId = "";
        public string nomVoix = "";
        public string modele = "eleven_multilingual_v2";
        public float stabilite = 0.5f;
        public float similarite = 0.8f;
        public float style = 0.1f;
        public float vitesse = 0.95f;

        public void Enregistrer() => Save(true);
    }

    /// <summary>
    /// Import des voix pour le Quest 2 : mono, Vorbis, decompresse a la lecture (une seule voix a la fois,
    /// cout CPU negligeable) au lieu d'etre stocke decompresse en memoire. ~1,5 Mo pour 5 min de voix.
    /// </summary>
    public class Phase1VoixImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Phase1VoixAlex.DossierVoix + "/", StringComparison.Ordinal)) return;
            var imp = (AudioImporter)assetImporter;
            imp.forceToMono = true;
            imp.loadInBackground = true;
            imp.ambisonic = false;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.45f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.preloadAudioData = true; // clips courts : pas d'attente au premier mot
            imp.defaultSampleSettings = s;
            imp.ClearSampleSettingOverride("Android");
        }
    }
}
#endif
