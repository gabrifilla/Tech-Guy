using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Look of the <see cref="NoirTram"/> beside it: an always visible bed with rails and arrows between two tunnel mouths, a
/// headlight that wakes in the mouth during the warning, blinking stripes over the bed and the tram itself. The bed is exactly
/// as wide as the danger and nothing on the wall is wider, so two tracks whose dangers do not touch never touch either. Black and white only, no colliders.
/// Built in the editor or on the first Play; the rule is found again on the same object.
/// </summary>
[DisallowMultipleComponent]
public sealed class NoirTramLook : MonoBehaviour
{
    private const float MouthWidth = 3.48f; // outside of the drawn frame
    private const float LampHeight = .95f, BeamLength = 9f, BeamRadius = 1.5f, LightIntensity = 40f;
    private static readonly int LevelId = Shader.PropertyToID("_Level"), StrengthId = Shader.PropertyToID("_Strength"),
        LitId = Shader.PropertyToID("_Lit"), DarkId = Shader.PropertyToID("_Dark"), GlowId = Shader.PropertyToID("_Glow");

    [SerializeField] private Renderer _area, _lens, _beam;
    [SerializeField] private Transform _body, _front;
    [SerializeField] private Light _light;

    private NoirTram _tram;
    private MaterialPropertyBlock _block;

    public void Configure(NoirTram tram) { _tram = tram; if (_tram && !_area) Build(); if (_area) Paint(); }

    private void OnEnable() { if (!_tram && TryGetComponent(out NoirTram tram)) Configure(tram); }
    private void LateUpdate() { if (_tram && _area) Paint(); }

    private void Paint()
    {
        var state = _tram.State; bool passing = state == NoirTramState.Passing, warning = state == NoirTramState.Warning;
        NoirRoomArt.SetHazard(_area, passing || warning, true);
        if (_body.gameObject.activeSelf != passing) _body.gameObject.SetActive(passing);
        if (_front.gameObject.activeSelf != (passing || warning)) _front.gameObject.SetActive(passing || warning);
        if (!passing && !warning) return;

        // During the warning the lamp waits in the mouth and grows; its swing is the tram coming over the points.
        float half = _tram.TrackLength * .5f, level = passing ? 1f : Mathf.Lerp(.25f, 1f, _tram.WarningProgress) * (.85f + .15f * Mathf.Sin(Time.time * 23f));
        float front = passing ? _tram.Front : -half + .1f;
        if (passing) _body.localPosition = Vector3.forward * (front - _tram.Tuning.length * .5f);
        _front.localPosition = new Vector3(0f, LampHeight, front);
        // Gone into the far mouth: only the tail is still in the room.
        bool ahead = front < half; _beam.enabled = ahead; _light.enabled = ahead; _light.intensity = LightIntensity * level;
        _block ??= new MaterialPropertyBlock();
        _block.Clear(); _block.SetFloat(LevelId, level); _block.SetFloat(StrengthId, .34f); _beam.SetPropertyBlock(_block);
        _block.Clear(); _block.SetFloat(LitId, 1f); _block.SetFloat(DarkId, 1f); _block.SetFloat(GlowId, level); _lens.SetPropertyBlock(_block);
    }

    private void Build()
    {
        var style = NoirStyle.Load(); if (!style) { enabled = false; return; }
        var m = style.materials; var g = style.meshes; var numbers = _tram.Tuning; float length = _tram.TrackLength, half = length * .5f;
        _area = NoirRoomArt.HazardArea(transform, Vector3.up * (Against() ? .0205f : .0225f), new Vector2(numbers.width, length)); _area.name = "Leito do trilho";
        for (int s = -1; s <= 1; s += 2)
        {
            // Top at 4 cm: below the red of an attack that crosses the track.
            Piece("Trilho", transform, g.rail, m.edge, new Vector3(s * numbers.width * .29f, 0f, 0f), Quaternion.identity, new Vector3(1.5f, .8f, length), false);
            var turn = Quaternion.Euler(0f, s > 0 ? 0f : 180f, 0f); var mouth = new Vector3(numbers.width / MouthWidth, 1f, 1f);
            Piece("Boca do túnel", transform, g.tunnel, m.wall, new Vector3(0f, 0f, s * half), turn, mouth, false);
            Piece("Contorno do túnel", transform, g.tunnelEdge, m.edge, new Vector3(0f, 0f, s * half), turn, mouth, false);
        }

        _body = new GameObject("Bonde (corpo)").transform; _body.SetParent(transform, false);
        var size = new Vector3(numbers.width - .3f, 1f, numbers.length);
        Piece("Carroceria", _body, g.tram, m.wall, Vector3.zero, Quaternion.identity, size, true);
        Piece("Frisos", _body, g.tramEdge, m.edge, Vector3.zero, Quaternion.identity, size, false);
        Piece("Janelas", _body, g.tramWindows, m.white, Vector3.zero, Quaternion.identity, size, false);

        _front = new GameObject("Farol").transform; _front.SetParent(transform, false);
        _lens = Piece("Vidro do farol", _front, g.dot, m.bulb, Vector3.zero, Quaternion.identity, Vector3.one * .24f, false);
        // The cone of the street lamp lying down: point at the lens, open end forward.
        _beam = Piece("Facho", _front, g.cone, m.cone, Vector3.forward * BeamLength, Quaternion.Euler(-90f, 0f, 0f), new Vector3(BeamRadius, BeamLength, BeamRadius), false);
        _light = new GameObject("Luz do farol").AddComponent<Light>(); _light.transform.SetParent(_front, false); _light.transform.localPosition = Vector3.forward * .5f;
        _light.type = LightType.Point; _light.color = Color.white; _light.range = 9f; _light.shadows = LightShadows.None;
        _body.gameObject.SetActive(false); _front.gameObject.SetActive(false);
    }

    // The way back lies 2 mm lower: beds that cross, or run too close, do not flicker.
    private bool Against() { Vector3 way = transform.forward; return (Mathf.Abs(way.x) > .01f ? way.x : way.z) < 0f; }

    internal static MeshRenderer Piece(string label, Transform parent, Mesh mesh, Material material, Vector3 at, Quaternion turn, Vector3 size, bool shadow)
    {
        var piece = new GameObject(label); piece.transform.SetParent(parent, false); piece.transform.localPosition = at; piece.transform.localRotation = turn; piece.transform.localScale = size;
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = piece.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return renderer;
    }
}
