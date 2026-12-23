using System;
using UnityEngine;

/// <summary>Look, sound and rhythm of the Asura Form prototype. Presentation only: no number here changes damage or time.</summary>
[Serializable]
public sealed class AsuraFormLook
{
    [Header("Conforto")]
    [Tooltip("0 = sem clarões nem quadro de impacto.")]
    [Range(0f, 1f)] public float flash = 1f;
    [Tooltip("0 = câmera parada.")]
    [Range(0f, 1f)] public float shake = 1f;
    [Range(0f, 1f)] public float volume = .75f;

    [Header("Entrada (segundos reais)")]
    [Min(.05f)] public float gather = .42f;
    [Min(.02f)] public float pairGap = .15f;
    [Min(.02f)] public float holdBeforeBurst = .16f;
    [Min(.02f)] public float recover = .24f;
    [Tooltip("Velocidade do mundo durante a entrada.")]
    [Range(.01f, 1f)] public float worldSpeed = .05f;
    [Tooltip("Quanto a câmera se aproxima do Dante.")]
    [Range(0f, .5f)] public float cameraPush = .42f;

    [Tooltip("Aproximação leve enquanto a Forma dura.")]
    [Range(0f, .3f)] public float formCameraPush = .11f;

    [Header("Mundo")]
    [Range(0f, 1f)] public float gatherDarkness = .84f;
    [Range(0f, 1f)] public float formDarkness = .52f;
    [Range(0f, 1f)] public float finisherDarkness = .88f;
    [Range(0f, 1f)] public float gatherColorLoss = .92f;
    [Range(0f, 1f)] public float formColorLoss = .45f;

    [Header("Onda da entrada (sem dano)")]
    [Min(0f)] public float waveRadius = 6.5f;
    [Min(0f)] public float wavePush = 3.6f;

    [Header("Braços (par de baixo, meio, cima)")]
    public Vector3 fistSize = new Vector3(.4f, .52f, .68f);
    [Tooltip("Quanto o punho cresce enquanto bate.")]
    [Range(1f, 3f)] public float punchGrowth = 1.65f;
    [Min(.05f)] public float punchSeconds = .26f;
    [Tooltip("Tremores leves das repetições, no máximo por segundo.")]
    [Min(0f)] public float punchShakesPerSecond = 3f;
    [Min(0f)] public float warningSeconds = 1.5f;

    [Header("Cores")]
    [ColorUsage(false, true)] public Color ember = new Color(.62f, .07f, .015f);
    [ColorUsage(false, true)] public Color flame = new Color(1.9f, .55f, .1f);
    [ColorUsage(false, true)] public Color core = new Color(2.6f, 1.9f, 1.05f);

    [Header("Golpe final (pequeno, médio, grande)")]
    [Tooltip("Quanto antes do impacto o mundo escurece e o punho aparece.")]
    [Min(.1f)] public float finisherHush = .36f;
    public Vector3 finisherShake = new Vector3(.45f, .8f, 1.25f);
    public Vector3 finisherColumn = new Vector3(5f, 9f, 15f);
    public Vector3 finisherRing = new Vector3(4.5f, 8f, 13f);
    public Vector3 finisherDebris = new Vector3(14f, 28f, 52f);
    public Vector3 craterSeconds = new Vector3(3f, 4.5f, 6.5f);
    public Vector3 finisherImpactFrame = new Vector3(.034f, .05f, .067f);
    public Vector3 finisherDaybreak = new Vector3(.7f, 1.2f, 1.9f);

    /// <summary>Real seconds from the press to the start of the form's clock.</summary>
    public float EntranceSeconds => BurstAt + recover;
    public float BurstAt => gather + pairGap * 2f + holdBeforeBurst;
    public float PairAt(int pair) => gather + pairGap * pair;
}
