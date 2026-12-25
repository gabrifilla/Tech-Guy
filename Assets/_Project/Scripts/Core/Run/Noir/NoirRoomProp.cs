using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Ready to be struck, warning on the floor, doing its harm, used up until the next fight.</summary>
public enum NoirPropState { Ready, Warning, Acting, Spent }

/// <summary>
/// A piece of a drawn room that a blow sets off once per fight: striped warning first, then its harm to everybody on the marked area.
/// Rule and readable state only; its look reads this. Gameplay time, so pause and hitstop hold it.
/// </summary>
public abstract class NoirRoomProp : MonoBehaviour, IRoomHazard, INoirStrikable
{
    private protected readonly NoirHazardHits Hits = new NoirHazardHits();
    protected readonly List<Actor> Found = new List<Actor>();

    public NoirTuning Numbers { get; private set; }
    protected abstract NoirPropTuning Common { get; }
    public bool Powered { get; private set; }
    public NoirPropState State { get; private set; }
    public event Action<NoirPropState> StateChanged;
    /// <summary>Seconds in the present state.</summary>
    public float Elapsed { get; private set; }
    /// <summary>0 to 1 during the warning.</summary>
    public float WarningProgress => State == NoirPropState.Warning ? Mathf.Clamp01(Elapsed / Common.warning) : State == NoirPropState.Ready ? 0f : 1f;
    /// <summary>Where a blow sets it off.</summary>
    public virtual Vector3 StrikePoint => transform.position;

    protected void Use(NoirTuning tuning) => Numbers = tuning;

    /// <summary>On puts everything back for a new fight. Off: blows no longer reach it, and what already began ends without hurting anybody.</summary>
    public void SetPowered(bool powered)
    {
        Powered = powered; Hits.Clear();
        if (powered) { Restore(); Enter(NoirPropState.Ready); } else Release();
    }

    public void Blow(in GauntletStrikeArea area, NoirBlowSource source)
    {
        if (!Powered || State != NoirPropState.Ready || (Numbers.triggeredBy & source) == 0) return;
        if (area.Contains(StrikePoint, Common.strikeReach)) Enter(NoirPropState.Warning);
    }

    private void OnDisable() { Powered = false; Hits.Clear(); Release(); Restore(); Enter(NoirPropState.Ready); }

    private void Update() => Tick(Time.deltaTime);

    internal void Tick(float delta)
    {
        if (delta <= 0f || !Numbers) return;
        Hits.Tick(delta); Elapsed += delta;
        if (State == NoirPropState.Warning && Elapsed >= Common.warning) { Enter(NoirPropState.Acting); Begin(); }
        else if (State == NoirPropState.Acting || State == NoirPropState.Spent) Run(delta);
    }

    protected void Enter(NoirPropState state)
    {
        Elapsed = 0f; if (State == state) return;
        State = state; StateChanged?.Invoke(state);
    }

    /// <summary>The warning ended.</summary>
    protected abstract void Begin();
    protected virtual void Run(float delta) { }
    /// <summary>Everything as before the first blow.</summary>
    protected virtual void Restore() { }
    /// <summary>Lets go of whoever it still holds.</summary>
    protected virtual void Release() { }

    /// <summary>False when it hurt nobody: unpowered, or a dash went through.</summary>
    protected bool Hurt(Actor actor) => Powered && Hits.Deal(actor, Common.playerDamage, Common.enemyDamage, Common.toughShare);
}
