using System;
using UnityEngine;

/// <summary>
/// Numbers of the single-punch Asura, authored on <see cref="BreakerGauntletAbility"/>. The first fist (damage,
/// posture, throw) is the ability's own hit step. While <see cref="enabled"/> is off the ability keeps the old
/// burst format, which the Asura Form review scene still uses.
/// </summary>
[Serializable]
public sealed class AsuraVolleySettings
{
    public bool enabled;

    [Header("Tempos do Asura (s desde o início)")]
    [Min(0f)] public float lockStart = .25f;
    [Min(0f)] public float lockEnd = .55f;
    [Min(.01f)] public float impact = .7f;
    [Min(.01f)] public float duration = .95f;
    [Tooltip("Pausa do soco único e da última salva do Cadenciado.")]
    [Range(0f, 1f)] public float hitStop = .14f;

    [Header("Salvas 2 e 3 do Asura Cadenciado (s)")]
    [Min(0f)] public float salvoLockEnd = .09f;
    [Min(.01f)] public float salvoImpact = .12f;
    [Min(.01f)] public float salvoDuration = .4f;
    [Tooltip("Pausa das duas primeiras salvas.")]
    [Range(0f, 1f)] public float salvoHitStop = .07f;

    [Header("Pose (o instante do soco no clipe é o 'contact' em Poses)")]
    [Tooltip("Segundos até o braço chegar armado.")]
    [Min(0f)] public float poseWindUp = .25f;
    [Tooltip("Fração do clipe com o braço armado, mantida enquanto tudo segura.")]
    [Range(0f, .95f)] public float poseHold = .307f;
    [Tooltip("Segundos do braço armado até o impacto.")]
    [Min(.01f)] public float poseRelease = .06f;

    [Header("Pose das salvas 2 e 3 do Cadenciado")]
    [Tooltip("Segundos até o braço chegar armado.")]
    [Min(0f)] public float salvoPoseWindUp = .04f;
    [Tooltip("Braço armado, em fração do caminho até o contato: 0 é o começo do clipe, 1 é o soco.")]
    [Range(0f, .95f)] public float salvoPoseHold = .46f;
    [Tooltip("Segundos do braço armado até o impacto.")]
    [Min(.01f)] public float salvoPoseRelease = .07f;

    [Header("Trava")]
    [Tooltip("Raio no chão, em metros.")]
    [Min(.1f)] public float range = 6f;
    [Tooltip("Altura do peito usada na linha livre.")]
    [Min(0f)] public float chestHeight = 1.1f;
    [Min(1)] public int minFists = 8;
    [Min(1)] public int maxFists = 16;
    [Tooltip("Tempo máximo que um inimigo comum fica preso.")]
    [Range(0f, 1f)] public float maxHold = .45f;
    [Tooltip("Giro de Dante, em graus por segundo.")]
    [Min(0f)] public float turnSpeed = 540f;

    [Header("Punhos extras no mesmo alvo")]
    [Min(0f)] public float extraFistMultiplier = .6f;
    [Min(0f)] public float extraFistStance = 13f;

    [Header("Proteção")]
    [Range(.1f, 1f)] public float damageTaken = .15f;

    [Header("Bis do Asura")]
    [Min(.01f)] public float echoDelay = .3f;
    [Min(0f)] public float echoMultiplier = 2.48f;
    [Min(0f)] public float echoStance = 8f;
    [Min(1)] public int echoMaxTargets = 8;

    [Header("Timing Perfeito")]
    [Min(0f)] public float rhythmRadius = 3f;
    [Tooltip("Fração do primeiro punho da salva.")]
    [Min(0f)] public float rhythmFraction = .4f;

    [Header("Punho Colossal")]
    [Min(0f)] public float colossalMultiplier = 5.7f;
    [Min(0f)] public float colossalStance = 18f;

    [Header("Onda de choque (valor fixo, fora do dano do soco)")]
    [Min(0f)] public float shockwaveMultiplier = 2.28f;
    [Min(0f)] public float shockwaveStance = 12f;
    [Tooltip("Depois da última salva do Cadenciado.")]
    [Min(0f)] public float cadencedShockwaveMultiplier = 3.156f;
    [Min(0f)] public float cadencedShockwaveStance = 102f;

    internal AsuraVolleySettings Copy() => (AsuraVolleySettings)MemberwiseClone();

    internal bool IsValid =>
        Ordered(lockStart, lockEnd, impact, duration) && Ordered(0f, salvoLockEnd, salvoImpact, salvoDuration)
        && Finite(range) && range > 0f && Finite(chestHeight) && minFists >= 1 && maxFists >= minFists && echoMaxTargets >= 1
        && Finite(extraFistMultiplier) && Finite(extraFistStance) && Finite(echoDelay) && Finite(echoMultiplier) && Finite(echoStance)
        && Finite(rhythmRadius) && Finite(rhythmFraction) && Finite(colossalMultiplier) && Finite(colossalStance)
        && Finite(shockwaveMultiplier) && Finite(shockwaveStance) && Finite(cadencedShockwaveMultiplier) && Finite(cadencedShockwaveStance)
        && Finite(maxHold) && Finite(turnSpeed) && Finite(damageTaken) && Finite(hitStop) && Finite(salvoHitStop);

    private static bool Ordered(float start, float end, float impact, float duration)
        => Finite(start) && Finite(end) && Finite(impact) && Finite(duration) && start <= end && end <= impact && impact < duration;
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
}
