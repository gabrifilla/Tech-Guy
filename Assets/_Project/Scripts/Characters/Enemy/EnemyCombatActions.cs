using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Body-driven attacks. Animation contact, travel and damage share the same clock.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Actor))]
public sealed class EnemyCombatActions : MonoBehaviour
{
    [SerializeField] private SkillAnimationLibrary _motions;
    private readonly EnemyAttackExecution _warning = new EnemyAttackExecution();
    private Actor _owner;
    private NavMeshAgent _agent;
    private SkillAnimationPlayer _animation;
    private Animator _animator;
    private CombatGroundRing _wave;
    private GameObject _bolt;
    private Material _boltMaterial;
    private int _version;
    private CombatReactionController _reaction;
    private long _reactionExecution;
    private bool _busy, _agentRotation;
    private static readonly Color Warm = new Color(1f,.55f,.16f);
    private static readonly Color Frost = new Color(.25f,.85f,1f);
    public bool IsWindingUp => _warning.IsWindingUp;
    internal bool HasAttackPresentation => _busy;
    public bool Completed { get; private set; }
    /// <summary>True when the last dash attack gave up at once because geometry left no room to travel (14/11/2026).</summary>
    public bool LastAttackBlocked { get; private set; }
    public EnemyAttackKind CurrentKind { get; private set; }
    public int ResolvedImpacts { get; private set; }
    public Vector3 AttackCenter { get; private set; }
    public float AttackRadius { get; private set; }
    public string AttackName => CurrentKind switch
    {
        EnemyAttackKind.Charge => "Investida",
        EnemyAttackKind.DoublePunch => "Um-dois",
        EnemyAttackKind.HeavySlam => "Pancada pesada",
        EnemyAttackKind.FrostBolt => "Estilhaço de gelo",
        EnemyAttackKind.Shockwave => "Onda do núcleo",
        EnemyAttackKind.AimedShot => "Tiro certeiro",
        EnemyAttackKind.SpreadShot => "Rajada em leque",
        EnemyAttackKind.SniperShot => "Tiro de precisão",
        EnemyAttackKind.LobShot => "Bomba em arco",
        EnemyAttackKind.HookLine => "Gancho",
        EnemyAttackKind.HazardPlace => "Zona de perigo",
        EnemyAttackKind.ChainThrust => "Estocada de corrente",
        EnemyAttackKind.ChainSweep => "Chicotada",
        EnemyAttackKind.BurstShot => "Rajada de laser",
        EnemyAttackKind.Lunge => "Investida curta",
        _ => "Soco"
    };

    private void Awake()
    {
        _owner = GetComponent<Actor>(); _agent = GetComponent<NavMeshAgent>();
        _reaction = GetComponent<CombatReactionController>();
        _animator = GetComponent<Animator>();
        _animation = GetComponent<SkillAnimationPlayer>() ?? gameObject.AddComponent<SkillAnimationPlayer>();
        if (_motions) _animation.Configure(_motions);
    }
    public void ConfigureAnimations(SkillAnimationLibrary library)
    { _motions=library; if(_animation) _animation.Configure(library); }

    private void LateUpdate()
    {
        // The executor already selected this sample. Preserve it after AnimatorController
        // evaluation without advancing the attack, selecting a new pose or emitting a hit.
        // Cancel/complete release the graph and ownership before this render boundary.
        if (_busy && _animation) _animation.ReapplyPose();
    }

    /// <summary>
    /// Executes a telegraphed attack of <paramref name="kind"/> against <paramref name="target"/>.
    /// </summary>
    /// <param name="meleeWindupOverride">
    /// Optional per-archetype telegraph duration (seconds) for the melee <see cref="EnemyAttackKind.Punch"/>/
    /// <see cref="EnemyAttackKind.DoublePunch"/> beat, letting the caller make the Punch windup
    /// archetype-scoped (Rush &lt; Grunt, R3.4/R4.3). A non-positive value (the default) keeps each
    /// attack's own authored windup, so existing callers behave identically. Heavy's slam/ground-pound
    /// and Charger's charge own their own telegraph timing and ignore this override.
    /// </param>
    public IEnumerator Perform(EnemyAttackKind kind, Actor target, float damage, Func<bool> canAttack, bool boss = false, float meleeWindupOverride = -1f)
    {
        Cancel();
        int version = _version;
        CurrentKind = kind; _busy = true; Completed = false; LastAttackBlocked = false;
        int impactsBefore=ResolvedImpacts;
        if (_agent) { _agentRotation = _agent.updateRotation; _agent.updateRotation = false; }
        Func<bool> valid = () => version == _version && isActiveAndEnabled && _owner && !_owner.IsDead &&
            target && !target.IsDead && target.isActiveAndEnabled && canAttack();
        if (!valid()) { Cancel(); yield break; }
        long reactionExecution = --_reactionExecution;
        if (!_reaction) _reaction = GetComponent<CombatReactionController>();
        if (_reaction) _reaction.BeginOffensiveAction(reactionExecution);
        switch (kind)
        {
            case EnemyAttackKind.Charge: yield return Charge(target,damage,valid,boss); break;
            case EnemyAttackKind.FrostBolt: yield return Bolt(target,damage,valid); break;
            case EnemyAttackKind.Shockwave: yield return Shockwave(target,damage,valid); break;
            case EnemyAttackKind.AimedShot: yield return AimedShot(target,damage,valid); break;
            case EnemyAttackKind.SpreadShot: yield return SpreadShot(target,damage,valid); break;
            case EnemyAttackKind.SniperShot: yield return SniperShot(target,damage,valid); break;
            case EnemyAttackKind.LobShot: yield return LobShot(target,damage,valid); break;
            case EnemyAttackKind.HookLine: yield return HookLine(target,damage,valid); break;
            case EnemyAttackKind.HazardPlace: yield return HazardPlace(target,valid); break;
            case EnemyAttackKind.ChainThrust: yield return ChainStrike(target,damage,valid,sweep:false); break;
            case EnemyAttackKind.ChainSweep: yield return ChainStrike(target,damage,valid,sweep:true); break;
            case EnemyAttackKind.BurstShot: yield return BurstShot(target,damage,valid); break;
            case EnemyAttackKind.Lunge: yield return Lunge(target,damage,valid); break;
            default:
                int punches = kind == EnemyAttackKind.DoublePunch ? 2 : 1;
                for (int i=0; i<punches && valid(); i++)
                {
                    bool heavy = kind == EnemyAttackKind.HeavySlam;
                    // Punch/DoublePunch windup: use the archetype override when supplied (Rush < Grunt,
                    // R3.4/R4.3), otherwise the authored default (.7s lead jab, .5s follow-up). Heavy's
                    // slam keeps its own long windup and ignores the override. The EnemyAttackExecution
                    // 0.25s floor still applies, so a too-small override can never go below the global min.
                    float punchWindup = i==0 ? .7f : .5f;
                    if (!heavy && meleeWindupOverride > 0f)
                        punchWindup = i==1 ? meleeWindupOverride * (.5f/.7f) : meleeWindupOverride;
                    yield return Melee(target,damage*(punches==2 ? .65f : heavy ? 1.25f : 1f), valid,
                        heavy ? SkillMotion.Slam : i==1 ? SkillMotion.PunchLeft : SkillMotion.PunchRight,
                        heavy ? (boss ? 1.15f : .95f) : punchWindup, boss, heavy);
                }
                break;
        }
        if (version != _version) yield break;
        Completed = valid() && ResolvedImpacts>impactsBefore;
        _animation.Release();
        if (_agent) _agent.updateRotation = _agentRotation;
        _busy = false;
        if (_reaction) _reaction.EndOffensiveAction(reactionExecution);
        ClearEffects();
    }

    private Vector3 Face(Actor target)
    {
        Vector3 forward = target.transform.position-transform.position; forward.y=0;
        forward = forward.sqrMagnitude>.001f ? forward.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(forward);
        return forward;
    }

    private IEnumerator Melee(Actor target,float damage,Func<bool> valid,SkillMotion motion,float windup,bool boss,bool heavy)
    {
        if (!valid()) yield break;
        Vector3 forward = Face(target), origin = transform.position;
        float size = Mathf.Clamp(transform.lossyScale.y,.5f,2f);
        float reach = 1.6f*size+.4f;
        var area = heavy
            ? new EnemyAttackArea(EnemyAttackShape.Circle,origin+forward*reach*.65f,forward,.95f*size+.3f)
            : new EnemyAttackArea(EnemyAttackShape.Cone,origin,forward,reach,angle:75);
        AttackCenter=area.Center; AttackRadius=area.Reach;
        yield return _warning.Execute(new[]{area},target,windup,damage,Warm,valid,
            () =>
            {
                _animation.Contact(motion); ResolvedImpacts++;
                if (heavy)
                {
                    _wave=CombatGroundRing.Create(null,"Ground impact",NoirPalette.Plain(Warm));
                    _wave.Draw(area.Center,area.Reach,.18f);
                }
                else GauntletImpactVfx.Spawn(origin,forward,reach,1,NoirPalette.Plain(Warm),false,false,motion.Side());
            }, t=>_animation.Strike(motion,t*windup,0,windup,windup+.5f), showWarning:heavy, impactHold:0, attacker:transform);
        if (!_warning.Completed || !valid()) yield break;
        yield return Recover(motion,windup,heavy ? .85f : .3f,valid);
        if (_wave) { Destroy(_wave.gameObject); _wave=null; }
    }

    private IEnumerator Recover(SkillMotion motion,float contact,float duration,Func<bool> valid)
    {
        for(float elapsed=0;elapsed<duration && valid();elapsed+=Time.deltaTime)
        {
            _animation.Strike(motion,contact+elapsed,0,contact,contact+duration);
            yield return null;
        }
    }

    private IEnumerator Charge(Actor target,float damage,Func<bool> valid,bool boss)
    {
        if (!_agent || !_agent.enabled || !_agent.isOnNavMesh) yield break;
        Vector3 origin=transform.position, forward=Face(target);
        float distance=Mathf.Clamp(Vector3.Distance(origin,target.transform.position)+1f,2f,boss?10f:7.5f); // 7.5: Charger band 6.5 m
        Vector3 end=origin+forward*distance;
        if (_agent.Raycast(end,out NavMeshHit edge)) end=edge.position;
        distance=Vector3.Distance(origin,end);
        if(distance<.5f) { LastAttackBlocked=true; yield break; }
        float radius=boss ? 1.15f : .65f;
        var lane=new EnemyAttackArea(EnemyAttackShape.Lane,origin-forward*radius,forward,distance+radius*2,radius*2);
        AttackCenter=origin; AttackRadius=distance;
        float windup=boss ? 1.15f : .85f;
        yield return _warning.Execute(new[]{lane},target,windup,0,Warm,valid,
            animateWindup:t=>_animation.Strike(SkillMotion.PunchRight,t*.25f,0,1,1.5f),impactHold:0);
        if(!_warning.Completed || !valid()) yield break;
        bool hit=false;
        float travelled=0, speed=boss ? 9f : 10f;
        _animation.Release();
        if(_animator && _animator.HasState(0,Animator.StringToHash("Walk"))) _animator.Play("Walk");
        ResolvedImpacts++;
        while(travelled<distance && valid())
        {
            if(Time.deltaTime<=0) { yield return null; continue; }
            float step=Mathf.Min(speed*Time.deltaTime,distance-travelled);
            Vector3 start=_agent.nextPosition;
            float allowed=ClipTravel(start+Vector3.up*.8f,forward,step,.35f);
            _agent.Move(forward*allowed);
            Vector3 finish=_agent.nextPosition;
            if(!hit && SegmentContains(target.transform.position,start,finish,radius))
            { target.TakeDamageFrom(damage,start); hit=true; }
            travelled+=Vector3.Distance(start,finish);
            // No progress ends the dash. The old guard ignored steps under 1 mm, and the NavMeshAgent does not move that
            // little: the last sliver of a dash looped forever and froze the enemy in place (playtest 14/11/2026).
            if(allowed+.001f<step || Vector3.Distance(start,finish)<.001f) break;
            yield return null;
        }
        // The attacker visibly commits to the endpoint, leaving a punish window after a miss.
        // On a miss or a geometry-obstructed dash (both leave hit == false), the Charger enters a
        // longer recovery of at least 1.0s during which it starts no new attack (R6.5/R6.6). A dash
        // that connected keeps the shorter recovery so a landed charge is not over-punished.
        if(!valid()) yield break;
        _animation.Contact(SkillMotion.PunchRight);
        float recovery = hit ? (boss ? 1f : .8f) : Mathf.Max(1f, boss ? 1f : .8f);
        yield return Recover(SkillMotion.PunchRight,.5f,recovery,valid);
    }

    private IEnumerator Bolt(Actor target,float damage,Func<bool> valid)
    {
        Vector3 forward=Face(target);
        _bolt=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        _bolt.name="Enemy frost projectile";
        var collider=_bolt.GetComponent<Collider>(); collider.enabled=false; Destroy(collider);
        _boltMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        _boltMaterial.SetColor("_BaseColor",NoirPalette.Danger(Frost));
        _bolt.GetComponent<Renderer>().sharedMaterial=_boltMaterial;
        var trail=_bolt.AddComponent<TrailRenderer>(); trail.sharedMaterial=_boltMaterial;
        trail.time=.12f; trail.startWidth=.2f; trail.endWidth=0;
        trail.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        AttackCenter=transform.position; AttackRadius=0;
        yield return _warning.Execute(Array.Empty<EnemyAttackArea>(),target,.95f,0,Frost,valid,
            animateWindup:t=>
            {
                _animation.Strike(SkillMotion.PunchRight,t*.95f,0,.95f,1.3f);
                Transform hand=_animator && _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
                _bolt.transform.position=hand ? hand.position :
                    transform.position+forward*.65f+Vector3.up*(1.1f*Mathf.Clamp(transform.lossyScale.y,.5f,2f));
                _bolt.transform.localScale=Vector3.one*Mathf.Lerp(.08f,.4f,t);
            },showWarning:false,impactHold:0);
        if(!_warning.Completed || !valid()) yield break;
        _animation.Contact(SkillMotion.PunchRight); ResolvedImpacts++;
        for(float travelled=0;travelled<12 && valid();)
        {
            if(Time.deltaTime<=0) { yield return null; continue; }
            float step=Mathf.Min(8f*Time.deltaTime,12-travelled);
            Vector3 start=_bolt.transform.position;
            float allowed=ClipTravel(start,forward,step,.2f);
            Vector3 finish=start+forward*allowed;
            _bolt.transform.position=finish;
            if(SegmentContains(target.transform.position,start,finish,.5f))
            { target.TakeDamageFrom(damage,transform.position); break; }
            travelled+=allowed;
            if(allowed+.001f<step) break;
            yield return null;
        }
        if(_bolt && valid())
        {
            _wave=CombatGroundRing.Create(null,"Frost shatter",NoirPalette.Plain(Frost));
            Vector3 point=_bolt.transform.position; point.y=transform.position.y;
            _wave.Draw(point,.45f,.12f);
            _bolt.SetActive(false);
            yield return Recover(SkillMotion.PunchRight,.95f,.45f,valid);
        }
    }

    private IEnumerator Shockwave(Actor target,float damage,Func<bool> valid)
    {
        Vector3 forward=Face(target), center=transform.position+forward*1.8f;
        AttackCenter=center; AttackRadius=2;
        var area=new EnemyAttackArea(EnemyAttackShape.Circle,center,forward,2);
        yield return _warning.Execute(new[]{area},target,1.3f,0,Warm,valid,
            ()=>_animation.Contact(SkillMotion.Slam),
            t=>_animation.Strike(SkillMotion.Slam,t*1.3f,0,1.3f,2),impactHold:0);
        if(!_warning.Completed || !valid()) yield break;
        _wave=CombatGroundRing.Create(null,"Expanding core shockwave",NoirPalette.Danger(Warm));
        ResolvedImpacts++;
        bool hit=false;
        float radius=0;
        while(radius<10 && valid())
        {
            if(Time.deltaTime<=0) { yield return null; continue; }
            float next=Mathf.Min(10,radius+6f*Time.deltaTime);
            _wave.Draw(center,next,.3f);
            if(!hit && WaveContains(target.transform.position,center,radius,next,.3f))
            { target.TakeDamageFrom(damage,transform.position); hit=true; }
            radius=next;
            yield return null;
        }
        yield return Recover(SkillMotion.Slam,1.3f,.65f,valid);
    }

    // Straight-shot tuning shared by the ranged archetypes. Kept local so no per-shot asset is authored;
    // per-archetype range/damage/interval differences come through EnemyProfile and the Perform damage arg.
    private const float ShotColorR = 1f, ShotColorG = .35f, ShotColorB = .2f;
    private static readonly Color ShotColor = new Color(ShotColorR,ShotColorG,ShotColorB);
    private const float StraightShotSpeed = 16f;
    private const float StraightShotRadius = .35f;
    private const float ShooterShotRange = 18f;
    private const float SpreadShotRange = 14f;
    private const float SniperShotRange = 26f;
    private const int SpreadShotCount = 5;      // >=3 (R8.2)
    // Threat pass (11/11/2026): 0.25 s with no visible warning read as unfair; shots now telegraph their path.
    private const float StraightShotWindup = .8f;   // .6 still read as too fast in the 11/11/2026 playtest
    private const float ShotWarningWidth = 1f;      // visual width of the aim line (the projectile radius is unchanged)
    private const float SpreadConeDegrees = 40f; // fixed forward cone, locked at telegraph start (R8.3)

    // Bomber lob tuning (R10). The arced EnemyProjectile owns the ground telegraph + single land check;
    // these only shape the arc's reach and the impact area. Per-archetype damage comes through Perform.
    private const float LobShotRange = 20f;          // max horizontal reach of the lob
    private const float LobShotSpeed = 10f;          // horizontal travel speed feeding the arc duration
    private const float LobShotRadius = .35f;        // projectile body overlap radius (unused on land, kept for Spawn)
    private const float LobShotImpactRadius = 2f;    // ground-area impact radius (R10.2/R10.3)
    private const float LobShotWindup = .6f;         // aim before the projectile leaves the hand (was .35, threat pass 11/11/2026)

    // Hooker redo (Etapa 2, 11/11/2026): the hook is a visible projectile (short aim cue, then a fast
    // hook head trailing a chain). It connects only where the head actually is, so stepping off its line or
    // dashing through it (damage immunity) dodges it. A connect yanks the player quickly to the Hooker via
    // the player-side bounded pull (IExternalPullTarget.BeginExternalPull, still capped at 1.5 s).
    internal const float HookLineWindup = .4f;       // short throw wind-up; the flying head is the main warning
    internal const float HookAimCueLength = 3f;      // short arrow showing the throw direction (was a 12 m lane)
    internal const float HookProjectileSpeed = 22f;  // 12 m in ~0.55 s
    internal const float HookHitRadius = .55f;       // hook head + player body
    internal const float HookPullSpeed = 20f;        // pull duration = distance / speed, clamped below
    internal const float HookPullMinDuration = .15f, HookPullMaxDuration = .6f;
    private const float HookRetractSpeed = 30f;
    private static readonly Color HookColor = new Color(.7f,.35f,1f);

    // Chain strikes used while the hook recharges (damage, no pull).
    internal const float ChainThrustReach = HookerCadence.ThrustRange, ChainThrustWidth = 1.2f, ChainThrustWindup = .45f;
    internal const float ChainSweepReach = HookerCadence.SweepRange + .5f, ChainSweepAngle = 100f, ChainSweepWindup = .5f;
    private GameObject _chain, _hookHead;
    private LineRenderer _chainLine;
    private Material _chainMaterial;

    // Hazard_Caster placement tuning (R11). The concrete HazardZone.Activate is driven by
    // HazardCasterBehavior (task 8.3); this case only owns the >=0.25s placement telegraph (R11.3).
    private const float HazardPlaceWindup = .6f;     // placement telegraph (was .25, threat pass 11/11/2026; R11.3 asks >=0.25)
    private const float HazardPlaceRadius = 2.5f;    // telegraph footprint hint; the zone owns its real radius
    private static readonly Color HazardColor = new Color(1f,.5f,.15f);

    /// <summary>
    /// Shooter (R7): telegraph >=0.25s then fire a SINGLE straight <see cref="EnemyProjectile"/> toward
    /// the target. The shot cancels without firing if the enemy is control-locked (via <paramref name="valid"/>)
    /// or if line of sight to the target is broken during the windup — LoS is folded into the windup
    /// predicate per the design note ("add LoS to the predicate"). Requirements: 7.2, 7.4, 7.6.
    /// </summary>
    private IEnumerator AimedShot(Actor target,float damage,Func<bool> valid)
    {
        Vector3 forward=Face(target);
        Vector3 origin=MuzzleOrigin(forward);
        AttackCenter=origin; AttackRadius=0;
        // LoS-aware windup predicate: control lock is already inside valid(); add the sight check so a
        // broken line of sight cancels the shot mid-windup without firing (R7.6).
        Func<bool> canFire=()=>valid() && HasLineOfSight(target);
        // Visible aim line, locked at telegraph start: the shot goes where the warning showed, so a side-step dodges it.
        var line=new EnemyAttackArea(EnemyAttackShape.Lane,origin,forward,ShooterShotRange,ShotWarningWidth);
        yield return _warning.Execute(new[]{line},target,StraightShotWindup,0,ShotColor,canFire,
            animateWindup:t=>_animation.Strike(SkillMotion.PunchRight,t*StraightShotWindup,0,StraightShotWindup,.6f),
            showWarning:true,impactHold:0);
        if(!_warning.Completed || !canFire()) yield break;
        _animation.Contact(SkillMotion.PunchRight); ResolvedImpacts++;
        // Single straight projectile along the telegraphed line; travels over frames and hits at most once.
        EnemyProjectile.Spawn(origin,forward,_owner,target,damage,StraightShotSpeed,
            ShooterShotRange,StraightShotRadius,EnemyProjectile.PathKind.Straight,ShotColor,lockDirection:true);
        yield return Recover(SkillMotion.PunchRight,.25f,.3f,valid);
    }

    /// <summary>
    /// Spread_Shooter (R8): telegraph >=0.25s, orient the cone center toward the target AT telegraph start
    /// and lock it, then fire <see cref="SpreadShotCount"/> (>=3) straight projectiles at EQUAL angular
    /// spacing across a fixed forward cone. The volley cancels on control lock during the windup, emitting
    /// nothing. Requirements: 8.2, 8.3, 8.4, 8.5.
    /// </summary>
    private IEnumerator SpreadShot(Actor target,float damage,Func<bool> valid)
    {
        // Cone center locked toward the target's position at telegraph start and held fixed (R8.3).
        Vector3 center=Face(target);
        Vector3 origin=MuzzleOrigin(center);
        AttackCenter=origin; AttackRadius=0;
        var cone=new EnemyAttackArea(EnemyAttackShape.Cone,origin,center,SpreadShotRange,angle:SpreadConeDegrees);
        yield return _warning.Execute(new[]{cone},target,StraightShotWindup,0,ShotColor,valid,
            animateWindup:t=>_animation.Strike(SkillMotion.PunchRight,t*StraightShotWindup,0,StraightShotWindup,.6f),
            showWarning:true,impactHold:0);
        if(!_warning.Completed || !valid()) yield break;
        _animation.Contact(SkillMotion.PunchRight); ResolvedImpacts++;
        // Equal angular spacing across the fixed cone: N shots span [-half, +half] in even steps.
        Vector3 muzzle=MuzzleOrigin(center);
        for(int i=0;i<SpreadShotCount;i++)
        {
            float fraction=SpreadShotCount>1 ? i/(float)(SpreadShotCount-1) : .5f;
            float angle=Mathf.Lerp(-SpreadConeDegrees*.5f,SpreadConeDegrees*.5f,fraction);
            Vector3 direction=Quaternion.AngleAxis(angle,Vector3.up)*center;
            EnemyProjectile.Spawn(muzzle,direction,_owner,target,damage,StraightShotSpeed,
                SpreadShotRange,StraightShotRadius,EnemyProjectile.PathKind.Straight,ShotColor);
        }
        yield return Recover(SkillMotion.PunchRight,.25f,.3f,valid);
    }

    /// <summary>
    /// Sniper (R9): aim-line telegraph >=1.0s that INTENSIFIES toward impact (reusing the
    /// <see cref="EnemyAttackExecution"/> color-lerp-to-white pattern via the outline warning), then fires
    /// a single straight projectile along the aim line committed when the warning becomes visible, applying damage at most once
    /// (the projectile hits once and is destroyed). Cancels on control lock or LoS break during the windup.
    /// Requirements: 9.3, 9.5, 9.6.
    /// </summary>
    private IEnumerator SniperShot(Actor target,float damage,Func<bool> valid)
    {
        Vector3 forward=Face(target);
        Vector3 origin=MuzzleOrigin(forward);
        AttackCenter=origin; AttackRadius=0;
        // Aim-line telegraph: a lane the length of the firing range so the intensifying line reads as the
        // shot's path. EnemyAttackExecution lerps its color toward white across the windup (R9.3 intensify).
        var line=new EnemyAttackArea(EnemyAttackShape.Lane,origin,forward,SniperShotRange,StraightShotRadius*2);
        Func<bool> canFire=()=>valid() && HasLineOfSight(target);
        // damage=0 here: the aim line is a warning only; the actual hit is resolved by the projectile so
        // damage is applied at most once (R9.5), never twice (once by the beat and once by the projectile).
        yield return _warning.Execute(new[]{line},target,1f,0,Frost,canFire,
            animateWindup:t=>_animation.Strike(SkillMotion.PunchRight,t*1f,0,1f,1.4f),
            showWarning:true,impactHold:0);
        if(!_warning.Completed || !canFire()) yield break;
        _animation.Contact(SkillMotion.PunchRight); ResolvedImpacts++;
        // The actionable warning is the existing commitment boundary. Reuse both its origin and
        // direction; neither this executor nor projectile setup may silently reacquire the target.
        EnemyProjectile.Spawn(origin,forward,_owner,target,damage,StraightShotSpeed*1.5f,
            SniperShotRange,StraightShotRadius,EnemyProjectile.PathKind.Straight,Frost,lockDirection:true);
        yield return Recover(SkillMotion.PunchRight,1f,.45f,valid);
    }

    /// <summary>
    /// Bomber (R10): a brief aim windup, then launch a single ARCED <see cref="EnemyProjectile"/> toward
    /// the target's ground position. The projectile itself owns the whole area contract: it draws the
    /// ground-area impact telegraph the moment it launches and keeps it visible for the FULL flight,
    /// intensifying it toward its impact look as it approaches (R10.2, R10.4); on landing it performs a
    /// SINGLE area check over the impact radius and applies damage at most once when the target is inside
    /// (R10.3), then removes both itself and the telegraph within the same frame (R10.5). This case
    /// therefore never resolves damage directly — passing <c>damage=0</c> to the beat guarantees the hit
    /// is applied at most once, by the projectile. Requirements: 10.2, 10.3, 10.4, 10.5.
    /// </summary>
    private IEnumerator LobShot(Actor target,float damage,Func<bool> valid)
    {
        Vector3 forward=Face(target);
        Vector3 origin=MuzzleOrigin(forward);
        // Report the intended landing footprint so observers (AI/tests) can read the telegraphed area.
        Vector3 groundPoint=target.transform.position; groundPoint.y=transform.position.y;
        AttackCenter=groundPoint; AttackRadius=LobShotImpactRadius;
        // Brief aim only. The area telegraph belongs to the projectile (full flight), so the windup shows
        // no separate warning ring — damage=0 keeps the beat harmless; the projectile is the sole hit.
        yield return _warning.Execute(Array.Empty<EnemyAttackArea>(),target,LobShotWindup,0,HazardColor,valid,
            animateWindup:t=>_animation.Strike(SkillMotion.Slam,t*LobShotWindup,0,LobShotWindup,LobShotWindup+.6f),
            showWarning:false,impactHold:0);
        if(!_warning.Completed || !valid()) yield break;
        _animation.Contact(SkillMotion.Slam); ResolvedImpacts++;
        // Arced projectile lands on the target's ground position captured at windup end. Its Arced path
        // draws + intensifies the ground-area telegraph for the full flight and resolves the single land
        // hit over LobShotImpactRadius, then tears down projectile + telegraph on land (R10.4/R10.5).
        Vector3 aim=Face(target);
        EnemyProjectile.Spawn(MuzzleOrigin(aim),aim,_owner,target,damage,LobShotSpeed,
            LobShotRange,LobShotRadius,EnemyProjectile.PathKind.Arced,HazardColor,LobShotImpactRadius);
        yield return Recover(SkillMotion.Slam,LobShotWindup,.5f,valid);
    }

    /// <summary>
    /// Hooker hook (Etapa 2): face the target and lock the throw direction, show a short aim cue for
    /// <see cref="HookLineWindup"/>, then throw a visible hook head trailing a chain at
    /// <see cref="HookProjectileSpeed"/> up to <see cref="HookerCadence.HookRange"/>. Static geometry stops the
    /// head. The hook connects only if the head's swept path touches the player while the player is not
    /// damage-immune (a dash through it dodges). A connect yanks the player to the Hooker through
    /// <see cref="IExternalPullTarget.BeginExternalPull"/> in a time proportional to the distance
    /// (<see cref="HookPullMinDuration"/>..<see cref="HookPullMaxDuration"/>); the player-side 2.5 s escape
    /// window and all control-restore guarantees are unchanged. The hook deals no damage.
    /// </summary>
    private IEnumerator HookLine(Actor target,float damage,Func<bool> valid)
    {
        Vector3 forward=Face(target);
        Vector3 origin=MuzzleOrigin(forward);
        Vector3 ground=transform.position;
        var cue=new EnemyAttackArea(EnemyAttackShape.Lane,ground,forward,HookAimCueLength,HookHitRadius*2);
        AttackCenter=origin; AttackRadius=HookerCadence.HookRange;
        yield return _warning.Execute(new[]{cue},target,HookLineWindup,0,HookColor,valid,
            animateWindup:t=>_animation.Strike(SkillMotion.PunchRight,t*HookLineWindup,0,HookLineWindup,HookLineWindup+.5f),
            showWarning:true,impactHold:0);
        if(!_warning.Completed || !valid()) yield break;
        _animation.Contact(SkillMotion.PunchRight); ResolvedImpacts++;
        EnsureChainVisuals(withHead:true);
        Vector3 head=origin;
        _hookHead.transform.position=head;
        bool connected=false;
        for(float travelled=0;travelled<HookerCadence.HookRange && valid();)
        {
            if(Time.deltaTime<=0) { DrawChain(HandPosition(forward),head); yield return null; continue; }
            float step=Mathf.Min(HookProjectileSpeed*Time.deltaTime,HookerCadence.HookRange-travelled);
            float allowed=ClipTravel(head,forward,step,.15f);
            Vector3 next=head+forward*allowed;
            if(!target.IsDamageImmune && SegmentContains(target.transform.position,head,next,HookHitRadius))
            {
                head=target.transform.position+Vector3.up*(origin.y-transform.position.y);
                connected=true;
            }
            else head=next;
            _hookHead.transform.position=head;
            DrawChain(HandPosition(forward),head);
            travelled+=allowed;
            if(connected || allowed+.001f<step) break;
            yield return null;
        }
        if(!valid()) yield break;
        if(connected && target is IExternalPullTarget pullTarget && pullTarget.AcceptsExternalPull)
        {
            float distance=Vector3.Distance(Flat(target.transform.position),Flat(transform.position));
            float duration=Mathf.Clamp((distance-HookPullModel.StopDistance)/HookPullSpeed,HookPullMinDuration,HookPullMaxDuration);
            pullTarget.BeginExternalPull(transform,duration);
            // The chain stays taut on the player for the (bounded) pull.
            for(float elapsed=0;elapsed<HookPullMaxDuration+.1f && valid() && pullTarget.IsBeingPulled;elapsed+=Time.deltaTime)
            {
                Vector3 hand=HandPosition(Face(target));
                head=target.transform.position+Vector3.up*(origin.y-transform.position.y);
                _hookHead.transform.position=head;
                DrawChain(hand,head);
                yield return null;
            }
        }
        // Miss (or a connect the player's escape window refused): the head flies back to the hand.
        while(valid() && _hookHead)
        {
            Vector3 hand=HandPosition(forward);
            if(Time.deltaTime>0) head=Vector3.MoveTowards(head,hand,HookRetractSpeed*Time.deltaTime);
            _hookHead.transform.position=head;
            DrawChain(hand,head);
            if((head-hand).sqrMagnitude<.04f) break;
            yield return null;
        }
        ClearChainVisuals();
        yield return Recover(SkillMotion.PunchRight,HookLineWindup,.3f,valid);
    }

    /// <summary>
    /// Chain strikes the Hooker uses while the hook recharges: a straight thrust (lane) at mid range, or a
    /// sweep (cone) when the player is close. Same warning/damage pipeline as melee; no pull.
    /// </summary>
    private IEnumerator ChainStrike(Actor target,float damage,Func<bool> valid,bool sweep)
    {
        if(!valid()) yield break;
        Vector3 forward=Face(target), origin=transform.position;
        var area=sweep
            ? new EnemyAttackArea(EnemyAttackShape.Cone,origin,forward,ChainSweepReach,angle:ChainSweepAngle)
            : new EnemyAttackArea(EnemyAttackShape.Lane,origin,forward,ChainThrustReach,ChainThrustWidth);
        float windup=sweep ? ChainSweepWindup : ChainThrustWindup;
        SkillMotion motion=sweep ? SkillMotion.PunchLeft : SkillMotion.PunchRight;
        AttackCenter=area.Center; AttackRadius=area.Reach;
        yield return _warning.Execute(new[]{area},target,windup,damage,HookColor,valid,
            ()=>{ _animation.Contact(motion); ResolvedImpacts++; },
            t=>_animation.Strike(motion,t*windup,0,windup,windup+.5f),showWarning:true,impactHold:0,attacker:transform);
        if(!_warning.Completed || !valid()) yield break;
        // Short chain flick so the hit reads as the chain, not a punch.
        EnsureChainVisuals(withHead:false);
        const float flick=.16f;
        for(float elapsed=0;elapsed<flick && valid();elapsed+=Time.deltaTime)
        {
            float t=Mathf.Clamp01(elapsed/flick);
            Vector3 hand=HandPosition(forward);
            Vector3 direction=sweep
                ? Quaternion.AngleAxis(Mathf.Lerp(-ChainSweepAngle*.5f,ChainSweepAngle*.5f,t),Vector3.up)*forward
                : forward;
            float reach=sweep ? ChainSweepReach : ChainThrustReach*Mathf.Sin(t*Mathf.PI);
            DrawChain(hand,hand+direction*reach);
            yield return null;
        }
        ClearChainVisuals();
        yield return Recover(motion,windup,.35f,valid);
    }

    private static Vector3 Flat(Vector3 v) { v.y=0; return v; }

    private Vector3 HandPosition(Vector3 forward)
    {
        Transform hand=_animator && _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        return hand ? hand.position : MuzzleOrigin(forward);
    }

    private void EnsureChainVisuals(bool withHead)
    {
        if(!_chainMaterial)
        {
            _chainMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            _chainMaterial.SetColor("_BaseColor",NoirPalette.Danger(HookColor));
        }
        if(!_chain)
        {
            _chain=new GameObject("Hooker chain");
            _chainLine=_chain.AddComponent<LineRenderer>();
            _chainLine.sharedMaterial=_chainMaterial;
            _chainLine.positionCount=2; _chainLine.useWorldSpace=true;
            _chainLine.startWidth=.09f; _chainLine.endWidth=.07f;
            _chainLine.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        _chain.SetActive(true);
        if(withHead && !_hookHead)
        {
            _hookHead=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _hookHead.name="Hooker hook head";
            var collider=_hookHead.GetComponent<Collider>(); collider.enabled=false; Destroy(collider);
            _hookHead.transform.localScale=Vector3.one*.4f;
            var renderer=_hookHead.GetComponent<Renderer>();
            renderer.sharedMaterial=_chainMaterial;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private void DrawChain(Vector3 from,Vector3 to)
    {
        if(!_chainLine) return;
        _chainLine.SetPosition(0,from); _chainLine.SetPosition(1,to);
    }

    private void ClearChainVisuals()
    {
        if(_hookHead) { _hookHead.SetActive(false); Destroy(_hookHead); _hookHead=null; }
        if(_chain) { _chain.SetActive(false); Destroy(_chain); _chain=null; _chainLine=null; }
        if(_chainMaterial) { Destroy(_chainMaterial); _chainMaterial=null; }
    }

    /// <summary>
    /// Hazard_Caster (R11): show a placement telegraph at the zone position for a windup of at least
    /// 0.25s (R11.3), then complete. This case owns ONLY the pre-activation telegraph; it does not create
    /// or reference a <see cref="HazardZone"/> — <c>HazardCasterBehavior</c> (task 8.3) drives the actual
    /// zone lifecycle and calls <see cref="HazardZone.Activate"/> once this telegraph completes (R11.4),
    /// since the zone variant/prefab is configured on that behavior via serialized fields. Because the
    /// beat carries <c>damage=0</c> the placement itself never damages the player. Requirements: 11.3, 11.4.
    /// </summary>
    private IEnumerator HazardPlace(Actor target,Func<bool> valid)
    {
        Face(target);
        // Placement footprint at the target's ground position; the actual zone radius is owned by the
        // HazardZone the behavior activates. The telegraph is a warning ring shown for the full windup.
        Vector3 zonePoint=target.transform.position; zonePoint.y=transform.position.y;
        var area=new EnemyAttackArea(EnemyAttackShape.Circle,zonePoint,transform.forward,HazardPlaceRadius);
        AttackCenter=zonePoint; AttackRadius=HazardPlaceRadius;
        yield return _warning.Execute(new[]{area},target,HazardPlaceWindup,0,HazardColor,valid,
            animateWindup:t=>_animation.Strike(SkillMotion.Slam,t*HazardPlaceWindup,0,HazardPlaceWindup,HazardPlaceWindup+.4f),
            showWarning:true,impactHold:0);
        if(!_warning.Completed || !valid()) yield break;
        // Telegraph completed: mark the beat so Completed reports true and HazardCasterBehavior can
        // activate its configured HazardZone at zonePoint (R11.4). No damage is applied here.
        _animation.Contact(SkillMotion.Slam); ResolvedImpacts++;
        yield return Recover(SkillMotion.Slam,HazardPlaceWindup,.3f,valid);
    }

    // Shooter "Rajada" placeholder (Etapa 3, 11/11/2026): bursts of short laser bolts, each burst with its own
    // aim-line warning. Shots leave from _tailMuzzle when the modeled tail exists; until then, the normal muzzle.
    [SerializeField, Tooltip("Rajada: ponta da cauda (origem dos tiros). Vazio = boca padrão.")] private Transform _tailMuzzle;
    internal const int RajadaBursts = 2, RajadaShotsPerBurst = 4;
    internal const float RajadaBurstWindup = .45f, RajadaShotGap = .07f, RajadaBurstGap = .3f;
    internal const float RajadaDamageFraction = .35f, RajadaRange = 16f, RajadaSpeed = 24f, RajadaShotRadius = .25f;
    private static readonly Color RajadaColor = new Color(1f, .2f, .45f);

    private Vector3 ShotOrigin(Vector3 forward) => _tailMuzzle ? _tailMuzzle.position : MuzzleOrigin(forward);

    private IEnumerator BurstShot(Actor target,float damage,Func<bool> valid)
    {
        Func<bool> canFire=()=>valid() && HasLineOfSight(target);
        for(int burst=0;burst<RajadaBursts;burst++)
        {
            Vector3 forward=Face(target);
            Vector3 origin=ShotOrigin(forward);
            AttackCenter=origin; AttackRadius=0;
            var line=new EnemyAttackArea(EnemyAttackShape.Lane,origin,forward,RajadaRange,ShotWarningWidth);
            yield return _warning.Execute(new[]{line},target,RajadaBurstWindup,0,RajadaColor,canFire,
                animateWindup:t=>_animation.Strike(SkillMotion.PunchRight,t*RajadaBurstWindup,0,RajadaBurstWindup,.6f),
                showWarning:true,impactHold:0);
            if(!_warning.Completed || !canFire()) yield break;
            _animation.Contact(SkillMotion.PunchRight); ResolvedImpacts++;
            for(int shot=0;shot<RajadaShotsPerBurst && valid();shot++)
            {
                EnemyProjectile.Spawn(ShotOrigin(forward),forward,_owner,target,damage*RajadaDamageFraction,RajadaSpeed,
                    RajadaRange,RajadaShotRadius,EnemyProjectile.PathKind.Straight,RajadaColor,lockDirection:true);
                for(float waited=0;waited<RajadaShotGap && valid();waited+=Time.deltaTime) yield return null;
            }
            if(burst<RajadaBursts-1)
                for(float waited=0;waited<RajadaBurstGap && valid();waited+=Time.deltaTime) yield return null;
            if(!valid()) yield break;
        }
        yield return Recover(SkillMotion.PunchRight,.25f,.35f,valid);
    }

    // Grunt/Rush short lunge (Etapa 3): punishes walking away. Direction and length lock at telegraph start.
    internal const float LungeMinDistance = 2.5f, LungeMaxDistance = 4.5f, LungeOvershoot = 1.5f;
    internal const float LungeWindup = .3f, LungeSpeed = 14f, LungeRadius = .7f, LungeRecovery = .45f;

    private IEnumerator Lunge(Actor target,float damage,Func<bool> valid)
    {
        if (!_agent || !_agent.enabled || !_agent.isOnNavMesh) yield break;
        Vector3 origin=transform.position, forward=Face(target);
        Vector3 toTarget=target.transform.position-origin; toTarget.y=0;
        float distance=Mathf.Clamp(toTarget.magnitude+LungeOvershoot-1f,LungeMinDistance,LungeMaxDistance);
        Vector3 end=origin+forward*distance;
        if(_agent.Raycast(end,out NavMeshHit edge)) end=edge.position;
        distance=Vector3.Distance(origin,end);
        if(distance<.3f) { LastAttackBlocked=true; yield break; }
        var lane=new EnemyAttackArea(EnemyAttackShape.Lane,origin,forward,distance+LungeRadius,LungeRadius*2);
        AttackCenter=origin; AttackRadius=distance;
        yield return _warning.Execute(new[]{lane},target,LungeWindup,0,Warm,valid,
            animateWindup:t=>_animation.Strike(SkillMotion.PunchRight,t*.25f,0,1,1.5f),impactHold:0);
        if(!_warning.Completed || !valid()) yield break;
        bool hit=false;
        float travelled=0;
        ResolvedImpacts++;
        while(travelled<distance && valid())
        {
            if(Time.deltaTime<=0) { yield return null; continue; }
            float step=Mathf.Min(LungeSpeed*Time.deltaTime,distance-travelled);
            Vector3 start=_agent.nextPosition;
            float allowed=ClipTravel(start+Vector3.up*.8f,forward,step,.35f);
            _agent.Move(forward*allowed);
            Vector3 finish=_agent.nextPosition;
            if(!hit && SegmentContains(target.transform.position,start,finish,LungeRadius))
            { target.TakeDamageFrom(damage,start); hit=true; }
            travelled+=Vector3.Distance(start,finish);
            // No progress ends the dash. The old guard ignored steps under 1 mm, and the NavMeshAgent does not move that
            // little: the last sliver of a dash looped forever and froze the enemy in place (playtest 14/11/2026).
            if(allowed+.001f<step || Vector3.Distance(start,finish)<.001f) break;
            yield return null;
        }
        if(!valid()) yield break;
        _animation.Contact(SkillMotion.PunchRight);
        yield return Recover(SkillMotion.PunchRight,.5f,LungeRecovery,valid);
    }

    /// <summary>Muzzle point in front of and slightly above the enemy, so shots clear its own body.</summary>
    private Vector3 MuzzleOrigin(Vector3 forward)
    {
        float size=Mathf.Clamp(transform.lossyScale.y,.5f,2f);
        return transform.position+forward*(.65f*size)+Vector3.up*(1.1f*size);
    }

    /// <summary>
    /// True when nothing static stands between the enemy's muzzle and the target. Actors (including the
    /// target and this enemy) never block sight — only static geometry does — matching the projectile's
    /// clip rule. Used to fold LoS into the Shooter/Sniper windup predicate (R7.6, R9.6).
    /// </summary>
    /// <summary>Public read of <see cref="HasLineOfSight"/> for positioning decisions (no side effects).</summary>
    public bool HasClearShotAt(Actor target) => HasLineOfSight(target);

    private bool HasLineOfSight(Actor target)
    {
        if(!target) return false;
        Vector3 forward=target.transform.position-transform.position; forward.y=0;
        forward = forward.sqrMagnitude>.001f ? forward.normalized : transform.forward;
        Vector3 start=MuzzleOrigin(forward);
        Vector3 eye=target.transform.position+Vector3.up*1f;
        Vector3 delta=eye-start;
        float distance=delta.magnitude;
        if(distance<.01f) return true;
        Vector3 direction=delta/distance;
        foreach(var hit in Physics.RaycastAll(start,direction,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            if(hit.collider.transform.IsChildOf(transform)) continue;
            if(hit.collider.GetComponentInParent<Actor>()) continue; // actors don't block sight
            return false; // static geometry between muzzle and target breaks LoS
        }
        return true;
    }

    private float ClipTravel(Vector3 start,Vector3 direction,float distance,float radius)
    {
        float allowed=distance;
        foreach(var hit in Physics.SphereCastAll(start,radius,direction,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            if(hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<Actor>()) continue;
            allowed=Mathf.Min(allowed,Mathf.Max(0,hit.distance-.02f));
        }
        return allowed;
    }

    public static bool SegmentContains(Vector3 point,Vector3 start,Vector3 end,float radius)
    {
        if(Mathf.Abs(point.y-start.y)>2.5f) return false;
        point.y=start.y=end.y=0;
        Vector3 delta=end-start;
        float t=delta.sqrMagnitude>.00001f ? Mathf.Clamp01(Vector3.Dot(point-start,delta)/delta.sqrMagnitude) : 0;
        return (point-(start+delta*t)).sqrMagnitude<=radius*radius;
    }

    public static bool WaveContains(Vector3 point,Vector3 center,float previous,float current,float width)
    {
        Vector3 delta=point-center;
        if(Mathf.Abs(delta.y)>2.5f) return false;
        delta.y=0;
        return delta.magnitude>=Mathf.Max(0,previous-width) && delta.magnitude<=current+width;
    }

    public void Cancel()
    {
        if (_busy && _reaction) _reaction.CancelOffensiveActionExternally();
        _version++; Completed=false; _warning.Cancel();
        if(_animation) _animation.Release();
        if(_busy && _agent) _agent.updateRotation=_agentRotation;
        _busy=false; ClearEffects();
    }
    private void ClearEffects()
    {
        if(_wave) { _wave.gameObject.SetActive(false); Destroy(_wave.gameObject); _wave=null; }
        if(_bolt) { _bolt.SetActive(false); Destroy(_bolt); _bolt=null; }
        if(_boltMaterial) { Destroy(_boltMaterial); _boltMaterial=null; }
        ClearChainVisuals();
    }
    private void OnDisable() => Cancel();
}
