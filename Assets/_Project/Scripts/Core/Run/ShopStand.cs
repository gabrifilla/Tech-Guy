using System;
using UnityEngine;

/// <summary>
/// Etapa 5e: the shop stand — a corrupted piece of the Desconhecido selling for this run's Fragmentos. The interaction key
/// opens the menu; 1/2/3 buy. The owner (<see cref="ProgressionDirector"/>) decides prices, balance and effects.
/// Gray-box presentation, like the fishing spot.
/// </summary>
public sealed class ShopStand : MonoBehaviour
{
    public const float InteractionRadius = 3f;
    public enum Item { Heal, Reroll, Gift }
    private static readonly Color Body = new Color(.55f, .45f, .85f), Accent = new Color(1f, .82f, .3f);

    private Transform _player;
    private Func<bool> _canAct;
    private Func<int> _balance;
    private Func<Item, string> _buy;
    private Func<bool> _hasGift;
    private Material _material;
    private GUIStyle _style, _title;
    private string _notice = "";
    private float _noticeUntil;
    public bool IsOpen { get; private set; }

    public static ShopStand Spawn(Transform parent, Vector3 position, Transform player, Func<bool> canAct, Func<int> balance,
        Func<Item, string> buy, Func<bool> hasGift)
    {
        var go = new GameObject("Loja — vendedor corrompido");
        if (parent) go.transform.SetParent(parent, true);
        go.transform.position = position;
        var stand = go.AddComponent<ShopStand>();
        stand._player = player; stand._canAct = canAct; stand._balance = balance; stand._buy = buy; stand._hasGift = hasGift;
        stand.Build();
        return stand;
    }

    private void Build()
    {
        _material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        _material.SetColor("_BaseColor", Body);
        Part(PrimitiveType.Cube, new Vector3(0f, .5f, 0f), new Vector3(2.4f, 1f, .9f));      // counter
        Part(PrimitiveType.Capsule, new Vector3(0f, 1.6f, .6f), new Vector3(.7f, .8f, .7f)); // the half-made vendor
        Part(PrimitiveType.Cube, new Vector3(.35f, 2.3f, .6f), new Vector3(.3f, .3f, .3f));  // a missing-texture head
        var ring = CombatGroundRing.Create(transform, "Loja", Accent);
        ring.Draw(transform.position, InteractionRadius, .08f);
    }

    private void Part(PrimitiveType type, Vector3 position, Vector3 scale)
    {
        var part = GameObject.CreatePrimitive(type);
        part.transform.SetParent(transform, false);
        part.transform.localPosition = position; part.transform.localScale = scale;
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = _material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private bool InRange => _player && Vector3.ProjectOnPlane(_player.position - transform.position, Vector3.up).sqrMagnitude <= InteractionRadius * InteractionRadius;
    private bool CanAct => !GameplayModal.IsOpen && (_canAct == null || _canAct());

    private void Update()
    {
        if (!InRange || !CanAct) { IsOpen = false; return; }
        if (GamePreferences.WasPressed(GamePreferences.InteractionAction)) IsOpen = !IsOpen;
        if (!IsOpen) return;
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.digit1Key.wasPressedThisFrame) Buy(Item.Heal);
        else if (keyboard.digit2Key.wasPressedThisFrame) Buy(Item.Reroll);
        else if (keyboard.digit3Key.wasPressedThisFrame && GiftInStock) Buy(Item.Gift);
    }

    /// <summary>Tries to buy <paramref name="item"/> (keys, and tests). Returns the result line.</summary>
    public string Buy(Item item)
    {
        if (!CanAct || _buy == null) return "";
        _notice = _buy(item) ?? ""; _noticeUntil = Time.time + 2.5f;
        return _notice;
    }

    public bool GiftInStock => _hasGift != null && _hasGift();
    public static int Price(Item item) => item == Item.Heal ? SpecialRoomPlan.ShopHealCost : item == Item.Gift ? SpecialRoomPlan.ShopGiftCost : SpecialRoomPlan.ShopRerollCost;

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || GameplayModal.IsOpen || !InRange || !CanAct) return;
        _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        _title ??= new GUIStyle(_style);
        _style.fontSize = Mathf.RoundToInt(Screen.height / 40f); _title.fontSize = Mathf.RoundToInt(Screen.height / 30f);
        string key = "[" + GamePreferences.BindingLabel(GamePreferences.InteractionAction) + "] ";
        float line = Screen.height * .045f, top = Screen.height * .52f;
        if (!IsOpen)
        {
            _style.normal.textColor = Accent;
            GUI.Label(new Rect(0, Screen.height * .7f, Screen.width, line), key + "Loja  ·  " + _balance() + " Fragmentos desta run", _style);
            return;
        }
        var panel = new Rect(Screen.width * .3f, top - line * .5f, Screen.width * .4f, line * 6.2f);
        GUI.color = new Color(0f, 0f, 0f, .75f); GUI.DrawTexture(panel, Texture2D.whiteTexture); GUI.color = Color.white;
        _title.normal.textColor = Accent;
        GUI.Label(new Rect(panel.x, top, panel.width, line), "LOJA · " + _balance() + " Fragmentos desta run", _title);
        _style.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x, top + line * 1.2f, panel.width, line), "[1] Cura de " + Mathf.RoundToInt(SpecialRoomPlan.ShopHealFraction * 100f) + "% · " + Price(Item.Heal), _style);
        GUI.Label(new Rect(panel.x, top + line * 2.2f, panel.width, line), "[2] Mais uma rolagem na próxima recompensa · " + Price(Item.Reroll), _style);
        GUI.Label(new Rect(panel.x, top + line * 3.2f, panel.width, line), GiftInStock
            ? "[3] Um " + Rapport.GiftName + " · " + Price(Item.Gift) : "Hoje não tem " + Rapport.GiftName + ".", _style);
        _style.normal.textColor = Time.time < _noticeUntil ? Accent : new Color(.7f, .7f, .8f);
        GUI.Label(new Rect(panel.x, top + line * 4.4f, panel.width, line),
            Time.time < _noticeUntil ? _notice : "O que você gasta aqui não vai para o Nexus.  " + key + "fechar", _style);
    }

    private void OnDestroy() { if (_material) Destroy(_material); }
}
