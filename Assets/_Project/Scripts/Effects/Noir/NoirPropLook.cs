using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Look of what a blow sets off in the drawn rooms: striped area of the danger, stripes on the piece while it can be struck, the blow
/// itself and what is left of it. The rules (<see cref="NoirRoomProp"/>, <see cref="NoirBarTables"/>) are elsewhere and never look here, so
/// any of this can be replaced. No colliders. Black and white only: red belongs to the enemies.
/// </summary>
public abstract class NoirPropLook : MonoBehaviour
{
    private const float ImpactSeconds = .34f;
    private static readonly int LevelId = Shader.PropertyToID("_Level"), GrowId = Shader.PropertyToID("_Grow"), OpacityId = Shader.PropertyToID("_OcclusionOpacity");
    protected static readonly Quaternion None = Quaternion.identity;

    private NoirRoomProp _prop; private Renderer _area, _flash, _spikes; private Component _mark; private NoirPropState _last; private float _age = float.MaxValue, _reach = 1f, _force = 1f; private bool _spiked; private MaterialPropertyBlock _block;
    protected NoirStyle Style { get; private set; }

    protected void Bind(NoirRoomProp prop)
    {
        _prop = prop; Style = NoirStyle.Load(); if (!Style) { enabled = false; return; }
        _last = prop.State; Build();
        _flash = NoirTramLook.Piece("Baque", transform, Style.meshes.square, Style.materials.flash, Vector3.zero, None, Vector3.one, false); _flash.enabled = false;
        var lines = new NoirTones(); const int count = 26;
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count + .13f * (i * 7 % 5), up = .12f + .5f * (i * 5 % 7) / 7f, far = .72f + .28f * (i * 3 % 4) / 3f; var way = new Vector3(Mathf.Sin(a), up, Mathf.Cos(a)).normalized;
            lines.Bar(way * far * (.34f + .1f * (i % 3)), way * far, .032f + .016f * (i % 3), i % 4 == 0 ? .7f : 1f, 1f);
        }
        _spikes = Draw("Riscos do baque", transform, lines); _spikes.enabled = false;
    }

    /// <summary>The exact area of the danger, off until the warning.</summary>
    protected void Danger(Renderer area) { _area = area; _area.name = "Listras do perigo"; NoirRoomArt.SetHazard(_area, true); _area.enabled = false; }

    protected abstract void Build();
    protected abstract void Paint(NoirPropState state);
    protected virtual void Entered(NoirPropState state, NoirPropState before) { }

    private void LateUpdate()
    {
        if (!_prop || !_area) return;
        var state = _prop.State; bool warning = state == NoirPropState.Warning;
        if (_age < ImpactSeconds) _age += Time.deltaTime;
        if (state != _last) { var before = _last; _last = state; if (state == NoirPropState.Ready) _age = float.MaxValue; Entered(state, before); }
        if (_area.enabled != warning) _area.enabled = warning;
        if (_mark) Show(_mark, state == NoirPropState.Ready && _prop.Powered);
        bool hit = _age < ImpactSeconds; if (_flash.enabled != hit) { _flash.enabled = hit; _spikes.enabled = hit && _spiked; }
        if (hit)
        {
            float age = Mathf.Clamp01(_age / ImpactSeconds), grow = 1f - Mathf.Pow(1f - age, 4f); _block ??= new MaterialPropertyBlock();
            _block.Clear(); _block.SetFloat(LevelId, (1f - age) * (1f - age) * .55f * _force); _block.SetFloat(GrowId, grow); _flash.SetPropertyBlock(_block);
            _block.Clear(); _block.SetFloat(OpacityId, age < .45f ? 1f : (1f - age) / .55f); _spikes.SetPropertyBlock(_block); _spikes.transform.localScale = Vector3.one * (_reach * (.45f + .6f * grow));
        }
        Paint(state);
    }

    /// <summary>White lines, a flash on the floor and dust where something heavy lands.</summary>
    protected void Strike(Vector3 local, float reach, float force, int puffs, bool spiked = true)
    {
        _age = 0f; _spiked = spiked; _reach = reach; _force = force; _flash.transform.localPosition = new Vector3(local.x, .035f, local.z); _flash.transform.localScale = new Vector3(reach, 1f, reach); _spikes.transform.localPosition = local;
        Vector3 at = transform.TransformPoint(local); NoirInk.Dust(new Vector3(at.x, 0f, at.z), reach * .75f, puffs); NoirInk.Splinters(at + Vector3.up * .2f, 14);
    }

    protected static float Wave(float speed, float phase = 0f) => Mathf.Sin(Time.time * speed + phase);
    protected Transform Group(string label, Transform parent, Vector3 at) { var group = new GameObject(label).transform; group.SetParent(parent, false); group.localPosition = at; return group; }
    protected Renderer Draw(string label, Transform parent, NoirTones tones) => NoirTramLook.Piece(label, parent, tones.ToMesh(label), Style.materials.tone ? Style.materials.tone : Style.materials.white, Vector3.zero, None, Vector3.one, false);
    protected Renderer Draw(string label, Transform parent, ServerCoreGeometry solid, Material material, bool shadow) => NoirTramLook.Piece(label, parent, solid.ToMesh(label), material, Vector3.zero, None, Vector3.one, shadow);
    protected static void Show(Component piece, bool on) { if (piece.gameObject.activeSelf != on) piece.gameObject.SetActive(on); }

    /// <summary>What says "strike here", only while striking does something.</summary>
    protected void Mark(Component mark) { _mark = mark; Show(mark, false); }

    /// <summary>Foot of iron as on the sign; its stripes and the dashes around it are the mark.</summary>
    protected void StrikeBase(Transform parent)
    {
        NoirTramLook.Piece("Base", parent, Style.meshes.signBase, Style.materials.iron, Vector3.zero, None, Vector3.one, true); var rim = new NoirTones(); rim.Ring(Vector3.up * .03f, .44f, .035f, .5f, 14); Draw("Aro da base", parent, rim);
        var mark = Group("Marca de golpe", parent, Vector3.zero); NoirTramLook.Piece("Listras da base", mark, Style.meshes.signBaseEdge, Style.materials.edge, Vector3.zero, None, Vector3.one, false);
        var dashes = new NoirTones(); const int count = 14;
        for (int i = 0; i < count; i++) { float a = i * Mathf.PI * 2f / count, b = a + Mathf.PI * 2f / count; Vector3 P(float t, float r) => new Vector3(Mathf.Sin(t) * r, .012f, Mathf.Cos(t) * r); dashes.Quad(P(a, .56f), P(a, .68f), P(b, .68f), P(b, .56f), i % 2 == 0 ? .9f : .02f); }
        Draw("Tracejado", mark, dashes); Mark(mark);
    }

    /// <summary>Door of the bar on the barrier <paramref name="barrier"/>, whose switching it follows. <paramref name="inward"/> points into the room.</summary>
    internal static void BarDoor(Transform barrier, float width, Vector3 inward) => NoirRunArt.BarDoor(barrier, width, inward);
}

/// <summary>
/// Winch, chain and chandelier. The chain runs out along the warning, the chandelier drops at the end of it, breaks and its light goes out.
/// While it hangs it turns almost to nothing whenever it covers somebody.
/// </summary>
public sealed class NoirChandelierLook : NoirPropLook
{
    private const float Rest = .16f, Wide = 1.5f, Faded = .16f, LookSeconds = .08f, Ceiling = 1.5f;
    private static readonly int OpacityId = Shader.PropertyToID("_OcclusionOpacity");
    private static readonly Collider[] Overlaps = new Collider[64];
    private NoirChandelier _rule; private Transform _ring, _wheel, _loose; private Component _candles, _light, _chain, _stub, _rush, _glass; private Renderer[] _hanging; private Vector3 _fall, _pull; private Camera _camera;
    private float _opacity = 1f, _wait; private bool _covers; private MaterialPropertyBlock _fade;

    public void Configure(NoirChandelier rule) { _rule = rule; _fall = transform.InverseTransformPoint(rule.FallPoint); Bind(rule); }

    protected override void Build()
    {
        float radius = _rule.Tuning.radius; Danger(NoirRoomArt.HazardDisc(transform, _fall + Vector3.up * .022f, radius)); StrikeBase(transform); Vector3 hub = Vector3.up * 1.25f;
        var post = new ServerCoreGeometry(); post.Loft(Vector3.zero, None, 8, (.25f, .1f), (1.7f, .08f)); post.Loft(hub, transform.localRotation * Quaternion.Euler(90f, 0f, 0f), 10, (-.16f, .16f), (.16f, .16f)); Draw("Poste do guincho", transform, post, Style.materials.iron, true);
        // The wheel faces the camera, whatever the angle of the winch.
        _wheel = Group("Roda do guincho", transform, hub); _wheel.position += Vector3.back * .22f; _wheel.rotation = None; var wheel = new NoirTones();
        for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8f, b = a + Mathf.PI / 8f; Vector3 P(float t, float r) => new Vector3(Mathf.Sin(t), Mathf.Cos(t), 0f) * r; wheel.Bar(P(a, .46f), P(b, .46f), .09f, .95f); if (i % 4 == 2) { wheel.Bar(Vector3.zero, P(a, .46f), .055f, .7f); wheel.Bar(P(a, .46f), P(a, .58f), .06f, .8f); } }
        wheel.Disc(Vector3.back * .05f, Vector3.right, Vector3.up, .13f, .75f, NoirTones.Paint, 0f, 12); Draw("Aro", _wheel, wheel);

        if (Style.materials.houseLight) { var pool = new NoirRunArt.Lights(); pool.Disc(_fall + Vector3.up * .012f, radius * 1.12f, .085f); _light = NoirTramLook.Piece("Luz do lustre", transform, pool.ToMesh("Luz do lustre"), Style.materials.houseLight, Vector3.zero, None, Vector3.one, false); } else _light = Group("Luz do lustre", transform, _fall);
        Vector3 beam = _fall + Vector3.up * (_rule.Height + Ceiling); _pull = (beam - hub).normalized; var chain = new NoirTones(); Links(chain, hub, beam, .045f, .5f); _chain = Draw("Corrente", transform, chain);
        // The end that got loose flies up in waves.
        _loose = Group("Corrente solta", transform, hub); var loose = new NoirTones(); Vector3 sag = Vector3.Cross(_pull, Vector3.right).normalized, before = Vector3.zero;
        for (int k = 1; k <= 16; k++) { float t = k / 16f; var next = _pull * 4.2f * t + sag * .3f * Mathf.Sin(t * 13f) * t; loose.Bar(before, next, .06f, .75f); before = next; } Draw("Elos", _loose, loose); Show(_loose, false);

        _ring = Group("Lustre", transform, _fall + Vector3.up * _rule.Height); var iron = new NoirTones(); var flames = new NoirTones(); var stub = new NoirTones(); var core = new ServerCoreGeometry();
        core.Loft(Vector3.zero, None, 10, (-.12f, .05f), (0f, .17f), (.42f, .1f), (.5f, .22f), (.62f, .06f)); iron.Ring(Vector3.zero, Wide, .1f, .95f, 26); iron.Ring(Vector3.up * .42f, Wide * .56f, .085f, .95f, 18);
        Arms(10, Wide, 0f); Arms(6, Wide * .56f, .42f); Links(stub, Vector3.up * .6f, Vector3.up * Ceiling, .05f, .6f);
        void Arms(int count, float wide, float y)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count; Vector3 way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), tip = way * wide + Vector3.up * y, across = new Vector3(way.z, 0f, -way.x); iron.Bar(way * .12f + Vector3.up * (y + .08f), tip, .035f, .65f); iron.Bar(tip + Vector3.up * .06f, tip + Vector3.up * .2f, .09f, .85f);
                for (int k = 0; k < 3; k++) { Vector3 drop = tip + Vector3.down * (.14f + .13f * k); float s = .045f - .009f * k; iron.Quad(drop + Vector3.up * s, drop + Vector3.right * s, drop - Vector3.up * s * 1.4f, drop - Vector3.right * s, .75f); }
                // Two crossed leaves of flame.
                Vector3 wick = tip + Vector3.up * .24f; foreach (var side in new[] { way, across }) flames.Quad(wick, wick + side * .075f + Vector3.up * .11f, wick + Vector3.up * .32f, wick - side * .075f + Vector3.up * .11f, 1f, 1f);
            }
        }
        var metal = Draw("Miolo", _ring, core, Style.materials.iron, false); var hoops = Draw("Ferro", _ring, iron); var candles = Draw("Velas", _ring, flames); var short_ = Draw("Corrente do lustre", _ring, stub); _candles = candles; _stub = short_; _hanging = new[] { metal, hoops, candles, short_ };

        var rush = new NoirTones(); for (int i = -3; i <= 3; i++) { float x = i * .42f, low = .9f + .12f * Mathf.Abs(i); rush.Bar(new Vector3(x, low, (i * 5 % 3) * .3f), new Vector3(x, low + 1f + .2f * (i & 1), (i * 5 % 3) * .3f), .035f, .75f); }
        _rush = Draw("Riscos da queda", _ring, rush);
        var glass = new NoirTones(); var random = new System.Random(11);
        for (int i = 0; i < 34; i++)
        {
            float a = (float)random.NextDouble() * 6.283f, r = Mathf.Lerp(.4f, 1f, Mathf.Sqrt((float)random.NextDouble())) * radius * .92f, s = .035f + .05f * (float)random.NextDouble(), t = (float)random.NextDouble() * 3f; Vector3 at = _fall + new Vector3(Mathf.Sin(a) * r, .02f, Mathf.Cos(a) * r), x = new Vector3(Mathf.Sin(t), 0f, Mathf.Cos(t)) * s, z = new Vector3(x.z, 0f, -x.x) * .55f;
            glass.Quad(at - x, at + z, at + x * 1.2f, at - z * .6f, .5f + .3f * (float)random.NextDouble());
        }
        _glass = Draw("Cacos no chão", transform, glass); Show(_glass, false); Show(_rush, false); Entered(_rule.State, _rule.State);
    }

    private static void Links(NoirTones into, Vector3 a, Vector3 b, float thick, float tone)
    {
        float length = (b - a).magnitude; int count = Mathf.Max(2, Mathf.RoundToInt(length / .2f)); Vector3 way = (b - a) / count;
        for (int i = 0; i < count; i++) into.Bar(a + way * (i + .2f), a + way * (i + .75f), i % 2 == 0 ? thick : thick * .6f, i % 2 == 0 ? tone : tone * .7f);
    }

    protected override void Entered(NoirPropState state, NoirPropState before)
    {
        bool ready = state == NoirPropState.Ready, warning = state == NoirPropState.Warning, up = ready || warning;
        Show(_chain, ready); Show(_loose, warning); Show(_candles, up); Show(_stub, up); Show(_light, up); Show(_glass, !up); if (!warning) Show(_rush, false);
        if (!ready) { _covers = false; }
        if (before == NoirPropState.Warning && !up) { Strike(_fall + Vector3.up * .25f, _rule.Tuning.radius, 1f, 14); NoirInk.Splinters(_rule.FallPoint + Vector3.up * .5f, 20); }
    }

    protected override void Paint(NoirPropState state)
    {
        float warning = _rule.WarningProgress, fall = Mathf.Clamp01((warning - .45f) / .55f); fall *= fall; // it gives way first, then drops
        if (state == NoirPropState.Warning)
        {
            float jolt = Mathf.Clamp01(warning * 6f); _ring.localPosition = _fall + Vector3.up * (Mathf.Lerp(_rule.Height, Rest, fall) - .12f * jolt * (1f - fall)); _ring.localRotation = Quaternion.Euler(Wave(24f) * 5f, 0f, Wave(19f, 1f) * 5f);
            _wheel.localRotation = Quaternion.Inverse(transform.localRotation) * Quaternion.Euler(0f, 0f, 900f * warning * warning + 120f * warning); _loose.localPosition = Vector3.up * 1.25f + _pull * (7f * warning * warning); _loose.localRotation = Quaternion.Euler(Wave(31f) * 4f, Wave(27f) * 4f, 0f); Show(_rush, fall > .12f);
        }
        else if (state == NoirPropState.Ready) { _ring.localPosition = _fall + Vector3.up * _rule.Height; _ring.localRotation = Quaternion.Euler(Wave(.9f) * .9f, 0f, Wave(.7f, 2f) * .9f); }
        else { _ring.localPosition = _fall + Vector3.up * Rest; _ring.localRotation = Quaternion.Euler(3f, 20f, 2f); }

        if ((_wait -= Time.deltaTime) <= 0f) { _wait = LookSeconds; _covers = (state == NoirPropState.Ready || state == NoirPropState.Warning && fall < .3f) && Covers(); }
        float goal = !_covers ? 1f : state == NoirPropState.Ready ? Faded : .5f; if (_opacity == goal) return;
        _opacity = Mathf.MoveTowards(_opacity, goal, Time.deltaTime * 6f); _fade ??= new MaterialPropertyBlock(); _fade.SetFloat(OpacityId, _opacity); foreach (var piece in _hanging) piece.SetPropertyBlock(_fade);
    }

    /// <summary>Somebody stands where the camera sees the chandelier.</summary>
    private bool Covers()
    {
        if (!_camera) _camera = Camera.main; if (!_camera) return false;
        Vector3 eye = _camera.transform.position, centre = _rule.FallPoint; float height = _rule.Height, reach = Wide + .45f;
        Vector3 ground = eye + (centre + Vector3.up * height - eye) * (eye.y / Mathf.Max(eye.y - height, 1f)); // the spot of the floor behind its middle
        int count = Physics.OverlapBoxNonAlloc(new Vector3((ground.x + centre.x) * .5f, 1f, (ground.z + centre.z) * .5f), new Vector3(Mathf.Abs(ground.x - centre.x) * .5f + reach + .5f, 1f, Mathf.Abs(ground.z - centre.z) * .5f + reach + .5f), Overlaps, None, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var actor = Overlaps[i].GetComponentInParent<Actor>(); if (!actor || actor.IsDead) continue; Vector3 foot = actor.transform.position;
            for (float y = .2f; y < 2.2f; y += .8f) { Vector3 way = foot + Vector3.up * y - eye, at = eye + way * ((eye.y - height) / Mathf.Max(-way.y, .01f)); at -= centre; if (at.x * at.x + at.z * at.z < reach * reach) return true; }
        }
        return false;
    }
}

/// <summary>Hydrant, jet and puddle. The puddle is black with a white wavy rim, unlike the electric one, which is a dashed rectangle with sparks.</summary>
public sealed class NoirHydrantLook : NoirPropLook
{
    private const float JetSeconds = 1.7f, DrySeconds = .9f;
    private NoirHydrant _rule; private Transform _body, _leak, _puddle, _wave; private Component _jetA, _jetB, _cap; private float _spray;

    public void Configure(NoirHydrant rule) { _rule = rule; Bind(rule); }

    protected override void Build()
    {
        float radius = _rule.Tuning.radius; Danger(NoirRoomArt.HazardDisc(transform, Vector3.up * .022f, radius)); StrikeBase(transform); _body = Group("Hidrante", transform, Vector3.zero);
        var iron = new ServerCoreGeometry(); iron.Loft(Vector3.zero, None, 10, (.28f, .27f), (.36f, .27f)); iron.Loft(Vector3.zero, None, 10, (.36f, .2f), (.86f, .2f)); foreach (int s in new[] { -1, 1 }) iron.Loft(new Vector3(s * .18f, .68f, 0f), Quaternion.Euler(0f, 0f, -s * 90f), 8, (0f, .11f), (.17f, .11f)); iron.Loft(new Vector3(0f, .62f, -.18f), Quaternion.Euler(-90f, 0f, 0f), 8, (0f, .13f), (.1f, .13f));
        Draw("Corpo", _body, iron, Style.materials.iron, true); var rims = new NoirTones(); rims.Ring(Vector3.up * .36f, .28f, .045f, .85f); rims.Ring(Vector3.up * .86f, .22f, .05f, .95f); foreach (int s in new[] { -1, 1 }) { rims.Bar(new Vector3(s * .205f, .38f, 0f), new Vector3(s * .205f, .56f, 0f), .035f, .8f); rims.Disc(new Vector3(s * .36f, .68f, 0f), Vector3.forward, Vector3.up, .11f, .85f); } rims.Disc(new Vector3(0f, .62f, -.29f), Vector3.right, Vector3.up, .13f, .85f, NoirTones.Paint, .08f); Draw("Traços", _body, rims);
        var top = Group("Tampa", _body, Vector3.up * .86f); var dome = new ServerCoreGeometry(); dome.Loft(Vector3.zero, None, 10, (0f, .23f), (.1f, .21f), (.22f, .1f), (.3f, .045f)); Draw("Domo", top, dome, Style.materials.iron, true); var cap = new NoirTones(); cap.Ring(Vector3.up * .1f, .215f, .04f, .95f); cap.Bar(Vector3.up * .28f, Vector3.up * .34f, .08f, .95f); Draw("Traços da tampa", top, cap); _cap = top;

        _leak = Group("Vazamento", transform, Vector3.up * .72f); var drips = new NoirTones(); foreach (var (yaw, far) in new[] { (75f, 1f), (-80f, .9f), (195f, .7f), (150f, .55f), (20f, .6f) }) Arc(drips, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, .2f, far, .35f, -.7f, .045f, .95f, 6); Draw("Fios", _leak, drips);
        _jetA = Jet(3); _jetB = Jet(8);

        _puddle = Group("Poça", transform, Vector3.up * .014f); var pool = new NoirTones(); const int sides = 56;
        Vector3 Edge(int i, float r, float y) { float a = i * Mathf.PI * 2f / sides; r *= 1f - .045f * (1f + Mathf.Sin(a * 5f + 1f)) - .02f * (1f + Mathf.Sin(a * 3f)); return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r); }
        for (int i = 0; i < sides; i++)
        {
            pool.Quad(Vector3.zero, Edge(i, radius, 0f), Edge(i + 1, radius, 0f), Vector3.zero, .055f); pool.Quad(Edge(i, radius - .1f, .002f), Edge(i, radius, .002f), Edge(i + 1, radius, .002f), Edge(i + 1, radius - .1f, .002f), .88f);
            pool.Quad(Edge(i, radius * .74f, .002f), Edge(i, radius * .74f + .035f, .002f), Edge(i + 1, radius * .74f + .035f, .002f), Edge(i + 1, radius * .74f, .002f), .32f);
        }
        Draw("Água", _puddle, pool); _wave = Group("Onda", _puddle, Vector3.up * .003f); var wave = new NoirTones(); for (int i = 0; i < sides; i++) wave.Quad(Edge(i, radius * .97f, 0f), Edge(i, radius, 0f), Edge(i + 1, radius, 0f), Edge(i + 1, radius * .97f, 0f), .5f); Draw("Anel", _wave, wave); Entered(_rule.State, _rule.State);

        Transform Jet(int seed)
        {
            var jet = Group("Jato", transform, Vector3.up * .8f); var water = new NoirTones(); var random = new System.Random(seed); float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < 22; i++) { float a = Next(0f, 6.28f), r = Next(0f, .15f); Vector3 foot = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r); water.Bar(foot, foot * 1.7f + Vector3.up * Next(1.7f, 2.9f), Next(.05f, .12f), i % 4 == 0 ? .55f : 1f); }
            for (int i = 0; i < 24; i++) { float a = i * Mathf.PI / 12f + Next(-.1f, .1f); Arc(water, new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), .08f, Next(.3f, .84f) * radius, Next(1.9f, 2.8f), -.78f, Next(.03f, .065f), i % 3 == 0 ? .62f : 1f, 8); }
            // Crown where it falls back.
            for (int i = 0; i < 18; i++) { float a = i * Mathf.PI / 9f + Next(-.12f, .12f), r = Next(.45f, .85f) * radius; Vector3 at = new Vector3(Mathf.Sin(a) * r, -.76f, Mathf.Cos(a) * r); foreach (float s in new[] { -.09f, .09f }) water.Bar(at, at + new Vector3(s, Next(.12f, .28f), 0f), .03f, .85f); }
            Draw("Água", jet, water); return jet;
        }
    }

    /// <summary>Thread of water that leaves up to <paramref name="top"/> and falls to <paramref name="end"/>.</summary>
    private static void Arc(NoirTones into, Vector3 way, float near, float far, float top, float end, float thick, float tone, int steps)
    { Vector3 before = way * near; for (int k = 1; k <= steps; k++) { float t = k / (float)steps; var next = way * Mathf.Lerp(near, far, t) + Vector3.up * (top * 4f * t * (1f - t) * (1f - t * .25f) + end * t * t); into.Bar(before, next, thick, tone); before = next; } }

    protected override void Entered(NoirPropState state, NoirPropState before)
    {
        bool closed = state == NoirPropState.Ready || state == NoirPropState.Warning, open = state == NoirPropState.Acting; Show(_cap, closed); Show(_leak, state == NoirPropState.Warning); Show(_puddle, open); Show(_jetA, open); Show(_jetB, false);
        if (before == NoirPropState.Warning && open) { Strike(Vector3.up * .5f, _rule.Tuning.radius, .8f, 0, false); NoirInk.Splinters(transform.position + Vector3.up * 1.6f, 24); _spray = .12f; }
    }

    protected override void Paint(NoirPropState state)
    {
        if (state == NoirPropState.Warning)
        {
            float p = _rule.WarningProgress; _body.localPosition = new Vector3(Wave(61f) * .035f, 0f, Wave(53f, 1f) * .02f) * (.4f + p); _body.localRotation = Quaternion.Euler(Wave(47f) * 3f * p, 0f, Wave(57f) * 4f * p); _cap.transform.localPosition = Vector3.up * (.86f + .07f * p * Mathf.Abs(Wave(37f)));
            float spurt = (.45f + .75f * p) * (.85f + .15f * Wave(43f)); _leak.localScale = new Vector3(spurt, .75f + .35f * p, spurt); return;
        }
        if (_body.localPosition != Vector3.zero) { _body.localPosition = Vector3.zero; _body.localRotation = None; _cap.transform.localPosition = Vector3.up * .86f; }
        if (state != NoirPropState.Acting) return;
        // The puddle keeps the size of its harm while it slows, and only withers in the last moment.
        float since = _rule.Elapsed, left = _rule.WaterLeft * _rule.Tuning.puddleSeconds, grow = Mathf.Min(1f, .35f + since * 5f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(left / DrySeconds)); _puddle.localScale = new Vector3(Mathf.Max(.001f, grow), 1f, Mathf.Max(.001f, grow));
        float ring = Mathf.Repeat(since * .8f, 1f); _wave.localScale = new Vector3(.12f + .82f * ring, 1f, .12f + .82f * ring);
        // Two drawings by turns: the water never stands still. Afterwards it only bubbles.
        bool first = Mathf.Repeat(since * 13f, 1f) < .5f; float force = since < JetSeconds ? Mathf.Clamp01(since * 9f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((JetSeconds - since) / .55f)) : 0f, bubble = .13f * Mathf.Clamp01(left / DrySeconds), high = Mathf.Max(bubble, force); Show(_jetA, first && high > .01f); Show(_jetB, !first && high > .01f);
        float width = Mathf.Lerp(.16f, 1f, Mathf.Clamp01(force * 1.6f)); var size = new Vector3(width, high * 1.06f, width); _jetA.transform.localScale = _jetB.transform.localScale = size; float drop = Mathf.Lerp(.86f, .8f, force); _jetA.transform.localPosition = _jetB.transform.localPosition = Vector3.up * drop;
        if (force > .5f && (_spray -= Time.deltaTime) <= 0f) { _spray = .12f; NoirInk.Splinters(transform.position + Vector3.up * 2.4f, 3); }
    }
}

/// <summary>
/// The car of the city with a striped tail: strike there. During the warning its lamps wake and its tail shakes; it leaves with lines of
/// speed and dust, and ends in a crash.
/// </summary>
public sealed class NoirCarLook : NoirPropLook
{
    private NoirCar _rule; private Transform _car, _lines, _rush, _skid; private Component _lamps, _beam; private float _half, _dust;

    public void Configure(NoirCar rule) { _rule = rule; Bind(rule); }

    protected override void Build()
    {
        var lane = _rule.Tuning.lane; var size = _rule.Tuning.size; _half = size.z * .5f; Danger(NoirRoomArt.HazardArea(transform, new Vector3(0f, .022f, _rule.LaneCentre), lane));
        // Under the body, so the camera fades it as any cover, except its lines: the tail to strike is seen even with Dante right behind it.
        // The drawn car is 4.8 m long.
        _car = NoirRoomArt.GateCar(_rule.Body, Style); _car.localScale = new Vector3(size.x / 1.9f, 1f, size.z / 4.8f); _lines = Group("Traços do carro", transform, Vector3.zero);
        var glass = _car.Find("Vidros"); if (glass) glass.SetParent(_lines, true); var lamps = _car.Find("Faróis"); if (lamps) { lamps.SetParent(_lines, true); _lamps = lamps; }
        // It lies on the floor of the fight, not on the street 8 cm below.
        var beam = _car.Find("Facho"); if (beam) { beam.SetParent(_lines, true); beam.localPosition = Vector3.up * .028f; _beam = beam; }

        var mark = Group("Marca de golpe", _lines, Vector3.zero); var tail = new NoirTones(); float wide = size.x * .44f, z = -_half - .04f; const int stripes = 9; Vector3 T(float x, float y, float off) => new Vector3(x, y, z - off);
        for (int i = 0; i < stripes; i++) { float a = Mathf.Lerp(-wide, wide, i / (float)stripes), b = Mathf.Lerp(-wide, wide, (i + 1f) / stripes), tone = i % 2 == 0 ? .95f : .02f; tail.Quad(T(b - .05f, .3f, 0f), T(b + .05f, .62f, 0f), T(a + .05f, .62f, 0f), T(a - .05f, .3f, 0f), tone); tail.Quad(T(a, .011f, .45f), T(a, .011f, .2f), T(b, .011f, .2f), T(b, .011f, .45f), tone); }
        Draw("Listras da traseira", mark, tail); Mark(mark);

        var rush = new NoirTones(); _rush = Group("Riscos de velocidade", transform, Vector3.zero); for (int i = 0; i < 11; i++) { float x = Mathf.Lerp(-1f, 1f, i / 10f), y = .12f + .36f * (i * 5 % 4), from = -.25f - .3f * (i * 3 % 4); rush.Bar(new Vector3(x, y, from), new Vector3(x, y, from - 1.4f - .55f * (i * 7 % 3)), .045f, i % 3 == 0 ? .55f : .85f); } Draw("Riscos", _rush, rush);
        var skid = new NoirTones(); _skid = Group("Marcas de pneu", transform, new Vector3(0f, .009f, -_half + .75f)); foreach (float x in new[] { -.7f, .7f }) skid.Quad(new Vector3(x - .11f, 0f, 0f), new Vector3(x - .11f, 0f, 1f), new Vector3(x + .11f, 0f, 1f), new Vector3(x + .11f, 0f, 0f), .02f); Draw("Borracha", _skid, skid); Entered(_rule.State, _rule.State);
    }

    protected override void Entered(NoirPropState state, NoirPropState before)
    {
        bool lit = state == NoirPropState.Warning || state == NoirPropState.Acting; if (_lamps) Show(_lamps, lit); if (_beam) Show(_beam, lit); Show(_rush, state == NoirPropState.Acting); Show(_skid, state == NoirPropState.Acting || state == NoirPropState.Spent); _dust = 0f;
        if (before == NoirPropState.Acting && state == NoirPropState.Spent) Strike(new Vector3(0f, .55f, _rule.Slid + _half), 1.75f, .9f, 8);
    }

    protected override void Paint(NoirPropState state)
    {
        float shake = state == NoirPropState.Warning ? .5f + _rule.WarningProgress : 0f, slid = _rule.Slid;
        // It turns on its front wheels: only the tail jumps.
        var turn = shake > 0f ? Quaternion.Euler(Mathf.Abs(Wave(31f)) * 1.8f * shake, Wave(43f) * .9f * shake, 0f) : None; Vector3 axle = Vector3.forward * _half * .62f, off = axle - turn * axle;
        _car.localRotation = turn; _car.localPosition = off; _lines.localPosition = _rule.Body.localPosition + off; _lines.localRotation = turn;
        if (state != NoirPropState.Acting) { if (state == NoirPropState.Spent) _skid.localScale = new Vector3(1f, 1f, Mathf.Max(.01f, slid)); return; }
        float left = 1f - Mathf.Clamp01(_rule.Elapsed / _rule.Tuning.slideSeconds); _skid.localScale = new Vector3(1f, 1f, Mathf.Max(.01f, slid)); _rush.localPosition = Vector3.forward * (slid - _half); _rush.localScale = new Vector3(1f, 1f, Mathf.Clamp(left * 1.5f, .05f, 1f) * Mathf.Clamp01(slid * .7f));
        if ((_dust -= Time.deltaTime) <= 0f && left > .1f) { _dust = .05f; NoirInk.Dust(transform.TransformPoint(0f, 0f, slid - _half - .1f), .8f, 3, .75f); }
    }
}

/// <summary>Tables of the bar with their chairs, whole or in pieces.</summary>
public sealed class NoirBarTablesLook : MonoBehaviour
{
    private NoirBarTables _rule; private readonly List<GameObject> _whole = new List<GameObject>(), _broken = new List<GameObject>();

    public void Configure(NoirBarTables rule)
    {
        _rule = rule; var style = NoirStyle.Load(); if (!style || rule.Count == 0) return;
        // Every table has the same size: one drawing for all.
        float radius = rule.Table(0).size.x * .5f, high = rule.Table(0).size.y; var none = Quaternion.identity; var tone = style.materials.tone ? style.materials.tone : style.materials.white;
        var solid = new ServerCoreGeometry(); var lines = new NoirTones(); solid.Loft(Vector3.zero, none, 10, (0f, .28f), (.05f, .26f), (.08f, .05f), (high - .06f, .05f)); solid.Loft(Vector3.zero, none, 16, (high - .06f, radius), (high, radius)); lines.Disc(Vector3.up * (high + .006f), Vector3.right, Vector3.forward, radius, .075f, NoirTones.Paint, 0f, 22); lines.Ring(Vector3.up * high, radius, .05f, .8f, 22); lines.Ring(Vector3.up * .05f, .27f, .025f, .35f);
        Vector3 bottle = new Vector3(.12f, high, .1f); lines.Bar(bottle + Vector3.up * .06f, bottle + Vector3.up * .15f, .12f, .7f); lines.Bar(bottle + Vector3.up * .22f, bottle + Vector3.up * .33f, .05f, .7f); foreach (var g in new[] { new Vector3(-.2f, high + .06f, -.12f), new Vector3(.02f, high + .06f, -.32f) }) lines.Bar(g, g + Vector3.up * .06f, .09f, .92f);
        for (int k = 0; k < 3; k++) { var side = Quaternion.Euler(0f, k * 120f + k * k * 9f, 0f); Chair(solid, lines, side * new Vector3(0f, 0f, radius + .36f), side, 1f); }

        var rubble = new ServerCoreGeometry(); var pieces = new NoirTones();
        // The top in two halves, the foot fallen, one chair on its back and splinters. All of it low: nothing here stops anybody.
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 at = new Vector3(s * .26f, .06f, s * .16f); var lie = Quaternion.Euler(s * 3f, 24f, s * -5f); const int arc = 9; Vector3 P(int i, float y) { float a = Mathf.PI * i / (arc - 1f); return at + lie * new Vector3(s * Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius); }
            for (int i = 0; i + 1 < arc; i++) { pieces.Quad(P(0, .05f), P(i, .05f), P(i + 1, .05f), P(0, .05f), .075f); pieces.Bar(P(i, .05f), P(i + 1, .05f), .04f, .55f); }
            Vector3 last = P(0, .05f); for (int i = 1; i <= 6; i++) { var next = Vector3.Lerp(P(0, .05f), P(arc - 1, .05f), i / 6f) + lie * new Vector3((i % 2 == 0 ? .05f : -.05f) * (i < 6 ? 1f : 0f), 0f, 0f); pieces.Bar(last, next, .04f, .6f); last = next; }
        }
        rubble.Loft(new Vector3(-.5f, .06f, -.5f), Quaternion.Euler(88f, 35f, 0f), 8, (0f, .05f), (.55f, .05f)); Chair(rubble, pieces, new Vector3(.95f, .24f, -.35f), Quaternion.Euler(0f, 70f, 0f) * Quaternion.Euler(-88f, 0f, 0f), .7f);
        for (int k = 0; k < 14; k++) { float a = k * 2.4f, r = .35f + k % 5 * .2f; var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); var foot = way * r + Vector3.up * .035f; var lie = new Vector3(Mathf.Sin(a * 1.7f), 0f, Mathf.Cos(a * 1.7f)) * (.08f + k % 3 * .07f); pieces.Bar(foot - lie, foot + lie, .035f + k % 2 * .025f, .32f + k % 3 * .12f); }
        Mesh wood = solid.ToMesh("Mesa"), marks = lines.ToMesh("Traços da mesa"), low = rubble.ToMesh("Mesa quebrada"), scraps = pieces.ToMesh("Pedaços da mesa");

        for (int i = 0; i < rule.Count; i++) { var table = rule.Table(i); _whole.Add(Make("Mesa " + (i + 1), table, wood, marks)); var broken = Make("Mesa quebrada " + (i + 1), table, low, scraps); broken.SetActive(false); _broken.Add(broken); }
        rule.Broke += OnBroke; rule.Restored += OnRestored;

        GameObject Make(string label, NoirRoomData.Piece table, Mesh body, Mesh drawn)
        {
            var made = new GameObject(label).transform; made.SetParent(transform, false); made.localPosition = table.point; made.localRotation = Quaternion.Euler(0f, table.yaw, 0f);
            NoirTramLook.Piece("Madeira", made, body, style.materials.wall, Vector3.zero, none, Vector3.one, true); NoirTramLook.Piece("Traços", made, drawn, tone, Vector3.zero, none, Vector3.one, false); return made.gameObject;
        }
    }

    private static void Chair(ServerCoreGeometry solid, NoirTones lines, Vector3 at, Quaternion turn, float bright)
    {
        Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z); solid.Block(P(0f, .43f, 0f), new Vector3(.42f, .06f, .42f), turn); lines.Quad(P(-.2f, .466f, -.2f), P(-.2f, .466f, .2f), P(.2f, .466f, .2f), P(.2f, .466f, -.2f), .15f * bright);
        for (int s = -1; s <= 1; s += 2) { lines.Bar(P(s * .2f, .46f, -.2f), P(s * .2f, .46f, .2f), .03f, .5f * bright); lines.Bar(P(-.2f, .46f, s * .2f), P(.2f, .46f, s * .2f), .03f, .5f * bright); lines.Bar(P(s * .19f, 0f, .2f), P(s * .19f, .95f, .25f), .045f, .52f * bright); lines.Bar(P(s * .19f, 0f, -.19f), P(s * .19f, .43f, -.19f), .045f, .4f * bright); }
        foreach (float y in new[] { .68f, .8f, .93f }) lines.Bar(P(-.19f, y, .24f), P(.19f, y, .24f), .055f, .66f * bright);
    }

    private void OnDestroy() { if (_rule) { _rule.Broke -= OnBroke; _rule.Restored -= OnRestored; } }
    private void OnBroke(int table) { _whole[table].SetActive(false); _broken[table].SetActive(true); Vector3 at = _whole[table].transform.position; NoirInk.Splinters(at + Vector3.up * .6f, 10); NoirInk.Dust(at, .5f, 4, .55f); }
    private void OnRestored() { for (int i = 0; i < _whole.Count; i++) { _whole[i].SetActive(true); _broken[i].SetActive(false); } }
}
