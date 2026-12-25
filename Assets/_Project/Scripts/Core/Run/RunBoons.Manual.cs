using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class RunBoons
{
    private ManualRoutePolicy _manualRoute;
    private readonly Dictionary<RunWeaponFamily, WeaponRunModifiers> _manualFamilyModifiers = new Dictionary<RunWeaponFamily, WeaponRunModifiers>();
    private RunRewardPolicy _manualRewards;
    private RunRewardTicket _manualTicket;
    private bool _manualAgentWasStopped;
    private readonly RunSelectionReleaseGate _manualSelectionGate = new RunSelectionReleaseGate();
    private RunRewardTicket _reportedRecovery;
    private RunRewardRequest? _dismissedManualReward;
    public bool WantsManualRewardPresentation => _manualTicket != null &&
        _manualTicket.State == RunRewardTicketState.Pending && !IsChoosing &&
        (!_dismissedManualReward.HasValue || !_dismissedManualReward.Value.Equals(_manualTicket.Request));
    public RunRewardTicket ManualTicket => _manualTicket;
    private bool _manualMenuOpen;
    public void SetManualMenuOpen(bool open) => _manualMenuOpen = open;
    public bool BlocksManualOffense => _manualRoute != null && (_manualMenuOpen || _manualRoute.Session.IsClosed || _manualRoute.Session.IsEncounterClosing);
    public bool ManualRecoveryRequired => _manualTicket != null &&
        (_manualTicket.State == RunRewardTicketState.Faulted || _manualTicket.AnnouncedKind == RunRewardKind.Mutation &&
         _manualTicket.Choices.Count == 0 && _manualRoute.Session.MutationAcquisitions == 0);
    public event Action<RunRewardTicket> ManualRewardChosen;
    private bool _manualSessionEnded;
    internal void EndManualSession()
    {
        if (_manualSessionEnded) return;
        _manualSessionEnded = true;
        CloseManualReward();
        if (_player) _player.Stats.RemoveModifiersFrom(this);
        if (_holder) _holder.BindRun(null);
        RewardChosen -= EvaluateSystemBreak;
        ManualRewardChosen = null;
        ClearRunState();
        foreach (var modifiers in _manualFamilyModifiers.Values) modifiers.ClearRunInventory();
        _manualFamilyModifiers.Clear();
        WeaponModifiers?.ClearRunInventory();
        _acquired.Clear(); _choices.Clear(); IsChoosing = false;
        // The player still owns the equipped clone until scene unload. OnDestroy releases its assets.
    }

    public bool BindManualRun(ManualRoutePolicy route)
    {
        if (route == null || _manualRoute != null || IsChoosing || WeaponModifiers == null ||
            !ManualRouteValidator.ValidateLoadout(_weapon, out _)) return false;
        if (!InitializeProtocolInventory() || !Protocols.TryBindFreshSession(route.Session.Id)) return false;
        _manualRoute = route; _manualRewards = new RunRewardPolicy(route);
        _manualFamilyModifiers[WeaponModifiers.Family] = WeaponModifiers;
        return true;
    }

    /// <summary>Fase 1b terminal upgrades for this run: cards per offer and rerolls. Called once after binding.</summary>
    public void ConfigureManualRunUpgrades(int offerCount, int rerolls)
    {
        if (_manualRewards == null) return;
        _manualRewards.OfferCount = Mathf.Clamp(offerCount, 1, 4);
        _manualBaseOfferCount = _manualRewards.OfferCount;
        _manualRewards.RerollsRemaining = Mathf.Max(0, rerolls);
    }

    // Fase 1c: Ico's rapport level gates four Gauntlet boons; the Protetor Bucal artifact adds a card in elite rooms.
    // Defaults keep everything unlocked, so runs that never call ConfigureManualRapport behave as before.
    private int _manualIcoLevel = Rapport.IcoMaxLevel, _manualEliteExtraChoices, _manualBaseOfferCount = 3;

    /// <summary>Fase 1c: rapport level and artifact effects for this run. Called once after binding.</summary>
    public void ConfigureManualRapport(int icoLevel, int eliteExtraChoices)
    {
        _manualIcoLevel = Mathf.Clamp(icoLevel, 1, Rapport.IcoMaxLevel);
        _manualEliteExtraChoices = Mathf.Max(0, eliteExtraChoices);
        if (_manualRewards != null) _manualBaseOfferCount = _manualRewards.OfferCount;
        ApplyPlaytestGolpes();
    }

    // Editor-only menu (empty plan otherwise). It runs here because only a real run configures rapport, so isolated
    // fixtures never receive these cards, and because each card must still be one this run could be offered.
    private void ApplyPlaytestGolpes()
    {
        if (_manualRoute == null || WeaponModifiers == null || WeaponModifiers.Family != RunWeaponFamily.Gauntlet) return;
        var plan = GolpesRunPlaytest.Plan();
        if (plan.Count == 0) return;
        var refused = new List<string>();
        foreach (string id in plan)
        {
            var offer = ManualEligible(RunRewardKind.Mutation).Concat(ManualEligible(RunRewardKind.Technique)).FirstOrDefault(o => o.Id == id);
            if (offer == null || !ApplyOffer(offer, false)) refused.Add(id);
        }
        Debug.Log("Golpes na run: começou com " + GolpesRunPlaytest.Names(plan.Except(refused)) + ".", this);
        if (refused.Count > 0) Debug.LogWarning("Golpes na run: não coube " + GolpesRunPlaytest.Names(refused) + ".", this);
    }

    /// <summary>Eligible offers for this run: the catalog's, minus the boons Ico's rapport has not unlocked yet.</summary>
    private IReadOnlyList<Offer> ManualEligible(RunRewardKind kind, int nodeId = -1)
    {
        var eligible = ManualRewardCatalog.Eligible(kind, WeaponModifiers, _weapon, Protocols, _manualRoute.Session.ProtocolAcquisitions + 1);
        // Etapa 5b: an elite's transformation reward also offers the fusions the run already qualifies for.
        var node = nodeId < 0 ? null : _manualRoute.Session.Route.Node(nodeId);
        if (kind == RunRewardKind.Mutation && node != null && node.Kind == ManualNodeKind.Elite && _manualRoute.Session.MutationAcquisitions > 0)
            eligible = eligible.Concat(ManualRewardCatalog.Eligible(RunRewardKind.Technique, WeaponModifiers, _weapon, Protocols)
                .Where(offer => GauntletFusions.IsFusion(offer.Id))).ToList().AsReadOnly();
        if (_manualIcoLevel >= Rapport.IcoMaxLevel) return eligible;
        return eligible.Where(offer => Rapport.IsBoonUnlocked(offer.Id, _manualIcoLevel)).ToList().AsReadOnly();
    }

    public int ManualRerollsRemaining => _manualRewards?.RerollsRemaining ?? 0;
    public bool CanRerollManual => IsChoosing && _manualTicket != null && _manualTicket.State == RunRewardTicketState.Pending &&
        !_manualTicket.IsAlternative && ManualRerollsRemaining > 0 &&
        _manualTicket.Pool != null && _manualTicket.Pool.Count > _manualTicket.Choices.Count; // nothing to redraw otherwise

    /// <summary>Redraws the open offer (same pool, deterministic). The view refreshes on the new revision.</summary>
    public bool TryRerollManual()
    {
        if (!CanRerollManual || !_manualRewards.TryReroll(_manualTicket.Request, ManualRewardContext())) return false;
        _choices.Clear(); _choices.AddRange(_manualTicket.Choices);
        return true;
    }

    public bool OfferReward(RunRewardRequest request)
    {
        if (_manualRewards == null || !_weapon || !_player || _player.CurrentWeapon != _weapon ||
            WeaponModifiers == null || WeaponModifiers.Family != WeaponRunModifiers.Identify(_weapon) || !ManualRewardContext().CanConfirm) return false;
        var node = _manualRoute.Session.Route.Node(request.NodeId);
        if (node == null || IsChoosing && (_manualTicket == null || !_manualTicket.Request.Equals(request))) return false;
        var ticket = PrepareManualReward(request);
        if (ticket == null) return false;
        _dismissedManualReward = null;
        RewardRoom = request.NodeId;
        _choices.Clear(); _choices.AddRange(ticket.Choices);
        if (!IsChoosing && _agent && _agent.enabled && _agent.isOnNavMesh)
        { _manualAgentWasStopped = _agent.isStopped; _agent.ResetPath(); _agent.isStopped = true; }
        if (TryGetComponent(out CharControlScript inputOwner)) inputOwner.RequireAttackRelease();
        IsChoosing = true;
        if (TryGetComponent(out CharControlScript controls)) controls.CancelCombo();
        return true;
    }

    internal RunRewardTicket PrepareManualReward(RunRewardRequest request)
    {
        if(_manualRewards==null||!_player||_player.IsDead||_player.CurrentWeapon!=_weapon) return null;
        var node=_manualRoute.Session.Route.Node(request.NodeId); if(node==null) return null;
        // Etapa 5b: elites show one more card (four with the default three), plus the artifact's extra, up to four.
        _manualRewards.OfferCount = Mathf.Clamp(_manualBaseOfferCount + (node.Kind == ManualNodeKind.Elite ? 1 + _manualEliteExtraChoices : 0), 1, 4);
        var ticket = _manualRewards.Open(request, new RunActionContext(true),
            ManualInventoryKey(),
            TitanicConductorPlaytestRewards.Prioritize(_manualRoute.Session.Route, node.RewardAt(request.Ordinal),
                ManualEligible(node.RewardAt(request.Ordinal), request.NodeId), Protocols),
            ManualRewardCatalog.Alternatives(node.RewardAt(request.Ordinal), WeaponModifiers, _weapon, Protocols));
        if (ticket == null) return null;
        _manualTicket = ticket;
        if(ManualRecoveryRequired && _reportedRecovery != ticket)
        {
            _reportedRecovery=ticket;
            Debug.LogError("Manual Mutation guarantee unavailable for session " + request.SessionId + ": " + ticket.Diagnostic, this);
        }
        return ticket;
    }

    public void CloseManualReward()
    {
        if (_manualRewards == null || !IsChoosing || _bonusChoosing || _manualTicket?.State == RunRewardTicketState.Committing) return;
        if (_manualTicket != null) _dismissedManualReward = _manualTicket.Request;
        IsChoosing = false; _choices.Clear(); ReleaseManualRewardMovement();
        // The ticket and sealed route remain pending; opening it again preserves the frozen choices.
    }

    // Etapa 5e: a choice outside the room's reward (challenge bonus, shop card). No ticket: applies the card directly.
    private bool _bonusChoosing;
    public bool IsBonusChoice => _bonusChoosing;
    public event Action BonusChosen;

    /// <summary>Opens <paramref name="count"/> cards of <paramref name="kind"/> (a transformation falls back to reforço when
    /// none is left). False when another choice is open or nothing is eligible.</summary>
    public bool OfferBonusChoice(RunRewardKind kind, int count, int seed)
    {
        if (_manualRoute == null || IsChoosing || !_player || _player.IsDead) return false;
        var eligible = ManualEligible(kind).ToList();
        if (eligible.Count == 0 && kind == RunRewardKind.Mutation) eligible = ManualEligible(RunRewardKind.Technique).ToList();
        if (eligible.Count == 0) return false;
        _choices.Clear(); _choices.AddRange(BoonOfferDraw.Draw(eligible, new System.Random(seed), Mathf.Clamp(count, 1, 4)));
        _bonusChoosing = true;
        if (_agent && _agent.enabled && _agent.isOnNavMesh) { _manualAgentWasStopped = _agent.isStopped; _agent.ResetPath(); _agent.isStopped = true; }
        if (TryGetComponent(out CharControlScript controls)) { controls.RequireAttackRelease(); controls.CancelCombo(); }
        IsChoosing = true;
        return true;
    }

    /// <summary>Etapa 5e: one more reroll for the next room reward (bought in the shop).</summary>
    public void AddManualReroll() { if (_manualRewards != null) _manualRewards.RerollsRemaining++; }

    private bool ChooseBonus(int index)
    {
        if (!IsChoosing || !_manualSelectionGate.CanConfirm || index < 0 || index >= _choices.Count) return false;
        var offer = _choices[index];
        if (!ApplyOffer(offer, false)) return false;
        _bonusChoosing = false; IsChoosing = false; _choices.Clear();
        _manualSelectionGate.RequireRelease(Time.frameCount);
        ReleaseManualRewardMovement();
        BonusChosen?.Invoke();
        return true;
    }

    private bool ChooseManual(int index)
    {
        if (_bonusChoosing) return ChooseBonus(index);
        if (!IsChoosing || !_manualSelectionGate.CanConfirm || _manualTicket == null || index < 0 || index >= _choices.Count) return false;
        var ticket = _manualTicket;
        // Refresh/revise a changed inventory before using the old index. A stale click must never select a new card.
        string key = ManualInventoryKey();
        if (key != ticket.InventoryKey)
        { OfferReward(ticket.Request); return false; }
        var offer = _choices[index];
        bool chosen = _manualRewards.TryChoose(ticket.Request, ticket.Revision, offer.Id, ManualRewardContext(),
            () => _player.CurrentWeapon == _weapon && WeaponModifiers.Family == WeaponRunModifiers.Identify(_weapon) &&
                ManualRewardContext().CanConfirm && (ticket.IsAlternative &&
                ManualRewardCatalog.Alternatives(ticket.AnnouncedKind, WeaponModifiers, _weapon, Protocols).Any(o => o.Id == offer.Id) ||
                ManualEligible(ticket.AnnouncedKind, ticket.Request.NodeId).Any(o => o.Id == offer.Id)),
            () =>
            {
                if (offer.Id == RunBoonOfferCatalog.ExhaustedId) { IsChoosing = false; _choices.Clear(); }
                else if (!ApplyOffer(offer, false)) return false;
                if (!ManualRewardContext().CanConfirm) throw new InvalidOperationException("Player state changed while applying reward.");
                _manualSelectionGate.RequireRelease(Time.frameCount);
                return true;
            },
            resolved => { ReleaseManualRewardMovement(); ManualRewardChosen?.Invoke(resolved); });
        if (ticket.State == RunRewardTicketState.Faulted)
        {
            IsChoosing = false; _choices.Clear(); ReleaseManualRewardMovement();
            Debug.LogError("Manual reward commit failed; abort this session rather than retrying: " + ticket.Diagnostic, this);
        }
        return chosen;
    }

    private RunActionContext ManualRewardContext() => new RunActionContext(_player && !_player.IsDead,
        _holder && _holder.IsGamePaused, _player && _player.IsCombatHitStopped, _holder && _holder.IsCasting,
        TryGetComponent(out CharControlScript controls) && (controls.isDashing || controls.dashScript && controls.dashScript.IsDashing(gameObject)));

    private void Update()
    {
        if(_manualRewards==null||_manualSelectionGate.CanConfirm) return;
        var keyboard=Keyboard.current; var mouse=Mouse.current;
        bool held=(keyboard!=null&&(keyboard.digit1Key.isPressed||keyboard.digit2Key.isPressed||keyboard.digit3Key.isPressed||keyboard.enterKey.isPressed))||
            mouse!=null&&mouse.leftButton.isPressed;
        _manualSelectionGate.Observe(Time.frameCount,held);
    }

    private void ReleaseManualRewardMovement()
    {
        if (_agent && _agent.enabled && _agent.isOnNavMesh) _agent.isStopped = _manualAgentWasStopped;
        if (TryGetComponent(out CharControlScript controls)) controls.RequireAttackRelease();
    }

    /// <summary>Preflight before PlayerActor cancels/equips anything. Compatible swaps retain this run's inventory.</summary>
    public bool TryPrepareManualWeapon(WeaponScript requested,out WeaponScript prepared)
    {
        prepared=requested;
        if(_manualRoute==null||_manualRoute.Session.IsClosed||requested==_weapon) return true;
        if(!ManualRouteValidator.ValidateLoadout(requested,out string error))
        { Debug.LogWarning("Manual run rejected weapon change before equip: " + error,this); return false; }
        var copy=Instantiate(requested); _owned.Add(copy);
        copy.abilities=new Ability[requested.abilities.Length];
        for(int i=0;i<copy.abilities.Length;i++)
        { copy.abilities[i]=Instantiate(requested.abilities[i]); _owned.Add(copy.abilities[i]); }
        _manualFamilyModifiers[WeaponModifiers.Family] = WeaponModifiers;
        var family = WeaponRunModifiers.Identify(copy);
        if (!_manualFamilyModifiers.TryGetValue(family, out var modifiers))
        { modifiers = new WeaponRunModifiers(family); _manualFamilyModifiers.Add(family, modifiers); }
        WeaponModifiers = modifiers;
        _weapon=copy; _baseGauntletQ=copy.abilities[0] as BreakerGauntletAbility; _baseGauntletQFocused=false;
        prepared=copy; return true;
    }
}

public sealed partial class RunBoons
{
    private int _fusionCacheRevision = -1, _fusionCacheProtocols = -1;
    private bool _fusionCacheValue;

    /// <summary>Etapa 5b: true when the next reforço reward would lead with a fusion card. Cached per inventory revision.</summary>
    public bool HasEligibleFusion
    {
        get
        {
            if (_manualRoute == null || WeaponModifiers == null || !_weapon) return false;
            int revision = _manualRoute.Session.InventoryRevision, protocols = Protocols?.Revision ?? 0;
            if (revision != _fusionCacheRevision || protocols != _fusionCacheProtocols)
            {
                _fusionCacheRevision = revision; _fusionCacheProtocols = protocols;
                _fusionCacheValue = ManualEligible(RunRewardKind.Technique).Any(offer => GauntletFusions.IsFusion(offer.Id));
            }
            return _fusionCacheValue;
        }
    }

    /// <summary>Etapa 5b: what a door says about the next room's single reward, or null to keep the map label.</summary>
    public string DoorRewardLabel(ManualNodeDefinition node)
    {
        if (node != null && node.IsShop) return "LOJA";
        if (node == null || !node.IsEncounter || node.Kind == ManualNodeKind.Boss || node.IsSerene || node.TotalAcquisitions == 0) return null;
        string challenge = node.IsChallenge ? "DESAFIO " + SpecialRoomPlan.RuleShort(node.Challenge) + " · " : "";
        switch (node.RewardAt(0))
        {
            case RunRewardKind.Mutation: return challenge + (node.Kind == ManualNodeKind.Elite ? "ELITE · TRANSFORMAÇÃO" : "TRANSFORMAÇÃO");
            case RunRewardKind.Technique: return challenge + (HasEligibleFusion ? "FUSÃO" : "REFORÇO");
            default: return null;
        }
    }
}
