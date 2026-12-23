using System.Collections.Generic;
using UnityEngine;

/// <summary>Finds who the Asura may lock: living enemies within reach, with no wall between the two chests.</summary>
internal sealed class AsuraTargetScanner
{
    private Collider[] _hits = new Collider[64];
    private RaycastHit[] _line = new RaycastHit[32];
    private readonly HashSet<Actor> _seen = new HashSet<Actor>();

    public static bool IsTarget(Actor actor)
        => actor && !(actor is PlayerActor) && !actor.IsDead && actor.isActiveAndEnabled && actor.Affiliation == CombatAffiliation.Enemy;

    /// <summary>Boss 3, elite or legendary 2, Heavy 1, everyone else 0.</summary>
    public static int Tier(Actor actor)
    {
        if (actor.GetComponent<SectorBoss>() || actor.GetComponent<MaestroOfPuppets>()) return 3;
        if (actor.TryGetComponent(out CombatReactionController reactions))
        {
            if (reactions.Rank == EnemyRank.Boss) return 3;
            if (reactions.Rank != EnemyRank.Normal) return 2;
        }
        return actor.TryGetComponent(out EnemyVariant variant) && variant.ArchetypeId == ArchetypeId.Heavy ? 1 : 0;
    }

    public bool Any(Vector3 center, float range, float chest) => Collect(center, range, chest, null, true) > 0;
    public void Find(Vector3 center, float range, float chest, List<Actor> found) => Collect(center, range, chest, found, false);

    private int Collect(Vector3 center, float range, float chest, List<Actor> found, bool firstOnly)
    {
        found?.Clear(); _seen.Clear();
        Vector3 from = center + Vector3.up * chest;
        int count;
        // One extra metre: reach is measured on the floor, the query is a sphere.
        while ((count = Physics.OverlapSphereNonAlloc(from, range + 1f, _hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) == _hits.Length)
            _hits = new Collider[_hits.Length * 2];
        int total = 0;
        for (int i = 0; i < count; i++)
        {
            Actor actor = _hits[i].GetComponentInParent<Actor>();
            if (!IsTarget(actor) || !_seen.Add(actor)) continue;
            Vector3 flat = actor.transform.position - center; flat.y = 0f;
            if (flat.sqrMagnitude > range * range || !HasLine(from, actor.transform.position + Vector3.up * chest)) continue;
            total++;
            if (firstOnly) return total;
            found.Add(actor);
        }
        return total;
    }

    /// <summary>Walls block; bodies do not (same rule as the enemies' own shots).</summary>
    public bool HasLine(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from; float distance = delta.magnitude;
        if (distance < .01f) return true;
        int count;
        while ((count = Physics.RaycastNonAlloc(from, delta / distance, _line, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == _line.Length)
            _line = new RaycastHit[_line.Length * 2];
        for (int i = 0; i < count; i++)
            if (!_line[i].collider.GetComponentInParent<Actor>()) return false;
        return true;
    }
}
