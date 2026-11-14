using System.Collections;
using UnityEngine;

/// <summary>
/// Prólogo, cena 3: the object that becomes Ico. Gray-box: a cluster of cubes that never finishes assembling — each
/// piece drifts between two layouts and the whole thing pulses — plus a few glowing "wires" (LineRenderers).
/// <see cref="Fuse"/> pulls the pieces into the hand and runs the wires up the arm to the head.
/// </summary>
public sealed class PrologueMysteryObject : MonoBehaviour
{
    [SerializeField, Min(3)] private int _pieces = 14;
    [SerializeField] private Material _pieceMaterial;
    [SerializeField] private Material _wireMaterial;
    private Transform[] _cubes;
    private Vector3[] _layoutA, _layoutB;
    private float[] _phase;
    private LineRenderer[] _wires;
    private bool _fusing;

    public void Configure(Material piece, Material wire) { _pieceMaterial = piece; _wireMaterial = wire; }

    private void Start()
    {
        var random = new System.Random(347); // build_0347
        _cubes = new Transform[_pieces]; _layoutA = new Vector3[_pieces]; _layoutB = new Vector3[_pieces]; _phase = new float[_pieces];
        for (int i = 0; i < _pieces; i++)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cube.GetComponent<Collider>());
            cube.name = "Fragment " + i;
            cube.transform.SetParent(transform, false);
            float size = .18f + (float)random.NextDouble() * .3f;
            cube.transform.localScale = Vector3.one * size;
            if (_pieceMaterial) cube.GetComponent<Renderer>().sharedMaterial = _pieceMaterial;
            _layoutA[i] = RandomPoint(random, .55f);
            _layoutB[i] = RandomPoint(random, .75f);
            _phase[i] = (float)random.NextDouble() * Mathf.PI * 2;
            _cubes[i] = cube.transform;
        }
        _wires = new LineRenderer[4];
        for (int w = 0; w < _wires.Length; w++)
        {
            var line = new GameObject("Wire " + w).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.positionCount = 6; line.widthMultiplier = .035f; line.useWorldSpace = true;
            if (_wireMaterial) line.sharedMaterial = _wireMaterial;
            _wires[w] = line;
        }
    }

    private static Vector3 RandomPoint(System.Random random, float radius) =>
        new Vector3((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1) * radius;

    private void Update()
    {
        if (_fusing || _cubes == null) return;
        float time = Time.unscaledTime;
        transform.localScale = Vector3.one * (1f + Mathf.Sin(time * 2.2f) * .06f);
        transform.Rotate(0, 25f * Time.unscaledDeltaTime, 0, Space.Self);
        for (int i = 0; i < _cubes.Length; i++)
        {
            // Never settles: each piece eases back and forth between two layouts on its own clock.
            float blend = Mathf.SmoothStep(0, 1, Mathf.PingPong(time * .35f + _phase[i], 1f));
            _cubes[i].localPosition = Vector3.Lerp(_layoutA[i], _layoutB[i], blend);
            _cubes[i].localRotation = Quaternion.Euler(time * 40f + i * 13f, time * 25f + i * 31f, 0);
        }
        for (int w = 0; w < _wires.Length; w++)
            for (int p = 0; p < 6; p++)
            {
                float t = p / 5f;
                Vector3 a = _cubes[(w * 3) % _cubes.Length].position, b = _cubes[(w * 3 + 5) % _cubes.Length].position;
                _wires[w].SetPosition(p, Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Sin(t * Mathf.PI + time * 3 + w) * .12f);
            }
    }

    /// <summary>Runs on unscaled time (the game clock is frozen during the cutscene).</summary>
    public IEnumerator Fuse(Transform hand, Transform head, float duration)
    {
        _fusing = true;
        Vector3[] start = new Vector3[_cubes.Length];
        for (int i = 0; i < _cubes.Length; i++) start[i] = _cubes[i].position;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / duration);
            float grab = Mathf.SmoothStep(0, 1, Mathf.Clamp01(k * 1.6f));
            for (int i = 0; i < _cubes.Length; i++)
            {
                _cubes[i].position = Vector3.Lerp(start[i], hand.position, grab);
                _cubes[i].localScale = Vector3.one * Mathf.Lerp(.25f, .04f, grab);
            }
            // Wires crawl from the hand up to the head as the fusion completes.
            float climb = Mathf.Clamp01((k - .3f) / .7f);
            for (int w = 0; w < _wires.Length; w++)
                for (int p = 0; p < 6; p++)
                {
                    float along = p / 5f * climb;
                    Vector3 point = Vector3.Lerp(hand.position, head.position, along);
                    point += new Vector3(Mathf.Sin(along * 9 + w), 0, Mathf.Cos(along * 7 + w)) * .06f;
                    _wires[w].SetPosition(p, point);
                }
            yield return null;
        }
        gameObject.SetActive(false);
    }
}
