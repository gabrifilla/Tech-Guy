using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The six spectral arms (three pairs, each larger than the one below) and the giant fist of the finisher. Drawn
/// straight to the game camera: no object stays in the scene and no gameplay happens here.
/// </summary>
public sealed class AsuraFormArms
{
    public const int Pairs = 3;
    private const float EmergeSeconds = .2f, FallSeconds = .75f;

    private enum Motion { Hidden, Emerge, Rest, Windup, Punch, Fall }

    private struct Arm
    {
        public Motion Motion;
        public float Age, Size, Side;
        public Vector3 Shoulder, Rest;
        public Vector3 Fist, Velocity, Aim, Target, From;
        public float Heat, Dissolve, Swell;
    }

    private static readonly int ShoulderId = Shader.PropertyToID("_Shoulder"), ElbowId = Shader.PropertyToID("_Elbow"),
        FistId = Shader.PropertyToID("_Fist"), ForwardId = Shader.PropertyToID("_FistForward"), UpId = Shader.PropertyToID("_FistUp"),
        LookId = Shader.PropertyToID("_Look"), BoxCenterId = Shader.PropertyToID("_BoxCenter"), BoxHalfId = Shader.PropertyToID("_BoxHalf");

    private readonly AsuraFormLook _look;
    private readonly Transform _owner;
    private readonly Material _material;
    private readonly Mesh _box;
    private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
    private readonly Arm[] _arms = new Arm[Pairs * 2];
    private Quaternion _facing = Quaternion.identity;
    private float _clock, _giantDissolve = 1f, _giantHeat, _giantSize;
    private Vector3 _giantFist, _giantShoulder;
    private int _next;
    private float _torn, _fallFrom;

    public AsuraFormArms(Transform owner, AsuraFormLook look, Material material, Mesh box)
    {
        _owner = owner; _look = look; _material = material; _box = box;
        for (int i = 0; i < _arms.Length; i++)
        {
            int pair = i / 2; float side = i % 2 == 0 ? -1f : 1f;
            _arms[i] = new Arm
            {
                Side = side, Size = look.fistSize[pair], Dissolve = 1f,
                Shoulder = new Vector3(side * (.2f + pair * .04f), 1.12f + pair * .2f, -.2f),
                // A fan behind him: low and wide, wide, then high. It leaves his own body readable in the middle.
                Rest = pair == 0 ? new Vector3(side * 1.75f, .85f, .35f) : pair == 1 ? new Vector3(side * 2.45f, 2.1f, -.1f) : new Vector3(side * 1.6f, 3.75f, -.5f)
            };
        }
    }

    public Vector3 PairCenter(int pair) => (_arms[pair * 2].Fist + _arms[pair * 2 + 1].Fist) * .5f;
    public Vector3 FistOf(int arm) => _arms[arm].Fist;
    public float SizeOf(int arm) => _arms[arm].Size;

    public void Emerge(int pair)
    {
        _facing = Yaw();
        for (int i = pair * 2; i < pair * 2 + 2; i++)
        {
            ref var arm = ref _arms[i];
            Enter(ref arm, Motion.Emerge);
            arm.Fist = arm.From = World(arm.Shoulder); arm.Velocity = Vector3.zero; arm.Aim = _owner.forward;
            arm.Dissolve = 0f; arm.Heat = 1f;
        }
    }

    /// <summary>Pulls one arm back, so the coming repeat has weight. Returns the arm, or -1.</summary>
    public int Windup(Vector3 target)
    {
        for (int tries = 0; tries < _arms.Length; tries++)
        {
            int index = _next; _next = (_next + 1) % _arms.Length;
            if (_arms[index].Motion != Motion.Rest) continue;
            _arms[index].Target = target; Enter(ref _arms[index], Motion.Windup);
            return index;
        }
        return -1;
    }

    /// <summary>Fires the arm that has been pulled back the longest, or any free one. Returns its index.</summary>
    public int Punch(Vector3 target)
    {
        int chosen = -1; float oldest = -1f;
        for (int i = 0; i < _arms.Length; i++)
            if (_arms[i].Motion == Motion.Windup && _arms[i].Age > oldest) { oldest = _arms[i].Age; chosen = i; }
        if (chosen < 0)
        {
            // In a flurry the arm that has punched the longest is taken over: never more than six on screen.
            for (int i = 0; i < _arms.Length; i++)
            {
                int index = (_next + i) % _arms.Length;
                float free = _arms[index].Motion == Motion.Rest ? 100f : _arms[index].Motion == Motion.Hidden ? -2f : _arms[index].Age;
                if (free > oldest) { oldest = free; chosen = index; }
            }
            _next = (chosen + 1) % _arms.Length;
        }
        ref var arm = ref _arms[chosen];
        arm.Target = target; arm.From = arm.Fist; arm.Heat = arm.Swell = 1f; arm.Dissolve = 0f;
        Enter(ref arm, Motion.Punch);
        return chosen;
    }

    /// <summary>The time ran out: they simply let go.</summary>
    public void Drop()
    {
        _fallFrom = _torn; // Already torn by the last seconds: they never look whole again.
        for (int i = 0; i < _arms.Length; i++)
        {
            if (_arms[i].Motion == Motion.Hidden || _arms[i].Motion == Motion.Fall) continue;
            _arms[i].Velocity *= .2f; Enter(ref _arms[i], Motion.Fall);
        }
    }

    public void Hide()
    {
        for (int i = 0; i < _arms.Length; i++) { _arms[i].Motion = Motion.Hidden; _arms[i].Dissolve = 1f; }
        _giantDissolve = 1f;
    }

    public void Giant(Vector3 fist, Vector3 shoulder, float size, float dissolve, float heat)
    { _giantFist = fist; _giantShoulder = shoulder; _giantSize = size; _giantDissolve = dissolve; _giantHeat = heat; }

    /// <param name="fade">0 = stable, 1 = about to end: they shiver and tear.</param>
    public void Tick(float delta, float fade)
    {
        if (delta <= 0f) return;
        _clock += delta;
        _facing = Quaternion.Slerp(_facing, Yaw(), 1f - Mathf.Exp(-9f * delta)); // The arms arrive after the body turns.
        for (int i = 0; i < _arms.Length; i++)
        {
            ref var arm = ref _arms[i];
            if (arm.Motion == Motion.Hidden) continue;
            arm.Age += delta;
            arm.Heat = Mathf.MoveTowards(arm.Heat, 0f, delta * 3.2f);
            arm.Swell = Mathf.MoveTowards(arm.Swell, 0f, delta * 4f);
            float breath = Mathf.Sin(_clock * 2.1f + i * .8f);
            Vector3 rest = World(arm.Rest + new Vector3(arm.Side * breath * .05f, breath * .09f, 0f));
            if (fade > 0f) rest += new Vector3(Mathf.Sin(_clock * 31f + i * 5f), Mathf.Sin(_clock * 37f + i * 3f), 0f) * (.06f * fade) + Vector3.down * (.35f * fade);
            Vector3 aim = (_owner.forward + Vector3.down * .15f + _owner.right * (arm.Side * .12f)).normalized;
            switch (arm.Motion)
            {
                case Motion.Emerge:
                    // Overshoots its place and settles through the spring.
                    float out01 = Mathf.Clamp01(arm.Age / EmergeSeconds), eased = 1f - (1f - out01) * (1f - out01) * (1f - out01);
                    arm.Fist = Vector3.LerpUnclamped(World(arm.Shoulder), rest, eased * 1.22f);
                    if (out01 >= 1f) { arm.Velocity = Vector3.zero; Enter(ref arm, Motion.Rest); }
                    break;
                case Motion.Rest:
                    Spring(ref arm, rest, delta, 130f, 13f);
                    break;
                case Motion.Windup:
                    Vector3 back = rest - Flat(arm.Target - rest) * (.55f + arm.Size) + Vector3.up * .15f;
                    aim = (arm.Target - arm.Fist).normalized; Spring(ref arm, back, delta, 420f, 30f);
                    if (arm.Age > .6f) Enter(ref arm, Motion.Rest); // The strike it waited for never came.
                    break;
                case Motion.Punch:
                    float t = arm.Age / Mathf.Max(.05f, _look.punchSeconds);
                    aim = (arm.Target - World(arm.Shoulder)).normalized;
                    // The first frame already covers most of the way: damage lands on the same frame.
                    if (t < .5f) arm.Fist = Vector3.Lerp(arm.From, arm.Target, Mathf.Clamp01(.7f + t * 1.6f));
                    else { arm.Velocity = (rest - arm.Target) * 3f; Enter(ref arm, Motion.Rest); }
                    break;
                case Motion.Fall:
                    aim = Vector3.Slerp(arm.Aim, Vector3.down, .1f);
                    arm.Velocity += Vector3.down * (9f * delta); arm.Fist += arm.Velocity * delta;
                    float floor = _owner.position.y + arm.Size * .5f;
                    if (arm.Fist.y < floor) { arm.Fist.y = floor; arm.Velocity = Vector3.zero; }
                    arm.Dissolve = Mathf.Lerp(_fallFrom, 1f, arm.Age / FallSeconds);
                    if (arm.Age >= FallSeconds) arm.Motion = Motion.Hidden;
                    break;
            }
            arm.Aim = Vector3.Slerp(arm.Aim, aim, 1f - Mathf.Exp(-24f * delta)).normalized;
        }
    }

    public void Draw(Camera camera, float fade)
    {
        // The last second and a half tears them open, three times per second at most.
        _torn = fade > 0f ? fade * (.3f + .34f * Mathf.Abs(Mathf.Sin(_clock * Mathf.PI * 1.5f))) : 0f;
        for (int i = 0; i < _arms.Length; i++)
        {
            ref var arm = ref _arms[i];
            if (arm.Motion == Motion.Hidden) continue;
            Vector3 shoulder = World(arm.Shoulder);
            Vector3 along = arm.Fist - shoulder;
            float bend = Mathf.Clamp01(1.4f - along.magnitude * .3f);
            Vector3 elbow = shoulder + along * .46f + (_facing * new Vector3(arm.Side * .3f, -.12f, -.16f)) * (bend * (1f + arm.Size));
            float grow = arm.Motion == Motion.Emerge ? Mathf.Clamp01(arm.Age / EmergeSeconds * 1.6f) : 1f;
            float punch = 1f + (_look.punchGrowth - 1f) * arm.Swell;
            One(camera, shoulder, elbow, arm.Fist, arm.Size * grow * punch, arm.Aim, arm.Side, Mathf.Max(arm.Dissolve, _torn), arm.Heat, i * 1.37f);
        }
        if (_giantDissolve < 1f)
            One(camera, _giantShoulder, Vector3.Lerp(_giantShoulder, _giantFist, .5f), _giantFist, _giantSize,
                (_giantFist - _giantShoulder).normalized, 1f, _giantDissolve, _giantHeat, 9.1f);
    }

    private void One(Camera camera, Vector3 shoulder, Vector3 elbow, Vector3 fist, float size, Vector3 forward, float side, float dissolve, float heat, float seed)
    {
        // Falling straight down, the back of the hand and its knuckles face the player's eye.
        Vector3 reference = Mathf.Abs(forward.y) > .9f ? -camera.transform.forward : Vector3.up;
        Vector3 up = Vector3.Cross(forward, Vector3.Cross(reference, forward)).normalized;
        float margin = size * 1.9f;
        Vector3 low = Vector3.Min(Vector3.Min(shoulder, elbow), fist) - Vector3.one * margin, high = Vector3.Max(Vector3.Max(shoulder, elbow), fist) + Vector3.one * margin;
        Vector3 center = (low + high) * .5f, half = (high - low) * .5f;
        _block.SetVector(ShoulderId, Pack(shoulder, size * .34f)); _block.SetVector(ElbowId, Pack(elbow, size * .5f));
        _block.SetVector(FistId, Pack(fist, size)); _block.SetVector(ForwardId, Pack(forward, side)); _block.SetVector(UpId, Pack(up, seed));
        _block.SetVector(LookId, new Vector4(dissolve, heat, _clock, 0f));
        _block.SetVector(BoxCenterId, center); _block.SetVector(BoxHalfId, half);
        var parameters = new RenderParams(_material)
        { camera = camera, matProps = _block, worldBounds = new Bounds(center, half * 2f), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
        Graphics.RenderMesh(parameters, _box, 0, Matrix4x4.TRS(center, Quaternion.identity, half * 2f));
    }

    private static void Enter(ref Arm arm, Motion motion) { arm.Motion = motion; arm.Age = 0f; }
    private static Vector4 Pack(Vector3 value, float w) => new Vector4(value.x, value.y, value.z, w);
    private static Vector3 Flat(Vector3 value) { value.y *= .3f; return value.sqrMagnitude > .0001f ? value.normalized : Vector3.forward; }
    private Quaternion Yaw() => Quaternion.Euler(0f, _owner.eulerAngles.y, 0f);
    private Vector3 World(Vector3 local) => _owner.position + _facing * local;

    private static void Spring(ref Arm arm, Vector3 target, float delta, float stiffness, float damping)
    {
        // Fixed small steps: the spring stays stable in a long frame.
        for (float left = Mathf.Min(delta, .1f); left > 0f; left -= .008f)
        {
            float step = Mathf.Min(left, .008f);
            arm.Velocity += ((target - arm.Fist) * stiffness - arm.Velocity * damping) * step;
            arm.Fist += arm.Velocity * step;
        }
    }
}
