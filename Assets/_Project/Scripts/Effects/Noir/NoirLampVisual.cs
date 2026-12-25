using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Bursting this lamp now knocks the boss down: Floors, or Sure when it is the one he is putting out.</summary>
public enum NoirLampChance { None, Floors, Sure }

/// <summary>
/// Street lamp of the noir: post, cone of light and a pool on the floor with exactly the radius of the light rule. While
/// somebody puts it out the light flickers and the ring of the pool burns away; the radius never shrinks, because the rule
/// holds until the end. Nothing is ever drawn over the post or the bulb: its life is a chalk ring at the foot that shows when Dante is near, a
/// blow shakes the post (never the camera) and cracks the glass, and the edge of the pool beats while bursting it floors the
/// boss (<see cref="SetChance"/>). All of it black and white. The pieces may be built in the editor; the lamp is found again on the same object when the scene plays.
/// </summary>
[DisallowMultipleComponent]
public sealed class NoirLampVisual : MonoBehaviour
{
    /// <summary>Metres from the floor to the light.</summary>
    public const float BulbHeight = 3.7f;
    private const float LifeRadius = 1.15f, LifeNear = 3f, LifeFar = 4.5f, LifeAfterBlow = 1.2f, SignSeconds = .16f, BreakSeconds = .45f, FlickerSeconds = .38f, SwaySeconds = .7f;
    private const float FlashSeconds = .38f, WideFlashSeconds = .8f, FadeSeconds = .14f, LightIntensity = 26f;
    private static readonly int LevelId = Shader.PropertyToID("_Level"), DouseId = Shader.PropertyToID("_Douse"),
        RadiusId = Shader.PropertyToID("_Radius"), GrowId = Shader.PropertyToID("_Grow"), LitId = Shader.PropertyToID("_Lit"), DarkId = Shader.PropertyToID("_Dark"), GlowId = Shader.PropertyToID("_Glow"),
        ShapeId = Shader.PropertyToID("_Shape"), StrengthId = Shader.PropertyToID("_Strength"), CoreId = Shader.PropertyToID("_Core"), UrgentId = Shader.PropertyToID("_Urgent"), FillId = Shader.PropertyToID("_Fill"),
        ColorId = Shader.PropertyToID("_BaseColor"), CracksId = Shader.PropertyToID("_Cracks"), MaxId = Shader.PropertyToID("_Max"), HitsId = Shader.PropertyToID("_Hits"),
        BeforeId = Shader.PropertyToID("_Before"), BreakId = Shader.PropertyToID("_Break");

    [SerializeField] private Renderer _pool, _cone, _flash, _bulb;
    [SerializeField] private GameObject _whole, _broken;
    [SerializeField] private Light _light;

    private INoirLamp _lamp;
    private MaterialPropertyBlock _block;
    private float _level = 1f, _shownLevel = -1f, _shownDouse = -1f, _flashAge = float.MaxValue, _seed, _flashRadius = 1f;
    private bool _wide;
    // Made on first use and never saved, so lamps already built into a scene have it too.
    private Renderer _edge, _life;
    private Transform _post;
    private NoirLampChance _worth;
    private float _chance, _urgent, _lifeShown, _distance = float.MaxValue, _hurtAge = float.MaxValue, _sway;
    private int _before, _shownHits = -1;
    private bool _breakable;

    public INoirLamp Lamp => _lamp;

    // Only in rooms with a drawn contour; without it nothing is cut.
    private Texture _contour;
    private Vector4 _contourArea;
    /// <summary>The pool and the flash end at the wall of the room. Values of <see cref="NoirRoomArt.Contour"/>.</summary>
    public void CutAt(Texture contour, Vector4 area) { _contour = contour; _contourArea = area; if (_pool) Paint(true); }
    private void Cut() { if (!_contour) return; _block.SetTexture(NoirRoomArt.ContourId, _contour); _block.SetVector(NoirRoomArt.ContourAreaId, _contourArea); }

    private float FlashLength => _wide ? WideFlashSeconds : FlashSeconds;

    public void Configure(INoirLamp lamp)
    {
        Unbind(); _lamp = lamp;
        if (!_pool) Build();
        if (_lamp == null) return;
        Fit(); Bind();
        _level = _lamp.State == NoirLampState.Lit ? 1f : 0f; _flashAge = float.MaxValue;
        ShowHead(); Paint(true);
    }

    /// <summary>Lamps of the room of <paramref name="inside"/>: those under its nearest ancestor that has any.</summary>
    public static NoirLampVisual[] InRoomOf(Transform inside)
    {
        for (var root = inside.parent; root; root = root.parent)
        {
            var lamps = root.GetComponentsInChildren<NoirLampVisual>(true); if (lamps.Length > 0) return lamps;
        }
        return System.Array.Empty<NoirLampVisual>();
    }

    /// <summary>The edge of the pool says that bursting this lamp now floors the boss. Stays until the next call and hides by itself while the lamp is not lit.</summary>
    public void SetChance(NoirLampChance worth) => _worth = worth;

    /// <summary>Whether blows count on this lamp now, and how far Dante is: its life shows only up close, or for a moment after a blow.</summary>
    public void SetBreakable(bool breakable, float distance) { _breakable = breakable; _distance = distance; }

    // ------------------------------------------------------------------ blows

    private void OnDamaged(INoirLamp lamp, int amount)
    {
        _before = lamp.HitsLeft + amount; _hurtAge = 0f;
        _sway = (_sway > 0f ? -1f : 1f) * Mathf.Lerp(2.5f, 5f, (amount - 1) / 2f); // a second blow leans to the other side
        NoirInk.Splinters(transform.position + Vector3.up * BulbHeight, 4 + 4 * amount);
    }

    private void PaintLife()
    {
        // Read every frame: a room that starts over gives the points back without any event.
        bool lit = _lamp.State == NoirLampState.Lit; int max = Mathf.Max(1, _lamp.MaxHits), hits = Mathf.Clamp(_lamp.HitsLeft, 0, max); float broken = Mathf.Clamp01(_hurtAge / BreakSeconds);
        float goal = !_breakable ? 0f : _hurtAge < LifeAfterBlow ? 1f : Mathf.SmoothStep(0f, 1f, (LifeFar - _distance) / (LifeFar - LifeNear));
        // The strokes of the last blow are still seen breaking after the lamp burst.
        _lifeShown = lit ? Mathf.MoveTowards(_lifeShown, goal, Time.deltaTime / SignSeconds) : _lamp.State == NoirLampState.Burst ? 1f - broken : 0f;
        if (!Show(ref _life, _lifeShown > 0f, "Vida do poste", LifeRadius + .6f, .041f)) return;
        _block.SetFloat(ShapeId, 1f); _block.SetFloat(LevelId, _lifeShown); _block.SetFloat(RadiusId, LifeRadius); _block.SetFloat(MaxId, max); _block.SetFloat(HitsId, hits);
        _block.SetFloat(BeforeId, _before); _block.SetFloat(BreakId, broken); _life.SetPropertyBlock(_block);
    }

    /// <summary>White mark on the floor, made on first use. False while there is nothing to draw; otherwise the block is ready for it.</summary>
    private bool Show(ref Renderer mark, bool on, string label, float half, float height)
    {
        if (on && !mark)
        {
            var style = NoirStyle.Load(); if (!style || !style.Chance) return false;
            mark = Piece(label, transform, style.meshes.square, style.Chance, Vector3.up * height, false); mark.transform.localScale = new Vector3(half, 1f, half);
        }
        if (mark) mark.enabled = on;
        if (!on) return false;
        _block ??= new MaterialPropertyBlock(); _block.Clear(); _block.SetColor(ColorId, Color.white); return true;
    }

    // The post shakes on its foot; the pool and the cone stay, because they are the rule.
    private void Sway()
    {
        if (_sway == 0f) return;
        bool over = _hurtAge >= SwaySeconds; float left = 1f - Mathf.Clamp01(_hurtAge / SwaySeconds);
        var lean = over ? Quaternion.identity : Quaternion.Euler(0f, 0f, _sway * left * left * Mathf.Cos(_hurtAge * 34f));
        if (over) _sway = 0f;
        if (!_post) _post = transform.Find("Poste"); // also in lamps built before this
        if (_post) _post.localRotation = lean;
        Lean(_whole.transform, lean); Lean(_broken.transform, lean);
    }

    private static void Lean(Transform head, Quaternion lean) { head.localPosition = lean * (Vector3.up * BulbHeight); head.localRotation = lean; }

    // ------------------------------------------------------------------ opportunity

    private void PaintChance()
    {
        if (_lamp.State != NoirLampState.Lit) _chance = _urgent = 0f; // burst or dark: gone at once
        else
        {
            float step = Time.deltaTime / SignSeconds;
            _chance = Mathf.MoveTowards(_chance, _worth == NoirLampChance.None ? 0f : 1f, step); _urgent = Mathf.MoveTowards(_urgent, _worth == NoirLampChance.Sure ? 1f : 0f, step);
        }
        // Its own piece over the pool: it holds steady while the light fails.
        if (!Show(ref _edge, _chance > 0f, "Borda da poça", _lamp.LightRadius + .3f, .038f)) return;
        _block.SetFloat(ShapeId, 3f); _block.SetFloat(LevelId, _chance); _block.SetFloat(UrgentId, _urgent); _block.SetFloat(RadiusId, _lamp.LightRadius);
        _block.SetFloat(FillId, 1f - _lamp.DouseProgress); _edge.SetPropertyBlock(_block);
    }

    /// <summary>
    /// Flash of the lamp that just burst, on the floor with the exact radius of the stun. When it covers the whole arena (boss)
    /// it becomes a ring that crosses the floor around the same small star: big, but the floor is never white all over.
    /// </summary>
    public static void Flash(in NoirFlash flash)
    {
        if (flash.Lamp is Component lamp && lamp && lamp.TryGetComponent(out NoirLampVisual visual) && visual._flash) visual.StartFlash(flash.Radius);
    }

    private void StartFlash(float radius)
    {
        _flashRadius = Mathf.Max(.1f, radius); _wide = _flashRadius > _lamp.LightRadius * 3f; _flashAge = 0f;
        _flash.transform.localScale = new Vector3(_flashRadius, 1f, _flashRadius); Paint(true);
    }

    private void OnEnable()
    {
        _seed = Mathf.Repeat(transform.position.x * 1.7f + transform.position.z * 3.1f, 50f);
        if (_lamp == null && TryGetComponent(out INoirLamp lamp)) Configure(lamp); else Bind();
    }

    private void OnDisable() { Unbind(); _worth = NoirLampChance.None; _breakable = false; _chance = _urgent = _lifeShown = 0f; _hurtAge = float.MaxValue; Sway(); if (_edge) _edge.enabled = false; if (_life) _life.enabled = false; }

    private void Bind() { if (_lamp == null) return; Unbind(); _lamp.StateChanged += OnStateChanged; _lamp.Damaged += OnDamaged; }
    private void Unbind() { if (_lamp == null) return; _lamp.StateChanged -= OnStateChanged; _lamp.Damaged -= OnDamaged; }

    private void OnStateChanged(INoirLamp lamp)
    {
        if (lamp.State == NoirLampState.Burst) { _level = 0f; NoirInk.Splinters(transform.position + Vector3.up * BulbHeight, 14); }
        ShowHead();
    }

    private void Update()
    {
        if (_lamp == null) return;
        bool lit = _lamp.State == NoirLampState.Lit;
        float douse = lit ? _lamp.DouseProgress : 0f, target = lit ? 1f : 0f;
        if (douse > 0f)
        {
            // Failing light: slow stutters at first, faster near the end. Never fully dark before the rule says so.
            float stutter = Mathf.PerlinNoise(_seed, Time.time * Mathf.Lerp(5f, 16f, douse));
            target = Mathf.Lerp(1f, stutter > .5f ? .72f : .3f, Mathf.Clamp01(douse * 2f));
        }
        if (_hurtAge < LifeAfterBlow) _hurtAge += Time.deltaTime;
        bool flicker = lit && _hurtAge < FlickerSeconds; if (flicker) target = Mathf.Repeat(_hurtAge * 11f, 1f) < .5f ? .12f : 1f;
        _level = Mathf.MoveTowards(_level, target, Time.deltaTime / (flicker ? .025f : douse > 0f ? .04f : FadeSeconds));
        if (_flashAge < FlashLength) _flashAge += Time.deltaTime;
        Paint(false); PaintChance(); PaintLife(); Sway();
    }

    private void Paint(bool force)
    {
        bool flashing = _flashAge < FlashLength;
        float douse = _lamp != null && _lamp.State == NoirLampState.Lit ? _lamp.DouseProgress : 0f; int hits = _lamp?.HitsLeft ?? 0;
        float cracks = _lamp == null || _lamp.MaxHits <= 0 ? 0f : 1f - Mathf.Clamp01(hits / (float)_lamp.MaxHits);
        if (!force && !flashing && !_flash.enabled && Mathf.Approximately(_level, _shownLevel) && Mathf.Approximately(douse, _shownDouse) && hits == _shownHits) return;
        _shownLevel = _level; _shownDouse = douse; _shownHits = hits; _block ??= new MaterialPropertyBlock();

        _block.Clear(); _block.SetFloat(LevelId, _level); _block.SetFloat(DouseId, douse); _block.SetFloat(RadiusId, _lamp?.LightRadius ?? 1f); _block.SetFloat(CracksId, cracks); Cut();
        _pool.SetPropertyBlock(_block); _pool.enabled = _level > .01f;
        _block.Clear(); _block.SetFloat(LevelId, _level); Cut(); _cone.SetPropertyBlock(_block); _cone.enabled = _level > .01f;
        _block.Clear(); float bulb = Mathf.Lerp(.12f, 1f, _level); _block.SetFloat(LitId, bulb); _block.SetFloat(DarkId, bulb); _block.SetFloat(GlowId, _level * .7f); _block.SetFloat(CracksId, cracks);
        _bulb.SetPropertyBlock(_block);

        float age = Mathf.Clamp01(_flashAge / FlashLength), flash = flashing ? (1f - age) * (1f - age) : 0f;
        _flash.enabled = flashing;
        if (flashing)
        {
            _block.Clear(); _block.SetFloat(LevelId, flash); _block.SetFloat(GrowId, _wide ? age : 1f - Mathf.Pow(1f - age, 4f));
            if (_wide) { _block.SetFloat(ShapeId, 2f); _block.SetFloat(StrengthId, .55f); _block.SetFloat(CoreId, _lamp.LightRadius); }
            Cut(); _flash.SetPropertyBlock(_block);
        }
        _light.intensity = LightIntensity * Mathf.Max(_level, flash * 1.6f); _light.enabled = _light.intensity > .05f;
    }

    private void ShowHead()
    {
        bool broken = _lamp != null && _lamp.State == NoirLampState.Burst;
        _whole.SetActive(!broken); _broken.SetActive(broken);
    }

    private void Fit()
    {
        float radius = _lamp.LightRadius;
        _pool.transform.localScale = new Vector3(radius, 1f, radius);
        _cone.transform.localScale = new Vector3(radius, BulbHeight, radius);
        _light.spotAngle = Mathf.Clamp(2f * Mathf.Atan(radius / BulbHeight) * Mathf.Rad2Deg, 20f, 160f); _light.innerSpotAngle = _light.spotAngle * .8f;
        _light.range = Mathf.Sqrt(radius * radius + BulbHeight * BulbHeight) * 1.7f;
    }

    private void Build()
    {
        var style = NoirStyle.Load(); if (!style) { enabled = false; return; }
        var m = style.materials; var g = style.meshes;
        Piece("Poste", transform, g.post, m.iron, Vector3.zero, true);
        _whole = new GameObject("Lanterna"); _whole.transform.SetParent(transform, false); _whole.transform.localPosition = Vector3.up * BulbHeight;
        Piece("Chapéu", _whole.transform, g.lampHead, m.iron, Vector3.zero, true);
        _bulb = Piece("Lâmpada", _whole.transform, g.lampBulb, m.bulb, Vector3.zero, false);
        _broken = Piece("Lanterna quebrada", transform, g.lampBroken, m.iron, Vector3.up * BulbHeight, true).gameObject;
        _pool = Piece("Poça de luz", transform, g.square, m.pool, Vector3.up * .018f, false);
        _flash = Piece("Clarão", transform, g.square, m.flash, Vector3.up * .035f, false); _flash.enabled = false;
        _cone = Piece("Cone", transform, g.cone, m.cone, Vector3.zero, false);
        _light = new GameObject("Luz").AddComponent<Light>(); _light.transform.SetParent(transform, false);
        _light.transform.localPosition = Vector3.up * BulbHeight; _light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        _light.type = LightType.Spot; _light.color = Color.white; _light.shadows = LightShadows.None;
    }

    private static MeshRenderer Piece(string label, Transform parent, Mesh mesh, Material material, Vector3 at, bool shadow)
    {
        var piece = new GameObject(label); piece.transform.SetParent(parent, false); piece.transform.localPosition = at;
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = piece.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
        renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return renderer;
    }
}
