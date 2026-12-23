using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>Samples the actual contact pose at impact; combat owns the clock, including run modifiers.</summary>
public sealed class SkillAnimationPlayer : MonoBehaviour
{
    private Animator _animator;
    private SkillAnimationLibrary _library;
    private SkillAnimationLibrary.Entry _entry;
    private PlayableGraph _graph;
    private AnimationClipPlayable _clip;
    private bool _rootMotion;
    public bool IsPlaying => _graph.IsValid();
    public SkillMotion CurrentMotion { get; private set; }
    public float NormalizedTime { get; private set; }
    /// <summary>The clip that owns the body now, or null.</summary>
    internal SkillAnimationLibrary.Entry CurrentEntry => _graph.IsValid() ? _entry : null;
    private void Awake()
    { _animator=GetComponent<Animator>(); _library=Resources.Load<SkillAnimationLibrary>(SkillAnimationLibrary.ResourcePath); }
    public void Configure(SkillAnimationLibrary library) { Release(); _library=library; }

    public void Strike(SkillMotion motion,float elapsed,float start,float impact,float end) => Strike(Default(motion),elapsed,start,impact,end);
    internal SkillAnimationLibrary.Entry Default(SkillMotion motion) => _library ? _library.Get(motion) : null;
    internal bool Has(SkillMotion motion) { var entry=Default(motion); return entry!=null && entry.clip; }
    internal void Strike(SkillAnimationLibrary.Entry entry,float elapsed,float start,float impact,float end)
    {
        if (entry==null || !entry.clip) return;
        float phase=elapsed<=impact ? Mathf.Lerp(0,entry.contact,Mathf.InverseLerp(start,impact,elapsed)) :
            Mathf.Lerp(entry.contact,1,Mathf.InverseLerp(impact,Mathf.Max(impact+.01f,end),elapsed));
        Sample(entry,phase);
    }
    public void Contact(SkillMotion motion)
    => Contact(Default(motion));
    internal void Contact(SkillAnimationLibrary.Entry entry) { if (entry!=null) Sample(entry,entry.contact); }
    /// <summary>Samples an entry its owner carries, outside the library. False when this body cannot play it.</summary>
    internal bool Pose(SkillAnimationLibrary.Entry entry,float phase)
    { if (entry==null) return false; Sample(entry,phase); return IsPlayingEntry(entry); }
    internal bool IsPlayingEntry(SkillAnimationLibrary.Entry entry) => _graph.IsValid() && _entry==entry;
    private void Sample(SkillAnimationLibrary.Entry entry,float phase)
    {
        if (!_animator || !_animator.isActiveAndEnabled || !_animator.avatar || !entry.clip) return;
        if (_entry!=entry || !_graph.IsValid())
        {
            bool alreadyPlaying=_graph.IsValid();
            if (alreadyPlaying) _graph.Destroy(); else _rootMotion=_animator.applyRootMotion;
            _animator.applyRootMotion=false;
            _entry=entry; _graph=PlayableGraph.Create("Skill pose - "+name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _clip=AnimationClipPlayable.Create(_graph,entry.clip); _clip.SetSpeed(0);
            _clip.SetApplyFootIK(false); _clip.SetApplyPlayableIK(false);
            AnimationPlayableOutput.Create(_graph,"Skill",_animator).SetSourcePlayable(_clip);
            _graph.Play();
        }
        CurrentMotion=entry.motion; NormalizedTime=Mathf.Clamp01(phase);
        _clip.SetTime(entry.clip.length*NormalizedTime); _graph.Evaluate(0);
    }
    // A manual graph can be overwritten by the AnimatorController's later engine evaluation.
    // The action owner may commit the already-sampled pose after that evaluation, without
    // advancing time, re-emitting contact, or selecting another animation.
    internal void ReapplyPose()
    {
        if (_graph.IsValid() && _animator && _animator.isActiveAndEnabled) _graph.Evaluate(0f);
    }
    public void Release() => Release(true);
    /// <param name="returnToIdle">False when the controller was never taken out of locomotion.</param>
    internal void Release(bool returnToIdle)
    {
        if (!_graph.IsValid()) return;
        _graph.Destroy(); _entry=null;
        if (_animator)
        {
            _animator.applyRootMotion=_rootMotion;
            if (returnToIdle && _animator.isActiveAndEnabled && _animator.HasState(0,Animator.StringToHash("Idle")))
                _animator.CrossFadeInFixedTime("Idle",.08f);
        }
    }
    private void OnDisable() => Release();
    private void OnDestroy() => Release();
}
