using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Parked car: cover from the start. A blow on its tail makes it slide along its local z over a marked lane, throw whoever is there to the
/// sides and stop at the end of it, where it is cover again. This object stays where the car began; <see cref="Body"/> moves.
/// </summary>
public sealed class NoirCar : NoirRoomProp
{
    private const float FreeSeconds = .6f; // a dash may still end inside it for a moment after it stops
    private NavMeshObstacle _obstacle;

    public NoirCarTuning Tuning => Numbers.car;
    protected override NoirPropTuning Common => Numbers.car;
    /// <summary>Carries the collider. Children of it move with the car and fade with it in front of the camera.</summary>
    public Transform Body { get; private set; }
    public override Vector3 StrikePoint => transform.TransformPoint(0f, 0f, -Tuning.size.z * .5f);
    /// <summary>Middle of the lane, along local z.</summary>
    public float LaneCentre => (Tuning.size.z + Tuning.lane.y) * .5f;
    /// <summary>Metres already slid.</summary>
    public float Slid => Body ? Body.localPosition.z : 0f;

    public void Configure(NoirTuning tuning)
    {
        Use(tuning); if (Body) return;
        Body = new GameObject("Carro (corpo)").transform; Body.SetParent(transform, false); Vector3 size = Tuning.size, centre = Vector3.up * size.y * .5f;
        var box = Body.gameObject.AddComponent<BoxCollider>(); box.size = size; box.center = centre;
        _obstacle = Body.gameObject.AddComponent<NavMeshObstacle>(); _obstacle.shape = NavMeshObstacleShape.Box; _obstacle.size = size; _obstacle.center = centre; _obstacle.carveOnlyStationary = false; _obstacle.carving = true;
    }

    // The hole in the floor waits until the car stops: cutting it every frame of the slide costs more than it is worth.
    protected override void Begin() => _obstacle.carving = false;

    protected override void Run(float delta)
    {
        if (State == NoirPropState.Spent) { if (Elapsed < FreeSeconds) Free(); return; }
        float left = 1f - Mathf.Clamp01(Elapsed / Tuning.slideSeconds), length = Tuning.lane.y;
        Place(length * (1f - left * left)); Sweep();
        if (left > 0f) return;
        Free(); _obstacle.carving = true; Enter(NoirPropState.Spent);
    }

    /// <summary>Whoever is in the lane between the middle of the car and just ahead of it.</summary>
    private void Sweep()
    {
        float half = Tuning.size.z * .5f, side = Tuning.lane.x * .5f, tail = Slid, front = Mathf.Min(Slid + half + .35f, half + Tuning.lane.y);
        Hits.Find(transform.TransformPoint(0f, 0f, (tail + front) * .5f), new Vector3(side, 1f, (front - tail) * .5f), transform.rotation, Found);
        foreach (var actor in Found)
        {
            Vector3 local = transform.InverseTransformPoint(actor.transform.position); if (Mathf.Abs(local.x) > side || local.z < tail || local.z > front) continue;
            if (Powered) { if (!Hurt(actor)) continue; } else Hits.Mark(actor);
            if (!actor.IsDead) Hits.Shove(actor, NoirHazardHits.Aside(transform.right, actor.transform.position, local.x, side + Tuning.pushMargin), Tuning.pushSeconds);
        }
    }

    /// <summary>Nobody stays inside: out by the nearest side with floor, or by an end.</summary>
    private void Free()
    {
        Hits.Clear(keepPushes: true); float half = Tuning.size.z * .5f, side = Tuning.size.x * .5f; const float body = .3f;
        Hits.Find(Body.position, new Vector3(side + body, 1.5f, half + body), transform.rotation, Found);
        foreach (var actor in Found)
        {
            Vector3 local = Body.InverseTransformPoint(actor.transform.position); if (Mathf.Abs(local.x) > side + body || Mathf.Abs(local.z) > half + body || !actor.TryGetComponent(out NavMeshAgent agent) || !agent.enabled) continue;
            float near = local.x < 0f ? -1f : 1f, out_ = side + Mathf.Max(agent.radius, .4f) + .25f;
            foreach (var spot in new[] { new Vector3(near * out_, 0f, local.z), new Vector3(-near * out_, 0f, local.z), new Vector3(0f, 0f, half + .9f), new Vector3(0f, 0f, -half - .9f) })
                if (NavMesh.SamplePosition(Body.TransformPoint(spot), out var hit, .35f, NavMesh.AllAreas) && agent.Warp(hit.position)) break;
        }
    }

    private void Place(float along) => Body.localPosition = Vector3.forward * along;

    protected override void Restore()
    {
        if (!Body || Slid == 0f && _obstacle.carving) return;
        Place(0f); _obstacle.carving = true;
        if (isActiveAndEnabled && gameObject.activeInHierarchy) { Physics.SyncTransforms(); Free(); }
    }
}
