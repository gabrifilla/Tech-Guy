using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[CreateAssetMenu(menuName = "Abilities/Dash")]
public class DashScript : Ability
{
    public float dashVelocity = 8f;
    public float dashTime = 0.2f;
    public string dashAnimation = "Dash";

    // Janela_de_i-frames (R6.7): the window during which a dashing player is immune to damage, a
    // parameter INDEPENDENT of the displacement duration (dashTime). It may be shorter than, equal
    // to, or longer than dashTime — dash without i-frames (0), with partial i-frames, or with
    // i-frames covering the whole displacement are all valid. The initial 0.2 s is NOT a gameplay
    // contract (R6.7), only a sensible default; designers tune it per asset. Serialized so Unity
    // persists the authored value; existing dashVelocity/dashTime fields are untouched so the asset
    // GUID and prior serialized data are preserved.
    [Header("I-frames (independent of displacement — R6.7)")]
    [SerializeField, Min(0f)] private float _iframeWindow = 0.2f;

    [Header("Manopla: weave de boxe no lugar do rolamento")]
    [Tooltip("Só apresentação. Vazio, ou com outra arma, toca o rolamento de sempre.")]
    [SerializeField] private DashWeaveSet _weave;

    /// <summary>
    /// The configured Janela_de_i-frames in seconds (R6.7), independent of <see cref="dashTime"/>.
    /// A value of <c>0</c> means the dash grants no immunity.
    /// </summary>
    public float IframeWindow => Mathf.Max(0f, _iframeWindow);

    private readonly HashSet<GameObject> activeDashOwners = new HashSet<GameObject>();
    // Run-time only (never serialized): when the next charge comes back, and how many are ready.
    // Etapa 5a: Esquiva Dupla raises the charge count; Ritmo de Luta shortens the pending recharge.
    private readonly Dictionary<GameObject, float> nextReadyTimes = new Dictionary<GameObject, float>();
    private readonly Dictionary<GameObject, int> readyCharges = new Dictionary<GameObject, int>();

    private void OnEnable()
    {
        activeDashOwners.Clear();
        nextReadyTimes.Clear();
        readyCharges.Clear();
    }

    /// <summary>Charges this owner can hold (1, or 2 with the Esquiva Dupla boon of the current run).</summary>
    public int MaxCharges(GameObject parent) => parent && parent.TryGetComponent(out PlayerActor player) &&
        player.RunModifiers?.Expansion.Has(GauntletLoudBoons.DoubleDashId) == true ? GauntletLoudBoons.DoubleDashCharges : 1;

    public int ReadyCharges(GameObject parent) { if (!parent) return 0; Refill(parent); return readyCharges[parent]; }

    /// <summary>Shortens only the pending recharge of this owner (Ritmo de Luta); never the authored cooldown.</summary>
    public void ReduceCooldown(GameObject parent, float seconds)
    {
        if (!parent || seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
        if (nextReadyTimes.TryGetValue(parent, out float ready)) nextReadyTimes[parent] = ready - seconds;
        Refill(parent);
    }

    private void Refill(GameObject parent)
    {
        int max = MaxCharges(parent);
        if (!readyCharges.TryGetValue(parent, out int charges)) charges = max;
        charges = Mathf.Min(charges, max);
        // A recharge armed from outside (legacy callers, test rigs) while every charge looks ready means one is spent.
        if (charges >= max && nextReadyTimes.TryGetValue(parent, out float armed) && Time.time < armed) charges = max - 1;
        while (charges < max)
        {
            bool pending = nextReadyTimes.TryGetValue(parent, out float ready);
            if (pending && Time.time < ready) break;
            charges++;
            if (charges < max) nextReadyTimes[parent] = (pending ? ready : Time.time) + GetCooldownDuration(parent);
            else nextReadyTimes.Remove(parent);
        }
        if (charges >= max) nextReadyTimes.Remove(parent);
        readyCharges[parent] = charges;
    }

    public override bool CanActivate(GameObject parent) => parent && IsReady(parent) &&
        !IsDashing(parent) && Camera.main && parent.GetComponent<AbilityHolder>() &&
        !parent.GetComponent<AbilityHolder>().IsCasting;

    public float GetRemainingCooldown(GameObject parent)
    {
        if (!parent) return 0f;
        Refill(parent);
        return readyCharges[parent] > 0 || !nextReadyTimes.TryGetValue(parent, out float ready) ? 0f : Mathf.Max(0f, ready - Time.time);
    }

    /// <summary>Seconds until the next charge returns, even while another charge is still ready (HUD).</summary>
    public float GetRechargeRemaining(GameObject parent)
    {
        if (!parent) return 0f;
        Refill(parent);
        return nextReadyTimes.TryGetValue(parent, out float ready) ? Mathf.Max(0f, ready - Time.time) : 0f;
    }

    public override void Activate(GameObject parent)
    {
        if (parent == null || IsDashing(parent) || !IsReady(parent)) return;

        Camera mainCamera = Camera.main;
        if (mainCamera == null) return;

        Vector3 dashDirection = ResolveDashDirection(parent.transform, mainCamera, parent.transform.forward);
        if (dashDirection.sqrMagnitude <= Mathf.Epsilon) return;

        parent.transform.rotation = Quaternion.LookRotation(ResolveFacing(parent, mainCamera, dashDirection));

        MonoBehaviour runner = parent.GetComponent<AbilityHolder>();
        if (runner == null)
        {
            runner = parent.GetComponent<MonoBehaviour>();
        }

        if (runner != null)
        {
            Refill(parent);
            readyCharges[parent] = Mathf.Max(0, readyCharges[parent] - 1);
            if (!nextReadyTimes.ContainsKey(parent)) nextReadyTimes[parent] = Time.time + GetCooldownDuration(parent);
            runner.StartCoroutine(Dash(parent, dashDirection));
        }
    }

    public bool IsDashing(GameObject parent)
    {
        return parent != null && activeDashOwners.Contains(parent);
    }

    private bool IsReady(GameObject parent)
    {
        if (parent == null) return false;
        Refill(parent);
        return readyCharges[parent] > 0;
    }

    private float GetCooldownDuration(GameObject parent)
    {
        float cooldownMultiplier = 1f;
        if (parent.TryGetComponent(out PlayerActor playerActor))
        {
            cooldownMultiplier = playerActor.Stats.CooldownMultiplier;
        }

        return Mathf.Max(0f, cooldownTime * cooldownMultiplier);
    }

    /// <summary>
    /// The roll turns the body to where it goes. The boxer keeps the guard on the aim, so in Movement mode the weave
    /// slides sideways or backwards; it is also where the body looks again as soon as the dash ends.
    /// </summary>
    private Vector3 ResolveFacing(GameObject parent, Camera mainCamera, Vector3 dashDirection)
    {
        if (GamePreferences.DashDirection != DashDirectionMode.Movement || !DashWeave.Applies(parent, _weave) ||
            !parent.TryGetComponent(out CharControlScript control) || !control.DirectMovementEnabled) return dashDirection;
        Vector3 aim = ResolveCursorDirection(parent.transform, mainCamera, parent.transform.forward);
        return aim.sqrMagnitude > .0001f ? aim : dashDirection;
    }

    private static Vector3 ResolveDashDirection(Transform parentTransform, Camera mainCamera, Vector3 fallbackDirection)
    {
        var control = parentTransform.GetComponent<CharControlScript>();
        if (control && control.DirectMovementEnabled && GamePreferences.DashDirection == DashDirectionMode.Movement)
        {
            Vector3 movement = control.ConfiguredMovementDirection;
            if (movement.sqrMagnitude > .0001f) return movement.normalized;
            return Flatten(fallbackDirection).normalized;
        }
        // Cursor mode preserves the original cursor policy; movement mode falls back to facing.
        return ResolveCursorDirection(parentTransform, mainCamera, fallbackDirection);
    }

    private static Vector3 ResolveCursorDirection(Transform parentTransform, Camera mainCamera, Vector3 fallbackDirection)
    {
        Ray ray = mainCamera.ScreenPointToRay(GetMousePosition());
        Plane groundPlane = new Plane(Vector3.up, parentTransform.position);
        if (!groundPlane.Raycast(ray, out float distance))
        {
            return Flatten(fallbackDirection).normalized;
        }

        Vector3 targetPoint = ray.GetPoint(distance);
        Vector3 dashDirection = targetPoint - parentTransform.position;
        dashDirection.y = 0f;

        if (dashDirection.sqrMagnitude <= Mathf.Epsilon)
        {
            dashDirection = Flatten(fallbackDirection);
        }

        return dashDirection.normalized;
    }

    private static Vector3 Flatten(Vector3 direction)
    {
        direction.y = 0f;
        return direction;
    }

    private static Vector3 GetMousePosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            return Mouse.current.position.ReadValue();
        }
#endif
        return Input.mousePosition;
    }

    private IEnumerator Dash(GameObject parent, Vector3 dashDirection)
    {
        activeDashOwners.Add(parent);

        // Arm the i-frame window up front, keyed to this DashScript as the immunity source (R6.9).
        // Its lifetime is tracked by iframeEndTime and is INDEPENDENT of the displacement end
        // (endTime below): the window may elapse before, with, or after the movement (R6.7). The
        // immunity is removed the moment the window elapses, and the finally block guarantees it is
        // also removed on cancel/death/room-change/end-of-displacement so no residue can linger
        // (R6.8). A zero IframeWindow grants no immunity at all.
        Actor dashingActor = parent.GetComponent<Actor>();
        bool immunityArmed = false;
        float iframeEndTime = Time.time + IframeWindow;
        if (dashingActor != null && IframeWindow > 0f)
        {
            dashingActor.AddDamageImmunity(this);
            immunityArmed = true;
        }

        DashWeave weave = null;
        bool completed = true;
        try
        {
            Animator animator = parent.GetComponent<Animator>();
            if (animator != null && !string.IsNullOrWhiteSpace(dashAnimation))
            {
                weave = DashWeave.TryBegin(parent, _weave, dashDirection, dashTime);
                if (!weave) animator.Play(dashAnimation);
            }

            NavMeshAgent agent = parent.GetComponent<NavMeshAgent>();
            bool hadAgent = agent != null && agent.enabled;
            if (hadAgent)
            {
                agent.ResetPath();
            }

            float endTime = Time.time + Mathf.Max(0f, dashTime);
            Vector3 start = parent.transform.position;
            CharControlScript control = parent.GetComponent<CharControlScript>();
            while (Time.time < endTime)
            {
                if (parent == null) { completed = false; break; }
                if (control && control.DirectMovementEnabled && (!control.DirectInputHasFocus || control.playerActor && control.playerActor.HasExternalPull)) { completed = false; break; }

                // End the i-frame window exactly when it elapses, independent of the displacement
                // (R6.7/R6.8). If IframeWindow < dashTime the player loses immunity mid-dash; if it is
                // longer the window continues past the movement and is released by the finally block
                // when the loop ends.
                if (immunityArmed && Time.time >= iframeEndTime)
                {
                    dashingActor.RemoveDamageImmunity(this);
                    immunityArmed = false;
                }

                if (control && control.DirectMovementEnabled && control.playerActor && control.playerActor.IsCombatHitStopped)
                { endTime += Time.deltaTime; yield return null; continue; }

                Vector3 step = dashDirection * dashVelocity * Time.deltaTime;
                if (hadAgent && agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    MoveAgentOnNavMesh(agent, step);
                }
                else
                {
                    parent.transform.position += step;
                }

                yield return null;
            }

            if (hadAgent)
            {
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.ResetPath();
                }
            }
            // Etapa 5a: Esquiva Explosiva / Passo Fantasma react to a dash that actually ended.
            if (completed && parent && parent.TryGetComponent(out BreakerGauntletCombat gauntlet))
                gauntlet.OnDashFinished(start, parent.transform.position);
        }
        finally
        {
            // Single cleanup for every exit path — normal end-of-displacement, StopCoroutine on a
            // cancel, player death, or room change (which destroys/disables the dash runner and stops
            // this coroutine). Removing immunity here guarantees no residual i-frames outlive the dash
            // (R6.8). dashingActor may be destroyed on death/room-change; the null guard keeps the
            // cleanup safe.
            if (immunityArmed && dashingActor != null) dashingActor.RemoveDamageImmunity(this);
            activeDashOwners.Remove(parent);
            if (weave) weave.EndDash(completed);
        }
    }

    private static void MoveAgentOnNavMesh(NavMeshAgent agent, Vector3 step)
    {
        if (PlayerNavigationMotor.TryMove(agent, step, true, PlayerMovementSource.Dash)) return;
        Vector3 targetPosition = agent.transform.position + step;
        // Sampling the far side of a carved room door can jump across it.
        if (agent.Raycast(targetPosition, out NavMeshHit edge)) targetPosition = edge.position;
        agent.Move(targetPosition - agent.transform.position);
    }
}
