#if UNITY_EDITOR
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Drawing of the three Golpes of the throwaway test: heavier fists, fists that leave the hand and charges stuck in the
/// chest. It decides nothing and has its own budget of pieces, so the scales of the native strikes are never short.
/// Everything runs on game time: pause and hit-stop hold it. Delete the folder and nothing of the game notices.
/// </summary>
[DefaultExecutionOrder(610)] // After IcoScaleField: the pose of the hand is final.
[DisallowMultipleComponent]
public sealed class GolpesScales : MonoBehaviour
{
    /// <summary>Pieces on screen in one frame. What matters is drawn first; see <see cref="LateUpdate"/>.</summary>
    public const int Budget = 240;
    public const float HeavySize = 1.5f;
    private const int MaximumFists = 40, MaximumCharges = 24, MaximumSlides = 24, MaximumBlasts = 24, MaximumChips = 200, Shapes = IcoScaleMeshes.ShapeCount + 2;
    private const int Ring = IcoScaleMeshes.ShapeCount, ThinRing = Ring + 1;
    private const float Blink = .25f, BlastSeconds = .25f, SlideFade = .3f, SlideSpeed = 4.5f;
    private static readonly int LookId = Shader.PropertyToID("_Look"), FloorId = Shader.PropertyToID("_FloorY");

    private struct Flying { public bool Live, Heavy, Loaded, Crowd; public Vector3 At, From, Direction; public float Width, Age, Travel, Roll; }
    private struct Charge { public bool Live, Heavy; public Vector3 At; public float Radius, Fuse, Left, Age, Beat; public int Count; public float Side; }
    private struct Slide { public bool Live; public Transform Body; public Vector3 From, To; public float Still, Fade; }
    private struct Blast { public bool Live, Heavy, Linked; public Vector3 At, From; public float Radius, Age; }
    private struct Chip { public IcoTone Tone; public bool Star, Detail; public Vector3 At, Way, Size; public Quaternion Facing; public float Age, Life, Spin; }
    private sealed class Batch { public Mesh Mesh; public readonly Matrix4x4[] Matrices = new Matrix4x4[Budget]; public readonly Vector4[] Looks = new Vector4[Budget]; public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock(); public int Count; }

    private readonly Flying[] _fists = new Flying[MaximumFists];
    private readonly Charge[] _charges = new Charge[MaximumCharges];
    private readonly Slide[] _slides = new Slide[MaximumSlides];
    private readonly Blast[] _blasts = new Blast[MaximumBlasts];
    private readonly Chip[] _chips = new Chip[MaximumChips];
    private readonly Batch[] _batches = new Batch[Shapes];
    private IcoScaleField _field;
    private IcoScaleLook _native, _heavyLook;
    private Material _material;
    private int _chipCount, _drawn;
    private float _cockAge, _cockSeconds, _cockSize, _slam, _slamAge;
    private int _cockSide;
    private bool _slammed;
    private Vector3 _slamPoint;

    /// <summary>Pieces drawn in the last frame, for the test panel.</summary>
    public int Drawn => _drawn;

    public static GolpesScales Ensure(IcoScaleField field)
    {
        if (!field) return null;
        if (!field.gameObject.TryGetComponent(out GolpesScales scales)) { scales = field.gameObject.AddComponent<GolpesScales>(); scales.Build(field); }
        return scales;
    }

    private void Build(IcoScaleField field)
    {
        _field = field; _native = field.Look;
        _material = new Material(_native.scaleShader) { name = "Golpes scales (owned)", enableInstancing = true, hideFlags = HideFlags.DontSave }; _native.Apply(_material);
        for (int i = 0; i < Shapes; i++) _batches[i] = new Batch { Mesh = i < Ring ? IcoScaleMeshes.Build((IcoShape)i) : BuildRing(i == ThinRing ? .022f : .05f) };
    }

    // ------------------------------------------------------------------ Peso-Pesado

    /// <summary>Every native fist is drawn 1.5 times larger, from the next frame on. Nothing about the hits is read from there.</summary>
    public bool Heavy
    {
        get => _heavyLook && _field && _field.Look == _heavyLook;
        set
        {
            if (value == Heavy || !_field) return;
            if (value && !_heavyLook) _heavyLook = Enlarge(_native);
            Wear(value ? _heavyLook : _native);
            if (!value) { _cockSeconds = _slam = 0f; _slammed = false; for (int i = 0; i < MaximumSlides; i++) _slides[i] = default; }
        }
    }

    // The field has no way to change its look, and should not get one because of a throwaway test.
    private static readonly FieldInfo LookField = typeof(IcoScaleField).GetField("_look", BindingFlags.Instance | BindingFlags.NonPublic);
    private void Wear(IcoScaleLook look) { if (LookField == null) Debug.LogError("Golpes: IcoScaleField._look mudou de nome; o Peso-Pesado fica sem o punho maior."); else LookField.SetValue(_field, look); }

    private static IcoScaleLook Enlarge(IcoScaleLook native)
    {
        var look = Instantiate(native); look.hideFlags = HideFlags.DontSave;
        look.basicFist *= HeavySize; look.basicCross *= HeavySize; look.basicFinal *= HeavySize; look.basicHold += .05f;
        look.strongFist *= HeavySize; look.fistRoom *= HeavySize; look.lanceFinalWidth *= HeavySize; look.farHeight *= 1.35f; look.nearHeight *= 1.15f;
        look.asuraFist *= HeavySize; look.asuraFistCrowd *= HeavySize; look.asuraSpareFist *= 1.25f; look.asuraBehind = 3.4f;
        return look;
    }

    /// <summary>First two punches: the fist hangs heavy behind the shoulder until it flies. The third one and the E already load on their own.</summary>
    public void Cock(int index, int side, float contact)
    {
        if (!Heavy || index > 1) { _cockSeconds = 0f; return; }
        _cockSide = side; _cockAge = 0f; _cockSeconds = Mathf.Max(0f, contact - _field.Look.basicFlight); _cockSize = (index == 0 ? _field.Look.basicFist : _field.Look.basicCross) * .85f;
    }
    public void CancelCock() => _cockSeconds = 0f;

    /// <summary>R: a heavy fist rises over the arm while the strong blow loads (0 to 1) and comes down with it.</summary>
    public void Raise(float progress) { if (Heavy && !_slammed) _slam = Mathf.Clamp01(progress); }
    public void Slam() { if (!Heavy || _slam <= 0f) return; SlamPose(1f, out _slamPoint, out _); _slammed = true; _slamAge = 0f; }
    public void CancelSlam() { if (_slammed || _slam <= 0f) return; SlamPose(_slam, out Vector3 at, out Quaternion facing); Crumble(at, facing, SlamSize * .7f, _field.Forward, 6, 1.5f); _slam = 0f; }

    /// <summary>This enemy may be pushed or dragged now. The track follows the real body, only while it goes faster than any enemy walks.</summary>
    public void Shove(Transform enemy)
    {
        if (!enemy) return;
        int free = -1;
        for (int i = 0; i < MaximumSlides; i++) { if (_slides[i].Live && _slides[i].Fade <= 0f && _slides[i].Body == enemy) { _slides[i].Still = 0f; return; } if (!_slides[i].Live && free < 0) free = i; }
        if (free >= 0) _slides[free] = new Slide { Live = true, Body = enemy, From = enemy.position, To = enemy.position };
    }

    // ------------------------------------------------------------------ Soco de Ar

    /// <param name="width">Real width of the hit: the fist fills it.</param>
    /// <param name="siblings">Fists that leave together. A crowd carries fewer loose scales.</param>
    public int Throw(Vector3 at, Vector3 direction, float width, bool heavy, bool loaded, int siblings = 1)
    {
        direction.y = 0f; direction = direction.sqrMagnitude > .001f ? direction.normalized : _field.Forward;
        for (int i = 0; i < MaximumFists; i++)
        {
            if (_fists[i].Live) continue;
            _fists[i] = new Flying { Live = true, At = at, From = at, Direction = direction, Width = width, Heavy = heavy, Loaded = loaded, Crowd = siblings > 3 };
            // The wrist breaks: that is the moment it stops being a punch.
            Burst(_field.Fist, direction * -1f, siblings > 3 ? 2 : 5, 2.6f, .3f * width, .28f, true);
            return i;
        }
        return -1;
    }

    public void Move(int fist, Vector3 at) { if (Flies(fist)) { ref var f = ref _fists[fist]; Vector3 way = at - f.At; way.y = 0f; f.Travel += way.magnitude; f.At = at; } }

    /// <summary>It went through somebody.</summary>
    public void Graze(Vector3 point, bool heavy) => Star(point, heavy ? .5f : .3f);

    public void Land(int fist, bool wall)
    {
        if (!Flies(fist)) return;
        ref var f = ref _fists[fist]; f.Live = false; Vector3 at = f.At + Vector3.up * Height(in f);
        // Against a wall it comes back at you; in the open it falls apart forwards.
        Crumble(at, Facing(in f), Size(in f), wall ? -f.Direction : f.Direction, f.Crowd ? 5 : f.Heavy ? 14 : 8, wall ? 4.5f : 3f);
        if (wall) Star(at + f.Direction * (Size(in f) * .4f), f.Heavy ? .8f : .45f);
    }

    /// <summary>Cut: gone without a trace.</summary>
    public void Drop(int fist) { if (Flies(fist)) _fists[fist].Live = false; }

    public void ClearFists() { for (int i = 0; i < MaximumFists; i++) _fists[i].Live = false; }

    // ------------------------------------------------------------------ Carga Plantada

    /// <summary>One scale per enemy, however many charges it holds.</summary>
    /// <param name="chest">Point in the middle of the chest.</param>
    /// <param name="radius">Half the width of the body.</param>
    public int Plant(Vector3 chest, float radius, int count, float left, bool heavy)
    {
        for (int i = 0; i < MaximumCharges; i++)
        {
            if (_charges[i].Live) continue;
            _charges[i] = new Charge { Live = true, At = chest, Radius = radius, Count = count, Left = left, Heavy = heavy, Side = i % 2 == 0 ? .3f : -.3f };
            return i;
        }
        return -1;
    }

    /// <summary>Where it is and how far its fuse is. With more charges it jumps to its next size.</summary>
    public void Hold(int charge, Vector3 chest, int count, float fuse, float left)
    {
        if (charge < 0 || charge >= MaximumCharges || !_charges[charge].Live) return;
        ref var c = ref _charges[charge]; if (Tier(count) != Tier(c.Count)) c.Age = 0f; c.At = chest; c.Count = count; c.Fuse = fuse; c.Left = left;
    }

    public void Defuse(int charge) { if (charge >= 0 && charge < MaximumCharges) _charges[charge].Live = false; }

    /// <param name="centre">Chest of the enemy; the ring is on the floor below it.</param>
    /// <param name="from">Explosion that set this one off; null for the one that starts the chain.</param>
    public void Explode(int charge, Vector3 centre, float radius, bool heavy, Vector3? from)
    {
        Defuse(charge); int slot = 0;
        for (int i = 0; i < MaximumBlasts; i++) { if (!_blasts[i].Live) { slot = i; break; } if (_blasts[i].Age > _blasts[slot].Age) slot = i; }
        int alive = 0; foreach (var other in _blasts) if (other.Live) alive++;
        _blasts[slot] = new Blast { Live = true, At = centre, Radius = radius, Heavy = heavy, Linked = from.HasValue, From = from ?? centre };
        Burst(centre + Vector3.up * .1f, Vector3.zero, alive > 8 ? 4 : heavy ? 9 : 7, heavy ? 6f : 5f, heavy ? .62f : .46f, .36f, false);
        Star(centre, heavy ? .62f : .42f);
    }

    public void ClearCharges() { for (int i = 0; i < MaximumCharges; i++) _charges[i].Live = false; for (int i = 0; i < MaximumBlasts; i++) _blasts[i].Live = false; }

    /// <summary>Death, new enemies, weapon swap, end of the fight or another scene.</summary>
    public void Clear()
    {
        ClearFists(); ClearCharges(); _chipCount = 0; _cockSeconds = _slam = 0f; _slammed = false;
        for (int i = 0; i < MaximumSlides; i++) _slides[i] = default;
    }

    // ------------------------------------------------------------------ frame

    private void LateUpdate()
    {
        if (!_material || !_field) return;
        float delta = Time.deltaTime; _drawn = 0; foreach (var batch in _batches) batch.Count = 0;
        _material.SetFloat(FloorId, _field.Feet.y);
        // From what the player must read to what only dresses it. When the budget ends, the last lines are the ones missing.
        TickCharges(delta); TickFists(delta); TickHeavy(delta); TickBlasts(delta); TickSlides(delta);
        TickChips(delta, false); DressFists(); TickChips(0f, true);
        var view = _field.View; if (!view) return;
        var parameters = new RenderParams(_material) { camera = view, layer = gameObject.layer, worldBounds = new Bounds(transform.position, Vector3.one * 60f), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
        foreach (var batch in _batches)
        {
            if (batch.Count == 0) continue;
            batch.Block.SetVectorArray(LookId, batch.Looks); parameters.matProps = batch.Block;
            Graphics.RenderMeshInstanced(parameters, batch.Mesh, 0, batch.Matrices, batch.Count);
        }
    }

    private void Draw(int shape, Vector3 at, Quaternion facing, Vector3 size, IcoTone tone, float flash = 0f, float behind = 0f)
    {
        if (_drawn >= Budget || size.x <= .001f || size.z <= .001f) return;
        var batch = _batches[shape]; _drawn++;
        batch.Matrices[batch.Count] = Matrix4x4.TRS(at, facing, size); batch.Looks[batch.Count++] = new Vector4((float)tone, flash, Mathf.Clamp01(size.x * 7f), behind);
    }
    private void Draw(IcoShape shape, Vector3 at, Quaternion facing, Vector3 size, IcoTone tone, float flash = 0f, float behind = 0f) => Draw((int)shape, at, facing, size, tone, flash, behind);

    private void DrawFist(Vector3 middle, Quaternion facing, float size, bool eye, float stretch, float flash, float behind)
    {
        float wide = size / Mathf.Sqrt(stretch);
        Draw(eye ? IcoShape.FistEye : IcoShape.Fist, middle, facing, new Vector3(wide, wide, size * stretch), IcoTone.Main, flash, behind);
    }

    // ------------------------------------------------------------------ charges

    private static int Tier(int count) => count <= 1 ? 0 : count <= 3 ? 1 : 2;

    private void TickCharges(float delta)
    {
        for (int i = 0; i < MaximumCharges; i++)
        {
            ref var c = ref _charges[i]; if (!c.Live) continue;
            c.Age += delta; Vector3 chest = c.At;
            int tier = Tier(c.Count); float length = tier == 0 ? .5f : tier == 1 ? .82f : 1.25f; if (c.Heavy) length *= 1.15f;
            c.Beat += delta * Mathf.Lerp(9f, 26f, c.Fuse);
            bool last = c.Left <= Blink, white = last && (int)(Mathf.Max(0f, c.Left) * 24f) % 2 == 0;
            float pulse = 1f + (last ? white ? .22f : .06f : .1f * Mathf.Max(0f, Mathf.Sin(c.Beat))), grown = Mathf.Lerp(.7f, 1f, IcoScaleField.Pop(Mathf.Clamp01(c.Age / .12f), 3f)); // Already there in the hit-stop.
            // Its length lies across the picture: pointing at the camera it would be a cube.
            Vector3 side = Vector3.Cross(Vector3.up, _field.TowardsCamera), high = Vector3.ProjectOnPlane(Vector3.up, _field.CameraNormal).normalized;
            Vector3 outward = (high * .8f + side * (c.Side * 2.4f) + _field.CameraNormal * .35f).normalized;
            var size = new Vector3(length * .52f, length * .24f, length) * (pulse * grown);
            Vector3 point = chest + _field.TowardsCamera * (c.Radius * .6f);
            Draw(IcoShape.Scale, point + outward * size.z, Quaternion.LookRotation(-outward, _field.CameraNormal), size, tier == 0 ? IcoTone.Main : IcoTone.Bright, white ? 1f : c.Age < .05f ? .5f : 0f);
        }
    }

    // ------------------------------------------------------------------ flying fists

    private bool Flies(int fist) => fist >= 0 && fist < MaximumFists && _fists[fist].Live;
    private static float Size(in Flying f) => f.Width * (f.Heavy ? 1.02f : .85f);
    private float Height(in Flying f) => Mathf.Max(.95f, Size(in f) * .52f) - (f.At.y - _field.Feet.y);
    // The colossal one only sways, so its eye never turns away; the small one rolls a little, always with the knuckles to the camera.
    private Quaternion Facing(in Flying f) => IcoFist.Facing(_field, f.Direction) * Quaternion.AngleAxis(f.Heavy ? 13f * Mathf.Sin(f.Roll) : (f.Roll - .6f) * 57f, Vector3.forward);

    private void TickFists(float delta)
    {
        for (int i = 0; i < MaximumFists; i++)
        {
            ref var f = ref _fists[i]; if (!f.Live) continue;
            f.Age += delta; f.Roll += delta * (f.Heavy ? 7f : 2.4f);
            // The rule starts it at the middle of Dante: it takes its size on the way out, like something that leaves the hand.
            float size = Size(in f) * Mathf.Lerp(.35f, 1f, IcoScaleField.Pop(Mathf.Clamp01(f.Travel / 1.5f), 2f)), stretch = 1f + .4f * Mathf.Exp(-f.Age * 14f);
            Vector3 at = f.At + Vector3.up * Height(in f);
            DrawFist(at, Facing(in f), size, f.Heavy, stretch, 0f, Behind(in f));
            // The last thread to the hand stretches and snaps.
            float thread = 1f - f.Age / .11f; Vector3 way = at - f.Direction * size * .8f - _field.Fist;
            if (thread > 0f && Vector3.Dot(way, f.Direction) > .2f && !f.Crowd) Draw(IcoShape.Streak, _field.Fist, Quaternion.LookRotation(way, _field.CameraNormal), new Vector3(.2f * thread * f.Width, 1f, way.magnitude), IcoTone.Main);
            if (!f.Heavy) continue;
            // It ploughs the floor: two lines at the real width, short, and it is gone with the fist.
            float plough = Mathf.Min(f.Travel, f.Crowd ? 1.8f : 3f); if (plough < .3f) continue;
            Vector3 aside = Vector3.Cross(Vector3.up, f.Direction) * (f.Width * .5f), floor = f.At; floor.y = _field.Feet.y + .02f;
            for (int s = -1; s < 2; s += 2) Draw(IcoShape.CrackStrip, floor - f.Direction * plough + aside * s, Quaternion.LookRotation(f.Direction), new Vector3(f.Crowd ? .16f : .24f, 1f, plough), IcoTone.Main);
        }
    }

    // Close to Dante it is drawn behind him; far away, in its real place among walls and enemies.
    private float Behind(in Flying f) { Vector3 way = f.At - _field.Feet; way.y = 0f; return IcoScaleField.BehindPlayer * (1f - Mathf.Clamp01((way.magnitude - 1.6f - f.Width) / .8f)); }

    // Trail: scales that the fist loses, each one at its own distance behind. No pool: where they are comes from the way done.
    private void DressFists()
    {
        for (int i = 0; i < MaximumFists; i++)
        {
            ref var f = ref _fists[i]; if (!f.Live) continue;
            float size = Size(in f); Vector3 at = f.At + Vector3.up * Height(in f), side = Vector3.Cross(Vector3.up, f.Direction); Quaternion facing = Facing(in f); float behind = Behind(in f);
            int wrist = !f.Heavy ? f.Loaded ? 3 : 0 : f.Crowd ? 3 : 6, trail = f.Crowd ? 3 : f.Heavy ? 8 : 5;
            // The colossal one wears a crown that turns around the wrist; a loaded one blinks like the charges it leaves.
            bool white = f.Loaded && (int)(f.Age * 12f) % 2 == 0;
            for (int k = 0; k < wrist; k++)
            {
                float angle = k * Mathf.PI * 2f / wrist + f.Age * 5f; Vector3 around = facing * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f), back = -f.Direction;
                Draw(IcoShape.Scale, at + back * (size * .55f) + around * (size * .42f), Quaternion.LookRotation(back + around * .75f, around), new Vector3(.24f, .09f, .5f) * size, k % 2 == 0 ? IcoTone.Bright : IcoTone.Main, white ? .9f : 0f, behind);
            }
            float gap = size * .52f;
            for (int k = 0; k < trail; k++)
            {
                // Each scale stays where it fell until the next one takes its place in the line.
                float back = size * .95f + (k + f.Travel / gap % 1f) * gap; if (back > f.Travel + size * .4f) continue;
                int mark = (int)(f.Travel / gap) - k; float old = (back - size * .95f) / (trail * gap), swing = Mathf.Sin(mark * 2.4f), shown = (1f - old) * size;
                Vector3 place = at - f.Direction * back + side * (swing * .34f * size) + Vector3.up * (Mathf.Cos(mark * 1.9f) * .26f * size - .45f * old);
                Draw(IcoShape.Scale, place, Quaternion.LookRotation(-f.Direction + side * (swing * .5f), _field.CameraNormal), new Vector3(.25f, .09f, .56f) * shown, (mark & 1) == 0 ? IcoTone.Bright : IcoTone.Main, 0f, behind);
            }
        }
    }

    // ------------------------------------------------------------------ weight

    private float SlamSize => 1.25f * HeavySize;
    private void SlamPose(float progress, out Vector3 at, out Quaternion facing)
    {
        // Up slowly, a breath at the top, and down in the last instants.
        float up = Mathf.Clamp01(progress / .6f), down = Mathf.Clamp01((progress - .84f) / .16f); up = up * (2f - up);
        at = _field.Feet + _field.Forward * Mathf.Lerp(.5f, 1.35f, Mathf.Max(up * .5f, down)) + Vector3.up * Mathf.Lerp(Mathf.Lerp(1.2f, 2.35f, up), .95f, down * down);
        facing = Quaternion.LookRotation(Vector3.down * 1.1f + _field.Forward * .8f - _field.TowardsCamera * .2f, Vector3.up * .4f + _field.Forward * .6f + _field.TowardsCamera * .6f);
    }

    private void TickHeavy(float delta)
    {
        if (_cockSeconds > 0f)
        {
            _cockAge += delta; float t = _cockAge / _cockSeconds;
            if (t >= 1f) _cockSeconds = 0f;
            else
            {
                Vector3 forward = _field.Forward, side = Vector3.Cross(Vector3.up, forward) * (_cockSide * .34f); float held = t * (2f - t);
                Vector3 at = _field.Feet + Vector3.up * (1.35f - .12f * held) + side - forward * (.15f + .3f * held) - _field.TowardsCamera * (.35f * (1f - _field.FacingCamera));
                DrawFist(at, IcoFist.Facing(_field, (forward + Vector3.up * .1f).normalized), _cockSize * Mathf.Lerp(.45f, 1f, IcoScaleField.Pop(Mathf.Clamp01(t * 1.6f), 1.5f)), false, 1f - .1f * held, 0f, IcoScaleField.BehindPlayer);
            }
        }
        if (_slam <= 0f) return;
        if (_slammed)
        {
            _slamAge += delta; SlamPose(1f, out _, out Quaternion landed);
            if (_slamAge > .13f) { Crumble(_slamPoint, landed, SlamSize, _field.Forward, 9, 2.4f); _slam = 0f; _slammed = false; return; }
            DrawFist(_slamPoint, landed, SlamSize, false, 1f - .3f * Mathf.Exp(-_slamAge * 24f) * Mathf.Cos(_slamAge * 45f), 0f, IcoScaleField.BehindPlayer);
            return;
        }
        SlamPose(_slam, out Vector3 place, out Quaternion facing);
        DrawFist(place, facing, SlamSize * Mathf.Lerp(.25f, 1f, IcoScaleField.Pop(Mathf.Clamp01(_slam * 2.2f), 1.4f)), false, 1f, 0f, IcoScaleField.BehindPlayer);
    }

    private void TickSlides(float delta)
    {
        for (int i = 0; i < MaximumSlides; i++)
        {
            ref var s = ref _slides[i]; if (!s.Live) continue;
            if (s.Fade > 0f) { s.Fade -= delta; if (s.Fade <= 0f) { s.Live = false; continue; } }
            else if (!s.Body) s.Fade = SlideFade;
            else
            {
                float step = (s.Body.position - s.To).magnitude; s.To = s.Body.position;
                if (delta > 0f) s.Still = step < SlideSpeed * delta ? s.Still + delta : 0f;
                if (s.Still > .07f) s.Fade = SlideFade;
            }
            if (s.Fade <= 0f && s.Still > 0f && (s.To - s.From).sqrMagnitude < .25f) s.From = s.To; // Not pushed yet.
            Vector3 way = s.To - s.From; way.y = 0f; float length = way.magnitude; if (length < .12f) continue;
            // Only the last stretch: a short track behind the heels and not a line across the room.
            float left = s.Fade > 0f ? s.Fade / SlideFade : 1f, shown = Mathf.Min(length, 1.8f) * left; Vector3 forward = way / length, floor = s.To; floor.y = _field.Feet.y + .02f; Vector3 side = Vector3.Cross(Vector3.up, forward);
            Draw(IcoShape.CrackStrip, floor - forward * shown, Quaternion.LookRotation(forward), new Vector3(.46f * (.4f + .6f * left), 1f, shown), IcoTone.Main);
            if (s.Fade > 0f) continue;
            // The floor lifts against the heels, on the side it is pushed to.
            for (int k = -1; k < 2; k += 2) Draw(IcoShape.Scale, floor + forward * .3f + side * (k * .24f), Quaternion.LookRotation(forward * .7f + Vector3.up + side * (k * .7f), _field.TowardsCamera), new Vector3(.26f, .1f, .55f), IcoTone.Ground);
        }
    }

    // ------------------------------------------------------------------ explosions

    private void TickBlasts(float delta)
    {
        for (int i = 0; i < MaximumBlasts; i++)
        {
            ref var b = ref _blasts[i]; if (!b.Live) continue;
            b.Age += delta; if (b.Age >= BlastSeconds) { b.Live = false; continue; }
            float open = Mathf.Clamp01((b.Age + .02f) / .1f), radius = b.Radius * Mathf.Lerp(.3f, 1f, open * (2f - open)); Vector3 floor = b.At; floor.y = _field.Feet.y + .035f;
            Draw(b.Age < .15f ? Ring : ThinRing, floor, Quaternion.identity, new Vector3(radius, 1f, radius), IcoTone.Main);
            if (!b.Linked) continue;
            // The chain: a dart of scales from the one before.
            Vector3 from = b.From, way = b.At - b.From; way.y = 0f; float length = way.magnitude, t = b.Age / .2f; if (length < .1f || t >= 1f) continue;
            Quaternion facing = Quaternion.LookRotation(way, _field.CameraNormal);
            Draw(IcoShape.Streak, from + way * (t * t), facing, new Vector3(.3f * (1f - t), 1f, length * (1f - t * t)), IcoTone.Main);
            Draw(IcoShape.Scale, b.At - way / length * .55f, facing, new Vector3(.3f, .12f, .7f) * (1f - t), IcoTone.Bright, .6f * (1f - t));
        }
    }

    // ------------------------------------------------------------------ loose scales

    private void Crumble(Vector3 middle, Quaternion facing, float size, Vector3 towards, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (i + .5f) * Mathf.PI * 2f / count; Vector3 around = facing * new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f), way = (around * .8f + towards * _field.Range(.4f, 1.1f) + Vector3.up * .35f).normalized;
            Add(new Chip { At = middle + around * (size * .3f), Way = way * (speed * _field.Range(.7f, 1.2f)), Facing = Quaternion.LookRotation(way, _field.CameraNormal), Size = new Vector3(.32f, .12f, .62f) * (size * _field.Range(.75f, 1.05f)), Life = _field.Range(.32f, .46f), Spin = 260f, Tone = i % 3 == 0 ? IcoTone.Bright : i % 3 == 1 ? IcoTone.Main : IcoTone.Deep, Detail = i % 2 == 1 });
        }
    }

    private void Burst(Vector3 at, Vector3 towards, int count, float speed, float length, float life, bool detail)
    {
        float turn = _field.Next();
        for (int i = 0; i < count; i++)
        {
            float angle = (i + turn) * Mathf.PI * 2f / count; Vector3 way = (new Vector3(Mathf.Sin(angle), .45f, Mathf.Cos(angle)) + towards).normalized;
            Add(new Chip { At = at + way * .25f, Way = way * speed, Facing = Quaternion.LookRotation(way, _field.CameraNormal), Size = new Vector3(.42f, .15f, 1f) * length, Life = life * _field.Range(.85f, 1.15f), Spin = 150f, Tone = i % 3 == 0 ? IcoTone.Bright : IcoTone.Main, Detail = detail || i % 2 == 1 });
        }
    }

    private void Star(Vector3 at, float radius) => Add(new Chip { Star = true, At = at + _field.CameraNormal * .45f, Facing = Quaternion.Euler(0f, 0f, _field.Range(-20f, 20f)), Size = new Vector3(radius, radius, 1f), Life = .13f });

    // Full: a detail gives up its place first, and a new detail simply does not appear.
    private void Add(in Chip chip)
    {
        if (_chipCount < MaximumChips) { _chips[_chipCount++] = chip; return; }
        if (chip.Detail) return;
        for (int i = 0; i < _chipCount; i++) if (_chips[i].Detail) { _chips[i] = chip; return; }
    }

    private void TickChips(float delta, bool details)
    {
        var view = _field.View; Quaternion camera = view ? view.transform.rotation : Quaternion.LookRotation(-_field.CameraNormal);
        for (int i = 0; i < _chipCount;)
        {
            ref var c = ref _chips[i];
            if (!details)
            {
                c.Age += delta; if (c.Age >= c.Life) { _chips[i] = _chips[--_chipCount]; continue; }
                if (!c.Star) { c.At += c.Way * delta; c.Way += Vector3.down * (9f * delta); c.Way *= 1f - Mathf.Min(.9f, 2.2f * delta); c.Facing = Quaternion.AngleAxis(c.Spin * delta, Vector3.Cross(Vector3.up, c.Way + Vector3.right * .01f)) * c.Facing; }
            }
            i++;
            if (c.Detail != details) continue;
            float t = c.Age / c.Life;
            if (c.Star) Draw(IcoShape.Star, c.At, camera * c.Facing, c.Size * (IcoScaleField.Pop(Mathf.Clamp01(.5f + t * 2f), 2f) * (t > .6f ? (1f - t) / .4f : 1f)), IcoTone.Main);
            else Draw(IcoShape.Scale, c.At, c.Facing, c.Size * (1f - t * t), c.Tone);
        }
    }

    // ------------------------------------------------------------------ own meshes and end

    // A pale line between two of ink, on the unit radius: a disc would be read as an enemy warning.
    private static Mesh BuildRing(float thick)
    {
        const int count = 56; var vertices = new System.Collections.Generic.List<Vector3>(); var normals = new System.Collections.Generic.List<Vector3>(); var tones = new System.Collections.Generic.List<Vector2>(); var triangles = new System.Collections.Generic.List<int>();
        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i < count; i++)
            {
                float ink = layer == 0 ? 0f : .012f, outer = 1f - ink, inner = 1f - .024f - thick + ink;
                Vector3 a = At(i, inner), b = At(i, outer), c = At(i + 1, outer), d = At(i + 1, inner); int first = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for (int k = 0; k < 4; k++) { normals.Add(Vector3.zero); tones.Add(new Vector2(layer == 0 ? 8f : 7f, 0f)); }
                foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) triangles.Add(first + k);
                Vector3 At(int step, float radius) { float angle = step * Mathf.PI * 2f / count; return new Vector3(Mathf.Sin(angle) * radius, layer * .012f, Mathf.Cos(angle) * radius); }
            }
        var mesh = new Mesh { name = "Golpe ring", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, tones); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); mesh.UploadMeshData(true); return mesh;
    }

    private void OnDisable() { if (_field) Heavy = false; Clear(); }

    private void OnDestroy()
    {
        if (_material) Destroy(_material);
        if (_heavyLook) Destroy(_heavyLook);
        foreach (var batch in _batches) if (batch != null && batch.Mesh) Destroy(batch.Mesh);
    }
}
#endif
