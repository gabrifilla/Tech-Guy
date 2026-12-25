using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Editor-only: cards ticked in the menu are acquired when a normal Manopla run starts. The ticks live in
/// SessionState, so they last until the Editor closes and never reach a save, PlayerPrefs, an asset or a build.</summary>
public static class GolpesRunPlaytest
{
    private const string KeyPrefix = "TechGuy.Playtest.GolpesRun.";

    private static bool Ticked(string id)
    {
#if UNITY_EDITOR
        return UnityEditor.SessionState.GetBool(KeyPrefix + id, false);
#else
        return false;
#endif
    }

    /// <summary>What the next run starts with, in an order that meets every prerequisite.</summary>
    internal static IReadOnlyList<string> Plan() => Plan(Ticked);

    internal static IReadOnlyList<string> Plan(Func<string, bool> ticked)
    {
        var ids = new List<string>();
        void Add(string id) { if (!ids.Contains(id)) ids.Add(id); }
        if (ticked(GauntletLoudBoons.MagnetShockId)) Add(GauntletLoudBoons.MagnetShockId);
        if (ticked(GauntletLoudBoons.ChainAdvanceId)) Add(GauntletLoudBoons.ChainAdvanceId);
        if (ticked(GauntletFusions.TitanicStormId))
        {
            // The fusion asks for Punhos Titânicos plus any other transformation.
            if (ids.Count == 0) Add(GauntletLoudBoons.MagnetShockId);
            Add(TitanicFistsDefinition.Id); Add(GauntletFusions.TitanicStormId);
        }
        if (ticked(GauntletLoudBoons.BlastDashId)) Add(GauntletLoudBoons.BlastDashId);
        if (ticked(GauntletGolpeCatalog.HeavyWeightId)) Add(GauntletGolpeCatalog.HeavyWeightId);
        if (ticked(GauntletGolpeCatalog.AirFistId) || ticked(GauntletGolpeCatalog.AirFistEveryPunchId)) Add(GauntletGolpeCatalog.AirFistId);
        if (ticked(GauntletGolpeCatalog.AirFistEveryPunchId)) Add(GauntletGolpeCatalog.AirFistEveryPunchId);
        if (ticked(GauntletGolpeCatalog.PlantedChargeId)) Add(GauntletGolpeCatalog.PlantedChargeId);
        return ids;
    }

    internal static string Names(IEnumerable<string> ids) =>
        string.Join(", ", ids.Select(id => BoonExpansionCatalog.TryDefinition(id, out var definition) ? definition.Title : id));

#if UNITY_EDITOR
    private const string Root = "Tech Guy/Playtest/Golpes na run/";
    private const string Heavy = Root + "Golpe: Peso-Pesado", Air = Root + "Golpe: Soco de Ar", Every = Root + "Golpe: Rajada de Ar (traz o Soco de Ar)",
        Charge = Root + "Golpe: Carga Plantada", Storm = Root + "Parceiro: Tempestade Titânica (traz o que ela pede)",
        Magnet = Root + "Parceiro: Abalo Magnético", Chain = Root + "Parceiro: Avanço em Cadeia", Blast = Root + "Parceiro: Esquiva Explosiva";

    private static readonly Dictionary<string, string> Items = new Dictionary<string, string>
    {
        { Heavy, GauntletGolpeCatalog.HeavyWeightId }, { Air, GauntletGolpeCatalog.AirFistId },
        { Every, GauntletGolpeCatalog.AirFistEveryPunchId }, { Charge, GauntletGolpeCatalog.PlantedChargeId },
        { Storm, GauntletFusions.TitanicStormId }, { Magnet, GauntletLoudBoons.MagnetShockId },
        { Chain, GauntletLoudBoons.ChainAdvanceId }, { Blast, GauntletLoudBoons.BlastDashId }
    };

    [UnityEditor.MenuItem(Heavy, false, 100)] private static void ToggleHeavy() => Toggle(Heavy);
    [UnityEditor.MenuItem(Air, false, 101)] private static void ToggleAir() => Toggle(Air);
    [UnityEditor.MenuItem(Every, false, 102)] private static void ToggleEvery() => Toggle(Every);
    [UnityEditor.MenuItem(Charge, false, 103)] private static void ToggleCharge() => Toggle(Charge);
    [UnityEditor.MenuItem(Storm, false, 120)] private static void ToggleStorm() => Toggle(Storm);
    [UnityEditor.MenuItem(Magnet, false, 121)] private static void ToggleMagnet() => Toggle(Magnet);
    [UnityEditor.MenuItem(Chain, false, 122)] private static void ToggleChain() => Toggle(Chain);
    [UnityEditor.MenuItem(Blast, false, 123)] private static void ToggleBlast() => Toggle(Blast);

    [UnityEditor.MenuItem(Root + "Desmarcar tudo", false, 140)]
    private static void Clear()
    {
        foreach (string id in Items.Values) UnityEditor.SessionState.EraseBool(KeyPrefix + id);
        Report();
    }

    private static void Toggle(string item)
    {
        UnityEditor.SessionState.SetBool(KeyPrefix + Items[item], !Ticked(Items[item]));
        Report();
    }

    private static void Report()
    {
        var plan = Plan();
        UnityEngine.Debug.Log("Golpes na run: " + (plan.Count == 0 ? "nada marcado, a run começa normal." :
            "a próxima run da Manopla começa com " + Names(plan) + "."));
    }

    [UnityEditor.MenuItem(Heavy, true), UnityEditor.MenuItem(Air, true), UnityEditor.MenuItem(Every, true), UnityEditor.MenuItem(Charge, true),
     UnityEditor.MenuItem(Storm, true), UnityEditor.MenuItem(Magnet, true), UnityEditor.MenuItem(Chain, true), UnityEditor.MenuItem(Blast, true)]
    private static bool ShowTicks()
    {
        foreach (var item in Items) UnityEditor.Menu.SetChecked(item.Key, Ticked(item.Value));
        return true;
    }
#endif
}
