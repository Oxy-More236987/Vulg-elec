using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[System.Serializable]
public sealed class RetourInteraction
{
    [Range(0, 1)] public float volume = .22f;
    [Range(100, 1000)] public float frequence = 430;
    [Range(.03f, .22f)] public float duree = .095f;
    public AudioClip clic, validation, refus;
    [Range(0, 1)] public float vibration = .18f;
    [Range(.01f, .15f)] public float dureeVibration = .045f;
    [Min(.1f)] public float delaiRefus = 1.2f;
    readonly AudioClip[] sons = new AudioClip[3];
    AudioSource sortie;
    float prochainRefus;

    public void Jouer(Component objet, InteractorHandedness main, int type = 0)
    {
        if (type == 2)
        {
            if (Time.time < prochainRefus) return;
            prochainRefus = Time.time + delaiRefus;
        }
        else if (vibration > 0 && (main == InteractorHandedness.Left || main == InteractorHandedness.Right))
        {
            var appareil = InputDevices.GetDeviceAtXRNode(main == InteractorHandedness.Left ? XRNode.LeftHand : XRNode.RightHand);
            if (appareil.isValid && appareil.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse && caps.numChannels > 0)
                appareil.SendHapticImpulse(0, vibration, dureeVibration);
        }
        if (volume <= 0) return;
        if (!sortie)
        {
            sortie = objet.gameObject.AddComponent<AudioSource>();
            sortie.playOnAwake = false;
            sortie.spatialBlend = 1;
            sortie.minDistance = .45f;
            sortie.dopplerLevel = 0;
        }
        var son = type == 0 ? clic : type == 1 ? validation : refus;
        if (!son)
        {
            if (!sons[type]) sons[type] = Generer(type);
            son = sons[type];
        }
        sortie.PlayOneShot(son, volume);
    }

    AudioClip Generer(int type)
    {
        const int taux = 24000;
        float[] donnees = new float[Mathf.Max(2, Mathf.RoundToInt(taux * duree))];
        float f = frequence * (type == 2 ? .46f : 1);
        for (int i = 0; i < donnees.Length; i++)
        {
            float t = (float)i / taux, u = (float)i / (donnees.Length - 1);
            float phase = 2 * Mathf.PI * f * t;
            float enveloppe = Mathf.Min(1, t * 850) * (1 - u) * Mathf.Exp(-u * (type == 0 ? 8 : 3));
            donnees[i] = enveloppe * (.58f * Mathf.Sin(phase) + .32f * Mathf.Sin(phase * (type == 0 ? 3.17f : 1.5f)));
        }
        var clip = AudioClip.Create("Interaction", donnees.Length, 1, taux, false);
        clip.SetData(donnees, 0);
        return clip;
    }

    public void Liberer()
    {
        foreach (var clip in sons) if (clip) Object.Destroy(clip);
    }
}
