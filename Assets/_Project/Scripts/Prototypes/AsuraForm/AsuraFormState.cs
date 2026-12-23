using System;
using System.Collections.Generic;
using UnityEngine;

public enum AsuraFinisherSize { Small, Medium, Large }

/// <summary>Numbers of the Asura Form prototype. Suggestions, not decisions: tune them in the Inspector.</summary>
[Serializable]
public sealed class AsuraFormSettings
{
    [Header("Tempo")]
    [Min(.1f)] public float duration = 6f;
    [Min(0f)] public float secondsPerKill = .5f;
    [Min(0f)] public float maximumExtraSeconds = 3f;
    [Header("Repetição dos braços")]
    [Min(0f)] public float repeatDelay = .12f;
    [Range(0f, 1f)] public float repeatDamage = .5f;
    [Header("Golpe final: acertos necessários")]
    [Min(1)] public int mediumHits = 12;
    [Min(1)] public int largeHits = 30;
    [Header("Golpe final: escalas (pequeno, médio, grande)")]
    public Vector3 finisherArea = new Vector3(1f, 1.35f, 1.8f);
    public Vector3 finisherDamage = new Vector3(1f, 1.3f, 1.7f);

    public float AreaScale(AsuraFinisherSize size) => finisherArea[(int)size];
    public float DamageScale(AsuraFinisherSize size) => finisherDamage[(int)size];
}

/// <summary>Clock, extension and hit count of one Asura Form. Scene-free.</summary>
public sealed class AsuraFormState
{
    private readonly AsuraFormSettings _settings;
    private readonly HashSet<ulong> _killed = new HashSet<ulong>();
    private float _extra;

    public AsuraFormState(AsuraFormSettings settings) => _settings = settings ?? throw new ArgumentNullException(nameof(settings));

    public bool IsActive { get; private set; }
    public float Remaining { get; private set; }
    public int Hits { get; private set; }
    /// <summary>What the meter shows: the base duration is a full bar, and extra seconds keep it full.</summary>
    public float Fraction => IsActive ? Mathf.Clamp01(Remaining / Mathf.Max(.01f, _settings.duration)) : 0f;
    public AsuraFinisherSize FinisherSize => Hits >= _settings.largeHits ? AsuraFinisherSize.Large
        : Hits >= _settings.mediumHits ? AsuraFinisherSize.Medium : AsuraFinisherSize.Small;

    public void Begin()
    {
        IsActive = true; Remaining = _settings.duration; Hits = 0; _extra = 0f; _killed.Clear();
    }

    /// <summary>Returns true only on the tick in which the time runs out; that ending never bursts.</summary>
    public bool Tick(float deltaTime)
    {
        if (!IsActive || deltaTime <= 0f) return false;
        Remaining = Mathf.Max(0f, Remaining - deltaTime);
        if (Remaining > 0f) return false;
        End();
        return true;
    }

    public void RegisterHits(int count) { if (IsActive && count > 0) Hits += count; }

    /// <summary>Each enemy extends the form once, up to the total limit.</summary>
    public bool RegisterKill(ulong enemy)
    {
        if (!IsActive || !_killed.Add(enemy)) return false;
        float gain = Mathf.Min(_settings.secondsPerKill, _settings.maximumExtraSeconds - _extra);
        if (gain <= 0f) return false;
        _extra += gain; Remaining += gain;
        return true;
    }

    public void End() { IsActive = false; Remaining = 0f; }
}
