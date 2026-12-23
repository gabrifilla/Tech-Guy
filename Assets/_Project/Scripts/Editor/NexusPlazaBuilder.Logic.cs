using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Object = UnityEngine.Object;

/// <summary>What makes the plaza the game's Nexus: guide and portal, arsenal, results of the run, area names, training button and the dock's save.</summary>
public static partial class NexusPlazaBuilder
{
    private const string DummyPrefab = "Assets/_Project/Prefabs/Nexus/Boneco de treino.prefab";
    private const float StationRange = 1.8f, PedestalRange = 1.35f, TrainingHudRange = 7f;

    /// <summary>Runs before the shared HUD is installed: the installer binds the guide it finds in the scene to the player.</summary>
    private static LobbyInteraction BuildLogic(PlayerActor player, Camera camera, Transform stations, NexusRoom[] areas, NexusDock dock)
    {
        Transform Point(string station) => stations.Find(station + "/Interaction point") ?? throw new InvalidOperationException("Station without interaction point: " + station);

        var events = new GameObject("Nexus EventSystem").AddComponent<EventSystem>(); events.gameObject.AddComponent<InputSystemUIInputModule>();
        var guide = new GameObject("Guia do Nexus").AddComponent<LobbyInteraction>();

        var training = stations.Find("Treino");
        var button = training.gameObject.AddComponent<NexusTrainingSwitch>();
        button.Configure(training.GetComponentInChildren<ElectricFloorStrip>(true), training.Find("Botão ligado").gameObject, training.Find("Botão desligado").gameObject);
        guide.Configure(player.transform, new[]
        {
            new LobbyInteraction.Station { anchor = Point("Portal"), title = "TRAVESSIA · First Sector", description = "Iniciar outra incursão.", destinationScene = "FirstSector" },
            new LobbyInteraction.Station { anchor = Point("Arquivo"), title = "RECONEXAO · Origem: Terra",
                description = "Você está no universo digital. Seu objetivo é voltar à Terra.\nConsulte Último resultado para rever a tentativa; prepare sua arma e siga pela Travessia." },
            new LobbyInteraction.Station { anchor = Point("Treino"), title = "TREINO · Faixa elétrica", trainingSwitch = button }
        });

        var arsenal = new GameObject("Arsenal do Nexus").AddComponent<LobbyArsenal>();
        arsenal.Configure(player, camera, new[] { "Pedestal Manopla", "Pedestal Arco", "Pedestal Lança" }.Select((name, i) => new LobbyArsenal.Pedestal
        { anchor = Point(name), weaponIndex = i, proximityRange = PedestalRange, equippedIndicator = stations.Find(name + "/Equipped indicator").gameObject }).ToArray());
        Set(arsenal, ("_lobby", guide), ("_compactPresentation", true));
        Set(guide, ("_arsenal", arsenal), ("_camera", camera), ("_interactionRange", StationRange));

        var results = new GameObject("Resultados da run", typeof(RectTransform)).AddComponent<RunResultsPresenter>(); // brings its view along
        results.Configure(player, guide, AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath), events);

        new GameObject("Nomes das áreas").AddComponent<NexusAreaTitles>().Configure(player.transform, areas, results);
        dock.gameObject.AddComponent<NexusDockRescue>().Configure(dock, MetaAllies.Unknown, MetaAllies.UnknownDockKey, results);
        return guide;
    }

    /// <summary>In the hub the combat HUD only shows beside the training target.</summary>
    private static void ReserveCombatHud(PlayerHUD hud, LobbyInteraction guide, Transform dummy) =>
        Set(hud, ("_lobby", guide), ("_lobbyTrainingAnchor", dummy), ("_lobbyTrainingRange", TrainingHudRange));

    private static void Set(Object target, params (string field, object value)[] values)
    {
        var data = new SerializedObject(target);
        foreach (var (field, value) in values)
        {
            var property = data.FindProperty(field) ?? throw new InvalidOperationException(target.GetType().Name + " has no field " + field);
            switch (value)
            {
                case bool flag: property.boolValue = flag; break;
                case float number: property.floatValue = number; break;
                default: property.objectReferenceValue = (Object)value; break;
            }
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureInBuild()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Any(s => s.path == ScenePath && s.enabled)) return;
        scenes.RemoveAll(s => s.path == ScenePath); scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray();
    }

    private const string ReplayMenu = "Tech Guy/Nexus/Rever montagem da doca (em jogo)";

    /// <summary>Review only: takes the dock apart and gives the signal again. Without the rescue in the save, nothing is recorded.</summary>
    [MenuItem(ReplayMenu)]
    private static void ReplayDock()
    {
        var dock = Object.FindFirstObjectByType<NexusDock>(); if (!dock) return;
        dock.SetState(NexusDockState.Absent, false); dock.SetState(NexusDockState.Signal, true);
    }

    [MenuItem(ReplayMenu, true)]
    private static bool CanReplayDock() => EditorApplication.isPlaying && Object.FindFirstObjectByType<NexusDock>();
}
