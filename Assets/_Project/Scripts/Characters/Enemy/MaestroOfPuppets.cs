using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Etapa 5d (14/11/2026), revised after the playtest the same day: the elite Maestro das Marionetes.
/// <para>Decision (a small state machine, see the game-ai skill):</para>
/// <list type="bullet">
/// <item><b>Reposition</b> — every 0.8 s it scores candidate spots (keep ~6.5 m from the player, keep puppets between,
/// stay away from walls and corners, do not run far) and walks to the best one, slower than the player.</item>
/// <item><b>Conduct</b> — every order plants its feet (0.5 s for a single strike, 1.2 s for a coordinated one): that is
/// the window to reach it.</item>
/// <item><b>Cornered</b> — with the player within 3 m it stops conducting, calls the two nearest puppets to its side
/// and side-steps along the wall; it is reachable, not a runner.</item>
/// </list>
/// Puppets never act alone. Between orders they keep a ring around the player (they follow you around the room).
/// Orders: a single strike every 1.6 s (lunge from 2.5–4.5 m, punch when closer) and a coordinated strike every 6 s
/// (threads go red for 0.7 s, then every puppet lunges together). A dash started just before the coordinated strike
/// lands exposes the Maestro (double damage for 2 s). When the Maestro falls, every puppet collapses. Provisional numbers.
/// </summary>
public sealed class MaestroOfPuppets : MonoBehaviour
{
    public const int PuppetCount = 5, RefillBelow = 3;
    public const float SingleInterval = 1.6f, SinglePrepare = .45f, CoordinatedInterval = 6f, CoordinatedPrepare = .7f;
    /// <summary>Total warning of the coordinated strike: red threads, then the lunge's own wind-up.</summary>
    public static float CoordinatedWindup => CoordinatedPrepare + EnemyCombatActions.LungeWindup;
    public const float RefillInterval = 12f, StumbleWindow = .35f, StumbleSeconds = 2f, StumbleMultiplier = 2f;
    public const float PreferredDistance = 6.5f, CorneredDistance = 3f, MaestroSpeed = 3.2f, RingRadius = 3.2f;
    public const float PuppetHealthFraction = .8f, PuppetDamageFraction = 1f, RethinkInterval = .8f;
    private static readonly Color Thread = new Color(.85f, .8f, 1f, .8f), Command = new Color(1f, .2f, .2f, 1f), Gold = new Color(1f, .82f, .3f);

    private enum State { Reposition, Conduct, Cornered }
    private sealed class Puppet { public Actor Actor; public EnemyAI Ai; public LineRenderer Line; public float RedUntil; public bool Guard; }
    private readonly List<Puppet> _puppets = new List<Puppet>();
    private Actor _self;
    private EnemyAI _ai;
    private NavMeshAgent _agent;
    private Transform _player;
    private CharControlScript _playerControls;
    private Func<Vector3, Actor> _spawnPuppet;
    private Material _threadMaterial;
    private State _state = State.Reposition;
    private float _nextSingle, _nextCoordinated, _nextRefill, _nextThink, _stateUntil, _strikeAt = -1f, _stumbleUntil;
    private readonly List<(Puppet puppet, EnemyAttackKind kind, float at)> _pendingOrders = new List<(Puppet, EnemyAttackKind, float)>();
    private bool _playerWasDashing, _collapsed;
    private System.Random _rng;

    public int LivingPuppets { get { int n = 0; foreach (var p in _puppets) if (Alive(p)) n++; return n; } }
    public bool IsStumbling => Time.time < _stumbleUntil;
    public bool CoordinatedPending => _strikeAt >= 0f;
    public string CurrentState => _state.ToString();

    public static MaestroOfPuppets Attach(Actor elite, IEnumerable<Actor> puppets, Transform player, Func<Vector3, Actor> spawnPuppet, int seed)
    {
        var maestro = elite.gameObject.AddComponent<MaestroOfPuppets>();
        maestro._self = elite; maestro._player = player; maestro._spawnPuppet = spawnPuppet; maestro._rng = new System.Random(seed);
        maestro._agent = elite.GetComponent<NavMeshAgent>();
        maestro._ai = elite.GetComponent<EnemyAI>();
        maestro._playerControls = player ? player.GetComponent<CharControlScript>() : null;
        // The Maestro attacks only through its puppets; its AI only walks where the Maestro decides (and animates).
        if (maestro._ai) maestro._ai.SetCommanded(true);
        if (maestro._agent) maestro._agent.speed = MaestroSpeed;
        maestro._threadMaterial = new Material(Shader.Find("Sprites/Default")); // vertex colours: white thread, red order
        foreach (var puppet in puppets) maestro.Bind(puppet, fresh: true);
        float now = Time.time;
        maestro._nextSingle = now + 1.2f; maestro._nextCoordinated = now + 3.5f; maestro._nextRefill = now + RefillInterval;
        elite.Died += maestro.OnMaestroDied;
        return maestro;
    }

    /// <summary>Ties a puppet to the Maestro: commanded AI, a thread.</summary>
    public void Bind(Actor actor, bool fresh)
    {
        if (!actor || actor == _self) return;
        var puppet = new Puppet { Actor = actor, Ai = actor.GetComponent<EnemyAI>() };
        if (puppet.Ai)
        {
            puppet.Ai.SetCommanded(true); puppet.Ai.attackDamage *= PuppetDamageFraction;
            // Each puppet walks to its own ring slot; local avoidance packed them around the player in a gridlock.
            if (puppet.Ai.agent) puppet.Ai.agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        }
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

    private static bool Alive(Puppet p) => p.Actor && !p.Actor.IsDead && p.Actor.isActiveAndEnabled;
    private bool Live => !_collapsed && _self && !_self.IsDead && _self.isActiveAndEnabled && _player;
    private float PlayerDistance { get { Vector3 d = transform.position - _player.position; d.y = 0f; return d.magnitude; } }

    private void Update()
    {
        if (!Live || Time.timeScale <= 0f) return;
        float now = Time.time;
        // The elite's haste modifier keeps writing its own speed: the Maestro walks slower than the player.
        if (_agent && !Mathf.Approximately(_agent.speed, MaestroSpeed)) _agent.speed = MaestroSpeed;
        WatchDash(now);
        IssuePendingOrders(now);
        if (_strikeAt >= 0f && now > _strikeAt + .1f) _strikeAt = -1f;

        // --- decide ---
        bool cornered = PlayerDistance < CorneredDistance;
        if (_state == State.Conduct && now >= _stateUntil) _state = State.Reposition;
        if (_state != State.Conduct) _state = cornered ? State.Cornered : State.Reposition;
        if (_state != State.Cornered)
        {
            if (now >= _nextCoordinated) { _nextCoordinated = now + CoordinatedInterval; _nextSingle = Mathf.Max(_nextSingle, now + 1.8f); CoordinatedStrike(now); }
            else if (now >= _nextSingle) { _nextSingle = now + SingleInterval; SingleStrike(now); }
        }
        if (now >= _nextRefill) { _nextRefill = now + RefillInterval; if (LivingPuppets < RefillBelow) Refill(); }

        // --- act ---
        if (now >= _nextThink || _state == State.Cornered) { _nextThink = now + RethinkInterval; Think(); }
        AssignPuppetPosts();
        DrawThreads(now);
    }

    private void Think()
    {
        if (!_ai) return;
        if (_state == State.Conduct || IsStumbling) { _ai.SetCommandedPost(transform.position); return; }
        _ai.SetCommandedPost(BestSpot());
    }

    /// <summary>Utility scoring of candidate spots (public for tests): higher is better.</summary>
    public float Score(Vector3 spot)
    {
        Vector3 toSpot = spot - _player.position; toSpot.y = 0f;
        float distance = toSpot.magnitude;
        float score = -Mathf.Abs(distance - PreferredDistance) * 1.2f;
        // Puppets between the player and the spot act as a shield.
        int shield = 0;
        foreach (var p in _puppets)
        {
            if (!Alive(p)) continue;
            Vector3 toPuppet = p.Actor.transform.position - _player.position; toPuppet.y = 0f;
            if (toPuppet.magnitude < distance && distance > .1f && Vector3.Dot(toPuppet.normalized, toSpot / distance) > .7f) shield++;
        }
        score += Mathf.Min(shield, 3) * .8f;
        // Stay out of corners and off the walls: the distance to the nearest NavMesh edge.
        if (NavMesh.FindClosestEdge(spot, out NavMeshHit edge, NavMesh.AllAreas)) score += Mathf.Min(edge.distance, 3f) * .7f;
        // Do not cross the whole room for a small gain.
        Vector3 travel = spot - transform.position; travel.y = 0f;
        score -= travel.magnitude * .15f;
        return score;
    }

    private Vector3 BestSpot()
    {
        Vector3 best = transform.position; float bestScore = Score(best);
        Vector3 away = transform.position - _player.position; away.y = 0f;
        float baseAngle = away.sqrMagnitude > .01f ? Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg : 0f;
        for (int i = 0; i < 10; i++)
        {
            float angle = baseAngle + (i - 4.5f) * 36f;
            float radius = PreferredDistance + (i % 2 == 0 ? -1f : 1f);
            Vector3 candidate = _player.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
            float score = Score(hit.position);
            if (score > bestScore) { bestScore = score; best = hit.position; }
        }
        if (_state == State.Cornered)
        {
            // Cornered: a short side-step along the wall, never a long sprint.
            Vector3 side = Vector3.Cross(Vector3.up, away.sqrMagnitude > .01f ? away.normalized : transform.forward);
            if (_rng.NextDouble() < .5) side = -side;
            if (NavMesh.SamplePosition(transform.position + side * 2.5f, out NavMeshHit step, 1.5f, NavMesh.AllAreas)) best = step.position;
        }
        return best;
    }

    // Between orders every puppet keeps a ring slot around the player; when cornered the two nearest guard the Maestro.
    private void AssignPuppetPosts()
    {
        var living = new List<Puppet>();
        foreach (var p in _puppets) { p.Guard = false; if (Alive(p) && p.Ai) living.Add(p); }
        if (living.Count == 0) return;
        if (_state == State.Cornered)
        {
            living.Sort((a, b) => (a.Actor.transform.position - transform.position).sqrMagnitude.CompareTo((b.Actor.transform.position - transform.position).sqrMagnitude));
            Vector3 toPlayer = _player.position - transform.position; toPlayer.y = 0f; toPlayer = toPlayer.sqrMagnitude > .01f ? toPlayer.normalized : transform.forward;
            for (int i = 0; i < Mathf.Min(2, living.Count); i++)
            {
                living[i].Guard = true;
                Vector3 side = Vector3.Cross(Vector3.up, toPlayer) * (i == 0 ? .9f : -.9f);
                living[i].Ai.SetCommandedPost(transform.position + toPlayer * 1.4f + side);
            }
        }
        // Ring: slot angles start on the Maestro's side so the circle closes in from there.
        Vector3 fromPlayer = transform.position - _player.position; fromPlayer.y = 0f;
        float start = fromPlayer.sqrMagnitude > .01f ? Mathf.Atan2(fromPlayer.x, fromPlayer.z) * Mathf.Rad2Deg : 0f;
        var ring = living.FindAll(p => !p.Guard);
        ring.Sort((a, b) => Angle(a).CompareTo(Angle(b)));
        for (int i = 0; i < ring.Count; i++)
        {
            float angle = start + 360f * (i + .5f) / ring.Count;
            ring[i].Ai.SetCommandedPost(_player.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * RingRadius);
        }
    }

    private float Angle(Puppet p)
    {
        Vector3 d = p.Actor.transform.position - _player.position;
        return Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f);
    }

    private void Conduct(float now, float seconds)
    {
        _state = State.Conduct; _stateUntil = Mathf.Max(_stateUntil, now + seconds);
        if (_ai) _ai.SetCommandedPost(transform.position);
        if (_agent && _agent.isOnNavMesh) _agent.ResetPath();
    }

    /// <summary>One puppet strikes: a lunge from 2.5–4.5 m, a punch when closer (also used by tests).</summary>
    public bool SingleStrike(float now)
    {
        Puppet best = null; float bestScore = float.MinValue;
        foreach (var p in _puppets)
        {
            if (!Alive(p) || !p.Ai || p.Guard || IsOrdered(p)) continue;
            float d = Vector3.Distance(p.Actor.transform.position, _player.position);
            float score = d >= EnemyCombatActions.LungeMinDistance && d <= EnemyCombatActions.LungeMaxDistance ? 2f - d * .1f : 1.5f - d * .3f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        if (best == null) return false;
        float distance = Vector3.Distance(best.Actor.transform.position, _player.position);
        var kind = distance >= EnemyCombatActions.LungeMinDistance ? EnemyAttackKind.Lunge : EnemyAttackKind.Punch;
        best.RedUntil = now + SinglePrepare + .4f;
        _pendingOrders.Add((best, kind, now + SinglePrepare));
        Conduct(now, SinglePrepare + .1f);
        return true;
    }

    /// <summary>Threads go red together, then every puppet lunges at once (also used by tests). Returns the puppets ordered.</summary>
    public int CoordinatedStrike(float now)
    {
        int ordered = 0;
        foreach (var p in _puppets)
        {
            if (!Alive(p) || !p.Ai || p.Guard || IsOrdered(p)) continue;
            p.RedUntil = now + CoordinatedWindup;
            _pendingOrders.Add((p, EnemyAttackKind.Lunge, now + CoordinatedPrepare));
            ordered++;
        }
        if (ordered > 0) { _strikeAt = now + CoordinatedWindup; Conduct(now, CoordinatedWindup + .2f); }
        return ordered;
    }

    private bool IsOrdered(Puppet p) { foreach (var o in _pendingOrders) if (o.puppet == p) return true; return false; }

    private void IssuePendingOrders(float now)
    {
        for (int i = _pendingOrders.Count - 1; i >= 0; i--)
        {
            var order = _pendingOrders[i];
            if (now < order.at) continue;
            _pendingOrders.RemoveAt(i);
            if (!Alive(order.puppet) || !order.puppet.Ai) continue;
            // Too close for a lunge: a short punch instead, keeping the same beat.
            float d = Vector3.Distance(order.puppet.Actor.transform.position, _player.position);
            var kind = order.kind == EnemyAttackKind.Lunge && d < 1.6f ? EnemyAttackKind.Punch : order.kind;
            order.puppet.Ai.TryCommandAttack(kind, kind == EnemyAttackKind.Punch ? .3f : EnemyCombatActions.LungeWindup);
        }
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
        if (_ai) _ai.SetCommandedPost(transform.position);
        DamagePopup.ShowText(_self.transform.position + Vector3.up * 2.4f, "EXPOSTO!", Gold);
        GauntletImpactVfx.Spawn(_self.transform.position + Vector3.up * .1f, transform.forward, 2.6f, 2.6f, Gold, true, false, 1, true);
        return true;
    }

    private void EndStumble() { if (_self) _self.RemoveDamageTakenMultiplier(this); }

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
            bool alive = Alive(puppet);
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
        _pendingOrders.Clear();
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
