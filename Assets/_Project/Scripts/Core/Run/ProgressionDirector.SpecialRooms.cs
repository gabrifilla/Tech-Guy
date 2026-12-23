using UnityEngine;

/// <summary>Etapa 5e (14/11/2026): the shop room and the challenge room (<see cref="SpecialRoomPlan"/>).</summary>
public sealed partial class ProgressionDirector
{
    private static readonly Color ShopColor = new Color(1f, .82f, .3f), ChallengeColor = new Color(1f, .45f, .3f), ChallengeWonColor = new Color(.45f, 1f, .6f);
    private int _shopNode = -1, _challengeNode = -1, _shopSpent;
    private ChallengeRule _challengeRule;
    private ShopStand _shopStand;
    private ChallengeHud _challengeHud;
    private bool _challengeBonusPending, _shopGiftInStock;

    public int ManualShopNode => _shopNode;
    public int ManualChallengeNode => _challengeNode;
    public ShopStand ManualShopStand => _shopStand;
    /// <summary>Fragmentos earned in this run and not yet spent in the shop.</summary>
    public int ShopBalance => Mathf.Max(0, _runFragments - _shopSpent);

    private void ApplySpecialRooms(ManualRouteSnapshot route)
    {
        _shopNode = _challengeNode = -1; _shopSpent = 0; _challengeRule = ChallengeRule.None; _challengeBonusPending = false; _shopGiftInStock = false;
        var taken = new System.Collections.Generic.List<int>();
        if (_sereneNode >= 0) taken.Add(_sereneNode);
        var plan = SpecialRoomPlan.Plan(route, taken);
        if (plan.ShopNode >= 0)
        {
            var shop = route.Node(plan.ShopNode);
            shop.ConvertToShop(); _roomPackByNode.Remove(shop.Id); _shopNode = shop.Id; _shopGiftInStock = plan.ShopHasGift;
        }
        if (plan.ChallengeNode >= 0)
        {
            route.Node(plan.ChallengeNode).MarkChallenge(plan.Rule);
            _challengeNode = plan.ChallengeNode; _challengeRule = plan.Rule;
        }
    }

    // ---------------------------------------------------------------- shop

    private void EnterShopRoom(ManualNodeDefinition node)
    {
        var id = ManualSession.Id;
        TryResolveRepair(id, node.Id, false); // no heal: the room is the stand
        ClearShop();
        _shopStand = ShopStand.Spawn(transform, CapsulePosition(node), _player.transform,
            () => ManualSession != null && ManualSession.Id == id && !ManualSession.IsClosed && ManualSession.CurrentNode == node.Id &&
                  _player && !_player.IsDead && !(_manualHolder && _manualHolder.IsGamePaused) && !(_boons && _boons.IsChoosing),
            () => ShopBalance, Buy, () => _shopGiftInStock);
        RunToast.Show("Uma loja. Gaste os Fragmentos desta run ou guarde para o Nexus.", ShopColor, 3.5f);
    }

    private void ClearShop() { if (_shopStand) Destroy(_shopStand.gameObject); _shopStand = null; }

    private string Buy(ShopStand.Item item)
    {
        if (!_player || _player.IsDead || ManualSession == null) return "";
        int price = ShopStand.Price(item);
        if (ShopBalance < price) return "Fragmentos insuficientes (" + ShopBalance + "/" + price + ").";
        switch (item)
        {
            case ShopStand.Item.Heal:
                if (_player.health >= _player.maxHealth - .5f) return "Sua vida já está cheia.";
                if (!Spend(price)) return "Fragmentos insuficientes.";
                _player.Heal(_player.maxHealth * SpecialRoomPlan.ShopHealFraction);
                return "Cura de " + Mathf.RoundToInt(SpecialRoomPlan.ShopHealFraction * 100f) + "%.";
            case ShopStand.Item.Gift:
                if (!_shopGiftInStock) return "Hoje não tem " + Rapport.GiftName + ".";
                if (!Spend(price)) return "Fragmentos insuficientes.";
                _shopGiftInStock = false;
                AwardGift(_shopStand ? _shopStand.transform.position : _player.transform.position);
                return "Você comprou um " + Rapport.GiftName + ". Entregue no Nexus.";
            default:
                if (!_boons || !Spend(price)) return "Fragmentos insuficientes.";
                _boons.AddManualReroll();
                return "+1 nova rolagem para a próxima recompensa.";
        }
    }

    private bool Spend(int price)
    {
        if (ShopBalance < price) return false;
        FlushRunFragments();
        _metaProgress ??= MetaProgressStore.CreateDefault();
        if (!_metaProgress.TrySpendRunFragments(price, ManualSession.Id.ToString())) return false;
        _shopSpent += price;
        if (_fragmentsCounter) _fragmentsCounter.Set(ShopBalance);
        return true;
    }

    // ---------------------------------------------------------------- challenge

    private void BeginChallenge(ManualNodeDefinition node)
    {
        EndChallengeHud();
        if (node == null || !node.IsChallenge || node.Id != _challengeNode) return;
        _challengeHud = new GameObject("Desafio").AddComponent<ChallengeHud>();
        _challengeHud.transform.SetParent(transform, false);
        _challengeHud.Begin(node.Challenge, _player, node.Spawns.Count);
        foreach (var actor in _manualActors) if (actor) actor.DamageReceived += OnChallengeEnemyDamaged;
        RunToast.Show("DESAFIO: " + _challengeHud.RuleText + ".", ChallengeColor, 3.5f);
    }

    private void OnChallengeEnemyDamaged(Actor enemy, float amount)
    {
        if (!_challengeHud || _challengeHud.Rule != ChallengeRule.SkillsOnly || !_player) return;
        if (EnvironmentDamage.IsBeingReported(enemy)) return;
        var context = _player.CurrentGauntletImpactContext;
        if (context != null && context.Slot == GauntletActionSlot.Basic) _challengeHud.Fail("um soco básico acertou");
    }

    private void ChallengeEncounterWon(int nodeId)
    {
        if (!_challengeHud || nodeId != _challengeNode) return;
        foreach (var actor in _manualActors) if (actor) actor.DamageReceived -= OnChallengeEnemyDamaged;
        bool won = _challengeHud.Finish();
        if (won) { _challengeBonusPending = true; RunToast.Show("DESAFIO CUMPRIDO! Depois da recompensa vem uma transformação extra.", ChallengeWonColor, 3.5f); }
        else RunToast.Show("Desafio perdido. Desta vez, só a recompensa normal.", ChallengeColor, 3f);
        Destroy(_challengeHud.gameObject, 2.5f); _challengeHud = null;
    }

    /// <summary>After the room's own reward: the challenge's extra transformation.</summary>
    private void TryGrantChallengeBonus()
    {
        if (!_challengeBonusPending || ManualSession == null || ManualSession.Phase == RunPhase.RewardPending || !_boons) return;
        _challengeBonusPending = false;
        int seed = unchecked((int)SeedDerivation.SplitMix64((ManualSession.Route.RewardSeed ?? 0UL) ^ SpecialRoomPlan.Stream ^ 0xB0_0505UL));
        _boons.OfferBonusChoice(RunRewardKind.Mutation, 3, seed);
    }

    private void EndChallengeHud()
    {
        if (_challengeHud) Destroy(_challengeHud.gameObject);
        _challengeHud = null;
    }

    private void EndSpecialRooms() { ClearShop(); EndChallengeHud(); _challengeBonusPending = false; }
}

/// <summary>Etapa 5e: the challenge rule on screen, and its bookkeeping (time, hits taken, failure).</summary>
public sealed class ChallengeHud : MonoBehaviour
{
    private PlayerActor _player;
    private float _started, _lastCountedHit = float.NegativeInfinity;
    private static readonly Color BurstColor = new Color(.45f, .9f, 1f);
    private GUIStyle _style;
    public ChallengeRule Rule { get; private set; }
    /// <summary>Limits of this room, fixed when the fight starts.</summary>
    public int MaxHits { get; private set; }
    public float TimeLimit { get; private set; }
    public string RuleText { get; private set; } = "";
    /// <summary>Counted hits: a burst (<see cref="SpecialRoomPlan.UntouchedBurstSeconds"/>) counts once.</summary>
    public int HitsTaken { get; private set; }
    public bool InHitBurst => SpecialRoomPlan.InHitBurst(_lastCountedHit, Time.time);
    public bool Failed { get; private set; }
    public string FailReason { get; private set; } = "";
    public float Elapsed => Time.time - _started;

    public void Begin(ChallengeRule rule, PlayerActor player, int enemies)
    {
        Rule = rule; _player = player; _started = Time.time;
        MaxHits = SpecialRoomPlan.UntouchedMaxHits(enemies); TimeLimit = SpecialRoomPlan.TimedSeconds(enemies);
        RuleText = SpecialRoomPlan.RuleText(rule, enemies);
        if (_player) _player.DamageReceived += OnPlayerHit;
    }

    private void OnPlayerHit(Actor player, float amount)
    {
        if (amount <= 0f || EnvironmentDamage.IsBeingReported(player)) return; // the scenery is not an enemy's hit
        if (InHitBurst) return; // ignored hits do not renew the window
        _lastCountedHit = Time.time;
        HitsTaken++;
        if (Rule == ChallengeRule.Untouched && HitsTaken > MaxHits) Fail("golpes demais");
    }

    public void Fail(string reason) { if (Failed) return; Failed = true; FailReason = reason; }

    /// <summary>Ends the challenge; true when it was met.</summary>
    public bool Finish()
    {
        if (Rule == ChallengeRule.Timed && Elapsed > TimeLimit) Fail("tempo esgotado");
        if (_player) _player.DamageReceived -= OnPlayerHit;
        enabled = false;
        return !Failed;
    }

    private void Update() { if (Rule == ChallengeRule.Timed && Elapsed > TimeLimit) Fail("tempo esgotado"); }

    private void OnDestroy() { if (_player) _player.DamageReceived -= OnPlayerHit; }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !enabled) return;
        _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        _style.fontSize = Mathf.RoundToInt(Screen.height / 34f);
        bool burst = !Failed && Rule == ChallengeRule.Untouched && InHitBurst;
        string status = Failed ? "PERDIDO · " + FailReason :
            Rule == ChallengeRule.Timed ? Mathf.CeilToInt(Mathf.Max(0f, TimeLimit - Elapsed)) + " s" :
            Rule == ChallengeRule.Untouched ? (MaxHits - HitsTaken) + " golpes restantes" + (burst ? " · rajada não conta" : "") : "sem socos básicos";
        _style.normal.textColor = Failed ? new Color(1f, .4f, .35f) : burst ? BurstColor : new Color(1f, .82f, .3f);
        GUI.Label(new Rect(0, Screen.height * .1f, Screen.width, Screen.height * .05f),
            "DESAFIO · " + RuleText + " · " + status, _style);
    }
}
