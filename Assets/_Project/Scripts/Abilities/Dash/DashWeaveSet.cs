using UnityEngine;

/// <summary>
/// Look of the Manopla dash: one humanoid clip per side, so any humanoid model plays it, and the ghost material, which
/// is the only place that holds the colours. Built by "Tech Guy/Manopla/Gerar weave do dash". No gameplay number here.
/// </summary>
public sealed class DashWeaveSet : ScriptableObject
{
    [SerializeField] private SkillAnimationLibrary.Entry _weaveLeft, _weaveRight, _slipLeft, _slipRight, _pullBack;
    [SerializeField] private Material _ghostMaterial;

    public Material GhostMaterial => _ghostMaterial;
    public bool IsComplete => Has(_weaveLeft) && Has(_weaveRight) && Has(_slipLeft) && Has(_slipRight) && Has(_pullBack);
    private static bool Has(SkillAnimationLibrary.Entry entry) => entry != null && entry.clip;

    /// <param name="angle">Direction of the dash seen from the body: 0 ahead, positive to the right, in degrees.</param>
    /// <param name="right">Side of the forward weave; the caller alternates it.</param>
    public SkillAnimationLibrary.Entry Pick(float angle, bool right)
    {
        float turned = Mathf.Abs(angle);
        if (turned <= 50f) return right ? _weaveRight : _weaveLeft;
        if (turned >= 130f) return _pullBack;
        return angle > 0f ? _slipRight : _slipLeft;
    }
}
