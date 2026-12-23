using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Keeps one common enemy still while an Asura scale is on it. It only borrows <c>NavMeshAgent.isStopped</c>, which
/// <see cref="EnemyAI"/> already reads as "do not move, do not attack, drop the attack". The hold ends by itself: at
/// its deadline, when its owner stops casting, and when either of the two is disabled (death, pooling, room change).
/// </summary>
[DisallowMultipleComponent]
public sealed class AsuraHold : MonoBehaviour
{
    private BreakerGauntletCombat _owner;
    private NavMeshAgent _agent;
    private float _left;
    private bool _stopped;

    public bool IsHolding => _owner;
    internal static bool IsHeld(Actor actor) => actor && actor.TryGetComponent(out AsuraHold hold) && hold.IsHolding;

    internal static AsuraHold Take(Actor target, BreakerGauntletCombat owner, float seconds)
    {
        if (!target || !owner || seconds <= 0f) return null;
        var hold = target.TryGetComponent(out AsuraHold existing) ? existing : target.gameObject.AddComponent<AsuraHold>();
        hold._agent = target.GetComponent<NavMeshAgent>();
        hold._owner = owner; hold._left = seconds;
        hold.Stop();
        return hold;
    }

    internal void Release(BreakerGauntletCombat owner) { if (_owner == owner) End(); }

    private void Update()
    {
        if (!IsHolding) { if (_stopped) End(); return; }
        if (!_owner.isActiveAndEnabled || !_owner.IsAsuraActive) { End(); return; }
        _left -= Time.deltaTime; // scaled: stands still in pause and hitstop
        if (_left <= 0f) End(); else Stop();
    }

    private void Stop()
    {
        if (!_agent || !_agent.enabled || !_agent.isOnNavMesh || _agent.isStopped) return;
        // Whoever stopped it before us (a stun) keeps the ownership and gives it back by itself.
        _agent.isStopped = true; _agent.velocity = Vector3.zero; _stopped = true;
    }

    private void End()
    {
        _owner = null;
        // CombatReactionController stops the agent again on its next Update if a control is still running.
        if (_stopped && _agent && _agent.enabled && _agent.isOnNavMesh) _agent.isStopped = false;
        _stopped = false;
    }

    private void OnDisable() => End();
}
