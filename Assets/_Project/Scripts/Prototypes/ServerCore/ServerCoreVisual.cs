using UnityEngine;

/// <summary>Idle motion of the cracked data core in the visual reference room: slow rings, drifting shards, uneven pulse.</summary>
public sealed class ServerCoreVisual : MonoBehaviour
{
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private Transform[] _rings;
    [SerializeField] private Transform[] _shards;
    [SerializeField] private Renderer[] _pulsing;
    [SerializeField, ColorUsage(false, true)] private Color _emission = new Color(.1f, 1.6f, 2.4f);
    [SerializeField] private Light _light;

    private MaterialPropertyBlock _block;
    private Vector3[] _shardHome;
    private float _lightIntensity;

    public void Configure(Transform[] rings, Transform[] shards, Renderer[] pulsing, Color emission, Light glow)
    { _rings = rings; _shards = shards; _pulsing = pulsing; _emission = emission; _light = glow; }

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        _shardHome = new Vector3[_shards.Length];
        for (int i = 0; i < _shards.Length; i++) _shardHome[i] = _shards[i].localPosition;
        if (_light) _lightIntensity = _light.intensity;
    }

    private void Update()
    {
        float time = Time.time;
        for (int i = 0; i < _rings.Length; i++) _rings[i].Rotate(Vector3.up, (i % 2 == 0 ? 14f : -22f) * Time.deltaTime, Space.Self);
        for (int i = 0; i < _shards.Length; i++)
        {
            _shards[i].localPosition = _shardHome[i] + Vector3.up * (Mathf.Sin(time * .8f + i * 1.7f) * .16f);
            _shards[i].Rotate(new Vector3(9f, 15f, 5f) * Time.deltaTime, Space.Self);
        }
        // A slow breath with a short stutter: the core is damaged.
        float pulse = .82f + .18f * Mathf.Sin(time * 1.6f);
        if (Mathf.PerlinNoise(time * 5f, .3f) > .76f) pulse *= .55f;
        _block.SetColor(EmissionId, _emission * pulse);
        foreach (var target in _pulsing) if (target) target.SetPropertyBlock(_block);
        if (_light) _light.intensity = _lightIntensity * pulse;
    }
}
