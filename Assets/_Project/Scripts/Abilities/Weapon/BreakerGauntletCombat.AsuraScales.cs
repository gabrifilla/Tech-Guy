using UnityEngine;

/// <summary>Connects <see cref="AsuraSignals"/> to its drawing. Listens only: nothing here answers back to the rule.</summary>
public sealed partial class BreakerGauntletCombat
{
    private bool _asuraScalesAttached;

    private void AttachAsuraScales()
    {
        if (!EnsureScales() || _asuraScalesAttached) return;
        _asuraScalesAttached = true;
        AsuraSignals.Opened += OnAsuraOpened; AsuraSignals.Locked += OnAsuraLocked;
        AsuraSignals.Released += (scale, _) => _scales.Asura.Unlock(scale);
        AsuraSignals.PrincipalChanged += target => _scales.Asura.Principal(target ? target.transform : null);
        AsuraSignals.Punched += OnAsuraPunched; AsuraSignals.RhythmWave += (point, radius) => _scales.Asura.Rhythm(point, radius);
        AsuraSignals.ColossalStarted += data => _scales.Asura.DropColossal(data.Point, data.Seconds);
        AsuraSignals.ColossalLanded += (point, radius) => _scales.Asura.LandColossal(point, radius);
        AsuraSignals.Ended += _ => _scales.Asura.End();
    }

    private void OnAsuraOpened(AsuraOpening opening)
        => _scales.Asura.Open(opening.Salvo, !opening.Cadenced || opening.Salvo == 2, opening.LockStart, opening.LockEnd, opening.Impact, _snapshot.Volley.minFists);

    private void OnAsuraLocked(AsuraLock value)
    {
        float radius = .35f;
        if (value.Target.TryGetComponent(out Collider body)) { Vector3 half = body.bounds.extents; radius = Mathf.Clamp(Mathf.Min(half.x, half.z), .25f, 1.6f); }
        _scales.Asura.Lock(value.Scale, value.Target.transform, value.At, _snapshot.Volley.chestHeight, radius, value.Held);
    }

    private void OnAsuraPunched(AsuraPunch punch)
    {
        if (punch.Echo > 0)
        {
            // The cast may be long over: nothing here reads the snapshot.
            foreach (var fists in punch.Fists) _scales.Asura.LandAgain(fists.Target ? fists.Target.transform : null, fists.Point);
            _scales.Asura.FinishAgain();
            return;
        }
        int echoes = _snapshot.Rank(WeaponBoon.AsuraEcho), repeated = _snapshot.Volley.echoMaxTargets;
        for (int i = 0; i < punch.Fists.Count; i++)
        {
            var fists = punch.Fists[i];
            _scales.Asura.Land(fists.Target ? fists.Target.transform : null, fists.Point, fists.Fists, fists.Principal, i < repeated ? echoes : 0, _snapshot.Volley.echoDelay);
            if (fists.Target && !fists.Target.IsDead) _scales.Struck.Hit(fists.Target.transform, fists.Target.transform.position - transform.position, fists.Principal ? 1.2f : .85f);
        }
        _scales.Asura.Finish(punch.Fists.Count > 0);
    }

    /// <summary>
    /// Wind up while the Ico opens, stay wound up while everything holds, and throw the arm in the last instants. The
    /// arm is stretched on the impact, so the hit-stop freezes a punch and not its preparation. All of it is data:
    /// the "Pose" numbers of the volley and the contact of each salvo in the ability's poses.
    /// </summary>
    private void PoseAsura()
    {
        var entry = _activeAbility.PoseOf(_cadencedStrike, AsuraMotion) ?? _animation.Default(AsuraMotion);
        if (entry == null) return;
        var settings = _snapshot.Volley; bool opening = _volley.Salvo == 0; float impact = _volley.Impact, contact = entry.contact, phase;
        float held = opening ? Mathf.Min(settings.poseHold, contact) : settings.salvoPoseHold * contact;
        float leaves = Mathf.Max(impact * .5f, impact - (opening ? settings.poseRelease : settings.salvoPoseRelease)), coil = Mathf.Max(.01f, Mathf.Min(opening ? settings.poseWindUp : settings.salvoPoseWindUp, leaves * .8f));
        if (_volley.Punched) { float after = Mathf.InverseLerp(impact, _volley.Duration, _elapsed); phase = Mathf.Lerp(contact, 1f, after * after); }
        else if (_elapsed < coil) { float t = _elapsed / coil; phase = held * t * (2f - t); }
        else phase = Mathf.Lerp(held, contact, Mathf.InverseLerp(leaves, impact, _elapsed));
        _animation.Pose(entry, phase);
    }
}
