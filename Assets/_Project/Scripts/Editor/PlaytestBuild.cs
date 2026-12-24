using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Windows release build for playtesting: active build-settings scenes and the current company/product, so the
/// player uses the normal save. The build starts on the next editor tick, after the menu call returns; progress and
/// result are written to a JSON next to the build folder. An existing build folder is never overwritten.
/// </summary>
public static class PlaytestBuild
{
    private const string Root = "Builds";
    private const string MenuPath = "Tech Guy/Build/Windows para playtest";

    /// <summary>Builds into today's folder, or into the next free letter (b, c...) when today already has one.</summary>
    [MenuItem(MenuPath)]
    public static void Schedule()
    {
        string today = $"TechGuy_{DateTime.Now:yyyy-MM-dd}", folder = today;
        for (char letter = 'b'; letter <= 'z' && Directory.Exists($"{Root}/{folder}"); letter++) folder = today + letter;
        Schedule(folder);
    }

    /// <param name="folder">Name of a new folder inside Builds.</param>
    public static void Schedule(string folder)
    {
        if (!CanSchedule()) throw new InvalidOperationException("Leave Play Mode and wait for the compilation before building.");
        if (string.IsNullOrWhiteSpace(folder) || folder != Path.GetFileName(folder)) throw new ArgumentException("Expected a plain folder name.", nameof(folder));
        if (Directory.Exists($"{Root}/{folder}")) throw new InvalidOperationException($"{Root}/{folder} already exists.");

        string exePath = $"{Root}/{folder}/TechGuy.exe";
        Write(new Result { state = "Scheduled", exe = exePath });
        EditorApplication.delayCall += () => Run(exePath);
    }

    [MenuItem(MenuPath, true)]
    private static bool CanSchedule() =>
        !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer;

    private static void Run(string exePath)
    {
        var result = new Result { state = "Building", exe = exePath };
        Write(result);
        try
        {
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            result.scenes = scenes;
            Directory.CreateDirectory(Path.GetDirectoryName(exePath));

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });

            BuildSummary summary = report.summary;
            result.errors = summary.totalErrors;
            result.warnings = summary.totalWarnings;
            result.seconds = summary.totalTime.TotalSeconds;
            result.messages = report.steps
                .SelectMany(step => step.messages)
                .Where(message => message.type != LogType.Log)
                .Select(message => $"{message.type}: {message.content.Split('\n')[0]}")
                .Distinct()
                .ToArray();
            result.packedAssets = PackedAssets(report);
            result.folderBytes = Directory.EnumerateFiles(Path.GetDirectoryName(exePath), "*", SearchOption.AllDirectories)
                .Sum(file => new FileInfo(file).Length);
            result.state = summary.result.ToString();
        }
        catch (Exception exception)
        {
            result.state = "Exception";
            result.messages = new[] { exception.ToString() };
        }

        Write(result);
        Debug.Log($"[PlaytestBuild] {result.state}: {exePath} ({result.seconds:0} s, {result.errors} errors)");
    }

    /// <summary>Project assets and shaders that went into the player, to check what a build really carries.</summary>
    private static string[] PackedAssets(BuildReport report)
    {
        var paths = new SortedSet<string>(StringComparer.Ordinal);
        foreach (PackedAssets pack in report.packedAssets)
            foreach (PackedAssetInfo info in pack.contents)
                if (info.sourceAssetPath.StartsWith("Assets/", StringComparison.Ordinal) || info.type == typeof(Shader))
                    paths.Add(info.sourceAssetPath);
        return paths.ToArray();
    }

    private static void Write(Result result)
    {
        result.updated = DateTime.Now.ToString("s");
        Directory.CreateDirectory(Root);
        File.WriteAllText(Path.GetDirectoryName(result.exe) + ".json", JsonUtility.ToJson(result, true));
    }

    [Serializable]
    private sealed class Result
    {
        public string state;
        public string updated;
        public string exe;
        public int errors;
        public int warnings;
        public double seconds;
        public long folderBytes;
        public string[] scenes;
        public string[] messages;
        public string[] packedAssets;
    }
}
