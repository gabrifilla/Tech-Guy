using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Etapa 5b (14/11/2026): runtime of the Manopla fusions (<see cref="GauntletFusions"/>). Like the loud boons, every
/// extra hit is a derived child of an accepted Gauntlet context and goes through the same area-damage authority; none
/// generates Asura, and pending children die with the rest of the Gauntlet's future work. Ice uses the element status
/// of <see cref="ProtocolRuntime"/>, so freezing respects the Heavy/Elite/Boss slow caps and ends with the encounter.
/// Tempestade Titânica has no code here: its acquisition grants the Conductor and Detonation protocols.
/// </summary>
public sealed partial class BreakerGauntletCombat
{
    private static readonly Color FireColor = new Color(1f, .42f, .12f);
    private static readonly Color IceColor = new Color(.55f, .9f, 1f);
    private static readonly Color BoltColor = new Color(.75f, .9f, 1f);

    private struct RainPoint { public Vector3 Point; public float Time; }
    private readonly List<RainPoint> _rainPoints = new List<RainPoint>();
    private readonly HashSet<Actor> _cycloneFrozen = new HashSet<Actor>();
    private sealed class IceMark { public float Until; public CombatGroundRing Ring; }
    private readonly Dictionary<Actor, IceMark> _iceMarks = new Dictionary<Actor, IceMark>();
    private bool _chainTargetMarked;
    private bool _hasLastTrail;
    private Vector3 _lastTrailMid;
    private float _lastTrailTime;

    internal int RainPointCount => _rainPoints.Count;
    internal bool HasFusion(string id) => HasLoud(id);

    // ------------------------------------------------------------------ shared helpers

    private AreaHitStep FusionZone(float radius, float fraction)
        => new AreaHitStep
        {
            hitShape = AreaHitShape.Sphere, sphereRadius = radius, rangeOverride = .01f, localOffset = new Vector3(0f, 1f - radius, 0f),
            damageMultiplier = fraction, targetLayers = BasicTargetLayers(), reactionType = HitReactionType.None,
            hitStrength = HitStrength.Light, stanceDamage = 2f, breakEffect = StanceBreakEffect.None
        };

    private void ScheduleFusionChild(GauntletImpactContext parent, string producer, AreaHitStep step, Matrix4x4 matrix,
        Quaternion rotation, float delay, int pulses, Color color, System.Action onPulse, GauntletImpactOrigin origin)
    {
        if (parent == null || !_contexts.IsValid(parent)) return;
        var child = new PendingChild { Context = _contexts.BeginChild(parent, origin, producer) };
        if (child.Context == null) return;
        _children.Add(child);
        child.Routine = StartCoroutine(ExecuteFusionChild(child, step, delay, matrix, rotation, _weapon, pulses, color, onPulse));
    }

    private IEnumerator ExecuteFusionChild(PendingChild child, AreaHitStep step, float delay, Matrix4x4 matrix,
        Quaternion rotation, WeaponScript weapon, int pulses, Color color, System.Action onPulse)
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
                SequencedAreaAttackAbility.ApplyHitStep(matrix, rotation, _player, weapon, step, true, color, child.Context, _energyPolicy, 300 + pulse);
            }
        }
        finally { _energyPolicy.Close(child.Context); _children.Remove(child); }
    }

    private bool Chill(Actor enemy, float duration)
    {
        if (!enemy || enemy.IsDead || !TryGetComponent(out ProtocolRuntime runtime) || !runtime.ApplyFusionChill(enemy, duration)) return false;
        if (!_iceMarks.TryGetValue(enemy, out var mark))
        {
            mark = new IceMark { Ring = CombatGroundRing.Create(null, "Gelo", IceColor) };
            _iceMarks.Add(enemy, mark);
        }
        mark.Until = Mathf.Max(mark.Until, Time.time + duration);
        return true;
    }

    private readonly List<Actor> _expiredIce = new List<Actor>();
    private void UpdateIceMarks()
    {
        if (_iceMarks.Count == 0) return;
        _expiredIce.Clear();
        foreach (var pair in _iceMarks)
        {
            if (!pair.Key || pair.Key.IsDead || Time.time > pair.Value.Until) { _expiredIce.Add(pair.Key); continue; }
            if (pair.Value.Ring) pair.Value.Ring.Draw(pair.Key.transform.position, 1f, .22f);
        }
        foreach (var actor in _expiredIce)
        {
            if (_iceMarks.TryGetValue(actor, out var mark) && mark.Ring) Destroy(mark.Ring.gameObject);
            _iceMarks.Remove(actor);
        }
    }

    private void ClearFusionState()
    {
        _rainPoints.Clear(); _cycloneFrozen.Clear(); _chainTargetMarked = false; _hasLastTrail = false;
        foreach (var mark in _iceMarks.Values) if (mark.Ring) Destroy(mark.Ring.gameObject);
        _iceMarks.Clear();
    }

    // ------------------------------------------------------------------ Cadeia Fantasma

    /// <summary>Cadeia Fantasma: the chain prefers a phantom-marked enemy in reach.</summary>
    private Actor FusionChainTarget()
    {
        _chainTargetMarked = false;
        if (!HasLoud(GauntletFusions.FrozenHuntId) || _phantomMarks.Count == 0) return null;
        Actor best = null; float nearest = float.MaxValue;
        foreach (var enemy in _phantomMarks.Keys)
        {
            if (!enemy || enemy.IsDead || !enemy.isActiveAndEnabled) continue;
            Vector3 flat = enemy.transform.position - transform.position; flat.y = 0f;
            if (flat.sqrMagnitude > GauntletLoudBoons.ChainRange * GauntletLoudBoons.ChainRange || flat.sqrMagnitude >= nearest) continue;
            nearest = flat.sqrMagnitude; best = enemy;
        }
        _chainTargetMarked = best;
        return best;
    }

    private void OnPhantomMarked(Actor enemy)
    {
        if (HasLoud(GauntletFusions.FrozenHuntId)) Chill(enemy, GauntletFusions.HuntFreeze);
    }

    // ------------------------------------------------------------------ Furacão Magnético

    private void FusionTickCast(float delta)
    {
        if (_snapshot == null || !_snapshot.Hurricane || !HasLoud(GauntletFusions.CycloneEyeId)) return;
        Vector3 center = transform.position;
        int count = Physics.OverlapSphereNonAlloc(center, GauntletFusions.CyclonePullRadius, _loudHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Actor enemy = _loudHits[i].GetComponentInParent<Actor>();
            if (!enemy || enemy == _player || enemy.IsDead || !enemy.isActiveAndEnabled || !enemy.TryGetComponent(out SoftGroupingService locomotion)) continue;
            Vector3 toCenter = center - enemy.transform.position; toCenter.y = 0f;
            float gap = toCenter.magnitude - 1.2f;
            if (gap <= 0f) continue;
            _magnetPulled.TryGetValue(locomotion, out float moved);
            float resistance = ResistanceOf(enemy);
            float step = Mathf.Min(gap, GauntletFusions.CycloneMaxPull * resistance - moved, GauntletFusions.CyclonePullSpeed * resistance * delta);
            if (step <= 0f) continue;
            _magnetPulled[locomotion] = moved + locomotion.ApplyExternalDisplacement(toCenter.normalized * step).magnitude;
        }
    }

    private void FusionOnImpact(GauntletImpactContext context, GauntletExecutionSnapshot snapshot, bool claimedProducer)
    {
        if (snapshot == null) return;
        if (snapshot.Hurricane && HasLoud(GauntletFusions.CycloneEyeId))
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, GauntletLoudBoons.HurricaneRadius + .3f, _loudHits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Actor enemy = _loudHits[i].GetComponentInParent<Actor>();
                if (!enemy || enemy == _player || enemy is PlayerActor || enemy.IsDead) continue;
                if (Chill(enemy, GauntletFusions.CycloneFreeze)) _cycloneFrozen.Add(enemy);
            }
        }
    }

    // ------------------------------------------------------------------ Réplica Colossal

    private void FusionOnColossalFist(GauntletImpactContext context, Vector3 point) => FusionOnColossalFist(context, () => point);

    /// <summary>The point is read when the fist lands, so the lightning leaves from where it really fell.</summary>
    private void FusionOnColossalFist(GauntletImpactContext context, System.Func<Vector3> point)
    {
        if (!HasLoud(GauntletFusions.JudgementFistId) || context == null || !_contexts.IsValid(context)) return;
        var child = new PendingChild { Context = _contexts.BeginChild(context, GauntletImpactOrigin.Technique, GauntletFusions.JudgementFistId) };
        if (child.Context == null) return;
        _children.Add(child);
        child.Routine = StartCoroutine(JudgementLightning(child, point, GauntletLoudBoons.ColossalDelay + .05f, _weapon));
    }

    private IEnumerator JudgementLightning(PendingChild child, System.Func<Vector3> from, float delay, WeaponScript weapon)
    {
        var struck = new HashSet<Actor>();
        try
        {
            float elapsed = 0f;
            Vector3 current = default;
            for (int jump = 0; jump < GauntletFusions.JudgementJumps; jump++)
            {
                float wait = jump == 0 ? delay : GauntletFusions.JudgementStep;
                elapsed = 0f;
                while (elapsed < wait) { yield return null; if (_player && !_player.IsCombatHitStopped) elapsed += Time.deltaTime; }
                if (!_player || _player.IsDead || !_energyPolicy.IsLive(child.Context)) yield break;
                if (jump == 0) current = from();
                Actor next = NearestUnstruck(current, GauntletFusions.JudgementRange, struck);
                if (!next) yield break;
                struck.Add(next);
                Vector3 at = next.transform.position;
                var bolt = FusionZone(.7f, GauntletFusions.JudgementFraction); bolt.localOffset = new Vector3(0f, -.2f, 0f);
                var line = CombatGroundRing.Create(null, "Raio da Réplica Colossal", BoltColor);
                line.DrawPath(new[] { current, at }, .35f);
                Destroy(line.gameObject, .35f);
                GauntletImpactVfx.Spawn(at + Vector3.up, Vector3.forward, 1.6f, 1.6f, BoltColor, false, true, 1, true);
                SequencedAreaAttackAbility.ApplyHitStep(Matrix4x4.TRS(at, Quaternion.identity, Vector3.one), Quaternion.identity, _player, weapon,
                    bolt, true, BoltColor, child.Context, _energyPolicy, 400 + jump);
                current = at;
            }
        }
        finally { _energyPolicy.Close(child.Context); _children.Remove(child); }
    }

    private Actor NearestUnstruck(Vector3 origin, float radius, HashSet<Actor> struck)
    {
        int count = Physics.OverlapSphereNonAlloc(origin, radius, _loudHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        Actor best = null; float nearest = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Actor candidate = _loudHits[i].GetComponentInParent<Actor>();
            if (!candidate || candidate == _player || candidate is PlayerActor || candidate.IsDead || !candidate.isActiveAndEnabled || struck.Contains(candidate)) continue;
            Vector3 flat = candidate.transform.position - origin; flat.y = 0f;
            if (flat.sqrMagnitude < nearest) { nearest = flat.sqrMagnitude; best = candidate; }
        }
        return best;
    }

    // ------------------------------------------------------------------ end of a cast

    /// <summary>Called from EndLoudCast while the cast context is still open.</summary>
    private void FusionEndCast(GauntletExecutionSnapshot snapshot)
    {
        if (snapshot == null || _castContext == null || !_player || _player.IsDead) return;
        Vector3 feet = transform.position;
        // Abalo em Cadeia: a Q that hit leaves a burning crater; the Abalo Aéreo landing calls meteors onto them.
        if (HasLoud(GauntletFusions.MeteorRainId))
        {
            if (snapshot.Slot == GauntletActionSlot.Q && _castDamaged)
            {
                Vector3 crater = feet + transform.forward * 1.2f;
                SpawnCrater(_castContext, crater);
                _rainPoints.Add(new RainPoint { Point = crater, Time = Time.time });
                if (_rainPoints.Count > GauntletFusions.RainMaxPoints) _rainPoints.RemoveAt(0);
            }
            if (snapshot.Meteor)
            {
                foreach (var point in _rainPoints)
                {
                    if (Time.time - point.Time > GauntletFusions.RainMemory) continue;
                    Vector3 at = point.Point;
                    StartCoroutine(FallingMeteor(at, GauntletFusions.RainDelay));
                    ScheduleFusionChild(_castContext, GauntletFusions.MeteorRainId, FusionZone(GauntletFusions.RainRadius, GauntletFusions.RainFraction),
                        Matrix4x4.TRS(at, Quaternion.identity, Vector3.one), Quaternion.identity, GauntletFusions.RainDelay, 1, FireColor,
                        () => GauntletImpactVfx.Spawn(at + Vector3.up * .1f, Vector3.forward, GauntletFusions.RainRadius * 2f,
                            GauntletFusions.RainRadius * 2f, FireColor, false, true, 1, true), GauntletImpactOrigin.Technique);
                }
                _rainPoints.Clear();
            }
        }
        // Furacão em Brasa: the spin leaves a burning tornado where it ended.
        if (snapshot.Hurricane && HasLoud(GauntletFusions.FireTornadoId))
        {
            int pulses = Mathf.Max(1, Mathf.RoundToInt(GauntletFusions.TornadoLifetime / GauntletFusions.TornadoPulse));
            StartCoroutine(TornadoVisual(feet, GauntletFusions.TornadoLifetime));
            ScheduleFusionChild(_castContext, GauntletFusions.FireTornadoId, FusionZone(GauntletFusions.TornadoRadius, GauntletFusions.TornadoFraction),
                Matrix4x4.TRS(feet, Quaternion.identity, Vector3.one), Quaternion.identity, GauntletFusions.TornadoPulse, pulses, FireColor, null,
                GauntletImpactOrigin.Persistent);
        }
        // Furacão Magnético: everything the spin froze shatters.
        if (snapshot.Hurricane && _cycloneFrozen.Count > 0)
        {
            foreach (var enemy in _cycloneFrozen)
            {
                if (!enemy || enemy.IsDead) continue;
                Vector3 at = enemy.transform.position;
                ScheduleFusionChild(_castContext, GauntletFusions.CycloneEyeId, FusionZone(GauntletFusions.ShatterRadius, GauntletFusions.ShatterFraction),
                    Matrix4x4.TRS(at, Quaternion.identity, Vector3.one), Quaternion.identity, 0f, 1, IceColor,
                    () => GauntletImpactVfx.Spawn(at + Vector3.up * .1f, Vector3.forward, GauntletFusions.ShatterRadius * 2f,
                        GauntletFusions.ShatterRadius * 2f, IceColor, true, true, 1, true), GauntletImpactOrigin.Technique);
            }
            _cycloneFrozen.Clear();
        }
        // Cadeia Fantasma: a chained hop that hit a marked enemy hands back its charge.
        if (_castIsChain && _chainTargetMarked && _castDamaged)
        {
            _chainCharges = Mathf.Min(GauntletLoudBoons.ChainRecasts, _chainCharges + 1);
            foreach (var enemy in new List<Actor>(_phantomMarks.Keys))
            {
                Vector3 flat = enemy ? enemy.transform.position - feet : Vector3.positiveInfinity; flat.y = 0f;
                if (enemy && flat.magnitude < 2.6f) { ClearMark(enemy); break; }
            }
        }
        _chainTargetMarked = false;
    }

    private void SpawnCrater(GauntletImpactContext parent, Vector3 at)
    {
        int pulses = Mathf.Max(1, Mathf.RoundToInt(GauntletFusions.CraterLifetime / GauntletFusions.CraterPulse));
        var ring = CombatGroundRing.Create(null, "Cratera em chamas", FireColor);
        ring.Draw(at, GauntletFusions.CraterRadius, .3f);
        Destroy(ring.gameObject, GauntletFusions.CraterLifetime);
        ScheduleFusionChild(parent, GauntletFusions.MeteorRainId, FusionZone(GauntletFusions.CraterRadius, GauntletFusions.CraterFraction),
            Matrix4x4.TRS(at, Quaternion.identity, Vector3.one), Quaternion.identity, GauntletFusions.CraterPulse, pulses, FireColor, null,
            GauntletImpactOrigin.Persistent);
    }

    // ------------------------------------------------------------------ Ringue Elétrico

    /// <summary>Records a new electric trail; with Ringue Elétrico it links to the previous live one by a fence.</summary>
    private void FusionOnTrail(GauntletImpactContext parent, Vector3 start, Vector3 end)
    {
        if (!HasLoud(GauntletFusions.LiveFenceId)) return;
        Vector3 mid = (start + end) * .5f;
        if (_hasLastTrail && Time.time - _lastTrailTime <= GauntletLoudBoons.TrailLifetime)
        {
            Vector3 path = mid - _lastTrailMid; path.y = 0f;
            float length = path.magnitude;
            if (length > .8f && length <= GauntletFusions.FenceMaxLength)
            {
                var fence = FusionZone(1f, GauntletFusions.FenceFraction);
                fence.hitShape = AreaHitShape.Box; fence.rangeOverride = length; fence.boxSize = new Vector3(GauntletFusions.FenceWidth, 2f, length);
                fence.localOffset = Vector3.zero;
                Quaternion rotation = Quaternion.LookRotation(path / length);
                int pulses = Mathf.Max(1, Mathf.RoundToInt(GauntletFusions.FenceLifetime / GauntletFusions.FencePulse));
                var line = CombatGroundRing.Create(null, "Ringue Elétrico", BoltColor);
                line.DrawPath(new[] { _lastTrailMid, mid }, GauntletFusions.FenceWidth * .5f);
                Destroy(line.gameObject, GauntletFusions.FenceLifetime);
                ScheduleFusionChild(parent, GauntletFusions.LiveFenceId, fence, Matrix4x4.TRS(_lastTrailMid, rotation, Vector3.one), rotation,
                    GauntletFusions.FencePulse, pulses, BoltColor, null, GauntletImpactOrigin.Persistent);
            }
        }
        _hasLastTrail = true; _lastTrailMid = mid; _lastTrailTime = Time.time;
    }

    /// <summary>Ringue Elétrico: the dash leaves the same electric trail as the Avanço.</summary>
    private void FusionDashTrail(GauntletImpactContext root, Vector3 start, Vector3 end)
    {
        if (!HasLoud(GauntletFusions.LiveFenceId)) return;
        Vector3 path = end - start; path.y = 0f;
        float length = path.magnitude;
        if (length <= .6f) return;
        var trail = FusionZone(1f, GauntletLoudBoons.TrailFraction);
        trail.hitShape = AreaHitShape.Box; trail.rangeOverride = length; trail.boxSize = new Vector3(GauntletLoudBoons.TrailWidth, 2f, length);
        trail.localOffset = Vector3.zero;
        Quaternion rotation = Quaternion.LookRotation(path / length);
        int pulses = Mathf.Max(1, Mathf.RoundToInt(GauntletLoudBoons.TrailLifetime / GauntletLoudBoons.TrailPulseInterval));
        var line = CombatGroundRing.Create(null, "Rastro do dash", TrailColor);
        line.DrawPath(new[] { start, end }, GauntletLoudBoons.TrailWidth * .6f);
        Destroy(line.gameObject, GauntletLoudBoons.TrailLifetime);
        ScheduleFusionChild(root, GauntletLoudBoons.LightningTrailId, trail, Matrix4x4.TRS(start, rotation, Vector3.one), rotation,
            GauntletLoudBoons.TrailPulseInterval, pulses, TrailColor, null, GauntletImpactOrigin.Persistent);
        FusionOnTrail(root, start, end);
    }

    // ------------------------------------------------------------------ presentation

    private static Material UnlitMaterial(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor", color);
        return material;
    }

    private IEnumerator FallingMeteor(Vector3 point, float duration)
    {
        var meteor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        meteor.name = "Meteoro de fogo";
        Destroy(meteor.GetComponent<Collider>());
        meteor.transform.localScale = Vector3.one * 1.4f;
        var renderer = meteor.GetComponent<Renderer>();
        var material = UnlitMaterial(FireColor);
        renderer.sharedMaterial = material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 top = point + new Vector3(-2f, 10f, 2f), ground = point + Vector3.up * .7f;
        float elapsed = 0f;
        try
        {
            while (elapsed < duration)
            {
                if (!_player || !_player.IsCombatHitStopped) elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                meteor.transform.position = Vector3.Lerp(top, ground, t * t);
                yield return null;
            }
            yield return new WaitForSeconds(.1f);
        }
        finally { Destroy(meteor); Destroy(material); }
    }

    private IEnumerator TornadoVisual(Vector3 point, float lifetime)
    {
        var column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        column.name = "Furacão em Brasa";
        Destroy(column.GetComponent<Collider>());
        var renderer = column.GetComponent<Renderer>();
        var material = UnlitMaterial(new Color(1f, .5f, .15f));
        renderer.sharedMaterial = material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var ring = CombatGroundRing.Create(null, "Furacão em Brasa", FireColor);
        float elapsed = 0f;
        try
        {
            while (elapsed < lifetime)
            {
                if (!_player || !_player.IsCombatHitStopped) elapsed += Time.deltaTime;
                float wobble = Mathf.Sin(elapsed * 14f);
                column.transform.SetPositionAndRotation(point + Vector3.up * 1.6f, Quaternion.Euler(0f, elapsed * 720f, wobble * 6f));
                column.transform.localScale = new Vector3(1.2f + .25f * wobble, 1.6f, 1.2f - .25f * wobble);
                if (ring) ring.Draw(point, GauntletFusions.TornadoRadius + .15f * wobble, .25f);
                yield return null;
            }
        }
        finally { Destroy(column); Destroy(material); if (ring) Destroy(ring.gameObject); }
    }
}
