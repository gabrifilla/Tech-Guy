using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws and builds this run's map. A map with a sequence of rooms already seen (<see cref="MetaProgressProfile.roomSequences"/>), or one
/// the environment refuses, is replaced by the map of a seed derived from the first. The sequences are remembered when the run starts,
/// together with the run counter, so a map that never opened is not spent. A seed asked for by hand is kept even when already seen.
/// </summary>
public sealed partial class ProgressionDirector
{
    private const int MapAttempts = 12, FreshMapAttempts = 40;
    /// <summary>Time spent on the last map: drawing (every try) and building the scene, in milliseconds.</summary>
    public double LastMapDrawMilliseconds { get; private set; }
    public double LastMapBuildMilliseconds { get; private set; }

    /// <summary>The next seed to try after <paramref name="seed"/>: the same first seed always walks the same chain.</summary>
    public static ulong NextMapSeed(ulong seed) => SeedDerivation.SplitMix64(seed ^ 0x4E45_5854_4D41_5000UL);

    /// <summary>
    /// First map of the chain whose paths are all new to <paramref name="profile"/>. After the limit, any valid map.
    /// <paramref name="requested"/>: the first valid map, seen or not.
    /// </summary>
    internal static ManualRouteSnapshot DrawFreshMap(MetaProgressProfile profile, string universeId, ref ulong seed, Func<ulong, ManualRouteSnapshot> draw, out bool fresh, bool requested = false)
    {
        ManualRouteSnapshot last = null; ulong lastSeed = seed; Exception failure = null; fresh = false;
        for (int attempt = 0; attempt < FreshMapAttempts; attempt++, seed = NextMapSeed(seed))
        {
            try { last = draw(seed); lastSeed = seed; }
            catch (InvalidOperationException exception) { failure = exception; continue; }
            fresh = true; foreach (string code in last.PathCodes) fresh &= profile == null || !profile.HasRoomSequence(universeId, code);
            if (fresh || requested) return last;
        }
        seed = lastSeed;
        return last ?? throw new InvalidOperationException("No map could be drawn: " + failure?.Message);
    }

    private ManualRouteSnapshot BuildRunMap(ManualRouteSnapshot authored)
    {
        var prefabs = new List<GameObject>();
        if (_archetypePrefabs != null) foreach (var variant in _archetypePrefabs) if (variant) prefabs.Add(variant.gameObject);
        float covers = _firstSectorContent ? _firstSectorContent.CoverChance : 0f; ulong first = AcquireRunSeed(), seed = first; string error = null;
        bool requested = _seedSource != null && _seedSource.LastSeedWasRequested;
        var profile = (_metaProgress ??= MetaProgressStore.CreateDefault()).Load();
        try
        {
            var timer = new System.Diagnostics.Stopwatch(); double drawing = 0;
            for (int attempt = 0; attempt < MapAttempts; attempt++, seed = NextMapSeed(seed))
            {
                timer.Restart();
                var route = DrawFreshMap(profile, _universeId, ref seed, s => ManualRunRandomizer.GenerateMap(authored, s, prefabs, RoomFamilySet.Universe1, covers), out bool fresh, requested && attempt == 0);
                drawing += timer.Elapsed.TotalMilliseconds; timer.Restart();
                if (!_manualEnvironment.BuildGenerated(route, out error, _firstSectorContent))
                { Debug.LogWarning("Mapa da seed " + seed + " recusado; sorteando outro. " + error, this); continue; }
                LastMapDrawMilliseconds = drawing; LastMapBuildMilliseconds = timer.Elapsed.TotalMilliseconds;
                if (!fresh && !(requested && attempt == 0)) Debug.LogWarning("Nenhum mapa inédito em " + FreshMapAttempts + " sorteios; esta run repete uma sequência de salas.", this);
                // GenerateMap may have moved on to a derived seed by itself: the route knows the one it was drawn from.
                ulong used = route.RewardSeed ?? seed; string moved = "ProgressionDirector: mapa da seed derivada " + used + " (a original era " + first + ").";
                if (used != first) { if (requested) Debug.LogWarning(moved, this); else Debug.Log(moved, this); }
                _activeRunSeed = used; return route;
            }
        }
        catch (Exception exception) { error = exception.Message; }
        Debug.LogError("New room generation refused: " + error, this); return null;
    }
}
