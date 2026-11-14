using UnityEngine;

/// <summary>
/// Ico's "eye" on the Manopla: a slow pulse so the weapon reads as alive, plus <see cref="Awaken"/>, a short flare
/// used by the prologue when the object fuses with Dante's hand (so the player sees that the thing that spoke is the
/// gauntlet). Gray-box presentation only; unscaled time so it also runs while a cutscene froze the clock.
/// </summary>
public sealed class IcoGauntletGlow : MonoBehaviour
{
    [SerializeField] private Renderer _eye;
    [SerializeField] private Light _light;
    [SerializeField] private Color _color = new Color(.3f, .92f, 1f);
    [SerializeField, Min(0f)] private float _baseIntensity = 1.2f;
    private MaterialPropertyBlock _block;
    private float _flareUntil, _flareStart;

    public void Configure(Renderer eye, Light glow) { _eye = eye; _light = glow; }

    /// <summary>Bright flare that settles back into the idle pulse over <paramref name="seconds"/>.</summary>
    public void Awaken(float seconds = 1.6f) { _flareStart = Time.unscaledTime; _flareUntil = _flareStart + Mathf.Max(.1f, seconds); }

    private void Update()
    {
        float time = Time.unscaledTime;
        float pulse = .75f + .25f * Mathf.Sin(time * 2.4f);
        float flare = time < _flareUntil ? 1f - (time - _flareStart) / (_flareUntil - _flareStart) : 0f;
        float intensity = _baseIntensity * pulse + flare * 6f;
        if (_eye)
        {
            _block ??= new MaterialPropertyBlock();
            _eye.GetPropertyBlock(_block);
            _block.SetColor("_BaseColor", _color * (1f + flare * 1.5f));
            _block.SetColor("_EmissionColor", _color * intensity);
            _eye.SetPropertyBlock(_block);
            _eye.transform.localScale = Vector3.one * (.05f * (1f + flare * .8f));
        }
        if (_light) { _light.intensity = intensity; _light.color = _color; }
    }
}
