using System;
using UnityEngine;

/// <summary>
/// Everything the player sees and hears of the Asura Form: the entrance, the form itself, the finisher and the three
/// ways out. <see cref="AsuraFormTest"/> owns the rule and only tells this what happened; nothing here deals damage.
/// </summary>
[DefaultExecutionOrder(500)] // After the poses of the character and after the game camera placed itself.
[DisallowMultipleComponent]
public sealed class AsuraFormPresentation : MonoBehaviour
{
    private const int FlashesPerSecond = 3;
    private const float RoarSeconds = .45f, FreezeSeconds = .07f, GiantRise = 2.6f;

    private static readonly int BodyLampId = Shader.PropertyToID("_AsuraFormBody"), BlastLampId = Shader.PropertyToID("_AsuraFormBlast");

    private enum Stage { Off, Entrance, Form, Finisher, Settling }

    private AsuraFormLook _look;
    private Transform _owner;
    private AsuraFormArms _arms;
    private AsuraFormEffects _effects;
    private AsuraFormCamera _view;
    private AsuraFormAudio _audio;
    private AsuraFormPose _pose;
    private AsuraFormClock _clock;
    private Material _armMaterial;
    private Mesh _box;
    private Light _body, _blast;
    private Action _onBurst;

    private Stage _stage;
    private readonly System.Random _random = new System.Random(3); // Never the game's generator.
    private readonly float[] _flashes = new float[FlashesPerSecond];
    private int _flashIndex, _pairs, _ticks;
    private float _age, _now, _impactLeft, _impactTotal, _roar, _curl, _lift, _bodyGlow, _blastLeft, _blastTotal, _blastPeak;
    private float _remaining, _filled = 1f, _fade, _wisps, _breaths, _rocks, _settle, _settleTotal, _darkness, _colorLoss, _warm;
    private float _nextNudge, _nextPunchSound, _lastHitAt, _nextStep, _nextRain;
    private Vector3 _lastHit, _lastStep;
    private bool _burst, _hushed;
    // Finisher
    private AsuraFinisherSize _size;
    private float _finisherAt, _halfWidth, _halfLength;

    public bool Entering => _stage == Stage.Entrance;
    public bool AwaitingFinisher => _stage == Stage.Finisher;
    /// <summary>Nothing drawn, no offset on the camera and no slowed clock.</summary>
    public bool IsIdle => _stage == Stage.Off && !_clock && _view.IsNeutral;

    /// <summary>Null when a shader of the prototype is missing: the rule goes on without the show.</summary>
    public static AsuraFormPresentation Create(Transform owner, AsuraFormLook look)
    {
        Shader arm = Shader.Find("Hidden/TechGuy/Prototype/AsuraFormArm"), flat = Shader.Find("Hidden/TechGuy/Prototype/AsuraFormFlat"), veil = Shader.Find("Hidden/TechGuy/Prototype/AsuraFormVeil");
        if (!arm || !flat || !veil) { Debug.LogError("Asura Form shaders are missing: the form runs without its presentation."); return null; }
        var made = new GameObject("Apresentação da Forma Asura").AddComponent<AsuraFormPresentation>();
        made.Build(owner, look, arm, flat, veil);
        return made;
    }

    private void Build(Transform owner, AsuraFormLook look, Shader arm, Shader flat, Shader veil)
    {
        _owner = owner; _look = look;
        _armMaterial = new Material(arm) { name = "Asura Form arms (owned)", renderQueue = 2990, hideFlags = HideFlags.DontSave };
        _box = BuildBox();
        _arms = new AsuraFormArms(owner, look, _armMaterial, _box);
        _effects = new AsuraFormEffects(look, flat); _view = new AsuraFormCamera(veil);
        _audio = new AsuraFormAudio(transform, look, look.BurstAt); _pose = new AsuraFormPose(owner);
        _body = Lamp("Luz do corpo", 8f); _blast = Lamp("Luz do estouro", 16f);
        for (int i = 0; i < _flashes.Length; i++) _flashes[i] = -10f;
    }

    // ---------------------------------------------------------------- what the rule says
    /// <param name="onBurst">Called once, on the frame of the wave.</param>
    public void BeginEntrance(Action onBurst)
    {
        _stage = Stage.Entrance; _age = 0f; _pairs = 0; _burst = false; _onBurst = onBurst;
        _fade = 0f; _filled = 1f; _ticks = 0; _roar = _curl = _lift = 0f; _warm = 0f; _breaths = _rocks = _wisps = 0f; _impactLeft = 0f;
        _arms.Hide(); _view.Acquire(); _audio.Silence(); _audio.Rise();
        if (!_clock) _clock = AsuraFormClock.Begin(this);
        _clock.Hold(_look.worldSpeed);
    }

    public void Sustain(float remaining, float duration)
    {
        if (_stage != Stage.Form) return;
        _remaining = remaining; _filled = Mathf.Clamp01(remaining / Mathf.Max(.01f, duration));
        _fade = _look.warningSeconds > 0f ? Mathf.Clamp01(1f - remaining / _look.warningSeconds) : 0f;
    }

    internal void Prepare(in GauntletStrike strike) { if (_stage != Stage.Off) _arms.Windup(Target(strike)); }

    internal void Punch(in GauntletStrike strike)
    {
        if (_stage == Stage.Off) return;
        Vector3 target = Target(strike);
        int arm = _arms.Punch(target);
        Contact(target, strike.Forward, _arms.SizeOf(arm) * _look.punchGrowth, strike.Shape == AreaHitShape.Sphere ? strike.SphereRadius : 0f);
    }

    /// <summary>The clock ran out: no blast, just the loss.</summary>
    public void Expire()
    {
        if (_stage == Stage.Off) return;
        _audio.Drop(); _colorLoss = Mathf.Max(_colorLoss, .55f); Settle(.6f);
    }

    /// <param name="at">Game seconds from now to the impact.</param>
    public void BeginFinisher(AsuraFinisherSize size, float at, float width, float length)
    {
        ReleaseClock();
        _stage = Stage.Finisher; _size = size; _finisherAt = Mathf.Max(.1f, at); _halfWidth = width * .5f; _halfLength = length * .5f;
        _age = 0f; _nextRain = .06f; _hushed = false; _fade = 0f; _filled = 1f; _view.Acquire();
    }

    public void CancelFinisher() { if (_stage == Stage.Finisher) { _view.Push = 0f; Settle(.35f); } }

    /// <summary>Age of the finisher in game seconds, to match the impact of the combat.</summary>
    public float FinisherAge => _stage == Stage.Finisher ? _age : 0f;

    /// <summary>The blow of the combat landed now. The hit-stop, when there is one, holds this very image.</summary>
    public void LandFinisher()
    {
        if (_stage != Stage.Finisher) return;
        int s = (int)_size; float weight = s * .5f;
        Vector3 center = AreaCenter(), forward = Flat(_owner.forward);
        float reach = Mathf.Max(_halfWidth, _halfLength), giant = GiantSize();
        _arms.Giant(center + Vector3.up * giant * .72f, center + Vector3.up * (giant * 9f), giant, 0f, .45f);
        Impact(_look.finisherImpactFrame[s]);
        _effects.Crater(center, forward, _halfWidth, _halfLength, _look.craterSeconds[s], 1f);
        _effects.GroundRing(center, reach * .5f, _look.finisherRing[s], .42f + weight * .3f, _look.core);
        if (s > 0) _effects.GroundRing(center, reach * .3f, _look.finisherRing[s] * .7f, .7f + weight * .3f, _look.flame);
        if (s > 1) _effects.AirRing(center + Vector3.up * 1.4f, Vector3.up, 1f, _look.finisherRing[s] * .8f, .5f, _look.flame);
        _effects.Column(center, reach * (.7f + weight * .35f), _look.finisherColumn[s], .5f + weight * .45f, _look.core);
        _effects.Glow(center + Vector3.up * .8f, reach * 1.2f, reach * 2.4f, .3f + weight * .2f, _look.flame * .8f);
        _effects.Eject(center, new Vector2(_halfWidth, _halfLength), forward, Mathf.RoundToInt(_look.finisherDebris[s]), 5f + s * 2.5f, .18f + s * .13f);
        _effects.Burst(center + Vector3.up * .3f, 36 + s * 42, 9f + s * 4f, 12f, .05f + s * .018f);
        Blast(center + Vector3.up * 2.2f, 22f + s * 18f, .5f + weight * .5f);
        _view.Shake(_look.finisherShake[s]); _view.Push = 0f; _view.Recoil(1.6f + s * 1.5f);
        _audio.Silence(); _audio.Finisher(s);
        _warm = .55f + weight * .3f;
        Settle(_look.finisherDaybreak[s], true);
    }

    /// <summary>Immediate way out: clock, camera, pose, light and sound are normal when this returns (or when the pause ends).</summary>
    public void Stop()
    {
        ReleaseClock(); _onBurst = null;
        if (_stage == Stage.Off) return;
        _stage = Stage.Off;
        _arms.Hide(); _effects.Clear(); _audio.Silence(); _view.Release(); _pose.Apply(0f, 0f, 0f);
        _body.enabled = _blast.enabled = false;
        Shader.SetGlobalVector(BodyLampId, Vector4.zero); Shader.SetGlobalVector(BlastLampId, Vector4.zero);
        _darkness = _colorLoss = _warm = _impactLeft = _blastLeft = _bodyGlow = _roar = _curl = _lift = _fade = 0f;
    }

    // ---------------------------------------------------------------- frame
    private void LateUpdate()
    {
        if (_stage == Stage.Off) return;
        if (!_owner) { Stop(); return; }
        if (!_view.Acquire()) return;
        bool paused = Time.timeScale <= 0f;
        // Real time drives the entrance, the camera and the impact frames; the rest stops with the game's hit-stop.
        float real = paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, .05f), game = _stage == Stage.Entrance ? real : Time.deltaTime;
        _now += real;
        switch (_stage)
        {
            case Stage.Entrance: TickEntrance(real); break;
            case Stage.Form: TickForm(game); break;
            case Stage.Finisher: TickFinisher(game); break;
            case Stage.Settling: TickSettling(game); break;
        }
        if (_stage == Stage.Off) return;
        _impactLeft = Mathf.Max(0f, _impactLeft - real); _blastLeft = Mathf.Max(0f, _blastLeft - game);
        _arms.Tick(game, _fade); _effects.Tick(game, _owner.position.y); _view.Tick(real);
        Show();
    }

    private void TickEntrance(float delta)
    {
        _age += delta;
        Vector3 chest = Chest();
        float burstAt = _look.BurstAt;
        if (!_burst)
        {
            float gathered = Mathf.Clamp01(_age / _look.gather), smooth = gathered * gathered * (3f - 2f * gathered);
            if (_clock) _clock.Hold(_look.worldSpeed);
            _darkness = _look.gatherDarkness * smooth; _colorLoss = _look.gatherColorLoss * smooth;
            _view.Clear = Mathf.Lerp(3.4f, 1f, smooth) + _pairs * .22f;
            _view.Push = _look.cameraPush * smooth + _pairs * .02f;
            _bodyGlow = .25f * smooth + _pairs * .22f;
            // He folds, rises a little with each pair, and folds hard once more right before letting go.
            float tension = Mathf.Clamp01((_age - (burstAt - _look.holdBeforeBurst)) / _look.holdBeforeBurst);
            _curl = Mathf.Max(smooth * (1f - _pairs * .2f), tension); _roar = 0f;
            _lift = Mathf.MoveTowards(_lift, _pairs * .14f, delta * 1.6f);
            _breaths += delta * 130f; while (_breaths >= 1f && _age < burstAt - .07f) { _breaths -= 1f; _effects.Inhale(chest, 3.6f, 1); }
            _rocks += delta * 58f; while (_rocks >= 1f && _age < burstAt - .1f) { _rocks -= 1f; _effects.Raise(_owner.position, 3.2f, 1); }
            while (_pairs < AsuraFormArms.Pairs && _age >= _look.PairAt(_pairs)) RaisePair(_pairs++);
            if (_age < burstAt) return;
            Release();
        }
        float after = _age - burstAt;
        float back = Mathf.Clamp01((after - FreezeSeconds) / Mathf.Max(.02f, _look.recover - FreezeSeconds));
        if (_clock) _clock.Hold(after < FreezeSeconds ? .02f : Mathf.Lerp(.08f, 1f, back * back));
        _lift = Mathf.MoveTowards(_lift, 0f, delta * 9f);
        Grade(delta, _look.formDarkness, _look.formColorLoss, 2f); TickRoar(delta);
        if (_age < _look.EntranceSeconds) return;
        ReleaseClock();
        _stage = Stage.Form; _lastStep = _owner.position; _nextStep = _now + .6f;
    }

    private void RaisePair(int pair)
    {
        _arms.Emerge(pair); _audio.Pair(pair);
        Vector3 back = Chest() - Flat(_owner.forward) * .25f;
        // The first pair only glows; the flashes of the second, of the third and of the burst are the three allowed.
        bool flash = pair > 0 && AllowFlash();
        _effects.Glow(back, .7f + pair * .5f, 1.7f + pair * .8f, .2f, _look.flame * (flash ? .55f + pair * .3f : .4f));
        if (flash) Blast(back + Vector3.up, 5f + pair * 5f, .14f);
        _effects.Burst(back, 12 + pair * 9, 5f + pair * 2f, 3f, .045f);
        _effects.GroundRing(_owner.position, .4f, 1.6f + pair * .8f, .24f, _look.flame * .7f);
        _effects.Cracks(_owner.position, 1f + pair * .55f, 1.6f, .6f + pair * .15f);
        _view.Shake(.28f + pair * .17f);
    }

    private void Release()
    {
        _burst = true;
        Vector3 ground = _owner.position, chest = Chest();
        Impact(.05f);
        _curl = 0f; _roar = 1f; _warm = 1f; _darkness = .72f; _colorLoss = .2f; _view.Clear = 4.2f; _view.Push = _look.formCameraPush; _view.Recoil(3.4f); _bodyGlow = 1f;
        _effects.Throw(ground, 11f);
        _effects.Eject(ground, new Vector2(1.6f, 1.6f), Vector3.forward, 18, 6.5f, .24f);
        _effects.GroundRing(ground, .8f, _look.waveRadius * 1.15f, .5f, _look.core); _effects.GroundRing(ground, .4f, _look.waveRadius * .8f, .75f, _look.flame);
        _effects.AirRing(chest, Vector3.up, .5f, _look.waveRadius * .6f, .35f, _look.flame);
        _effects.Cracks(ground, _look.waveRadius * .62f, 7f, 1f);
        _effects.Column(ground, 1.5f, 8f, .38f, _look.core);
        _effects.Glow(chest, 1.6f, 4.6f, .3f, _look.flame);
        _effects.Burst(chest, 80, 13f, 8f, .06f);
        Blast(chest + Vector3.up, 34f, .5f);
        _view.Shake(1f); _audio.Burst();
        var landed = _onBurst; _onBurst = null; landed?.Invoke();
    }

    private void TickForm(float delta)
    {
        Grade(delta, _look.formDarkness * (1f - .5f * _fade), _look.formColorLoss, .45f); TickRoar(delta);
        _view.Clear = Mathf.MoveTowards(_view.Clear, 3f, delta * 2f);
        float shiver = _fade > 0f ? .55f + .45f * Mathf.Sin(_now * Mathf.PI * 5f) : 1f;
        _bodyGlow = Mathf.MoveTowards(_bodyGlow, (.8f + .12f * Mathf.Sin(_now * 2.1f)) * Mathf.Lerp(1f, shiver * .6f, _fade), delta * 6f);
        Wisps(delta * (1f - _fade * .7f));
        _view.Push = _look.formCameraPush * (1f - _fade);
        // The floor gives way where he walks, and keeps giving way when he stands.
        bool walked = (_owner.position - _lastStep).sqrMagnitude > .8f;
        if (_fade <= 0f && _now >= _nextStep && (walked || _now >= _nextStep + .7f))
        { _nextStep = _now + .4f; _lastStep = _owner.position; _effects.Cracks(_owner.position, walked ? 1.1f : 2.1f, walked ? 1.8f : 2.6f, .6f); }
        // Three beats while the last second and a half runs out.
        int beat = _fade > 0f ? 1 + Mathf.FloorToInt(Mathf.Min(.999f, _fade) * 3f) : 0;
        if (beat > _ticks) { _audio.Tick(); _effects.GroundRing(_owner.position, 1.9f, .5f, .3f, _look.flame * .8f); }
        _ticks = beat; // An extension by a kill goes back and warns again later.
        _audio.Hum(1f - _fade * .8f);
    }

    private void TickFinisher(float delta)
    {
        _age += delta; TickRoar(delta);
        float hushAt = _finisherAt - _look.finisherHush, weight = (int)_size * .5f;
        if (_age < hushAt)
        {
            float progress = Mathf.Clamp01(_age / Mathf.Max(.1f, hushAt));
            Grade(delta, Mathf.Lerp(_look.formDarkness, .72f, progress), _look.formColorLoss, .3f);
            _view.Push = Mathf.Lerp(_look.formCameraPush, .16f, progress); _view.Clear = Mathf.Lerp(3f, 2f, progress); _bodyGlow = 1f; Wisps(delta * 1.6f); _audio.Hum(1f);
            // Accelerates until the hands blur, then everything stops.
            while (_age >= _nextRain)
            {
                _nextRain += Mathf.Lerp(.115f, .042f, progress);
                Vector3 target = AreaCenter() + Quaternion.LookRotation(Flat(_owner.forward)) * new Vector3(Between(-.8f, .8f) * _halfWidth, .5f, Between(-.7f, .9f) * _halfLength);
                Contact(target, Flat(_owner.forward), _arms.SizeOf(_arms.Punch(target)) * .85f, 0f);
            }
            return;
        }
        if (!_hushed) { _hushed = true; _audio.Silence(); _audio.Hush(); }
        float close = Mathf.Clamp01((_age - hushAt) / _look.finisherHush), dark = _look.finisherDarkness * (.8f + .2f * weight);
        _darkness = Mathf.MoveTowards(_darkness, dark, delta * 5f); _colorLoss = Mathf.MoveTowards(_colorLoss, .9f, delta * 5f); _view.Clear = 1.6f;
        _view.Push = -.04f * weight; _bodyGlow = .5f;
        // Hangs over the area for a breath and falls in the last quarter.
        float giant = GiantSize(), fall = Mathf.Clamp01((close - .74f) / .26f), height = Mathf.Lerp(GiantRise + giant * 1.35f, giant * .72f, fall * fall);
        Vector3 center = AreaCenter();
        _arms.Giant(center + Vector3.up * height, center + Vector3.up * (height + giant * 9f), giant, 1f - Mathf.Clamp01(close * 3.4f), .1f + fall * .4f);
        // The floor glows under it, exactly as wide as the blow.
        if (delta > 0f && fall > 0f && fall < 1f) _effects.Inhale(center + Vector3.up * .2f, Mathf.Max(_halfWidth, _halfLength), 3);
    }

    private void TickSettling(float delta)
    {
        _settle += delta; TickRoar(delta);
        float left = 1f - Mathf.Clamp01(_settle / _settleTotal);
        Grade(delta, 0f, 0f, _settleTotal); _view.Push = 0f; _view.Clear = 3f;
        _fade = 0f; _filled = Mathf.Min(_filled, left); _bodyGlow = Mathf.Min(_bodyGlow, left); _audio.Hum(0f);
        _arms.Giant(_giantRest + Vector3.up * (_settle * 1.2f), _giantRest + Vector3.up * (GiantSize() * 9f), GiantSize(), _landed ? Mathf.Clamp01(_settle * 2.2f) : 1f, .3f * left);
        if (left <= 0f && _settle > 1f && _effects.LiveCount == 0) Stop();
    }

    private Vector3 _giantRest;
    private bool _landed;

    private void Settle(float seconds, bool landed = false)
    {
        ReleaseClock();
        _landed = landed; _giantRest = AreaCenter() + Vector3.up * GiantSize() * .72f;
        _arms.Drop(); _stage = Stage.Settling; _settle = 0f; _settleTotal = Mathf.Max(.05f, seconds);
    }

    // ---------------------------------------------------------------- shared pieces
    /// <summary>One fist reaching its target. Hits that pile up on the same spot share a single effect.</summary>
    private void Contact(Vector3 point, Vector3 forward, float size, float radius)
    {
        bool piled = _now - _lastHitAt < .09f && (point - _lastHit).sqrMagnitude < .6f;
        if (!piled)
        {
            _lastHit = point; _lastHitAt = _now;
            if (radius > .5f) _effects.GroundRing(new Vector3(point.x, _owner.position.y, point.z), radius * .4f, radius, .26f, _look.flame * .8f);
            else _effects.AirRing(point, forward, size * .5f, size * 2.6f, .17f, _look.flame);
            _effects.Glow(point, size * 1.2f, size * 2.6f, .16f, _look.flame * .7f); _effects.Burst(point, 9, 9f, 9f, .04f);
        }
        if (_now >= _nextPunchSound) { _nextPunchSound = _now + .055f; _audio.Punch(size * 2f); }
        if (_look.punchShakesPerSecond > 0f && _now >= _nextNudge) { _nextNudge = _now + 1f / _look.punchShakesPerSecond; _view.Nudge(.24f); }
    }

    private void Wisps(float delta) { _wisps += delta * 22f; while (_wisps >= 1f) { _wisps -= 1f; _effects.Wisp(_owner.position); } }
    private void TickRoar(float delta) => _roar = Mathf.MoveTowards(_roar, 0f, delta / RoarSeconds);

    private void Grade(float delta, float darkness, float colorLoss, float seconds)
    {
        float step = delta / Mathf.Max(.05f, seconds);
        _darkness = Mathf.MoveTowards(_darkness, darkness, step); _colorLoss = Mathf.MoveTowards(_colorLoss, colorLoss, step); _warm = Mathf.MoveTowards(_warm, 0f, delta * 1.3f);
    }

    private void Impact(float seconds) { if (AllowFlash()) _impactLeft = _impactTotal = seconds; }

    /// <summary>Never more than three flashes in any second.</summary>
    private bool AllowFlash()
    {
        if (_look.flash <= 0f || _now - _flashes[_flashIndex] < 1f) return false;
        _flashes[_flashIndex] = _now; _flashIndex = (_flashIndex + 1) % _flashes.Length;
        return true;
    }

    private void Blast(Vector3 position, float intensity, float seconds)
    { _blast.transform.position = position; _blastPeak = intensity * Mathf.Lerp(.35f, 1f, _look.flash); _blastLeft = _blastTotal = seconds; }

    private void Show()
    {
        Vector3 chest = Chest(), forward = Flat(_owner.forward);
        _pose.Apply(_curl, Mathf.SmoothStep(0f, 1f, _roar), _lift);
        _view.Darkness = _darkness; _view.ColorLoss = _colorLoss; _view.Warm = _warm;
        _view.Impact = _impactLeft > 0f && Time.timeScale > 0f ? 1f : 0f; _view.ImpactInverted = _impactLeft < _impactTotal * .55f ? 1f : 0f;
        _view.Apply(chest, _look.shake, _look.flash, true);
        var camera = _view.View;
        _body.enabled = _bodyGlow > .01f; _body.color = new Color(1f, .5f, .2f); _body.intensity = _bodyGlow * 5f; _body.transform.position = _owner.position + Vector3.up * 1.7f - forward * .3f;
        float blast = _blastTotal > 0f ? _blastLeft / _blastTotal : 0f;
        _blast.enabled = blast > 0f; _blast.color = new Color(1f, .66f, .36f); _blast.intensity = _blastPeak * blast * blast;
        // Read only by the three shaders of this prototype.
        Shader.SetGlobalVector(BodyLampId, Lit(_body)); Shader.SetGlobalVector(BlastLampId, Lit(_blast));
        if (_bodyGlow > .02f)
        {
            _effects.DrawGlow(camera, chest - forward * .35f, 1.5f, _look.ember * (_bodyGlow * .9f));
            // Half turned to the camera, so it never becomes a line when he faces sideways.
            Quaternion behind = Quaternion.Slerp(Quaternion.LookRotation(forward), Quaternion.LookRotation(camera.transform.forward), .6f);
            if (_pairs > 0) _effects.DrawHalo(camera, chest + Vector3.up * .45f - forward * .5f, behind, 1.35f + _pairs * .12f, _filled, _bodyGlow, _now);
        }
        _effects.Draw(camera); _arms.Draw(camera, _fade);
    }

    private float Between(float low, float high) => Mathf.Lerp(low, high, (float)_random.NextDouble());
    private static Vector4 Lit(Light lamp) { Vector4 value = lamp.transform.position; value.w = lamp.enabled ? lamp.intensity : 0f; return value; }
    private Vector3 Chest() => _owner.position + Vector3.up * 1.25f;
    private Vector3 AreaCenter() => _owner.position + Flat(_owner.forward) * _halfLength;
    private float GiantSize() => Mathf.Max(.6f, _halfWidth * 1.05f);
    private static Vector3 Flat(Vector3 value) { value.y = 0f; return value.sqrMagnitude > .0001f ? value.normalized : Vector3.forward; }

    private Vector3 Target(in GauntletStrike strike)
    {
        Vector3 target = strike.Origin + strike.Forward * (strike.Shape == AreaHitShape.Sphere ? 0f : strike.Range * .95f + .35f);
        target.y = _owner.position.y + 1f;
        return target;
    }

    private void ReleaseClock() { if (_clock) _clock.Release(); _clock = null; }

    private Light Lamp(string label, float range)
    {
        var lamp = new GameObject(label).AddComponent<Light>(); lamp.transform.SetParent(transform, false);
        lamp.type = LightType.Point; lamp.range = range; lamp.shadows = LightShadows.None; lamp.enabled = false;
        return lamp;
    }

    private static Mesh BuildBox()
    {
        var vertices = new Vector3[8];
        for (int i = 0; i < 8; i++) vertices[i] = new Vector3((i & 1) - .5f, (i >> 1 & 1) - .5f, (i >> 2 & 1) - .5f);
        return new Mesh
        {
            name = "Asura Form box", hideFlags = HideFlags.DontSave, vertices = vertices,
            triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 }
        };
    }

    private void OnDisable() => Stop();

    private void OnDestroy()
    {
        if (_effects == null) return;
        _effects.Dispose(); _view.Dispose(); _audio.Dispose();
        Destroy(_armMaterial); Destroy(_box);
    }
}
