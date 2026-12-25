using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Provisional noir body over the current enemy, one silhouette per archetype. While hidden only two white eyes remain, plus
/// the light some of them carry (cigar, fuse, lens). It touches renderers and adds children without colliders, nothing else,
/// and gives everything back when disabled. Attack warnings are other objects and never depend on it.
/// </summary>
[DisallowMultipleComponent, DefaultExecutionOrder(100)] // after the pose of the frame: the helper's pole follows the hand
public sealed class NoirEnemyLook : MonoBehaviour
{
    // Drawn a little bigger than the body the game hits: at the distance of the camera the silhouette is all there is.
    private const float Stretch = 1.2f;
    private const float RevealSeconds = .12f, InkInterval = .07f;

    private struct Spark { public Transform Piece; public Vector3 Size; public float Speed, Depth; }

    private readonly List<Spark> _sparks = new List<Spark>();
    private INoirVisibility _visibility;
    private ArchetypeId _id;
    private NoirBody _body;
    private NoirPole _pole;
    private NoirLampHelper _helper;
    private Actor _actor;
    private EnemyCombatActions _actions;
    private Transform _eyes, _rat, _camera;
    private Vector3 _ratRest, _lastPosition;
    private float _reveal = 1f, _shown = -1f, _nextInk, _blink, _stride, _rear;
    private bool _configured;

    private bool IsRat => _id == ArchetypeId.Swarm;
    private bool IsHidden => _visibility != null && !_visibility.Revealed;
    private float Height => _body.Height;

    /// <summary>A <see cref="NoirLampHelper"/> on the same object dresses it as the helper, whatever the archetype.</summary>
    public void Configure(INoirVisibility visibility, ArchetypeId id)
    {
        Undress();
        _visibility = visibility; _id = id; _configured = true;
        if (isActiveAndEnabled) Dress();
    }

    private void OnEnable() { if (_configured) Dress(); }
    private void OnDisable() => Undress();
    private void OnDestroy() => _body?.Dispose();

    // ------------------------------------------------------------------ dressing

    private void Dress()
    {
        if (_body == null) { var style = NoirStyle.Load(); if (!style) return; _body = new NoirBody(gameObject, style); }
        if (_body.IsDressed) return;
        _body.Dress(IsRat, Stretch); TryGetComponent(out _helper);
        if (IsRat) BuildRat(); else if (_helper) DressHelper(); else DressArchetype();
        _body.OwnHover();
        // The Acendedor's helper carries a short pole with a small light, so he is never taken for a thug, not even in the dark.
        if (_helper) _pole = new NoirPole(_body, 1.5f, .045f);
        _eyes = _body.Add("Olhos", _body.Style.meshes.eyes, _body.Style.materials.white, null, transform.position, Quaternion.identity,
            Vector3.one * (IsRat ? .16f : Mathf.Clamp(Height * .15f, .16f, .3f)), false);
        if (TryGetComponent(out _actor)) { _actor.DamageReceived += OnDamaged; _actor.Died += OnDied; }
        TryGetComponent(out _actions);
        _lastPosition = transform.position; _blink = Random.value * 4f;
        _reveal = IsHidden ? 0f : 1f; _shown = -1f; Show();
    }

    private void Undress()
    {
        if (_body == null || !_body.IsDressed) return;
        if (_actor) { _actor.DamageReceived -= OnDamaged; _actor.Died -= OnDied; }
        _body.Undress(); _sparks.Clear(); _pole = null; _eyes = _rat = null;
    }

    private void DressArchetype()
    {
        var g = _body.Style.meshes; var head = _body.Head; var chest = _body.Chest; Vector3 front = _body.Turn * Vector3.forward, right = _body.Turn * Vector3.right;
        switch (_id)
        {
            case ArchetypeId.Heavy: // Leão de chácara: a wall with a small bowler and a cigar
                _body.Hat(g.bowler, g.bowlerBand, new Vector3(.21f, .19f, .23f), Quaternion.identity);
                _body.Shoulders(1.35f); _body.Overcoat(1.42f, .36f);
                if (!head) break;
                Vector3 mouth = head.position + Vector3.up * Height * .035f + front * Height * .13f + right * Height * .035f; var cigar = Quaternion.LookRotation(front + right * .35f);
                _body.Add("Charuto", g.cigar, _body.Pale, head, mouth, cigar, Vector3.one * Height * .13f);
                AddSpark(_body.Dot("Brasa", head, mouth + cigar * Vector3.forward * Height * .13f, .034f), 1.7f, .45f);
                break;
            case ArchetypeId.Charger: // docker: no brim, only shoulders, scarf and a cap pulled over the ears
                _body.Hat(g.beanie, g.beanieBand, new Vector3(.17f, .2f, .18f), Quaternion.identity);
                _body.Shoulders(1.55f); _body.Overcoat(1.15f, .48f); Scarf(.8f);
                break;
            case ArchetypeId.Rush: // Batedor: thin, short jacket, hat thrown back and a long scarf
                _body.Hat(g.hat, g.hatBand, new Vector3(.23f, .2f, .25f), Quaternion.Euler(-16f, 0f, 8f));
                _body.Overcoat(.74f, .5f); Scarf(1.5f);
                break;
            case ArchetypeId.Sniper: // Atirador da janela: the tallest and narrowest, a rifle as long as he is
                _body.Hat(g.hat, g.hatBand, new Vector3(.36f, .4f, .38f), Quaternion.Euler(9f, 0f, 0f));
                _body.Overcoat(.74f, .08f);
                var rifle = _body.InHand("Rifle", g.rifle, .85f);
                if (rifle) AddSpark(_body.Dot("Lente", rifle, rifle.TransformPoint(new Vector3(0f, .13f, .3f)), .03f), 3f, .6f);
                break;
            case ArchetypeId.SpreadShooter: // drum gun
                _body.Hat(g.hat, g.hatBand, new Vector3(.3f, .25f, .33f), Quaternion.Euler(6f, 0f, -7f));
                _body.Shoulders(1.05f); _body.Overcoat(1f, .22f); _body.InHand("Metralhadora", g.drumGun, .5f);
                break;
            case ArchetypeId.ShieldSupport: // Homem do guarda-chuva: seen from above he is the umbrella
                _body.Hat(g.bowler, g.bowlerBand, new Vector3(.21f, .19f, .23f), Quaternion.identity); _body.Overcoat(.9f, .1f);
                if (!chest) break;
                var tilt = _body.Turn * Quaternion.Euler(-24f, 0f, 10f); Vector3 grip = chest.position + right * Height * .2f;
                _body.Add("Guarda-chuva", g.umbrella, _body.Coat, chest, grip, tilt, Vector3.one * Height * .62f);
                _body.Add("Varetas", g.umbrellaRibs, _body.Pale, chest, grip, tilt, Vector3.one * Height * .62f);
                break;
            case ArchetypeId.Bomber: // Homem-bomba: the round bomb hugged in front of him, with its fuse lit
                _body.Hat(g.cap, null, new Vector3(.19f, .16f, .2f), Quaternion.identity); _body.Overcoat(1.05f, .4f);
                if (!chest) break;
                Vector3 bomb = chest.position + front * Height * .3f + Vector3.down * Height * .1f;
                _body.Add("Bomba", g.bomb, _body.Coat, chest, bomb, _body.Turn, Vector3.one * Height * .17f);
                _body.Add("Pavio", g.fuse, _body.Pale, chest, bomb, _body.Turn, Vector3.one * Height * .17f);
                AddSpark(_body.Dot("Faísca", chest, bomb + _body.Turn * new Vector3(.32f, 1.78f, 0f) * Height * .17f, .045f), 19f, .5f);
                break;
            case ArchetypeId.Shooter: // Pistoleiro
                _body.Hat(g.hat, g.hatBand, new Vector3(.275f, .31f, .3f), Quaternion.Euler(6f, 0f, 0f));
                _body.Overcoat(.84f, .14f); _body.InHand("Pistola", g.gun, .3f);
                break;
            default: // Capanga, and whoever has no body of his own yet
                _body.Hat(g.hat, g.hatBand, new Vector3(.3f, .25f, .33f), Quaternion.Euler(6f, 0f, 0f));
                _body.Overcoat(1.12f, .26f);
                break;
        }
    }

    private void DressHelper()
    {
        _body.Hat(_body.Style.meshes.cap, null, new Vector3(.21f, .17f, .22f), Quaternion.Euler(4f, 0f, 0f));
        _body.Overcoat(.86f, .42f);
    }

    private void Scarf(float length)
    {
        if (!_body.Head || !_body.Chest) return;
        Vector3 neck = new Vector3(_body.Chest.position.x, _body.Head.position.y - Height * .045f, _body.Chest.position.z);
        _body.Add("Cachecol", _body.Style.meshes.scarf, _body.Pale, _body.Chest, neck, _body.Turn, new Vector3(1f, 1f, length) * Height * .3f);
    }

    private void AddSpark(Transform piece, float speed, float depth) => _sparks.Add(new Spark { Piece = piece, Size = piece.localScale, Speed = speed, Depth = depth });

    private void BuildRat()
    {
        float length = Mathf.Clamp(Height * .85f, .7f, 1.3f); var g = _body.Style.meshes;
        _rat = _body.Add("Rato", g.ratBody, _body.Coat, null, transform.position, transform.rotation, Vector3.one * length);
        _body.Add("Rabo", g.ratTail, _body.Pale, _rat, transform.position, transform.rotation, Vector3.one * length);
        _ratRest = _rat.localPosition;
    }

    // ------------------------------------------------------------------ frame

    private void LateUpdate()
    {
        if (_body == null || !_body.IsDressed) return;
        float delta = Time.deltaTime;
        _reveal = Mathf.MoveTowards(_reveal, IsHidden ? 0f : 1f, delta / RevealSeconds);
        if (!Mathf.Approximately(_reveal, _shown)) Show();
        if (_rat && delta > 0f) MoveRat(delta);
        if (_eyes && _reveal < 1f) PlaceEyes(delta);
        if (_actor && _actor.IsDead) return;
        if (_pole != null) MovePole();
        foreach (var spark in _sparks)
            if (spark.Piece) spark.Piece.localScale = spark.Size * (1f - spark.Depth * (.5f + .5f * Mathf.Sin(Time.time * spark.Speed) * Mathf.Sin(Time.time * spark.Speed * .37f + 1f)));
    }

    private void Show()
    {
        _shown = _reveal; _body.SetReveal(_reveal);
        if (_eyes) _eyes.gameObject.SetActive(_reveal < .99f && !(_actor && _actor.IsDead));
    }

    private void MovePole()
    {
        var hand = _body.Bone("hand_r"); Vector3 at = hand ? hand.position : transform.position + Vector3.up * Height * .7f;
        var lamp = _helper ? _helper.TargetLamp : null;
        if (lamp != null && _helper.State == NoirLampHelperState.Dousing)
        {
            _pole.Aim(at, lamp.Position + Vector3.up * NoirLampVisual.BulbHeight - at, 0f);
            _pole.Pull(lamp, Mathf.Max(.02f, _helper.Progress)); _pole.SetGlow(.6f + _helper.Progress * .7f);
            return;
        }
        // On his way to a lamp he carries the light high; fighting, the pole is only a stick.
        bool walking = _helper && _helper.State == NoirLampHelperState.Walking;
        _pole.Aim(at, Vector3.up * (walking ? 1.3f : .55f) + transform.forward * (walking ? .25f : .8f), 0f);
        _pole.Pull(null, 0f); _pole.SetGlow(walking ? .8f : 0f);
    }

    private void PlaceEyes(float delta)
    {
        if (!_camera) { var view = Camera.main; if (!view) return; _camera = view.transform; }
        Vector3 at = _rat ? _rat.position + _rat.forward * Height * .3f + Vector3.up * .28f : _body.Head ? _body.Head.position + Vector3.up * Height * .06f : transform.position + Vector3.up * Height;
        Vector3 towards = (_camera.position - at).normalized, flat = new Vector3(towards.x, 0f, towards.z).normalized;
        Vector3 look = transform.forward * .6f + flat; look.y = 0f; if (look.sqrMagnitude < .01f) look = flat;
        // In front of hat or umbrella for this camera, whatever side the enemy is facing: they must always tell where he is.
        _eyes.SetPositionAndRotation(at + towards * Height * (_id == ArchetypeId.ShieldSupport ? .85f : .36f), Quaternion.LookRotation(look));
        _blink = Mathf.Repeat(_blink + delta, 4f);
        Vector3 scale = _eyes.localScale; scale.y = scale.x * (_blink < .09f ? .12f : 1f) * (1f - _reveal * .5f); _eyes.localScale = scale;
    }

    private void MoveRat(float delta)
    {
        Vector3 moved = transform.position - _lastPosition; _lastPosition = transform.position; moved.y = 0f;
        float speed = Mathf.Min(moved.magnitude / delta, 8f);
        _stride += delta * (4f + speed * 3.2f); _rear = Mathf.MoveTowards(_rear, _actions && _actions.IsWindingUp ? 1f : 0f, delta * 6f);
        float run = Mathf.Clamp01(speed / 2f), scale = Mathf.Max(.01f, transform.lossyScale.y);
        _rat.localPosition = _ratRest + Vector3.up * (Mathf.Abs(Mathf.Sin(_stride)) * .09f * run / scale);
        _rat.localRotation = Quaternion.Euler(-32f * _rear + Mathf.Sin(_stride * 2f) * 7f * run, Mathf.Sin(_stride) * 9f * run, 0f);
    }

    // ------------------------------------------------------------------ ink

    private void OnDamaged(Actor actor, float damage)
    {
        if (damage <= 0f || Time.time < _nextInk) return;
        _nextInk = Time.time + InkInterval;
        NoirInk.Splash(transform.position, WoundHeight, -transform.forward, Mathf.Clamp(damage / 40f, .5f, 1.4f));
    }

    private void OnDied(Actor actor)
    {
        NoirInk.Splash(transform.position, WoundHeight, -transform.forward, 2f);
        if (_eyes) _eyes.gameObject.SetActive(false);
        foreach (var spark in _sparks) if (spark.Piece) spark.Piece.gameObject.SetActive(false);
        if (_pole != null) { _pole.Pull(null, 0f); _pole.SetGlow(0f); }
    }

    private float WoundHeight => IsRat ? .3f : Height * .75f;
}
