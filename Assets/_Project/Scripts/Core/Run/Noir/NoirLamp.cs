using System;
using UnityEngine;

/// <summary>Street lamp of the noir: state, radius and hits only. Its light and glass are drawn by who reads <see cref="INoirLamp"/>.</summary>
[DisallowMultipleComponent]
public sealed class NoirLamp : MonoBehaviour, INoirLamp
{
    [SerializeField, Min(.1f)] private float _lightRadius = 3.5f;

    public Vector3 Position => transform.position;
    public float LightRadius => _lightRadius;
    public NoirLampState State { get; private set; } = NoirLampState.Lit;
    public float DouseProgress { get; private set; }
    public int MaxHits { get; private set; } = NoirLampHits.Default;
    public int HitsLeft { get; private set; } = NoirLampHits.Default;
    public event Action<INoirLamp> StateChanged;
    public event Action<INoirLamp, int> Damaged;

    public void Configure(float lightRadius) => _lightRadius = Mathf.Max(.1f, lightRadius);

    public void SetDouseProgress(float progress)
    {
        if (State != NoirLampState.Lit || float.IsNaN(progress)) return;
        DouseProgress = Mathf.Clamp01(progress);
        if (DouseProgress >= 1f) Become(NoirLampState.Out);
    }

    /// <summary>Lit and whole again.</summary>
    public void Relight() { HitsLeft = MaxHits; Become(NoirLampState.Lit); }

    internal void SetMaxHits(int hits) => MaxHits = HitsLeft = Mathf.Max(1, hits);

    /// <summary>True when this blow burst it. Only <see cref="NoirLight"/> decides whether a lamp may be damaged.</summary>
    internal bool Damage(int points)
    {
        int taken = Mathf.Min(points, HitsLeft);
        if (State != NoirLampState.Lit || taken <= 0) return false;
        HitsLeft -= taken;
        Damaged?.Invoke(this, taken);
        if (HitsLeft > 0) return false;
        Become(NoirLampState.Burst);
        return true;
    }

    private void Become(NoirLampState state)
    {
        DouseProgress = 0f;
        if (State == state) return;
        State = state;
        StateChanged?.Invoke(this);
    }
}
