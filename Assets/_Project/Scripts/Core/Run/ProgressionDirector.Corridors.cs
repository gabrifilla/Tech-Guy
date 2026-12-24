using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Etapa 5c (14/11/2026): events in the corridors between rooms (<see cref="CorridorEventPlan"/>).</summary>
public sealed partial class ProgressionDirector
{
    private static readonly Color MemoryColor = new Color(.85f, .9f, 1f),
        CorridorFragmentColor = new Color(.35f, .9f, 1f), BargainColor = new Color(1f, .35f, .75f), RepairColor = new Color(.4f, 1f, .5f);
    private GameObject _corridorRoot;
    private System.Random _corridorRng;
    private List<int> _memoryOrder;
    private int _memoriesTold;

    public int CorridorEventCount => _corridorRoot ? _corridorRoot.GetComponentsInChildren<CorridorEvent>().Length : 0;

    private void SpawnCorridorEvents()
    {
        ClearCorridorEvents();
        if (ManualSession == null || !_player || !_manualEnvironment || !_manualEnvironment.HasGeneratedLayout) return;
        var route = ManualSession.Route;
        ulong seed = route.RewardSeed ?? 0UL;
        _corridorRng = new System.Random(unchecked((int)SeedDerivation.SplitMix64(seed ^ CorridorEventPlan.Stream ^ 0xF00DUL)));
        _memoryOrder = DanteMemories.Order(seed); _memoriesTold = 0;
        var corridors = ProceduralRunGeometryPlan.Create(route);
        _corridorRoot = new GameObject("Eventos de corredor");
        _corridorRoot.transform.SetParent(transform, true);
        var id = ManualSession.Id;
        foreach (var pair in CorridorEventPlan.Plan(route))
        {
            if (!corridors.TryGetValue(pair.Key, out var points)) continue;
            CorridorEvent.Spawn(_corridorRoot.transform, CorridorEventPlan.Anchor(points), pair.Value, _player.transform,
                () => ManualSession != null && ManualSession.Id == id && !ManualSession.IsClosed && _player && !_player.IsDead &&
                      !(_manualHolder && _manualHolder.IsGamePaused),
                ResolveCorridorEvent);
        }
    }

    private void ClearCorridorEvents()
    {
        if (_corridorRoot) Destroy(_corridorRoot);
        _corridorRoot = null;
    }

    private bool ResolveCorridorEvent(CorridorEvent corridor)
    {
        if (!_player || _player.IsDead) return false;
        _corridorRng ??= new System.Random();
        Vector3 at = corridor.transform.position + Vector3.up * 1.8f;
        switch (corridor.Kind)
        {
            case CorridorEventKind.DataCache:
            {
                int fragments = _corridorRng.Next(CorridorEventPlan.CacheFragmentsMin, CorridorEventPlan.CacheFragmentsMax + 1);
                AddRunFragments(fragments); FlushRunFragments();
                DamagePopup.ShowText(at, "+" + fragments + " FRAGMENTOS", CorridorFragmentColor);
                return true;
            }
            case CorridorEventKind.RepairPoint:
                _player.Heal(_player.maxHealth * CorridorEventPlan.RepairFraction);
                DamagePopup.ShowText(at, "+" + Mathf.RoundToInt(CorridorEventPlan.RepairFraction * 100f) + "% VIDA", RepairColor);
                return true;
            case CorridorEventKind.CorruptBargain:
            {
                float cost = _player.maxHealth * CorridorEventPlan.BargainHealthCost;
                if (_player.health <= cost + 1f) { corridor.Notice = "Vida baixa demais para o trato."; return false; }
                _player.PayHealth(cost);
                int fragments = _corridorRng.Next(CorridorEventPlan.BargainFragmentsMin, CorridorEventPlan.BargainFragmentsMax + 1);
                AddRunFragments(fragments); FlushRunFragments();
                DamagePopup.ShowText(at, "TRATO FEITO: +" + fragments + " FRAGMENTOS", BargainColor);
                return true;
            }
            case CorridorEventKind.DanteMemory:
            {
                int index = _memoryOrder != null && _memoryOrder.Count > 0 ? _memoryOrder[_memoriesTold % _memoryOrder.Count] : 0;
                _memoriesTold++;
                var line = DanteMemories.Lines[index];
                RunToast.Show("Lembrança: " + line.memory, MemoryColor, 4.5f);
                StartCoroutine(IcoReplies(line.ico, 4.5f));
                return true;
            }
            default: return false;
        }
    }

    private IEnumerator IcoReplies(string text, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (ManualSession == null || ManualSession.IsClosed || !_corridorRoot) yield break;
        var speech = _corridorRoot.GetComponentInChildren<CombatSpeech>();
        if (!speech) speech = CombatSpeech.Create(_corridorRoot.transform);
        speech.Say(Rapport.IcoDisplayName, text);
    }
}
