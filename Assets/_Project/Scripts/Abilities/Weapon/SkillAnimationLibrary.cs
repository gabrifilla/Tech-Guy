using System;
using UnityEngine;

public enum SkillMotion { PunchLeft, PunchRight, Slam, BowShot, BowRain, SpearThrust, SpearSweep, DashWeave, Uppercut }

public static class SkillMotionHand
{
    /// <summary>
    /// Side of the hand that really strikes: 1 right (the Ico), -1 left. The names are crossed: the PunchRight clip throws
    /// the left hand and PunchLeft the right one. It holds for the original clips and for the Manopla ones.
    /// </summary>
    public static int Side(this SkillMotion motion) => motion == SkillMotion.PunchRight ? -1 : 1;
}

public sealed class SkillAnimationLibrary : ScriptableObject
{
    public const string ResourcePath = "Combat/SkillAnimations";
    [Serializable] public sealed class Entry
    {
        public SkillMotion motion;
        public AnimationClip clip;
        [Range(.05f,.95f)] public float contact = .45f;
    }
    [SerializeField] private Entry[] _entries;
    public Entry Get(SkillMotion motion) => Array.Find(_entries ?? Array.Empty<Entry>(),entry=>entry.motion==motion);
    public void Configure(Entry[] entries) => _entries=entries;
}
