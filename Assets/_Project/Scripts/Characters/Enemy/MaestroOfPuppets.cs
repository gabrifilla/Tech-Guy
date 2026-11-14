using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Etapa 5d (14/11/2026): the elite becomes the Maestro das Marionetes. Its soldiers (Marionetes) are tied to it by
/// visible threads and never attack on their own: the Maestro orders single strikes (one puppet, 0.8 s warning) and a
/// coordinated strike (every puppet, 1 s warning). A dash started just before a coordinated strike lands makes the
/// Maestro stumble (double damage for 2 s). It keeps its distance and does not attack itself. A lost puppet comes back
/// slowly (one every 12 s while fewer than 3 are standing). When the Maestro falls, the threads are cut and every
/// puppet collapses. Numbers are provisional. All damage goes through the enemies' own attack and the actors' HP.
/// </summary>
public sealed class MaestroOfPuppets : MonoBehaviour
{
    public const int PuppetCount = 5, RefillBelow = 3;
    public const float SingleInterval = 2.5f, SingleWindup = .8f, CoordinatedInterval = 7f, CoordinatedWindup = 1f;
    public const float RefillInterval = 12f, StumbleWindow = .35f, StumbleSeconds = 2f, StumbleMultiplier = 2f;
    public const float KeepAway = 7f, FleeBelow = 5f, PuppetHealthFraction = .6f, PuppetDamageFraction = .7f;
    private static readonly Color Thread = new Color(.85f, .8f, 1f, .8f), Command = new Color(1f, .2f, .2f, 1f), Gold = new Color(1f, .82f, .3f);

    private sealed class Puppet { public Actor Actor; public EnemyAI Ai; public LineRenderer Line; public float RedUntil; }
    private readonly List<Puppet> _puppets = new List<Puppet>();
    private Actor _self;
    private NavMeshAgent _agent;
    private Transform _player;
    private CharControlScript _playerControls;
    private Func<Vector3, Actor> _spawnPuppet;
    private Material _threadMaterial;
    private float _nextSingle, _nextCoordinated, _nextRefill, _strikeAt = -1f, _stumbleUntil;
    private bool _playerWasDashing, _collapsed;
    private System.Random _rng;

    public int LivingPuppets { get { int n = 0; foreach (var p in _puppets) if (p.Actor && !p.Actor.IsDead) n++; return n; } }
    public bool IsStumbling => Time.time < _stumbleUntil;
    public bool CoordinatedPending => _strikeAt >= 0f;

    public static MaestroOfPuppets Attach(Actor elite, IEnumerable<Actor> puppets, Transform player, Func<Vector3, Actor> spawnPuppet, int seed)
    {
        var maestro = elite.gameObject.AddComponent<MaestroOfPuppets>();
        maestro._self = elite; maestro._player = player; maestro._spawnPuppet = spawnPuppet; maestro._rng = new System.Random(seed);
        maestro._agent = elite.GetComponent<NavMeshAgent>();
        maestro._playerControls = player ? player.GetComponent<CharControlScript>() : null;
        // The Maestro attacks only through its puppets: its own AI keeps reactions out of the way.
        if (elite.TryGetComponent(out EnemyAI ai)) ai.enabled = false;
        maestro._threadMaterial = new Material(Shader.Find("Sprites/Default")); // vertex colours: white thread, red order
        foreach (var puppet in puppets) maestro.Bind(puppet, fresh: true);
        float now = Time.time;
        maestro._nextSingle = now + 1.5f; maestro._nextCoordinated = now + 4f; maestro._nextRefill = now + RefillInterval;
        elite.Died += maestro.OnMaestroDied;
        return maestro;
    }

    /// <summary>Ties a puppet to the Maestro: commanded AI, less health and damage, a thread.</summary>
    public void Bind(Actor actor, bool fresh)
    {
        if (!actor || actor == _self) return;
        var puppet = new Puppet { Actor = actor, Ai = actor.GetComponent<EnemyAI>() };
        if (puppet.Ai) { puppet.Ai.SetCommanded(true); puppet.Ai.attackDamage *= PuppetDamageFraction; }
        actor.SetMaxHealth(actor.maxHealth * PuppetHealthFraction);
        if (!fresh && actor.TryGetComponent(out CoinDrop drop)) Destroy(drop); // refills cannot be farmed
        var lineObject = new GameObject("Fio da Marionete");
        lineObject.transform.SetParent(transform, false);
        puppet.Line = lineObject.AddComponent<LineRenderer>();
        puppet.Line.sharedMaterial = _threadMaterial; puppet.Line.positionCount = 2;
        puppet.Line.startWidth = .05f; puppet.Line.endWidth = .03f; puppet.Line.useWorldSpace = true;
        puppet.Line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Tint(actor.gameObject);
        _puppets.Add(puppet);
    }

    private static void Tint(GameObject target)
    {
        var block = new MaterialPropertyBlock();
        foreach (var renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (renderer is LineRenderer || renderer is ParticleSystemRenderer) continue;
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", new Color(.72f, .62f, .9f));
            renderer.SetPropertyBlock(block);
        }
    }

    private bool Live => !_collapsed && _self && !_self.IsDead && _self.isActiveAndEnabled && _player;

    private void Update()
    {
        if (!Live || Time.timeScale <= 0f) return;
        float now = Time.time;
        KeepDistance();
        WatchDash(now);
        if (_strikeAt >= 0f && now > _strikeAt + .1f) _strikeAt = -1f;
        if (now >= _nextCoordinated) { _nextCoordinated = now + CoordinatedInterval; CoordinatedStrike(now); _nextSingle = Mathf.Max(_nextSingle, now + 1.5f); }
        else if (now >= _nextSingle) { _nextSingle = now + SingleInterval; SingleStrike(now); }
        if (now >= _nextRefill) { _nextRefill = now + RefillInterval; if (LivingPuppets < RefillBelow) Refill(); }
        DrawThreads(now);
    }

    /// <summary>Orders one puppet in reach to strike (also used by tests).</summary>
    public bool SingleStrike(float now)
    {
        Puppet best = null; float nearest = float.MaxValue;
        foreach (var puppet in _puppets)
        {
            if (!puppet.Actor || puppet.Actor.IsDead || !puppet.Ai) continue;
            float d = (puppet.Actor.transform.position - _player.position).sqrMagnitude;
            if (d < nearest) { nearest = d; best = puppet; }
        }
        if (best == null || !best.Ai.TryCommandAttack(SingleWindup)) return false;
        best.RedUntil = now + SingleWindup;
        return true;
    }

    /// <summary>Every puppet winds up together and strikes at the same instant (also used by tests).</summary>
    public int CoordinatedStrike(float now)
    {
        int ordered = 0;
        foreach (var puppet in _puppets)
            if (puppet.Actor && !puppet.Actor.IsDead && puppet.Ai && puppet.Ai.TryCommandAttack(CoordinatedWindup))
            { puppet.RedUntil = now + CoordinatedWindup; ordered++; }
        if (ordered > 0) _strikeAt = now + CoordinatedWindup;
        return ordered;
    }

    private void WatchDash(float now)
    {
        bool dashing = _playerControls && _playerControls.isDashing;
        if (dashing && !_playerWasDashing) OnPlayerDash(now);
        _playerWasDashing = dashing;
    }

    /// <summary>A dash just before the coordinated strike lands makes the Maestro stumble (also used by tests).</summary>
    public bool OnPlayerDash(float now)
    {
        if (_strikeAt < 0f || now < _strikeAt - StumbleWindow || now > _strikeAt + .1f || IsStumbling) return false;
        _stumbleUntil = now + StumbleSeconds;
        _self.SetDamageTakenMultiplier(this, StumbleMultiplier);
        CancelInvoke(nameof(EndStumble)); Invoke(nameof(EndStumble), StumbleSeconds);
        DamagePopup.ShowText(_self.transform.position + Vector3.up * 2.4f, "EXPOSTO!", Gold);
        GauntletImpactVfx.Spawn(_self.transform.position + Vector3.up * .1f, transform.forward, 2.6f, 2.6f, Gold, true, false, 1, true);
        return true;
    }

    private void EndStumble() { if (_self) _self.RemoveDamageTakenMultiplier(this); }

    private void KeepDistance()
    {
        if (!_agent || !_agent.enabled || !_agent.isOnNavMesh || _agent.isStopped || IsStumbling) return;
        Vector3 away = transform.position - _player.position; away.y = 0f;
        float distance = away.magnitude;
        if (distance < .01f) away = Vector3.forward; else away /= distance;
        if (distance < FleeBelow || distance > KeepAway + 2f)
        {
            Vector3 target = _player.position + away * KeepAway;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 3f, NavMesh.AllAreas)) _agent.SetDestination(hit.position);
        }
        else if (_agent.hasPath && _agent.remainingDistance < .5f) _agent.ResetPath();
        Vector3 look = _player.position - transform.position; look.y = 0f;
        if (look.sqrMagnitude > .01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 6f);
    }

    private void Refill()
    {
        if (_spawnPuppet == null) return;
        Vector3 offset = Quaternion.Euler(0f, (float)_rng.NextDouble() * 360f, 0f) * Vector3.forward * 2f;
        var actor = _spawnPuppet(transform.position + offset);
        if (!actor) return;
        Bind(actor, fresh: false);
        DamagePopup.ShowText(actor.transform.position + Vector3.up * 2f, "MARIONETE", Thread);
    }

    private void DrawThreads(float now)
    {
        Vector3 hands = transform.position + Vector3.up * 2.2f;
        foreach (var puppet in _puppets)
        {
            if (!puppet.Line) continue;
            bool alive = puppet.Actor && !puppet.Actor.IsDead && puppet.Actor.isActiveAndEnabled;
            puppet.Line.enabled = alive;
            if (!alive) continue;
            bool red = now < puppet.RedUntil;
            puppet.Line.startColor = puppet.Line.endColor = red ? Command : Thread;
            puppet.Line.startWidth = red ? .12f : .05f;
            puppet.Line.SetPosition(0, hands);
            puppet.Line.SetPosition(1, puppet.Actor.transform.position + Vector3.up * 1.7f);
        }
    }

    /// <summary>The threads are cut: every puppet collapses at once.</summary>
    private void OnMaestroDied(Actor _)
    {
        if (_collapsed) return;
        _collapsed = true;
        foreach (var puppet in _puppets)
        {
            if (puppet.Line) Destroy(puppet.Line.gameObject);
            if (puppet.Actor && !puppet.Actor.IsDead) puppet.Actor.TakeDamage(puppet.Actor.maxHealth * 100f);
        }
        if (_self) DamagePopup.ShowText(_self.transform.position + Vector3.up * 2.6f, "FIOS CORTADOS", Thread);
    }

    private void OnDestroy()
    {
        if (_self) { _self.Died -= OnMaestroDied; _self.RemoveDamageTakenMultiplier(this); }
        foreach (var puppet in _puppets) if (puppet.Line) Destroy(puppet.Line.gameObject);
        if (_threadMaterial) Destroy(_threadMaterial);
    }
}
