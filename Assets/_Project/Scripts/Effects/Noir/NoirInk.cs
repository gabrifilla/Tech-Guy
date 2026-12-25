using UnityEngine;

/// <summary>
/// Blood of the noir: a short burst of black ink and a stain that shrinks; and the white splinters of a struck lamp. The
/// particle systems are the pool, shared by
/// the whole scene and destroyed with it.
/// </summary>
public sealed class NoirInk : MonoBehaviour
{
    private const int MaximumDrops = 160, MaximumStains = 40, MaximumSplinters = 90, MaximumPuffs = 60;
    private static NoirInk _current; // A destroyed instance compares as null, so nothing dirty survives a Play.

    private ParticleSystem _drops, _stains, _splinters, _dust;
    private float _floor;

    /// <param name="feet">On the floor, under whoever was hit.</param>
    /// <param name="height">Height of the wound.</param>
    /// <param name="direction">Where the blow goes; only its flat part counts.</param>
    /// <param name="strength">1 for an ordinary hit, 2 for a death.</param>
    public static void Splash(Vector3 feet, float height, Vector3 direction, float strength = 1f)
    {
        if (Ready()) _current.Emit(feet, height, direction, Mathf.Clamp(strength, .3f, 2.5f));
    }

    /// <summary>White splinters and sparks that jump out of <paramref name="at"/> and fall.</summary>
    public static void Splinters(Vector3 at, int count)
    {
        if (!Ready()) return;
        var system = _current._splinters;
        for (int i = 0; i < count; i++)
        {
            Vector2 spread = Random.insideUnitCircle;
            system.Emit(new ParticleSystem.EmitParams
            {
                position = at + new Vector3(spread.x, Random.Range(-.3f, .2f), spread.y) * .25f,
                velocity = new Vector3(spread.x * 5f, Random.Range(.5f, 4.5f), spread.y * 5f),
                startSize = Random.Range(.05f, .12f), startLifetime = Random.Range(.3f, .65f)
            }, 1);
        }
        if (!system.isPlaying) system.Play();
    }

    /// <summary>Grey puffs that roll away from <paramref name="at"/> and thin out.</summary>
    public static void Dust(Vector3 at, float spread, int count, float size = .7f)
    {
        if (!Ready()) return;
        var system = _current._dust ? _current._dust : _current.BuildDust(); if (!system) return;
        for (int i = 0; i < count; i++)
        {
            float a = (i + Random.value * .7f) / count * Mathf.PI * 2f; var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            system.Emit(new ParticleSystem.EmitParams
            {
                position = at + way * spread * Random.Range(.45f, .8f) + Vector3.up * Random.Range(.12f, .35f), velocity = way * Random.Range(.6f, 1.6f) * Mathf.Max(.5f, spread) + Vector3.up * Random.Range(.1f, .5f),
                startSize = size * Random.Range(.6f, 1.15f), startLifetime = Random.Range(.4f, .75f), rotation = Random.Range(0f, 360f), startColor = new Color(1f, 1f, 1f, .5f)
            }, 1);
        }
        if (!system.isPlaying) system.Play();
    }

    // Only the scenes that raise dust pay for it.
    private ParticleSystem BuildDust()
    {
        var style = NoirStyle.Load(); if (!style || !style.materials.dust) return null;
        _dust = Create("Poeira", style.materials.dust, MaximumPuffs, ParticleSystemRenderMode.Billboard); Shrink(_dust, .35f);
        var drag = _dust.limitVelocityOverLifetime; drag.enabled = true; drag.dampen = .12f; drag.limit = .2f; return _dust;
    }

    private static bool Ready()
    {
        if (!Application.isPlaying) return false;
        if (_current) return true;
        var style = NoirStyle.Load(); if (!style) return false;
        _current = new GameObject("Tinta do noir").AddComponent<NoirInk>(); _current.Build(style); return true;
    }

    private void Build(NoirStyle style)
    {
        _drops = Create("Gotas", style.materials.drop, MaximumDrops, ParticleSystemRenderMode.Stretch);
        var main = _drops.main; main.gravityModifier = 2.6f;
        var stretch = _drops.GetComponent<ParticleSystemRenderer>(); stretch.velocityScale = .05f; stretch.lengthScale = 1.1f;
        Shrink(_drops, .55f);
        _stains = Create("Manchas", style.materials.stain, MaximumStains, ParticleSystemRenderMode.HorizontalBillboard);
        Shrink(_stains, .6f);
        _splinters = Create("Cacos", style.materials.white, MaximumSplinters, ParticleSystemRenderMode.Stretch);
        var fall = _splinters.main; fall.gravityModifier = 2.2f;
        var trail = _splinters.GetComponent<ParticleSystemRenderer>(); trail.velocityScale = .06f; trail.lengthScale = 1.2f;
        Shrink(_splinters, .4f);
    }

    private ParticleSystem Create(string label, Material material, int maximum, ParticleSystemRenderMode mode)
    {
        var child = new GameObject(label); child.transform.SetParent(transform, false);
        var system = child.AddComponent<ParticleSystem>();
        var main = system.main; main.playOnAwake = false; main.loop = false; main.maxParticles = maximum;
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.startSpeed = 0f;
        var emission = system.emission; emission.enabled = false;
        var shape = system.shape; shape.enabled = false;
        var renderer = child.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material; renderer.renderMode = mode;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false; renderer.maxParticleSize = 5f;
        return system;
    }

    /// <summary>Full size until <paramref name="from"/> of the life, then down to nothing: opaque ink does not fade.</summary>
    private static void Shrink(ParticleSystem system, float from)
    {
        var size = system.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .55f), new Keyframe(.08f, 1f), new Keyframe(from, 1f), new Keyframe(1f, 0f)));
    }

    private void Emit(Vector3 feet, float height, Vector3 direction, float strength)
    {
        direction.y = 0f; direction = direction.sqrMagnitude > .001f ? direction.normalized : Vector3.zero;
        int count = Mathf.RoundToInt(5f * strength) + 2;
        for (int i = 0; i < count; i++)
        {
            Vector2 spread = Random.insideUnitCircle;
            _drops.Emit(new ParticleSystem.EmitParams
            {
                position = feet + Vector3.up * height + new Vector3(spread.x, Random.Range(-.3f, .3f), spread.y) * .16f,
                velocity = direction * Random.Range(1.5f, 5f) + new Vector3(spread.x * 2.2f, Random.Range(1.2f, 4.2f), spread.y * 2.2f),
                startSize = Random.Range(.09f, .2f) * Mathf.Sqrt(strength), startLifetime = Random.Range(.28f, .5f)
            }, 1);
        }
        Vector2 at = Random.insideUnitCircle * .25f;
        _stains.Emit(new ParticleSystem.EmitParams
        {
            // Below the warnings (5 cm); each stain a hair higher than the previous one, so two of them never flicker.
            position = new Vector3(feet.x, feet.y + .024f + (_floor = Mathf.Repeat(_floor + .0004f, .012f)), feet.z) + direction * Random.Range(.4f, .9f) + new Vector3(at.x, 0f, at.y),
            startSize = Random.Range(.35f, .6f) * Mathf.Sqrt(strength), startLifetime = Random.Range(.9f, 1.4f), rotation = Random.Range(0f, 360f)
        }, 1);
        if (!_drops.isPlaying) _drops.Play();
        if (!_stains.isPlaying) _stains.Play();
    }
}
