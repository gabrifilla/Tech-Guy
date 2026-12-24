using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class SharedHudBuilder
{
    public const string PrefabPath = "Assets/_Project/Prefabs/PlayerHUD.prefab";
    public static void BuildAndInstall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            BuildPrefab();
            ConfigureSkills();
            foreach (string path in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Project/Scenes" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                Scene scene = EditorSceneManager.OpenScene(path);
                if (InstallInScene(scene)) EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("SHARED_HUD_INSTALLED: reusable prefab, all player scenes and mana costs configured.");
        }
        finally { if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(previous); }
    }

    public static bool InstallInScene(Scene scene)
    {
        PlayerActor player = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerActor>()).SingleOrDefault();
        if (!player) return false;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab) return false;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == "HUD" && root.GetComponent<Canvas>()) root.SetActive(false);
        PlayerHUD hud = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerHUD>(true)).SingleOrDefault();
        if (!hud) hud = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).GetComponent<PlayerHUD>();
        hud.Configure(player);
        Bind(hud, "_player", player);
        Bind(player, "healthBar", hud.HealthFill);
        Bind(player, "manaBar", hud.ManaFill);
        Bind(player.GetComponent<CharControlScript>(), "_playerHUD", hud);
        LobbyInteraction guide = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<LobbyInteraction>()).FirstOrDefault();
        Bind(player.GetComponent<AbilityHolder>(), "_lobbyInteraction", guide);
        EditorUtility.SetDirty(hud);
        PrefabUtility.RecordPrefabInstancePropertyModifications(hud);
        Debug.Log("HUD_SCENE_OK: " + scene.path);
        return true;
    }

    /// <summary>
    /// Rebuilds the drawing inside the existing prefab. The root, its PlayerHUD and the two fills are kept, because the
    /// scenes hold overrides and references to them.
    /// </summary>
    [MenuItem("Tech Guy/UI/Rebuild player HUD prefab")]
    public static void BuildPrefab()
    {
        ScreenKitBuilder.Build();
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var hud = root.GetComponent<PlayerHUD>();
            Image hp = Keep(hud.HealthFill, root.transform), mana = Keep(hud.ManaFill, root.transform);
            foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                if (child != hp.transform && child != mana.transform) Object.DestroyImmediate(child.gameObject);
            Shade(root.transform, "Life Shade", ScreenKit.TopLeft, 0, 0, 620, 190, new Vector3(1, -1, 1));
            Shade(root.transform, "Dock Shade", ScreenKit.BottomRight, 1100, 820, 820, 260, new Vector3(-1, 1, 1));
            BuildLife(hud, root.transform, hp);
            BuildMana(hud, root.transform, mana);
            BuildDock(hud, root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static Image Keep(Image image, Transform root)
    {
        image.transform.SetParent(root, false);
        foreach (Transform child in image.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
        image.transform.localScale = Vector3.one; image.transform.localRotation = Quaternion.identity; image.raycastTarget = false;
        return image;
    }

    private static void Shade(Transform parent, string name, Vector2 corner, float x, float y, float width, float height, Vector3 flip)
    {
        RectTransform rect = Centered(ScreenKit.Place(name, parent, corner, x, y, width, height));
        rect.localScale = flip;
        ScreenKit.Picture(rect, ScreenKit.Sprite("hud/sombra_canto"), new Color(ScreenKit.Shade.r, ScreenKit.Shade.g, ScreenKit.Shade.b, .85f));
    }

    private static RectTransform Centered(RectTransform rect)
    {
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition += new Vector2(rect.sizeDelta.x * .5f, -rect.sizeDelta.y * .5f);
        return rect;
    }

    private static void BuildLife(PlayerHUD hud, Transform root, Image carrier)
    {
        const int scales = 10; const float width = 42f, top = 30f;
        RectTransform group = ScreenKit.Stretch("Life", root);
        // Only carries the ratio for the actor; the scales draw it.
        carrier.name = "Life Ratio"; carrier.transform.SetParent(group, false); carrier.enabled = false;
        carrier.type = Image.Type.Filled; carrier.fillMethod = Image.FillMethod.Horizontal;
        Image[] bases = new Image[scales], fills = new Image[scales], frames = new Image[scales];
        for (int i = 0; i < scales; i++)
        {
            float center = 64f + 40f * i;
            bases[i] = Piece(group, "Scale " + (i + 1), ScreenKit.TopLeft, center, top, width, "hud/vida_cheia");
            fills[i] = ScreenKit.Picture(ScreenKit.Place("Fill", group, ScreenKit.TopLeft, center - 21f, top, 42f, 40f), ScreenKit.Sprite("hud/vida_preenchimento"), Color.white);
            fills[i].type = Image.Type.Filled; fills[i].fillMethod = Image.FillMethod.Vertical; fills[i].fillOrigin = (int)Image.OriginVertical.Bottom;
            frames[i] = Piece(group, "Frame", ScreenKit.TopLeft, center, top, width, "hud/vida_moldura");
            fills[i].enabled = frames[i].enabled = false;
        }
        var life = group.gameObject.AddComponent<LifeScalesView>();
        life.Bind(bases, fills, frames, ScreenKit.Sprite("hud/vida_cheia"), ScreenKit.Sprite("hud/vida_vazia"), ScreenKit.Sprite("hud/vida_fundo"));
        var value = ScreenKit.Text("Life Value", group, ScreenKit.TopLeft, 43, 109, 160, 29, ScreenKit.Number, contour: true);
        var maximum = ScreenKit.Text("Life Maximum", group, ScreenKit.TopLeft, 101, 109, 160, 18, ScreenKit.NumberMuted, contour: true);
        value.text = "100"; maximum.text = "/ 100";
        Bind(hud, "_healthFill", carrier); Bind(hud, "_life", life); Bind(hud, "_healthValue", value); Bind(hud, "_healthMaximum", maximum);
    }

    /// <summary>Thin line under the life. The group stays off while the player has no mana.</summary>
    private static void BuildMana(PlayerHUD hud, Transform root, Image fill)
    {
        RectTransform group = ScreenKit.Place("Mana", root, ScreenKit.TopLeft, 43, 122, 400, 24);
        ScreenKit.Picture(ScreenKit.Place("Track", group, ScreenKit.TopLeft, 0, 8, 240, 6), null, ScreenKit.Shade);
        fill.name = "Fill"; fill.transform.SetParent(group, false); fill.transform.SetAsLastSibling();
        var rect = fill.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = ScreenKit.TopLeft;
        rect.anchoredPosition = new Vector2(0, -8); rect.sizeDelta = new Vector2(240, 6);
        fill.sprite = ScreenKit.Sprite("hud/pixel"); fill.color = new Color32(90, 150, 255, 255); fill.enabled = true;
        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
        var value = ScreenKit.Text("Value", group, ScreenKit.TopLeft, 252, 17, 150, 16, ScreenKit.NumberMuted, contour: true);
        Bind(hud, "_manaFill", fill); Bind(hud, "_manaValue", value);
        group.gameObject.SetActive(false);
    }

    private const float DockLeft = 1310f, DockTop = 896f;

    private static void BuildDock(PlayerHUD hud, Transform root)
    {
        RectTransform dock = ScreenKit.Place("Action Dock", root, ScreenKit.BottomRight, DockLeft, DockTop, 544, 180);
        // Same order as AbilityHolder: Q, E, R, weapon special; the dash is the last one.
        var slots = new[] { Slot(dock, "Q", 1464, 934, 84, false), Slot(dock, "E", 1560, 934, 84, false), Slot(dock, "R", 1656, 934, 84, false),
            Slot(dock, "Special", 1778, 908, 110, true), Slot(dock, "Dash", 1366, 944, 72, false) };
        Transform special = slots[3].transform;
        RectTransform asura = ScreenKit.Stretch("Asura", special);
        // Over the frame, so the charge and the ready light show; under the flash and the texts.
        asura.SetSiblingIndex(special.Find("Frame").GetSiblingIndex() + 1);
        Image eye = Piece(asura, "Eye", ScreenKit.TopLeft, 55, 0, 110, "hud/asura_olho_fechado");
        Image charge = Piece(asura, "Charge", ScreenKit.TopLeft, 55, 0, 110, "hud/asura_carga");
        charge.type = Image.Type.Filled; charge.fillMethod = Image.FillMethod.Radial360; charge.fillOrigin = (int)Image.Origin360.Top; charge.fillAmount = 0f;
        Image ready = Piece(asura, "Ready", ScreenKit.TopLeft, 55, 0, 110, "hud/asura_moldura_pronta"); ready.enabled = false;
        var energy = ScreenKit.Text("Energy", asura, ScreenKit.TopLeft, 55, 92, 80, 18, ScreenKit.Number, HorizontalAlignmentOptions.Center, true);
        var view = asura.gameObject.AddComponent<AsuraEyeView>();
        view.Bind(eye, charge, ready, energy, ScreenKit.Sprite("hud/asura_olho_fechado"), ScreenKit.Sprite("hud/asura_olho_meio"), ScreenKit.Sprite("hud/asura_olho_aberto"));

        var tooltip = ScreenKit.Text("Skill Details", root, ScreenKit.BottomRight, 1850, 820, 900, 18, ScreenKit.Ink, HorizontalAlignmentOptions.Right, true);
        tooltip.verticalAlignment = VerticalAlignmentOptions.Bottom;
        var waiting = ScreenKit.Text("Asura Choice", root, ScreenKit.BottomRight, 1850, 850, 900, 20, ScreenKit.Ico, HorizontalAlignmentOptions.Right, true);
        waiting.enabled = false;
        var feedback = ScreenKit.Text("Cast Feedback", root, ScreenKit.BottomRight, 1850, 880, 900, 20, ScreenKit.Ink, HorizontalAlignmentOptions.Right, true);
        Bind(hud, "_dock", dock); Bind(hud, "_tooltip", tooltip); Bind(hud, "_feedback", feedback);
        Bind(hud, "_asuraRoot", asura.gameObject); Bind(hud, "_asuraEye", view); Bind(hud, "_asuraLabel", waiting);
        var serialized = new SerializedObject(hud);
        var array = serialized.FindProperty("_slots"); array.arraySize = slots.Length;
        for (int i = 0; i < slots.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>A 256 px piece whose pentagon has 200: see SourceArt/UI/TelasNovas/LEIA.txt.</summary>
    private static Image Piece(Transform parent, string name, Vector2 corner, float center, float top, float width, string sprite) =>
        ScreenKit.Picture(ScreenKit.Place(name, parent, corner, center - .64f * width, top - .15f * width, 1.28f * width, 1.28f * width), ScreenKit.Sprite(sprite), Color.white);

    private static SkillSlotView Slot(Transform dock, string name, float center, float top, float width, bool special)
    {
        Vector2 corner = ScreenKit.TopLeft;
        float half = width * .5f, height = width * .955f;
        RectTransform root = ScreenKit.Place("Skill " + name, dock, corner, center - half - DockLeft, top - DockTop, width, height);
        var slot = root.gameObject.AddComponent<SkillSlotView>();
        Piece(root, "Back", corner, half, 0, width, special ? "hud/asura_fundo" : "hud/habilidade_fundo");
        Image icon = Piece(root, "Drawing", corner, half, 0, width, "hud/icone_avanco"); icon.enabled = false;
        var glyph = ScreenKit.Place("Symbol", root, corner, half - width * .24f, height * .16f, width * .48f, width * .48f).gameObject.AddComponent<SkillGlyphGraphic>();
        glyph.raycastTarget = false; glyph.enabled = false;
        Image veil = ScreenKit.Picture(ScreenKit.Stretch("Cooldown", root), ScreenKit.Sprite("hud/pentagono_mascara"), new Color(.024f, .039f, .094f, .5f));
        veil.type = Image.Type.Filled; veil.fillMethod = Image.FillMethod.Vertical; veil.fillOrigin = (int)Image.OriginVertical.Top; veil.enabled = false;
        RectTransform edge = ScreenKit.Place("Cooldown Edge", root, corner, 0, 0, width, 2.5f);
        edge.anchorMin = edge.anchorMax = new Vector2(.5f, 1f); edge.pivot = new Vector2(.5f, .5f);
        ScreenKit.Picture(edge, null, new Color(.725f, .784f, .949f, .8f)); edge.gameObject.SetActive(false);
        Image frame = Piece(root, "Frame", corner, half, 0, width, special ? "hud/asura_moldura" : "hud/habilidade_moldura");
        Image flash = Piece(root, "Flash", corner, half, 0, width, special ? "hud/asura_moldura_pronta" : "hud/habilidade_moldura_ativa"); flash.enabled = false;
        var timer = ScreenKit.Text("Time", root, corner, half, width * .9f, width, 23, ScreenKit.Number, HorizontalAlignmentOptions.Center, true);
        var counter = ScreenKit.Text("Counter", root, corner, half, -12f, 110, 15, ScreenKit.Number, HorizontalAlignmentOptions.Center, true);

        RectTransform box = Centered(ScreenKit.Place("Key", root, corner, half - 17f, 1021f - top, 34, 30));
        Image back = ScreenKit.Picture(box, ScreenKit.Sprite("hud/tecla_fundo"), Color.white); back.type = Image.Type.Sliced; back.pixelsPerUnitMultiplier = 2.2f;
        var key = ScreenKit.Text("Label", box, new Vector2(.5f, .5f), 0, 0, 120, 17, ScreenKit.KeyInk, HorizontalAlignmentOptions.Center);
        key.rectTransform.pivot = new Vector2(.5f, .5f); key.rectTransform.anchoredPosition = new Vector2(0f, -1f);
        key.verticalAlignment = VerticalAlignmentOptions.Middle; key.rectTransform.sizeDelta = new Vector2(120, 30);
        RectTransform mouse = Centered(ScreenKit.Place("Mouse", root, corner, half - 11f, 1022.5f - top, 22, 31));
        ScreenKit.Picture(mouse, ScreenKit.Sprite("hud/mouse_direito"), Color.white); mouse.gameObject.SetActive(false);
        var title = ScreenKit.Text("Name", root, corner, half, 1070f - top, 120, 12, ScreenKit.NumberMuted, HorizontalAlignmentOptions.Center, true); title.enabled = false;

        Bind(slot, "_icon", icon); Bind(slot, "_glyph", glyph); Bind(slot, "_cooldown", veil); Bind(slot, "_cooldownEdge", edge);
        Bind(slot, "_frame", frame); Bind(slot, "_flash", flash); Bind(slot, "_key", key); Bind(slot, "_keyBox", box); Bind(slot, "_mouse", mouse);
        Bind(slot, "_name", title); Bind(slot, "_counter", counter); Bind(slot, "_timer", timer);
        Bind(slot, "_readyFrame", frame.sprite);
        Bind(slot, "_coolingFrame", special ? frame.sprite : ScreenKit.Sprite("hud/habilidade_moldura_recarga"));
        // Order of SkillGlyphKind: Strike, Flurry, Shock, Asura (Ico's eye, drawn by AsuraEyeView), Dash.
        string[] drawings = { "icone_avanco", "icone_sequencia", "icone_abalo", null, "icone_esquiva" };
        var data = new SerializedObject(slot); var list = data.FindProperty("_drawings"); list.arraySize = drawings.Length;
        for (int i = 0; i < drawings.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = drawings[i] == null ? null : ScreenKit.Sprite("hud/" + drawings[i]);
        data.ApplyModifiedPropertiesWithoutUndo();
        return slot;
    }

    private static void Bind(Object target,string property,Object value)
    {
        var data = new SerializedObject(target); data.FindProperty(property).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureSkills()
    {
        SetSkill("Weapon/BreakerAdvance",80,"Avanço",SkillGlyphKind.Strike,new Color(.95f,.65f,.23f));
        SetSkill("Weapon/BreakerFlurry",150,"Sequência",SkillGlyphKind.Flurry,new Color(.95f,.72f,.32f));
        SetSkill("Weapon/BreakerShock",140,"Abalo",SkillGlyphKind.Shock,new Color(.32f,.8f,1f));
        SetSkill("Weapon/BreakerAsura",0,"Asura",SkillGlyphKind.Asura,new Color(1f,.33f,.17f));
        SetSkill("Weapon/FrontAreaStrike",100,"Impacto",SkillGlyphKind.Strike,new Color(.95f,.65f,.23f));
        SetSkill("Weapon/SwordSlash",120,"Corte",SkillGlyphKind.Sword,new Color(.6f,.8f,1f));
        SetSkill("Dash/Dash",0,"Esquiva",SkillGlyphKind.Dash,new Color(.68f,.77f,.85f));
    }
    private static void SetSkill(string path,float cost,string label,SkillGlyphKind glyph,Color color)
    {
        Ability ability = AssetDatabase.LoadAssetAtPath<Ability>("Assets/_Project/ScriptableObjects/Abilities/"+path+".asset");
        if (!ability) return;
        var data = new SerializedObject(ability);
        data.FindProperty("_manaCost").floatValue = cost; data.FindProperty("_displayName").stringValue = label;
        data.FindProperty("_glyph").enumValueIndex = (int)glyph; data.FindProperty("_accentColor").colorValue = color;
        data.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(ability);
    }
}
