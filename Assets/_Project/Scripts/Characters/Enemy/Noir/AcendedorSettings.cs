using System;
using UnityEngine;

/// <summary>One blow of the pole. The red warning draws exactly this shape, fixed when the warning starts.</summary>
[Serializable]
public sealed class AcendedorStrike
{
    /// <summary>Shortest warning and shortest wait before the next one, so each blow can be read and seen to its end.</summary>
    public const float MinimumWindup = .75f, MinimumGap = .45f;

    public string name = "Golpe";
    [Tooltip("Lane = estocada, Cone = varrida, Circle = pancada ou giro.")]
    public EnemyAttackShape shape = EnemyAttackShape.Lane;
    [Tooltip("Comprimento da linha ou raio do arco e do círculo.")]
    [Min(.5f)] public float reach = 6f;
    [Tooltip("Só na linha.")]
    [Min(.2f)] public float width = 1.3f;
    [Tooltip("Só no arco, em graus.")]
    [Range(10f, 360f)] public float angle = 150f;
    [Tooltip("Só no círculo: até onde a pancada cai na direção de Dante. 0 = giro em volta do corpo.")]
    [Min(0f)] public float castDistance;
    [Tooltip("Tempo do aviso vermelho.")]
    [Range(MinimumWindup, 2f)] public float windup = .8f;
    [Tooltip("Tempo entre este golpe e o aviso do próximo, com ele perseguindo. Varie para quebrar o ritmo.")]
    [Range(MinimumGap, 1.2f)] public float gapAfter = .6f;
    [Min(0f)] public float damage = 30f;
    public SkillMotion motion = SkillMotion.PunchRight;
}

[Serializable]
public sealed class AcendedorCombo
{
    public string name = "Combo";
    [Tooltip("Começa quando Dante está a esta distância ou menos.")]
    [Min(.5f)] public float startDistance = 4f;
    public AcendedorStrike[] strikes = Array.Empty<AcendedorStrike>();
}

/// <summary>Numbers of O Acendedor, phase 1 (Ronda). Rhythm slowed after the first playtest.</summary>
[Serializable]
public sealed class AcendedorTuning
{
    [Header("Corpo")]
    [Tooltip("Estimativa: ~30 de dano por segundo da Manopla sem boons = 2 min.")]
    [Min(1f)] public float maximumHealth = 3600f;
    [Min(.5f)] public float chaseSpeed = 6f;
    [Min(1f)] public float chaseAcceleration = 60f;
    [Min(90f)] public float turnDegreesPerSecond = 720f;
    [Tooltip("Não se aproxima mais que isto.")]
    [Min(.5f)] public float closestDistance = 1.8f;

    [Header("Ritmo")]
    [Min(0f)] public float openingDelay = 1f;
    [Tooltip("Pausa depois do último golpe do combo: a hora de bater.")]
    [Range(0f, 2f)] public float comboRecovery = 1.4f;
    [Tooltip("Do último golpe ao próximo aviso, nunca passa disto fora das janelas. Se Dante está longe, ele abre com a maior estocada.")]
    [Range(.2f, 3f)] public float maxIdleSeconds = 2.2f;
    [Tooltip("Pausa quando um golpe é cortado sem abrir janela.")]
    [Range(0f, 1.2f)] public float interruptedPause = .4f;

    [Header("Apagar postes")]
    [Min(1f)] public float douseInterval = 14f;
    [Tooltip("Tempo de reação: estourar este poste enquanto ele apaga sempre o derruba, a qualquer distância.")]
    [Min(.1f)] public float douseSeconds = 3f;
    [Tooltip("Depois de ficar de joelhos, tempo mínimo até erguer a vara de novo, para uma queda não emendar na outra.")]
    [Min(0f)] public float douseDelayAfterKneel = 8f;
    [Tooltip("Golpe a mais no combo seguinte quando consegue apagar.")]
    public AcendedorStrike extraStrike = new AcendedorStrike
    { name = "Apagão", shape = EnemyAttackShape.Circle, reach = 3.2f, castDistance = 3.5f, windup = 1.05f, damage = 45f, motion = SkillMotion.Slam };

    [Header("Janela: de joelhos")]
    [Min(.1f)] public float kneelSeconds = 3f;
    [Min(1f)] public float kneelDamageTaken = 1.5f;
    [Tooltip("Só o poste em cuja luz ele está o derruba. Metros de folga além do círculo de luz. Longe disso o clarão não faz nada com ele.")]
    [Min(0f)] public float lightMargin = .5f;
    [Tooltip("Depois de uma janela, tempo até um poste derrubá-lo de novo. Nesse intervalo o clarão perto dele só corta o golpe atual, menos o do poste que ele está apagando.")]
    [Min(0f)] public float kneelCooldown = 14f;
    [Tooltip("Postura perdida de joelhos (0,5 = metade), para a quebra não emendar na janela. 1 desliga.")]
    [Range(.1f, 1f)] public float kneelStanceTaken = .5f;
    [Tooltip("Depois de uma quebra de postura, tempo até o clarão poder derrubá-lo.")]
    [Min(0f)] public float windowGuardAfterBreak = 4f;

    [Header("Combos")]
    public AcendedorCombo[] combos =
    {
        new AcendedorCombo { name = "Ronda", startDistance = 5.5f, strikes = new[]
        {
            new AcendedorStrike { name = "Estocada", shape = EnemyAttackShape.Lane, reach = 6.5f, width = 1.3f, windup = .9f, gapAfter = .45f, damage = 28f, motion = SkillMotion.PunchRight },
            new AcendedorStrike { name = "Segunda estocada", shape = EnemyAttackShape.Lane, reach = 6.5f, width = 1.3f, windup = .8f, gapAfter = .9f, damage = 28f, motion = SkillMotion.PunchLeft },
            new AcendedorStrike { name = "Varrida", shape = EnemyAttackShape.Cone, reach = 4.5f, angle = 150f, windup = .95f, damage = 34f, motion = SkillMotion.PunchRight }
        } },
        new AcendedorCombo { name = "Vassourada", startDistance = 3.8f, strikes = new[]
        {
            new AcendedorStrike { name = "Varrida", shape = EnemyAttackShape.Cone, reach = 4.2f, angle = 130f, windup = .8f, gapAfter = .5f, damage = 26f, motion = SkillMotion.PunchRight },
            new AcendedorStrike { name = "Revés", shape = EnemyAttackShape.Cone, reach = 4.8f, angle = 170f, windup = .75f, gapAfter = .9f, damage = 26f, motion = SkillMotion.PunchLeft },
            new AcendedorStrike { name = "Pancada do gancho", shape = EnemyAttackShape.Circle, reach = 2.4f, castDistance = 4f, windup = 1.1f, damage = 40f, motion = SkillMotion.Slam }
        } },
        new AcendedorCombo { name = "Gancho", startDistance = 5f, strikes = new[]
        {
            new AcendedorStrike { name = "Pancada do gancho", shape = EnemyAttackShape.Circle, reach = 2.2f, castDistance = 5f, windup = 1f, gapAfter = .7f, damage = 34f, motion = SkillMotion.Slam },
            new AcendedorStrike { name = "Estocada", shape = EnemyAttackShape.Lane, reach = 6f, width = 1.3f, windup = .8f, gapAfter = .45f, damage = 26f, motion = SkillMotion.PunchRight },
            new AcendedorStrike { name = "Giro da vara", shape = EnemyAttackShape.Circle, reach = 4f, windup = 1.2f, damage = 38f, motion = SkillMotion.PunchLeft }
        } }
    };
}

[CreateAssetMenu(menuName = "Tech Guy/Enemies/Acendedor Settings")]
public sealed class AcendedorSettings : ScriptableObject
{
    [SerializeField] private AcendedorTuning _values = new AcendedorTuning();
    public AcendedorTuning Values => _values;
}
