using System;
using System.Collections.Generic;
using UnityEngine;
using VulgElec.Phase1;

/// <summary>Une réplique du parcours, retrouvée par son identifiant (ex. « p1_intro_0 », « metier_14 »).</summary>
[Serializable]
public class LigneParcours
{
    public string id;
    public Replique replique = new Replique();
}

/// <summary>
/// Tous les textes du parcours du réseau (phase 2) : narrateur, réactions aux câbles et métiers.
/// Même format que la phase 1 : sous-titre + voix optionnelle (sans voix, durée calculée).
/// Convention d'identifiants :
///   intro_N, bilan_N                       narrateur, début et fin du parcours
///   pX_intro_N, pX_securite_N              mise en situation du poste X
///   pX_erreur_THT|HTA|BT_N                 mauvais câble choisi (selon le câble branché)
///   pX_explication_N                       explication après la première erreur
///   pX_reussite1_N, pX_reussite2_N         bon câble du premier coup / après une erreur
///   pX_conclusion_N                        découverte de l'étape, avant la téléportation
///   metier_N                               réplique du PNJ du métier N
/// </summary>
[CreateAssetMenu(menuName = "Vulg'elec/Parcours réseau/Répliques", fileName = "Parcours_Repliques")]
public class ParcoursRepliques : ScriptableObject
{
    public List<LigneParcours> lignes = new List<LigneParcours>();

    public Replique Trouver(string id)
    {
        foreach (LigneParcours ligne in lignes)
        {
            if (ligne != null && ligne.id == id)
                return ligne.replique;
        }

        return null;
    }

    /// <summary>La réplique « id » si elle existe, sinon la suite id_0, id_1, ...</summary>
    public List<Replique> TrouverSuite(string id)
    {
        var suite = new List<Replique>();
        Replique seule = Trouver(id);

        if (seule != null)
        {
            suite.Add(seule);
            return suite;
        }

        for (int i = 0; ; i++)
        {
            Replique r = Trouver(id + "_" + i);
            if (r == null)
                break;
            suite.Add(r);
        }

        return suite;
    }
}
