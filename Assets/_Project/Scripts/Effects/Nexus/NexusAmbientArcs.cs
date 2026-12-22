using UnityEngine;

/// <summary>Sporadic electric arcs between pylons over the void. Atmosphere only: never over walkable floor and never harmful.</summary>
public sealed class NexusAmbientArcs : MonoBehaviour
{
    [SerializeField, Tooltip("Pontas, em pares: 0-1, 2-3...")] private Vector3[] _ends;
    [SerializeField] private LineRenderer[] _arcs;
    [SerializeField] private Vector2 _pauseSeconds = new Vector2(1.1f, 3.4f);
    [SerializeField, Min(.05f)] private float _arcSeconds = .38f;
    [SerializeField, Min(0f)] private float _jitter = .45f;

    private float[] _wait, _left;
    private int[] _pair;
    private float _redraw;

    public void Configure(Vector3[] ends, LineRenderer[] arcs) { _ends = ends; _arcs = arcs; }

    private void Awake()
    {
        _wait = new float[_arcs.Length]; _left = new float[_arcs.Length]; _pair = new int[_arcs.Length]; _redraw = 0f;
        for (int i = 0; i < _arcs.Length; i++) { _arcs[i].enabled = false; _wait[i] = .6f + i * 1.3f; }
    }

    private void Update()
    {
        float delta = Time.deltaTime;
        if (delta <= 0f || _ends.Length < 2) return;
        _redraw -= delta; bool draw = _redraw <= 0f; if (draw) _redraw = .045f;
        for (int i = 0; i < _arcs.Length; i++)
        {
            if (_left[i] > 0f)
            {
                _left[i] -= delta;
                if (_left[i] <= 0f) { _arcs[i].enabled = false; _wait[i] = Random.Range(_pauseSeconds.x, _pauseSeconds.y); }
                else if (draw) Draw(i);
            }
            else if ((_wait[i] -= delta) <= 0f)
            { _pair[i] = Random.Range(0, _ends.Length / 2); _left[i] = _arcSeconds * Random.Range(.6f, 1.3f); Draw(i); _arcs[i].enabled = true; }
        }
    }

    private void Draw(int index)
    {
        var arc = _arcs[index]; int points = arc.positionCount;
        Vector3 a = _ends[_pair[index] * 2], b = _ends[_pair[index] * 2 + 1];
        for (int i = 0; i < points; i++)
        {
            float t = i / (points - 1f), loose = Mathf.Sin(t * Mathf.PI) * _jitter;
            arc.SetPosition(i, Vector3.Lerp(a, b, t) + new Vector3(Random.Range(-loose, loose), Random.Range(-loose, loose) - Mathf.Sin(t * Mathf.PI) * .5f, Random.Range(-loose, loose)));
        }
        arc.widthMultiplier = Random.Range(.05f, .1f);
    }
}
