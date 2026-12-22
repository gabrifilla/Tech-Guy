using UnityEngine;

/// <summary>
/// Calm motion of the Nexus crossing: counter-rotating rings, ripples opening inside the ring and, on every breath, a
/// charge that leaves the portal along the floor traces. Visual only.
/// </summary>
public sealed class NexusPortalVisual : MonoBehaviour
{
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private Transform[] _rings;
    [SerializeField, Tooltip("Aros que abrem do centro até a borda; diâmetro 1 na escala 1.")] private Renderer[] _ripples;
    [SerializeField] private float _radius = 2.4f;
    [SerializeField, ColorUsage(false, true)] private Color _rippleColor = new Color(.25f, 1.6f, 2f);
    [SerializeField, Tooltip("Cargas que correm pelas trilhas do piso.")] private Transform[] _charges;
    [SerializeField] private Vector3 _chargeFrom, _chargeTo;
    [SerializeField] private Light _light;
    [SerializeField, Min(.5f)] private float _breathSeconds = 3.2f;

    private MaterialPropertyBlock _block;
    private float[] _chargeX;
    private float _lightIntensity, _time;

    public void Configure(Transform[] rings, Renderer[] ripples, float radius, Transform[] charges, Vector3 from, Vector3 to, Light glow)
    { _rings = rings; _ripples = ripples; _radius = radius; _charges = charges; _chargeFrom = from; _chargeTo = to; _light = glow; }

    private void Awake()
    {
        _block = new MaterialPropertyBlock(); _time = 0f;
        _chargeX = new float[_charges.Length];
        for (int i = 0; i < _charges.Length; i++) _chargeX[i] = _charges[i].localPosition.x;
        if (_light) _lightIntensity = _light.intensity;
    }

    private void Update()
    {
        _time += Time.deltaTime;
        for (int i = 0; i < _rings.Length; i++) _rings[i].Rotate(Vector3.up, (i % 2 == 0 ? 9f : -16f) * Time.deltaTime, Space.Self);
        float breath = Mathf.Repeat(_time / _breathSeconds, 1f);
        for (int i = 0; i < _ripples.Length; i++)
        {
            float open = Mathf.Repeat(breath + i / (float)_ripples.Length, 1f);
            _ripples[i].transform.localScale = Vector3.one * Mathf.Lerp(.15f, _radius * 2f, open);
            _block.SetColor(EmissionId, _rippleColor * (Mathf.Sin(open * Mathf.PI) * 1.2f));
            _ripples[i].SetPropertyBlock(_block);
        }
        float run = Mathf.Clamp01(breath * 1.7f);
        for (int i = 0; i < _charges.Length; i++)
        {
            Vector3 point = Vector3.Lerp(_chargeFrom, _chargeTo, run); point.x = _chargeX[i];
            _charges[i].localPosition = point; _charges[i].localScale = new Vector3(1f, 1f, Mathf.Max(.01f, Mathf.Sin(run * Mathf.PI)));
        }
        if (_light) _light.intensity = _lightIntensity * (.85f + .25f * Mathf.Exp(-breath * 5f) + .06f * Mathf.Sin(_time * 1.3f));
    }
}
