using System;
using UnityEngine;

/// <summary>
/// Charged finisher of a Manopla skill (today the Sequência): quick blows, a visible charge and one heavy blow. Area,
/// posture and reaction stay in the blow, and the pose of the charge is in its clip. Authored on
/// <see cref="BreakerGauntletAbility"/> over its plain rhythm, which stays in the ability's own steps and profile
/// because the cards that replace the rhythm still use it.
/// </summary>
[Serializable]
public sealed class GauntletFinisherSettings
{
    public bool enabled;

    [Header("Ritmo (s desde o início)")]
    [Tooltip("Instante do dano de cada golpe, na ordem dos golpes. O último é o finalizador.")]
    public float[] contacts = Array.Empty<float>();
    [Tooltip("Começo da carga. Daqui em diante o dash cancela, e o finalizador se perde.")]
    [Min(0f)] public float chargeStart;
    [Tooltip("Duração da habilidade inteira.")]
    [Min(0f)] public float duration;
    [Tooltip("Quando outra habilidade já pode cancelar a recuperação.")]
    [Min(0f)] public float skillCancel;

    [Header("Golpes")]
    [Tooltip("Dano de cada golpe, em multiplicador da arma.")]
    public float[] damage = Array.Empty<float>();
    [Range(0f, 1f)] public float finalHitStop = .12f;

    internal GauntletFinisherSettings Copy()
    {
        var copy = (GauntletFinisherSettings)MemberwiseClone();
        copy.contacts = (float[])contacts?.Clone(); copy.damage = (float[])damage?.Clone();
        return copy;
    }

    internal float Impact => contacts[contacts.Length - 1];
    internal float ChargeAt(float elapsed) => Mathf.Clamp01((elapsed - chargeStart) / Mathf.Max(.0001f, Impact - chargeStart));

    internal bool Fits(int blows)
    {
        if (!enabled || contacts == null || damage == null || blows < 1 || contacts.Length != blows || damage.Length != blows) return false;
        float before = 0f;
        for (int i = 0; i < blows; i++)
        {
            if (!Finite(contacts[i]) || contacts[i] <= before || !Finite(damage[i])) return false;
            if (i == blows - 1 && !(chargeStart >= before && chargeStart < contacts[i])) return false;
            before = contacts[i];
        }
        return Finite(chargeStart) && Finite(duration) && duration > before && Finite(skillCancel) && skillCancel >= before && skillCancel <= duration
            && Finite(finalHitStop) && finalHitStop <= 1f;
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
}
