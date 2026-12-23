using UnityEngine;

/// <summary>
/// The step forward of a basic punch. It is decided once, when the punch is accepted, and walked until its contact by
/// the same motor as WASD: walls, NavMesh edges and bodies stop it, and a dash or a hook keep their priority.
/// </summary>
public partial class CharControlScript
{
    private static readonly Collider[] StepCandidates = new Collider[32];
    private Vector3 _basicStepDirection, _basicStepped;
    private float _basicStepDistance, _basicStepDone;

    /// <summary>Metres the current punch wants to walk. 0 when it stays in place.</summary>
    internal float BasicStepDistance => _basicStepDistance;
    // The area of the punch stays where it was accepted: the step brings the fist, never extra reach.
    private Vector3 BasicAreaOrigin => transform.position - _basicStepped;

    private void BeginBasicStep(int punch, float reach)
    {
        EndBasicStep();
        var settings = _basicWeapon ? _basicWeapon.BasicStep : null;
        if (settings == null || !settings.enabled || !_directKeyboardMovement) return;
        Vector3 forward = transform.forward; forward.y = 0f;
        if (forward.sqrMagnitude < .0001f) return;
        forward.Normalize();
        if (Vector3.Dot(ConfiguredMovementDirection, forward) < -.1f) return; // WASD is asking to leave.
        if (!TryFindPunchSurface(forward, settings.corridor, reach, out float surface)) return;
        _basicStepDirection = forward; _basicStepDistance = settings.Distance(punch, surface);
    }

    // Nearest enemy straight ahead. If the fist already reaches it there is no step, even with another one behind it.
    private bool TryFindPunchSurface(Vector3 forward, float corridor, float reach, out float surface)
    {
        surface = float.MaxValue;
        Vector3 feet = transform.position;
        int mask = attackLayers.value != 0 ? attackLayers.value : Physics.DefaultRaycastLayers;
        int count = Physics.OverlapBoxNonAlloc(feet + forward * (reach * .5f) + Vector3.up, new Vector3(corridor, 1f, reach * .5f),
            StepCandidates, Quaternion.LookRotation(forward), mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var body = StepCandidates[i]; StepCandidates[i] = null;
            var actor = body.GetComponentInParent<Actor>();
            if (!actor || actor == playerActor || actor.IsDead || !actor.isActiveAndEnabled) continue;
            Vector3 bounds = body.bounds.center, from = new Vector3(feet.x, bounds.y, feet.z);
            // ClosestPoint is not available on concave meshes; their bounds are close enough for a step.
            Vector3 near = body is MeshCollider mesh && !mesh.convex ? body.bounds.ClosestPoint(from) : body.ClosestPoint(from);
            float ahead = Vector3.Dot(near - feet, forward);
            if (ahead < surface && !WallBefore(near)) surface = ahead;
        }
        return surface < float.MaxValue && surface > 0f;
    }

    private bool WallBefore(Vector3 point)
    {
        Vector3 from = transform.position + Vector3.up, to = point - from; to.y = 0f;
        if (to.sqrMagnitude < .0001f) return false;
        foreach (RaycastHit hit in Physics.RaycastAll(from, to, to.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (!hit.collider.GetComponentInParent<Actor>()) return true;
        return false;
    }

    private void AdvanceBasicStep(float progress)
    {
        if (_basicStepDistance <= _basicStepDone || Time.timeScale <= 0f || playerActor.IsCombatHitStopped) return;
        float wanted = _basicStepDistance * Mathf.SmoothStep(0f, 1f, progress), step = wanted - _basicStepDone;
        if (step <= 0f) return;
        // A blocked part is lost, not retried: a wall never turns into a late jump.
        _basicStepDone = wanted;
        Vector3 before = transform.position;
        MoveThroughDirectMotor(_basicStepDirection * step, false, PlayerMovementSource.Action, true);
        _basicStepped += transform.position - before;
    }

    private void EndBasicStep() { _basicStepDistance = _basicStepDone = 0f; _basicStepped = Vector3.zero; }
}
