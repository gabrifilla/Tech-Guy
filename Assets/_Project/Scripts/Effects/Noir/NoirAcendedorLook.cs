using UnityEngine;

/// <summary>
/// Provisional body of O Acendedor: top hat, coat to the ankles, lantern on the chest and a long hooked pole. It only reads
/// the boss. The pole draws back during the red warning and reaches the edge of that same area when the blow lands; raised,
/// it pulls the light out of a lamp. The lamps that would floor him beat at the edge of their pool. The burst one throws its light at
/// him, his lantern dies, the hat rolls off and a lilac ring around him empties with the time left to strike.
/// </summary>
[DisallowMultipleComponent, DefaultExecutionOrder(100)] // after AcendedorBoss puts the pose of the frame
public sealed class NoirAcendedorLook : MonoBehaviour
{
    private const float Stretch = 1.45f; // drawn body only: the tallest of the city
    private const float InkInterval = .07f, FollowSeconds = .42f, SwingLead = .07f;
    private const float KneelRing = 2.1f, BeamHold = .12f, BeamFade = .3f, DarkSeconds = .5f;
    private static readonly int LitId = Shader.PropertyToID("_Lit"), DarkId = Shader.PropertyToID("_Dark"), GlowId = Shader.PropertyToID("_Glow"),
        ColorId = Shader.PropertyToID("_BaseColor"), ShapeId = Shader.PropertyToID("_Shape"), LevelId = Shader.PropertyToID("_Level"), UrgentId = Shader.PropertyToID("_Urgent"),
        RadiusId = Shader.PropertyToID("_Radius"), FillId = Shader.PropertyToID("_Fill");

    private AcendedorBoss _boss;
    private NoirBody _body;
    private NoirPole _pole;
    private Actor _actor;
    private Transform _root;
    private Renderer _bulb;
    private Light _light;
    private MaterialPropertyBlock _block;
    private Vector3 _rootRest, _direction = Vector3.up;
    private Quaternion _rootTurn;
    private float _slide, _down, _lantern, _nextInk, _windup, _elapsed, _gain;
    private AcendedorStrike _strike;
    private EnemyAttackArea _area;
    private bool _striking;
    private NoirLampVisual[] _lamps;
    private Transform _hat;
    private Vector3 _hatRest, _beamFrom;
    private Quaternion _hatTurn;
    private Renderer _ring;
    private LineRenderer _beam;
    private float _hatOff, _flooredAge = float.MaxValue;

    public void Configure(AcendedorBoss boss)
    {
        Undress(); _boss = boss;
        if (isActiveAndEnabled) Dress();
    }

    private void OnEnable() { if (!_boss) TryGetComponent(out _boss); if (_boss) Dress(); }
    private void OnDisable() => Undress();
    private void OnDestroy() => _body?.Dispose();

    private void Dress()
    {
        if (!_boss) return;
        if (_body == null) { var style = NoirStyle.Load(); if (!style) return; _body = new NoirBody(gameObject, style); }
        if (_body.IsDressed) return;
        _body.Dress(stretch: Stretch); float h = _body.Height; var g = _body.Style.meshes; var m = _body.Style.materials;
        _hat = _body.Hat(g.topHat, g.topHatBand, new Vector3(.25f, .42f, .27f), Quaternion.Euler(5f, 0f, 4f));
        if (_hat) { _hatRest = _hat.localPosition; _hatTurn = _hat.localRotation; }
        _body.Overcoat(.98f, .04f); _body.Shoulders(1.12f);

        Transform chest = _body.Chest; Vector3 at = (chest ? chest.position : transform.position + Vector3.up * h * .75f) + _body.Turn * Vector3.forward * h * .31f + Vector3.down * h * .08f;
        _body.Add("Lanterna do peito", g.lampHead, _body.Coat, chest, at, _body.Turn, Vector3.one * h * .27f);
        _body.OwnHover();
        var bulb = _body.Add("Chama do peito", g.lampBulb, m.bulb, chest, at, _body.Turn, Vector3.one * h * .27f, false); _bulb = bulb.GetComponent<Renderer>();
        _light = new GameObject("Luz do peito").AddComponent<Light>(); _light.transform.SetParent(bulb, false);
        _light.type = LightType.Point; _light.color = Color.white; _light.range = 6f; _light.shadows = LightShadows.None;

        _pole = new NoirPole(_body, 2.4f, .034f);
        // Above the hips: no humanoid clip writes this bone, so the kneel is an absolute value and never piles up in a hit-stop.
        _root = _body.Bone("root"); if (_root) { _rootRest = _root.localPosition; _rootTurn = _root.localRotation; }
        DressOpportunity();
        _boss.StrikeStarted += OnStrikeStarted; _boss.StrikeLanded += OnStrikeLanded; _boss.DouseEnded += OnDouseEnded; _boss.StateChanged += OnStateChanged; _boss.Floored += OnFloored;
        if (TryGetComponent(out _actor)) { _actor.DamageReceived += OnDamaged; _actor.Died += OnDied; }
        _striking = false; _strike = null; _down = _gain = _slide = _hatOff = 0f; _flooredAge = float.MaxValue; _lantern = 1f; _direction = Vector3.up; _body.SetReveal(1f); _body.SetContour(1.4f);
    }

    private void Undress()
    {
        if (_body == null || !_body.IsDressed) return;
        _boss.StrikeStarted -= OnStrikeStarted; _boss.StrikeLanded -= OnStrikeLanded; _boss.DouseEnded -= OnDouseEnded; _boss.StateChanged -= OnStateChanged; _boss.Floored -= OnFloored;
        foreach (var lamp in _lamps) if (lamp) lamp.SetChance(NoirLampChance.None);
        if (_actor) { _actor.DamageReceived -= OnDamaged; _actor.Died -= OnDied; }
        if (_root) { _root.localPosition = _rootRest; _root.localRotation = _rootTurn; }
        _body.Undress(); _pole = null; _bulb = null; _light = null; _hat = null; _ring = null; _beam = null;
    }

    // The lamps of the arena, the ring of the window and the light that knocks him down.
    private void DressOpportunity()
    {
        _lamps = NoirLampVisual.InRoomOf(transform);
        var chance = _body.Style.Chance; if (!chance) return;
        _ring = _body.Add("Janela (anel)", _body.Style.meshes.square, chance, null, transform.position, Quaternion.identity, Vector3.one, false).GetComponent<Renderer>();
        _ring.enabled = false;
        _beam = _body.Empty("Facho do poste", null, Vector3.zero, Quaternion.identity, Vector3.one).gameObject.AddComponent<LineRenderer>();
        _beam.useWorldSpace = true; _beam.positionCount = 2; _beam.sharedMaterial = chance; _beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _beam.receiveShadows = false; _beam.enabled = false;
    }

    // ------------------------------------------------------------------ what the boss tells

    private void OnStrikeStarted(AcendedorStrike strike, EnemyAttackArea area, float windup)
    { _strike = strike; _area = area; _windup = Mathf.Max(.05f, windup); _elapsed = 0f; _striking = true; }

    // A slow frame may leave the clock of the look behind or ahead: the landing always sets it.
    private void OnStrikeLanded(AcendedorStrike strike, EnemyAttackArea area) { if (_striking) _elapsed = _windup; }
    private void OnDouseEnded(INoirLamp lamp, bool success) { if (success) _gain = 1f; }

    // The burst lamp did this: its light crosses the arena in the same frame that his goes out.
    private void OnFloored(INoirLamp lamp)
    {
        _flooredAge = 0f; _lantern = 0f;
        _beamFrom = lamp.Position + Vector3.up * NoirLampVisual.BulbHeight;
        if (_beam) _beam.enabled = true;
    }

    // Cut before landing, or open: the pole drops at once. A landed blow keeps its follow-through while he chases.
    private void OnStateChanged(AcendedorState state)
    {
        bool open = state == AcendedorState.Kneeling || state == AcendedorState.Broken || state == AcendedorState.Dead;
        if (open || state != AcendedorState.Striking && _elapsed < _windup) _striking = false;
    }

    private void OnDamaged(Actor actor, float damage)
    {
        if (damage <= 0f || Time.time < _nextInk) return;
        _nextInk = Time.time + InkInterval;
        NoirInk.Splash(transform.position, _body.Height * (_boss.IsKneeling ? .5f : .7f), -transform.forward, Mathf.Clamp(damage / 40f, .6f, 1.6f));
    }

    private void OnDied(Actor actor) => NoirInk.Splash(transform.position, _body.Height * .6f, -transform.forward, 2.5f);

    // ------------------------------------------------------------------ frame

    private void LateUpdate()
    {
        if (_pole == null) return;
        float delta = Time.deltaTime; var state = _boss.State;
        bool kneeling = state == AcendedorState.Kneeling, dead = state == AcendedorState.Dead, broken = state == AcendedorState.Broken;
        _down = Mathf.MoveTowards(_down, kneeling || dead ? 1f : broken ? .35f : 0f, delta / .16f);
        if (_root)
        {
            float low = Mathf.SmoothStep(0f, 1f, _down) * _body.Height * .38f;
            _root.localPosition = _rootRest; _root.localRotation = _rootTurn;
            if (_down > 0f) { _root.position += Vector3.down * low; _root.rotation = Quaternion.AngleAxis(_down * 26f, transform.right) * _root.rotation; }
        }

        DropHat(kneeling || dead, delta);
        PaintOpportunity(kneeling, delta);

        // The lantern stutters weakly while he is open; that and the beating contour say "strike now".
        float target = _boss.LanternLit ? 1f : kneeling && _flooredAge > DarkSeconds ? (Mathf.PerlinNoise(Time.time * 9f, 3f) > .45f ? .32f : .1f) : 0f;
        _lantern = Mathf.MoveTowards(_lantern, target, delta / .08f); _gain = Mathf.MoveTowards(_gain, 0f, delta / .5f);
        _block ??= new MaterialPropertyBlock(); float tone = Mathf.Lerp(.1f, 1f, _lantern);
        _block.SetFloat(LitId, tone); _block.SetFloat(DarkId, tone); _block.SetFloat(GlowId, _lantern * .6f + _gain * .8f); _bulb.SetPropertyBlock(_block);
        _light.intensity = 9f * (_lantern + _gain); _light.enabled = _light.intensity > .05f;
        _body.SetContour(kneeling ? 2f + 1.2f * Mathf.Sin(Time.time * 11f) : 1.4f);

        MovePole(state, delta);
    }

    private void PaintOpportunity(bool kneeling, float delta)
    {
        foreach (var lamp in _lamps)
        {
            if (!lamp || lamp.Lamp == null) continue;
            lamp.SetChance(!_boss.IsVulnerableLamp(lamp.Lamp) ? NoirLampChance.None : lamp.Lamp == _boss.DouseTarget ? NoirLampChance.Sure : NoirLampChance.Floors);
        }
        if (_flooredAge < float.MaxValue) _flooredAge += delta;
        if (!_ring) return;
        _block ??= new MaterialPropertyBlock();
        _ring.enabled = kneeling;
        if (kneeling)
        {
            float size = (KneelRing + 1f) / Mathf.Max(.001f, transform.lossyScale.x); // a metre around for the arrows
            _ring.transform.SetPositionAndRotation(transform.position + Vector3.up * .043f, Quaternion.identity); _ring.transform.localScale = new Vector3(size, 1f, size);
            _block.Clear(); _block.SetFloat(ShapeId, 0f); _block.SetFloat(LevelId, 1f); _block.SetFloat(UrgentId, 1f); _block.SetFloat(RadiusId, KneelRing);
            _block.SetFloat(FillId, _boss.KneelRemaining01); _ring.SetPropertyBlock(_block);
        }
        _beam.enabled = _flooredAge < BeamHold + BeamFade;
        if (_beam.enabled)
        {
            float left = 1f - Mathf.Clamp01((_flooredAge - BeamHold) / BeamFade);
            _beam.SetPosition(0, _beamFrom); _beam.SetPosition(1, _bulb.transform.position); // opens from the lamp to him, then thins out
            _beam.startWidth = .3f * left; _beam.endWidth = 1.3f * left;
            _block.Clear(); _block.SetFloat(ShapeId, 2f); _block.SetFloat(LevelId, 1f); _block.SetColor(ColorId, Color.white); _beam.SetPropertyBlock(_block);
        }
        _block.Clear();
    }

    // Seen from above the top hat covers the whole body: on his knees it lies on the floor beside him.
    private void DropHat(bool off, float delta)
    {
        if (!_hat) return;
        _hatOff = Mathf.MoveTowards(_hatOff, off ? 1f : 0f, delta / (off ? .34f : .22f));
        _hat.localPosition = _hatRest; _hat.localRotation = _hatTurn;
        if (_hatOff <= 0f) return;
        float h = _body.Height; var turn = _body.Turn;
        Vector3 ground = transform.position + turn * new Vector3(-.62f, 0f, .15f) * h + Vector3.up * h * .25f; // the pole falls to the other side
        _hat.SetPositionAndRotation(Vector3.Lerp(_hat.position, ground, _hatOff) + Vector3.up * Mathf.Sin(_hatOff * Mathf.PI) * h * .3f,
            Quaternion.Slerp(_hat.rotation, turn * Quaternion.Euler(0f, 0f, 99f), _hatOff));
    }

    private void MovePole(AcendedorState state, float delta)
    {
        var bone = _body.Bone("hand_r"); Vector3 hand = bone ? bone.position : transform.position + Vector3.up * _body.Height * .6f;
        if (_striking)
        {
            _elapsed += delta;
            if (_elapsed < _windup + FollowSeconds)
            {
                StrikePose(hand); _pole.Aim(hand, _direction, _slide); _pole.Pull(null, 0f); _pole.SetGlow(_boss.HasExtraStrike ? 1f : 0f);
                return;
            }
            _striking = false;
        }
        var lamp = state == AcendedorState.RaisingPole ? _boss.DouseTarget : null; Vector3 rest;
        if (lamp != null)
        {
            // Raised high even for a lamp across the arena: the hook calls, the light comes.
            rest = lamp.Position + Vector3.up * NoirLampVisual.BulbHeight - hand; rest.y = Mathf.Max(rest.y, new Vector2(rest.x, rest.z).magnitude * .75f);
        }
        else if (state == AcendedorState.Kneeling || state == AcendedorState.Broken || state == AcendedorState.Dead) rest = transform.right + transform.forward * .5f + Vector3.down * .3f; // dropped to the side
        else rest = Vector3.up + transform.forward * .32f + transform.right * .22f;
        _direction = Vector3.Slerp(_direction.normalized, rest.normalized, 1f - Mathf.Exp(-delta * 14f)); _slide = Mathf.MoveTowards(_slide, 0f, delta * 9f);
        _pole.Aim(hand, _direction, _slide);
        // The light already stolen stays on the hook: the next combo has one more blow.
        _pole.Pull(lamp, lamp != null ? Mathf.Max(.02f, _boss.DouseProgress) : 0f);
        _pole.SetGlow(lamp != null ? _boss.DouseProgress : _boss.HasExtraStrike ? 1f : 0f);
    }

    /// <summary>Direction and slide of the pole for this instant. The tip goes for the drawn edge of the area at the landing.</summary>
    private void StrikePose(Vector3 hand)
    {
        float ready = Mathf.Clamp01(_elapsed / _windup), past = _elapsed - _windup; Vector3 forward = _area.Forward;
        float side = _strike.motion == SkillMotion.PunchLeft ? -1f : 1f; // sweeps start on this side of the body
        float draw = 1f - (1f - ready) * (1f - ready);
        switch (_strike.shape)
        {
            case EnemyAttackShape.Lane:
                Vector3 point = _area.Center + forward * _area.Reach + Vector3.up * .5f; _direction = point - hand;
                float reach = _direction.magnitude - _pole.Reach, back = -_pole.Reach * .3f;
                _slide = past < -SwingLead ? Mathf.Lerp(0f, back, draw) : past < .16f ? Mathf.Lerp(back, reach, Mathf.Clamp01((past + SwingLead) / SwingLead)) : Mathf.Lerp(reach, 0f, (past - .16f) / (FollowSeconds - .16f));
                break;
            case EnemyAttackShape.Circle when _strike.castDistance > 0f:
                // Overhead: raised behind the hat, then the hook falls on the centre of the circle.
                Vector3 fallen = _area.Center + Vector3.up * .1f - hand, raised = Vector3.up * 1.2f - forward * .75f;
                float fall = Mathf.Clamp01((past + SwingLead) / SwingLead);
                // Through the top: a straight interpolation between almost opposite directions could go round the side.
                _direction = fall <= 0f ? Vector3.Slerp(Vector3.up + forward * .3f, raised, draw)
                    : fall < .5f ? Vector3.Slerp(raised, Vector3.up + forward * .5f, fall * 2f) : Vector3.Slerp(Vector3.up + forward * .5f, fallen, fall * 2f - 1f);
                _slide = Mathf.Lerp(0f, fallen.magnitude - _pole.Reach, fall);
                break;
            default:
                bool spin = _strike.shape == EnemyAttackShape.Circle; float half = spin ? 60f : _area.Angle * .5f;
                float swing = Mathf.Clamp01((past + SwingLead) / (spin ? .34f : .17f)), angle = swing <= 0f ? Mathf.Lerp(0f, half + (spin ? 0f : 18f), draw) : Mathf.Lerp(half, spin ? half - 420f : -half, swing);
                Vector3 edge = _area.Center + Quaternion.AngleAxis(angle * side, Vector3.up) * forward * _area.Reach + Vector3.up * .6f;
                _direction = edge - hand; _slide = Mathf.Lerp(-_pole.Reach * .15f, _direction.magnitude - _pole.Reach, swing > 0f ? 1f : 0f);
                break;
        }
    }
}
