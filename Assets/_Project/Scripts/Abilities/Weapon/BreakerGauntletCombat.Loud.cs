using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Etapa 5a (14/11/2026): runtime of the "loud" Manopla and dash boons (<see cref="GauntletLoudBoons"/>).
/// Every extra hit is a derived child of an accepted Gauntlet context and goes through the same area-damage
/// authority (HP, posture, reactions, causal budget); none of them generates Asura. Pending children are
/// cancelled with the rest of the Gauntlet's future work (death, weapon swap, end of encounter).
/// </summary>
public sealed partial class BreakerGauntletCombat
{
    private static readonly Color ChainColor = new Color(.35f, .85f, 1f);
    private static readonly Color TrailColor = new Color(.45f, .8f, 1f);
    private static readonly Color MagnetColor = new Color(.75f, .45f, 1f);
    private static readonly Color AftershockColor = new Color(1f, .7f, .25f);
    private static readonly Color ColossalColor = new Color(1f, .45f, .2f);
    private static readonly Color DashBlastColor = new Color(.55f, .95f, 1f);
    private static readonly Color PhantomColor = new Color(.8f, .5f, 1f);

    // Avanço em Cadeia
    private int _chainCharges;
    private float _chainUntil;
    private Actor _chainTarget;
    private bool _chainRequested, _castIsChain, _castDamaged;
    // Rastro Elétrico / Abalo Aéreo / Abalo Magnético
    private Vector3 _castStart, _leapDirection;
    private float _leapDistance;
    private bool _leapImmune;
    private Transform _visualRoot;
    private Vector3 _visualRest;
    private CombatGroundRing _magnetRing;
    private readonly Dictionary<SoftGroupingService, float> _magnetPulled = new Dictionary<SoftGroupingService, float>();
    // Passo Fantasma
    private sealed class PhantomMark { public float Until; public CombatGroundRing Ring; }
    private readonly Dictionary<Actor, PhantomMark> _phantomMarks = new Dictionary<Actor, PhantomMark>();
    private readonly Collider[] _loudHits = new Collider[64];

    /// <summary>Avanço em Cadeia: Q can be pressed again (no cooldown) while this is true.</summary>
    public bool CanChainAdvance => _chainCharges > 0 && Time.time <= _chainUntil && !IsExecuting && IsEquipped;
    public int ChainChargesLeft => CanChainAdvance ? _chainCharges : 0;
    internal int PhantomMarkCount => _phantomMarks.Count;
    /// <summary>Test seam: a fixed Abalo Aéreo landing request instead of the cursor.</summary>
    internal Vector3? LeapTargetOverride { get; set; }
    internal bool IsPhantomMarked(Actor actor) => actor && _phantomMarks.ContainsKey(actor);

    internal bool TryChainAdvance(BreakerGauntletAbility ability)
    {
        if (!CanChainAdvance || !ability || !_weapon || System.Array.IndexOf(_weapon.abilities, ability) != (int)GauntletActionSlot.Q) return false;
        // Prefer the next enemy over the one already in reach; fall back to it when it is alone.
        Actor target = FusionChainTarget() ?? NearestLivingEnemy(transform.position, GauntletLoudBoons.ChainRange, 2f) ??
            NearestLivingEnemy(transform.position, GauntletLoudBoons.ChainRange, 0f);
        if (!target) return false;
        int left = _chainCharges - 1;
        _chainTarget = target; _chainRequested = true;
        if (!TryBeginCast(ability, false)) { _chainTarget = null; _chainRequested = false; _chainTargetMarked = false; return false; }
        _chainCharges = left;
        return true;
    }

    // Called once when Execute starts, after the cast faced the cursor.
    private void BeginLoudCast(ref Vector3 direction, ref float advance)
    {
        _castStart = transform.position; _castDamaged = false;
        _castIsChain = _chainRequested; _chainRequested = false;
        if (_snapshot.Slot == GauntletActionSlot.Q && !_castIsChain) _chainCharges = 0;
        if (_castIsChain && _chainTarget && !_chainTarget.IsDead)
        {
            Vector3 toTarget = _chainTarget.transform.position - transform.position; toTarget.y = 0f;
            if (toTarget.sqrMagnitude > .01f)
            {
                direction = toTarget.normalized;
                transform.rotation = Quaternion.LookRotation(direction);
                advance = Mathf.Clamp(toTarget.magnitude - GauntletLoudBoons.ChainStopShort, 0f, GauntletLoudBoons.ChainRange);
            }
        }
        _chainTarget = null;
        if (_snapshot.Meteor) BeginLeap(ref direction);
        if (_snapshot.MagnetShock)
        {
            _magnetPulled.Clear();
            if (!BeginScaleMagnet())
            {
                _magnetRing = CombatGroundRing.Create(null, "Abalo Magnético", MagnetColor);
                _magnetRing.Draw(transform.position, GauntletLoudBoons.MagnetRadius, .12f);
            }
        }
    }

    private void BeginLeap(ref Vector3 direction)
    {
        Vector3 target = transform.position + direction * GauntletLoudBoons.MeteorRange;
        Camera camera = Camera.main;
        if (LeapTargetOverride.HasValue) target = LeapTargetOverride.Value;
        else if (camera)
        {
            Ray ray = camera.ScreenPointToRay(PointerPosition());
            if (new Plane(Vector3.up, transform.position).Raycast(ray, out float hit)) target = ray.GetPoint(hit);
        }
        Vector3 offset = target - transform.position; offset.y = 0f;
        if (offset.sqrMagnitude < .01f) offset = direction;
        offset = Vector3.ClampMagnitude(offset, GauntletLoudBoons.MeteorRange);
        Vector3 landing = transform.position + offset;
        if (_agent && _agent.enabled && _agent.isOnNavMesh && _agent.Raycast(landing, out NavMeshHit edge)) landing = edge.position;
        Vector3 travel = landing - transform.position; travel.y = 0f;
        _leapDistance = travel.magnitude;
        _leapDirection = _leapDistance > .01f ? travel / _leapDistance : direction;
        direction = _leapDirection;
        transform.rotation = Quaternion.LookRotation(_leapDirection);
        if (_player) { _player.AddDamageImmunity(this); _leapImmune = true; }
        CacheVisualRoot();
    }

    private static Vector3 PointerPosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null) return UnityEngine.InputSystem.Mouse.current.position.ReadValue();
#endif
        return Input.mousePosition;
    }

    private void CacheVisualRoot()
    {
        if (_visualRoot) return;
        var skin = GetComponentInChildren<SkinnedMeshRenderer>();
        if (skin && skin.transform.parent && skin.transform.parent != transform) _visualRoot = skin.transform.parent;
        if (_visualRoot) _visualRest = _visualRoot.localPosition;
    }

    // Called every cast frame after the native advance.
    private void TickLoudCast(float delta, float elapsed)
    {
        if (_snapshot.Hurricane)
        {
            transform.Rotate(0f, GauntletLoudBoons.HurricaneSpinDegreesPerSecond * delta, 0f, Space.World);
            if (TryGetComponent(out CharControlScript control) && control.DirectMovementEnabled)
            {
                Vector3 move = control.ConfiguredMovementDirection; move.y = 0f;
                if (move.sqrMagnitude > .0001f) MoveBody(move.normalized * GauntletLoudBoons.HurricaneMoveSpeed * delta);
            }
        }
        if (_snapshot.Meteor && elapsed <= _snapshot.LeadTime + delta)
        {
            float before = Mathf.Clamp01((elapsed - delta) / _snapshot.LeadTime);
            float now = Mathf.Clamp01(elapsed / _snapshot.LeadTime);
            if (now > before) MoveBody(_leapDirection * _leapDistance * (now - before));
            if (_visualRoot) _visualRoot.localPosition = _visualRest + Vector3.up * (4f * GauntletLoudBoons.MeteorHeight * now * (1f - now));
            if (now >= 1f) EndLeap();
        }
        if (_snapshot.MagnetShock && elapsed <= _snapshot.LeadTime)
        {
            PullTowardsPlayer(delta);
            if (_magnetRing)
            {
                float t = Mathf.Clamp01(elapsed / _snapshot.LeadTime);
                _magnetRing.Draw(transform.position, Mathf.Lerp(GauntletLoudBoons.MagnetRadius, 1f, t), Mathf.Lerp(.12f, .3f, t));
            }
        }
        else if (_magnetRing) { Destroy(_magnetRing.gameObject); _magnetRing = null; }
        FusionTickCast(delta);
    }

    private void MoveBody(Vector3 offset)
    {
        if (!_agent || !_agent.enabled || !_agent.isOnNavMesh) { transform.position += offset; return; }
        Vector3 destination = transform.position + offset;
        if (_agent.Raycast(destination, out NavMeshHit edge)) destination = edge.position;
        if (!PlayerNavigationMotor.TryMove(_agent, destination - transform.position, true, PlayerMovementSource.Boon))
            _agent.Move(destination - transform.position);
    }

    private void EndLeap()
    {
        if (_visualRoot) _visualRoot.localPosition = _visualRest;
        if (_leapImmune && _player) _player.RemoveDamageImmunity(this);
        _leapImmune = false;
    }

    private void PullTowardsPlayer(float delta)
    {
        Vector3 center = transform.position;
        int count = Physics.OverlapSphereNonAlloc(center, GauntletLoudBoons.MagnetRadius, _loudHits,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        float speed = GauntletLoudBoons.MagnetMaxPull / Mathf.Max(.05f, _snapshot.LeadTime);
        for (int i = 0; i < count; i++)
        {
            Actor enemy = _loudHits[i].GetComponentInParent<Actor>();
            if (!enemy || enemy == _player || enemy.IsDead || !enemy.isActiveAndEnabled) continue;
            if (!enemy.TryGetComponent(out SoftGroupingService locomotion)) continue;
            Vector3 toCenter = center - enemy.transform.position; toCenter.y = 0f;
            float gap = toCenter.magnitude - 1.2f;
            if (gap <= 0f) continue;
            _magnetPulled.TryGetValue(locomotion, out float moved);
            float budget = GauntletLoudBoons.MagnetMaxPull * ResistanceOf(enemy) - moved;
            float step = Mathf.Min(gap, budget, speed * ResistanceOf(enemy) * delta);
            if (step <= 0f) continue;
            _magnetPulled[locomotion] = moved + locomotion.ApplyExternalDisplacement(toCenter.normalized * step).magnitude;
        }
    }

    // Heavy, elite, legendary and boss resist displacement: a quarter of the pull.
    private static float ResistanceOf(Actor enemy)
    {
        if (enemy.TryGetComponent(out CombatReactionController reactions) && reactions.Rank != EnemyRank.Normal) return .25f;
        if (enemy.TryGetComponent(out EnemyVariant variant) && variant.ArchetypeId == ArchetypeId.Heavy) return .25f;
        return 1f;
    }

    // Called from Impact after the native batch of each direct/derived step of a cast.
    private void OnLoudImpact(GauntletImpactContext context, GauntletExecutionSnapshot snapshot, AreaHitStep step,
        bool claimedProducer, int enemiesDamaged)
    {
        if (snapshot == null) return;
        if (snapshot.Slot == GauntletActionSlot.Q && enemiesDamaged > 0) _castDamaged = true;
        FusionOnImpact(context, snapshot, claimedProducer);
        if (!claimedProducer || context == null) return;
        Vector3 feet = transform.position;
        bool scales = UsesScales(snapshot);
        if (snapshot.Aftershocks)
            for (int i = 0; i < GauntletLoudBoons.AftershockRadii.Length; i++)
            {
                float radius = GauntletLoudBoons.AftershockRadii[i];
                var ring = RadialStep(step, radius, GauntletLoudBoons.AftershockFraction);
                bool outer = i == GauntletLoudBoons.AftershockRadii.Length - 1;
                if (scales) _scales.Shock.RingWarning(feet, radius, GauntletLoudBoons.AftershockDelays[i]);
                ScheduleLoudChild(context, GauntletLoudBoons.AftershocksId, ring, snapshot, Matrix4x4.TRS(feet, transform.rotation, Vector3.one),
                    transform.rotation, GauntletLoudBoons.AftershockDelays[i], 1,
                    scales ? () => _scales.Shock.Ring(feet, radius, outer)
                        : () => GauntletImpactVfx.Spawn(feet + Vector3.up * .1f, transform.forward, radius * 2f, radius * 2f, AftershockColor, true, false, 1, true),
                    showEffect: !scales);
            }
        if (snapshot.ColossalFist)
        {
            Vector3 point = feet + transform.forward * GauntletLoudBoons.ColossalDistance;
            var fist = RadialStep(step, GauntletLoudBoons.ColossalRadius, GauntletLoudBoons.ColossalFraction);
            fist.reactionType = HitReactionType.Stagger; fist.hitStrength = HitStrength.Heavy;
            fist.stanceDamage = step.stanceDamage * GauntletLoudBoons.ColossalFraction;
            StartCoroutine(FallingFist(point, transform.rotation, GauntletLoudBoons.ColossalDelay));
            FusionOnColossalFist(context, point);
            ScheduleLoudChild(context, GauntletLoudBoons.ColossalFistId, fist, snapshot, Matrix4x4.TRS(point, transform.rotation, Vector3.one),
                transform.rotation, GauntletLoudBoons.ColossalDelay, 1,
                () => GauntletImpactVfx.Spawn(point + Vector3.up * .1f, transform.forward, GauntletLoudBoons.ColossalRadius * 2f,
                    GauntletLoudBoons.ColossalRadius * 2f, ColossalColor, false, true, 1, true));
        }
    }

    // Called by RestoreCastState while the cast context is still open.
    private void EndLoudCast()
    {
        EndLeap();
        if (_magnetRing) { Destroy(_magnetRing.gameObject); _magnetRing = null; }
        _magnetPulled.Clear();
        var snapshot = _snapshot;
        if (snapshot == null) return;
        if (snapshot.ChainAdvance)
        {
            if (_castDamaged)
            {
                if (!_castIsChain) _chainCharges = GauntletLoudBoons.ChainRecasts;
                _chainUntil = _chainCharges > 0 ? Time.time + GauntletLoudBoons.ChainWindow : 0f;
            }
            else _chainCharges = 0;
        }
        FusionEndCast(snapshot);
        _castIsChain = false;
        if (snapshot.LightningTrail && _castContext != null && _player && !_player.IsDead)
        {
            Vector3 end = transform.position;
            Vector3 path = end - _castStart; path.y = 0f;
            float length = path.magnitude;
            if (length > .6f)
            {
                var steps = snapshot.CopySteps();
                var trail = steps[steps.Count > 0 ? snapshot.LastDirectProducer : 0].Copy();
                trail.hitShape = AreaHitShape.Box; trail.rangeOverride = length; trail.boxSize = new Vector3(GauntletLoudBoons.TrailWidth, 2f, length);
                trail.localOffset = Vector3.zero; trail.delay = 0f;
                trail.damageMultiplier *= GauntletLoudBoons.TrailFraction; trail.stanceDamage *= GauntletLoudBoons.TrailFraction;
                Quiet(trail);
                Quaternion rotation = Quaternion.LookRotation(path / length);
                int pulses = Mathf.Max(1, Mathf.RoundToInt(GauntletLoudBoons.TrailLifetime / GauntletLoudBoons.TrailPulseInterval));
                bool scales = UsesScales(snapshot);
                int strip = scales ? _scales.Trails.Add(_castStart, end, GauntletLoudBoons.TrailWidth, pulses * GauntletLoudBoons.TrailPulseInterval) : 0;
                if (!scales)
                {
                    var line = CombatGroundRing.Create(null, "Rastro Elétrico", TrailColor);
                    line.DrawPath(new[] { _castStart, end }, GauntletLoudBoons.TrailWidth * .6f);
                    Destroy(line.gameObject, GauntletLoudBoons.TrailLifetime);
                }
                ScheduleLoudChild(_castContext, GauntletLoudBoons.LightningTrailId, trail, snapshot, Matrix4x4.TRS(_castStart, rotation, Vector3.one),
                    rotation, GauntletLoudBoons.TrailPulseInterval, pulses, scales ? () => _scales.Trails.Pulse(strip) : null,
                    GauntletImpactOrigin.Persistent, !scales);
                FusionOnTrail(_castContext, _castStart, end);
            }
        }
    }

    private static AreaHitStep RadialStep(AreaHitStep source, float radius, float fraction)
    {
        var step = source.Copy();
        step.hitShape = AreaHitShape.Sphere; step.sphereRadius = radius;
        step.rangeOverride = .01f; step.localOffset = new Vector3(0f, 1f - radius, 0f); step.delay = 0f;
        step.damageMultiplier *= fraction; step.stanceDamage *= fraction;
        Quiet(step);
        return step;
    }

    // Derived hits never launch or throw: only the damage and a light reaction.
    private static void Quiet(AreaHitStep step)
    {
        step.reactionType = HitReactionType.None; step.breakEffect = StanceBreakEffect.None;
        step.pushDistance = 0f; step.knockbackDistance = 0f; step.knockUpHeight = 0f; step.stunDuration = 0f;
    }

    private void ScheduleLoudChild(GauntletImpactContext parent, string producer, AreaHitStep step, GauntletExecutionSnapshot snapshot,
        Matrix4x4 matrix, Quaternion rotation, float delay, int pulses, System.Action onPulse,
        GauntletImpactOrigin origin = GauntletImpactOrigin.Technique, bool showEffect = true)
    {
        if (parent == null || !_contexts.IsValid(parent)) return;
        var child = new PendingChild { Context = _contexts.BeginChild(parent, origin, producer) };
        _children.Add(child);
        child.Routine = StartCoroutine(ExecuteLoudChild(child, step, snapshot.DirectStepCount + 96, delay, matrix, rotation, _weapon, snapshot, pulses, onPulse, showEffect));
    }

    private IEnumerator ExecuteLoudChild(PendingChild child, AreaHitStep step, int index, float delay, Matrix4x4 matrix,
        Quaternion rotation, WeaponScript weapon, GauntletExecutionSnapshot snapshot, int pulses, System.Action onPulse, bool showEffect)
    {
        try
        {
            float elapsed = 0f;
            if (delay == 0f) yield return null;
            for (int pulse = 0; pulse < pulses; pulse++)
            {
                while (elapsed < delay * (pulse + 1))
                { yield return null; if (_player && !_player.IsCombatHitStopped) elapsed += Time.deltaTime; }
                if (!_player || _player.IsDead || !_energyPolicy.IsLive(child.Context)) yield break;
                onPulse?.Invoke();
                SequencedAreaAttackAbility.ApplyHitStep(matrix, rotation, _player, weapon, step,
                    showEffect, snapshot.EffectColor, child.Context, _energyPolicy, index + pulse);
            }
        }
        finally { _energyPolicy.Close(child.Context); _children.Remove(child); }
    }

    // Presentation only: a giant translucent fist falls onto the point where the derived hit lands.
    private IEnumerator FallingFist(Vector3 point, Quaternion rotation, float duration)
    {
        var fist = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fist.name = "Punho Colossal";
        Destroy(fist.GetComponent<Collider>());
        fist.transform.localScale = new Vector3(2.2f, 1.8f, 2.6f);
        var renderer = fist.GetComponent<Renderer>();
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor", ColossalColor);
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 top = point + Vector3.up * 9f, ground = point + Vector3.up * .9f;
        float elapsed = 0f;
        try
        {
            while (elapsed < duration)
            {
                if (!_player || !_player.IsCombatHitStopped) elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                fist.transform.SetPositionAndRotation(Vector3.Lerp(top, ground, t * t), rotation);
                yield return null;
            }
            yield return new WaitForSeconds(.12f);
        }
        finally { Destroy(fist); Destroy(material); }
    }

    // ------------------------------------------------------------------ dash boons

    private bool HasLoud(string id) => _player && _player.RunModifiers?.Expansion.Has(id) == true;

    /// <summary>Called by <see cref="DashScript"/> when a dash displacement ends normally.</summary>
    internal void OnDashFinished(Vector3 start, Vector3 end)
    {
        if (!IsEquipped || _player.IsDead) return;
        if (HasLoud(GauntletLoudBoons.PhantomStepId)) MarkCrossedEnemies(start, end);
        if (!HasLoud(GauntletLoudBoons.BlastDashId)) return;
        var root = BeginBasicExecution();
        if (root == null) return;
        try
        {
            var blast = new AreaHitStep
            {
                hitShape = AreaHitShape.Sphere, sphereRadius = GauntletLoudBoons.BlastRadius, rangeOverride = .01f,
                localOffset = new Vector3(0f, 1f - GauntletLoudBoons.BlastRadius, 0f), damageMultiplier = GauntletLoudBoons.BlastDamageFraction,
                targetLayers = BasicTargetLayers(), reactionType = HitReactionType.Push, hitStrength = HitStrength.Light,
                pushDistance = GauntletLoudBoons.BlastPush, stanceDamage = 6f, breakEffect = StanceBreakEffect.None
            };
            // Detonator (5f.2, not approved yet): without the two BlowHook lines the ring is the one of before.
            if (BlowHook) BlowHook.ForgetStruck();
            ApplyDerived(root, GauntletLoudBoons.BlastDashId, blast, end, transform.rotation);
            if (BlowHook) BlowHook.DetonateStruck();
            FusionDashTrail(root, start, end);
            GauntletImpactVfx.Spawn(end + Vector3.up * .1f, transform.forward, GauntletLoudBoons.BlastRadius * 2f,
                GauntletLoudBoons.BlastRadius * 2f, DashBlastColor, true, false, 1, true);
        }
        finally { _energyPolicy.Close(root); }
    }

    /// <summary>Called after the native batch of each Gauntlet basic contact.</summary>
    /// <param name="reached">Who the round punch reached; null when the box decides it.</param>
    internal void OnBasicImpact(GauntletImpactContext context, Vector3 origin, Vector3 forward, float range, Vector3 box,
        int enemiesDamaged, DashScript dash, HashSet<Actor> reached = null)
    {
        if (!IsEquipped) return;
        if (enemiesDamaged > 0 && dash && HasLoud(GauntletLoudBoons.FightRhythmId))
            dash.ReduceCooldown(gameObject, GauntletLoudBoons.RhythmCooldownCut);
        if (_phantomMarks.Count == 0 || context == null || !_contexts.IsValid(context)) return;
        Vector3 flat = forward; flat.y = 0f;
        if (flat.sqrMagnitude < .0001f) return;
        flat.Normalize();
        Vector3 size = new Vector3(Mathf.Max(1f, box.x), 3f, Mathf.Max(.5f, range));
        Vector3 center = origin + flat * (range * .5f) + Vector3.up * 1.5f;
        int count = Physics.OverlapBoxNonAlloc(center, size * .5f, _loudHits, Quaternion.LookRotation(flat),
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        var struck = new List<Actor>();
        if (reached != null)
        {
            foreach (var enemy in _phantomMarks.Keys) if (enemy && !enemy.IsDead && reached.Contains(enemy)) struck.Add(enemy);
        }
        else for (int i = 0; i < count; i++)
        {
            Actor enemy = _loudHits[i].GetComponentInParent<Actor>();
            if (enemy && !enemy.IsDead && _phantomMarks.ContainsKey(enemy) && !struck.Contains(enemy)) struck.Add(enemy);
        }
        foreach (var enemy in struck)
        {
            ClearMark(enemy);
            var crit = new AreaHitStep
            {
                // Centred half a metre above the feet of the marked enemy.
                hitShape = AreaHitShape.Sphere, sphereRadius = .6f, rangeOverride = .01f, localOffset = new Vector3(0f, -.1f, 0f),
                damageMultiplier = GauntletLoudBoons.PhantomCritFraction, targetLayers = BasicTargetLayers(),
                reactionType = HitReactionType.None, stanceDamage = 0f, breakEffect = StanceBreakEffect.None, pushDistance = 0f
            };
            Vector3 at = enemy.transform.position;
            ApplyDerived(context, GauntletLoudBoons.PhantomStepId, crit, at, Quaternion.LookRotation(flat));
            GauntletImpactVfx.Spawn(at + Vector3.up * 1f, flat, 2.2f, 2.2f, PhantomColor, false, true, 1, true);
        }
    }

    private void ApplyDerived(GauntletImpactContext parent, string producer, AreaHitStep step, Vector3 point, Quaternion rotation)
    {
        var child = _contexts.BeginChild(parent, GauntletImpactOrigin.Technique, producer);
        if (child == null) return;
        try
        {
            SequencedAreaAttackAbility.ApplyHitStep(Matrix4x4.TRS(point, rotation, Vector3.one), rotation, _player, _weapon, step,
                true, step.reactionType == HitReactionType.Push ? DashBlastColor : PhantomColor, child, _energyPolicy, 200);
        }
        finally { _energyPolicy.Close(child); }
    }

    private LayerMask BasicTargetLayers()
    {
        if (_weapon && _weapon.abilities != null)
            foreach (var ability in _weapon.abilities)
                if (ability is BreakerGauntletAbility gauntlet && gauntlet.HitSteps != null && gauntlet.HitSteps.Count > 0 && gauntlet.HitSteps[0] != null)
                    return gauntlet.HitSteps[0].targetLayers;
        return default;
    }

    private void MarkCrossedEnemies(Vector3 start, Vector3 end)
    {
        Vector3 a = start + Vector3.up * .9f, b = end + Vector3.up * .9f;
        int count = Physics.OverlapCapsuleNonAlloc(a, b, GauntletLoudBoons.PhantomWidth, _loudHits,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Actor enemy = _loudHits[i].GetComponentInParent<Actor>();
            if (!enemy || enemy == _player || enemy.IsDead || enemy is PlayerActor) continue;
            if (!_phantomMarks.TryGetValue(enemy, out var mark))
            {
                mark = new PhantomMark { Ring = CombatGroundRing.Create(null, "Passo Fantasma", PhantomColor) };
                _phantomMarks.Add(enemy, mark);
            }
            mark.Until = Time.time + GauntletLoudBoons.PhantomMarkDuration;
            OnPhantomMarked(enemy);
        }
    }

    private void ClearMark(Actor enemy)
    {
        if (!_phantomMarks.TryGetValue(enemy, out var mark)) return;
        if (mark.Ring) Destroy(mark.Ring.gameObject);
        _phantomMarks.Remove(enemy);
    }

    private readonly List<Actor> _expiredMarks = new List<Actor>();
    private void Update()
    {
        UpdateIceMarks();
        if (_phantomMarks.Count == 0) return;
        _expiredMarks.Clear();
        foreach (var pair in _phantomMarks)
        {
            if (!pair.Key || pair.Key.IsDead || Time.time > pair.Value.Until) { _expiredMarks.Add(pair.Key); continue; }
            if (pair.Value.Ring) pair.Value.Ring.Draw(pair.Key.transform.position, .8f + .1f * Mathf.Sin(Time.time * 12f), .14f);
        }
        foreach (var actor in _expiredMarks)
        {
            if (_phantomMarks.TryGetValue(actor, out var mark) && mark.Ring) Destroy(mark.Ring.gameObject);
            _phantomMarks.Remove(actor);
        }
    }

    private void ClearLoudState()
    {
        EndLeap();
        if (_magnetRing) { Destroy(_magnetRing.gameObject); _magnetRing = null; }
        _chainCharges = 0; _chainRequested = false; _chainTarget = null;
        if (_scales) _scales.Advance.ReleaseChain();
        foreach (var mark in _phantomMarks.Values) if (mark.Ring) Destroy(mark.Ring.gameObject);
        _phantomMarks.Clear();
        ClearFusionState();
    }

    private Actor NearestLivingEnemy(Vector3 origin, float radius, float minimumDistance)
    {
        int count = Physics.OverlapSphereNonAlloc(origin, radius, _loudHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        Actor best = null; float nearest = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Actor candidate = _loudHits[i].GetComponentInParent<Actor>();
            if (!candidate || candidate == _player || candidate is PlayerActor || candidate.IsDead || !candidate.isActiveAndEnabled) continue;
            Vector3 flat = candidate.transform.position - origin; flat.y = 0f;
            if (flat.sqrMagnitude < minimumDistance * minimumDistance) continue;
            if (flat.sqrMagnitude < nearest) { nearest = flat.sqrMagnitude; best = candidate; }
        }
        return best;
    }
}
