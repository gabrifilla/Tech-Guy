using UnityEngine;

/// <summary>
/// Volátil (Etapa 3, 11/11/2026; replaces the Fragile's role): when it dies it leaves a time bomb on the floor —
/// a ring that pulses faster and redder for <see cref="VolatileBlastModel.Fuse"/> seconds — then explodes,
/// hurting only the player inside <see cref="VolatileBlastModel.Radius"/>. Punishes careless AoE in the middle
/// of the group. Added at runtime by <see cref="EnemyVariant"/> for <see cref="ArchetypeId.Fragile"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Actor))]
public sealed class VolatileBehavior : MonoBehaviour
{
    private Actor _owner;
    private EnemyAI _ai;

    private void Awake()
    {
        _owner = GetComponent<Actor>();
        _ai = GetComponent<EnemyAI>();
    }

    private bool _bombSpawned;

    /// <summary>True once this Volátil left its bomb (test seam).</summary>
    public bool BombSpawned => _bombSpawned;

    // Subscribed for the whole lifetime, like CoinDrop. Hits from the player publish Died through the impact
    // feedback (after the hit-stop), by which time this object was already being destroyed: with the old
    // OnEnable/OnDisable pair the handler was gone and no bomb appeared in real combat (playtest 12/11/2026).
    private void Start() { if (_owner) _owner.Died += OnDied; }

    private void OnDestroy()
    {
        if (_owner) _owner.Died -= OnDied;
        // Safety net for any ordering: a Volátil that died always leaves its bomb, even if Died never reached us.
        if (_owner && _owner.IsDead && gameObject.scene.isLoaded) SpawnBomb();
    }

    private void OnDied(Actor actor) => SpawnBomb();

    private void SpawnBomb()
    {
        if (_bombSpawned) return;
        if (!_ai || !_ai.player) return;
        var player = _ai.player.GetComponent<PlayerActor>();
        if (!player || player.IsDead) return;
        _bombSpawned = true;
        // Detached from the dying enemy; parented to the encounter root so an encounter teardown removes a
        // pending bomb with the rest of the room.
        VolatileBlast.Spawn(transform.position, player, transform.parent);
    }
}

/// <summary>Pure timing/shape of the Volátil bomb, testable without a scene.</summary>
public static class VolatileBlastModel
{
    // Playtest 14/11/2026: .8 s read as a giant red alarm from the first frame. The fuse is longer and the warning
    // builds up (slow, dim pulses that speed up and turn red) so leaving the radius is a readable decision.
    public const float Fuse = 1.4f;
    public const float Radius = 2.5f;
    public const float Damage = 30f;
    /// <summary>Blink rate at the start and at the end of the fuse (blinks per second).</summary>
    public const float StartBlinkRate = 2f, EndBlinkRate = 14f;

    /// <summary>True when the ring is in its bright half-cycle at <paramref name="elapsed"/>; the rate ramps up.</summary>
    public static bool IsLit(float elapsed)
    {
        float t = Mathf.Clamp(elapsed, 0f, Fuse);
        // Phase = integral of a linearly ramping rate: rate(t) = a + (b-a)·t/F  =>  phase = a·t + (b-a)·t²/(2F).
        float phase = StartBlinkRate * t + (EndBlinkRate - StartBlinkRate) * t * t / (2f * Fuse);
        return phase - Mathf.Floor(phase) < .5f;
    }

    public static bool Hits(Vector3 center, Vector3 target)
    {
        Vector3 delta = target - center;
        if (Mathf.Abs(delta.y) > 2.5f) return false;
        delta.y = 0f;
        return delta.sqrMagnitude <= Radius * Radius;
    }
}

/// <summary>The bomb left by a dead Volátil. Uses scaled time, so pause and hitstop freeze the fuse.</summary>
public sealed class VolatileBlast : MonoBehaviour
{
    private static readonly Color Bright = new Color(1f, .12f, .08f), Calm = new Color(.55f, .22f, .05f), Off = new Color(.12f, .03f, .02f);
    private CombatGroundRing _ring, _core;
    private PlayerActor _player;
    private float _elapsed;
    private bool _done;

    public bool Exploded => _done;

    public static VolatileBlast Spawn(Vector3 position, PlayerActor player, Transform parent)
    {
        var go = new GameObject("Volátil — bomba");
        if (parent) go.transform.SetParent(parent, true);
        go.transform.position = position;
        var blast = go.AddComponent<VolatileBlast>();
        blast._player = player;
        blast._ring = CombatGroundRing.Create(go.transform, "Volátil raio", Bright);
        blast._core = CombatGroundRing.Create(go.transform, "Volátil núcleo", Bright);
        blast.Draw();
        return blast;
    }

    private void Draw()
    {
        Vector3 center = transform.position + Vector3.up * .05f;
        bool lit = VolatileBlastModel.IsLit(_elapsed);
        float fraction = Mathf.Clamp01(_elapsed / VolatileBlastModel.Fuse);
        // Starts as a thin, dim amber pulse and only becomes the thick bright red alarm near the end.
        float heat = fraction * fraction;
        Color litColor = Color.Lerp(Calm, Bright, heat);
        Color color = lit ? litColor : Color.Lerp(Off, litColor * .45f, heat);
        if (_ring) { _ring.Draw(center, VolatileBlastModel.Radius, Mathf.Lerp(.04f, lit ? .16f : .1f, heat)); _ring.SetColor(color); }
        // Inner ring grows toward the edge: how close the bomb is to going off.
        if (_core) { _core.Draw(center, Mathf.Max(.15f, VolatileBlastModel.Radius * fraction), .08f); _core.SetColor(litColor); }
    }

    private void Update()
    {
        if (_done) return;
        _elapsed += Time.deltaTime;
        if (_elapsed < VolatileBlastModel.Fuse) { Draw(); return; }
        _done = true;
        if (_player && !_player.IsDead && _player.isActiveAndEnabled && VolatileBlastModel.Hits(transform.position, _player.transform.position))
            _player.TakeDamageFrom(VolatileBlastModel.Damage, transform.position);
        if (_ring) { _ring.Draw(transform.position + Vector3.up * .05f, VolatileBlastModel.Radius, .35f); _ring.SetColor(Color.white); }
        if (_core) _core.gameObject.SetActive(false);
        Destroy(gameObject, .15f);
    }
}
