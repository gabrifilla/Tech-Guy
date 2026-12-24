#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Keeps the test out of the real save. While it is on, the meta-progress is a copy in Library/GolpesTest; at the end every
/// "TechGuy." preference, the last result included, goes back to what it was. The copy is on disk, so an Editor that
/// closed in the middle is put right the next time it opens.
/// </summary>
public static class GolpesSave
{
    [Serializable] private sealed class Entry { public string name, kind, text = ""; public int whole; public float real; }
    [Serializable] private sealed class Saved { public List<Entry> entries = new List<Entry>(); }

    private const string Missing = "<missing>";
    private static string Folder => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library", "GolpesTest");
    private static string PreferencesFile => Path.Combine(Folder, "preferences.json");
    private static string Profile => Path.Combine(Folder, "Profile");
    private static string _before;

    /// <summary>Names of the game's preferences. Unity has no call for it, so the Editor side reads the registry.</summary>
    public static Func<IEnumerable<string>> PreferenceNames;
    public static bool Pending => File.Exists(PreferencesFile);

    public static void Begin()
    {
        if (Pending) End(); // Left by an Editor that closed in the middle.
        if (PreferenceNames == null) throw new InvalidOperationException("The list of preferences is not available.");
        Directory.CreateDirectory(Profile);
        PlayerPrefs.Save();
        var saved = new Saved { entries = PreferenceNames().Select(Read).ToList() };
        string real = Path.Combine(Application.persistentDataPath, MetaProgressStore.FileName), copy = Path.Combine(Profile, MetaProgressStore.FileName);
        if (File.Exists(real)) File.Copy(real, copy, true); else if (File.Exists(copy)) File.Delete(copy);
        File.WriteAllText(PreferencesFile, JsonUtility.ToJson(saved));
        _before = MetaProgressStore.DirectoryOverride;
        MetaProgressStore.DirectoryOverride = Profile;
    }

    /// <summary>Scripts reloaded in the middle of the Play and the static field was lost.</summary>
    public static void Resume() { if (Pending) MetaProgressStore.DirectoryOverride = Profile; }

    public static void End()
    {
        if (MetaProgressStore.DirectoryOverride == Profile) MetaProgressStore.DirectoryOverride = _before;
        _before = null;
        if (!Pending) return;
        var saved = JsonUtility.FromJson<Saved>(File.ReadAllText(PreferencesFile));
        PlayerPrefs.Save();
        var known = new HashSet<string>(saved.entries.Select(e => e.name));
        foreach (string name in PreferenceNames().ToArray()) if (!known.Contains(name)) PlayerPrefs.DeleteKey(name);
        foreach (var entry in saved.entries)
        {
            if (PlayerPrefs.HasKey(entry.name) && Same(entry, Read(entry.name))) continue;
            if (entry.kind == "text") PlayerPrefs.SetString(entry.name, entry.text);
            else if (entry.kind == "whole") PlayerPrefs.SetInt(entry.name, entry.whole);
            else PlayerPrefs.SetFloat(entry.name, entry.real);
        }
        PlayerPrefs.Save();
        File.Delete(PreferencesFile); // Only after everything is back.
    }

    // A read with the wrong type gives the default back, so two defaults tell the type.
    private static Entry Read(string name)
    {
        string text = PlayerPrefs.GetString(name, Missing);
        if (text != Missing) return new Entry { name = name, kind = "text", text = text };
        int whole = PlayerPrefs.GetInt(name, 1);
        if (whole == PlayerPrefs.GetInt(name, 2)) return new Entry { name = name, kind = "whole", whole = whole };
        return new Entry { name = name, kind = "real", real = PlayerPrefs.GetFloat(name) };
    }

    private static bool Same(Entry a, Entry b) => a.kind == b.kind && a.text == b.text && a.whole == b.whole && a.real == b.real;
}
#endif
