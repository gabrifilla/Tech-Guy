using UnityEngine;

/// <summary>
/// The monitor as a mosaic: every piece carries the part of the image it was showing and becomes a scale in the stream.
/// One mesh and one draw per material; the pieces move on the CPU (about 6,700 vertices).
/// </summary>
[RequireComponent(typeof(MeshFilter))]
public sealed class MainMenuShards : MonoBehaviour
{
    [SerializeField] private MainMenuStageData _data;
    [SerializeField, Tooltip("Vertices relative to their piece; the index of the piece is in uv2.x.")] private Mesh _source;
    private Mesh _mesh; private MeshFilter _filter;
    private Vector3[] _vertices, _normals, _movedVertices, _movedNormals;
    private int[] _piece;
    private Vector3[] _at; private Quaternion[] _turn; private float[] _size;

    private bool Prepare()
    {
        // Play Mode may start without reloading the scene: the copy survives while the filter is back on the asset.
        if (!_filter) _filter = GetComponent<MeshFilter>();
        if (_mesh) { if (_filter.sharedMesh != _mesh) _filter.sharedMesh = _mesh; return true; }
        if (!_data || !_source) return false;
        _mesh = Instantiate(_source); _mesh.name = "Menu shards (runtime)"; _mesh.hideFlags = HideFlags.DontSave; _mesh.MarkDynamic();
        _vertices = _source.vertices; _normals = _source.normals; _movedVertices = new Vector3[_vertices.Length]; _movedNormals = new Vector3[_vertices.Length];
        var owner = _source.uv2; _piece = new int[owner.Length];
        for (int i = 0; i < owner.Length; i++) _piece[i] = Mathf.RoundToInt(owner[i].x);
        int count = _data.pieces.Length; _at = new Vector3[count]; _turn = new Quaternion[count]; _size = new float[count];
        _filter.sharedMesh = _mesh;
        return true;
    }

    /// <param name="time">Seconds of the stream.</param>
    /// <param name="open">0..1: how much of the screen has come loose.</param>
    /// <param name="pull">0..1: the stream turns around and everything goes into the monitor.</param>
    public void Evaluate(float time, float open, float pull)
    {
        if (!Prepare()) return;
        for (int i = 0; i < _at.Length; i++) Place(i, _data.pieces[i], time, open, pull);
        for (int i = 0; i < _piece.Length; i++)
        {
            int k = _piece[i];
            _movedVertices[i] = _at[k] + _turn[k] * (_vertices[i] * _size[k]); _movedNormals[i] = _turn[k] * _normals[i];
        }
        _mesh.vertices = _movedVertices; _mesh.normals = _movedNormals;
        _mesh.bounds = new Bounds(new Vector3(0f, 1.5f, 3f), new Vector3(12f, 8f, 24f));
    }

    // The path is the one of the approved preview. Right of the screen seen from the chair is +x, the room is -z.
    private void Place(int index, in MainMenuStageData.Piece piece, float time, float open, float pull)
    {
        bool scale = piece.grain < 0f; float p = piece.phase;
        float order = .62f * piece.u + .52f * piece.v + (scale ? 0f : (piece.grain - .5f) * .34f), threshold = .70f - 1.1f * open;
        float loose = scale ? 1f : Mathf.Clamp01((order - threshold) / .30f);
        if (loose <= 0f) { _at[index] = piece.home; _turn[index] = Quaternion.identity; _size[index] = 1f; return; }
        bool flies = scale || order > threshold + .12f;
        float phase = Mathf.Repeat(p + time * (scale ? .035f : .045f), 1f);
        float d = scale ? .15f + phase * 1.25f : loose * (.10f + (flies ? phase : .10f + .03f * Mathf.Sin(time * 1.3f + p * 9f)));
        float angle = 2.2f * phase * (.6f + p) + p * 1.5f, spread = Mathf.Min(1f, d * 2.2f);
        var offset = new Vector3(-(d * .85f + .22f * Mathf.Sin(angle + p * 6f) * spread),
            d * .62f + .20f * Mathf.Cos(angle + p * 4f) * spread + d * d * .25f, -(d * 1.15f + .10f * spread * Mathf.Cos(angle)));
        float size = phase < .75f || !flies ? 1f : Mathf.Max(0f, 1f - (phase - .75f) / .25f);
        if (phase < .08f && flies) size *= phase / .08f;
        Vector3 at = piece.home + offset;
        if (pull > 0f)
        {
            float g = Mathf.Clamp01(pull * 1.7f - .7f * p), around = p * Mathf.PI * 2f + pull * 5f, a = p * 7.3f % 1f, b = p * 17.7f % 1f;
            var inside = new Vector3(-Mathf.Cos(around) * (.62f + .6f * b) * (1f + a), 1.27f + Mathf.Sin(around) * (.42f + .45f * b) * (1f + a), 1.42f + 6f * g * a);
            at = Vector3.Lerp(at, inside, g * g * (3f - 2f * g)); size = Mathf.Max(size, g * .9f);
        }
        _at[index] = at; _size[index] = size * (1f - .25f * Mathf.Min(1f, d));
        _turn[index] = Quaternion.AngleAxis((d * 3f + time * .25f) * Mathf.Min(1f, d * 4f) * Mathf.Rad2Deg, piece.axis);
    }

    private void OnDestroy()
    { if (!_mesh) return; if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh); }
}
