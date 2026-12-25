using System;
using UnityEngine;

/// <summary>What the three Golpes do on one attack.</summary>
[Serializable]
public sealed class GolpeRow
{
    [HideInInspector] public string name;
    [Header("Peso-Pesado")]
    [Min(0f)] public float damage = 1.5f;
    [Min(0f)] public float cooldown = 1f;
    [Tooltip("Metros. 0 não empurra e não aumenta a pausa de impacto.")]
    [Min(0f)] public float push;
    [Tooltip("Pausa de impacto somada à do golpe, em segundos.")]
    [Min(0f)] public float hitStop = .04f;
    [Header("Soco de Ar")]
    [Min(0)] public int fists = 1;
    [Tooltip("Graus entre um punho e o seguinte. O primeiro sai reto.")]
    public float spread;
    [Min(.1f)] public float range = 7f;
    [Tooltip("Dano fixo do punho, em x da arma. 0 usa a fração do soco que o soltou.")]
    [Min(0f)] public float fixedDamage;
    [Tooltip("Os punhos também acertam quem o golpe já acertou.")]
    public bool hitsVictims;
    [Header("Carga Plantada")]
    [Min(0)] public int charges = 1;
}

/// <summary>Every number of the Golpes, for the run and for the review scene. Valid during Play, from the next attack on.</summary>
public sealed class GolpesTuning : ScriptableObject
{
    private static GolpesTuning _shared;
    /// <summary>Read only when a Golpe is owned. A lost asset falls back to the same numbers, written below.</summary>
    internal static GolpesTuning Shared
    {
        get
        {
            if (_shared) return _shared;
            _shared = Resources.Load<GolpesTuning>("Combat/GolpesTuning");
            if (_shared) return _shared;
            Debug.LogError("Resources/Combat/GolpesTuning is missing: the Golpes use their default numbers.");
            _shared = CreateInstance<GolpesTuning>(); _shared.hideFlags = HideFlags.DontSave;
            return _shared;
        }
    }

    [Header("Por ataque")]
    public GolpeRow basic = new GolpeRow { name = "Básico 1 e 2", fists = 0, range = 5f };
    public GolpeRow basicFinal = new GolpeRow { name = "Básico 3", push = 1.5f, charges = 2 };
    public GolpeRow advance = new GolpeRow { name = "Avanço (Q)", cooldown = 1.25f, push = 1.5f, charges = 2 };
    public GolpeRow sequence = new GolpeRow { name = "Sequência (E)", push = 1.5f, charges = 3 };
    public GolpeRow shock = new GolpeRow { name = "Abalo (R)", cooldown = 1.25f, push = 2f, fists = 3, spread = 20f, charges = 3 };
    public GolpeRow asura = new GolpeRow { name = "Asura", damage = 1.25f, push = 2f, hitStop = .06f, fists = 8, spread = 45f, range = 9f, fixedDamage = 1.2f, hitsVictims = true, charges = 3 };

    [Header("Peso-Pesado: ritmo e empurrão")]
    [Tooltip("Segundos entre socos básicos.")]
    [Min(.05f)] public float basicInterval = .28f;
    [Min(0f)] public float sequenceExtraCharge = .2f;
    [Min(0f)] public float asuraExtraRecovery = .2f;
    [Min(.01f)] public float pushSeconds = .18f;
    [Tooltip("Fração do empurrão em pesado, elite e boss.")]
    [Range(0f, 1f)] public float pushOnHeavy = .25f;
    [Tooltip("Tamanho do punho desenhado. Não muda a área.")]
    [Min(.1f)] public float drawnFist = 1.5f;

    [Header("Soco de Ar")]
    [Tooltip("Punhos dos socos básicos 1 e 2 com o Soco de Ar reforçado. Sem o reforço, vale o número da linha do ataque.")]
    [Min(0)] public int everyPunchFists = 1;
    [Min(0f)] public float fistShare = .5f;
    [Min(.1f)] public float fistSpeed = 14f;
    [Min(.1f)] public float fistWidth = 1.2f;
    [Min(0)] public int maxFistHits = 12;

    [Header("Carga Plantada")]
    [Min(.01f)] public float fuse = .9f;
    [Tooltip("Asura: segundos a mais de pavio por metro além do inimigo mais próximo. A explosão corre de dentro para fora. 0 explode tudo junto.")]
    [Min(0f)] public float asuraFusePerMetre = .1f;
    [Min(1)] public int maxCharges = 5;
    [Tooltip("Dano por carga no dono, em x da arma. Se o dominó não parecer apelão, suba para 0,6.")]
    [Min(0f)] public float chargeDamage = .4f;
    [Tooltip("Fração desse dano em volta.")]
    [Min(0f)] public float aroundShare = .5f;
    [Min(.1f)] public float blastRadius = 1.8f;
    [Min(0f)] public float chainDelay = .06f;
    [Tooltip("Cargas que cada punho de ar planta em quem atravessa.")]
    [Min(0)] public int chargesPerFist = 1;

    [Header("O que o peso passa adiante")]
    [Min(.1f)] public float heavyFistWidth = 1.6f;
    [Min(.1f)] public float heavyFistSpeed = 9f;
    [Tooltip("Metros que o punho pesado arrasta quem atravessa.")]
    [Min(0f)] public float heavyDrag = 2f;
    [Min(0f)] public float heavyBlastDamage = 1.5f;
    [Min(.1f)] public float heavyBlastRadius = 2.3f;

    [Header("Teto")]
    [Tooltip("Acertos derivados por ataque: punhos, explosão no dono e vizinhos.")]
    [Min(1)] public int maxHits = 32;
    [Tooltip("O mesmo teto no 3º soco com Punhos Titânicos: o resto fica para o tornado e os raios.")]
    [Min(1)] public int titanicMaxHits = 12;

    internal int Fists(GolpeRow row, GauntletGolpes on) =>
        !on.AirFist ? 0 : on.AirFistEveryPunch && ReferenceEquals(row, basic) ? Mathf.Max(row.fists, everyPunchFists) : row.fists;

    internal GolpeRow Row(GauntletActionSlot slot, bool final) => slot switch
    {
        GauntletActionSlot.Q => advance, GauntletActionSlot.W => sequence, GauntletActionSlot.E => shock, GauntletActionSlot.R => asura,
        _ => final ? basicFinal : basic
    };
}
