using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Voix du parcours du réseau (phase 2), avec le même outil que la voix d'Alex (Tools/VoixAlex) :
///  1. menu « exporter » : écrit Tools/VoixAlex/repliques-parcours.json (textes + réglages de voix de la phase 1) ;
///  2. dans un terminal :  cd Tools/VoixAlex
///                         node generer-voix.mjs --manifeste repliques-parcours.json --etat etat-parcours.json
///  3. menu « relier » : chaque Assets/Parcours/Voix/Parcours_&lt;id&gt;.mp3 est relié à sa réplique.
/// </summary>
public static class ParcoursVoix
{
    private const string CheminRepliques = "Assets/Parcours/Parcours_Repliques.asset";
    private const string DossierVoix = "Assets/Parcours/Voix";
    private const string Prefixe = "Parcours_";
    private const string CheminManifeste = "Tools/VoixAlex/repliques-parcours.json";
    private const string CheminReglages = "ProjectSettings/Phase1VoixAlex.asset";

    [MenuItem("Vulg'elec/Parcours réseau/Voix : exporter les répliques pour le script")]
    public static void Exporter()
    {
        var repliques = AssetDatabase.LoadAssetAtPath<ParcoursRepliques>(CheminRepliques);
        if (repliques == null)
        {
            Debug.LogError("[Voix du parcours] " + CheminRepliques + " introuvable.");
            return;
        }

        string reglages = File.Exists(CheminReglages) ? File.ReadAllText(CheminReglages) : "";
        string voiceId = Lire(reglages, "voiceId", "");
        string modele = Lire(reglages, "modele", "eleven_multilingual_v2");
        string stabilite = Lire(reglages, "stabilite", "0.5");
        string similarite = Lire(reglages, "similarite", "0.8");
        string style = Lire(reglages, "style", "0.1");
        string vitesse = Lire(reglages, "vitesse", "0.95");

        var json = new StringBuilder();
        json.Append("{\n  \"dossier\": \"").Append(DossierVoix).Append("\",\n");
        json.Append("  \"prefixe\": \"").Append(Prefixe).Append("\",\n");
        json.Append("  \"reglages\": { \"voiceId\": \"").Append(Echapper(voiceId)).Append("\", \"modele\": \"").Append(Echapper(modele))
            .Append("\", \"format\": \"mp3_44100_128\", \"stabilite\": ").Append(stabilite).Append(", \"similarite\": ").Append(similarite)
            .Append(", \"style\": ").Append(style).Append(", \"vitesse\": ").Append(vitesse).Append(" },\n");
        json.Append("  \"repliques\": [\n");

        int n = 0;
        foreach (LigneParcours ligne in repliques.lignes)
        {
            if (ligne == null || string.IsNullOrWhiteSpace(ligne.id) || ligne.replique == null)
                continue;

            string texte = ligne.replique.TexteParle;
            if (string.IsNullOrWhiteSpace(texte))
                continue;

            string empreinte = Empreinte(texte + "|" + voiceId + "|" + modele + "|" + stabilite + "|" + similarite + "|" + style + "|" + vitesse);
            if (n > 0) json.Append(",\n");
            json.Append("    { \"id\": \"").Append(Echapper(ligne.id)).Append("\", \"empreinte\": \"").Append(empreinte)
                .Append("\", \"texte\": \"").Append(Echapper(texte)).Append("\" }");
            n++;
        }

        json.Append("\n  ]\n}\n");
        File.WriteAllText(CheminManifeste, json.ToString(), new UTF8Encoding(false));
        Debug.Log("[Voix du parcours] " + n + " répliques exportées dans " + CheminManifeste +
                  ". Génère-les avec : node generer-voix.mjs --manifeste repliques-parcours.json --etat etat-parcours.json");
    }

    [MenuItem("Vulg'elec/Parcours réseau/Voix : relier les fichiers générés")]
    public static void Relier()
    {
        var repliques = AssetDatabase.LoadAssetAtPath<ParcoursRepliques>(CheminRepliques);
        if (repliques == null)
            return;

        int relies = 0, manquants = 0;
        foreach (LigneParcours ligne in repliques.lignes)
        {
            if (ligne == null || ligne.replique == null)
                continue;

            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(DossierVoix + "/" + Prefixe + ligne.id + ".mp3");
            if (clip == null)
            {
                manquants++;
                continue;
            }

            ligne.replique.voix = clip;
            relies++;
        }

        EditorUtility.SetDirty(repliques);
        AssetDatabase.SaveAssets();
        Debug.Log("[Voix du parcours] " + relies + " voix reliées, " + manquants + " sans voix (sous-titre seul).");
    }

    private static string Lire(string yaml, string cle, string defaut)
    {
        Match m = Regex.Match(yaml, @"^\s*" + cle + @":\s*(.*)$", RegexOptions.Multiline);
        string v = m.Success ? m.Groups[1].Value.Trim() : "";
        return string.IsNullOrEmpty(v) ? defaut : v;
    }

    private static string Echapper(string s)
    {
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
    }

    private static string Empreinte(string s)
    {
        using (var md5 = MD5.Create())
        {
            byte[] h = md5.ComputeHash(Encoding.UTF8.GetBytes(s));
            var sb = new StringBuilder();
            for (int i = 0; i < 8; i++)
                sb.Append(h[i].ToString("X2"));
            return sb.ToString();
        }
    }
}
