using System;
using UnityEngine;

/// <summary>
/// Short step forward of each basic punch, so the fist touches the enemy it is about to hit. Authored on
/// <see cref="WeaponScript"/> and only read by the Manopla. It never changes who is hit, the damage or the cadence.
/// </summary>
[Serializable]
public sealed class BasicStepSettings
{
    [Serializable]
    public struct Punch
    {
        [Tooltip("Até onde a ponta do punho chega à frente de Dante no contato, em metros. Mude só se o clipe mudar.")]
        [Min(0f)] public float fistReach;
        [Tooltip("Passo máximo deste golpe, em metros. Se nem com ele o punho encosta, não há passo. 0 desliga só este golpe.")]
        [Range(0f, 1f)] public float maxStep;
        public Punch(float fistReach, float maxStep) { this.fistReach = fistReach; this.maxStep = maxStep; }
    }

    [Tooltip("Liga ou desliga o passo de todos os golpes básicos.")]
    public bool enabled;
    [Tooltip("Metade da largura do corredor à frente onde um inimigo conta como alvo do soco, em metros.")]
    [Min(.05f)] public float corridor = .4f;
    [Tooltip("Na ordem do combo: jab, cruzado, uppercut.")]
    public Punch[] punches = { new Punch(1.257f, .35f), new Punch(1.341f, .3f), new Punch(1.051f, .55f) };

    /// <summary>Metres to walk so that the fist touches a surface <paramref name="surface"/> metres ahead; 0 when it already does or cannot.</summary>
    public float Distance(int punch, float surface)
    {
        if (!enabled || punches == null || punch < 0 || punch >= punches.Length) return 0f;
        float missing = surface - punches[punch].fistReach;
        return missing > 0f && missing <= punches[punch].maxStep ? missing : 0f;
    }
}
