using System;
using UnityEngine;

/// <summary>
/// Heavy blows of the enemies of one room, as they land: the slam and the stomp of the Heavy, which have the longest warnings of a common
/// enemy. Only the marked circle counts, not the wave that runs from the stomp. Reads what the attacks already publish.
/// </summary>
internal sealed class NoirHeavyBlows
{
    private EnemyCombatActions[] _actions = Array.Empty<EnemyCombatActions>();
    private int[] _seen = Array.Empty<int>();

    /// <summary>Forgets the enemies of before.</summary>
    public void Watch(Actor[] enemies) { _actions = new EnemyCombatActions[enemies.Length]; _seen = new int[enemies.Length]; }

    /// <summary>True while there is a blow that was not told yet.</summary>
    public bool TryTake(Actor[] enemies, out GauntletStrikeArea area)
    {
        for (int i = 0; i < _actions.Length && i < enemies.Length; i++)
        {
            if (!_actions[i] && (!enemies[i] || !enemies[i].TryGetComponent(out _actions[i]))) continue;
            var action = _actions[i]; if (action.ResolvedImpacts == _seen[i]) continue;
            _seen[i] = action.ResolvedImpacts;
            if (action.CurrentKind != EnemyAttackKind.HeavySlam && action.CurrentKind != EnemyAttackKind.Shockwave) continue;
            area = GauntletStrikeArea.Circle(action.AttackCenter, action.transform.forward, 0f, action.AttackRadius); return true;
        }
        area = default; return false;
    }
}
