using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Plain, readable look of the bar and of what a blow sets off in the drawn rooms: striped area of the danger, the piece itself and what is
/// left of it. The rules (<see cref="NoirRoomProp"/>, <see cref="NoirBarTables"/>) are elsewhere and never look here, so any of this can
/// be replaced. No colliders. Black and white only.
/// </summary>
public abstract class NoirPropLook : MonoBehaviour
{
    private const float ImpactSeconds = .3f;
    private static readonly int LevelId = Shader.PropertyToID("_Level"), GrowId = Shader.PropertyToID("_Grow"), WetId = Shader.PropertyToID("_Wet"), RippleId = Shader.PropertyToID("_Ripple"), RadiusId = Shader.PropertyToID("_Radius"), JointId = Shader.PropertyToID("_Joint");
    protected static readonly Quaternion None = Quaternion.identity;

    private NoirRoomProp _prop; private Renderer _area, _impact; private NoirPropState _last; private float _age = float.MaxValue; private MaterialPropertyBlock _block;
    protected NoirStyle Style { get; private set; }

    protected void Bind(NoirRoomProp prop)
    {
        _prop = prop; Style = NoirStyle.Load(); if (!Style) { enabled = false; return; }
        _last = prop.State; Build();
    }

    /// <summary>The exact area of the danger, off until the warning.</summary>
    protected void Danger(Renderer area, Vector3 centre, float radius)
    {
        _area = area; _area.name = "Listras do perigo"; NoirRoomArt.SetHazard(_area, true); _area.enabled = false;
        _impact = NoirTramLook.Piece("Baque", transform, Style.meshes.square, Style.materials.flash, centre + Vector3.up * .035f, None, new Vector3(radius, 1f, radius), false); _impact.enabled = false;
    }

    protected abstract void Build();
    protected abstract void Paint(NoirPropState state);

    private void LateUpdate()
    {
        if (!_prop || !_area) return;
        var state = _prop.State; bool warning = state == NoirPropState.Warning;
        if (state != _last) { if (_last == NoirPropState.Warning && state != NoirPropState.Ready) { _age = 0f; Landed(); } _last = state; } else if (_age < ImpactSeconds) _age += Time.deltaTime;
        if (_area.enabled != warning) _area.enabled = warning;
        bool hit = _age < ImpactSeconds && state != NoirPropState.Ready; if (_impact.enabled != hit) _impact.enabled = hit;
        if (hit) { float age = Mathf.Clamp01(_age / ImpactSeconds); _block ??= new MaterialPropertyBlock(); _block.SetFloat(LevelId, (1f - age) * (1f - age) * .7f); _block.SetFloat(GrowId, 1f - Mathf.Pow(1f - age, 4f)); _impact.SetPropertyBlock(_block); }
        Paint(state);
    }

    protected virtual void Landed() { }

    protected Transform Group(string label, Transform parent, Vector3 at) { var group = new GameObject(label).transform; group.SetParent(parent, false); group.localPosition = at; return group; }
    protected Renderer Draw(string label, Transform parent, NoirTones tones) => Tones(label, parent, tones, Style);
    protected static void Show(Component piece, bool on) { if (piece.gameObject.activeSelf != on) piece.gameObject.SetActive(on); }

    private static Renderer Tones(string label, Transform parent, NoirTones tones, NoirStyle style) => NoirTramLook.Piece(label, parent, tones.ToMesh(label), style.materials.tone ? style.materials.tone : style.materials.white, Vector3.zero, None, Vector3.one, false);

    /// <summary>Striped foot: strike here, as on the base of the sign.</summary>
    protected void StrikeBase(Transform parent)
    {
        NoirTramLook.Piece("Base", parent, Style.meshes.signBase, Style.materials.iron, Vector3.zero, None, Vector3.one, true);
        NoirTramLook.Piece("Listras da base", parent, Style.meshes.signBaseEdge, Style.materials.edge, Vector3.zero, None, Vector3.one, false);
    }

    // ------------------------------------------------------------------ bar

    /// <summary>Floor, walls, counter and stage of a bar, in the space of <paramref name="root"/>, which stands at the centre of the room.</summary>
    internal static void DressBar(Transform root, RoomShape shape, NoirRoomData.Bar bar)
    {
        var style = NoirStyle.Load(); if (!style) return;
        Vector3 centre = root.position; var map = NoirCityMap.Of(root); var offset = new Vector2(centre.x, centre.z); var contour = new Vector2[shape.Outline.Count]; for (int i = 0; i < contour.Length; i++) contour[i] = offset + shape.Outline[i]; map.Contours.Add(contour);
        var floor = NoirTramLook.Piece("Piso do bar", root, shape.FloorMesh(), style.materials.pavement ? style.materials.pavement : style.materials.floor, Vector3.zero, None, Vector3.one, false);
        var dry = new MaterialPropertyBlock(); dry.SetFloat(WetId, .03f); dry.SetFloat(RippleId, 0f); dry.SetFloat(JointId, .2f); floor.SetPropertyBlock(dry);
        var solid = new ServerCoreGeometry(); var tones = new NoirTones();
        Planks(tones, shape, bar.counter.yaw);
        foreach (var wall in shape.Walls)
        {
            // Tall only where the camera looks at its inside and it hides no other place.
            Vector2 way = wall.Outward, a = offset + wall.A, b = offset + wall.B; const float thick = .3f; float height = .9f;
            if (way.y > .3f) height = Mathf.Max(height, map.TallestOver(new[] { a + way * .05f, b + way * .05f, (a + b) * .5f + way * .05f, a + way * thick, b + way * thick }, 3.4f));
            map.Take(a, b, b + way * thick, a + way * thick, true);
            Vector3 A = V3(wall.A), B = V3(wall.B), out_ = V3(way), up = Vector3.up * height; solid.Block((A + B) * .5f + out_ * thick * .5f + up * .5f, new Vector3(wall.Length, height, thick), Quaternion.LookRotation(out_));
            tones.Bar(A + up, B + up, .06f, .95f); tones.Bar(A + up + out_ * thick, B + up + out_ * thick, .05f, .7f); tones.Bar(A + Vector3.up * .03f, B + Vector3.up * .03f, .05f, .8f);
            if (height > 2f) tones.Bar(A + Vector3.up * 1f - out_ * .02f, B + Vector3.up * 1f - out_ * .02f, .04f, .4f);
        }
        Counter(solid, tones, bar.counter); if (bar.HasStage) Stage(solid, tones, bar.stage);
        NoirTramLook.Piece("Paredes e balcão", root, solid.ToMesh("Bar"), style.materials.wall, Vector3.zero, None, Vector3.one, true); Tones("Traços do bar", root, tones, style);
    }

    private static Vector3 V3(Vector2 p) => new Vector3(p.x, 0f, p.y);

    /// <summary>Long lines along the counter, cut at the walls.</summary>
    private static void Planks(NoirTones tones, RoomShape shape, float yaw)
    {
        const float gap = .55f, step = .4f; float reach = shape.CenteredSize.magnitude * .5f;
        for (float across = -reach; across <= reach; across += gap)
        {
            float from = float.NaN;
            for (float along = -reach; along <= reach + step; along += step)
            {
                bool on = along <= reach && shape.Contains(V3(P(along)), .05f); if (on && float.IsNaN(from)) from = along;
                if (on || float.IsNaN(from)) continue;
                Vector3 a = V3(P(from)), b = V3(P(along - step)), side = V3(RoomShape.Rotate(new Vector2(0f, .014f), yaw)), lift = Vector3.up * .006f; tones.Quad(a - side + lift, a + side + lift, b + side + lift, b - side + lift, .06f); from = float.NaN;
            }
            Vector2 P(float along) => RoomShape.Rotate(new Vector2(along, across), yaw);
        }
    }

    private static void Counter(ServerCoreGeometry solid, NoirTones tones, in NoirRoomData.Piece piece)
    {
        const float top = 1.1f, bench = .75f, shelf = .4f, tall = 2.5f; var turn = Quaternion.Euler(0f, piece.yaw, 0f); Vector3 at = piece.point, size = piece.size; float half = size.z * .5f; Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
        Vector3 front = P(0f, 0f, half - bench * .5f), box = new Vector3(size.x, top, bench); solid.Block(front + Vector3.up * top * .5f, box, turn); tones.Edges(front, box + Vector3.one * .02f, turn, .055f, .95f);
        solid.Block(P(0f, tall * .5f, -half + shelf * .5f), new Vector3(size.x, tall, shelf), turn); float face = -half + shelf + .02f;
        tones.Quad(P(-size.x * .48f, .5f, face), P(-size.x * .48f, tall - .1f, face), P(size.x * .48f, tall - .1f, face), P(size.x * .48f, .5f, face), .85f);
        for (int row = 0; row < 3; row++)
        {
            float y = .55f + row * .64f; tones.Bar(P(-size.x * .48f, y, face + .03f), P(size.x * .48f, y, face + .03f), .06f, .05f); int bottles = Mathf.FloorToInt(size.x / .3f);
            for (int i = 0; i < bottles; i++) if ((i * 7 + row * 5) % 9 != 0) { float x = (i + .5f - bottles * .5f) * .3f; tones.Bar(P(x, y + .06f, face + .05f), P(x, y + .3f + (i * 3 + row) % 4 * .05f, face + .05f), .1f, .03f); }
        }
        // The ends close the way in: nobody walks behind it.
        for (int s = -1; s <= 1; s += 2) { Vector3 end = P(s * (size.x * .5f - .1f), 0f, -.15f), gate = new Vector3(.2f, top, size.z - bench - shelf); solid.Block(end + Vector3.up * top * .5f, gate, turn); tones.Edges(end, gate, turn, .04f, .8f); }
    }

    private static void Stage(ServerCoreGeometry solid, NoirTones tones, in NoirRoomData.Piece piece)
    {
        const float height = .4f; var turn = Quaternion.Euler(0f, piece.yaw, 0f); var size = new Vector3(piece.size.x, height, piece.size.z); solid.Block(piece.point + Vector3.up * height * .5f, size, turn); tones.Edges(piece.point, size + Vector3.one * .02f, turn, .06f, .95f);
        // A closed piano, so that it reads as something to go around.
        Vector3 foot = piece.point + turn * new Vector3(-size.x * .18f, height, -size.z * .12f), piano = new Vector3(2.4f, 1f, 1.5f); solid.Block(foot + Vector3.up * piano.y * .5f, piano, turn); tones.Edges(foot, piano + Vector3.one * .02f, turn, .05f, .85f);
        Vector3 stand = piece.point + turn * new Vector3(size.x * .3f, height, size.z * .2f); tones.Bar(stand, stand + Vector3.up * 1.4f, .05f, .6f); tones.Bar(stand + Vector3.up * 1.4f, stand + Vector3.up * 1.42f + turn * Vector3.forward * .25f, .09f, .9f);
    }

    /// <summary>
    /// Door of the bar on the barrier <paramref name="barrier"/>, whose switching it follows: two leaves that open away from the fight, a frame and the name.
    /// </summary>
    internal static void BarDoor(Transform barrier, float width, Vector3 inward)
    {
        var style = NoirStyle.Load(); if (!style || !barrier.parent) return;
        const float high = 2.5f; var look = new GameObject("Porta do bar").AddComponent<NoirGateLook>(); look.transform.SetParent(barrier.parent, false); look.transform.SetPositionAndRotation(barrier.position, Quaternion.LookRotation(inward));
        Transform Leaf(int side)
        {
            float leaf = width * .5f - .22f; var pivot = new GameObject(side < 0 ? "Folha esquerda" : "Folha direita").transform; pivot.SetParent(look.transform, false); pivot.localPosition = new Vector3(side * (width * .5f - .2f), 0f, 0f); var solid = new ServerCoreGeometry(); var lines = new NoirTones();
            Vector3 foot = new Vector3(-side * leaf * .5f, .04f, 0f), size = new Vector3(leaf, high - .2f, .09f); solid.Block(foot + Vector3.up * size.y * .5f, size, None); lines.Edges(foot, size + Vector3.one * .02f, None, .05f, .95f);
            for (int s = -1; s <= 1; s += 2) { float x = leaf * .32f, z = s * .06f; lines.Quad(foot + new Vector3(-x, 1.1f, z), foot + new Vector3(-x, 1.95f, z), foot + new Vector3(x, 1.95f, z), foot + new Vector3(x, 1.1f, z), .7f); lines.Bar(foot + new Vector3(-side * leaf * .4f, .8f, z * 1.6f), foot + new Vector3(-side * leaf * .4f, 1.3f, z * 1.6f), .05f, 1f); }
            NoirTramLook.Piece("Folha", pivot, solid.ToMesh("Folha"), style.materials.wall, Vector3.zero, None, Vector3.one, true); Tones("Traços da folha", pivot, lines, style); return pivot;
        }
        look.Swings(Leaf(-1), Leaf(1), 82f);
        var posts = new ServerCoreGeometry(); var edge = new NoirTones(); Vector3 lintel = Vector3.up * high, beam = new Vector3(width + .4f, .22f, .3f);
        for (int s = -1; s <= 1; s += 2) { Vector3 foot = Vector3.right * s * (width * .5f), post = new Vector3(.3f, high, .3f); posts.Block(foot + Vector3.up * high * .5f, post, None); edge.Edges(foot, post + Vector3.one * .02f, None, .05f, .95f); }
        posts.Block(lintel + Vector3.up * .11f, beam, None); edge.Edges(lintel, beam + Vector3.one * .02f, None, .05f, .95f);
        // The name hangs over the door, always readable from the camera, which looks along +z of the world.
        var toCamera = look.transform.InverseTransformDirection(Vector3.back); var right = look.transform.InverseTransformDirection(Vector3.right); Vector3 sign = lintel + Vector3.up * .75f; float half = NoirTones.WidthOf("BAR") * .7f * .5f + .2f;
        Vector3 Q(float x, float y, float z) => sign + right * x + Vector3.up * y + toCamera * z; edge.Quad(Q(-half, -.48f, 0f), Q(-half, .48f, 0f), Q(half, .48f, 0f), Q(half, -.48f, 0f), .02f); edge.Text("BAR", Q(0f, 0f, .04f), right, Vector3.up, .7f, 1f, 1f);
        for (int s = -1; s <= 1; s += 2) { edge.Bar(Q(-half, s * .48f, .02f), Q(half, s * .48f, .02f), .06f, 1f); edge.Bar(Q(s * half, -.48f, .02f), Q(s * half, .48f, .02f), .06f, 1f); }
        var frame = new GameObject("Batente").transform; frame.SetParent(look.transform, false); NoirTramLook.Piece("Madeira", frame, posts.ToMesh("Batente"), style.materials.wall, Vector3.zero, None, Vector3.one, true); Tones("Traços do batente", frame, edge, style);
        look.Watch(barrier.gameObject);
    }

    /// <summary>Soft light on the floor with the radius of the danger, as under a street lamp.</summary>
    protected Renderer Pool(Vector3 at, float radius)
    {
        var pool = NoirTramLook.Piece("Luz no chão", transform, Style.meshes.square, Style.materials.pool, at + Vector3.up * .012f, None, new Vector3(radius, 1f, radius), false);
        var block = new MaterialPropertyBlock(); block.SetFloat(LevelId, 1f); block.SetFloat(RadiusId, radius); pool.SetPropertyBlock(block); return pool;
    }
}

/// <summary>Winch, rope and chandelier: it drops along the warning and its candles go out on the floor.</summary>
public sealed class NoirChandelierLook : NoirPropLook
{
    private const float Rest = .25f;
    private NoirChandelier _rule; private Transform _ring; private Component _candles, _light, _rope; private Vector3 _fall;

    public void Configure(NoirChandelier rule) { _rule = rule; _fall = transform.InverseTransformPoint(rule.FallPoint); Bind(rule); }

    protected override void Build()
    {
        float radius = _rule.Tuning.radius; Danger(NoirRoomArt.HazardDisc(transform, _fall + Vector3.up * .022f, radius), _fall, radius);
        StrikeBase(transform); var winch = new NoirTones(); Vector3 hub = Vector3.up * 1.05f;
        for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8f, b = a + Mathf.PI / 8f; Vector3 P(float t) => hub + new Vector3(0f, Mathf.Sin(t), Mathf.Cos(t)) * .42f; winch.Bar(P(a), P(b), .09f, 1f); if (i % 4 == 0) winch.Bar(hub, P(a), .06f, .9f); }
        winch.Bar(Vector3.zero, hub, .16f, .5f); Draw("Roda do guincho", transform, winch);

        _light = Pool(_fall, radius * 1.05f); Vector3 beam = _fall + Vector3.up * (_rule.Height + 1.4f); var rope = new NoirTones(); rope.Bar(hub, beam, .045f, .6f); rope.Bar(beam, _fall + Vector3.up * _rule.Height, .045f, .6f); _rope = Draw("Corda", transform, rope);
        _ring = Group("Lustre", transform, _fall + Vector3.up * _rule.Height); var iron = new NoirTones(); var flames = new NoirTones(); float wide = radius * .62f;
        iron.Ring(Vector3.zero, wide, .12f, .95f, 20); iron.Ring(Vector3.up * .3f, wide * .5f, .09f, .95f, 14);
        for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); iron.Bar(way * wide, Vector3.up * .3f, .06f, .8f); iron.Bar(way * wide, way * wide + Vector3.up * .22f, .08f, .8f); flames.Bar(way * wide + Vector3.up * .28f, way * wide + Vector3.up * .5f, .14f, 1f, 1f); }
        iron.Bar(Vector3.up * .3f, Vector3.up * .75f, .08f, .8f); Draw("Ferro", _ring, iron); _candles = Draw("Velas", _ring, flames);
    }

    protected override void Landed() { NoirInk.Splinters(_rule.FallPoint + Vector3.up * .5f, 14); }

    protected override void Paint(NoirPropState state)
    {
        float fall = _rule.WarningProgress; fall *= fall * fall; // it gives way first, then drops
        _ring.localPosition = _fall + Vector3.up * Mathf.Lerp(_rule.Height, Rest, fall); _ring.localRotation = state == NoirPropState.Warning ? Quaternion.Euler(Mathf.Sin(Time.time * 26f) * 4f, 0f, Mathf.Cos(Time.time * 21f) * 4f) : state == NoirPropState.Ready ? None : Quaternion.Euler(6f, 20f, 3f);
        bool lit = state == NoirPropState.Ready || state == NoirPropState.Warning; Show(_candles, lit); Show(_light, state == NoirPropState.Ready); Show(_rope, state == NoirPropState.Ready);
    }
}

/// <summary>Hydrant, jet and puddle. The puddle is round with a clear rim, unlike the electric one, which is a dashed rectangle with sparks.</summary>
public sealed class NoirHydrantLook : NoirPropLook
{
    private NoirHydrant _rule; private Component _jet, _puddle, _cap;

    public void Configure(NoirHydrant rule) { _rule = rule; Bind(rule); }

    protected override void Build()
    {
        float radius = _rule.Tuning.radius; Danger(NoirRoomArt.HazardDisc(transform, Vector3.up * .022f, radius), Vector3.zero, radius); StrikeBase(transform);
        var iron = new ServerCoreGeometry(); iron.Loft(Vector3.zero, None, 10, (0f, .27f), (.12f, .27f)); iron.Loft(Vector3.zero, None, 10, (.12f, .2f), (.72f, .2f)); for (int s = -1; s <= 1; s += 2) iron.Loft(new Vector3(s * .2f, .55f, 0f), Quaternion.Euler(0f, 0f, -s * 90f), 8, (0f, .11f), (.14f, .11f));
        NoirTramLook.Piece("Corpo", transform, iron.ToMesh("Hidrante"), Style.materials.iron, Vector3.zero, None, Vector3.one, true); var rims = new NoirTones(); rims.Ring(Vector3.up * .12f, .28f, .05f, .9f); rims.Ring(Vector3.up * .72f, .23f, .05f, 1f); for (int s = -1; s <= 1; s += 2) rims.Disc(new Vector3(s * .35f, .55f, 0f), Vector3.forward, Vector3.up, .11f, .9f); Draw("Traços", transform, rims);
        var cap = new NoirTones(); cap.Ring(Vector3.up * .8f, .18f, .06f, 1f); cap.Ring(Vector3.up * .92f, .09f, .06f, 1f); _cap = Draw("Tampa", transform, cap);

        var water = new NoirTones(); const int streams = 22;
        for (int i = 0; i < streams; i++)
        {
            float a = i * Mathf.PI * 2f / streams, far = radius * (i % 3 == 0 ? .5f : .85f), high = i % 3 == 0 ? 3.4f : 2.6f; var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); Vector3 before = Vector3.up * .8f;
            for (int k = 1; k <= 7; k++) { float t = k / 7f; var next = way * far * t + Vector3.up * (.8f * (1f - t) + high * 4f * t * (1f - t)); water.Bar(before, next, .05f, .95f); before = next; }
        }
        water.Bar(Vector3.up * .7f, Vector3.up * 3.2f, .16f, 1f); _jet = Draw("Jato", transform, water);

        var pool = new NoirTones(); Vector3 P(int i, float r) { float a = i * Mathf.PI * 2f / 48f; r *= 1f - .05f * (1f + Mathf.Sin(a * 5f + 1f)); return new Vector3(Mathf.Sin(a) * r, .014f, Mathf.Cos(a) * r); }
        for (int i = 0; i < 48; i++)
        {
            pool.Quad(Vector3.up * .014f, P(i, radius), P(i + 1, radius), Vector3.up * .014f, .035f);
            foreach (var (r, thick, tone) in new[] { (radius, .07f, .85f), (radius * .68f, .03f, .3f), (radius * .36f, .03f, .3f) }) pool.Quad(P(i, r - thick) + Vector3.up * .003f, P(i, r) + Vector3.up * .003f, P(i + 1, r) + Vector3.up * .003f, P(i + 1, r - thick) + Vector3.up * .003f, tone);
        }
        _puddle = Draw("Poça", transform, pool);
    }

    protected override void Paint(NoirPropState state)
    {
        bool open = state == NoirPropState.Acting; float left = _rule.WaterLeft, since = open ? _rule.Elapsed : 0f; Show(_cap, state == NoirPropState.Ready || state == NoirPropState.Warning); Show(_puddle, open && left > 0f); Show(_jet, open && since < 1.6f);
        // It keeps its size while it slows, and only dries in the last moment.
        if (open) { float grow = Mathf.Min(1f, .4f + since * 4f) * Mathf.Clamp01(left * 12f + .001f); _puddle.transform.localScale = new Vector3(grow, 1f, grow); float jet = since < 1.6f ? Mathf.Sin(Mathf.Clamp01(since / 1.6f + .12f) * Mathf.PI) * (.94f + .06f * Mathf.Sin(Time.time * 40f)) : 0f; _jet.transform.localScale = new Vector3(1f, Mathf.Max(.05f, jet), 1f); }
        else if (state == NoirPropState.Warning) { transform.localScale = Vector3.one; _cap.transform.localPosition = Random.insideUnitSphere * .04f; }
        else _cap.transform.localPosition = Vector3.zero;
    }
}

/// <summary>The car of the city with a striped tail: strike there. It rocks during the warning.</summary>
public sealed class NoirCarLook : NoirPropLook
{
    private NoirCar _rule; private Transform _car, _lines;

    public void Configure(NoirCar rule) { _rule = rule; Bind(rule); }

    protected override void Build()
    {
        var lane = _rule.Tuning.lane; float middle = _rule.LaneCentre; Danger(NoirRoomArt.HazardArea(transform, new Vector3(0f, .022f, middle), lane), new Vector3(0f, 0f, middle + lane.y * .5f), lane.x * .8f);
        // Under the body, so the camera fades it as any cover, except its lines: the tail to strike is seen even with Dante right behind it.
        // The drawn car is 4.8 m long.
        _car = NoirRoomArt.GateCar(_rule.Body, Style); _car.localScale = new Vector3(_rule.Tuning.size.x / 1.9f, 1f, _rule.Tuning.size.z / 4.8f);
        var tail = new NoirTones(); float half = _rule.Tuning.size.x * .44f, z = -_rule.Tuning.size.z * .5f - .03f; const int stripes = 8;
        for (int i = 0; i < stripes; i++) { float a = Mathf.Lerp(-half, half, i / (float)stripes), b = Mathf.Lerp(-half, half, (i + 1f) / stripes); tail.Quad(new Vector3(b, .32f, z), new Vector3(b, .62f, z), new Vector3(a, .62f, z), new Vector3(a, .32f, z), i % 2 == 0 ? 1f : .02f); tail.Quad(new Vector3(a, .011f, z - .5f), new Vector3(a, .011f, z - .15f), new Vector3(b, .011f, z - .15f), new Vector3(b, .011f, z - .5f), i % 2 == 0 ? 1f : .02f); }
        _lines = Group("Traços do carro", transform, Vector3.zero); Draw("Listras da traseira", _lines, tail);
        foreach (string label in new[] { "Vidros", "Faróis" }) { var piece = _car.Find(label); if (piece) piece.SetParent(_lines, true); }
    }

    protected override void Paint(NoirPropState state)
    {
        _car.localRotation = state == NoirPropState.Warning ? Quaternion.Euler(Mathf.Sin(Time.time * 34f) * 1.2f, 0f, 0f) : None;
        _lines.localPosition = _rule.Body.localPosition; _lines.localRotation = _car.localRotation;
    }
}

/// <summary>Tables of the bar with their chairs, whole or in pieces.</summary>
public sealed class NoirBarTablesLook : MonoBehaviour
{
    private NoirBarTables _rule; private readonly List<GameObject> _whole = new List<GameObject>(), _broken = new List<GameObject>();

    public void Configure(NoirBarTables rule)
    {
        _rule = rule; var style = NoirStyle.Load(); if (!style) return;
        for (int i = 0; i < rule.Count; i++)
        {
            var table = rule.Table(i); var turn = Quaternion.Euler(0f, table.yaw, 0f); float radius = table.size.x * .5f, high = table.size.y;
            var solid = new ServerCoreGeometry(); var lines = new NoirTones(); solid.Loft(Vector3.zero, Quaternion.identity, 8, (0f, .22f), (.06f, .06f), (high - .06f, .06f)); solid.Loft(Vector3.zero, Quaternion.identity, 16, (high - .06f, radius), (high, radius)); lines.Ring(Vector3.up * high, radius, .06f, .8f, 18); lines.Bar(new Vector3(.12f, high, .1f), new Vector3(.12f, high + .3f, .1f), .09f, .9f);
            for (int k = 0; k < 3; k++)
            {
                var side = Quaternion.Euler(0f, k * 120f, 0f); Vector3 P(float x, float y, float z) => side * new Vector3(x, y, z + radius + .28f);
                lines.Quad(P(-.2f, .45f, -.2f), P(-.2f, .45f, .2f), P(.2f, .45f, .2f), P(.2f, .45f, -.2f), .3f); for (int s = -1; s <= 1; s += 2) { lines.Bar(P(s * .2f, 0f, .2f), P(s * .2f, .95f, .26f), .045f, .55f); lines.Bar(P(s * .2f, 0f, -.2f), P(s * .2f, .45f, -.2f), .045f, .4f); }
                for (int s = 0; s < 2; s++) lines.Bar(P(-.2f, .7f + s * .2f, .24f), P(.2f, .7f + s * .2f, .24f), .05f, .6f);
            }
            var pieces = new NoirTones(); for (int k = 0; k < 12; k++) { float a = k * 2.4f, r = .15f + k % 4 * .24f; var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); var foot = way * r + Vector3.up * .04f; var lie = new Vector3(Mathf.Sin(a * 1.7f), 0f, Mathf.Cos(a * 1.7f)) * (.12f + k % 3 * .08f); pieces.Bar(foot - lie, foot + lie, .05f + k % 2 * .03f, .3f + k % 3 * .12f); }
            var whole = Make("Mesa " + (i + 1)); NoirTramLook.Piece("Tampo", whole, solid.ToMesh("Mesa"), style.materials.wall, Vector3.zero, Quaternion.identity, Vector3.one, true); Lines(whole, lines); var broken = Make("Mesa quebrada " + (i + 1)); Lines(broken, pieces); broken.gameObject.SetActive(false); _whole.Add(whole.gameObject); _broken.Add(broken.gameObject);

            Transform Make(string label) { var made = new GameObject(label).transform; made.SetParent(transform, false); made.localPosition = table.point; made.localRotation = turn; return made; }
            void Lines(Transform parent, NoirTones tones) => NoirTramLook.Piece("Traços", parent, tones.ToMesh("Traços da mesa"), style.materials.tone ? style.materials.tone : style.materials.white, Vector3.zero, Quaternion.identity, Vector3.one, false);
        }
        rule.Broke += OnBroke; rule.Restored += OnRestored;
    }

    private void OnDestroy() { if (_rule) { _rule.Broke -= OnBroke; _rule.Restored -= OnRestored; } }
    private void OnBroke(int table) { _whole[table].SetActive(false); _broken[table].SetActive(true); NoirInk.Splinters(_whole[table].transform.position + Vector3.up * .6f, 8); }
    private void OnRestored() { for (int i = 0; i < _whole.Count; i++) { _whole[i].SetActive(true); _broken[i].SetActive(false); } }
}
