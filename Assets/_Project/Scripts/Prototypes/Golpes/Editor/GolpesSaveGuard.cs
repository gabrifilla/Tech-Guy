using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Turns <see cref="GolpesSave"/> on with the Golpes scene and off with the Play, however the Play ends.</summary>
[InitializeOnLoad]
public static class GolpesSaveGuard
{
    private static double _next;

    static GolpesSaveGuard()
    {
        GolpesSave.PreferenceNames = Names;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += Watch;
        if (EditorApplication.isPlaying) GolpesSave.Resume();
    }

    private static void OnState(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode ||
            !Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).path is GolpesTestBuilder.ScenePath or NoirTestBuilder.ScenePath)) return;
        try { GolpesSave.Begin(); }
        catch (Exception exception)
        {
            EditorApplication.isPlaying = false; Debug.LogException(exception);
            Debug.LogError("Teste dos Golpes não aberto: o save real não pôde ser protegido.");
        }
    }

    // After the scene is gone, so it also undoes what is written while the Play closes. The same check covers a Play
    // refused by a compile error and an Editor that closed in the middle.
    private static void Watch()
    {
        // isPlayingOrWillChangePlaymode is already false while the Play closes; the run writes its result only after that.
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _next) return;
        _next = EditorApplication.timeSinceStartup + .25;
        if (!GolpesSave.Pending) return;
        try { GolpesSave.End(); }
        catch (Exception exception) { Debug.LogException(exception); _next += 30; }
    }

    private static IEnumerable<string> Names()
    {
        using var key = Registry.CurrentUser.OpenSubKey($@"Software\Unity\UnityEditor\{Application.companyName}\{Application.productName}");
        return key == null ? Array.Empty<string>()
            : key.GetValueNames().Select(n => Regex.Replace(n, @"_h\d+$", "")).Where(n => n.StartsWith("TechGuy.", StringComparison.Ordinal)).ToArray();
    }
}
