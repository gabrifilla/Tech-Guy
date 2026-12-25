using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Hydrant: a jet that hurts little and throws everybody away from it, then a puddle that slows whoever walks in it.</summary>
public sealed class NoirHydrant : NoirRoomProp
{
    private readonly HashSet<PlayerActor> _slowed = new HashSet<PlayerActor>();

    public NoirHydrantTuning Tuning => Numbers.hydrant;
    protected override NoirPropTuning Common => Numbers.hydrant;
    /// <summary>1 when the water comes out, 0 when the puddle is gone.</summary>
    public float WaterLeft => State == NoirPropState.Acting ? 1f - Mathf.Clamp01(Elapsed / Mathf.Max(.01f, Tuning.puddleSeconds)) : 0f;

    public void Configure(NoirTuning tuning) => Use(tuning);

    protected override void Begin()
    {
        if (!Powered) return;
        Hits.FindInCircle(transform.position, Tuning.radius, Found);
        foreach (var actor in Found)
        {
            if (!Hurt(actor)) continue;
            if (!Powered) return; // the hit may have ended the fight
            Vector3 away = actor.transform.position - transform.position; away.y = 0f; away = away.sqrMagnitude > .01f ? away.normalized : Vector3.forward;
            Hits.Shove(actor, away * (Tuning.push * NoirHazardHits.PushShare(actor)), Tuning.pushSeconds);
        }
    }

    protected override void Run(float delta)
    {
        if (State != NoirPropState.Acting) return;
        if (Elapsed >= Tuning.puddleSeconds) { Release(); Enter(NoirPropState.Spent); return; }
        if (!Powered) return;
        Hits.Clear(keepPushes: true); Hits.FindInCircle(transform.position, Tuning.radius, Found);
        foreach (var actor in _slowed) if (actor && !Found.Contains(actor)) actor.Stats.RemoveModifiersFrom(this);
        _slowed.RemoveWhere(actor => !actor || !Found.Contains(actor));
        foreach (var actor in Found)
        {
            if (actor is PlayerActor player)
            {
                if (_slowed.Add(player)) player.Stats.AddModifier(new PlayerStatModifier(PlayerStatType.MovementSpeedMultiplier, PlayerStatModifierMode.MoreMultiplier, 1f - Tuning.slow), this);
                continue;
            }
            // Holds back the walk instead of rewriting the speed of the agent, which chill, frost and retreat already save and restore.
            if (!actor.TryGetComponent(out NavMeshAgent agent) || !agent.enabled) continue;
            float most = agent.speed * (1f - Tuning.slow * NoirHazardHits.PushShare(actor)); if (agent.velocity.sqrMagnitude > most * most) agent.velocity = agent.velocity.normalized * most;
        }
    }

    protected override void Release()
    {
        foreach (var player in _slowed) if (player) player.Stats.RemoveModifiersFrom(this);
        _slowed.Clear();
    }
}
