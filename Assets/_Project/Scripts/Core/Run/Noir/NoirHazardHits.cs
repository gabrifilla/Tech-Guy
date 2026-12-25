using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>What the dangers of the street share: who is on the floor area, how much it hurts and a push along the ground.</summary>
internal sealed class NoirHazardHits
{
    private struct Push { public Actor Actor; public NavMeshAgent Agent; public Vector3 Offset; public float Seconds, Elapsed; }

    private readonly Collider[] _overlaps = new Collider[64];
    private readonly HashSet<Actor> _hit = new HashSet<Actor>();
    private readonly List<Push> _pushes = new List<Push>();

    public void Clear() => Clear(false);
    public void Clear(bool keepPushes) { _hit.Clear(); if (!keepPushes) _pushes.Clear(); }

    /// <summary>Living actors with a collider in the box, each one at most once per discharge once <see cref="Deal"/> took it.</summary>
    public void Find(Vector3 centre, Vector3 half, Quaternion rotation, List<Actor> found)
    {
        found.Clear();
        int count = Physics.OverlapBoxNonAlloc(centre + Vector3.up, half, _overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var actor = _overlaps[i].GetComponentInParent<Actor>();
            if (actor && !actor.IsDead && !_hit.Contains(actor) && !found.Contains(actor)) found.Add(actor);
        }
    }

    /// <summary>Same as <see cref="Find"/> for a circle, by the feet.</summary>
    public void FindInCircle(Vector3 centre, float radius, List<Actor> found)
    {
        Find(centre, new Vector3(radius, 1f, radius), Quaternion.identity, found);
        for (int i = found.Count - 1; i >= 0; i--) if (NoirEnemyRules.FlatDistance(found[i].transform.position, centre) > radius) found.RemoveAt(i);
    }

    /// <summary>Taken without damage: the same discharge leaves this actor alone.</summary>
    public void Mark(Actor actor) => _hit.Add(actor);

    /// <summary>
    /// Offset that takes <paramref name="from"/>, at <paramref name="x"/> across a lane, to <paramref name="edge"/> from its middle: to the
    /// nearest side, or to the other one when something blocks it.
    /// </summary>
    public static Vector3 Aside(Vector3 right, Vector3 from, float x, float edge)
    {
        float near = x < 0f ? -1f : 1f;
        Vector3 offset = right * (near * edge - x);
        if (!NavMesh.Raycast(from, from + offset, out _, NavMesh.AllAreas)) return offset;
        Vector3 other = right * (-near * edge - x);
        return NavMesh.Raycast(from, from + other, out _, NavMesh.AllAreas) ? offset : other;
    }

    /// <summary>What is left of a push for this actor: nothing for a boss, less for whoever resists being thrown.</summary>
    public static float PushShare(Actor actor)
    {
        if (!actor.TryGetComponent(out CombatReactionController reaction)) return 1f;
        if (reaction.Rank == EnemyRank.Boss || reaction.Category == ReactionCategory.Boss) return 0f;
        float resistance = RankReactionDefaults.For(reaction.Rank).KnockbackResistance;
        if (actor.TryGetComponent(out EnemyVariant variant) && variant.Profile) resistance = Mathf.Max(resistance, variant.Profile.KnockbackResistance);
        return 1f - resistance;
    }

    /// <summary>False when a dash went through it: the same discharge may still catch the actor later.</summary>
    public bool Deal(Actor actor, float onPlayer, float onEnemy, float toughShare)
    {
        if (actor.IsDamageImmune) return false;
        _hit.Add(actor);
        EnvironmentDamage.Deal(actor, Amount(actor, onPlayer, onEnemy, toughShare));
        return true;
    }

    public static float Amount(Actor actor, float onPlayer, float onEnemy, float toughShare)
    {
        if (actor is PlayerActor) return onPlayer;
        bool tough = actor.TryGetComponent(out CombatReactionController reaction)
            && (reaction.Rank == EnemyRank.Boss || reaction.Category == ReactionCategory.Boss || NoirEnemyRules.IsElite(reaction.Rank, reaction.Category));
        return tough ? onEnemy * toughShare : onEnemy;
    }

    public void Shove(Actor actor, Vector3 offset, float seconds)
    {
        if (actor && !actor.IsDead && actor.TryGetComponent(out NavMeshAgent agent))
            _pushes.Add(new Push { Actor = actor, Agent = agent, Offset = offset, Seconds = Mathf.Max(.01f, seconds) });
    }

    // Through the agent of each one, which stops at walls and at the edge of the floor.
    public void Tick(float delta)
    {
        for (int i = _pushes.Count - 1; i >= 0; i--)
        {
            var push = _pushes[i];
            if (!push.Actor || push.Actor.IsDead || !push.Agent || !push.Agent.enabled || !push.Agent.isOnNavMesh) { _pushes.RemoveAt(i); continue; }
            float before = Travel(push); push.Elapsed += delta;
            Vector3 step = push.Offset * (Travel(push) - before);
            if (!PlayerNavigationMotor.TryMove(push.Agent, step, true, PlayerMovementSource.Reaction)) push.Agent.Move(step);
            if (push.Elapsed >= push.Seconds) _pushes.RemoveAt(i); else _pushes[i] = push;
        }
    }

    // Fast at first, then it settles.
    private static float Travel(in Push push) { float left = 1f - Mathf.Clamp01(push.Elapsed / push.Seconds); return 1f - left * left; }
}
