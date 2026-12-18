using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace VulgElec.Commun
{
    /// <summary>Une replique d'Alex : sous-titre, voix optionnelle, duree de lecture si pas de voix.</summary>
    [Serializable]
    [MovedFrom(true, sourceNamespace: "VulgElec.Phase1", sourceAssembly: "VulgElec.Phase1.Core", sourceClassName: "Replique")]
    public class Replique
    {
        [TextArea(1, 3)] public string texte;
        [Tooltip("Voix optionnelle. Sans voix, le sous-titre reste affiche pendant la duree ci-dessous.")]
        public AudioClip voix;
        [Tooltip("Duree d'affichage sans voix (secondes). 0 = duree calculee selon la longueur du texte.")]
        [Min(0f)] public float duree;
        [Tooltip("Texte lu par la voix de synthese s'il differe du sous-titre (prononciation : « J1 » -> « jour un »). Vide = le sous-titre.")]
        [TextArea(1, 3)] public string textePrononce;

        /// <summary>Texte envoye a la synthese vocale.</summary>
        public string TexteParle => string.IsNullOrWhiteSpace(textePrononce) ? texte : textePrononce;

        public Replique() { }
        public Replique(string texte, float duree = 0f)
        {
            this.texte = texte;
            this.duree = duree;
        }

        public bool EstVide => string.IsNullOrWhiteSpace(texte) && voix == null;
    }
}
