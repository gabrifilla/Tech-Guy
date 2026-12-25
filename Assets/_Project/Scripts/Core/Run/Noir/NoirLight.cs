using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The light rule of one room, on only between <see cref="Begin"/> and <see cref="End"/>. Meanwhile each basic
/// punch and each use of a skill damages at most one lit lamp, the one nearest to Dante inside the blow, and never the last
/// one still lit. A lamp with no hits left bursts.
/// With the boss the last one bursts too, dark lamps light up again by themselves and only his death ends the rule.
/// </summary>
public sealed class NoirLight : INoirLight
{
    private readonly NoirLamp[] _lamps;
    private readonly float _flashRadius, _reach, _sameSkillGap;
    private readonly bool _boss;
    private readonly float _relightSeconds;
    private readonly float[] _dark;
    private readonly NoirLampHits _hits;
    private GauntletActionSlot _slot;
    private float _lastImpact = float.NegativeInfinity;
    private bool _spent;

    public NoirLight(NoirLamp[] lamps, float flashRadius, float reach, float sameSkillGap, NoirLampHits hits = null)
    {
        _lamps = lamps ?? Array.Empty<NoirLamp>(); _dark = new float[_lamps.Length]; _flashRadius = flashRadius; _reach = reach; _sameSkillGap = sameSkillGap;
        _hits = hits ?? new NoirLampHits();
        foreach (var lamp in _lamps) if (lamp) lamp.SetMaxHits(_hits.max);
    }

    /// <summary>Light of the boss arena.</summary>
    public static NoirLight ForBoss(NoirLamp[] lamps, float flashRadius, float reach, float sameSkillGap, float relightSeconds, NoirLampHits hits = null)
        => new NoirLight(lamps, flashRadius, reach, sameSkillGap, relightSeconds, hits);

    private NoirLight(NoirLamp[] lamps, float flashRadius, float reach, float sameSkillGap, float relightSeconds, NoirLampHits hits) : this(lamps, flashRadius, reach, sameSkillGap, hits)
    { _boss = true; _relightSeconds = relightSeconds; }

    public bool RuleActive { get; private set; }
    public IReadOnlyList<INoirLamp> Lamps => _lamps;
    public event Action<bool> RuleChanged;
    public event Action<NoirFlash> Flashed;

    public int LitCount
    {
        get { int lit = 0; foreach (var lamp in _lamps) if (IsOn(lamp)) lit++; return lit; }
    }

    public bool IsLit(Vector3 position)
    {
        if (!RuleActive) return true;
        foreach (var lamp in _lamps)
            if (IsOn(lamp) && PlanarSqr(lamp.Position, position) <= lamp.LightRadius * lamp.LightRadius) return true;
        return false;
    }

    public bool CanBurst(INoirLamp lamp) => RuleActive && IsOn(lamp as NoirLamp) && (_boss || LitCount > 1);

    /// <summary>Every lamp is lit and whole again before the rule starts.</summary>
    public void Begin()
    {
        _lastImpact = float.NegativeInfinity; _spent = false;
        Relight(); SetRule(true);
    }

    public void End() => SetRule(false);

    public void Relight()
    {
        Array.Clear(_dark, 0, _dark.Length);
        foreach (var lamp in _lamps) if (lamp) lamp.Relight();
    }

    /// <summary>Gameplay time. Only the lamps of the boss arena come back, burst or put out alike.</summary>
    public void Tick(float delta)
    {
        if (!_boss || !RuleActive) return;
        for (int i = 0; i < _lamps.Length; i++)
        {
            if (!_lamps[i] || IsOn(_lamps[i])) { _dark[i] = 0f; continue; }
            _dark[i] += delta;
            if (_dark[i] >= _relightSeconds) { _dark[i] = 0f; _lamps[i].Relight(); }
        }
    }

    /// <summary>The fight thins out: with this many enemies left the whole city lights up.</summary>
    public void EnemiesLeft(int alive, int leftToRelight) { if (alive <= (_boss ? 0 : leftToRelight)) End(); }

    /// <summary>One impact of Q, E, R or the Asura. All the impacts of one use count once. <paramref name="now"/> is gameplay time.</summary>
    public void Strike(in GauntletSkillStrike strike, Vector3 dante, float now)
    {
        if (!RuleActive) return;
        if (strike.Slot != _slot || now - _lastImpact >= _sameSkillGap) _spent = false; // a new use of a skill
        _slot = strike.Slot; _lastImpact = now;
        if (!_spent) _spent = Damage(strike.Area, dante, strike.Asura ? _hits.asura : _hits.skill);
    }

    /// <summary>One basic punch, whether or not it hit somebody.</summary>
    public void Punch(in GauntletStrikeArea area, Vector3 dante) => Damage(area, dante, _hits.basic);

    // True when a lamp took it.
    private bool Damage(in GauntletStrikeArea area, Vector3 dante, int points)
    {
        NoirLamp nearest = null; float best = float.MaxValue;
        foreach (var lamp in _lamps)
        {
            if (!CanBurst(lamp) || !area.Contains(lamp.Position, _reach)) continue;
            float distance = PlanarSqr(lamp.Position, dante);
            if (distance < best) { best = distance; nearest = lamp; }
        }
        if (!nearest) return false;
        if (nearest.Damage(points)) Flashed?.Invoke(new NoirFlash(nearest, nearest.Position, _flashRadius));
        return true;
    }

    private void SetRule(bool active)
    {
        if (RuleActive == active) return;
        RuleActive = active;
        RuleChanged?.Invoke(active);
    }

    private static bool IsOn(NoirLamp lamp) => lamp && lamp.State == NoirLampState.Lit;
    private static float PlanarSqr(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z; }
}
