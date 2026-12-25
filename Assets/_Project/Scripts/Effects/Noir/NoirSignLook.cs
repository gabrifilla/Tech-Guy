using UnityEngine;

/// <summary>
/// Look of the <see cref="NoirSign"/> beside it: a bar sign on a post with a striped base, which is where to strike. While it
/// topples, blinking black and white stripes fill the exact circle of the damage; on the ground its letters go out. No colliders.
/// Built in the editor or on the first Play; the rule is found again on the same object.
/// </summary>
[DisallowMultipleComponent]
public sealed class NoirSignLook : MonoBehaviour
{
    private const float ImpactSeconds = .3f;
    private static readonly int LevelId = Shader.PropertyToID("_Level"), GrowId = Shader.PropertyToID("_Grow"), LitId = Shader.PropertyToID("_Lit"), DarkId = Shader.PropertyToID("_Dark");

    [SerializeField] private Renderer _area, _letters, _impact;
    [SerializeField] private Transform _body, _head;

    private NoirSign _sign;
    private MaterialPropertyBlock _block;
    private NoirSignState _last;
    private float _age = float.MaxValue;

    public void Configure(NoirSign sign) { _sign = sign; if (_sign && !_area) Build(); if (!_area) return; _last = _sign.State; _age = float.MaxValue; Paint(); }

    private void OnEnable() { if (!_sign && TryGetComponent(out NoirSign sign)) Configure(sign); }

    private void LateUpdate()
    {
        if (!_sign || !_area) return;
        if (_sign.State != _last) { if (_sign.State == NoirSignState.Down) _age = 0f; _last = _sign.State; }
        else if (_age < ImpactSeconds) _age += Time.deltaTime;
        Paint();
    }

    private void Paint()
    {
        bool falling = _sign.State == NoirSignState.Falling, down = _sign.State == NoirSignState.Down; float fall = _sign.FallProgress, tip = fall * fall; // slow at first, as anything that topples
        NoirRoomArt.SetHazard(_area, falling); if (_area.enabled != falling) _area.enabled = falling;
        Vector3 way = _sign.Landing; way.y = 0f; if (way.sqrMagnitude < .001f) way = Vector3.right;
        // Standing, the board faces the camera (south); it twists on its post to land flat over the circle.
        float facing = Vector3.SignedAngle(way, transform.InverseTransformDirection(Vector3.back), Vector3.up) * (1f - Mathf.SmoothStep(0f, 1f, fall * 1.6f));
        _body.localRotation = Quaternion.LookRotation(way) * Quaternion.Euler(86f * tip, 0f, 0f);
        _head.localRotation = Quaternion.Euler(0f, facing, 0f);

        float glow = down ? .08f : falling ? (Mathf.PerlinNoise(Time.time * 18f, 7f) > .45f ? 1f : .15f) : 1f;
        _block ??= new MaterialPropertyBlock(); _block.Clear(); _block.SetFloat(LitId, glow); _block.SetFloat(DarkId, glow); _letters.SetPropertyBlock(_block);
        bool hit = _age < ImpactSeconds; if (_impact.enabled != hit) _impact.enabled = hit; if (!hit) return;
        float age = Mathf.Clamp01(_age / ImpactSeconds); _block.Clear(); _block.SetFloat(LevelId, (1f - age) * (1f - age) * .7f); _block.SetFloat(GrowId, 1f - Mathf.Pow(1f - age, 4f)); _impact.SetPropertyBlock(_block);
    }

    private void Build()
    {
        var style = NoirStyle.Load(); if (!style) { enabled = false; return; }
        var m = style.materials; var g = style.meshes; Vector3 landing = _sign.Landing; float radius = _sign.Tuning.radius, reach = new Vector2(landing.x, landing.z).magnitude;
        _area = NoirRoomArt.HazardDisc(transform, landing + Vector3.up * .022f, radius); _area.name = "Listras da queda"; _area.enabled = false;
        _impact = NoirTramLook.Piece("Baque", transform, g.square, m.flash, landing + Vector3.up * .035f, Quaternion.identity, new Vector3(radius, 1f, radius), false); _impact.enabled = false;
        NoirTramLook.Piece("Base", transform, g.signBase, m.iron, Vector3.zero, Quaternion.identity, Vector3.one, true);
        NoirTramLook.Piece("Listras da base", transform, g.signBaseEdge, m.edge, Vector3.zero, Quaternion.identity, Vector3.one, false);
        _body = new GameObject("Letreiro (corpo)").transform; _body.SetParent(transform, false);
        NoirTramLook.Piece("Haste", _body, g.signPost, m.iron, Vector3.zero, Quaternion.identity, new Vector3(1f, reach, 1f), true);
        _head = new GameObject("Placa").transform; _head.SetParent(_body, false); _head.localPosition = Vector3.up * reach;
        var size = Vector3.one * radius * .8f; // the board is 2 x 1.5 units: inside the circle when it lands
        NoirTramLook.Piece("Fundo", _head, g.signBoard, m.wall, Vector3.zero, Quaternion.identity, size, true);
        NoirTramLook.Piece("Moldura", _head, g.signFrame, m.edge, Vector3.zero, Quaternion.identity, size, false);
        _letters = NoirTramLook.Piece("Letras", _head, g.signLetters, m.white, Vector3.zero, Quaternion.identity, size, false);
    }
}
