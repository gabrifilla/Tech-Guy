using UnityEngine;

/// <summary>Always-readable enemy health and event-driven confirmation of actual damage.</summary>
[RequireComponent(typeof(Actor))]
[DisallowMultipleComponent]
public sealed class EnemyCombatFeedback : MonoBehaviour
{
    [SerializeField] private float _barHeight = 2.5f;
    private Actor _actor;
    private EnemyVariant _variant;
    private CombatReactionController _reaction;
    private Camera _camera;
    private float _damageAt = -10f, _trailingHealth = 1;
    private GUIStyle _label;
    private DamagePopup _recentDamagePopup;
    private ICombatBoss _boss;
    private INoirVisibility _visibility;
    private AcendedorBoss _acendedor;
    private bool _acendedorWarning;
    private readonly UiValueCache<(int health, int max)> _bossHealth = new UiValueCache<(int, int)>();
    private string _bossHealthText = "";

    private static readonly Color HealthRed = new Color(.92f, .16f, .2f), TrailGold = new Color(1, .72f, .22f), StanceBlue = new Color(.45f, .7f, 1f);
    // In the noir only the attack warning is red: health is nearly white, posture a clearly darker grey.
    private static readonly Color NoirHealth = new Color(.88f, .88f, .88f), NoirTrail = new Color(.4f, .4f, .4f), NoirStance = new Color(.6f, .6f, .6f);
    /// <summary>Colour of an enemy's health bar in the current universe.</summary>
    internal static Color HealthColor(Color ordinary) => NoirPalette.Active ? NoirHealth : ordinary;
    private float _focusUntil;
    public void ShowFocus() => _focusUntil = Time.time + .25f;
    public Color NameColor => EnemyVisualStyle.NameColor(_variant && _variant.Profile ? _variant.Profile.Rarity : EnemyRarity.Normal, TryGetComponent(out ICombatBoss _));
    public float HealthRatio => _actor && _actor.maxHealth > 0 ? Mathf.Clamp01(_actor.health / _actor.maxHealth) : 0;

    private void Awake()
    {
        _actor = GetComponent<Actor>();
        _variant = GetComponent<EnemyVariant>();
        _reaction = GetComponent<CombatReactionController>();
        TryGetComponent(out _boss);
        _actor.DamageReceived += OnDamage;
    }
    // The noir room adds its component before the enemy wakes; OnEnable also covers pool reuse and Start a late setup.
    private void OnEnable() => FindNoir();
    private void Start() => FindNoir();

    private void FindNoir()
    {
        TryGetComponent(out _visibility);
        if (_acendedor || !TryGetComponent(out _acendedor)) return;
        _acendedor.StrikeStarted += OnAcendedorWarning;
        _acendedor.StrikeLanded += OnAcendedorLanded;
    }

    // His state stays "Striking" between the blows of a combo; only these two events bound the warning itself.
    private void OnAcendedorWarning(AcendedorStrike strike, EnemyAttackArea area, float seconds) => _acendedorWarning = true;
    private void OnAcendedorLanded(AcendedorStrike strike, EnemyAttackArea area) => _acendedorWarning = false;

    /// <summary>True while the dark hides this enemy: nothing of the interface may give its position away.</summary>
    internal static bool IsHidden(INoirVisibility visibility) => visibility != null && !visibility.Revealed;

    /// <summary>Name shown for a boss, or null when it has none.</summary>
    internal static string BossName(ICombatBoss boss) => boss switch
    {
        SectorBoss sector => sector.DisplayName,
        AcendedorBoss acendedor => acendedor.DisplayName,
        _ => null
    };

    private void OnDisable()
    {
        // A pooled/re-enabled victim must not merge new damage into its previous appearance.
        _recentDamagePopup = null;
        if (_acendedor)
        {
            _acendedor.StrikeStarted -= OnAcendedorWarning;
            _acendedor.StrikeLanded -= OnAcendedorLanded;
        }
        _acendedor = null;
        _acendedorWarning = false;
    }

    /// <summary>Hides the number of the hits applied while true; the health bar still reacts. False in every run.</summary>
    internal bool MuteNumbers { get; set; }

    private void OnDamage(Actor actor, float amount)
    {
        if (!isActiveAndEnabled || !DamageNumberBurst.IsValidAmount(amount)) return;
        _damageAt = Time.time;
        if (MuteNumbers) return;
        Vector3 point = transform.position + Vector3.up * (1.5f * transform.lossyScale.y);
        if (!_recentDamagePopup || !_recentDamagePopup.TryAccumulate(point, amount, actor.health <= 0))
            _recentDamagePopup = DamagePopup.Create(point, amount, actor.health <= 0);
    }
    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !_actor || _actor.IsDead || IsHidden(_visibility)) return;
        if (!_reaction) TryGetComponent(out _reaction);
        if (_acendedor) { DrawBossBar(); return; }
        if (!_camera) _camera = Camera.main;
        if (!_camera) return;
        Vector3 screen = _camera.WorldToScreenPoint(transform.position + Vector3.up * (_barHeight * transform.lossyScale.y));
        if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height) return;
        UpdateTrail();
        bool noir = NoirPalette.Active;
        float scale = Mathf.Clamp(Screen.height / 900f, .8f, 1.5f);
        bool focused = Time.time < _focusUntil;
        bool boss = _boss != null;
        bool special = boss || (_variant && _variant.Profile && _variant.Profile.Rarity != EnemyRarity.Normal);
        float barWidth = boss ? 180 : special ? 76 : 60;
        var bar = new Rect(screen.x-barWidth*.5f*scale, Screen.height-screen.y, barWidth*scale, 5*scale);
        Color old = GUI.color;
        GUI.color = focused ? NoirPalette.Plain(new Color(1f,.86f,.48f)) : special ? NoirPalette.Plain(NameColor) : new Color(.12f,.09f,.08f);
        GUI.DrawTexture(new Rect(bar.x-3,bar.y-3,bar.width+6,bar.height+6),Texture2D.whiteTexture);
        GUI.color = new Color(.015f,.02f,.03f,.95f);
        GUI.DrawTexture(new Rect(bar.x-2,bar.y-2,bar.width+4,bar.height+4),Texture2D.whiteTexture);
        GUI.color = noir ? NoirTrail : TrailGold;
        GUI.DrawTexture(new Rect(bar.x,bar.y,bar.width*_trailingHealth,bar.height),Texture2D.whiteTexture);
        GUI.color = Time.time-_damageAt < .12f ? Color.white : HealthColor(HealthRed);
        GUI.DrawTexture(new Rect(bar.x,bar.y,bar.width*HealthRatio,bar.height),Texture2D.whiteTexture);
        GUI.color = old;

        // Physical CC has its own symbol; an opening without hard CC never shows this indicator.
        if (_reaction && _reaction.IsStunned)
        {
            GUI.color = NoirPalette.Plain(new Color(1f, .95f, .45f));
            GUI.Label(new Rect(bar.x, bar.y - 21f * scale, bar.width, 20f * scale), "✦  ✦  ✦");
            GUI.color = old;
        }

        // Stance bar for tougher enemies: a thin bar just below the health bar. Turns amber when
        // broken (empty), and flashes white while stunned so the player reads the CC window.
        if (_reaction && _reaction.ShouldShowStanceBar)
        {
            float stanceRatio = _reaction.StanceRatio;
            var stanceBar = new Rect(bar.x, bar.y + bar.height + 4f*scale, bar.width, 2f*scale);
            GUI.color = new Color(.015f,.02f,.03f,.95f);
            GUI.DrawTexture(new Rect(stanceBar.x-2,stanceBar.y-2,stanceBar.width+4,stanceBar.height+4),Texture2D.whiteTexture);
            GUI.color = _reaction.IsStunned ? Color.white : _reaction.IsVulnerable ? NoirPalette.Plain(new Color(1f, .8f, .2f)) : noir ? NoirStance : StanceBlue;
            GUI.DrawTexture(new Rect(stanceBar.x,stanceBar.y,stanceBar.width*stanceRatio,stanceBar.height),Texture2D.whiteTexture);
            if (_reaction.IsVulnerable)
            {
                GUI.color = NoirPalette.Plain(new Color(1f, .8f, .2f));
                GUI.Label(new Rect(stanceBar.x, stanceBar.y + 3f * scale, stanceBar.width, 22f * scale), "◆ ABERTURA");
            }
            GUI.color = old;
        }

        if (_boss == null) TryGetComponent(out _boss);
        if (!focused && _boss == null) return;
        if (_label == null)
        {
            _label = new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter, fontStyle=FontStyle.Bold };
            _label.normal.textColor = Color.white;
        }
        _label.fontSize = Mathf.RoundToInt(12*scale);
        string title = "INIMIGO";
        if (_variant && _variant.Profile)
        {
            title = _variant.Profile.Rarity == EnemyRarity.Rare ? "RARO" : _variant.Profile.Rarity == EnemyRarity.Magic ? "MÁGICO" : "INIMIGO";
            if (!string.IsNullOrEmpty(_variant.AffixSummary)) title += " · " + _variant.AffixSummary;
        }
        if (_boss != null) title = (BossName(_boss) ?? title) + (_boss is SectorBoss { IsEnraged: true } ? " · FÚRIA" : " · BOSS");
        _label.normal.textColor = NoirPalette.Plain(NameColor);
        GUI.Label(new Rect(screen.x-180*scale,bar.y-24*scale,360*scale,22*scale),title,_label);
        _label.normal.textColor = Color.white;
        GUI.Label(new Rect(screen.x-90*scale,bar.y+16*scale,180*scale,21*scale),
            $"{Mathf.CeilToInt(_actor.health)} / {Mathf.CeilToInt(_actor.maxHealth)}",_label);
        if (_boss is SectorBoss { IsTelegraphing: true } sector)
        {
            _label.normal.textColor = NoirPalette.Plain(new Color(1f, .75f, .35f));
            GUI.Label(new Rect(screen.x-220*scale,bar.y+38*scale,440*scale,22*scale),
                sector.CurrentAttackName,_label);
        }
    }

    private void UpdateTrail() =>
        _trailingHealth = Time.time - _damageAt < .2f ? Mathf.Max(_trailingHealth, HealthRatio) :
            Mathf.MoveTowards(_trailingHealth, HealthRatio, Time.deltaTime * 1.4f);

    /// <summary>
    /// O Acendedor's bar, fixed at the top centre so his body stays readable. Uses the scale of the player's HUD canvas
    /// (1920x1080, match 0.5), which keeps it clear of Dante's health at any aspect ratio.
    /// </summary>
    private void DrawBossBar()
    {
        UpdateTrail();
        bool noir = NoirPalette.Active;
        float scale = Mathf.Sqrt(Screen.width / 1920f * (Screen.height / 1080f));
        var bar = new Rect(Screen.width * .5f - 320 * scale, 54 * scale, 640 * scale, 14 * scale);
        var stance = new Rect(bar.x, bar.yMax + 6 * scale, bar.width, 5 * scale);
        float border = Mathf.Max(1f, 2 * scale);
        Color old = GUI.color;

        Fill(new Rect(bar.x - border * 2, bar.y - border * 2, bar.width + border * 4, bar.height + border * 4), NoirPalette.Plain(NameColor));
        Fill(new Rect(bar.x - border, bar.y - border, bar.width + border * 2, bar.height + border * 2), Color.black);
        Fill(new Rect(bar.x, bar.y, bar.width * _trailingHealth, bar.height), noir ? NoirTrail : TrailGold);
        Fill(new Rect(bar.x, bar.y, bar.width * HealthRatio, bar.height),
            Time.time - _damageAt < .12f ? Color.white : HealthColor(HealthRed));
        bool stunned = _reaction && _reaction.IsStunned, open = _reaction && _reaction.IsVulnerable;
        if (_reaction && _reaction.ShouldShowStanceBar)
        {
            Fill(new Rect(stance.x - border, stance.y - border, stance.width + border * 2, stance.height + border * 2), Color.black);
            Fill(new Rect(stance.x, stance.y, stance.width * _reaction.StanceRatio, stance.height),
                stunned ? Color.white : open ? NoirPalette.Plain(new Color(1f, .8f, .2f)) : noir ? NoirStance : StanceBlue);
        }
        GUI.color = old;

        if (_label == null) _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        var header = new Rect(bar.x, 14 * scale, bar.width, 34 * scale);
        Text(header, _acendedor.DisplayName, 24, TextAnchor.MiddleCenter, NoirPalette.Plain(NameColor), scale);
        var health = (Mathf.CeilToInt(_actor.health), Mathf.CeilToInt(_actor.maxHealth));
        if (_bossHealth.HasChanged(health)) _bossHealthText = $"{health.Item1} / {health.Item2}";
        Text(header, _bossHealthText, 16, TextAnchor.MiddleRight, Color.white, scale);

        // A broken or stunned boss warns of nothing, so the same line serves both.
        string line = open ? "◆ ABERTURA" : stunned ? "✦  ✦  ✦" :
            _acendedorWarning && _acendedor.State == AcendedorState.Striking ? _acendedor.CurrentStrikeName : null;
        if (!string.IsNullOrEmpty(line))
            Text(new Rect(bar.x, stance.yMax + 5 * scale, bar.width, 32 * scale), line, 20, TextAnchor.MiddleCenter,
                NoirPalette.Plain(new Color(1f, .75f, .35f)), scale);
        _label.alignment = TextAnchor.MiddleCenter;
    }

    private static void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }

    // The dark copy keeps the text readable over a light pool or a white outline.
    private void Text(Rect rect, string text, int size, TextAnchor anchor, Color color, float scale)
    {
        _label.fontSize = Mathf.Max(11, Mathf.RoundToInt(size * scale));
        _label.alignment = anchor;
        float offset = Mathf.Max(1f, 2 * scale);
        _label.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + offset, rect.y + offset, rect.width, rect.height), text, _label);
        _label.normal.textColor = color;
        GUI.Label(rect, text, _label);
    }

    private void OnDestroy() { if (_actor) _actor.DamageReceived -= OnDamage; }
}
