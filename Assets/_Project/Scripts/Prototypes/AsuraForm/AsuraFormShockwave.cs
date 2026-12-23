using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The wave of the entrance on the enemies: no damage, no energy, no hit counted. Common enemies fall and slide away
/// through the existing posture break; the Heavy and elites only stagger; a boss ignores it.
/// </summary>
public sealed class AsuraFormShockwave
{
    private const float SlideSeconds = .32f;

    private struct Slide { public CombatReactionController Body; public NavMeshAgent Agent; public Vector3 Direction; public float Distance, Travelled; }

    private readonly Collider[] _near = new Collider[96];
    private readonly HashSet<CombatReactionController> _seen = new HashSet<CombatReactionController>();
    private readonly List<Slide> _slides = new List<Slide>();
    private float _elapsed;

    public void Release(Vector3 center, float radius, float push)
    {
        _seen.Clear(); _slides.Clear(); _elapsed = 0f;
        int count = Physics.OverlapSphereNonAlloc(center, radius, _near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            var body = _near[i].GetComponentInParent<CombatReactionController>(); _near[i] = null;
            if (!body || !_seen.Add(body) || body.Rank == EnemyRank.Boss || body.Category == ReactionCategory.Boss) continue;
            if (!body.TryGetComponent(out Actor actor) || actor is PlayerActor || actor.IsDead) continue;
            Vector3 away = body.transform.position - center; away.y = 0f;
            float distance = away.magnitude;
            Vector3 direction = distance > .01f ? away / distance : Vector3.forward;
            Vector3 point = body.transform.position + Vector3.up;
            bool sturdy = body.Rank != EnemyRank.Normal ||
                body.TryGetComponent(out EnemyVariant variant) && variant.ArchetypeId == ArchetypeId.Heavy;
            // No attacker: a break credited to the player would add his own hit-stop on top of the entrance.
            if (sturdy)
            {
                body.ApplyReaction(new HitReactionRequest(null, point, direction, HitReactionType.Stagger, HitStrength.Heavy, 0f, StanceBreakEffect.None));
                continue;
            }
            body.ApplyReaction(new HitReactionRequest(null, point, direction, HitReactionType.Push, HitStrength.Heavy, 100000f, StanceBreakEffect.Knockdown));
            if (body.TryGetComponent(out NavMeshAgent agent))
                _slides.Add(new Slide { Body = body, Agent = agent, Direction = direction, Distance = push * Mathf.Lerp(1f, .45f, distance / Mathf.Max(.1f, radius)) });
        }
    }

    /// <summary>Slides the fallen over the navigation mesh, which stops them at walls. Game time.</summary>
    public void Tick(float delta)
    {
        if (_slides.Count == 0 || delta <= 0f) return;
        _elapsed += delta;
        float t = Mathf.Clamp01(_elapsed / SlideSeconds), eased = 1f - (1f - t) * (1f - t);
        for (int i = 0; i < _slides.Count; i++)
        {
            var slide = _slides[i];
            if (!slide.Body || !slide.Agent || !slide.Agent.enabled || !slide.Agent.isOnNavMesh) continue;
            float target = slide.Distance * eased;
            slide.Agent.Move(slide.Direction * (target - slide.Travelled));
            slide.Travelled = target; _slides[i] = slide;
        }
        if (t >= 1f) _slides.Clear();
    }

    public void Stop() => _slides.Clear();
}
