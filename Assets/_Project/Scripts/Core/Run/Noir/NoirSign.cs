using System;
using System.Collections.Generic;
using UnityEngine;

public enum NoirSignState { Standing, Falling, Down }

[Serializable]
public sealed class NoirSignTuning
{
    [Tooltip("Aviso em listras, em segundos, enquanto ele cai.")]
    [Min(.1f)] public float warning = 1f;
    [Min(.5f)] public float radius = 2.5f;
    [Tooltip("Folga em volta da base para a área da skill alcançá-la.")]
    [Min(0f)] public float baseReach = .5f;
    [Min(0f)] public float playerDamage = 40f;
    [Min(0f)] public float enemyDamage = 120f;
    [Tooltip("Fração do dano em elites e boss.")]
    [Range(0f, 1f)] public float toughShare = .4f;
}

/// <summary>
/// Street sign on this object's position. A skill on its base brings it down once per fight over a marked circle.
/// Rule and readable state only; its look reads this. Gameplay time, so pause and hitstop hold it.
/// </summary>
public sealed class NoirSign : MonoBehaviour, IRoomHazard, INoirStrikable
{
    [SerializeField] private NoirTuning _tuning;
    [SerializeField, Tooltip("Centro da queda, a partir da base.")] private Vector3 _landing = new Vector3(3.5f, 0f, 0f);

    private readonly NoirHazardHits _hits = new NoirHazardHits();
    private readonly List<Actor> _found = new List<Actor>();
    private float _elapsed;
    [NonSerialized] private bool _drawn;

    public NoirSignTuning Tuning => _tuning.sign;
    public bool Powered { get; private set; }
    public NoirSignState State { get; private set; }
    public event Action<NoirSignState> StateChanged;
    /// <summary>0 to 1 while it falls.</summary>
    public float FallProgress => State == NoirSignState.Falling ? Mathf.Clamp01(_elapsed / Tuning.warning) : State == NoirSignState.Down ? 1f : 0f;
    public Vector3 LandingPoint => transform.TransformPoint(_landing);
    public Vector3 Landing => _landing;

    public void Configure(NoirTuning tuning, Vector3 landing) { _tuning = tuning; _landing = landing; }
    /// <summary>A sign of a drawn run, which obeys <see cref="NoirTuning.triggeredBy"/>. In the fixed rooms only a skill brings it down.</summary>
    public void ConfigureDrawn(NoirTuning tuning, Vector3 landing) { Configure(tuning, landing); _drawn = true; }

    /// <summary>On stands it up again for a new fight. Off: skills no longer reach it, and one already falling hurts nobody.</summary>
    public void SetPowered(bool powered)
    {
        Powered = powered; _hits.Clear();
        if (powered) Enter(NoirSignState.Standing);
    }

    /// <summary>One impact of a skill. The basic punch never brings it down.</summary>
    public void Strike(in GauntletSkillStrike strike)
    {
        if (strike.Slot != GauntletActionSlot.Basic) Blow(strike.Area, NoirBlowSource.Skill);
    }

    public void Blow(in GauntletStrikeArea area, NoirBlowSource source)
    {
        if (!Powered || State != NoirSignState.Standing || ((_drawn ? _tuning.triggeredBy : NoirBlowSource.Skill) & source) == 0) return;
        if (area.Contains(transform.position, Tuning.baseReach)) Enter(NoirSignState.Falling);
    }

    private void Update() => Tick(Time.deltaTime);

    internal void Tick(float delta)
    {
        if (State != NoirSignState.Falling || delta <= 0f) return;
        _elapsed += delta;
        if (_elapsed < Tuning.warning) return;
        Enter(NoirSignState.Down);
        if (Powered) Land();
    }

    private void Enter(NoirSignState state)
    {
        _elapsed = 0f;
        if (State == state) return;
        State = state; StateChanged?.Invoke(state);
    }

    private void Land()
    {
        Vector3 centre = LandingPoint; float radius = Tuning.radius;
        _hits.Find(centre, new Vector3(radius, 1f, radius), Quaternion.identity, _found);
        foreach (var actor in _found)
            if (NoirEnemyRules.FlatDistance(actor.transform.position, centre) <= radius)
                _hits.Deal(actor, Tuning.playerDamage, Tuning.enemyDamage, Tuning.toughShare);
    }
}
