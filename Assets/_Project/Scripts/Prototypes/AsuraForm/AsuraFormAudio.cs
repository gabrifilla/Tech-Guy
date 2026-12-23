using System;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Sounds of the Asura Form, synthesised once when the scene starts and kept until it ends. 2D, below full scale, and
/// scaled by the volume of the options, which the game applies to the whole AudioListener.
/// </summary>
public sealed class AsuraFormAudio : IDisposable
{
    private const int Rate = 32000, Voices = 8;
    private const float Peak = .8f, Tau = Mathf.PI * 2f;

    private readonly GameObject _root;
    private readonly AudioSource[] _voices = new AudioSource[Voices];
    private readonly AudioSource _loop;
    private readonly AudioClip[] _punches = new AudioClip[3], _finishers = new AudioClip[3];
    private readonly AudioClip _rise, _pair, _burst, _hum, _drop, _tick, _hush;
    private readonly AsuraFormLook _look;
    private readonly System.Random _random = new System.Random(11);
    private int _next;

    public AsuraFormAudio(Transform parent, AsuraFormLook look, float riseSeconds)
    {
        _look = look;
        _root = new GameObject("Som da Forma Asura"); _root.transform.SetParent(parent, false);
        for (int i = 0; i < Voices; i++) _voices[i] = Source();
        _loop = Source(); _loop.loop = true;

        // Muffled drone climbing to the burst: it stops dead just before it.
        _rise = Clip("Acúmulo", riseSeconds, (t, n) =>
        {
            float x = t / riseSeconds, phase = Tau * (38f * t + 46f * t * t / riseSeconds);
            return (Mathf.Sin(phase) + .5f * Mathf.Sin(phase * 2.01f) + .3f * x * Mathf.Sin(phase * 3.98f) + n * .25f * x) * Mathf.Pow(x, 1.4f) * Mathf.Clamp01((1f - x) * 28f);
        }, .12f);
        _pair = Clip("Par de braços", .45f, (t, n) => Boom(t, 150f, 46f, 26f, 8.5f) + n * Mathf.Exp(-t * 55f) * .8f + Metal(t, 14f) * .25f, .5f);
        _burst = Clip("Estouro", 2.4f, (t, n) => Boom(t, 210f, 27f, 9f, 1.9f) * 1.2f + n * (Mathf.Exp(-t * 16f) + .32f * Mathf.Exp(-t * 2.1f)) + Metal(t, 3.4f) * .22f, .3f);
        for (int i = 0; i < _punches.Length; i++)
        {
            float pitch = 1f + i * .13f;
            _punches[i] = Clip("Soco espectral " + i, .3f, (t, n) => Boom(t, 135f * pitch, 44f * pitch, 34f, 15f) + n * Mathf.Exp(-t * 80f) * .7f, .45f);
        }
        for (int i = 0; i < _finishers.Length; i++)
        {
            // Heavier = lower, longer and with a second hit of the ground coming back.
            float length = 1.3f + i * .95f, low = 40f - i * 8f, tail = 3.6f - i * 1.05f;
            int weight = i;
            _finishers[i] = Clip("Golpe final " + i, length, (t, n) =>
            {
                float back = t - .19f, again = back > 0f ? Boom(back, 95f, low * .85f, 12f, tail * 1.2f) * .35f * weight : 0f;
                return Boom(t, 190f + weight * 45f, low, 11f, tail) * 1.25f + again + n * (Mathf.Exp(-t * 20f) + (.16f + .13f * weight) * Mathf.Exp(-t * tail * 1.1f)) + Metal(t, 4.5f) * .1f * weight;
            }, .38f - i * .07f);
        }
        // Whole cycles, so the loop has no seam.
        _hum = Clip("Aura", 2f, (t, n) => (Mathf.Sin(Tau * 48f * t) + .6f * Mathf.Sin(Tau * 48.5f * t) + .3f * Mathf.Sin(Tau * 96f * t)) * (.75f + .25f * Mathf.Sin(Tau * 1.5f * t)), 1f, false);
        _drop = Clip("Fim do tempo", .85f, (t, n) => Mathf.Sin(Tau * (150f * t - 72f * t * t)) * Mathf.Exp(-t * 3.2f) + n * .12f * Mathf.Exp(-t * 5f), .25f);
        _tick = Clip("Aviso", .16f, (t, n) => Mathf.Sin(Tau * 330f * t) * Mathf.Exp(-t * 32f) + .5f * Mathf.Sin(Tau * 165f * t) * Mathf.Exp(-t * 22f), .6f);
        _hush = Clip("Silêncio antes do golpe", .4f, (t, n) => { float x = t / .4f; return (n * .7f + Mathf.Sin(Tau * (70f * t + 190f * t * t)) * .5f) * x * x * Mathf.Clamp01((1f - x) * 18f); }, .2f);
    }

    public void Rise() => Play(_rise, .7f, 1f);
    public void Pair(int pair) => Play(_pair, .5f + pair * .2f, 1.12f - pair * .17f);
    public void Burst() => Play(_burst, 1f, 1f);
    public void Punch(float strength) => Play(_punches[_random.Next(_punches.Length)], .3f + .25f * strength, .9f + (float)_random.NextDouble() * .24f);
    public void Finisher(int size) => Play(_finishers[size], .8f + size * .1f, 1f);
    public void Hush() => Play(_hush, .5f, 1f);
    public void Drop() => Play(_drop, .5f, 1f);
    public void Tick() => Play(_tick, .5f, 1f);

    public void Hum(float strength)
    {
        float volume = strength * .16f * _look.volume;
        if (volume <= .001f) { if (_loop.isPlaying) _loop.Stop(); return; }
        _loop.volume = volume;
        if (!_loop.isPlaying) { _loop.clip = _hum; _loop.Play(); }
    }

    public void Silence() { foreach (var voice in _voices) if (voice) voice.Stop(); if (_loop) _loop.Stop(); }

    public void Dispose()
    {
        Silence();
        foreach (var clip in _punches) Object.Destroy(clip);
        foreach (var clip in _finishers) Object.Destroy(clip);
        Object.Destroy(_rise); Object.Destroy(_pair); Object.Destroy(_burst); Object.Destroy(_hum); Object.Destroy(_drop); Object.Destroy(_tick); Object.Destroy(_hush);
        if (_root) Object.Destroy(_root);
    }

    private void Play(AudioClip clip, float volume, float pitch)
    {
        var voice = _voices[_next]; _next = (_next + 1) % Voices;
        voice.Stop(); voice.clip = clip; voice.volume = Mathf.Clamp01(volume) * _look.volume; voice.pitch = pitch; voice.Play();
    }

    private AudioSource Source()
    {
        var source = _root.AddComponent<AudioSource>();
        source.playOnAwake = false; source.spatialBlend = 0f; source.dopplerLevel = 0f;
        return source;
    }

    // ---------------------------------------------------------------- synthesis
    /// <summary>A pitch that falls from <paramref name="from"/> to <paramref name="to"/>: the body of every hit.</summary>
    private static float Boom(float t, float from, float to, float fall, float decay)
    {
        float phase = Tau * (to * t + (from - to) * (1f - Mathf.Exp(-fall * t)) / fall);
        return (Mathf.Sin(phase) + .22f * Mathf.Sin(phase * 2f)) * Mathf.Exp(-decay * t);
    }

    private static float Metal(float t, float decay)
        => (Mathf.Sin(Tau * 412f * t) + Mathf.Sin(Tau * 587f * t) * .7f + Mathf.Sin(Tau * 861f * t) * .5f) * Mathf.Exp(-decay * t);

    /// <param name="open">Low-pass on the noise: small = muffled.</param>
    private AudioClip Clip(string name, float seconds, Func<float, float, float> voice, float open, bool fadeOut = true)
    {
        int count = Mathf.CeilToInt(seconds * Rate);
        var samples = new float[count];
        float noise = 0f, loudest = .0001f;
        for (int i = 0; i < count; i++)
        {
            noise += ((float)_random.NextDouble() * 2f - 1f - noise) * open;
            float value = (float)Math.Tanh(voice(i / (float)Rate, noise) * 1.3f);
            if (fadeOut) value *= Mathf.Clamp01((count - i) / (Rate * .03f));
            samples[i] = value; loudest = Mathf.Max(loudest, Mathf.Abs(value));
        }
        for (int i = 0; i < count; i++) samples[i] *= Peak / loudest;
        var clip = AudioClip.Create(name, count, 1, Rate, false); clip.SetData(samples, 0); clip.hideFlags = HideFlags.DontSave;
        return clip;
    }
}
