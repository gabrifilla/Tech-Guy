using System;
using UnityEngine;

/// <summary>Blackout-room numbers for enemies (provisional until the first playtest). Defaults apply when no asset is given.</summary>
[Serializable]
public sealed class NoirEnemyTuning
{
    [Header("Na luz")]
    [Tooltip("Postura perdida por quem está na luz (1,25 = 25% a mais). A vida não muda.")]
    [Min(1f)] public float LitStanceMultiplier = 1.25f;

    [Header("Corpo revelado")]
    [Min(0f)] public float RevealDistance = 2.5f;
    [Tooltip("Segundos revelado depois de atacar ou apanhar.")]
    [Min(0f)] public float RevealAfterCombatSeconds = 1.5f;

    [Header("Clarão")]
    [Min(0f)] public float CommonStunSeconds = 1f;
    [Min(0f)] public float EliteStunSeconds = .4f;

    [Header("Atiradores")]
    [Tooltip("Dante mais perto que isto conta como visto, mesmo na sombra.")]
    [Min(0f)] public float ShooterSeeDistance = 2.5f;
    [Tooltip("Com Dante na sombra, aproximam-se até esta distância e param. Não recuam se ele chegar mais perto.")]
    [Min(0f)] public float ShooterDarkDistance = 5f;
    [Tooltip("Segundos sem ver Dante antes de atirar às cegas (com o aviso normal).")]
    [Min(0f)] public float BlindShotSeconds = 2.5f;

    [Header("Capanga na sombra")]
    [Tooltip("Distância do ponto ao lado de Dante. 0 desliga a aproximação lateral.")]
    [Range(0f, 6f)] public float FlankOffset = 3f;
    [Tooltip("Dentro desta distância ele vai direto. Mantenha acima do ponto lateral.")]
    [Min(0f)] public float FlankReleaseDistance = 3.1f;
    [Tooltip("Duração máxima do desvio; depois vai direto.")]
    [Min(0f)] public float FlankMaxSeconds = 3f;
    [Tooltip("Só volta a contornar depois de ficar mais longe que isto.")]
    [Min(0f)] public float FlankRearmDistance = 6f;

    [Header("Consulta da luz")]
    [Range(.02f, .5f)] public float LightSampleSeconds = .1f;
}

/// <summary>The lamplighter's helper: a Grunt that puts lamps out.</summary>
[Serializable]
public sealed class NoirLampHelperTuning
{
    [Tooltip("Segundos lutando antes da primeira tentativa.")]
    [Min(0f)] public float FirstTrySeconds = 3f;
    [Tooltip("Segundos com o gancho no poste para apagá-lo.")]
    [Min(.1f)] public float DouseSeconds = 2f;
    [Tooltip("Segundos lutando como Capanga depois de ser interrompido.")]
    [Min(0f)] public float FightAfterInterruptSeconds = 5f;
    [Tooltip("Segundos lutando como Capanga depois de apagar um poste.")]
    [Min(0f)] public float FightAfterDouseSeconds = 6f;
    [Tooltip("Distância do poste em que ele para.")]
    [Min(.3f)] public float StandDistance = 1.2f;
    [Tooltip("Desiste do poste se não chegar neste tempo.")]
    [Min(1f)] public float WalkTimeoutSeconds = 7f;
}

[CreateAssetMenu(menuName = "Tech Guy/Enemies/Noir Settings")]
public sealed class NoirEnemySettings : ScriptableObject
{
    [SerializeField] private NoirEnemyTuning _values = new NoirEnemyTuning();
    [SerializeField] private NoirLampHelperTuning _helper = new NoirLampHelperTuning();
    public NoirEnemyTuning Values => _values;
    public NoirLampHelperTuning Helper => _helper;
}
